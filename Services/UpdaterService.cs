using System.Diagnostics;
using System.IO;
using WinPulse.Models;

namespace WinPulse.Services;

public static class UpdaterService
{
    public static async Task<(int Succeeded, int Failed)> UpdatePackagesAsync(
        IEnumerable<UpdateItem> selected,
        Action<string>? onLog = null,
        Action<int, int, string>? onProgress = null,
        CancellationToken ct = default)
    {
        var list = selected.ToList();
        int total = list.Count;
        int current = 0;
        int ok = 0;
        int fail = 0;

        foreach (var item in list)
        {
            ct.ThrowIfCancellationRequested();
            onProgress?.Invoke(current, total, Loc.T($"Ενημέρωση ({current + 1}/{total}): {item.Name}...", $"Updating ({current + 1}/{total}): {item.Name}..."));
            item.Status = Loc.T("Ενημέρωση...", "Updating...");
            onLog?.Invoke($"\n▶ [{item.SourceBadge}] ({current + 1}/{total}) {Loc.T("Ενημέρωση", "Updating")}: {item.Name} ({item.CurrentVersion} → {item.AvailableVersion})");

            CommandResult res;
            try
            {
                res = item.Source switch
                {
                    PackageSource.WinGet or PackageSource.MsStore => await ProcessRunner.RunAsync(
                        "winget",
                        $"upgrade --id \"{item.Id}\" --exact --accept-source-agreements --accept-package-agreements --disable-interactivity" +
                        (item.IsUnknownVersion ? " --include-unknown" : ""),
                        timeoutMs: ProcessRunner.InstallTimeoutMs,
                        onLine: onLog,
                        ct: ct),

                    PackageSource.Chocolatey => await RunChocoUpgradeAsync(item.Id, onLog, ct),

                    PackageSource.Npm => await ProcessRunner.RunAsync(
                        "npm",
                        $"install -g \"{item.Id}@latest\"",
                        timeoutMs: ProcessRunner.InstallTimeoutMs,
                        onLine: onLog,
                        ct: ct),

                    PackageSource.Pip => await ProcessRunner.RunAsync(
                        "pip",
                        $"install --upgrade \"{item.Id}\"",
                        timeoutMs: ProcessRunner.InstallTimeoutMs,
                        onLine: onLog,
                        ct: ct),

                    PackageSource.Cargo => await ProcessRunner.RunAsync(
                        "cargo",
                        $"install-update \"{item.Id}\"",
                        timeoutMs: ProcessRunner.InstallTimeoutMs,
                        onLine: onLog,
                        ct: ct),

                    _ => new CommandResult(-1, "", "Μη υποστηριζόμενη πηγή")
                };

                if (res.ExitCode == 0)
                {
                    item.Status = Loc.T("Ενημερώθηκε ✓", "Updated ✓");
                    item.IsSelected = false;
                    ok++;
                    onLog?.Invoke($"✓ {Loc.T("Ολοκληρώθηκε", "Completed")}: {item.Name}");
                }
                else
                {
                    item.Status = Loc.T($"Απέτυχε (code {res.ExitCode})", $"Failed (code {res.ExitCode})");
                    fail++;
                    onLog?.Invoke($"✗ {Loc.T("Απέτυχε", "Failed")}: {item.Name} (ExitCode={res.ExitCode})");
                }
            }
            catch (OperationCanceledException)
            {
                item.Status = Loc.T("Ακυρώθηκε", "Canceled");
                throw;
            }
            catch (Exception ex)
            {
                item.Status = $"{Loc.T("Σφάλμα", "Error")}: {ex.Message}";
                fail++;
                onLog?.Invoke($"✗ {Loc.T("Σφάλμα σε", "Error in")} {item.Name}: {ex.Message}");
            }

            current++;
            onProgress?.Invoke(current, total, Loc.T($"Ολοκληρώθηκαν {current}/{total} ενημερώσεις", $"Completed {current}/{total} updates"));
        }

        return (ok, fail);
    }

