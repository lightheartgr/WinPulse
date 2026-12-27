using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using WinPulse.Models;
using WinPulse.Services;

namespace WinPulse;

public partial class MainWindow : Window
{
    private readonly UpdateScannerService _scanner = new();
    private List<UpdateItem> _allUpdates = new();
    private List<InstalledAppItem> _allInstalled = new();
    private List<DiagnosticItem> _allDiagnostics = new();
    private List<CleanupItem> _allCleanup = new();
    private List<EssentialPackageItem> _allEssentials = new();

    private bool _isBusy;
    private bool _weeklyEnabled;

    public MainWindow()
    {
        InitializeComponent();

        SourceInitialized += (_, _) => NativeThemeHelper.ApplyDarkTitleBar(this);
        Loaded += MainWindow_Loaded;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        UpdateAdminBadge();
        await RefreshSchedulerBadgeAsync();
        await RunScanAsync();
    }

    private void UpdateAdminBadge()
    {
        bool isAdmin = ProcessRunner.IsAdministrator();
        TxtAdminStatus.Text = isAdmin ? "🛡 Administrator ✓" : "🛡 Εκκίνηση ως Admin";
        BtnAdmin.IsEnabled = !isAdmin;
    }

    private async Task RefreshSchedulerBadgeAsync()
    {
        _weeklyEnabled = await SchedulerService.IsWeeklyCheckEnabledAsync();
        TxtSchedulerStatus.Text = _weeklyEnabled
            ? "🔔 Εβδομαδιαία Ειδοποίηση: ON"
            : "🔕 Εβδομαδιαία Ειδοποίηση: OFF";
    }

    private void SetBusy(bool busy, string status, bool indeterminate = true)
    {
        _isBusy = busy;
        BtnScan.IsEnabled = !busy;
        BtnRunUpdates.IsEnabled = !busy;
        BtnRunCleanup.IsEnabled = !busy;
        if (BtnInstallEssentials is not null) BtnInstallEssentials.IsEnabled = !busy;

        ProgressPanel.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        ProgressBar.IsIndeterminate = busy && indeterminate;
        if (busy && indeterminate)
        {
            TxtProgressAction.Text = status;
            TxtProgressPercent.Text = "";
        }
        else if (!busy)
        {
            ProgressBar.Value = 0;
            TxtProgressPercent.Text = "";
        }

        TxtStatus.Text = status;
    }

    private void ReportStepProgress(int completed, int total, string message)
    {
        Dispatcher.InvokeAsync(() =>
        {
            ProgressPanel.Visibility = Visibility.Visible;
            ProgressBar.IsIndeterminate = false;
            ProgressBar.Maximum = Math.Max(1, total);
            ProgressBar.Value = Math.Min(completed, total);
            int pct = total > 0 ? (int)Math.Round(completed * 100.0 / total) : 0;
            TxtProgressAction.Text = message;
            TxtProgressPercent.Text = $"{completed}/{total} ({pct}%)";
            TxtStatus.Text = message;
        });
    }

    private void AppendLog(string line)
    {
        if (string.IsNullOrWhiteSpace(line)) return;
        Dispatcher.InvokeAsync(() =>
        {
            TxtLogs.AppendText(line + Environment.NewLine);
            TxtLogs.ScrollToEnd();
        });
    }

