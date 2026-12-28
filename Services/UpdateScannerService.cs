using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using WinPulse.Models;

namespace WinPulse.Services;

public class UpdateScannerService
{
    public async Task<ScanResult> RunFullScanAsync(
        Action<string>? onProgress = null,
        CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var result = new ScanResult();

        bool hasWinGet = ProcessRunner.CommandExists("winget");
        bool hasChoco = ProcessRunner.CommandExists("choco");
        bool hasNpm = ProcessRunner.CommandExists("npm");
        bool hasPip = ProcessRunner.CommandExists("pip");
        bool hasCargoUpdate = ProcessRunner.CommandExists("cargo-install-update");

        result.AvailableManagers["WinGet"] = hasWinGet;
        result.AvailableManagers["Chocolatey"] = hasChoco;
        result.AvailableManagers["npm"] = hasNpm;
        result.AvailableManagers["pip"] = hasPip;
        result.AvailableManagers["cargo"] = hasCargoUpdate;

        onProgress?.Invoke(Loc.T(
            "Παράλληλη σάρωση: WinGet, Store, Choco, npm, pip, cargo, Registry & Καθαρισμός...",
            "Parallel scan: WinGet, Store, Choco, npm, pip, cargo, Registry & Cleanup..."));

        // Launch ALL scans concurrently for maximum speed!
        var winGetUpgradeTask = hasWinGet ? ScanWinGetUpgradesAsync(ct) : Task.FromResult((new List<UpdateItem>(), (string?)null));
        var winGetListTask = hasWinGet ? ScanWinGetInstalledAsync(ct) : Task.FromResult(new List<WinGetInstalledEntry>());
        var winGetSourceTask = hasWinGet ? ProcessRunner.RunAsync("winget", "source list", 20_000, ct: ct) : Task.FromResult(new CommandResult(-1, "", ""));
        var chocoOutdatedTask = hasChoco ? ScanChocoOutdatedAsync(ct) : Task.FromResult((new List<UpdateItem>(), (string?)null));
        var chocoListTask = hasChoco ? ScanChocoInstalledAsync(ct) : Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        var npmTask = hasNpm ? ScanNpmOutdatedAsync(ct) : Task.FromResult((new List<UpdateItem>(), (string?)null));
        var pipTask = hasPip ? ScanPipOutdatedAsync(ct) : Task.FromResult((new List<UpdateItem>(), (string?)null));
        var cargoTask = hasCargoUpdate ? ScanCargoOutdatedAsync(ct) : Task.FromResult((new List<UpdateItem>(), (string?)null));
        var registryTask = Task.Run(RegistryScannerService.ScanInstalledPrograms, ct);
        var cleanupTask = Task.Run(() => CleanupService.ScanCleanupTargets(ct), ct);

        await Task.WhenAll(
            winGetUpgradeTask, winGetListTask, winGetSourceTask,
            chocoOutdatedTask, chocoListTask,
            npmTask, pipTask, cargoTask,
            registryTask, cleanupTask);

        // Merge updates
        var (wgUpdates, wgWarn) = await winGetUpgradeTask;
        var (chUpdates, chWarn) = await chocoOutdatedTask;
        var (npmUpdates, npmWarn) = await npmTask;
        var (pipUpdates, pipWarn) = await pipTask;
        var (cargoUpdates, cargoWarn) = await cargoTask;

        result.Updates.AddRange(wgUpdates);
        result.Updates.AddRange(chUpdates);
        result.Updates.AddRange(npmUpdates);
        result.Updates.AddRange(pipUpdates);
        result.Updates.AddRange(cargoUpdates);

        if (!string.IsNullOrWhiteSpace(wgWarn)) result.Warnings.Add(wgWarn);
        if (!string.IsNullOrWhiteSpace(chWarn)) result.Warnings.Add(chWarn);
        if (!string.IsNullOrWhiteSpace(npmWarn)) result.Warnings.Add(npmWarn);
        if (!string.IsNullOrWhiteSpace(pipWarn)) result.Warnings.Add(pipWarn);
        if (!string.IsNullOrWhiteSpace(cargoWarn)) result.Warnings.Add(cargoWarn);

        // Cross-reference Registry installed apps with WinGet & Chocolatey
        var regApps = await registryTask;
        var wgInstalled = await winGetListTask;
        var chInstalled = await chocoListTask;

        CrossReferenceInstalledApps(regApps, wgInstalled, chInstalled);
        result.InstalledApps = regApps;

        // Cleanup results
        result.CleanupItems = await cleanupTask;

        // Detect installed Essentials (Microsoft Store, Gaming Runtimes, Codecs, Utilities)
        result.Essentials = await EssentialsService.DetectInstalledStatesAsync(regApps, wgInstalled, ct);

        // Build intelligent Diagnostics & Fix Recommendations
        var sourceRes = await winGetSourceTask;
        result.Diagnostics = DiagnosticsService.Analyze(
            result.Updates,
            result.InstalledApps,
            wgInstalled,
            chInstalled,
            sourceRes,
            chWarn,
            result.AvailableManagers,
            result.Essentials);

        sw.Stop();
        result.Duration = sw.Elapsed;
        return result;
    }

