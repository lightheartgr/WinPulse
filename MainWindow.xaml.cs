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
    private Dictionary<string, bool> _availableManagers = new();

    private bool _isBusy;
    private bool _weeklyEnabled;
    private bool _hasScanned;
    private CancellationTokenSource? _opCts;

    public MainWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => NativeThemeHelper.ApplyDarkTitleBar(this);
        Loaded += MainWindow_Loaded;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        ApplyLanguage();
        UpdateAdminBadge();
        await RefreshSchedulerBadgeAsync();
        await RunScanAsync();
    }

    private void ApplyLanguage()
    {
        Title = Loc.T(
            "WinPulse — Ελαφρύς Διαχειριστής Ενημερώσεων & Συντήρησης",
            "WinPulse — Lightweight Windows Updater & Maintenance Toolkit");

        TxtSubtitle.Text = Loc.T(
            "WinGet • MS Store • Chocolatey • npm • pip • cargo • Registry • Καθαρισμός",
            "WinGet • MS Store • Chocolatey • npm • pip • cargo • Registry • Cleanup");

        TxtLangBtn.Text = Loc.IsGreek ? "🌐 EN" : "🌐 ΕΛ";
        BtnLang.ToolTip = Loc.T("Αλλαγή γλώσσας σε Αγγλικά", "Switch language to Greek");

        TxtScanBtn.Text = Loc.T("↻ Σάρωση Όλων", "↻ Scan All");

        // KPI Labels
        LblKpiUpdates.Text = Loc.T("ΔΙΑΘΕΣΙΜΕΣ ΕΝΗΜΕΡΩΣΕΙΣ", "AVAILABLE UPDATES");
        LblKpiInstalled.Text = Loc.T("ΕΓΚΑΤΕΣΤΗΜΕΝΑ ΠΡΟΓΡΑΜΜΑΤΑ", "INSTALLED APPS");
        LblKpiDiagnostics.Text = Loc.T("ΠΡΟΤΑΣΕΙΣ ΔΙΟΡΘΩΣΗΣ", "FIX SUGGESTIONS");
        LblKpiCleanup.Text = Loc.T("ΧΩΡΟΣ ΓΙΑ ΚΑΘΑΡΙΣΜΟ", "RECLAIMABLE SPACE");

        // Tab 1: Updates
        BtnSelectAllUpdates.Content = Loc.T("Επιλογή Όλων", "Select All");
        BtnDeselectAllUpdates.Content = Loc.T("Αποεπιλογή", "Deselect");
        ChkShowUnknown.Content = Loc.T("Εμφάνιση Unknown εκδόσεων", "Show Unknown versions");
        CmbSrcAll.Content = Loc.T("Όλες οι πηγές", "All sources");
        BtnRunUpdates.Content = Loc.T("⬆ Ενημέρωση Επιλεγμένων", "⬆ Update Selected");

        // Tab 2: All Apps
        TxtAppSearchPlaceholder.Text = Loc.T("🔍 Αναζήτηση προγράμματος ή εκδότη...", "🔍 Search app or publisher...");
        ChkUnmanagedOnly.Content = Loc.T("Μόνο χωρίς Manager", "Unmanaged only");
        ChkOrphanedOnly.Content = Loc.T("Μόνο ορφανά", "Orphaned only");
        BtnExportApps.Content = Loc.T("💾 Backup λίστας", "💾 Backup Apps");
        BtnImportApps.Content = Loc.T("📥 Επαναφορά", "📥 Restore");

        // Tab 3: Quick Tools & Empty State
        LblQuickTools.Text = Loc.T("Εργαλεία Συντήρησης:", "Quick Tools:");
        BtnToolSources.Content = Loc.T("↻ Ανανέωση WinGet", "↻ Update WinGet");
        BtnToolDns.Content = "🌐 Flush DNS";
        BtnToolGameMode.Content = "🎮 Game Mode";
        BtnToolSfc.Content = "🛡 SFC /scannow";
        BtnToolDism.Content = Loc.T("🔧 DISM Επιδιόρθωση", "🔧 DISM Repair");
        TxtNoIssuesTitle.Text = Loc.T("✓ Δεν εντοπίστηκαν προβλήματα!", "✓ No issues detected!");
        TxtNoIssuesSub.Text = Loc.T(
            "Το σύστημα, οι package managers και οι βασικές ρυθμίσεις είναι σε καλή κατάσταση.",
            "Your system, package managers, and configuration look healthy.");

        // Tab 4: Cleanup
        BtnSelectSafeCleanup.Content = Loc.T("Επιλογή Ασφαλών", "Select Safe");
        BtnRunCleanup.Content = Loc.T("🧹 Καθαρισμός Επιλεγμένων", "🧹 Clean Selected");

        // Tab 5: Essentials
        BtnSelectAllMissing.Content = Loc.T("☑ Όλα όσα λείπουν", "☑ Select All Missing");
        BtnSelectGaming.Content = Loc.T("🎮 Gaming (όσα λείπουν)", "🎮 Gaming (Missing)");
        BtnSelectCodecs.Content = Loc.T("🎬 Codecs", "🎬 Codecs");
        BtnDeselectEssentials.Content = Loc.T("Αποεπιλογή", "Deselect");
        CmbEssAll.Content = Loc.T("Όλες οι κατηγορίες", "All categories");
        CmbEssSystem.Content = Loc.T("Σύστημα / Store", "System / Store");
        CmbEssUtil.Content = Loc.T("Εργαλείο", "Utility");
        BtnInstallEssentials.Content = Loc.T("⬇ Εγκατάσταση Επιλεγμένων", "⬇ Install Selected");
        BtnCancelOp.Content = Loc.T("✕ Ακύρωση", "✕ Cancel");

        UpdateAdminBadge();
        UpdateSchedulerLabel();
        UpdateKpisAndHeaders();
        UpdateCleanupSelectedLabel();

        if (!_hasScanned)
        {
            KpiUpdatesSub.Text = Loc.T("Αναμονή σάρωσης...", "Waiting for scan...");
            KpiDiagnosticsSub.Text = Loc.T("Έλεγχος υγείας", "Health check");
            KpiCleanupSub.Text = Loc.T("Ασφαλής προεπισκόπηση", "Safe preview");
            TxtStatus.Text = Loc.T("Έτοιμο. Εκκίνηση πρώτης σάρωσης...", "Ready. Starting initial scan...");
        }
    }

    private void UpdateKpisAndHeaders()
    {
        if (!_hasScanned)
        {
            TabUpdates.Header = Loc.T("⬆ Ενημερώσεις", "⬆ Updates");
            TabInstalled.Header = Loc.T("📦 Όλα τα Προγράμματα", "📦 All Apps");
            TabDiagnostics.Header = Loc.T("🛠 Διορθώσεις", "🛠 Fixes");
            TabCleanup.Header = Loc.T("🧹 Καθαρισμός", "🧹 Cleanup");
            TabEssentials.Header = Loc.T("🎮 Πακέτα & Store", "🎮 Essentials & Store");
            return;
        }

        int unknownCount = _allUpdates.Count(u => u.IsUnknownVersion);
        KpiUpdates.Text = _allUpdates.Count.ToString();
        KpiUpdatesSub.Text = unknownCount > 0
            ? Loc.T($"({unknownCount} με Unknown έκδοση)", $"({unknownCount} with Unknown version)")
            : Loc.T("Όλες έτοιμες για ενημέρωση", "All ready to update");

        int unmanaged = _allInstalled.Count(a => !a.IsManaged);
        KpiInstalled.Text = _allInstalled.Count.ToString();
        KpiInstalledSub.Text = Loc.T(
            $"{_allInstalled.Count - unmanaged} με Manager • {unmanaged} χωρίς",
            $"{_allInstalled.Count - unmanaged} managed • {unmanaged} unmanaged");

        int totalDiag = _allDiagnostics.Count;
        int urgentDiag = _allDiagnostics.Count(d => d.Severity != DiagnosticSeverity.Info);
        KpiDiagnostics.Text = totalDiag.ToString();
        KpiDiagnosticsSub.Text = totalDiag == 0
            ? Loc.T("Όλα υγιή ✓", "All healthy ✓")
            : Loc.T(
                urgentDiag > 0 ? $"{urgentDiag} απαιτούν προσοχή" : "Μικρές προτάσεις",
                urgentDiag > 0 ? $"{urgentDiag} need attention" : "Minor suggestions");

        if (DiagnosticsEmptyBanner is not null)
        {
            DiagnosticsEmptyBanner.Visibility = totalDiag == 0 ? Visibility.Visible : Visibility.Collapsed;
            DiagnosticsList.Visibility = totalDiag == 0 ? Visibility.Collapsed : Visibility.Visible;
        }

        long totalCleanBytes = _allCleanup.Sum(c => c.SizeBytes);
        KpiCleanup.Text = CleanupItem.FormatBytes(totalCleanBytes);
        KpiCleanupSub.Text = Loc.T(
            $"{_allCleanup.Count(c => c.SizeBytes > 0)} κατηγορίες με αρχεία",
            $"{_allCleanup.Count(c => c.SizeBytes > 0)} categories with files");

        TabUpdates.Header = Loc.T($"⬆ Ενημερώσεις ({_allUpdates.Count})", $"⬆ Updates ({_allUpdates.Count})");
        TabInstalled.Header = Loc.T($"📦 Όλα τα Προγράμματα ({_allInstalled.Count})", $"📦 All Apps ({_allInstalled.Count})");
        TabDiagnostics.Header = Loc.T($"🛠 Διορθώσεις ({_allDiagnostics.Count})", $"🛠 Fixes ({_allDiagnostics.Count})");
        TabCleanup.Header = Loc.T($"🧹 Καθαρισμός ({CleanupItem.FormatBytes(totalCleanBytes)})", $"🧹 Cleanup ({CleanupItem.FormatBytes(totalCleanBytes)})");

        int missingGaming = _allEssentials.Count(x => x.IsGamingCore && !x.IsInstalled);
        TabEssentials.Header = missingGaming > 0
            ? Loc.T($"🎮 Πακέτα & Store ({missingGaming} λείπουν)", $"🎮 Essentials & Store ({missingGaming} missing)")
            : Loc.T("🎮 Πακέτα & Store ✓", "🎮 Essentials & Store ✓");

        var activeMgrs = _availableManagers.Where(kv => kv.Value).Select(kv => kv.Key);
        TxtManagers.Text = Loc.T("Ενεργοί: ", "Active: ") + string.Join(", ", activeMgrs);
    }

    private void UpdateAdminBadge()
    {
        bool isAdmin = ProcessRunner.IsAdministrator();
        TxtAdminStatus.Text = isAdmin
            ? "🛡 Administrator ✓"
            : Loc.T("🛡 Εκκίνηση ως Admin", "🛡 Run as Admin");
        BtnAdmin.IsEnabled = !isAdmin;
    }

    private void UpdateSchedulerLabel()
    {
        TxtSchedulerStatus.Text = _weeklyEnabled
            ? Loc.T("🔔 Εβδομαδιαία Ειδοποίηση: ON", "🔔 Weekly Notify: ON")
            : Loc.T("🔕 Εβδομαδιαία Ειδοποίηση: OFF", "🔕 Weekly Notify: OFF");
    }

    private async Task RefreshSchedulerBadgeAsync()
    {
        _weeklyEnabled = await SchedulerService.IsWeeklyCheckEnabledAsync();
        UpdateSchedulerLabel();
    }

    private CancellationToken BeginOperation(string status, bool indeterminate = true)
    {
        _opCts?.Dispose();
        _opCts = new CancellationTokenSource();
        BtnCancelOp.IsEnabled = true;
        BtnCancelOp.Content = Loc.T("✕ Ακύρωση", "✕ Cancel");
        SetBusy(true, status, indeterminate);
        return _opCts.Token;
    }

    private void EndOperation(string status)
    {
        _opCts?.Dispose();
        _opCts = null;
        SetBusy(false, status);
    }

    private void BtnCancelOp_Click(object sender, RoutedEventArgs e)
    {
        if (_opCts is null || _opCts.IsCancellationRequested) return;
        BtnCancelOp.IsEnabled = false;
        BtnCancelOp.Content = Loc.T("Ακύρωση...", "Canceling...");
        var msg = Loc.T("⏹ Ακύρωση από τον χρήστη...", "⏹ Canceling operation...");
        TxtProgressAction.Text = msg;
        TxtStatus.Text = msg;
        AppendLog(msg);
        _opCts.Cancel();
    }

    private void SetBusy(bool busy, string status, bool indeterminate = true)
    {
        _isBusy = busy;
        BtnScan.IsEnabled = !busy;
        BtnLang.IsEnabled = !busy;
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
        var ct = BeginOperation(Loc.T(
            "Γίνεται παράλληλη σάρωση προγραμμάτων, managers, Registry και καθαρισμού...",
            "Scanning apps, package managers, Registry, and cleanup targets in parallel..."));
        AppendLog($"=== {Loc.T("Νέα σάρωση", "New scan")} ({DateTime.Now:HH:mm:ss}) ===");

        try
        {
            var result = await _scanner.RunFullScanAsync(msg => Dispatcher.InvokeAsync(() =>
            {
                TxtStatus.Text = msg;
                TxtProgressAction.Text = msg;
            }), ct);

            _allUpdates = result.Updates;
            _allInstalled = result.InstalledApps;
            _allDiagnostics = result.Diagnostics;
            _allCleanup = result.CleanupItems;
            _allEssentials = result.Essentials;
            _availableManagers = result.AvailableManagers;
            _hasScanned = true;

            ApplyUpdatesFilter();
            ApplyAppsFilter();
            ApplyEssentialsFilter();
            DiagnosticsList.ItemsSource = new ObservableCollection<DiagnosticItem>(_allDiagnostics);
            CleanupList.ItemsSource = new ObservableCollection<CleanupItem>(_allCleanup);
            UpdateCleanupSelectedLabel();
            UpdateKpisAndHeaders();

            foreach (var warn in result.Warnings)
                AppendLog($"[{Loc.T("Προειδοποίηση", "Warning")}] {warn}");

            AppendLog(Loc.T(
                $"✓ Η σάρωση ολοκληρώθηκε σε {result.Duration.TotalSeconds:0.1}s.",
                $"✓ Scan completed in {result.Duration.TotalSeconds:0.1}s."));
            EndOperation(Loc.T(
                $"Ολοκληρώθηκε σε {result.Duration.TotalSeconds:0.1}s — {_allUpdates.Count} ενημερώσεις, {_allInstalled.Count} προγράμματα.",
                $"Completed in {result.Duration.TotalSeconds:0.1}s — {_allUpdates.Count} updates, {_allInstalled.Count} apps."));
        }
        catch (OperationCanceledException)
        {
            AppendLog(Loc.T("⏹ Η σάρωση ακυρώθηκε.", "⏹ Scan canceled."));
            EndOperation(Loc.T("Η σάρωση ακυρώθηκε από τον χρήστη.", "Scan canceled by user."));
        }
        catch (Exception ex)
        {
            AppendLog($"[{Loc.T("Σφάλμα σάρωσης", "Scan error")}] {ex.Message}");
            EndOperation($"{Loc.T("Σφάλμα κατά τη σάρωση", "Scan error")}: {ex.Message}");
        }
    }

    private void ApplyUpdatesFilter()
    {
        if (UpdatesList is null) return;
        bool showUnknown = ChkShowUnknown?.IsChecked == true;
        int selIdx = CmbSourceFilter?.SelectedIndex ?? 0;
        string? srcFilter = (CmbSourceFilter?.SelectedItem as ComboBoxItem)?.Content?.ToString();

        var filtered = _allUpdates.Where(u =>
        {
            if (!showUnknown && u.IsUnknownVersion) return false;
            if (selIdx > 0 && !string.IsNullOrEmpty(srcFilter) && u.SourceBadge != srcFilter)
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
        TxtSelectedCleanupSize.Text = Loc.T(
            $"Επιλεγμένα για καθαρισμό: {CleanupItem.FormatBytes(bytes)}",
            $"Selected to clean: {CleanupItem.FormatBytes(bytes)}");
    }

    // --- Event Handlers ---

    private async void BtnLang_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy) return;
        Loc.ToggleLanguage();
        ApplyLanguage();
        // Refresh dynamically generated descriptions (Diagnostics, Cleanup, Essentials) in the new language
        await RunScanAsync();
    }

    private async void BtnScan_Click(object sender, RoutedEventArgs e) => await RunScanAsync();

    private void BtnAdmin_Click(object sender, RoutedEventArgs e)
    {
        if (ProcessRunner.RestartAsAdministrator())
            System.Windows.Application.Current.Shutdown();
    }

    private async void BtnScheduler_Click(object sender, RoutedEventArgs e)
    {
        var (ok, msg) = _weeklyEnabled
            ? await SchedulerService.DisableWeeklyCheckAsync()
            : await SchedulerService.EnableWeeklyCheckAsync();

        AppendLog(msg);
        System.Windows.MessageBox.Show(msg, Loc.T("WinPulse — Εβδομαδιαίος Έλεγχος", "WinPulse — Weekly Check"),
            MessageBoxButton.OK, ok ? MessageBoxImage.Information : MessageBoxImage.Warning);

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
        // Only what the current filter shows: never update an item the user cannot see
        var visible = UpdatesList.ItemsSource as IEnumerable<UpdateItem> ?? _allUpdates;
        var selected = visible.Where(u => u.IsSelected).ToList();
        int hiddenSelected = _allUpdates.Count(u => u.IsSelected) - selected.Count;
        var hiddenNote = hiddenSelected > 0
            ? Loc.T(
                $"\n\nΕπιλεγμένες που κρύβει το φίλτρο και δεν θα ενημερωθούν: {hiddenSelected}",
                $"\n\nSelected but hidden by the filter, will not be updated: {hiddenSelected}")
            : "";

        if (selected.Count == 0)
        {
            System.Windows.MessageBox.Show(
                Loc.T("Δεν έχεις επιλέξει καμία ενημέρωση.", "No updates selected.") + hiddenNote,
                "WinPulse", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var names = "\n• " + string.Join("\n• ", selected.Take(8).Select(u => $"[{u.SourceBadge}] {u.Name}"));
        if (selected.Count > 8)
            names += Loc.T($"\n...και {selected.Count - 8} ακόμα", $"\n...and {selected.Count - 8} more");

        var confirm = System.Windows.MessageBox.Show(
            Loc.T($"Πακέτα που θα ενημερωθούν ({selected.Count}):", $"Packages to update ({selected.Count}):") +
            names + hiddenNote + Loc.T("\n\nΣυνέχεια;", "\n\nContinue?"),
            Loc.T("Επιβεβαίωση Ενημέρωσης", "Confirm Update"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes) return;

        LogDrawer.Visibility = Visibility.Visible;
        var ct = BeginOperation(Loc.T($"Ενημέρωση {selected.Count} πακέτων...", $"Updating {selected.Count} packages..."), indeterminate: false);
        ReportStepProgress(0, selected.Count, Loc.T($"Εκκίνηση ενημέρωσης {selected.Count} πακέτων...", $"Starting update of {selected.Count} packages..."));

        try
        {
            var (ok, fail) = await UpdaterService.UpdatePackagesAsync(selected, AppendLog, ReportStepProgress, ct);
            EndOperation(Loc.T($"Ενημερώσεις: {ok} επιτυχείς, {fail} αποτυχημένες.", $"Updates: {ok} succeeded, {fail} failed."));
            System.Windows.MessageBox.Show(
                Loc.T(
                    $"Ολοκληρώθηκαν οι ενημερώσεις!\n\nΕπιτυχείς: {ok}\nΑποτυχημένες: {fail}",
                    $"Updates complete!\n\nSucceeded: {ok}\nFailed: {fail}"),
                "WinPulse",
                MessageBoxButton.OK,
                fail == 0 ? MessageBoxImage.Information : MessageBoxImage.Warning);
        }
        catch (OperationCanceledException)
        {
            EndOperation(Loc.T("Οι ενημερώσεις ακυρώθηκαν από τον χρήστη.", "Updates canceled by user."));
        }
        catch (Exception ex)
        {
            EndOperation($"{Loc.T("Σφάλμα", "Error")}: {ex.Message}");
        }
    }

    private async void BtnPinUpdate_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy || sender is not System.Windows.Controls.Button { Tag: UpdateItem item }) return;
        if (item.Source is not (PackageSource.WinGet or PackageSource.MsStore))
        {
            System.Windows.MessageBox.Show(
                Loc.T("Το Pin υποστηρίζεται μόνο για πακέτα WinGet / MS Store.", "Pin is only supported for WinGet / MS Store packages."),
                "WinPulse");
            return;
        }

        var confirm = System.Windows.MessageBox.Show(
            Loc.T(
                $"Να γίνει pin το '{item.Name}' ({item.Id}) στο WinGet ώστε να μην εμφανίζεται στις ενημερώσεις;",
                $"Pin '{item.Name}' ({item.Id}) in WinGet so it no longer appears in updates?"),
            Loc.T("Καρφίτσωμα πακέτου", "Pin Package"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes) return;

        bool ok = await UpdaterService.PinWinGetPackageAsync(item.Id, AppendLog);
        item.Status = ok ? "Pinned ✓" : Loc.T("Απέτυχε το Pin", "Pin failed");
        item.IsSelected = false;
    }

    private async void BtnMatchWinGet_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button { Tag: InstalledAppItem app }) return;

        if (!string.IsNullOrWhiteSpace(app.ManagerId))
        {
            app.MatchHint = Loc.T($"Ήδη συνδεδεμένο: {app.ManagerId}", $"Already linked: {app.ManagerId}");
            return;
        }

        app.MatchHint = Loc.T("Αναζήτηση στο WinGet...", "Searching WinGet...");
        var matches = await UpdaterService.SearchWinGetForAppAsync(app.Name);

        if (matches.Count == 0)
        {
            app.MatchHint = Loc.T("Δεν βρέθηκε αντιστοιχία στο WinGet.", "No match found in WinGet.");
            return;
        }

        var best = matches[0];
        app.MatchHint = Loc.T($"Βρέθηκε: {best.Id} (v{best.Version})", $"Found: {best.Id} (v{best.Version})");

        var ask = System.Windows.MessageBox.Show(
            Loc.T(
                $"Βρέθηκε πιθανή αντιστοιχία στο WinGet:\n\nΌνομα: {best.Name}\nID: {best.Id}\nΈκδοση: {best.Version}\n\nΘέλεις να δοκιμάσεις αναβάθμιση/σύνδεση μέσω WinGet τώρα;",
                $"Potential WinGet match found:\n\nName: {best.Name}\nID: {best.Id}\nVersion: {best.Version}\n\nTry upgrading/linking via WinGet now?"),
            Loc.T("Αντιστοίχιση WinGet", "WinGet Match"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (ask == MessageBoxResult.Yes && !_isBusy)
        {
            LogDrawer.Visibility = Visibility.Visible;
            var ct = BeginOperation(Loc.T($"Αναβάθμιση {best.Id} μέσω WinGet...", $"Upgrading {best.Id} via WinGet..."));
            try
            {
                var res = await ProcessRunner.RunAsync(
                    "winget",
                    $"upgrade --id \"{best.Id}\" --exact --accept-source-agreements --accept-package-agreements --disable-interactivity",
                    timeoutMs: ProcessRunner.InstallTimeoutMs,
                    onLine: AppendLog,
                    ct: ct);
                EndOperation(res.ExitCode == 0
                    ? Loc.T($"Ολοκληρώθηκε το {best.Id} ✓", $"Completed {best.Id} ✓")
                    : Loc.T($"Το WinGet επέστρεψε κωδικό {res.ExitCode}.", $"WinGet returned exit code {res.ExitCode}."));
            }
            catch (OperationCanceledException)
            {
                EndOperation(Loc.T("Η αναβάθμιση ακυρώθηκε.", "Upgrade canceled."));
            }
        }
    }

    private async void BtnRunFix_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy || sender is not System.Windows.Controls.Button { Tag: DiagnosticItem diag }) return;

        var confirm = System.Windows.MessageBox.Show(
            $"{diag.Title}\n\n{diag.Recommendation}\n\n{Loc.T("Θέλεις να εκτελέσεις αυτή τη διόρθωση;", "Run this fix now?")}",
            Loc.T("Επιβεβαίωση Διόρθωσης", "Confirm Fix"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes) return;

        LogDrawer.Visibility = Visibility.Visible;
        var ct = BeginOperation($"{Loc.T("Εκτέλεση διόρθωσης", "Running fix")}: {diag.Title}...");
        try
        {
            await UpdaterService.ExecuteDiagnosticFixAsync(diag, AppendLog, ct);
            EndOperation($"{Loc.T("Ολοκληρώθηκε η ενέργεια", "Action completed")}: {diag.Title}");
        }
        catch (OperationCanceledException)
        {
            diag.Status = Loc.T("Ακυρώθηκε", "Canceled");
            EndOperation(Loc.T("Η διόρθωση ακυρώθηκε.", "Fix canceled."));
        }
    }

    private async void BtnQuickTool_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy || sender is not System.Windows.Controls.Button { Tag: string tag }) return;

        var diag = tag switch
        {
            "Sources" => new DiagnosticItem { Title = Loc.T("Ανανέωση καταλόγου WinGet", "Update WinGet Sources"), FixKind = DiagnosticFixKind.WinGetSourceUpdate },
            "Dns" => new DiagnosticItem { Title = "Flush DNS (ipconfig /flushdns)", FixKind = DiagnosticFixKind.FlushDnsCache },
            "GameMode" => new DiagnosticItem { Title = "Windows Game Mode", FixKind = DiagnosticFixKind.OpenGamingSettings },
            "Sfc" => new DiagnosticItem { Title = "SFC /scannow (Admin)", FixKind = DiagnosticFixKind.RunSfcScan },
            "Dism" => new DiagnosticItem { Title = "DISM /RestoreHealth (Admin)", FixKind = DiagnosticFixKind.RunDismRestore },
            _ => null
        };
        if (diag is null) return;

        if (tag is "Sfc" or "Dism")
        {
            var confirm = System.Windows.MessageBox.Show(
                Loc.T($"Να εκτελεστεί το {diag.Title} με δικαιώματα Administrator;", $"Run {diag.Title} as Administrator?"),
                "WinPulse", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;
        }

        LogDrawer.Visibility = Visibility.Visible;
        var ct = BeginOperation($"{Loc.T("Εκτέλεση", "Running")}: {diag.Title}...");
        try
        {
            await UpdaterService.ExecuteDiagnosticFixAsync(diag, AppendLog, ct);
            EndOperation($"{diag.Title}: {diag.Status}");
        }
        catch (OperationCanceledException)
        {
            EndOperation(Loc.T("Η ενέργεια ακυρώθηκε.", "Action canceled."));
        }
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
            System.Windows.MessageBox.Show(
                Loc.T("Δεν έχεις επιλέξει κατηγορίες για καθαρισμό.", "No cleanup categories selected."),
                "WinPulse", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        long estBytes = selected.Sum(c => c.SizeBytes);
        var confirm = System.Windows.MessageBox.Show(
            Loc.T(
                $"Θα καθαριστούν {selected.Count} κατηγορίες (περίπου {CleanupItem.FormatBytes(estBytes)}).\nΤα αρχεία που χρησιμοποιούνται αυτή τη στιγμή παραλείπονται με ασφάλεια.\n\nΣυνέχεια;",
                $"{selected.Count} categories will be cleaned (~{CleanupItem.FormatBytes(estBytes)}).\nFiles currently in use are skipped safely.\n\nContinue?"),
            Loc.T("Επιβεβαίωση Καθαρισμού", "Confirm Cleanup"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes) return;

        LogDrawer.Visibility = Visibility.Visible;
        var ct = BeginOperation(Loc.T("Εκτελείται ασφαλής καθαρισμός...", "Running safe cleanup..."), indeterminate: false);
        ReportStepProgress(0, selected.Count, Loc.T($"Καθαρισμός {selected.Count} κατηγοριών...", $"Cleaning {selected.Count} categories..."));

        try
        {
            var (freed, deleted, skipped) = await CleanupService.CleanItemsAsync(selected, AppendLog, ReportStepProgress, ct);
            UpdateCleanupSelectedLabel();
            UpdateKpisAndHeaders();

            EndOperation(Loc.T(
                $"Καθαρισμός ολοκληρώθηκε: ελευθερώθηκαν {CleanupItem.FormatBytes(freed)} ({deleted} αρχεία).",
                $"Cleanup complete: freed {CleanupItem.FormatBytes(freed)} ({deleted} files)."));
            System.Windows.MessageBox.Show(
                Loc.T(
                    $"Ο καθαρισμός ολοκληρώθηκε!\n\nΕλευθερώθηκαν: {CleanupItem.FormatBytes(freed)}\nΔιαγράφηκαν αρχεία: {deleted}\nΠαραλείφθηκαν (σε χρήση/Admin): {skipped}",
                    $"Cleanup complete!\n\nFreed: {CleanupItem.FormatBytes(freed)}\nDeleted files: {deleted}\nSkipped (in-use/Admin): {skipped}"),
                Loc.T("WinPulse — Καθαρισμός", "WinPulse — Cleanup"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (OperationCanceledException)
        {
            UpdateCleanupSelectedLabel();
            UpdateKpisAndHeaders();
            EndOperation(Loc.T("Ο καθαρισμός ακυρώθηκε από τον χρήστη.", "Cleanup canceled by user."));
        }
        catch (Exception ex)
        {
            EndOperation($"{Loc.T("Σφάλμα καθαρισμού", "Cleanup error")}: {ex.Message}");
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
        int idx = CmbEssentialFilter?.SelectedIndex ?? 0;

        var filtered = _allEssentials.Where(x => idx switch
        {
            1 => x.Category == EssentialCategory.StoreAndSystem,
            2 => x.Category == EssentialCategory.GamingRuntime,
            3 => x.Category == EssentialCategory.MediaCodec,
            4 => x.Category == EssentialCategory.Utility,
            _ => true
        }).ToList();

        EssentialsList.ItemsSource = new ObservableCollection<EssentialPackageItem>(filtered);
    }

    private void EssentialsFilterChanged(object sender, RoutedEventArgs e) => ApplyEssentialsFilter();

    private void BtnSelectAllMissingEssentials_Click(object sender, RoutedEventArgs e)
    {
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
                Loc.T("Όλα τα πακέτα αυτής της προβολής είναι ήδη εγκατεστημένα! ✓", "All packages in this view are already installed! ✓"),
                Loc.T("WinPulse — Πακέτα & Store", "WinPulse — Essentials & Store"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        else
        {
            TxtStatus.Text = Loc.T(
                $"Επιλέχθηκαν {count} πακέτα που δεν είναι εγκατεστημένα.",
                $"Selected {count} uninstalled packages.");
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
                Loc.T(
                    "Όλα τα βασικά πακέτα Gaming (Visual C++, DirectX, .NET, OpenAL, PhysX, XNA, DirectPlay) είναι ήδη εγκατεστημένα! 🎉",
                    "All core Gaming Runtimes (Visual C++, DirectX, .NET, OpenAL, PhysX, XNA, DirectPlay) are already installed! 🎉"),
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
            System.Windows.MessageBox.Show(
                Loc.T("Δεν έχεις επιλέξει κανένα πακέτο προς εγκατάσταση.", "No packages selected to install."),
                "WinPulse", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var confirm = System.Windows.MessageBox.Show(
            Loc.T(
                $"Θα εγκατασταθούν {selected.Count} επιλεγμένα πακέτα:\n• " +
                string.Join("\n• ", selected.Take(8).Select(x => x.Name)) +
                (selected.Count > 8 ? $"\n...και {selected.Count - 8} ακόμα" : "") +
                "\n\nΣυνέχεια;",
                $"The following {selected.Count} packages will be installed:\n• " +
                string.Join("\n• ", selected.Take(8).Select(x => x.Name)) +
                (selected.Count > 8 ? $"\n...and {selected.Count - 8} more" : "") +
                "\n\nContinue?"),
            Loc.T("Επιβεβαίωση Εγκατάστασης", "Confirm Installation"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes) return;

        LogDrawer.Visibility = Visibility.Visible;
        var ct = BeginOperation(Loc.T($"Εγκατάσταση {selected.Count} πακέτων...", $"Installing {selected.Count} packages..."), indeterminate: false);
        ReportStepProgress(0, selected.Count, Loc.T($"Εκκίνηση εγκατάστασης {selected.Count} πακέτων...", $"Starting installation of {selected.Count} packages..."));

        try
        {
            var (ok, fail) = await EssentialsService.InstallSelectedAsync(selected, AppendLog, ReportStepProgress, ct);
            UpdateKpisAndHeaders();

            EndOperation(Loc.T(
                $"Εγκατάσταση πακέτων: {ok} επιτυχείς, {fail} αποτυχημένες.",
                $"Package install: {ok} succeeded, {fail} failed."));
            System.Windows.MessageBox.Show(
                Loc.T(
                    $"Ολοκληρώθηκε η εγκατάσταση!\n\nΕπιτυχείς: {ok}\nΑποτυχημένες: {fail}",
                    $"Installation complete!\n\nSucceeded: {ok}\nFailed: {fail}"),
                Loc.T("WinPulse — Πακέτα & Store", "WinPulse — Essentials & Store"),
                MessageBoxButton.OK,
                fail == 0 ? MessageBoxImage.Information : MessageBoxImage.Warning);
        }
        catch (OperationCanceledException)
        {
            UpdateKpisAndHeaders();
            EndOperation(Loc.T("Η εγκατάσταση ακυρώθηκε από τον χρήστη.", "Installation canceled by user."));
        }
        catch (Exception ex)
        {
            EndOperation($"{Loc.T("Σφάλμα", "Error")}: {ex.Message}");
        }
    }

    // --- Backup / Restore Apps (WinGet Export / Import) ---

    private async void BtnExportApps_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy) return;
        using var dlg = new System.Windows.Forms.SaveFileDialog
        {
            Title = Loc.T("Αποθήκευση Backup Εφαρμογών (WinGet JSON)", "Save App Backup (WinGet JSON)"),
            Filter = "JSON files (*.json)|*.json",
            FileName = $"WinPulse-Apps-Backup-{DateTime.Now:yyyy-MM-dd}.json"
        };
        if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;

        LogDrawer.Visibility = Visibility.Visible;
        var ct = BeginOperation(Loc.T("Εξαγωγή λίστας εφαρμογών...", "Exporting installed apps list..."));
        try
        {
            var res = await ProcessRunner.RunAsync(
                "winget",
                $"export -o \"{dlg.FileName}\" --accept-source-agreements --disable-interactivity",
                timeoutMs: 60_000,
                onLine: AppendLog,
                ct: ct);

            EndOperation(res.ExitCode == 0
                ? Loc.T($"Αποθηκεύτηκε backup: {dlg.FileName}", $"Backup saved: {dlg.FileName}")
                : Loc.T("Αποτυχία εξαγωγής.", "Export failed."));
            System.Windows.MessageBox.Show(
                res.ExitCode == 0
                    ? Loc.T(
                        $"Το backup αποθηκεύτηκε επιτυχώς:\n{dlg.FileName}\n\nΜετά από format Windows, πάτα «📥 Επαναφορά» για να εγκατασταθούν ξανά όλα τα προγράμματά σου!",
                        $"Backup saved successfully:\n{dlg.FileName}\n\nAfter a Windows reinstall, click '📥 Restore' to reinstall all your apps in 1 click!")
                    : Loc.T("Αποτυχία εξαγωγής λίστας (δείτε Logs).", "Failed to export apps list (see Logs)."),
                "WinPulse — Backup",
                MessageBoxButton.OK,
                res.ExitCode == 0 ? MessageBoxImage.Information : MessageBoxImage.Warning);
        }
        catch (OperationCanceledException)
        {
            EndOperation(Loc.T("Η εξαγωγή ακυρώθηκε.", "Export canceled."));
        }
    }

    private async void BtnImportApps_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy) return;
        using var dlg = new System.Windows.Forms.OpenFileDialog
        {
            Title = Loc.T("Επιλογή αρχείου Backup (WinGet JSON)", "Select Backup File (WinGet JSON)"),
            Filter = "JSON files (*.json)|*.json"
        };
        if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;

        var confirm = System.Windows.MessageBox.Show(
            Loc.T(
                $"Θα γίνει μαζική εγκατάσταση εφαρμογών από το αρχείο:\n{dlg.FileName}\n\nΣυνέχεια;",
                $"Apps will be batch-installed from:\n{dlg.FileName}\n\nContinue?"),
            Loc.T("Επαναφορά Εφαρμογών", "Restore Apps"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes) return;

        LogDrawer.Visibility = Visibility.Visible;
        var ct = BeginOperation(Loc.T("Επαναφορά εφαρμογών από backup...", "Restoring apps from backup..."));
        try
        {
            var res = await ProcessRunner.RunAsync(
                "winget",
                $"import -i \"{dlg.FileName}\" --accept-source-agreements --accept-package-agreements --ignore-unavailable --disable-interactivity",
                timeoutMs: Timeout.Infinite, // installs every app in the backup, so no fixed limit fits
                onLine: AppendLog,
                ct: ct);

            EndOperation(res.ExitCode == 0
                ? Loc.T("Η επαναφορά ολοκληρώθηκε ✓", "Restore completed ✓")
                : Loc.T("Η επαναφορά ολοκληρώθηκε με προειδοποιήσεις (δείτε Logs).", "Restore finished with warnings (see Logs)."));
        }
        catch (OperationCanceledException)
        {
            EndOperation(Loc.T("Η επαναφορά ακυρώθηκε από τον χρήστη.", "Restore canceled by user."));
        }
    }
}
