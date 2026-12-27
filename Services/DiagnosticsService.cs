using System.IO;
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

        // 0. Check if Microsoft Store or core Gaming Runtimes are missing
        if (essentials is not null)
        {
            var store = essentials.FirstOrDefault(e => e.Id == "Microsoft.WindowsStore");
            if (store is not null && !store.IsInstalled)
            {
                items.Add(new DiagnosticItem
                {
                    Title = Loc.T("Δεν βρέθηκε το Microsoft Store στο σύστημα", "Microsoft Store not found on this system"),
                    Description = Loc.T(
                        "Φαίνεται ότι τα Windows (π.χ. LTSC ή καθαρή έκδοση) δεν έχουν εγκατεστημένο το Microsoft Store.",
                        "This Windows edition (e.g. LTSC or stripped image) does not have Microsoft Store installed."),
                    Recommendation = Loc.T(
                        "Άνοιξε την καρτέλα «🎮 Πακέτα & Store» και επίλεξε εγκατάσταση του Microsoft Store με 1 κλικ.",
                        "Open the '🎮 Essentials & Store' tab and install Microsoft Store in 1 click."),
                    Severity = DiagnosticSeverity.Warning,
                    FixKind = DiagnosticFixKind.None
                });
            }

            var missingGaming = essentials.Count(e => e.IsGamingCore && !e.IsInstalled);
            if (missingGaming > 0)
            {
                items.Add(new DiagnosticItem
                {
                    Title = Loc.T($"Λείπουν {missingGaming} βασικά πακέτα Gaming Runtimes", $"{missingGaming} core Gaming Runtimes are missing"),
                    Description = Loc.T(
                        "Μερικά Visual C++, DirectX, .NET, OpenAL, PhysX ή DirectPlay δεν βρέθηκαν εγκατεστημένα.",
                        "Some Visual C++, DirectX, .NET, OpenAL, PhysX, or DirectPlay runtimes were not detected."),
                    Recommendation = Loc.T(
                        "Άνοιξε την καρτέλα «🎮 Πακέτα & Store» και πάτα «🎮 Gaming (όσα λείπουν)» για να εγκατασταθούν όσα λείπουν.",
                        "Open the '🎮 Essentials & Store' tab and click '🎮 Gaming (Missing)' to install missing runtimes."),
                    Severity = DiagnosticSeverity.Info,
                    FixKind = DiagnosticFixKind.None
                });
            }
        }

        // 1. Chocolatey leftover choco.exe.old
        var chocoOldPath = @"C:\ProgramData\chocolatey\choco.exe.old";
        if (File.Exists(chocoOldPath) || (!string.IsNullOrWhiteSpace(chocoWarning) && chocoWarning.Contains("choco.exe.old", StringComparison.OrdinalIgnoreCase)))
        {
            items.Add(new DiagnosticItem
            {
                Title = Loc.T("Κολλημένο αρχείο Chocolatey (choco.exe.old)", "Stuck Chocolatey file (choco.exe.old)"),
                Description = Loc.T(
                    "Βρέθηκε το παλιό αρχείο 'C:\\ProgramData\\chocolatey\\choco.exe.old' που εμποδίζει το choco να τρέξει χωρίς δικαιώματα Administrator.",
                    "Leftover 'C:\\ProgramData\\chocolatey\\choco.exe.old' prevents Chocolatey from running without Administrator privileges."),
                Recommendation = Loc.T(
                    "Διαγραφή του choco.exe.old με δικαιώματα Administrator ώστε το Chocolatey να ελέγχει κανονικά αναβαθμίσεις.",
                    "Delete choco.exe.old as Administrator so Chocolatey can check updates normally."),
                Severity = DiagnosticSeverity.Critical,
                FixKind = DiagnosticFixKind.RemoveChocoOldFile,
                ActionLabel = Loc.T("Διαγραφή choco.exe.old (Admin)", "Delete choco.exe.old (Admin)"),
                RequiresAdmin = true
            });
        }

        // 2. WinGet Sources Health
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
                        "Εκτελέστε reset sources για να επανέλθει το msstore.",
                        "Reset WinGet sources to restore msstore."),
                    Severity = DiagnosticSeverity.Warning,
                    FixKind = DiagnosticFixKind.WinGetSourceReset,
                    ActionLabel = Loc.T("Επαναφορά Sources", "Reset Sources"),
                    RequiresAdmin = true
                });
            }
            else
            {
                items.Add(new DiagnosticItem
                {
                    Title = Loc.T("Ανανέωση καταλόγου WinGet", "Refresh WinGet catalog"),
                    Description = Loc.T(
                        $"Ενεργές πηγές: {string.Join(", ", sources)}. Περιοδική ανανέωση εξασφαλίζει τις πιο πρόσφατες εκδόσεις.",
                        $"Active sources: {string.Join(", ", sources)}. Periodic refresh ensures the latest versions are detected."),
                    Recommendation = Loc.T(
                        "Εκτέλεση 'winget source update' αν υποψιάζεσαι ότι λείπουν νέες εκδόσεις.",
                        "Run 'winget source update' if you suspect newer versions are missing."),
                    Severity = DiagnosticSeverity.Info,
                    FixKind = DiagnosticFixKind.WinGetSourceUpdate,
                    ActionLabel = Loc.T("Ανανέωση Sources", "Update Sources")
                });
            }
        }

        // 3. Unknown Version packages in WinGet
        var unknownPkgs = updates.Where(u => u.IsUnknownVersion && u.Source is PackageSource.WinGet or PackageSource.MsStore).ToList();
        if (unknownPkgs.Count > 0)
        {
            var names = string.Join(", ", unknownPkgs.Take(5).Select(p => p.Name));
            if (unknownPkgs.Count > 5) names += $" (+{unknownPkgs.Count - 5})";

            items.Add(new DiagnosticItem
            {
                Title = Loc.T(
                    $"{unknownPkgs.Count} εφαρμογές με «Άγνωστη» (Unknown) έκδοση στο WinGet",
                    $"{unknownPkgs.Count} apps with 'Unknown' version in WinGet"),
                Description = Loc.T(
                    $"Εφαρμογές: {names}. Το απλό 'winget upgrade' τις αγνοεί επειδή ο installer τους δεν γράφει σωστά την έκδοση στο Registry.",
                    $"Apps: {names}. Plain 'winget upgrade' skips them because their installer does not register a standard version."),
                Recommendation = Loc.T(
                    "Μπορείς να τις αναβαθμίσεις μία φορά με --include-unknown (ώστε να συγχρονιστούν) ή να τις κάνεις pin αν αναβαθμίζονται μόνες τους.",
                    "Upgrade them once with --include-unknown to resync, or Pin them if they self-update."),
                Severity = DiagnosticSeverity.Warning,
                FixKind = DiagnosticFixKind.UpgradeUnknownViaWinGet,
                ActionLabel = Loc.T("Αναβάθμιση Unknown", "Upgrade Unknown"),
                TargetIds = unknownPkgs.Select(p => p.Id).ToList()
            });
        }

        // 4. Duplicate management (WinGet + Chocolatey)
        var duplicates = installedApps.Where(a => a.ManagerTag == "WinGet + Choco").ToList();
        if (duplicates.Count > 0)
        {
            var dupNames = string.Join(", ", duplicates.Take(5).Select(d => d.Name));
            items.Add(new DiagnosticItem
            {
                Title = Loc.T(
                    $"{duplicates.Count} εφαρμογές ελέγχονται και από WinGet και από Chocolatey",
                    $"{duplicates.Count} apps tracked by both WinGet and Chocolatey"),
                Description = Loc.T(
                    $"Εντοπίστηκαν: {dupNames}. Αν αναβαθμιστούν ταυτόχρονα από τους δύο managers, μπορεί να προκύψουν διπλές εγκαταστάσεις.",
                    $"Detected: {dupNames}. Updating them from both managers may cause duplicate installs."),
                Recommendation = Loc.T(
                    "Προτίμησε να ενημερώνεις κάθε εφαρμογή από έναν μόνο package manager (π.χ. WinGet).",
                    "Prefer updating each app from a single package manager (e.g. WinGet)."),
                Severity = DiagnosticSeverity.Warning,
                FixKind = DiagnosticFixKind.None
            });
        }

        // 5. Orphaned Registry Uninstall Entries
        var orphans = installedApps.Where(a => a.IsOrphaned).ToList();
        if (orphans.Count > 0)
        {
            var orphanNames = string.Join(", ", orphans.Take(5).Select(o => o.Name));
            if (orphans.Count > 5) orphanNames += $" (+{orphans.Count - 5})";

            items.Add(new DiagnosticItem
            {
                Title = Loc.T(
                    $"{orphans.Count} ορφανές εγγραφές απεγκατάστασης στο Registry",
                    $"{orphans.Count} orphaned Registry uninstall entries"),
                Description = Loc.T(
                    $"Εφαρμογές των οποίων ο φάκελος και ο uninstaller δεν υπάρχουν πλέον: {orphanNames}.",
                    $"Entries whose install folder and uninstaller no longer exist: {orphanNames}."),
                Recommendation = Loc.T(
                    "Καθαρισμός των σπασμένων εγγραφών από το Registry ώστε η λίστα εγκατεστημένων προγραμμάτων να είναι καθαρή.",
                    "Clean broken entries from the Registry to keep Installed Apps tidy."),
                Severity = DiagnosticSeverity.Warning,
                FixKind = DiagnosticFixKind.CleanOrphanedRegistry,
                ActionLabel = Loc.T("Καθαρισμός Ορφανών", "Clean Orphans"),
                RequiresAdmin = orphans.Any(o => o.RegistryKeyPath.StartsWith("HKLM")),
                TargetIds = orphans.Select(o => o.RegistryKeyPath).ToList()
            });
        }

        // 6. Unmanaged apps summary
        var unmanagedCount = installedApps.Count(a => !a.IsManaged);
        if (unmanagedCount > 0)
        {
            items.Add(new DiagnosticItem
            {
                Title = Loc.T(
                    $"{unmanagedCount} από τα {installedApps.Count} προγράμματα δεν ελέγχονται από WinGet/Choco",
                    $"{unmanagedCount} of {installedApps.Count} apps are not tracked by WinGet/Choco"),
                Description = Loc.T(
                    "Αυτά τα προγράμματα εγκαταστάθηκαν χειροκίνητα και το απλό 'winget upgrade' δεν τα ενημερώνει.",
                    "These programs were installed manually and plain 'winget upgrade' will not update them."),
                Recommendation = Loc.T(
                    "Άνοιξε την καρτέλα «Όλα τα Προγράμματα» και πάτησε «Εύρεση στο WinGet» σε όποιο πρόγραμμα θέλεις να συνδέσεις/ενημερώσεις.",
                    "Open the 'All Apps' tab and click 'Find in WinGet' on any app you want to match/update."),
                Severity = DiagnosticSeverity.Info,
                FixKind = DiagnosticFixKind.None
            });
        }

        // 7. Pending Reboot check
        if (RegistryScannerService.IsPendingReboot())
        {
            items.Add(new DiagnosticItem
            {
                Title = Loc.T("Εκκρεμεί επανεκκίνηση των Windows", "Windows reboot pending"),
                Description = Loc.T(
                    "Υπάρχουν εκκρεμείς ενημερώσεις συστήματος που περιμένουν restart. Μερικοί installers (MSI/WinGet) αποτυγχάνουν μέχρι να γίνει επανεκκίνηση.",
                    "System updates are waiting for a restart. Some MSI/WinGet installers may fail until rebooted."),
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

        // 9. Startup Apps audit
        var startupApps = RegistryScannerService.GetStartupEntries();
        if (startupApps.Count >= 8)
        {
            items.Add(new DiagnosticItem
            {
                Title = Loc.T(
                    $"Πολλά προγράμματα στην εκκίνηση των Windows ({startupApps.Count} καταχωρήσεις Run)",
                    $"Many Windows startup programs ({startupApps.Count} Run entries)"),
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

        // 10. Quick Network, Gaming & System Health tools
        items.Add(new DiagnosticItem
        {
            Title = Loc.T("Καθαρισμός DNS Cache (ipconfig /flushdns)", "Flush DNS Cache (ipconfig /flushdns)"),
            Description = Loc.T(
                "Επιλύει συχνά προβλήματα σύνδεσης με servers παιχνιδιών, Microsoft Store ή λήψης πακέτων.",
                "Fixes common connection glitches with game servers, Microsoft Store, or package downloads."),
            Recommendation = Loc.T(
                "Ασφαλής, στιγμιαία ανανέωση της προσωρινής μνήμης DNS.",
                "Safe, instant DNS resolver cache reset."),
            Severity = DiagnosticSeverity.Info,
            FixKind = DiagnosticFixKind.FlushDnsCache,
            ActionLabel = "Flush DNS"
        });

        items.Add(new DiagnosticItem
        {
            Title = Loc.T("Ρυθμίσεις Gaming Windows (Game Mode & GPU Scheduling)", "Windows Gaming Settings (Game Mode & GPU Scheduling)"),
            Description = Loc.T(
                "Γρήγορη πρόσβαση στις ρυθμίσεις Game Mode και Hardware-Accelerated GPU Scheduling.",
                "Quick access to Windows Game Mode and Hardware-Accelerated GPU Scheduling."),
            Recommendation = Loc.T(
                "Βεβαιώσου ότι το Game Mode είναι ενεργό για σταθερά FPS.",
                "Make sure Game Mode is enabled for smoother FPS."),
            Severity = DiagnosticSeverity.Info,
            FixKind = DiagnosticFixKind.OpenGamingSettings,
            ActionLabel = Loc.T("Άνοιγμα Game Mode", "Open Game Mode")
        });

        items.Add(new DiagnosticItem
        {
            Title = Loc.T("Έλεγχος ακεραιότητας αρχείων Windows (SFC /scannow)", "Windows System File Checker (SFC /scannow)"),
            Description = Loc.T(
                "Εντοπίζει και επιδιορθώνει κατεστραμμένα αρχεία συστήματος των Windows.",
                "Scans and repairs corrupted Windows system files."),
            Recommendation = Loc.T(
                "Προαιρετικό εργαλείο συντήρησης αν παρατηρείς σφάλματα ή κολλήματα.",
                "Optional maintenance check if you notice system glitches or crashes."),
            Severity = DiagnosticSeverity.Info,
            FixKind = DiagnosticFixKind.RunSfcScan,
            ActionLabel = Loc.T("Εκτέλεση SFC (Admin)", "Run SFC (Admin)"),
            RequiresAdmin = true
        });

        items.Add(new DiagnosticItem
        {
            Title = Loc.T("Επιδιόρθωση εικόνας Windows (DISM /RestoreHealth)", "Windows Image Repair (DISM /RestoreHealth)"),
            Description = Loc.T(
                "Ελέγχει και επιδιορθώνει το Component Store των Windows (χρήσιμο αν αποτυγχάνουν Windows/Store updates).",
                "Checks and repairs the Windows Component Store (helpful when Windows/Store updates fail)."),
            Recommendation = Loc.T(
                "Τρέξε το μόνο αν το SFC βρει σφάλματα ή αν αποτυγχάνουν ενημερώσεις των Windows.",
                "Run only if SFC reports errors or Windows Update fails."),
            Severity = DiagnosticSeverity.Info,
            FixKind = DiagnosticFixKind.RunDismRestore,
            ActionLabel = Loc.T("Εκτέλεση DISM (Admin)", "Run DISM (Admin)"),
            RequiresAdmin = true
        });

        return items
            .OrderByDescending(i => i.Severity)
            .ToList();
    }
}
