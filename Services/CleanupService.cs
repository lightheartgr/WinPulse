using System.IO;
using System.Runtime.InteropServices;
using WinPulse.Models;

namespace WinPulse.Services;

public static class CleanupService
{
    [StructLayout(LayoutKind.Sequential)]
    private struct SHQUERYRBINFO
    {
        public int cbSize;
        public long i64Size;
        public long i64NumItems;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHQueryRecycleBin(string? pszRootPath, ref SHQUERYRBINFO pSHQueryRBInfo);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHEmptyRecycleBin(IntPtr hwnd, string? pszRootPath, uint dwFlags);

    private const uint SHERB_NOCONFIRMATION = 0x00000001;
    private const uint SHERB_NOPROGRESSUI = 0x00000002;
    private const uint SHERB_NOSOUND = 0x00000004;

    public static List<CleanupItem> ScanCleanupTargets(CancellationToken ct = default)
    {
        var temp = Path.GetTempPath();
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var progData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);

        var targets = new List<CleanupItem>
        {
            new()
            {
                Id = "winget-cache",
                Name = Loc.T("Προσωρινοί Installers του WinGet", "WinGet Temp Installers"),
                Description = Loc.T("Παλιά αρχεία .exe/.msi που κατέβασε το WinGet και ξέμειναν στο Temp.", "Leftover .exe/.msi installers downloaded by WinGet in Temp."),
                Paths = [Path.Combine(temp, "WinGet"), Path.Combine(localAppData, "Packages", "Microsoft.DesktopAppInstaller_8wekyb3d8bbwe", "TempState")],
                SafetyTag = Loc.T("Πολύ ασφαλές", "Very Safe"),
                IsSelected = true
            },
            new()
            {
                Id = "user-temp",
                Name = Loc.T("Προσωρινά αρχεία χρήστη (%TEMP%)", "User Temporary Files (%TEMP%)"),
                Description = Loc.T("Προσωρινά αρχεία εφαρμογών (όσα χρησιμοποιούνται αυτή τη στιγμή παραλείπονται αυτόματα).", "App temporary files (in-use files are skipped automatically)."),
                Paths = [temp],
                SafetyTag = Loc.T("Ασφαλές", "Safe"),
                IsSelected = true
            },
            new()
            {
                Id = "choco-cache",
                Name = Loc.T("Cache & Logs του Chocolatey", "Chocolatey Cache & Logs"),
                Description = Loc.T("Προσωρινά πακέτα λήψης και παλιά logs του Chocolatey.", "Temporary Chocolatey downloads and old log files."),
                Paths = [Path.Combine(temp, "chocolatey"), Path.Combine(progData, "chocolatey", "logs")],
                SafetyTag = Loc.T("Ασφαλές", "Safe"),
                IsSelected = true
            },
            new()
            {
                Id = "crash-dumps",
                Name = Loc.T("Windows Crash Dumps & Error Reports", "Windows Crash Dumps & Error Reports"),
                Description = Loc.T("Αναφορές σφαλμάτων και dumps εφαρμογών που έχουν κρασάρει στο παρελθόν.", "Old Windows Error Reporting archives and app crash dumps."),
                Paths = [Path.Combine(localAppData, "CrashDumps"), Path.Combine(progData, "Microsoft", "Windows", "WER", "ReportArchive"), Path.Combine(progData, "Microsoft", "Windows", "WER", "ReportQueue")],
                SafetyTag = Loc.T("Ασφαλές", "Safe"),
                IsSelected = true
            },
            new()
            {
                Id = "npm-cache",
                Name = Loc.T("Cache του npm", "npm Cache"),
                Description = Loc.T("Αποθηκευμένα πακέτα του npm cache (_cacache). Καθαρίζεται με ασφάλεια.", "Cached npm packages (_cacache). Safe to clean."),
                Paths = [Path.Combine(localAppData, "npm-cache")],
                Kind = CleanupKind.NpmCacheClean,
                SafetyTag = Loc.T("Ασφαλές (Dev)", "Safe (Dev)"),
                IsSelected = false
            },
            new()
            {
                Id = "pip-cache",
                Name = Loc.T("Cache του Python pip", "Python pip Cache"),
                Description = Loc.T("Αποθηκευμένα wheels/packages της Python στο pip cache.", "Cached Python wheels and downloaded packages."),
                Paths = [Path.Combine(localAppData, "pip", "cache")],
                Kind = CleanupKind.PipCachePurge,
                SafetyTag = Loc.T("Ασφαλές (Dev)", "Safe (Dev)"),
                IsSelected = false
            },
            new()
            {
                Id = "windows-temp",
                Name = Loc.T("Προσωρινά αρχεία Windows (C:\\Windows\\Temp)", "Windows Temp (C:\\Windows\\Temp)"),
                Description = Loc.T("Προσωρινά αρχεία συστήματος. Χρειάζεται δικαιώματα Administrator για πλήρη καθαρισμό.", "System temp files. Needs Administrator for full cleanup."),
                Paths = [Path.Combine(winDir, "Temp")],
                RequiresAdmin = true,
                SafetyTag = Loc.T("Χρειάζεται Admin", "Needs Admin"),
                IsSelected = false
            },
            new()
            {
                Id = "delivery-opt",
                Name = "Windows Delivery Optimization Cache",
                Description = Loc.T("Παλιά κομμάτια ενημερώσεων των Windows που αποθηκεύτηκαν για διανομή.", "Old Windows Update peer-to-peer delivery chunks."),
                Paths = [Path.Combine(winDir, "ServiceProfiles", "NetworkService", "AppData", "Local", "Microsoft", "Windows", "DeliveryOptimization", "Cache")],
                RequiresAdmin = true,
                SafetyTag = Loc.T("Χρειάζεται Admin", "Needs Admin"),
                IsSelected = false
            },
            new()
            {
                Id = "wu-download",
                Name = "Windows Update Download Cache",
                Description = Loc.T("Κατεβασμένα αρχεία παλιών ενημερώσεων των Windows (SoftwareDistribution\\Download).", "Downloaded Windows Update packages in SoftwareDistribution\\Download."),
                Paths = [Path.Combine(winDir, "SoftwareDistribution", "Download")],
                RequiresAdmin = true,
                SafetyTag = Loc.T("Χρειάζεται Admin", "Needs Admin"),
                IsSelected = false
            },
            new()
            {
                Id = "shader-cache",
                Name = "GPU Shader Cache (DirectX / NVIDIA / AMD)",
                Description = Loc.T("Αποθηκευμένα shaders παιχνιδιών. Ο καθαρισμός βοηθά αν έχεις stuttering μετά από GPU driver update.", "Cached game shaders. Cleaning helps resolve stutter after GPU driver updates."),
                Paths =
                [
                    Path.Combine(localAppData, "D3DSCache"),
                    Path.Combine(localAppData, "NVIDIA", "DXCache"),
                    Path.Combine(localAppData, "NVIDIA", "GLCache"),
                    Path.Combine(localAppData, "AMD", "DxCache")
                ],
                SafetyTag = Loc.T("Για Gamers (Opt-in)", "Gamers (Opt-in)"),
                IsSelected = false
            },
            new()
            {
                Id = "recycle-bin",
                Name = Loc.T("Κάδος Ανακύκλωσης (Recycle Bin)", "Recycle Bin"),
                Description = Loc.T("Άδειασμα των διαγραμμένων αρχείων στον Κάδο Ανακύκλωσης.", "Empty deleted files in the Windows Recycle Bin."),
                Kind = CleanupKind.RecycleBin,
                SafetyTag = Loc.T("Έλεγξε πριν αδειάσεις", "Review first"),
                IsSelected = false
            }
        };