    private async Task RunScanAsync()
    {
        if (_isBusy) return;
        SetBusy(true, "Γίνεται παράλληλη σάρωση προγραμμάτων, managers, Registry και καθαρισμού...");
        AppendLog($"=== Νέα σάρωση ({DateTime.Now:HH:mm:ss}) ===");

        try
        {
            var result = await _scanner.RunFullScanAsync(msg => Dispatcher.InvokeAsync(() => TxtStatus.Text = msg));

            _allUpdates = result.Updates;
            _allInstalled = result.InstalledApps;
            _allDiagnostics = result.Diagnostics;
            _allCleanup = result.CleanupItems;
            _allEssentials = result.Essentials;

            ApplyUpdatesFilter();
            ApplyAppsFilter();
            ApplyEssentialsFilter();
            DiagnosticsList.ItemsSource = new ObservableCollection<DiagnosticItem>(_allDiagnostics);
            CleanupList.ItemsSource = new ObservableCollection<CleanupItem>(_allCleanup);
            UpdateCleanupSelectedLabel();

            // Update KPIs
            int unknownCount = _allUpdates.Count(u => u.IsUnknownVersion);
            KpiUpdates.Text = _allUpdates.Count.ToString();
            KpiUpdatesSub.Text = unknownCount > 0 ? $"({unknownCount} με Unknown έκδοση)" : "Όλες έτοιμες για ενημέρωση";

            int unmanaged = _allInstalled.Count(a => !a.IsManaged);
            KpiInstalled.Text = _allInstalled.Count.ToString();
            KpiInstalledSub.Text = $"{_allInstalled.Count - unmanaged} με Manager • {unmanaged} χωρίς";

            int issueCount = _allDiagnostics.Count(d => d.Severity != DiagnosticSeverity.Info);
            KpiDiagnostics.Text = issueCount.ToString();
            KpiDiagnosticsSub.Text = $"{_allDiagnostics.Count} συνολικές προτάσεις";

            long totalCleanBytes = _allCleanup.Sum(c => c.SizeBytes);
            KpiCleanup.Text = CleanupItem.FormatBytes(totalCleanBytes);
            KpiCleanupSub.Text = $"{_allCleanup.Count(c => c.SizeBytes > 0)} κατηγορίες με αρχεία";

            // Tab headers with live counters
            TabUpdates.Header = $"⬆ Ενημερώσεις ({_allUpdates.Count})";
            TabInstalled.Header = $"📦 Όλα τα Προγράμματα ({_allInstalled.Count})";
            TabDiagnostics.Header = $"🛠 Διορθώσεις ({_allDiagnostics.Count})";
            TabCleanup.Header = $"🧹 Καθαρισμός ({CleanupItem.FormatBytes(totalCleanBytes)})";
            int missingGaming = _allEssentials.Count(x => x.IsGamingCore && !x.IsInstalled);
            TabEssentials.Header = missingGaming > 0 ? $"🎮 Πακέτα & Store ({missingGaming} λείπουν)" : "🎮 Πακέτα & Store ✓";

            var activeMgrs = result.AvailableManagers.Where(kv => kv.Value).Select(kv => kv.Key);
            TxtManagers.Text = "Ενεργοί: " + string.Join(", ", activeMgrs);

            foreach (var warn in result.Warnings)
                AppendLog($"[Προειδοποίηση] {warn}");

            AppendLog($"✓ Η σάρωση ολοκληρώθηκε σε {result.Duration.TotalSeconds:0.1}s.");
            SetBusy(false, $"Ολοκληρώθηκε σε {result.Duration.TotalSeconds:0.1} δευτερόλεπτα — {_allUpdates.Count} ενημερώσεις, {_allInstalled.Count} προγράμματα.");
        }
        catch (Exception ex)
        {
            AppendLog($"[Σφάλμα σάρωσης] {ex.Message}");
            SetBusy(false, $"Σφάλμα κατά τη σάρωση: {ex.Message}");
        }
    }

    private void ApplyUpdatesFilter()
    {
        if (UpdatesList is null) return;
        bool showUnknown = ChkShowUnknown?.IsChecked == true;
        string? srcFilter = (CmbSourceFilter?.SelectedItem as ComboBoxItem)?.Content?.ToString();

        var filtered = _allUpdates.Where(u =>
        {
            if (!showUnknown && u.IsUnknownVersion) return false;
            if (!string.IsNullOrEmpty(srcFilter) && srcFilter != "Όλες οι πηγές" && u.SourceBadge != srcFilter)
                return false;
            return true;
        }).ToList();

        UpdatesList.ItemsSource = new ObservableCollection<UpdateItem>(filtered);
    }

    private void ApplyAppsFilter()
    {
        if (InstalledList is null) return;
        var q = TxtAppSearch?.Text?.Trim() ?? string.Empty;
        if (TxtAppSearchPlaceholder is not null)
            TxtAppSearchPlaceholder.Visibility = string.IsNullOrEmpty(q) ? Visibility.Visible : Visibility.Collapsed;
        bool unmanagedOnly = ChkUnmanagedOnly?.IsChecked == true;
        bool orphanedOnly = ChkOrphanedOnly?.IsChecked == true;

        var filtered = _allInstalled.Where(a =>
        {
            if (unmanagedOnly && a.IsManaged) return false;
            if (orphanedOnly && !a.IsOrphaned) return false;
            if (!string.IsNullOrEmpty(q) &&
                !a.Name.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                !a.Publisher.Contains(q, StringComparison.OrdinalIgnoreCase))
                return false;
            return true;
        }).ToList();

        InstalledList.ItemsSource = new ObservableCollection<InstalledAppItem>(filtered);
    }