    /// <summary>
    /// Fast lightweight check for --notify Task Scheduler mode (checks updates only).
    /// </summary>
    public async Task<List<UpdateItem>> RunQuickUpdateCheckAsync(CancellationToken ct = default)
    {
        var updates = new List<UpdateItem>();
        var tasks = new List<Task<(List<UpdateItem>, string?)>>();

        if (ProcessRunner.CommandExists("winget")) tasks.Add(ScanWinGetUpgradesAsync(ct));
        if (ProcessRunner.CommandExists("choco")) tasks.Add(ScanChocoOutdatedAsync(ct));
        if (ProcessRunner.CommandExists("npm")) tasks.Add(ScanNpmOutdatedAsync(ct));
        if (ProcessRunner.CommandExists("pip")) tasks.Add(ScanPipOutdatedAsync(ct));
        if (ProcessRunner.CommandExists("cargo-install-update")) tasks.Add(ScanCargoOutdatedAsync(ct));

        var results = await Task.WhenAll(tasks);
        foreach (var (list, _) in results)
            updates.AddRange(list);

        return updates;
    }

    private static async Task<(List<UpdateItem>, string?)> ScanWinGetUpgradesAsync(CancellationToken ct)
    {
        var res = await ProcessRunner.RunAsync(
            "winget",
            "upgrade --include-unknown --disable-interactivity --accept-source-agreements",
            timeoutMs: 60_000,
            ct: ct);

        var items = WinGetParser.ParseUpgradeOutput(res.StdOut);
        string? warn = null;
        if (res.TimedOut)
            warn = "Το WinGet άργησε να απαντήσει (timeout).";
        else if (res.ExitCode != 0 && items.Count == 0 && !string.IsNullOrWhiteSpace(res.StdErr))
            warn = $"WinGet: {res.StdErr.Trim()}";

        return (items, warn);
    }

    private static async Task<List<WinGetInstalledEntry>> ScanWinGetInstalledAsync(CancellationToken ct)
    {
        var res = await ProcessRunner.RunAsync(
            "winget",
            "list --disable-interactivity --accept-source-agreements",
            timeoutMs: 45_000,
            ct: ct);

        return WinGetParser.ParseListOutput(res.StdOut);
    }

