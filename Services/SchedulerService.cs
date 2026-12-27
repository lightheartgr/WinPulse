namespace WinPulse.Services;

public static class SchedulerService
{
    private const string TaskName = "WinPulseWeeklyCheck";

    public static async Task<bool> IsWeeklyCheckEnabledAsync()
    {
        var res = await ProcessRunner.RunAsync("schtasks", $"/Query /TN \"{TaskName}\"", timeoutMs: 10_000);
        return res.ExitCode == 0;
    }

    public static async Task<(bool Success, string Message)> EnableWeeklyCheckAsync(string dayOfWeek = "SUN", string startTime = "12:00")
    {
        var exePath = Net48Compat.GetCurrentExecutablePath();
        if (string.IsNullOrWhiteSpace(exePath))
            return (false, Loc.T("Δεν βρέθηκε η διαδρομή του WinPulse.exe.", "Could not locate WinPulse.exe."));

        // Runs silently once a week via Windows Task Scheduler (zero background daemon!)
        var cmd = $"\\\"{exePath}\\\" --notify";
        var args = $"/Create /TN \"{TaskName}\" /TR \"{cmd}\" /SC WEEKLY /D {dayOfWeek} /ST {startTime} /F";

        var res = await ProcessRunner.RunAsync("schtasks", args, timeoutMs: 15_000);
        if (res.ExitCode == 0)
            return (true, Loc.T(
                $"Ενεργοποιήθηκε εβδομαδιαίος έλεγχος (κάθε Κυριακή στις {startTime}) χωρίς background process.",
                $"Weekly check enabled (every Sunday at {startTime}) with zero background process."));

        return (false, string.IsNullOrWhiteSpace(res.StdErr) ? res.StdOut.Trim() : res.StdErr.Trim());
    }

    public static async Task<(bool Success, string Message)> DisableWeeklyCheckAsync()
    {
        var res = await ProcessRunner.RunAsync("schtasks", $"/Delete /TN \"{TaskName}\" /F", timeoutMs: 15_000);
        if (res.ExitCode == 0)
            return (true, Loc.T(
                "Απενεργοποιήθηκε ο εβδομαδιαίος έλεγχος από το Task Scheduler.",
                "Weekly check disabled in Windows Task Scheduler."));

        return (false, string.IsNullOrWhiteSpace(res.StdErr) ? res.StdOut.Trim() : res.StdErr.Trim());
    }
}