    private void UpdateCleanupSelectedLabel()
    {
        long bytes = _allCleanup.Where(c => c.IsSelected).Sum(c => c.SizeBytes);
        TxtSelectedCleanupSize.Text = $"Επιλεγμένα για καθαρισμό: {CleanupItem.FormatBytes(bytes)}";
    }

    // --- Event Handlers ---

    private async void BtnScan_Click(object sender, RoutedEventArgs e) => await RunScanAsync();

    private void BtnAdmin_Click(object sender, RoutedEventArgs e)
    {
        if (ProcessRunner.RestartAsAdministrator())
            System.Windows.Application.Current.Shutdown();
    }

    private async void BtnScheduler_Click(object sender, RoutedEventArgs e)
    {
        if (_weeklyEnabled)
        {
            var (ok, msg) = await SchedulerService.DisableWeeklyCheckAsync();
            AppendLog(msg);
            System.Windows.MessageBox.Show(msg, "WinPulse — Εβδομαδιαίος Έλεγχος", MessageBoxButton.OK,
                ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
        }
        else
        {
            var (ok, msg) = await SchedulerService.EnableWeeklyCheckAsync();
            AppendLog(msg);
            System.Windows.MessageBox.Show(msg, "WinPulse — Εβδομαδιαίος Έλεγχος", MessageBoxButton.OK,
                ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
        }

        await RefreshSchedulerBadgeAsync();
    }

    private void UpdatesFilterChanged(object sender, RoutedEventArgs e) => ApplyUpdatesFilter();

    private void AppsFilterChanged(object sender, RoutedEventArgs e) => ApplyAppsFilter();

    private void BtnSelectAllUpdates_Click(object sender, RoutedEventArgs e)
    {
        if (UpdatesList.ItemsSource is IEnumerable<UpdateItem> list)
            foreach (var item in list) item.IsSelected = true;
    }

    private void BtnDeselectAllUpdates_Click(object sender, RoutedEventArgs e)
    {
        if (UpdatesList.ItemsSource is IEnumerable<UpdateItem> list)
            foreach (var item in list) item.IsSelected = false;
    }

    private async void BtnRunUpdates_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy) return;
        var selected = _allUpdates.Where(u => u.IsSelected).ToList();
        if (selected.Count == 0)
        {
            System.Windows.MessageBox.Show("Δεν έχεις επιλέξει καμία ενημέρωση.", "WinPulse", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        LogDrawer.Visibility = Visibility.Visible;
        SetBusy(true, $"Ενημέρωση {selected.Count} πακέτων...", indeterminate: false);
        ReportStepProgress(0, selected.Count, $"Εκκίνηση ενημέρωσης {selected.Count} πακέτων...");

        try
        {
            var (ok, fail) = await UpdaterService.UpdatePackagesAsync(selected, AppendLog, ReportStepProgress);
            SetBusy(false, $"Ενημερώσεις: {ok} επιτυχείς, {fail} αποτυχημένες.");
            System.Windows.MessageBox.Show(
                $"Ολοκληρώθηκαν οι ενημερώσεις!\n\nΕπιτυχείς: {ok}\nΑποτυχημένες: {fail}",
                "WinPulse",
                MessageBoxButton.OK,
                fail == 0 ? MessageBoxImage.Information : MessageBoxImage.Warning);
        }
        catch (Exception ex)
        {
            SetBusy(false, $"Σφάλμα: {ex.Message}");
        }
    }

    private async void BtnPinUpdate_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy || sender is not System.Windows.Controls.Button { Tag: UpdateItem item }) return;
        if (item.Source is not (PackageSource.WinGet or PackageSource.MsStore))
        {
            System.Windows.MessageBox.Show("Το Pin υποστηρίζεται μόνο για πακέτα WinGet / MS Store.", "WinPulse");
            return;
        }

        var confirm = System.Windows.MessageBox.Show(
            $"Να γίνει pin το '{item.Name}' ({item.Id}) στο WinGet ώστε να μην εμφανίζεται στις ενημερώσεις;",
            "Καρφίτσωμα πακέτου",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes) return;

        bool ok = await UpdaterService.PinWinGetPackageAsync(item.Id, AppendLog);
        item.Status = ok ? "Pinned ✓" : "Απέτυχε το Pin";
        item.IsSelected = false;
    }