    private static async Task<CommandResult> RunChocoUpgradeAsync(string id, Action<string>? onLog, CancellationToken ct)
    {
        if (!ProcessRunner.IsAdministrator())
        {
            onLog?.Invoke("  (Το Chocolatey ζητάει δικαιώματα Administrator — άνοιγμα UAC...)");
            int code = await ProcessRunner.RunElevatedWaitAsync("choco", $"upgrade {id} -y");
            return new CommandResult(code, "", "");
        }

        return await ProcessRunner.RunAsync("choco", $"upgrade {id} -y", timeoutMs: ProcessRunner.InstallTimeoutMs, onLine: onLog, ct: ct);
    }

    public static async Task<bool> PinWinGetPackageAsync(string id, Action<string>? onLog = null)
    {
        onLog?.Invoke($"▶ Καρφίτσωμα (pin) στο WinGet: {id}");
        var res = await ProcessRunner.RunAsync("winget", $"pin add --id \"{id}\" --exact", 30_000, onLog);
        return res.ExitCode == 0;
    }

    public static async Task<List<(string Name, string Id, string Version)>> SearchWinGetForAppAsync(string appName)
    {
        // Strip version/architecture suffixes to improve search hit rate
        var query = appName.Split('(')[0].Trim();
        var words = query.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length > 3) query = string.Join(" ", words.Take(3));

