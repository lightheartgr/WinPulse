using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using Microsoft.Win32;

namespace WinPulseSetup;

public static class InstallerEngine
{
    public const string AppName = "WinPulse";
    public const string AppVersion = "1.3.0";
    public const string UninstallRegKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\WinPulse";
    public const string WeeklyTaskName = "WinPulseWeeklyCheck";

    public static string DefaultInstallDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", AppName);

    public static string StartMenuShortcutPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), $"{AppName}.lnk");

    public static string DesktopShortcutPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), $"{AppName}.lnk");

    public static string? GetInstalledDirectory()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(UninstallRegKey);
            return key?.GetValue("InstallLocation")?.ToString();
        }
        catch { return null; }
    }

    public static async Task InstallAsync(
        string installDir,
        bool createStartMenu,
        bool createDesktop,
        bool enableWeeklyTask,
        Action<int, string>? onProgress = null,
        bool isGreek = true)
    {
        string T(string el, string en) => isGreek ? el : en;

        onProgress?.Invoke(10, T("Προετοιμασία φακέλου εγκατάστασης...", "Preparing installation folder..."));
        StopRunningWinPulse();

        Directory.CreateDirectory(installDir);

        onProgress?.Invoke(35, T("Αποσυμπίεση αρχείων WinPulse...", "Extracting WinPulse files..."));
        await Task.Run(() =>
        {
            var asm = Assembly.GetExecutingAssembly();
            using var stream = asm.GetManifestResourceStream("WinPulseSetup.payload.zip")
                ?? throw new InvalidOperationException(T("Δεν βρέθηκε το πακέτο αρχείων (payload.zip).", "Embedded payload.zip not found."));

            using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
            foreach (var entry in archive.Entries)
            {
                if (string.IsNullOrEmpty(entry.Name)) continue;
                var targetPath = Path.GetFullPath(Path.Combine(installDir, entry.FullName));
                if (!targetPath.StartsWith(Path.GetFullPath(installDir), StringComparison.OrdinalIgnoreCase))
                    continue;

                Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);
                entry.ExtractToFile(targetPath, overwrite: true);
            }
        });

        var exePath = Path.Combine(installDir, "WinPulse.exe");
        var icoPath = Path.Combine(installDir, "Assets", "WinPulse.ico");
        if (!File.Exists(icoPath)) icoPath = exePath;

        onProgress?.Invoke(60, T("Δημιουργία εργαλείου απεγκατάστασης...", "Creating uninstaller..."));
        var uninstallScript = WriteUninstallerScript(installDir);

        onProgress?.Invoke(75, T("Δημιουργία συντομεύσεων...", "Creating shortcuts..."));
        var desc = T("WinPulse — Ελαφρύς Διαχειριστής Ενημερώσεων & Συντήρησης", "WinPulse — Lightweight Windows Updater & Maintenance Toolkit");
        if (createStartMenu)
            CreateShortcut(StartMenuShortcutPath, exePath, installDir, icoPath, desc);

        if (createDesktop)
            CreateShortcut(DesktopShortcutPath, exePath, installDir, icoPath, desc);

        onProgress?.Invoke(88, T("Καταχώρηση στις Εφαρμογές των Windows...", "Registering in Windows Apps & Features..."));
        RegisterUninstallEntry(installDir, icoPath, uninstallScript);

        if (enableWeeklyTask)
        {
            onProgress?.Invoke(94, T("Ρύθμιση εβδομαδιαίας ειδοποίησης (Task Scheduler)...", "Configuring weekly check (Task Scheduler)..."));
            await RunHiddenAsync("schtasks.exe",
                $"/Create /TN \"{WeeklyTaskName}\" /TR \"\\\"{exePath}\\\" --notify\" /SC WEEKLY /D SUN /ST 12:00 /F");
        }

        onProgress?.Invoke(100, T("Η εγκατάσταση ολοκληρώθηκε επιτυχώς!", "Installation completed successfully!"));
    }

    public static async Task UninstallAsync(string installDir)
    {
        StopRunningWinPulse();

        // Remove Task Scheduler entry if present
        await RunHiddenAsync("schtasks.exe", $"/Delete /TN \"{WeeklyTaskName}\" /F");

        // Remove shortcuts
        TryDeleteFile(StartMenuShortcutPath);
        TryDeleteFile(DesktopShortcutPath);

        // Remove Uninstall Registry key
        try
        {
            Registry.CurrentUser.DeleteSubKeyTree(UninstallRegKey, throwOnMissingSubKey: false);
        }
        catch { }

        // Remove installation directory
        try
        {
            if (Directory.Exists(installDir))
                Directory.Delete(installDir, recursive: true);
        }
        catch { }
    }

    private static string WriteUninstallerScript(string installDir)
    {
        var psPath = Path.Combine(installDir, "Uninstall-WinPulse.ps1");
        var cmdPath = Path.Combine(installDir, "Uninstall.cmd");

        var psContent = $$"""
            param([switch]$Quiet)
            Add-Type -AssemblyName PresentationFramework
            if (-not $Quiet) {
                $ans = [System.Windows.MessageBox]::Show(
                    "Θέλεις να απεγκαταστήσεις το WinPulse από τον υπολογιστή;",
                    "Απεγκατάσταση WinPulse",
                    [System.Windows.MessageBoxButton]::YesNo,
                    [System.Windows.MessageBoxImage]::Question)
                if ($ans -ne [System.Windows.MessageBoxResult]::Yes) { exit 0 }
            }
            Get-Process -Name 'WinPulse' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
            schtasks.exe /Delete /TN "{{WeeklyTaskName}}" /F 2>$null | Out-Null
            Remove-Item -Force -ErrorAction SilentlyContinue "{{StartMenuShortcutPath}}"
            Remove-Item -Force -ErrorAction SilentlyContinue "{{DesktopShortcutPath}}"
            Remove-Item -Path "HKCU:\{{UninstallRegKey}}" -Recurse -Force -ErrorAction SilentlyContinue
            $dir = "{{installDir}}"
            Start-Process cmd.exe -WindowStyle Hidden -ArgumentList "/c ping 127.0.0.1 -n 2 >nul & rmdir /s /q `"$dir`""
            if (-not $Quiet) {
                [System.Windows.MessageBox]::Show(
                    "Το WinPulse απεγκαταστάθηκε πλήρως.",
                    "WinPulse",
                    [System.Windows.MessageBoxButton]::OK,
                    [System.Windows.MessageBoxImage]::Information) | Out-Null
            }
            """;

        File.WriteAllText(psPath, psContent, System.Text.Encoding.UTF8);

        var cmdContent = $"@echo off\r\npowershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"%~dp0Uninstall-WinPulse.ps1\" %*\r\n";
        File.WriteAllText(cmdPath, cmdContent, System.Text.Encoding.ASCII);

        return cmdPath;
    }

    private static void RegisterUninstallEntry(string installDir, string icoPath, string uninstallCmd)
    {
        long totalBytes = 0;
        foreach (var f in Directory.EnumerateFiles(installDir, "*", SearchOption.AllDirectories))
        {
            try { totalBytes += new FileInfo(f).Length; } catch { }
        }
        int sizeKb = Math.Max(1, (int)(totalBytes / 1024));

        using var key = Registry.CurrentUser.CreateSubKey(UninstallRegKey);
        key.SetValue("DisplayName", AppName);
        key.SetValue("DisplayVersion", AppVersion);
        key.SetValue("Publisher", AppName);
        key.SetValue("InstallLocation", installDir);
        key.SetValue("DisplayIcon", icoPath);
        key.SetValue("UninstallString", $"\"{uninstallCmd}\"");
        key.SetValue("QuietUninstallString", $"\"{uninstallCmd}\" -Quiet");
        key.SetValue("EstimatedSize", sizeKb, RegistryValueKind.DWord);
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
    }

    private static void CreateShortcut(string shortcutPath, string targetPath, string workingDir, string iconPath, string description)
    {
        try
        {
            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType is null) return;
            dynamic shell = Activator.CreateInstance(shellType)!;
            dynamic shortcut = shell.CreateShortcut(shortcutPath);
            shortcut.TargetPath = targetPath;
            shortcut.WorkingDirectory = workingDir;
            shortcut.IconLocation = iconPath;
            shortcut.Description = description;
            shortcut.Save();
        }
        catch
        {
            // Ignore shortcut creation errors
        }
    }

    private static void StopRunningWinPulse()
    {
        foreach (var proc in Process.GetProcessesByName("WinPulse"))
        {
            try
            {
                proc.Kill();
                proc.WaitForExit(3000);
            }
            catch { }
        }
    }

    private static void TryDeleteFile(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }

    private static async Task RunHiddenAsync(string file, string args)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo
            {
                FileName = file,
                Arguments = args,
                UseShellExecute = false,
                CreateNoWindow = true
            });
            if (p is not null) await Task.Run(() => p.WaitForExit());
        }
        catch { }
    }
}