    private async void BtnMatchWinGet_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button { Tag: InstalledAppItem app }) return;

        if (!string.IsNullOrWhiteSpace(app.ManagerId))
        {
            app.MatchHint = $"Ήδη συνδεδεμένο: {app.ManagerId}";
            return;
        }

        app.MatchHint = "Αναζήτηση στο WinGet...";
        var matches = await UpdaterService.SearchWinGetForAppAsync(app.Name);

        if (matches.Count == 0)
        {
            app.MatchHint = "Δεν βρέθηκε αντιστοιχία στο WinGet.";
            return;
        }

        var best = matches[0];
        app.MatchHint = $"Βρέθηκε: {best.Id} (v{best.Version})";

        var ask = System.Windows.MessageBox.Show(
            $"Βρέθηκε πιθανή αντιστοιχία στο WinGet:\n\nΌνομα: {best.Name}\nID: {best.Id}\nΈκδοση: {best.Version}\n\nΘέλεις να δοκιμάσεις αναβάθμιση/σύνδεση μέσω WinGet τώρα;",
            "Αντιστοίχιση WinGet",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (ask == MessageBoxResult.Yes && !_isBusy)
        {
            LogDrawer.Visibility = Visibility.Visible;
            SetBusy(true, $"Αναβάθμιση {best.Id} μέσω WinGet...");
            var res = await ProcessRunner.RunAsync(
                "winget",
                $"upgrade --id \"{best.Id}\" --exact --accept-source-agreements --accept-package-agreements --disable-interactivity",
                timeoutMs: 240_000,
                onLine: AppendLog);
            SetBusy(false, res.ExitCode == 0 ? $"Ολοκληρώθηκε το {best.Id} ✓" : $"Το WinGet επέστρεψε κωδικό {res.ExitCode}.");
        }
    }

    private async void BtnRunFix_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy || sender is not System.Windows.Controls.Button { Tag: DiagnosticItem diag }) return;

        var confirm = System.Windows.MessageBox.Show(
            $"{diag.Title}\n\n{diag.Recommendation}\n\nΘέλεις να εκτελέσεις αυτή τη διόρθωση;",
            "Επιβεβαίωση Διόρθωσης",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes) return;

        LogDrawer.Visibility = Visibility.Visible;
        SetBusy(true, $"Εκτέλεση διόρθωσης: {diag.Title}...");
        await UpdaterService.ExecuteDiagnosticFixAsync(diag, AppendLog);
        SetBusy(false, $"Ολοκληρώθηκε η ενέργεια: {diag.Title}");
    }

    private void CleanupSelectionChanged(object sender, RoutedEventArgs e) => UpdateCleanupSelectedLabel();

    private void BtnSelectSafeCleanup_Click(object sender, RoutedEventArgs e)
    {
        foreach (var item in _allCleanup)
            item.IsSelected = !item.RequiresAdmin && item.Kind != CleanupKind.RecycleBin && item.SizeBytes > 0;
        UpdateCleanupSelectedLabel();
    }

    private async void BtnRunCleanup_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy) return;
        var selected = _allCleanup.Where(c => c.IsSelected).ToList();
        if (selected.Count == 0)
        {
            System.Windows.MessageBox.Show("Δεν έχεις επιλέξει κατηγορίες για καθαρισμό.", "WinPulse", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        long estBytes = selected.Sum(c => c.SizeBytes);
        var confirm = System.Windows.MessageBox.Show(
            $"Θα καθαριστούν {selected.Count} κατηγορίες (περίπου {CleanupItem.FormatBytes(estBytes)}).\nΤα αρχεία που χρησιμοποιούνται αυτή τη στιγμή παραλείπονται με ασφάλεια.\n\nΣυνέχεια;",
            "Επιβεβαίωση Καθαρισμού",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes) return;

        LogDrawer.Visibility = Visibility.Visible;
        SetBusy(true, "Εκτελείται ασφαλής καθαρισμός...", indeterminate: false);
        ReportStepProgress(0, selected.Count, $"Καθαρισμός {selected.Count} κατηγοριών...");

        try
        {
            var (freed, deleted, skipped) = await CleanupService.CleanItemsAsync(selected, AppendLog, ReportStepProgress);
            UpdateCleanupSelectedLabel();
            long remaining = _allCleanup.Sum(c => c.SizeBytes);
            KpiCleanup.Text = CleanupItem.FormatBytes(remaining);
            TabCleanup.Header = $"🧹 Καθαρισμός ({CleanupItem.FormatBytes(remaining)})";

            SetBusy(false, $"Καθαρισμός ολοκληρώθηκε: ελευθερώθηκαν {CleanupItem.FormatBytes(freed)} ({deleted} αρχεία).");
            System.Windows.MessageBox.Show(
                $"Ο καθαρισμός ολοκληρώθηκε!\n\nΕλευθερώθηκαν: {CleanupItem.FormatBytes(freed)}\nΔιαγράφηκαν αρχεία: {deleted}\nΠαραλείφθηκαν (σε χρήση/Admin): {skipped}",
                "WinPulse — Καθαρισμός",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            SetBusy(false, $"Σφάλμα καθαρισμού: {ex.Message}");
        }
    }

    private void BtnToggleLogs_Click(object sender, RoutedEventArgs e)
    {
        LogDrawer.Visibility = LogDrawer.Visibility == Visibility.Visible
            ? Visibility.Collapsed
            : Visibility.Visible;
    }

    // --- Tab 5: Store, Gaming Runtimes & Essentials ---

    private void ApplyEssentialsFilter()
    {
        if (EssentialsList is null) return;
        string? filter = (CmbEssentialFilter?.SelectedItem as ComboBoxItem)?.Content?.ToString();

        var filtered = _allEssentials.Where(x =>
            string.IsNullOrEmpty(filter) || filter == "Όλες οι κατηγορίες" || x.CategoryBadge == filter).ToList();

        EssentialsList.ItemsSource = new ObservableCollection<EssentialPackageItem>(filtered);
    }

    private void EssentialsFilterChanged(object sender, RoutedEventArgs e) => ApplyEssentialsFilter();

    private void BtnSelectAllMissingEssentials_Click(object sender, RoutedEventArgs e)
    {
        // Select all non-installed packages currently visible in the list (avoiding conflicting Greek Full vs Locale-only)
        var visible = EssentialsList.ItemsSource as IEnumerable<EssentialPackageItem> ?? _allEssentials;
        var visibleList = visible.ToList();
        bool hasFullGreekMissing = visibleList.Any(x => x.Id == "Windows.GreekFullIoT" && !x.IsInstalled);

        int count = 0;
        foreach (var item in visibleList)
        {
            if (item.IsInstalled)
            {
                item.IsSelected = false;
                continue;
            }
            if (hasFullGreekMissing && item.Id == "Windows.GreekLocaleOnly")
            {
                item.IsSelected = false;
                continue;
            }
            item.IsSelected = true;
            count++;
        }

        if (count == 0)
        {
            System.Windows.MessageBox.Show(
                "Όλα τα πακέτα αυτής της προβολής είναι ήδη εγκατεστημένα! ✓",
                "WinPulse — Πακέτα & Store",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        else
        {
            TxtStatus.Text = $"Επιλέχθηκαν {count} πακέτα που δεν είναι εγκατεστημένα.";
        }
    }

    private void BtnSelectGamingAio_Click(object sender, RoutedEventArgs e)
    {
        int count = 0;
        foreach (var item in _allEssentials)
        {
            bool select = item.IsGamingCore && !item.IsInstalled;
            item.IsSelected = select;
            if (select) count++;
        }

        if (count == 0)
        {
            System.Windows.MessageBox.Show(
                "Όλα τα βασικά πακέτα Gaming (Visual C++, DirectX, .NET, OpenAL, PhysX, XNA, DirectPlay) είναι ήδη εγκατεστημένα! 🎉",
                "WinPulse — Gaming Runtimes",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }

    private void BtnSelectMissingCodecs_Click(object sender, RoutedEventArgs e)
    {
        foreach (var item in _allEssentials)
            item.IsSelected = item.Category == EssentialCategory.MediaCodec && !item.IsInstalled;
    }

    private void BtnDeselectEssentials_Click(object sender, RoutedEventArgs e)
    {
        foreach (var item in _allEssentials)
            item.IsSelected = false;
    }

    private async void BtnInstallEssentials_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy) return;
        var selected = _allEssentials.Where(x => x.IsSelected).ToList();
        if (selected.Count == 0)
        {
            System.Windows.MessageBox.Show("Δεν έχεις επιλέξει κανένα πακέτο προς εγκατάσταση.", "WinPulse", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var confirm = System.Windows.MessageBox.Show(
            $"Θα εγκατασταθούν {selected.Count} επιλεγμένα πακέτα:\n• " +
            string.Join("\n• ", selected.Take(8).Select(x => x.Name)) +
            (selected.Count > 8 ? $"\n...και {selected.Count - 8} ακόμα" : "") +
            "\n\nΣυνέχεια;",
            "Επιβεβαίωση Εγκατάστασης",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes) return;

        LogDrawer.Visibility = Visibility.Visible;
        SetBusy(true, $"Εγκατάσταση {selected.Count} πακέτων...", indeterminate: false);
        ReportStepProgress(0, selected.Count, $"Εκκίνηση εγκατάστασης {selected.Count} πακέτων...");

        try
        {
            var (ok, fail) = await EssentialsService.InstallSelectedAsync(selected, AppendLog, ReportStepProgress);
            int missingGaming = _allEssentials.Count(x => x.IsGamingCore && !x.IsInstalled);
            TabEssentials.Header = missingGaming > 0 ? $"🎮 Πακέτα & Store ({missingGaming} λείπουν)" : "🎮 Πακέτα & Store ✓";

            SetBusy(false, $"Εγκατάσταση πακέτων: {ok} επιτυχείς, {fail} αποτυχημένες.");
            System.Windows.MessageBox.Show(
                $"Ολοκληρώθηκε η εγκατάσταση!\n\nΕπιτυχείς: {ok}\nΑποτυχημένες: {fail}",
                "WinPulse — Πακέτα & Store",
                MessageBoxButton.OK,
                fail == 0 ? MessageBoxImage.Information : MessageBoxImage.Warning);
        }
        catch (Exception ex)
        {
            SetBusy(false, $"Σφάλμα: {ex.Message}");
        }
    }

    // --- Backup / Restore Apps (WinGet Export / Import) ---

    private async void BtnExportApps_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy) return;
        using var dlg = new System.Windows.Forms.SaveFileDialog
        {
            Title = "Αποθήκευση Backup Εφαρμογών (WinGet JSON)",
            Filter = "JSON files (*.json)|*.json",
            FileName = $"WinPulse-Apps-Backup-{DateTime.Now:yyyy-MM-dd}.json"
        };
        if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;

        LogDrawer.Visibility = Visibility.Visible;
        SetBusy(true, "Εξαγωγή λίστας εφαρμογών...");
        var res = await ProcessRunner.RunAsync(
            "winget",
            $"export -o \"{dlg.FileName}\" --accept-source-agreements --disable-interactivity",
            timeoutMs: 60_000,
            onLine: AppendLog);

        SetBusy(false, res.ExitCode == 0 ? $"Αποθηκεύτηκε backup: {dlg.FileName}" : "Αποτυχία εξαγωγής.");
        System.Windows.MessageBox.Show(
            res.ExitCode == 0
                ? $"Το backup αποθηκεύτηκε επιτυχώς:\n{dlg.FileName}\n\nΜετά από format Windows, πάτα «📥 Επαναφορά» για να εγκατασταθούν ξανά όλα τα προγράμματά σου!"
                : "Αποτυχία εξαγωγής λίστας (δείτε Logs).",
            "WinPulse — Backup",
            MessageBoxButton.OK,
            res.ExitCode == 0 ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    private async void BtnImportApps_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy) return;
        using var dlg = new System.Windows.Forms.OpenFileDialog
        {
            Title = "Επιλογή αρχείου Backup (WinGet JSON)",
            Filter = "JSON files (*.json)|*.json"
        };
        if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;

        var confirm = System.Windows.MessageBox.Show(
            $"Θα γίνει μαζική εγκατάσταση εφαρμογών από το αρχείο:\n{dlg.FileName}\n\nΣυνέχεια;",
            "Επαναφορά Εφαρμογών",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes) return;

        LogDrawer.Visibility = Visibility.Visible;
        SetBusy(true, "Επαναφορά εφαρμογών από backup...");
        var res = await ProcessRunner.RunAsync(
            "winget",
            $"import -i \"{dlg.FileName}\" --accept-source-agreements --accept-package-agreements --ignore-unavailable",
            timeoutMs: 600_000,
            onLine: AppendLog);

        SetBusy(false, res.ExitCode == 0 ? "Η επαναφορά ολοκληρώθηκε ✓" : "Η επαναφορά ολοκληρώθηκε με προειδοποιήσεις (δείτε Logs).");
    }
}
