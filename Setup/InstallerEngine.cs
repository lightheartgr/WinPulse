using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using Microsoft.Win32;

namespace WinPulseSetup;

public static class InstallerEngine
{
    public const string AppName = "WinPulse";
    public const string AppVersion = "1.3.1";
    public const string UninstallRegKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\WinPulse";
    public const string WeeklyTaskName = "WinPulseWeeklyCheck";
    private const string PayloadResourceName = "WinPulseSetup.payload.zip";
    private const string UninstallPs1Name = "Uninstall-WinPulse.ps1";
    private const string UninstallCmdName = "Uninstall.cmd";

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
            using var stream = asm.GetManifestResourceStream(PayloadResourceName)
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

    /// <summary>
    /// Removes WinPulse. Returns false if the install folder is still there because it holds files Setup did not create.
    /// </summary>
    public static async Task<bool> UninstallAsync(string installDir)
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

        return RemoveOwnedFiles(installDir);
    }

    /// <summary>
    /// Relative paths of every file Setup writes into the install folder.
    /// </summary>
    private static List<string> GetOwnedFiles()
    {
        var files = new List<string> { UninstallPs1Name, UninstallCmdName };

        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(PayloadResourceName);
        if (stream is null) return files;

        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        files.AddRange(archive.Entries
            .Where(e => !string.IsNullOrEmpty(e.Name))
            .Select(e => e.FullName.Replace('/', '\\')));
        return files;
    }

    private static List<string> GetOwnedSubDirs(IEnumerable<string> ownedFiles) => ownedFiles
        .Select(f => Path.GetDirectoryName(f) ?? string.Empty)
        .Where(d => d.Length > 0)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .OrderByDescending(d => d.Length)
        .ToList();

    /// <summary>
    /// Deletes only what Setup created. The user can install into any existing folder,
    /// so the folder itself must never be deleted recursively.
    /// </summary>
    private static bool RemoveOwnedFiles(string installDir)
    {
        var files = GetOwnedFiles();
        foreach (var file in files)
            TryDeleteFile(Path.Combine(installDir, file));

        foreach (var subDir in GetOwnedSubDirs(files))
            TryDeleteEmptyDirectory(Path.Combine(installDir, subDir));
        TryDeleteEmptyDirectory(installDir);

        return !Directory.Exists(installDir);
    }

    private static string WriteUninstallerScript(string installDir)
    {
        var psPath = Path.Combine(installDir, UninstallPs1Name);
        var cmdPath = Path.Combine(installDir, UninstallCmdName);

        static string PsList(IEnumerable<string> items) =>
            string.Join(", ", items.Select(i => $"'{i.Replace("'", "''")}'"));

        // Uninstall.cmd is still running at this point, so the delayed cmd.exe below deletes it last
        var ownedFiles = GetOwnedFiles();
        var psFiles = PsList(ownedFiles.Where(f => f != UninstallCmdName));
        var psSubDirs = PsList(GetOwnedSubDirs(ownedFiles));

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
            $procs = @(Get-Process -Name 'WinPulse' -ErrorAction SilentlyContinue)
            if ($procs.Count -gt 0) {
                $procs | Stop-Process -Force -ErrorAction SilentlyContinue
                $procs | Wait-Process -Timeout 5 -ErrorAction SilentlyContinue
            }
            schtasks.exe /Delete /TN "{{WeeklyTaskName}}" /F 2>$null | Out-Null
            Remove-Item -Force -ErrorAction SilentlyContinue "{{StartMenuShortcutPath}}"
            Remove-Item -Force -ErrorAction SilentlyContinue "{{DesktopShortcutPath}}"
            Remove-Item -Path "HKCU:\{{UninstallRegKey}}" -Recurse -Force -ErrorAction SilentlyContinue

            # Delete only the files Setup created: the folder may also hold the user's own files
            $dir = $PSScriptRoot
            foreach ($file in @({{psFiles}})) {
                Remove-Item -LiteralPath (Join-Path $dir $file) -Force -ErrorAction SilentlyContinue
            }
            foreach ($sub in @({{psSubDirs}})) {
                try { [System.IO.Directory]::Delete((Join-Path $dir $sub)) } catch { }
            }
            $left = @(Get-ChildItem -LiteralPath $dir -Force | Where-Object { $_.Name -ne '{{UninstallCmdName}}' })

            # rmdir without /s removes the folder only if it is empty
            Start-Process cmd.exe -WindowStyle Hidden -WorkingDirectory $env:SystemRoot -ArgumentList "/c ping 127.0.0.1 -n 2 >nul & del /f /q `"$dir\{{UninstallCmdName}}`" & rmdir `"$dir`""
            if (-not $Quiet) {
                $msg = "Το WinPulse απεγκαταστάθηκε."
                if ($left.Count -gt 0) { $msg += "`n`nΣτον φάκελο έμειναν αρχεία που δεν ανήκουν στο WinPulse:`n$dir" }
                [System.Windows.MessageBox]::Show(
                    $msg,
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

    private static void TryDeleteEmptyDirectory(string path)
    {
        // Non-recursive on purpose: throws if anything is left inside
        try { if (Directory.Exists(path)) Directory.Delete(path, recursive: false); } catch { }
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