    private static async Task<(List<UpdateItem>, string?)> ScanChocoOutdatedAsync(CancellationToken ct)
    {
        var res = await ProcessRunner.RunAsync("choco", "outdated --limit-output", timeoutMs: 45_000, ct: ct);
        var items = new List<UpdateItem>();

        var combinedErr = (res.StdOut + "\n" + res.StdErr);
        if (combinedErr.Contains("choco.exe.old", StringComparison.OrdinalIgnoreCase))
        {
            return (items, "Chocolatey: σφάλμα πρόσβασης στο 'choco.exe.old' (δείτε τις Διορθώσεις).");
        }

        foreach (var raw in res.StdOut.SplitLines(removeEmpty: true))
        {
            var line = raw.Trim();
            // Format: package|currentVersion|availableVersion|pinned
            var parts = line.Split('|');
            if (parts.Length < 4) continue;
            if (parts[3].Equals("true", StringComparison.OrdinalIgnoreCase)) continue; // pinned

            items.Add(new UpdateItem
            {
                Name = parts[0],
                Id = parts[0],
                CurrentVersion = parts[1],
                AvailableVersion = parts[2],
                Source = PackageSource.Chocolatey,
                RequiresAdmin = true
            });
        }

        return (items, null);
    }

    private static async Task<HashSet<string>> ScanChocoInstalledAsync(CancellationToken ct)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var res = await ProcessRunner.RunAsync("choco", "list --limit-output", timeoutMs: 30_000, ct: ct);
        foreach (var raw in res.StdOut.SplitLines(removeEmpty: true))
        {
            var parts = raw.Trim().Split('|');
            if (parts.Length >= 2 && !parts[0].Contains(" "))
                set.Add(parts[0]);
        }
        return set;
    }

    private static async Task<(List<UpdateItem>, string?)> ScanNpmOutdatedAsync(CancellationToken ct)
    {
        var items = new List<UpdateItem>();
        var res = await ProcessRunner.RunAsync("npm", "outdated -g --json", timeoutMs: 40_000, ct: ct);
        var json = res.StdOut.Trim();
        if (string.IsNullOrWhiteSpace(json) || !json.StartsWith("{"))
            return (items, null);

        try
        {
            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var root = serializer.Deserialize<Dictionary<string, object>>(json);
            if (root is not null)
            {
                foreach (var kv in root)
                {
                    if (kv.Value is not Dictionary<string, object> obj) continue;
                    var current = obj.TryGetValue("current", out var c) ? c?.ToString() ?? "?" : "?";
                    var latest = obj.TryGetValue("latest", out var l) ? l?.ToString() ?? "?" : "?";
                    if (current == latest) continue;

                    items.Add(new UpdateItem
                    {
                        Name = kv.Key,
                        Id = kv.Key,
                        CurrentVersion = current,
                        AvailableVersion = latest,
                        Source = PackageSource.Npm,
                        IsSelected = false // dev tools: a major version jump can break projects, so opt-in
                    });
                }
            }
        }
        catch
        {
            return (items, "Αδυναμία ανάγνωσης εξόδου από npm.");
        }

        return (items, null);
    }

    private static async Task<(List<UpdateItem>, string?)> ScanPipOutdatedAsync(CancellationToken ct)
    {
        var items = new List<UpdateItem>();
        var res = await ProcessRunner.RunAsync("pip", "list --outdated --format=json", timeoutMs: 45_000, ct: ct);
        var json = res.StdOut.Trim();
        int bracketIdx = json.IndexOf('[');
        if (bracketIdx < 0) return (items, null);
        json = json.Substring(bracketIdx);

        try
        {
            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var arr = serializer.Deserialize<object[]>(json);
            if (arr is not null)
            {
                foreach (var entry in arr)
                {
                    if (entry is not Dictionary<string, object> obj) continue;
                    var name = obj.TryGetValue("name", out var n) ? n?.ToString() ?? "" : "";
                    var ver = obj.TryGetValue("version", out var v) ? v?.ToString() ?? "" : "";
                    var latest = obj.TryGetValue("latest_version", out var l) ? l?.ToString() ?? "" : "";
                    if (string.IsNullOrWhiteSpace(name)) continue;

                    items.Add(new UpdateItem
                    {
                        Name = name,
                        Id = name,
                        CurrentVersion = ver,
                        AvailableVersion = latest,
                        Source = PackageSource.Pip,
                        IsSelected = false // libraries: upgrading them one by one can break a Python environment, so opt-in
                    });
                }
            }
        }
        catch
        {
            return (items, "Αδυναμία ανάγνωσης εξόδου από pip.");
        }

        return (items, null);
    }

    private static async Task<(List<UpdateItem>, string?)> ScanCargoOutdatedAsync(CancellationToken ct)
    {
        var items = new List<UpdateItem>();
        var res = await ProcessRunner.RunAsync("cargo", "install-update --list", timeoutMs: 45_000, ct: ct);

        var rowRegex = new Regex(@"^(\S+)\s+(v?\S+)\s+(v?\S+)\s+(Yes|No)\s*$", RegexOptions.IgnoreCase);
        foreach (var raw in res.StdOut.Split('\n'))
        {
            var m = rowRegex.Match(raw.Trim());
            if (!m.Success) continue;
            if (!m.Groups[4].Value.Equals("Yes", StringComparison.OrdinalIgnoreCase)) continue;

            items.Add(new UpdateItem
            {
                Name = m.Groups[1].Value,
                Id = m.Groups[1].Value,
                CurrentVersion = m.Groups[2].Value,
                AvailableVersion = m.Groups[3].Value,
                Source = PackageSource.Cargo
            });
        }

        return (items, null);
    }

    private static void CrossReferenceInstalledApps(
        List<InstalledAppItem> regApps,
        List<WinGetInstalledEntry> wgInstalled,
        HashSet<string> chocoInstalled)
    {
        // Index WinGet managed apps (those with an explicit winget or msstore source)
        var wgByNormName = new Dictionary<string, WinGetInstalledEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var wg in wgInstalled)
        {
            if (string.IsNullOrWhiteSpace(wg.Source)) continue; // ARP-only entries without winget/msstore match
            var key = NormalizeName(wg.Name);
            if (!string.IsNullOrWhiteSpace(key) && !wgByNormName.ContainsKey(key))
                wgByNormName[key] = wg;
        }

        var chocoNormalized = new HashSet<string>(chocoInstalled.Select(NormalizeName), StringComparer.OrdinalIgnoreCase);

        foreach (var app in regApps)
        {
            var norm = NormalizeName(app.Name);
            WinGetInstalledEntry? wgMatch = null;

            if (wgByNormName.TryGetValue(norm, out var exact))
            {
                wgMatch = exact;
            }
            else
            {
                // Partial match fallback for truncated winget names (e.g. ending with '…')
                wgMatch = wgInstalled.FirstOrDefault(w =>
                    !string.IsNullOrWhiteSpace(w.Source) &&
                    w.Name.Length >= 5 &&
                    (app.Name.StartsWith(w.Name.TrimEnd('…'), StringComparison.OrdinalIgnoreCase) ||
                     w.Name.StartsWith(app.Name, StringComparison.OrdinalIgnoreCase)));
            }

            bool inChoco = chocoNormalized.Contains(norm) ||
                           chocoInstalled.Any(c => c.Length >= 4 && norm.Contains(NormalizeName(c), StringComparison.OrdinalIgnoreCase));

            if (wgMatch is not null && inChoco)
            {
                app.ManagerTag = "WinGet + Choco";
                app.ManagerId = wgMatch.Id;
            }
            else if (wgMatch is not null)
            {
                app.ManagerTag = wgMatch.Source.Equals("msstore", StringComparison.OrdinalIgnoreCase) ? "MS Store" : "WinGet";
                app.ManagerId = wgMatch.Id;
            }
            else if (inChoco)
            {
                app.ManagerTag = "Choco";
            }
            else
            {
                app.ManagerTag = "Unmanaged";
            }
        }
    }

    private static string NormalizeName(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;
        var clean = Regex.Replace(input, @"\s*\(.*?\)", "");
        clean = Regex.Replace(clean, @"[^a-zA-Z0-9\u0370-\u03FF]", "");
        return clean.ToLowerInvariant();
    }
}
