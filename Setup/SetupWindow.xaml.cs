using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace WinPulseSetup;

public partial class SetupWindow : Window
{
    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private bool _finished;
    private bool _isExisting;
    private bool _isGreek = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("el", StringComparison.OrdinalIgnoreCase);
    private string _installedExePath = string.Empty;

    private string T(string el, string en) => _isGreek ? el : en;

    public SetupWindow()
    {
        InitializeComponent();

        SourceInitialized += (_, _) =>
        {
            try
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                int dark = 1;
                DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int));
            }
            catch { }
        };

        var existing = InstallerEngine.GetInstalledDirectory();
        TxtInstallDir.Text = string.IsNullOrWhiteSpace(existing) ? InstallerEngine.DefaultInstallDir : existing;
        _isExisting = !string.IsNullOrWhiteSpace(existing) && Directory.Exists(existing);
        if (_isExisting)
            BtnUninstall.Visibility = Visibility.Visible;

        ApplyLanguage();
    }

    private void ApplyLanguage()
    {
        Title = T("Εγκατάσταση WinPulse v1.3", "WinPulse Setup v1.3");
        TxtTitle.Text = T("Εγκατάσταση WinPulse v1.3", "WinPulse Setup v1.3");
        TxtSubtitle.Text = T(
            "Ελαφρύς Διαχειριστής Ενημερώσεων, Διορθώσεων & Καθαρισμού",
            "Lightweight Windows Updater, Diagnostics & Cleanup Toolkit");
        BtnLang.Content = _isGreek ? "🌐 EN" : "🌐 ΕΛ";

        LblInstallDir.Text = T("Φάκελος εγκατάστασης", "Installation folder");
        BtnBrowse.Content = T("Επιλογή...", "Browse...");
        LblOptions.Text = T("Επιλογές", "Options");

        ChkStartMenu.Content = T("Δημιουργία συντόμευσης στο Μενού Έναρξης (Start Menu)", "Create Start Menu shortcut");
        ChkDesktop.Content = T("Δημιουργία συντόμευσης στην Επιφάνεια Εργασίας (Desktop)", "Create Desktop shortcut");
        ChkWeekly.Content = T("Ενεργοποίηση εβδομαδιαίας ειδοποίησης (Task Scheduler • 0 MB RAM)", "Enable weekly notifications (Task Scheduler • 0 MB RAM)");
        ChkLaunch.Content = T("Εκκίνηση του WinPulse μετά την εγκατάσταση", "Launch WinPulse after installation");
        TxtFootNote.Text = T(
            "✓ Χωρίς Admin • Κανονική απεγκατάσταση από Ρυθμίσεις Windows → Εφαρμογές • Windows 10/11 & IoT LTSC",
            "✓ No Admin required • Clean uninstall via Windows Settings → Apps • Windows 10/11 & IoT LTSC");

        BtnUninstall.Content = T("Απεγκατάσταση", "Uninstall");
        BtnCancel.Content = T("Ακύρωση", "Cancel");

        if (_finished)
        {
            BtnInstall.Content = ChkLaunch.IsChecked == true
                ? T("Ολοκλήρωση & Εκκίνηση", "Finish & Launch")
                : T("Ολοκλήρωση", "Finish");
            TxtProgress.Text = T("Η εγκατάσταση ολοκληρώθηκε επιτυχώς!", "Installation completed successfully!");
        }
        else
        {
            BtnInstall.Content = _isExisting
                ? T("Ενημέρωση / Επανεγκατάσταση", "Update / Reinstall")
                : T("Εγκατάσταση", "Install");
            TxtProgress.Text = T("Έτοιμο για εγκατάσταση.", "Ready to install.");
        }
    }

    private void BtnLang_Click(object sender, RoutedEventArgs e)
    {
        _isGreek = !_isGreek;
        ApplyLanguage();
    }

    private void BtnBrowse_Click(object sender, RoutedEventArgs e)
    {
        using var dlg = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = T("Επιλέξτε φάκελο εγκατάστασης για το WinPulse", "Select installation folder for WinPulse"),
            SelectedPath = TxtInstallDir.Text
        };
        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            var picked = dlg.SelectedPath;
            if (!picked.EndsWith("WinPulse", StringComparison.OrdinalIgnoreCase))
                picked = Path.Combine(picked, "WinPulse");
            TxtInstallDir.Text = picked;
        }
    }

    private async void BtnInstall_Click(object sender, RoutedEventArgs e)
    {
        if (_finished)
        {
            if (ChkLaunch.IsChecked == true && File.Exists(_installedExePath))
                Process.Start(new ProcessStartInfo(_installedExePath) { UseShellExecute = true });
            Close();
            return;
        }

        var dir = TxtInstallDir.Text.Trim();
        if (string.IsNullOrWhiteSpace(dir))
        {
            System.Windows.MessageBox.Show(T("Παρακαλώ επίλεξε έγκυρο φάκελο εγκατάστασης.", "Please select a valid installation folder."), "WinPulse Setup");
            return;
        }

        BtnInstall.IsEnabled = false;
        BtnBrowse.IsEnabled = false;
        BtnUninstall.IsEnabled = false;
        TxtInstallDir.IsEnabled = false;

        try
        {
            // Persist selected setup language so WinPulse launches in the same language
            try
            {
                var prefDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinPulse");
                Directory.CreateDirectory(prefDir);
                File.WriteAllText(Path.Combine(prefDir, "lang.txt"), _isGreek ? "el" : "en");
            }
            catch { }

            await InstallerEngine.InstallAsync(
                dir,
                ChkStartMenu.IsChecked == true,
                ChkDesktop.IsChecked == true,
                ChkWeekly.IsChecked == true,
                (pct, msg) => Dispatcher.InvokeAsync(() =>
                {
                    ProgressBar.Value = pct;
                    TxtProgress.Text = msg;
                }),
                isGreek: _isGreek);

            _finished = true;
            _installedExePath = Path.Combine(dir, "WinPulse.exe");
            BtnInstall.Content = ChkLaunch.IsChecked == true
                ? T("Ολοκλήρωση & Εκκίνηση", "Finish & Launch")
                : T("Ολοκλήρωση", "Finish");
            BtnInstall.IsEnabled = true;
            BtnCancel.Visibility = Visibility.Collapsed;
        }
        catch (Exception ex)
        {
            TxtProgress.Text = $"{T("Σφάλμα", "Error")}: {ex.Message}";
            System.Windows.MessageBox.Show($"{T("Αποτυχία εγκατάστασης", "Installation failed")}:\n{ex.Message}", "WinPulse Setup",
                MessageBoxButton.OK, MessageBoxImage.Error);
            BtnInstall.IsEnabled = true;
            BtnBrowse.IsEnabled = true;
            TxtInstallDir.IsEnabled = true;
        }
    }

    private async void BtnUninstall_Click(object sender, RoutedEventArgs e)
    {
        // Uninstall from the registered folder, not from whatever the editable text box holds now
        var dir = InstallerEngine.GetInstalledDirectory() ?? InstallerEngine.DefaultInstallDir;
        var confirm = System.Windows.MessageBox.Show(
            T($"Να απεγκατασταθεί το WinPulse από:\n{dir};", $"Uninstall WinPulse from:\n{dir}?"),
            T("Απεγκατάσταση WinPulse", "Uninstall WinPulse"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes) return;

        BtnUninstall.IsEnabled = false;
        BtnInstall.IsEnabled = false;
        TxtProgress.Text = T("Απεγκατάσταση...", "Uninstalling...");
        ProgressBar.IsIndeterminate = true;

        bool folderRemoved = await InstallerEngine.UninstallAsync(dir);

        ProgressBar.IsIndeterminate = false;
        ProgressBar.Value = 100;
        TxtProgress.Text = folderRemoved
            ? T("Η απεγκατάσταση ολοκληρώθηκε.", "Uninstall complete.")
            : T("Η απεγκατάσταση ολοκληρώθηκε. Στον φάκελο έμειναν άλλα αρχεία.", "Uninstall complete. Other files were left in the folder.");
        BtnUninstall.Visibility = Visibility.Collapsed;
        _isExisting = false;
        BtnInstall.Content = T("Εγκατάσταση", "Install");
        BtnInstall.IsEnabled = true;
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e) => Close();
}
