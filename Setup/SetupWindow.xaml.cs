using System.Diagnostics;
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
    private string _installedExePath = string.Empty;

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
        if (!string.IsNullOrWhiteSpace(existing) && Directory.Exists(existing))
        {
            BtnUninstall.Visibility = Visibility.Visible;
            BtnInstall.Content = "Ενημέρωση / Επανεγκατάσταση";
        }
    }

    private void BtnBrowse_Click(object sender, RoutedEventArgs e)
    {
        using var dlg = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "Επιλέξτε φάκελο εγκατάστασης για το WinPulse",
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
            System.Windows.MessageBox.Show("Παρακαλώ επίλεξε έγκυρο φάκελο εγκατάστασης.", "WinPulse Setup");
            return;
        }

        BtnInstall.IsEnabled = false;
        BtnBrowse.IsEnabled = false;
        BtnUninstall.IsEnabled = false;
        TxtInstallDir.IsEnabled = false;

        try
        {
            await InstallerEngine.InstallAsync(
                dir,
                ChkStartMenu.IsChecked == true,
                ChkDesktop.IsChecked == true,
                ChkWeekly.IsChecked == true,
                (pct, msg) => Dispatcher.InvokeAsync(() =>
                {
                    ProgressBar.Value = pct;
                    TxtProgress.Text = msg;
                }));

            _finished = true;
            _installedExePath = Path.Combine(dir, "WinPulse.exe");
            BtnInstall.Content = ChkLaunch.IsChecked == true ? "Ολοκλήρωση & Εκκίνηση" : "Ολοκλήρωση";
            BtnInstall.IsEnabled = true;
            BtnCancel.Visibility = Visibility.Collapsed;
        }
        catch (Exception ex)
        {
            TxtProgress.Text = $"Σφάλμα: {ex.Message}";
            System.Windows.MessageBox.Show($"Αποτυχία εγκατάστασης:\n{ex.Message}", "WinPulse Setup",
                MessageBoxButton.OK, MessageBoxImage.Error);
            BtnInstall.IsEnabled = true;
            BtnBrowse.IsEnabled = true;
            TxtInstallDir.IsEnabled = true;
        }
    }

    private async void BtnUninstall_Click(object sender, RoutedEventArgs e)
    {
        var dir = TxtInstallDir.Text.Trim();
        var confirm = System.Windows.MessageBox.Show(
            $"Να απεγκατασταθεί το WinPulse από:\n{dir};",
            "Απεγκατάσταση WinPulse",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes) return;

        BtnUninstall.IsEnabled = false;
        BtnInstall.IsEnabled = false;
        TxtProgress.Text = "Απεγκατάσταση...";
        ProgressBar.IsIndeterminate = true;

        await InstallerEngine.UninstallAsync(dir);

        ProgressBar.IsIndeterminate = false;
        ProgressBar.Value = 100;
        TxtProgress.Text = "Η απεγκατάσταση ολοκληρώθηκε.";
        BtnUninstall.Visibility = Visibility.Collapsed;
        BtnInstall.Content = "Εγκατάσταση";
        BtnInstall.IsEnabled = true;
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e) => Close();
}
