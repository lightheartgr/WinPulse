using System.IO;
using Microsoft.Win32;
using WinPulse.Models;

namespace WinPulse.Services;

public static class DiagnosticsService
{
    public static List<DiagnosticItem> Analyze(
        List<UpdateItem> updates,
        List<InstalledAppItem> installedApps,
        List<WinGetInstalledEntry> wgInstalled,
        HashSet<string> chocoInstalled,
        CommandResult winGetSourceResult,
        string? chocoWarning,
        Dictionary<string, bool> availableManagers,
        List<EssentialPackageItem>? essentials = null)
    {
        var items = new List<DiagnosticItem>();

        // 1. Missing Microsoft Store or WinGet (e.g. Windows IoT LTSC)
        if (!availableManagers.GetValueOrDefault("WinGet"))
        {
            items.Add(new DiagnosticItem
            {
                Title = Loc.T("Δεν βρέθηκε το WinGet στο σύστημα", "WinGet is not installed on this system"),
                Description = Loc.T(
                    "Χωρίς το WinGet δεν μπορούν να ελεγχθούν/εγκατασταθούν αυτόματα πακέτα και αναβαθμίσεις.",
                    "Without WinGet, automatic package installation and upgrades are unavailable."),
                Recommendation = Loc.T(
                    "Άνοιξε την καρτέλα «🎮 Πακέτα & Store» και εγκατάστησε το «WinGet / App Installer» με 1 κλικ.",
                    "Open the '🎮 Essentials & Store' tab and install 'WinGet / App Installer' in 1 click."),
                Severity = DiagnosticSeverity.Critical,
                FixKind = DiagnosticFixKind.None
            });
        }

        if (essentials is not null)
        {
            var store = essentials.FirstOrDefault(e => e.Id == "Microsoft.WindowsStore");
            if (store is not null && !store.IsInstalled)
            {
                items.Add(new DiagnosticItem
                {
                    Title = Loc.T("Δεν βρέθηκε το Microsoft Store στο σύστημα", "Microsoft Store not found on this system"),
                    Description = Loc.T(
                        "Αυτή η εγκατάσταση Windows (π.χ. IoT LTSC) δεν διαθέτει το Microsoft Store.",
                        "This Windows edition (e.g. IoT LTSC) does not have Microsoft Store installed."),
                    Recommendation = Loc.T(
                        "Άνοιξε την καρτέλα «🎮 Πακέτα & Store» και επίλεξε εγκατάσταση του Microsoft Store με 1 κλικ.",
                        "Open the '🎮 Essentials & Store' tab and install Microsoft Store in 1 click."),
                    Severity = DiagnosticSeverity.Warning,
                    FixKind = DiagnosticFixKind.None
                });
            }

            var missingGamingList = essentials.Where(e => e.IsGamingCore && !e.IsInstalled).ToList();
            if (missingGamingList.Count > 0)
            {
                var names = string.Join(", ", missingGamingList.Take(4).Select(x => x.Name));
                if (missingGamingList.Count > 4) names += $" (+{missingGamingList.Count - 4})";

                items.Add(new DiagnosticItem
                {
                    Title = missingGamingList.Count == 1
                        ? Loc.T("Λείπει 1 βασικό πακέτο Gaming Runtime", "1 core Gaming Runtime is missing")
                        : Loc.T($"Λείπουν {missingGamingList.Count} βασικά πακέτα Gaming Runtimes", $"{missingGamingList.Count} core Gaming Runtimes are missing"),
                    Description = Loc.T($"Λείπουν: {names}.", $"Missing: {names}."),
                    Recommendation = Loc.T(
                        "Άνοιξε την καρτέλα «🎮 Πακέτα & Store» και πάτα «🎮 Gaming (όσα λείπουν)».",
                        "Open the '🎮 Essentials & Store' tab and click '🎮 Gaming (Missing)'."),
                    Severity = DiagnosticSeverity.Info,
                    FixKind = DiagnosticFixKind.None
                });
            }
        }

        // 2. Chocolatey leftover choco.exe.old
        var chocoOldPath = @"C:\ProgramData\chocolatey\choco.exe.old";
        if (File.Exists(chocoOldPath) || (!string.IsNullOrWhiteSpace(chocoWarning) && chocoWarning.Contains("choco.exe.old", StringComparison.OrdinalIgnoreCase)))
        {
            items.Add(new DiagnosticItem
            {
                Title = Loc.T("Κολλημένο αρχείο Chocolatey (choco.exe.old)", "Stuck Chocolatey file (choco.exe.old)"),
                Description = Loc.T(
                    "Βρέθηκε το παλιό αρχείο 'C:\\ProgramData\\chocolatey\\choco.exe.old' που εμποδίζει το choco να τρέξει χωρίς Administrator.",
                    "Leftover 'C:\\ProgramData\\chocolatey\\choco.exe.old' prevents Chocolatey from running without Administrator privileges."),
                Recommendation = Loc.T(
                    "Διαγραφή του choco.exe.old με δικαιώματα Administrator.",
                    "Delete choco.exe.old as Administrator."),
                Severity = DiagnosticSeverity.Critical,
                FixKind = DiagnosticFixKind.RemoveChocoOldFile,
                ActionLabel = Loc.T("Διαγραφή choco.exe.old (Admin)", "Delete choco.exe.old (Admin)"),
                RequiresAdmin = true
            });
        }

        // 3. WinGet Sources Health (ONLY report if broken or msstore missing!)
        if (availableManagers.GetValueOrDefault("WinGet"))
        {
            var sources = WinGetParser.ParseSourceNames(winGetSourceResult.StdOut);
            if (sources.Count == 0 || !sources.Any(s => s.Equals("winget", StringComparison.OrdinalIgnoreCase)))
            {
                items.Add(new DiagnosticItem
                {
                    Title = Loc.T("Πρόβλημα στις πηγές (sources) του WinGet", "WinGet sources problem detected"),
                    Description = Loc.T(
                        "Δεν βρέθηκε ενεργή η βασική πηγή 'winget' ή η βάση δεδομένων των sources έχει φθαρεί.",
                        "The main 'winget' source is missing or its local cache database is corrupted."),
                    Recommendation = Loc.T(
                        "Επαναφορά (reset) και ανανέωση των sources του WinGet.",
                        "Reset and refresh WinGet sources."),
                    Severity = DiagnosticSeverity.Critical,
                    FixKind = DiagnosticFixKind.WinGetSourceReset,
                    ActionLabel = "Reset WinGet Sources",
                    RequiresAdmin = true
                });
            }
            else if (!sources.Any(s => s.Equals("msstore", StringComparison.OrdinalIgnoreCase)))
            {
                items.Add(new DiagnosticItem
                {
                    Title = Loc.T("Λείπει η πηγή Microsoft Store (msstore) στο WinGet", "Missing Microsoft Store (msstore) source in WinGet"),
                    Description = Loc.T(
                        "Το WinGet δεν ελέγχει αυτή τη στιγμή εφαρμογές του Microsoft Store.",
                        "WinGet is currently not checking Microsoft Store packages."),
                    Recommendation = Loc.T(
                        "Εκτέλεσε reset sources για να επανέλθει το msstore.",
                        "Reset WinGet sources to restore msstore."),
                    Severity = DiagnosticSeverity.Warning,
                    FixKind = DiagnosticFixKind.WinGetSourceReset,
                    ActionLabel = Loc.T("Επαναφορά Sources", "Reset Sources"),
                    RequiresAdmin = true
                });
            }
        }

        // 4. Unknown Version packages in WinGet
        var unknownPkgs = updates.Where(u => u.IsUnknownVersion && u.Source is PackageSource.WinGet or PackageSource.MsStore).ToList();
        if (unknownPkgs.Count > 0)
        {
            var names = string.Join(", ", unknownPkgs.Take(5).Select(p => p.Name));
            if (unknownPkgs.Count > 5) names += $" (+{unknownPkgs.Count - 5})";

            items.Add(new DiagnosticItem
            {
                Title = unknownPkgs.Count == 1
                    ? Loc.T("1 εφαρμογή με «Άγνωστη» (Unknown) έκδοση στο WinGet", "1 app with 'Unknown' version in WinGet")
                    : Loc.T($"{unknownPkgs.Count} εφαρμογές με «Άγνωστη» (Unknown) έκδοση στο WinGet", $"{unknownPkgs.Count} apps with 'Unknown' version in WinGet"),
                Description = Loc.T(
                    $"Εφαρμογή: {names}. Το απλό 'winget upgrade' δεν βλέπει την έκδοσή της στο Registry.",
                    $"App(s): {names}. Plain 'winget upgrade' cannot read the installed version from the Registry."),
                Recommendation = Loc.T(
                    "Αναβάθμισέ την μία φορά με --include-unknown ή πάτα Pin στην καρτέλα Ενημερώσεις αν αναβαθμίζεται μόνη της.",
                    "Upgrade once with --include-unknown, or click Pin in the Updates tab if it self-updates."),
                Severity = DiagnosticSeverity.Warning,
                FixKind = DiagnosticFixKind.UpgradeUnknownViaWinGet,
                ActionLabel = Loc.T("Αναβάθμιση Unknown", "Upgrade Unknown"),
                TargetIds = unknownPkgs.Select(p => p.Id).ToList()
            });
        }

        // 5. Duplicate management (WinGet + Chocolatey)
        var duplicates = installedApps.Where(a => a.ManagerTag == "WinGet + Choco").ToList();
        if (duplicates.Count > 0)
        {
            var dupNames = string.Join(", ", duplicates.Take(5).Select(d => d.Name));
            items.Add(new DiagnosticItem
            {
                Title = duplicates.Count == 1
                    ? Loc.T("1 εφαρμογή ελέγχεται και από WinGet και από Chocolatey", "1 app tracked by both WinGet and Chocolatey")
                    : Loc.T($"{duplicates.Count} εφαρμογές ελέγχονται και από WinGet και από Chocolatey", $"{duplicates.Count} apps tracked by both WinGet and Chocolatey"),
                Description = Loc.T(
                    $"Εντοπίστηκαν: {dupNames}. Αν αναβαθμιστούν από τους δύο managers, μπορεί να προκύψουν διπλές εγκαταστάσεις.",
                    $"Detected: {dupNames}. Updating from both managers may cause duplicate installs."),
                Recommendation = Loc.T(
                    "Προτίμησε να ενημερώνεις κάθε εφαρμογή από έναν μόνο package manager.",
                    "Prefer updating each app from a single package manager."),
                Severity = DiagnosticSeverity.Warning,
                FixKind = DiagnosticFixKind.None
            });
        }

        // 6. Orphaned Registry Uninstall Entries
        var orphans = installedApps.Where(a => a.IsOrphaned).ToList();
        if (orphans.Count > 0)
        {
            var orphanNames = string.Join(", ", orphans.Take(5).Select(o => o.Name));
            if (orphans.Count > 5) orphanNames += $" (+{orphans.Count - 5})";

            items.Add(new DiagnosticItem
            {
                Title = orphans.Count == 1
                    ? Loc.T("1 ορφανή εγγραφή απεγκατάστασης στο Registry", "1 orphaned Registry uninstall entry")
                    : Loc.T($"{orphans.Count} ορφανές εγγραφές απεγκατάστασης στο Registry", $"{orphans.Count} orphaned Registry uninstall entries"),
                Description = Loc.T(
                    $"Εφαρμογές των οποίων ο φάκελος και ο uninstaller δεν υπάρχουν πλέον: {orphanNames}.",
                    $"Entries whose install folder and uninstaller no longer exist: {orphanNames}."),
                Recommendation = Loc.T(
                    "Καθαρισμός των σπασμένων εγγραφών από το Registry (κρατιέται αντίγραφο .reg για επαναφορά).",
                    "Clean broken entries from the Registry (a .reg backup is kept so you can restore them)."),
                Severity = DiagnosticSeverity.Warning,
                FixKind = DiagnosticFixKind.CleanOrphanedRegistry,
                ActionLabel = Loc.T("Καθαρισμός Ορφανών", "Clean Orphans"),
                RequiresAdmin = orphans.Any(o => o.RegistryKeyPath.StartsWith("HKLM")),
                TargetIds = orphans.Select(o => o.RegistryKeyPath).ToList()
            });
        }

        // 7. Pending Reboot check
        if (RegistryScannerService.IsPendingReboot())
        {
            items.Add(new DiagnosticItem
            {
                Title = Loc.T("Εκκρεμεί επανεκκίνηση των Windows", "Windows reboot pending"),
                Description = Loc.T(
                    "Υπάρχουν εκκρεμείς ενημερώσεις συστήματος που περιμένουν restart. Μερικοί installers αποτυγχάνουν μέχρι να γίνει επανεκκίνηση.",
                    "System updates are waiting for a restart. Some installers may fail until rebooted."),
                Recommendation = Loc.T(
                    "Κάνε επανεκκίνηση πριν εγκαταστήσεις μεγάλες αναβαθμίσεις.",
                    "Restart Windows before running major upgrades."),
                Severity = DiagnosticSeverity.Warning,
                FixKind = DiagnosticFixKind.OpenWindowsUpdate,
                ActionLabel = Loc.T("Άνοιγμα Windows Update", "Open Windows Update")
            });
        }

        // 8. System Drive Free Space check
        try
        {
            var sysRoot = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
            var drive = new DriveInfo(sysRoot);
            if (drive.IsReady)
            {
                double freePercent = (double)drive.AvailableFreeSpace / drive.TotalSize * 100.0;
                double freeGb = drive.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0);
                if (freePercent < 15.0 || freeGb < 25.0)
                {
                    items.Add(new DiagnosticItem
                    {
                        Title = Loc.T(
                            $"Χαμηλός ελεύθερος χώρος στον δίσκο {drive.Name} ({freeGb:0.0} GB / {freePercent:0.0}%)",
                            $"Low free space on drive {drive.Name} ({freeGb:0.0} GB / {freePercent:0.0}%)"),
                        Description = Loc.T(
                            "Όταν ο κύριος δίσκος πέφτει κάτω από 15% ελεύθερο χώρο, επιβραδύνονται οι SSD και οι ενημερώσεις.",
                            "When the system drive drops below 15% free space, SSD performance and updates slow down."),
                        Recommendation = Loc.T(
                            "Χρησιμοποίησε την καρτέλα «Καθαρισμός» για να ελευθερώσεις προσωρινά αρχεία και caches.",
                            "Use the 'Cleanup' tab to reclaim temporary files and caches."),
                        Severity = freePercent < 8.0 ? DiagnosticSeverity.Critical : DiagnosticSeverity.Warning,
                        FixKind = DiagnosticFixKind.None
                    });
                }
            }
        }
        catch { }

