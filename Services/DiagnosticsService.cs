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
                    Title = "Δεν βρέθηκε το Microsoft Store στο σύστημα",
                    Description = "Φαίνεται ότι τα Windows (π.χ. LTSC ή καθαρή έκδοση) δεν έχουν εγκατεστημένο το Microsoft Store.",
                    Recommendation = "Άνοιξε την καρτέλα «🎮 Πακέτα & Store» και επίλεξε εγκατάσταση του Microsoft Store με 1 κλικ.",
                    Severity = DiagnosticSeverity.Warning,
                    FixKind = DiagnosticFixKind.None
                });
            }

            var missingGaming = essentials.Count(e => e.IsGamingCore && !e.IsInstalled);
            if (missingGaming > 0)
            {
                items.Add(new DiagnosticItem
                {
                    Title = $"Λείπουν {missingGaming} βασικά πακέτα Gaming Runtimes",
                    Description = "Μερικά Visual C++, DirectX, .NET, OpenAL, PhysX ή DirectPlay δεν βρέθηκαν εγκατεστημένα.",
                    Recommendation = "Άνοιξε την καρτέλα «🎮 Πακέτα & Store» και πάτα «Επιλογή Όλων για Παιχνίδια (AIO)» για να εγκατασταθούν όσα λείπουν.",
                    Severity = DiagnosticSeverity.Info,
                    FixKind = DiagnosticFixKind.None
                });
            }
        }

        // 1. Chocolatey leftover choco.exe.old / access issue (very common on Windows!)
        var chocoOldPath = @"C:\ProgramData\chocolatey\choco.exe.old";
        if (File.Exists(chocoOldPath) || (!string.IsNullOrWhiteSpace(chocoWarning) && chocoWarning.Contains("choco.exe.old", StringComparison.OrdinalIgnoreCase)))
        {
            items.Add(new DiagnosticItem
            {
                Title = "Κολλημένο αρχείο Chocolatey (choco.exe.old)",
                Description = "Βρέθηκε το παλιό αρχείο 'C:\\ProgramData\\chocolatey\\choco.exe.old' που εμποδίζει το choco να τρέξει χωρίς δικαιώματα Administrator.",
                Recommendation = "Διαγραφή του choco.exe.old με δικαιώματα Administrator ώστε το Chocolatey να ελέγχει κανονικά αναβαθμίσεις.",
                Severity = DiagnosticSeverity.Critical,
                FixKind = DiagnosticFixKind.RemoveChocoOldFile,
                ActionLabel = "Διαγραφή choco.exe.old (Admin)",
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
                    Title = "Πρόβλημα στις πηγές (sources) του WinGet",
                    Description = "Δεν βρέθηκε ενεργή η βασική πηγή 'winget' ή η βάση δεδομένων των sources έχει φθαρεί.",
                    Recommendation = "Επαναφορά (reset) και ανανέωση των sources του WinGet.",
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
                    Title = "Λείπει η πηγή Microsoft Store (msstore) στο WinGet",
                    Description = "Το WinGet δεν ελέγχει αυτή τη στιγμή εφαρμογές του Microsoft Store.",
                    Recommendation = "Εκτελέστε reset sources για να επανέλθει το msstore.",
                    Severity = DiagnosticSeverity.Warning,
                    FixKind = DiagnosticFixKind.WinGetSourceReset,
                    ActionLabel = "Επαναφορά Sources",
                    RequiresAdmin = true
                });
            }
            else
            {
                items.Add(new DiagnosticItem
                {
                    Title = "Ανανέωση καταλόγου WinGet",
                    Description = $"Ενεργές πηγές: {string.Join(", ", sources)}. Περιοδική ανανέωση εξασφαλίζει τις πιο πρόσφατες εκδόσεις.",
                    Recommendation = "Εκτέλεση 'winget source update' αν υποψιάζεσαι ότι λείπουν νέες εκδόσεις.",
                    Severity = DiagnosticSeverity.Info,
                    FixKind = DiagnosticFixKind.WinGetSourceUpdate,
                    ActionLabel = "Ανανέωση Sources"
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
                Title = $"{unknownPkgs.Count} εφαρμογές με «Άγνωστη» (Unknown) έκδοση στο WinGet",
                Description = $"Εφαρμογές: {names}. Το απλό 'winget upgrade' τις αγνοεί επειδή ο installer τους δεν γράφει σωστά την έκδοση στο Registry.",
                Recommendation = "Μπορείς να τις αναβαθμίσεις μία φορά με --include-unknown (ώστε να συγχρονιστούν) ή να τις κάνεις pin αν αναβαθμίζονται μόνες τους (π.χ. launchers).",
                Severity = DiagnosticSeverity.Warning,
                FixKind = DiagnosticFixKind.UpgradeUnknownViaWinGet,
                ActionLabel = "Αναβάθμιση Unknown",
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
                Title = $"{duplicates.Count} εφαρμογές ελέγχονται και από WinGet και από Chocolatey",
                Description = $"Εντοπίστηκαν: {dupNames}. Αν αναβαθμιστούν ταυτόχρονα από τους δύο managers, μπορεί να προκύψουν διπλές εγκαταστάσεις.",
                Recommendation = "Προτίμησε να ενημερώνεις κάθε εφαρμογή από έναν μόνο package manager (π.χ. WinGet).",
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
                Title = $"{orphans.Count} ορφανές εγγραφές απεγκατάστασης στο Registry",
                Description = $"Εφαρμογές των οποίων ο φάκελος και ο uninstaller δεν υπάρχουν πλέον: {orphanNames}.",
                Recommendation = "Καθαρισμός των σπασμένων εγγραφών από το Registry ώστε η λίστα εγκατεστημένων προγραμμάτων να είναι καθαρή.",
                Severity = DiagnosticSeverity.Warning,
                FixKind = DiagnosticFixKind.CleanOrphanedRegistry,
                ActionLabel = "Καθαρισμός Ορφανών",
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
                Title = $"{unmanagedCount} από τα {installedApps.Count} προγράμματα δεν ελέγχονται από WinGet/Choco",
                Description = "Αυτά τα προγράμματα εγκαταστάθηκαν χειροκίνητα και το απλό 'winget upgrade' δεν τα ενημερώνει.",
                Recommendation = "Άνοιξε την καρτέλα «Όλα τα Προγράμματα» και πάτησε «Εύρεση στο WinGet» σε όποιο πρόγραμμα θέλεις να συνδέσεις/ενημερώσεις.",
                Severity = DiagnosticSeverity.Info,
                FixKind = DiagnosticFixKind.None
            });
        }

        // 7. Pending Reboot check
        if (RegistryScannerService.IsPendingReboot())
        {
            items.Add(new DiagnosticItem
            {
                Title = "Εκκρεμεί επανεκκίνηση των Windows",
                Description = "Υπάρχουν εκκρεμείς ενημερώσεις συστήματος που περιμένουν restart. Μερικοί installers (MSI/WinGet) αποτυγχάνουν μέχρι να γίνει επανεκκίνηση.",
                Recommendation = "Κάνε επανεκκίνηση πριν εγκαταστήσεις μεγάλες αναβαθμίσεις.",
                Severity = DiagnosticSeverity.Warning,
                FixKind = DiagnosticFixKind.OpenWindowsUpdate,
                ActionLabel = "Άνοιγμα Windows Update"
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
                        Title = $"Χαμηλός ελεύθερος χώρος στον δίσκο {drive.Name} ({freeGb:0.0} GB / {freePercent:0.0}%)",
                        Description = "Όταν ο κύριος δίσκος πέφτει κάτω από 15% ελεύθερο χώρο, επιβραδύνονται οι SSD και οι ενημερώσεις.",
                        Recommendation = "Χρησιμοποίησε την καρτέλα «Καθαρισμός» για να ελευθερώσεις προσωρινά αρχεία και caches.",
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
                Title = $"Πολλά προγράμματα στην εκκίνηση των Windows ({startupApps.Count} καταχωρήσεις Run)",
                Description = $"Εντοπίστηκαν: {string.Join(", ", startupApps.Take(6).Select(s => s.Name))}{(startupApps.Count > 6 ? "..." : "")}.",
                Recommendation = "Απενεργοποίησε όσα δεν χρειάζεσαι κατά το boot από τον Task Manager για πιο γρήγορη εκκίνηση.",
                Severity = DiagnosticSeverity.Info,
                FixKind = DiagnosticFixKind.OpenTaskManagerStartup,
                ActionLabel = "Άνοιγμα Startup Apps"
            });
        }

        // 10. Quick Network & Gaming Tools + System Health Checks (SFC / DISM)
        items.Add(new DiagnosticItem
        {
            Title = "Καθαρισμός DNS Cache (ipconfig /flushdns)",
            Description = "Επιλύει συχνά προβλήματα σύνδεσης με servers παιχνιδιών, Microsoft Store ή λήψης πακέτων.",
            Recommendation = "Ασφαλής, στιγμιαία ανανέωση της προσωρινής μνήμης DNS.",
            Severity = DiagnosticSeverity.Info,
            FixKind = DiagnosticFixKind.FlushDnsCache,
            ActionLabel = "Flush DNS"
        });

        items.Add(new DiagnosticItem
        {
            Title = "Ρυθμίσεις Gaming Windows (Game Mode & GPU Scheduling)",
            Description = "Γρήγορη πρόσβαση στις ρυθμίσεις Game Mode και Hardware-Accelerated GPU Scheduling.",
            Recommendation = "Βεβαιώσου ότι το Game Mode είναι ενεργό για σταθερά FPS.",
            Severity = DiagnosticSeverity.Info,
            FixKind = DiagnosticFixKind.OpenGamingSettings,
            ActionLabel = "Άνοιγμα Game Mode"
        });

        items.Add(new DiagnosticItem
        {
            Title = "Έλεγχος ακεραιότητας αρχείων Windows (SFC /scannow)",
            Description = "Εντοπίζει και επιδιορθώνει κατεστραμμένα αρχεία συστήματος των Windows.",
            Recommendation = "Προαιρετικό εργαλείο συντήρησης αν παρατηρείς σφάλματα ή κολλήματα.",
            Severity = DiagnosticSeverity.Info,
            FixKind = DiagnosticFixKind.RunSfcScan,
            ActionLabel = "Εκτέλεση SFC (Admin)",
            RequiresAdmin = true
        });

        items.Add(new DiagnosticItem
        {
            Title = "Επιδιόρθωση εικόνας Windows (DISM /RestoreHealth)",
            Description = "Ελέγχει και επιδιορθώνει το Component Store των Windows (χρήσιμο αν αποτυγχάνουν Windows/Store updates).",
            Recommendation = "Τρέξε το μόνο αν το SFC βρει σφάλματα ή αν αποτυγχάνουν ενημερώσεις των Windows.",
            Severity = DiagnosticSeverity.Info,
            FixKind = DiagnosticFixKind.RunDismRestore,
            ActionLabel = "Εκτέλεση DISM (Admin)",
            RequiresAdmin = true
        });

        return items
            .OrderByDescending(i => i.Severity)
            .ToList();
    }
}
