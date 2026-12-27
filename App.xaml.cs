using System.Diagnostics;
using System.Drawing;
using System.Windows;
using WinPulse.Services;

namespace WinPulse;

public partial class App : System.Windows.Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Optional --lang en / --lang el override
        var langIdx = Array.FindIndex(e.Args, a => a.Equals("--lang", StringComparison.OrdinalIgnoreCase));
        if (langIdx >= 0 && langIdx + 1 < e.Args.Length)
            Loc.SetLanguage(e.Args[langIdx + 1], persist: false);

        // Silent weekly check mode invoked by Windows Task Scheduler:
        // Zero background daemon — checks updates, shows a Windows notification only if updates exist, then exits.
        if (e.Args.Any(a => a.Equals("--notify", StringComparison.OrdinalIgnoreCase)))
        {
            await RunSilentNotifyAsync();
            return;
        }

        // CLI quick-audit mode for testing/verification without UI
        if (e.Args.Any(a => a.Equals("--cli-check", StringComparison.OrdinalIgnoreCase)))
        {
            var scanner = new UpdateScannerService();
            var result = await scanner.RunFullScanAsync();
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"WinPulse Audit ({result.Duration.TotalSeconds:0.0}s):");
            sb.AppendLine($"  Updates: {result.Updates.Count}");
            foreach (var u in result.Updates)
                sb.AppendLine($"    - [{u.SourceBadge}] {u.Name} ({u.Id}): {u.VersionDisplay} -> {u.AvailableVersion}");
            sb.AppendLine($"  Installed Apps: {result.InstalledApps.Count} (Managed: {result.InstalledApps.Count(a => a.IsManaged)}, Unmanaged: {result.InstalledApps.Count(a => !a.IsManaged)}, Orphaned: {result.InstalledApps.Count(a => a.IsOrphaned)})");
            sb.AppendLine($"  Diagnostics: {result.Diagnostics.Count}");
            foreach (var d in result.Diagnostics)
                sb.AppendLine($"    - [{d.SeverityBadge}] {d.Title}");
            sb.AppendLine($"  Cleanup Total: {Models.CleanupItem.FormatBytes(result.CleanupItems.Sum(c => c.SizeBytes))}");
            foreach (var c in result.CleanupItems.Where(x => x.SizeBytes > 0))
                sb.AppendLine($"    - {c.Name}: {c.SizeDisplay} ({c.FileCount} files)");
            sb.AppendLine($"  Essentials: {result.Essentials.Count} total ({result.Essentials.Count(x => x.IsInstalled)} installed, {result.Essentials.Count(x => x.IsGamingCore && !x.IsInstalled)} gaming core missing)");
            foreach (var es in result.Essentials.Where(x => !x.IsInstalled))
                sb.AppendLine($"    - [MISSING] [{es.CategoryBadge}] {es.Name}");

            var reportIdx = Array.FindIndex(e.Args, a => a.Equals("--report", StringComparison.OrdinalIgnoreCase));
            if (reportIdx >= 0 && reportIdx + 1 < e.Args.Length)
                System.IO.File.WriteAllText(e.Args[reportIdx + 1], sb.ToString(), System.Text.Encoding.UTF8);

            Console.WriteLine(sb.ToString());
            Shutdown(0);
            return;
        }

        ShutdownMode = ShutdownMode.OnMainWindowClose;
        var win = new MainWindow();
        MainWindow = win;
        win.Show();
    }

    private async Task RunSilentNotifyAsync()
    {
        try
        {
            var scanner = new UpdateScannerService();
            var updates = await scanner.RunQuickUpdateCheckAsync();

            if (updates.Count == 0)
            {
                Shutdown(0);
                return;
            }

            var openedUi = false;
            using var notifyIcon = new System.Windows.Forms.NotifyIcon
            {
                Icon = SystemIcons.Information,
                Visible = true,
                Text = "WinPulse"
            };

            var tcs = new TaskCompletionSource<bool>();

            notifyIcon.BalloonTipClicked += (_, _) =>
            {
                openedUi = true;
                tcs.TrySetResult(true);
            };
            notifyIcon.BalloonTipClosed += (_, _) => tcs.TrySetResult(false);

            var preview = string.Join(", ", updates.Take(3).Select(u => u.Name));
            if (updates.Count > 3) preview += $" (+{updates.Count - 3})";

            notifyIcon.ShowBalloonTip(
                10000,
                Loc.T($"WinPulse: {updates.Count} διαθέσιμες ενημερώσεις", $"WinPulse: {updates.Count} updates available"),
                Loc.T($"{preview}\nΚάντε κλικ για να ανοίξετε το WinPulse.", $"{preview}\nClick to open WinPulse."),
                System.Windows.Forms.ToolTipIcon.Info);

            // Wait up to 12 seconds for click or close, then exit cleanly (0 background footprint)
            await Task.WhenAny(tcs.Task, Task.Delay(12_000));
            notifyIcon.Visible = false;

            if (openedUi)
            {
                var exe = Net48Compat.GetCurrentExecutablePath();
                if (!string.IsNullOrWhiteSpace(exe))
                    Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
            }
        }
        catch
        {
            // Never crash silently in Task Scheduler mode
        }

        Shutdown(0);
    }
}