        var results = new List<CleanupItem>();
        foreach (var item in targets)
        {
            ct.ThrowIfCancellationRequested();

            if (item.Kind == CleanupKind.RecycleBin)
            {
                var (rbSize, rbCount) = QueryRecycleBin();
                item.SizeBytes = rbSize;
                item.FileCount = rbCount;
                results.Add(item);
                continue;
            }

            // Skip dev caches if folder doesn't exist at all
            if (item.Id is "npm-cache" or "pip-cache" or "choco-cache" && !item.Paths.Any(Directory.Exists))
                continue;

            long totalBytes = 0;
            int totalFiles = 0;

            foreach (var p in item.Paths.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!Directory.Exists(p)) continue;
                var (b, c) = MeasureDirectorySafe(p, excludeSubDir: item.Id == "user-temp" ? Path.Combine(temp, "WinGet") : null, ct);
                totalBytes += b;
                totalFiles += c;
            }

            item.SizeBytes = totalBytes;
            item.FileCount = totalFiles;
            if (totalBytes == 0) item.IsSelected = false;
            results.Add(item);
        }

        return results.OrderByDescending(r => r.SizeBytes).ToList();
    }

    public static async Task<(long FreedBytes, int DeletedFiles, int SkippedFiles)> CleanItemsAsync(
        IEnumerable<CleanupItem> items,
        Action<string>? onLog = null,
        Action<int, int, string>? onProgress = null,
        CancellationToken ct = default)
    {
        var list = items.ToList();
        int total = list.Count;
        int current = 0;
        long totalFreed = 0;
        int totalDeleted = 0;
        int totalSkipped = 0;

        foreach (var item in list)
        {
            ct.ThrowIfCancellationRequested();
            onProgress?.Invoke(current, total, $"Καθαρισμός ({current + 1}/{total}): {item.Name}...");
            item.Status = "Καθαρισμός...";
            onLog?.Invoke($"[Καθαρισμός] ({current + 1}/{total}) {item.Name}...");

            try
            {
                if (item.Kind == CleanupKind.RecycleBin)
                {
                    var before = item.SizeBytes;
                    int hr = SHEmptyRecycleBin(IntPtr.Zero, null, SHERB_NOCONFIRMATION | SHERB_NOPROGRESSUI | SHERB_NOSOUND);
                    if (hr == 0 || hr == unchecked((int)0x8000FFFF))
                    {
                        totalFreed += before;
                        totalDeleted += item.FileCount;
                        item.SizeBytes = 0;
                        item.FileCount = 0;
                        item.Status = "Καθαρίστηκε ✓";
                    }
                    else
                    {
                        item.Status = "Παραλείφθηκε";
                    }
                    continue;
                }

                if (item.Kind == CleanupKind.NpmCacheClean && ProcessRunner.CommandExists("npm"))
                {
                    var before = item.SizeBytes;
                    var res = await ProcessRunner.RunAsync("npm", "cache clean --force", 45_000, onLog, ct);
                    if (res.ExitCode == 0)
                    {
                        totalFreed += before;
                        item.SizeBytes = 0;
                        item.Status = "Καθαρίστηκε ✓";
                        continue;
                    }
                }

                if (item.Kind == CleanupKind.PipCachePurge && ProcessRunner.CommandExists("pip"))
                {
                    var before = item.SizeBytes;
                    var res = await ProcessRunner.RunAsync("pip", "cache purge", 45_000, onLog, ct);
                    if (res.ExitCode == 0)
                    {
                        totalFreed += before;
                        item.SizeBytes = 0;
                        item.Status = "Καθαρίστηκε ✓";
                        continue;
                    }
                }

                // Standard safe directory file cleanup
                long itemFreed = 0;
                int itemDeleted = 0;
                int itemSkipped = 0;

                await Task.Run(() =>
                {
                    foreach (var dir in item.Paths.Distinct(StringComparer.OrdinalIgnoreCase))
                    {
                        if (!Directory.Exists(dir)) continue;
                        var (f, d, s) = CleanDirectorySafe(dir, ct);
                        itemFreed += f;
                        itemDeleted += d;
                        itemSkipped += s;
                    }
                }, ct);

                totalFreed += itemFreed;
                totalDeleted += itemDeleted;
                totalSkipped += itemSkipped;

                // Re-measure remaining
                long remaining = 0;
                foreach (var dir in item.Paths.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    if (!Directory.Exists(dir)) continue;
                    remaining += MeasureDirectorySafe(dir, null, ct).Bytes;
                }
                item.SizeBytes = remaining;
                item.Status = itemDeleted > 0
                    ? $"Ελευθερώθηκαν {CleanupItem.FormatBytes(itemFreed)}" + (itemSkipped > 0 ? $" ({itemSkipped} σε χρήση)" : " ✓")
                    : (itemSkipped > 0 ? $"Απαιτεί Admin / σε χρήση ({itemSkipped})" : "Ήδη καθαρό");
            }
            catch (Exception ex)
            {
                item.Status = $"Σφάλμα: {ex.Message}";
                onLog?.Invoke($"[Σφάλμα] {item.Name}: {ex.Message}");
            }

            current++;
            onProgress?.Invoke(current, total, $"Καθαρίστηκαν {current}/{total} κατηγορίες");
        }

        return (totalFreed, totalDeleted, totalSkipped);
    }

    private static (long Bytes, int Count) QueryRecycleBin()
    {
        try
        {
            var info = new SHQUERYRBINFO { cbSize = Marshal.SizeOf<SHQUERYRBINFO>() };
            if (SHQueryRecycleBin(null, ref info) == 0)
                return (info.i64Size, (int)Math.Min(info.i64NumItems, int.MaxValue));
        }
        catch { }
        return (0, 0);
    }

    private static (long Bytes, int Count) MeasureDirectorySafe(string root, string? excludeSubDir, CancellationToken ct)
    {
        long bytes = 0;
        int count = 0;
        var stack = new Stack<string>();
        stack.Push(root);

        while (stack.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            var current = stack.Pop();
            if (!string.IsNullOrEmpty(excludeSubDir) &&
                current.Equals(excludeSubDir, StringComparison.OrdinalIgnoreCase))
                continue;

            try
            {
                foreach (var file in Directory.EnumerateFiles(current))
                {
                    try
                    {
                        var fi = new FileInfo(file);
                        if ((fi.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                        bytes += fi.Length;
                        count++;
                    }
                    catch { }
                }

                foreach (var dir in Directory.EnumerateDirectories(current))
                {
                    try
                    {
                        var di = new DirectoryInfo(dir);
                        if ((di.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                        stack.Push(dir);
                    }
                    catch { }
                }
            }
            catch { }
        }

        return (bytes, count);
    }

    private static (long Freed, int Deleted, int Skipped) CleanDirectorySafe(string root, CancellationToken ct)
    {
        long freed = 0;
        int deleted = 0;
        int skipped = 0;

        // Avoid deleting WinPulse's own running directory just in case
        var selfDir = AppContext.BaseDirectory.TrimEnd('\\');

        void Walk(string dir, bool isRoot)
        {
            ct.ThrowIfCancellationRequested();
            if (dir.TrimEnd('\\').Equals(selfDir, StringComparison.OrdinalIgnoreCase)) return;

            IEnumerable<string> files;
            try { files = Directory.EnumerateFiles(dir); }
            catch { skipped++; return; }

            foreach (var file in files)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    var fi = new FileInfo(file);
                    if ((fi.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    // Skip files modified in the last 2 minutes (likely in active use)
                    if ((DateTime.UtcNow - fi.LastWriteTimeUtc).TotalMinutes < 2)
                    {
                        skipped++;
                        continue;
                    }
                    long len = fi.Length;
                    if (fi.IsReadOnly) fi.IsReadOnly = false;
                    fi.Delete();
                    freed += len;
                    deleted++;
                }
                catch
                {
                    skipped++;
                }
            }

            IEnumerable<string> subDirs;
            try { subDirs = Directory.EnumerateDirectories(dir); }
            catch { return; }

            foreach (var sub in subDirs)
            {
                try
                {
                    var di = new DirectoryInfo(sub);
                    if ((di.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    Walk(sub, isRoot: false);
                    if (!Directory.EnumerateFileSystemEntries(sub).Any())
                        di.Delete(false);
                }
                catch { }
            }
        }

        Walk(root, isRoot: true);
        return (freed, deleted, skipped);
    }
}
