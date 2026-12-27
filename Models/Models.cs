using System.ComponentModel;
using System.Runtime.CompilerServices;
using WinPulse.Services;

namespace WinPulse.Models;

public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }
}

public enum PackageSource
{
    WinGet,
    MsStore,
    Chocolatey,
    Npm,
    Pip,
    Cargo,
    RegistryOnly
}

public class UpdateItem : ObservableObject
{
    private bool _isSelected = true;
    private string _status = Loc.T("Διαθέσιμη", "Available");

    public string Name { get; set; } = string.Empty;
    public string Id { get; set; } = string.Empty;
    public string CurrentVersion { get; set; } = string.Empty;
    public string AvailableVersion { get; set; } = string.Empty;
    public PackageSource Source { get; set; }
    public bool IsUnknownVersion { get; set; }
    public bool RequiresAdmin { get; set; }

    public string SourceBadge => Source switch
    {
        PackageSource.WinGet => "WinGet",
        PackageSource.MsStore => "MS Store",
        PackageSource.Chocolatey => "Choco",
        PackageSource.Npm => "npm",
        PackageSource.Pip => "pip",
        PackageSource.Cargo => "cargo",
        _ => Loc.T("Άλλο", "Other")
    };

    public string SourceColor => Source switch
    {
        PackageSource.WinGet => "#2563EB",
        PackageSource.MsStore => "#0284C7",
        PackageSource.Chocolatey => "#B45309",
        PackageSource.Npm => "#DC2626",
        PackageSource.Pip => "#059669",
        PackageSource.Cargo => "#EA580C",
        _ => "#475569"
    };

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public string Status
    {
        get => _status;
        set => SetProperty(ref _status, value);
    }

    public string VersionDisplay => IsUnknownVersion
        ? Loc.T("Άγνωστη (Unknown)", "Unknown")
        : (string.IsNullOrWhiteSpace(CurrentVersion) ? "—" : CurrentVersion);
}

public class InstalledAppItem : ObservableObject
{
    private string _matchHint = string.Empty;

    public string Name { get; set; } = string.Empty;
    public string Publisher { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string InstallLocation { get; set; } = string.Empty;
    public string UninstallString { get; set; } = string.Empty;
    public string RegistryKeyPath { get; set; } = string.Empty;
    public string ManagerTag { get; set; } = "Unmanaged";
    public string ManagerId { get; set; } = string.Empty;
    public bool IsManaged => ManagerTag != "Unmanaged";
    public bool IsOrphaned { get; set; }
    public long EstimatedSizeKb { get; set; }

    public string ManagerDisplay => ManagerTag == "Unmanaged"
        ? Loc.T("Χωρίς Manager", "Unmanaged")
        : ManagerTag;

    public string SizeDisplay => EstimatedSizeKb <= 0
        ? "—"
        : EstimatedSizeKb >= 1024 * 1024
            ? $"{EstimatedSizeKb / (1024.0 * 1024.0):0.0} GB"
            : EstimatedSizeKb >= 1024
                ? $"{EstimatedSizeKb / 1024.0:0.0} MB"
                : $"{EstimatedSizeKb} KB";

    public string BadgeColor => ManagerTag switch
    {
        "WinGet" => "#2563EB",
        "MS Store" => "#0284C7",
        "Choco" => "#B45309",
        "WinGet + Choco" => "#7C3AED",
        _ => "#475569"
    };

    public string MatchHint
    {
        get => _matchHint;
        set => SetProperty(ref _matchHint, value);
    }
}

public enum DiagnosticSeverity
{
    Info,
    Warning,
    Critical
}

public enum DiagnosticFixKind
{
    None,
    WinGetSourceUpdate,
    WinGetSourceReset,
    UpgradeUnknownViaWinGet,
    PinUnknownPackages,
    RemoveChocoOldFile,
    CleanOrphanedRegistry,
    OpenTaskManagerStartup,
    RunSfcScan,
    RunDismRestore,
    OpenWindowsUpdate,
    FlushDnsCache,
    OpenGamingSettings
}

public class DiagnosticItem : ObservableObject
{
    private string _status = Loc.T("Εκκρεμεί", "Pending");

    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Recommendation { get; set; } = string.Empty;
    public DiagnosticSeverity Severity { get; set; } = DiagnosticSeverity.Info;
    public DiagnosticFixKind FixKind { get; set; } = DiagnosticFixKind.None;
    public string ActionLabel { get; set; } = Loc.T("Εκτέλεση", "Run");
    public bool RequiresAdmin { get; set; }
    public List<string> TargetIds { get; set; } = new();

    public bool HasAction => FixKind != DiagnosticFixKind.None;
    public string RecommendationPrefix => Loc.T("Πρόταση: ", "Suggestion: ");