        var res = await ProcessRunner.RunAsync(
            "winget",
            $"search \"{query.Replace("\"", "")}\" --accept-source-agreements --disable-interactivity",
            timeoutMs: 25_000);

        return WinGetParser.ParseSearchOutput(res.StdOut, maxResults: 3);
    }

    public static async Task<bool> ExecuteDiagnosticFixAsync(
        DiagnosticItem diag,
        Action<string>? onLog = null,
        CancellationToken ct = default)
    {
        diag.Status = "Εκτέλεση...";
        onLog?.Invoke($"\n▶ [Διόρθωση] {diag.Title}");

        try
        {
            switch (diag.FixKind)
            {
                case DiagnosticFixKind.WinGetSourceUpdate:
                {
                    var res = await ProcessRunner.RunAsync("winget", "source update", 60_000, onLog, ct);
                    diag.Status = res.ExitCode == 0 ? "Ολοκληρώθηκε ✓" : "Απέτυχε";
                    return res.ExitCode == 0;
                }

                case DiagnosticFixKind.WinGetSourceReset:
                {
                    int code = ProcessRunner.IsAdministrator()
                        ? (await ProcessRunner.RunAsync("winget", "source reset --force", 60_000, onLog, ct)).ExitCode
                        : await ProcessRunner.RunElevatedWaitAsync("winget", "source reset --force");
                    diag.Status = code == 0 ? "Επαναφέρθηκε ✓" : "Ακυρώθηκε / Απέτυχε";
                    return code == 0;
                }

                case DiagnosticFixKind.RemoveChocoOldFile:
                {
                    const string path = @"C:\ProgramData\chocolatey\choco.exe.old";
                    if (!File.Exists(path))
                    {
                        diag.Status = "Ήδη διαγραμμένο ✓";
                        return true;
                    }

                    if (ProcessRunner.IsAdministrator())
                    {
                        File.Delete(path);
                        diag.Status = "Διαγράφηκε ✓";
                        onLog?.Invoke("✓ Διαγράφηκε το choco.exe.old.");
                        return true;
                    }
                    else
                    {
                        int code = await ProcessRunner.RunElevatedWaitAsync("cmd.exe", $"/c del /f /q \"{path}\"");
                        bool gone = !File.Exists(path);
                        diag.Status = gone ? "Διαγράφηκε ✓" : "Ακυρώθηκε / Απέτυχε";
                        onLog?.Invoke(gone ? "✓ Διαγράφηκε το choco.exe.old." : "✗ Δεν διαγράφηκε το choco.exe.old.");
                        return gone;
                    }
                }

                case DiagnosticFixKind.UpgradeUnknownViaWinGet:
                {
                    int success = 0;
                    foreach (var id in diag.TargetIds)
                    {
                        onLog?.Invoke($"▶ Αναβάθμιση Unknown πακέτου: {id}");
                        var res = await ProcessRunner.RunAsync(
                            "winget",
                            $"upgrade --id \"{id}\" --exact --include-unknown --accept-source-agreements --accept-package-agreements --disable-interactivity",
                            timeoutMs: ProcessRunner.InstallTimeoutMs,
                            onLine: onLog,
                            ct: ct);
                        if (res.ExitCode == 0) success++;
                    }
                    diag.Status = $"Ολοκληρώθηκαν {success}/{diag.TargetIds.Count}";
                    return success > 0;
                }

                case DiagnosticFixKind.CleanOrphanedRegistry:
                {
                    int removed = 0;
                    int failed = 0;
                    foreach (var regPath in diag.TargetIds)
                    {
                        // Never delete a key that could not be backed up first
                        var backup = await RegistryScannerService.BackupUninstallKeyAsync(regPath, ct);
                        if (backup is null)
                        {
                            failed++;
                            onLog?.Invoke(Loc.T(
                                $"✗ {regPath}: απέτυχε το αντίγραφο ασφαλείας, η εγγραφή δεν διαγράφηκε.",
                                $"✗ {regPath}: backup failed, entry was not deleted."));
                            continue;
                        }

                        if (RegistryScannerService.TryDeleteUninstallKey(regPath, out var err))
                        {
                            removed++;
                            onLog?.Invoke(Loc.T(
                                $"✓ Διαγράφηκε ορφανή εγγραφή: {regPath}\n  Αντίγραφο (διπλό κλικ για επαναφορά): {backup}",
                                $"✓ Deleted orphaned entry: {regPath}\n  Backup (double-click to restore): {backup}"));
                        }
                        else
                        {
                            failed++;
                            try { File.Delete(backup); } catch { } // nothing was deleted, so nothing to restore
                            onLog?.Invoke($"✗ {regPath}: {err}");
                        }
                    }
                    diag.Status = failed == 0
                        ? Loc.T($"Καθαρίστηκαν {removed} ✓", $"Cleaned {removed} ✓")
                        : ProcessRunner.IsAdministrator()
                            ? Loc.T($"Καθαρίστηκαν {removed}, απέτυχαν {failed} (δείτε Logs)", $"Cleaned {removed}, {failed} failed (see Logs)")
                            : Loc.T($"Καθαρίστηκαν {removed} (χρειάζεται Admin για {failed})", $"Cleaned {removed} ({failed} need Admin)");
                    return removed > 0;
                }

                case DiagnosticFixKind.OpenTaskManagerStartup:
                    Process.Start(new ProcessStartInfo("ms-settings:startupapps") { UseShellExecute = true });
                    diag.Status = "Άνοιξε ✓";
                    return true;

                case DiagnosticFixKind.OpenWindowsUpdate:
                    Process.Start(new ProcessStartInfo("ms-settings:windowsupdate") { UseShellExecute = true });
                    diag.Status = "Άνοιξε ✓";
                    return true;

                case DiagnosticFixKind.FlushDnsCache:
                {
                    var res = await ProcessRunner.RunAsync("ipconfig", "/flushdns", 15_000, onLog, ct);
                    diag.Status = res.ExitCode == 0 ? "Καθαρίστηκε ✓" : "Απέτυχε";
                    return res.ExitCode == 0;
                }

                case DiagnosticFixKind.OpenGamingSettings:
                    Process.Start(new ProcessStartInfo("ms-settings:gaming-gamemode") { UseShellExecute = true });
                    diag.Status = "Άνοιξε ✓";
                    return true;

                case DiagnosticFixKind.RunSfcScan:
                    onLog?.Invoke("Άνοιγμα παραθύρου Administrator για: sfc /scannow");
                    await ProcessRunner.RunElevatedWaitAsync("sfc", "/scannow", keepWindowOpen: true);
                    diag.Status = "Ολοκληρώθηκε ✓";
                    return true;

                case DiagnosticFixKind.RunDismRestore:
                    onLog?.Invoke("Άνοιγμα παραθύρου Administrator για: DISM /Online /Cleanup-Image /RestoreHealth");
                    await ProcessRunner.RunElevatedWaitAsync("DISM", "/Online /Cleanup-Image /RestoreHealth", keepWindowOpen: true);
                    diag.Status = "Ολοκληρώθηκε ✓";
                    return true;

                default:
                    return false;
            }
        }
        catch (Exception ex)
        {
            diag.Status = $"Σφάλμα: {ex.Message}";
            onLog?.Invoke($"✗ Σφάλμα διόρθωσης: {ex.Message}");
            return false;
        }
    }
}
