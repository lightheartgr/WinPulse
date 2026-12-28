using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Text;

namespace WinPulse.Services;

public record CommandResult(int ExitCode, string StdOut, string StdErr, bool TimedOut = false);

public static class ProcessRunner
{
    /// <summary>
    /// Limit for one install/upgrade. A timeout kills the process half-way through the install,
    /// so this only guards against a hung installer: large downloads on slow lines must fit.
    /// </summary>
    public const int InstallTimeoutMs = 2 * 60 * 60 * 1000;

    public static bool IsAdministrator()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    public static bool CommandExists(string command)
    {
        return FindExecutable(command) is not null;
    }

    public static string? FindExecutable(string command)
    {
        if (File.Exists(command)) return command;

        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        var pathext = new[] { ".exe", ".cmd", ".bat", ".com" };
        bool hasWinExt = pathext.Any(ext => command.EndsWith(ext, StringComparison.OrdinalIgnoreCase));

        foreach (var dir in pathEnv.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmed = dir.Trim().Trim('"');
            if (string.IsNullOrWhiteSpace(trimmed)) continue;

            try
            {
                if (hasWinExt)
                {
                    var direct = Path.Combine(trimmed, command);
                    if (File.Exists(direct)) return direct;
                    continue;
                }

                foreach (var ext in pathext)
                {
                    var candidate = Path.Combine(trimmed, command + ext);
                    if (File.Exists(candidate)) return candidate;
                }
            }
            catch
            {
                // Ignore invalid PATH segments
            }
        }

        // Explicit fallback for WinGet App Execution Alias on fresh Windows / IoT LTSC
        if (command.Equals("winget", StringComparison.OrdinalIgnoreCase) ||
            command.Equals("winget.exe", StringComparison.OrdinalIgnoreCase))
        {
            var localWinApps = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Microsoft", "WindowsApps", "winget.exe");
            if (File.Exists(localWinApps)) return localWinApps;
        }

        return null;
    }

    public static async Task<CommandResult> RunAsync(
        string fileName,
        string arguments,
        int timeoutMs = 90_000,
        Action<string>? onLine = null,
        CancellationToken ct = default)
    {
        var resolved = FindExecutable(fileName) ?? fileName;
        var isBatch = resolved.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase)
                   || resolved.EndsWith(".bat", StringComparison.OrdinalIgnoreCase);

        var psi = new ProcessStartInfo
        {
            FileName = isBatch ? "cmd.exe" : resolved,
            Arguments = isBatch ? $"/c \"\"{resolved}\" {arguments}\"" : arguments,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        // Ensure UTF-8 output for CLI tools like pip/python/winget
        psi.Environment["PYTHONIOENCODING"] = "utf-8";
        psi.Environment["PYTHONUTF8"] = "1";

        using var process = new Process { StartInfo = psi };
        var stdout = new StringBuilder();
        var stderr = new StringBuilder();

        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is null) return;
            lock (stdout) stdout.AppendLine(e.Data);
            onLine?.Invoke(e.Data);
        };

        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is null) return;
            lock (stderr) stderr.AppendLine(e.Data);
            onLine?.Invoke(e.Data);
        };

        try
        {
            if (!process.Start())
                return new CommandResult(-1, string.Empty, $"Failed to start {fileName}");
        }
        catch (Exception ex)
        {
            return new CommandResult(-1, string.Empty, ex.Message);
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(timeoutMs);

        try
        {
            await process.WaitForExitCompatAsync(timeoutCts.Token);
            // Ensure async streams finish flushing
            process.WaitForExit();
            return new CommandResult(process.ExitCode, stdout.ToString(), stderr.ToString());
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited)
                    process.Kill();
            }
            catch
            {
                // Ignore kill errors
            }

            if (ct.IsCancellationRequested)
                throw;

            return new CommandResult(-1, stdout.ToString(), stderr.ToString() + "\n[Timeout]", TimedOut: true);
        }
    }

    public static bool RestartAsAdministrator()
    {
        var exePath = Net48Compat.GetCurrentExecutablePath();
        if (string.IsNullOrWhiteSpace(exePath)) return false;

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = exePath,
                UseShellExecute = true,
                Verb = "runas"
            });
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static async Task<int> RunElevatedWaitAsync(string fileName, string arguments, bool keepWindowOpen = false)
    {
        var psi = new ProcessStartInfo
        {
            FileName = keepWindowOpen ? "cmd.exe" : fileName,
            Arguments = keepWindowOpen ? $"/k \"{fileName} {arguments}\"" : arguments,
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = keepWindowOpen ? ProcessWindowStyle.Normal : ProcessWindowStyle.Hidden
        };

        try
        {
            using var proc = Process.Start(psi);
            if (proc is null) return -1;
            await proc.WaitForExitCompatAsync();
            return proc.ExitCode;
        }
        catch
        {
            return -1;
        }
    }
}