        // 9. Startup Apps audit (only if unusually high: >= 10)
        var startupApps = RegistryScannerService.GetStartupEntries();
        if (startupApps.Count >= 10)
        {
            items.Add(new DiagnosticItem
            {
                Title = Loc.T(
                    $"Πολλά προγράμματα στην εκκίνηση των Windows ({startupApps.Count} καταχωρήσεις)",
                    $"Many Windows startup programs ({startupApps.Count} entries)"),
                Description = Loc.T(
                    $"Εντοπίστηκαν: {string.Join(", ", startupApps.Take(6).Select(s => s.Name))}{(startupApps.Count > 6 ? "..." : "")}.",
                    $"Detected: {string.Join(", ", startupApps.Take(6).Select(s => s.Name))}{(startupApps.Count > 6 ? "..." : "")}."),
                Recommendation = Loc.T(
                    "Απενεργοποίησε όσα δεν χρειάζεσαι κατά το boot για πιο γρήγορη εκκίνηση.",
                    "Disable unneeded startup entries for faster boot times."),
                Severity = DiagnosticSeverity.Info,
                FixKind = DiagnosticFixKind.OpenTaskManagerStartup,
                ActionLabel = Loc.T("Άνοιγμα Startup Apps", "Open Startup Apps")
            });
        }

        // 10. Game Mode check (ONLY show if explicitly disabled!)
        try
        {
            using var gmKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\GameBar");
            if (gmKey?.GetValue("AutoGameModeEnabled") is int gmVal && gmVal == 0)
            {
                items.Add(new DiagnosticItem
                {
                    Title = Loc.T("Το Windows Game Mode είναι απενεργοποιημένο", "Windows Game Mode is disabled"),
                    Description = Loc.T(
                        "Η ενεργοποίηση του Game Mode περιορίζει background διεργασίες ενώ παίζεις παιχνίδια.",
                        "Enabling Game Mode reduces background interference while playing games."),
                    Recommendation = Loc.T(
                        "Άνοιξε τις ρυθμίσεις Gaming για να το ενεργοποιήσεις.",
                        "Open Gaming Settings to enable it."),
                    Severity = DiagnosticSeverity.Info,
                    FixKind = DiagnosticFixKind.OpenGamingSettings,
                    ActionLabel = Loc.T("Άνοιγμα Game Mode", "Open Game Mode")
                });
            }
        }
        catch { }

        return items
            .OrderByDescending(i => i.Severity)
            .ToList();
    }
}
