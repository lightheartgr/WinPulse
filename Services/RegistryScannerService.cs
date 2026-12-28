using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using WinPulse.Models;

namespace WinPulse.Services;

public static class RegistryScannerService
{
    private static readonly (RegistryHive Hive, RegistryView View, string SubKey, string HivePrefix)[] UninstallRoots =
    [
        (RegistryHive.LocalMachine, RegistryView.Registry64, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", "HKLM"),
        (RegistryHive.LocalMachine, RegistryView.Registry32, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", "HKLM32"),
        (RegistryHive.CurrentUser,  RegistryView.Registry64, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", "HKCU")
    ];

    public static List<InstalledAppItem> ScanInstalledPrograms()
    {
        var seen = new Dictionary<string, InstalledAppItem>(StringComparer.OrdinalIgnoreCase);

        foreach (var (hive, view, subKeyPath, prefix) in UninstallRoots)
        {
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(hive, view);
                using var uninstallKey = baseKey.OpenSubKey(subKeyPath);
                if (uninstallKey is null) continue;

                foreach (var subName in uninstallKey.GetSubKeyNames())
                {
                    try
                    {
                        using var appKey = uninstallKey.OpenSubKey(subName);
                        if (appKey is null) continue;

                        var displayName = appKey.GetValue("DisplayName")?.ToString()?.Trim();
                        if (string.IsNullOrWhiteSpace(displayName)) continue;

                        // Skip internal system components & Windows hotfix updates
                        if (ConvertToInt(appKey.GetValue("SystemComponent")) == 1) continue;
                        var parentKey = appKey.GetValue("ParentKeyName")?.ToString();
                        if (!string.IsNullOrWhiteSpace(parentKey)) continue;
                        var releaseType = appKey.GetValue("ReleaseType")?.ToString();
                        if (!string.IsNullOrWhiteSpace(releaseType) &&
                            (releaseType.Contains("Update", StringComparison.OrdinalIgnoreCase) ||
                             releaseType.Contains("Hotfix", StringComparison.OrdinalIgnoreCase)))
                            continue;

                        var publisher = appKey.GetValue("Publisher")?.ToString()?.Trim() ?? string.Empty;
                        var version = appKey.GetValue("DisplayVersion")?.ToString()?.Trim() ?? string.Empty;
                        var installLoc = appKey.GetValue("InstallLocation")?.ToString()?.Trim().Trim('"') ?? string.Empty;
                        var uninstallStr = appKey.GetValue("UninstallString")?.ToString()?.Trim() ?? string.Empty;
                        var displayIcon = appKey.GetValue("DisplayIcon")?.ToString()?.Trim() ?? string.Empty;
                        long sizeKb = ConvertToLong(appKey.GetValue("EstimatedSize"));

                        // Check if orphaned (install folder explicitly specified, does not exist, AND uninstaller exe missing)
                        bool isOrphaned = DetectOrphanedEntry(installLoc, uninstallStr, displayIcon);

                        var dedupeKey = $"{displayName}|{version}";
                        if (seen.ContainsKey(dedupeKey)) continue;

                        seen[dedupeKey] = new InstalledAppItem
                        {
                            Name = displayName,
                            Publisher = publisher,
                            Version = version,
                            InstallLocation = installLoc,
                            UninstallString = uninstallStr,
                            RegistryKeyPath = $@"{prefix}\{subKeyPath}\{subName}",
                            EstimatedSizeKb = sizeKb,
                            IsOrphaned = isOrphaned
                        };
                    }
                    catch
                    {
                        // Ignore inaccessible individual registry subkey
                    }
                }
            }
            catch
            {
                // Ignore inaccessible hive
            }
        }

        return seen.Values
            .OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static bool DetectOrphanedEntry(string installLoc, string uninstallStr, string displayIcon)
    {
        // The fix for an orphan deletes its Registry key, so flag only what is certainly gone:
        // 1) the InstallLocation folder no longer exists
        // 2) AND the uninstaller no longer exists (a working uninstaller always means "not orphaned")
        if (!IsCertainlyMissing(installLoc)) return false;

        if (!string.IsNullOrWhiteSpace(uninstallStr))
            return !uninstallStr.Contains("msiexec", StringComparison.OrdinalIgnoreCase)
                && IsCertainlyMissing(ExtractExePath(uninstallStr));

        // No uninstaller registered at all: use the icon file as the second piece of evidence
        return IsCertainlyMissing(ExtractExePath(displayIcon));
    }

    /// <summary>
    /// True only when a full local path is provably absent. An unplugged or locked drive,
    /// or a parent folder we may not read, means "unknown", not "missing".
    /// </summary>
    private static bool IsCertainlyMissing(string? path)
    {
        if (path is null || path.Length < 4 || path[1] != ':') return false;

        try
        {
            if (Directory.Exists(path) || File.Exists(path)) return false;

            var drive = new DriveInfo(path.Substring(0, 1));
            if (drive.DriveType != DriveType.Fixed || !drive.IsReady) return false;

            // Exists() also returns false on "access denied", so make sure the closest existing parent is readable
            var parent = Path.GetDirectoryName(path.TrimEnd('\\'));
            while (parent is not null && !Directory.Exists(parent))
                parent = Path.GetDirectoryName(parent);
            if (parent is null) return false;

            using var entries = Directory.EnumerateFileSystemEntries(parent).GetEnumerator();
            entries.MoveNext();
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string? ExtractExePath(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var expanded = Environment.ExpandEnvironmentVariables(raw.Trim());

        // Quoted path: "C:\Path\app.exe" /args
        if (expanded.StartsWith("\""))
        {
            int endQuote = expanded.IndexOf('"', 1);
            if (endQuote > 1)
            {
                var p = expanded.Substring(1, endQuote - 1);
                return StripIconIndex(p);
            }
        }

        // Unquoted path ending in .exe or .ico
        var m = Regex.Match(expanded, @"^([A-Za-z]:\\[^,]+?\.(?:exe|ico|dll|bat|cmd))", RegexOptions.IgnoreCase);
        if (m.Success) return m.Groups[1].Value;

        return null;
    }

    private static string StripIconIndex(string path)
    {
        int comma = path.LastIndexOf(',');
        return comma > 2 ? path.Substring(0, comma).Trim() : path.Trim();
    }

    public static List<(string Name, string Command, string Scope)> GetStartupEntries()
    {
        var list = new List<(string, string, string)>();
        var targets = new[]
        {
            (RegistryHive.CurrentUser,  @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "Χρήστης"),
            (RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "Σύστημα")
        };

        foreach (var (hive, path, scope) in targets)
        {
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
                using var key = baseKey.OpenSubKey(path);
                if (key is null) continue;
                foreach (var valName in key.GetValueNames())
                {
                    var val = key.GetValue(valName)?.ToString() ?? string.Empty;
                    if (!string.IsNullOrWhiteSpace(valName))
                        list.Add((valName, val, scope));
                }
            }
            catch
            {
                // Ignore
            }
        }

        return list;
    }

    public static bool IsPendingReboot()
    {
        try
        {
            using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using (var cbs = hklm.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending"))
                if (cbs is not null) return true;
            using (var wu = hklm.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired"))
                if (wu is not null) return true;
        }
        catch
        {
            // Ignore
        }
        return false;
    }

    private static string BackupDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinPulse", "RegistryBackup");

    /// <summary>
    /// Exports an uninstall key to a .reg file (double-click restores it). Returns null if the export failed.
    /// </summary>
    public static async Task<string?> BackupUninstallKeyAsync(string registryKeyPath, CancellationToken ct = default)
    {
        try
        {
            // Name the 32-bit branch explicitly so the .reg file restores to the same place
            var key = registryKeyPath.StartsWith(@"HKLM32\SOFTWARE\", StringComparison.OrdinalIgnoreCase)
                ? @"HKLM\SOFTWARE\WOW6432Node\" + registryKeyPath.Substring(@"HKLM32\SOFTWARE\".Length)
                : registryKeyPath;

            Directory.CreateDirectory(BackupDir);
            var keyName = Regex.Replace(key.Substring(key.LastIndexOf('\\') + 1), @"[^\w.-]", "_");
            if (keyName.Length > 60) keyName = keyName.Substring(0, 60);
            var file = Path.Combine(BackupDir, $"{DateTime.Now:yyyyMMdd-HHmmss-fff}-{keyName}.reg");

            var res = await ProcessRunner.RunAsync("reg.exe", $"export \"{key}\" \"{file}\" /y", 15_000, ct: ct);
            return res.ExitCode == 0 && File.Exists(file) && new FileInfo(file).Length > 0 ? file : null;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }

    public static bool TryDeleteUninstallKey(string registryKeyPath, out string error)
    {
        error = string.Empty;
        try
        {
            var parts = registryKeyPath.Split(new[] { '\\' }, 2);
            if (parts.Length != 2)
            {
                error = "Μη έγκυρη διαδρομή Registry.";
                return false;
            }

            var (hive, view) = parts[0] switch
            {
                "HKLM" => (RegistryHive.LocalMachine, RegistryView.Registry64),
                "HKLM32" => (RegistryHive.LocalMachine, RegistryView.Registry32),
                "HKCU" => (RegistryHive.CurrentUser, RegistryView.Registry64),
                _ => throw new InvalidOperationException("Άγνωστο hive")
            };

            var lastSlash = parts[1].LastIndexOf('\\');
            var parentPath = parts[1].Substring(0, lastSlash);
            var childName = parts[1].Substring(lastSlash + 1);

            using var baseKey = RegistryKey.OpenBaseKey(hive, view);
            using var parent = baseKey.OpenSubKey(parentPath, writable: true);
            if (parent is null)
            {
                error = "Δεν βρέθηκε ή χρειάζεται δικαιώματα Administrator.";
                return false;
            }

            parent.DeleteSubKeyTree(childName, throwOnMissingSubKey: false);
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            error = "Απαιτούνται δικαιώματα Administrator για διαγραφή από το HKLM.";
            return false;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private static int ConvertToInt(object? val)
        => val is int i ? i : (int.TryParse(val?.ToString(), out var parsed) ? parsed : 0);

    private static long ConvertToLong(object? val)
        => val is int i ? i : (val is long l ? l : (long.TryParse(val?.ToString(), out var parsed) ? parsed : 0));
}
