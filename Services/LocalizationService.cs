using System.Globalization;
using System.IO;

namespace WinPulse.Services;

public static class Loc
{
    private static readonly string PrefPath = ResolvePrefPath();

    private static string ResolvePrefPath()
    {
        try
        {
            var exe = Net48Compat.GetCurrentExecutablePath();
            var exeName = Path.GetFileName(exe);
            var exeDir = Path.GetDirectoryName(exe);
            if (!string.IsNullOrWhiteSpace(exeName) &&
                exeName.Contains("Portable", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(exeDir))
            {
                return Path.Combine(exeDir!, "WinPulse.lang");
            }
        }
        catch { }

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WinPulse",
            "lang.txt");
    }

    public static string CurrentLang { get; private set; } = DetectInitialLanguage();

    public static bool IsGreek => CurrentLang.Equals("el", StringComparison.OrdinalIgnoreCase);
    public static bool IsEnglish => !IsGreek;

    private static string DetectInitialLanguage()
    {
        try
        {
            if (File.Exists(PrefPath))
            {
                var saved = File.ReadAllText(PrefPath).Trim().ToLowerInvariant();
                if (saved is "el" or "en") return saved;
            }
        }
        catch { }

        var ui = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return ui.Equals("el", StringComparison.OrdinalIgnoreCase) ? "el" : "en";
    }

    public static void SetLanguage(string lang, bool persist = true)
    {
        CurrentLang = lang.Equals("el", StringComparison.OrdinalIgnoreCase) ? "el" : "en";
        if (!persist) return;

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PrefPath)!);
            File.WriteAllText(PrefPath, CurrentLang);
        }
        catch { }
    }

    public static void ToggleLanguage() => SetLanguage(IsGreek ? "en" : "el", persist: true);

    /// <summary>
    /// Returns Greek or English string based on active language.
    /// </summary>
    public static string T(string el, string en) => IsGreek ? el : en;
}
