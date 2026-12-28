using System.Windows;

namespace WinPulseSetup;

public partial class App : System.Windows.Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (e.Args.Any(a => a.Equals("--silent", StringComparison.OrdinalIgnoreCase)))
        {
            string dir = InstallerEngine.DefaultInstallDir;
            int idx = Array.FindIndex(e.Args, a => a.Equals("--dir", StringComparison.OrdinalIgnoreCase));
            if (idx >= 0 && idx + 1 < e.Args.Length) dir = e.Args[idx + 1];

            bool createDesktop = !e.Args.Any(a => a.Equals("--no-desktop", StringComparison.OrdinalIgnoreCase));
            bool createStartMenu = !e.Args.Any(a => a.Equals("--no-startmenu", StringComparison.OrdinalIgnoreCase));
            bool weekly = e.Args.Any(a => a.Equals("--weekly", StringComparison.OrdinalIgnoreCase));

            try
            {
                await InstallerEngine.InstallAsync(dir, createStartMenu, createDesktop, weekly);
                Shutdown(0);
            }
            catch
            {
                Shutdown(1);
            }
            return;
        }

        if (e.Args.Any(a => a.Equals("--uninstall", StringComparison.OrdinalIgnoreCase)))
        {
            string dir = InstallerEngine.GetInstalledDirectory() ?? InstallerEngine.DefaultInstallDir;
            int idx = Array.FindIndex(e.Args, a => a.Equals("--dir", StringComparison.OrdinalIgnoreCase));
            if (idx >= 0 && idx + 1 < e.Args.Length) dir = e.Args[idx + 1];

            bool quiet = e.Args.Any(a => a.Equals("--quiet", StringComparison.OrdinalIgnoreCase));
            if (!quiet)
            {
                var confirm = System.Windows.MessageBox.Show(
                    $"Θέλεις να απεγκαταστήσεις το WinPulse από:\n{dir}\n\nΘα αφαιρεθούν τα αρχεία, οι συντομεύσεις και τυχόν προγραμματισμένος έλεγχος.",
                    "Απεγκατάσταση WinPulse",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);
                if (confirm != MessageBoxResult.Yes)
                {
                    Shutdown(0);
                    return;
                }
            }

            bool folderRemoved = await InstallerEngine.UninstallAsync(dir);
            if (!quiet)
            {
                System.Windows.MessageBox.Show(
                    folderRemoved
                        ? "Το WinPulse απεγκαταστάθηκε πλήρως."
                        : $"Το WinPulse απεγκαταστάθηκε.\n\nΣτον φάκελο έμειναν άλλα αρχεία:\n{dir}",
                    "WinPulse Setup",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            Shutdown(0);
            return;
        }

        ShutdownMode = ShutdownMode.OnMainWindowClose;
        var win = new SetupWindow();
        MainWindow = win;
        win.Show();
    }
}