    public string SeverityBadge => Severity switch
    {
        DiagnosticSeverity.Critical => Loc.T("Σημαντικό", "Critical"),
        DiagnosticSeverity.Warning => Loc.T("Προσοχή", "Warning"),
        _ => Loc.T("Πρόταση", "Suggestion")
    };

    public string SeverityColor => Severity switch
    {
        DiagnosticSeverity.Critical => "#DC2626",
        DiagnosticSeverity.Warning => "#D97706",
        _ => "#2563EB"
    };

    public string Status
    {
        get => _status;
        set => SetProperty(ref _status, value);
    }
}

public enum CleanupKind
{
    DirectoryFiles,
    RecycleBin,
    NpmCacheClean,
    PipCachePurge
}

public class CleanupItem : ObservableObject
{
    private bool _isSelected = true;
    private long _sizeBytes;
    private int _fileCount;
    private string _status = Loc.T("Έτοιμο", "Ready");

    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public List<string> Paths { get; set; } = new();
    public CleanupKind Kind { get; set; } = CleanupKind.DirectoryFiles;
    public bool RequiresAdmin { get; set; }
    public string SafetyTag { get; set; } = Loc.T("Ασφαλές", "Safe");

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public long SizeBytes
    {
        get => _sizeBytes;
        set
        {
            if (SetProperty(ref _sizeBytes, value))
                OnPropertyChanged(nameof(SizeDisplay));
        }
    }

    public int FileCount
    {
        get => _fileCount;
        set => SetProperty(ref _fileCount, value);
    }

    public string Status
    {
        get => _status;
        set => SetProperty(ref _status, value);
    }

    public string SizeDisplay => FormatBytes(SizeBytes);

    public static string FormatBytes(long bytes)
    {
        if (bytes <= 0) return "0 MB";
        if (bytes >= 1024L * 1024 * 1024) return $"{bytes / (1024.0 * 1024.0 * 1024.0):0.00} GB";
        if (bytes >= 1024L * 1024) return $"{bytes / (1024.0 * 1024.0):0.0} MB";
        if (bytes >= 1024L) return $"{bytes / 1024.0:0.0} KB";
        return $"{bytes} B";
    }
}

public class ScanResult
{
    public List<UpdateItem> Updates { get; set; } = new();
    public List<InstalledAppItem> InstalledApps { get; set; } = new();
    public List<DiagnosticItem> Diagnostics { get; set; } = new();
    public List<CleanupItem> CleanupItems { get; set; } = new();
    public List<EssentialPackageItem> Essentials { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
    public TimeSpan Duration { get; set; }
    public Dictionary<string, bool> AvailableManagers { get; set; } = new();
}

public enum EssentialCategory
{
    StoreAndSystem,
    GamingRuntime,
    MediaCodec,
    Utility
}

public enum EssentialInstallKind
{
    WinGetPackage,
    MicrosoftStoreInstall,
    WinGetBootstrap,
    DismFeature,
    GreekFullLanguageIoT,
    GreekLocaleKeyboardOnly
}

public class EssentialPackageItem : ObservableObject
{
    private bool _isSelected;
    private bool _isInstalled;
    private string _status = Loc.T("Έλεγχος...", "Checking...");

    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public EssentialCategory Category { get; set; }
    public EssentialInstallKind InstallKind { get; set; } = EssentialInstallKind.WinGetPackage;
    public string WinGetSource { get; set; } = "winget";
    public string DetectionHint { get; set; } = string.Empty;
    public bool RequiresAdmin { get; set; }
    public bool IsGamingCore { get; set; }

    public string CategoryBadge => Category switch
    {
        EssentialCategory.StoreAndSystem => Loc.T("Σύστημα / Store", "System / Store"),
        EssentialCategory.GamingRuntime => "Gaming Runtime",
        EssentialCategory.MediaCodec => "Codec",
        EssentialCategory.Utility => Loc.T("Εργαλείο", "Utility"),
        _ => Loc.T("Άλλο", "Other")
    };

    public string CategoryColor => Category switch
    {
        EssentialCategory.StoreAndSystem => "#7C3AED",
        EssentialCategory.GamingRuntime => "#059669",
        EssentialCategory.MediaCodec => "#0284C7",
        EssentialCategory.Utility => "#D97706",
        _ => "#475569"
    };

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public bool IsInstalled
    {
        get => _isInstalled;
        set
        {
            if (SetProperty(ref _isInstalled, value))
                OnPropertyChanged(nameof(InstalledBadge));
        }
    }

    public string InstalledBadge => IsInstalled ? Loc.T("Εγκατεστημένο ✓", "Installed ✓") : Loc.T("Δεν βρέθηκε", "Not found");

    public string Status
    {
        get => _status;
        set => SetProperty(ref _status, value);
    }
}
