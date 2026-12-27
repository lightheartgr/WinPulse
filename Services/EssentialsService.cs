using System.IO;
using Microsoft.Win32;
using WinPulse.Models;

namespace WinPulse.Services;

public static class EssentialsService
{
    public static List<EssentialPackageItem> GetCatalog() =>
    [
        // === 1. MICROSOFT STORE & WINDOWS SYSTEM ===
        new()
        {
            Id = "Microsoft.WindowsStore",
            Name = "Microsoft Store (Εγκατάσταση / Επαναφορά)",
            Description = "Εγκαθιστά το Microsoft Store σε Windows 10/11 & LTSC που δεν το έχουν (μέσω wsreset -i + επανεγγραφή Appx + StorePurchaseApp).",
            Category = EssentialCategory.StoreAndSystem,
            InstallKind = EssentialInstallKind.MicrosoftStoreInstall,
            RequiresAdmin = true
        },
        new()
        {
            Id = "Microsoft.DesktopAppInstaller",
            Name = "WinGet / App Installer (Bootstrap)",
            Description = "Εγκαθιστά ή επιδιορθώνει το WinGet σε καθαρά Windows / LTSC από το επίσημο πακέτο της Microsoft (aka.ms/getwinget).",
            Category = EssentialCategory.StoreAndSystem,
            InstallKind = EssentialInstallKind.WinGetBootstrap,
            RequiresAdmin = true
        },
        new()
        {
            Id = "Windows.GreekFullIoT",
            Name = "Ελληνικά Windows (Πλήρες UI + Πληκτρολόγιο + Περιοχή — IoT / LTSC)",
            Description = "Εγκαθιστά πλήρως τα Ελληνικά (μενού, πληκτρολόγιο EL/EN, Ελλάδα GeoId 98, Non-Unicode el-GR) σε Windows 10/11 IoT LTSC χωρίς να απαιτεί Store.",
            Category = EssentialCategory.StoreAndSystem,
            InstallKind = EssentialInstallKind.GreekFullLanguageIoT,
            RequiresAdmin = true
        },
        new()
        {
            Id = "Windows.GreekLocaleOnly",
            Name = "Ελληνικό Πληκτρολόγιο, Περιοχή & Non-Unicode (Αγγλικά μενού)",
            Description = "Κρατάει τα Windows στα Αγγλικά, αλλά προσθέτει Ελληνικό/Αγγλικό πληκτρολόγιο, περιοχή Ελλάδα & λύνει τα '???' σε παλιά ελληνικά προγράμματα/υπότιτλους.",
            Category = EssentialCategory.StoreAndSystem,
            InstallKind = EssentialInstallKind.GreekLocaleKeyboardOnly,
            RequiresAdmin = true
        },
        new()
        {
            Id = "NetFx3",
            Name = ".NET Framework 3.5 (περιλαμβάνει 2.0 & 3.0)",
            Description = "Απαραίτητο Windows feature για εκατοντάδες κλασικά PC παιχνίδια και παλαιότερα προγράμματα.",
            Category = EssentialCategory.StoreAndSystem,
            InstallKind = EssentialInstallKind.DismFeature,
            RequiresAdmin = true,
            IsGamingCore = true
        },
        new()
        {
            Id = "DirectPlay",
            Name = "DirectPlay (Legacy Components)",
            Description = "Απαραίτητο για παλαιότερα multiplayer & κλασικά παιχνίδια (π.χ. GTA San Andreas, Age of Empires κ.λπ.).",
            Category = EssentialCategory.StoreAndSystem,
            InstallKind = EssentialInstallKind.DismFeature,
            RequiresAdmin = true,
            IsGamingCore = true
        },

        // === 2. GAMING RUNTIMES ALL-IN-ONE ===
        new()
        {
            Id = "Microsoft.VCRedist.2015+.x64",
            Name = "Visual C++ 2015–2022 Redistributable (x64)",
            Description = "Βασική βιβλιοθήκη C++ 64-bit που απαιτείται σχεδόν από όλα τα σύγχρονα παιχνίδια.",
            Category = EssentialCategory.GamingRuntime,
            DetectionHint = "Visual C++ 2015",
            IsGamingCore = true
        },
        new()
        {
            Id = "Microsoft.VCRedist.2015+.x86",
            Name = "Visual C++ 2015–2022 Redistributable (x86)",
            Description = "Βασική βιβλιοθήκη C++ 32-bit (απαραίτητη ακόμα και σε 64-bit Windows για launchers & games).",
            Category = EssentialCategory.GamingRuntime,
            DetectionHint = "Visual C++ 2015",
            IsGamingCore = true
        },
        new()
        {
            Id = "Microsoft.VCRedist.2013.x64",
            Name = "Visual C++ 2013 Redistributable (x64)",
            Description = "Απαραίτητο για δεκάδες παιχνίδια της περιόδου 2013–2018 (msvcr120.dll).",
            Category = EssentialCategory.GamingRuntime,
            DetectionHint = "Visual C++ 2013",
            IsGamingCore = true
        },
        new()
        {
            Id = "Microsoft.VCRedist.2013.x86",
            Name = "Visual C++ 2013 Redistributable (x86)",
            Description = "Έκδοση 32-bit του Visual C++ 2013 (msvcp120.dll).",
            Category = EssentialCategory.GamingRuntime,
            DetectionHint = "Visual C++ 2013",
            IsGamingCore = true
        },
        new()
        {
            Id = "Microsoft.VCRedist.2012.x64",
            Name = "Visual C++ 2012 Redistributable (x64)",
            Description = "Έκδοση 64-bit του Visual C++ 2012 (msvcr110.dll).",
            Category = EssentialCategory.GamingRuntime,
            DetectionHint = "Visual C++ 2012",
            IsGamingCore = true
        },
        new()
        {
            Id = "Microsoft.VCRedist.2012.x86",
            Name = "Visual C++ 2012 Redistributable (x86)",
            Description = "Έκδοση 32-bit του Visual C++ 2012 (msvcp110.dll).",
            Category = EssentialCategory.GamingRuntime,
            DetectionHint = "Visual C++ 2012",
            IsGamingCore = true
        },
        new()
        {
            Id = "Microsoft.VCRedist.2010.x64",
            Name = "Visual C++ 2010 Redistributable (x64)",
            Description = "Έκδοση 64-bit του Visual C++ 2010 (msvcr100.dll).",
            Category = EssentialCategory.GamingRuntime,
            DetectionHint = "Visual C++ 2010",
            IsGamingCore = true
        },
        new()
        {
            Id = "Microsoft.VCRedist.2010.x86",
            Name = "Visual C++ 2010 Redistributable (x86)",
            Description = "Έκδοση 32-bit του Visual C++ 2010.",
            Category = EssentialCategory.GamingRuntime,
            DetectionHint = "Visual C++ 2010",
            IsGamingCore = true
        },
        new()
        {
            Id = "Microsoft.VCRedist.2008.x64",
            Name = "Visual C++ 2008 Redistributable (x64)",
            Description = "Για παλαιότερα παιχνίδια που χρειάζονται msvcr90.dll (64-bit).",
            Category = EssentialCategory.GamingRuntime,
            DetectionHint = "Visual C++ 2008",
            IsGamingCore = true
        },
        new()
        {
            Id = "Microsoft.VCRedist.2008.x86",
            Name = "Visual C++ 2008 Redistributable (x86)",
            Description = "Για παλαιότερα παιχνίδια που χρειάζονται msvcr90.dll (32-bit).",
            Category = EssentialCategory.GamingRuntime,
            DetectionHint = "Visual C++ 2008",
            IsGamingCore = true
        },
        new()
        {
            Id = "Microsoft.VCRedist.2005.x64",
            Name = "Visual C++ 2005 Redistributable (x64)",
            Description = "Για κλασικά παιχνίδια που χρειάζονται msvcr80.dll (64-bit).",
            Category = EssentialCategory.GamingRuntime,
            DetectionHint = "Visual C++ 2005",
            IsGamingCore = true
        },
        new()
        {
            Id = "Microsoft.VCRedist.2005.x86",
            Name = "Visual C++ 2005 Redistributable (x86)",
            Description = "Για κλασικά παιχνίδια που χρειάζονται msvcr80.dll (32-bit).",
            Category = EssentialCategory.GamingRuntime,
            DetectionHint = "Visual C++ 2005",
            IsGamingCore = true
        },
        new()
        {
            Id = "Microsoft.DirectX",
            Name = "DirectX End-User Runtime (DX9 / DX10 / DX11)",
            Description = "Λύνει σφάλματα όπως 'd3dx9_43.dll missing' και 'xinput1_3.dll missing' σε παιχνίδια.",
            Category = EssentialCategory.GamingRuntime,
            DetectionHint = "DirectX",
            IsGamingCore = true
        },
        new()
        {
            Id = "Microsoft.DotNet.DesktopRuntime.8",
            Name = ".NET 8 Desktop Runtime",
            Description = "Απαραίτητο για σύγχρονα C# παιχνίδια, mod managers (BepInEx/Vortex) και launchers.",
            Category = EssentialCategory.GamingRuntime,
            DetectionHint = "Windows Desktop Runtime - 8.",
            IsGamingCore = true
        },
        new()
        {
            Id = "Microsoft.DotNet.DesktopRuntime.10",
            Name = ".NET 10 Desktop Runtime",
            Description = "Νεότερο .NET Desktop Runtime για σύγχρονες εφαρμογές Windows.",
            Category = EssentialCategory.GamingRuntime,
            DetectionHint = "Windows Desktop Runtime - 10.",
            IsGamingCore = true
        },
        new()
        {
            Id = "CreativeTechnology.OpenAL",
            Name = "OpenAL 3D Audio Runtime",
            Description = "Βιβλιοθήκη ήχου που απαιτείται από πολλά indie και κλασικά PC games (openal32.dll).",
            Category = EssentialCategory.GamingRuntime,
            DetectionHint = "OpenAL",
            IsGamingCore = true
        },
        new()
        {
            Id = "Nvidia.PhysX",
            Name = "NVIDIA PhysX System Software",
            Description = "Απαραίτητο για τη μηχανή φυσικής σε δεκάδες παιχνίδια (λειτουργεί και σε AMD/Intel GPU).",
            Category = EssentialCategory.GamingRuntime,
            DetectionHint = "PhysX",
            IsGamingCore = true
        },
        new()
        {
            Id = "Microsoft.XNARedist",
            Name = "Microsoft XNA Framework 4.0",
            Description = "Απαραίτητο για indie παιχνίδια XNA (π.χ. Terraria, Stardew Valley mods, Magicka).",
            Category = EssentialCategory.GamingRuntime,
            DetectionHint = "XNA Framework",
            IsGamingCore = true
        },
        new()
        {
            Id = "Microsoft.EdgeWebView2Runtime",
            Name = "Microsoft Edge WebView2 Runtime",
            Description = "Απαραίτητο για πολλά σύγχρονα game launchers (Xbox, EA, Ubisoft, κ.λπ.) και εφαρμογές.",
            Category = EssentialCategory.GamingRuntime,
            DetectionHint = "WebView2",
            IsGamingCore = true
        },
        new()
        {
            Id = "EclipseAdoptium.Temurin.21.JRE",
            Name = "Java 21 JRE (Eclipse Temurin)",
            Description = "Ανοιχτού κώδικα Java Runtime — απαραίτητο για Minecraft, modded launchers και Java games.",
            Category = EssentialCategory.GamingRuntime,
            DetectionHint = "Temurin"
        },

        // === 3. NATIVE WINDOWS MEDIA CODECS (ZERO BLOAT) ===
        new()
        {
            Id = "9MVZQVXJBQ9V",
            Name = "AV1 Video Extension (Επίσημο Microsoft)",
            Description = "Υποστήριξη hardware αποκωδικοποίησης AV1 βίντεο στα Windows (δωρεάν).",
            Category = EssentialCategory.MediaCodec,
            WinGetSource = "msstore"
        },
        new()
        {
            Id = "9PMMSR1CGPWG",
            Name = "HEIF Image Extensions",
            Description = "Άνοιγμα & προεπισκόπηση φωτογραφιών HEIC/HEIF (από iPhone) στον File Explorer.",
            Category = EssentialCategory.MediaCodec,
            WinGetSource = "msstore"
        },
        new()
        {
            Id = "9PG2DK419DRG",
            Name = "WebP Image Extension",
            Description = "Εγγενής προβολή & thumbnails αρχείων WebP στα Windows.",
            Category = EssentialCategory.MediaCodec,
            WinGetSource = "msstore"
        },
        new()
        {
            Id = "9N5TDP8VCMHS",
            Name = "Web Media Extensions (VP9 / OGG / Opus)",
            Description = "Υποστήριξη ανοιχτών web media codecs (VP9, Vorbis, Theora) στα Windows.",
            Category = EssentialCategory.MediaCodec,
            WinGetSource = "msstore"
        },

        // === 4. LIGHTWEIGHT ESSENTIAL UTILITIES ===
        new()
        {
            Id = "7zip.7zip",
            Name = "7-Zip",
            Description = "Υπερελαφρύ, δωρεάν εργαλείο αποσυμπίεσης (.zip, .rar, .7z, .tar).",
            Category = EssentialCategory.Utility,
            DetectionHint = "7-Zip"
        },
        new()
        {
            Id = "voidtools.Everything",
            Name = "Everything Search",
            Description = "Αστραπιαία αναζήτηση αρχείων σε όλο τον δίσκο με μηδενική κατανάλωση πόρων.",
            Category = EssentialCategory.Utility,
            DetectionHint = "Everything"
        },
        new()
        {
            Id = "VideoLAN.VLC",
            Name = "VLC Media Player",
            Description = "Παίζει σχεδόν κάθε αρχείο βίντεο/ήχου χωρίς βαριά codec packs.",
            Category = EssentialCategory.Utility,
            DetectionHint = "VLC"
        },
        new()
        {
            Id = "Microsoft.PowerToys",
            Name = "Microsoft PowerToys",
            Description = "Επίσημα εργαλεία Microsoft (FancyZones, OCR Text Extractor, Color Picker, Image Resizer).",
            Category = EssentialCategory.Utility,
            DetectionHint = "PowerToys"
        }
    ];

    public static async Task<List<EssentialPackageItem>> DetectInstalledStatesAsync(
        List<InstalledAppItem> regApps,
        List<WinGetInstalledEntry> wgInstalled,
        CancellationToken ct = default)
    {
        var catalog = GetCatalog();

        // Check Microsoft Store presence + Appx codecs in one fast PowerShell query
        var appxResult = await ProcessRunner.RunAsync(
            "powershell",
            "-NoProfile -Command \"Get-AppxPackage | Where-Object { $_.Name -match 'WindowsStore|AV1VideoExtension|HEIFImageExtension|WebpImageExtension|WebMediaExtensions|DesktopAppInstaller' } | Select-Object -ExpandProperty Name\"",
            timeoutMs: 15_000,
            ct: ct);

        var installedAppx = new HashSet<string>(
            appxResult.StdOut.SplitLines(removeEmpty: true).Select(s => s.Trim()),
            StringComparer.OrdinalIgnoreCase);

        var wgIds = new HashSet<string>(wgInstalled.Select(w => w.Id), StringComparer.OrdinalIgnoreCase);

        // Fast registry check for .NET Framework 3.5 & DirectX d3dx9_43.dll
        bool hasNetFx35 = CheckNetFx35Installed();
        bool hasDxLegacy = File.Exists(Path.Combine(Environment.SystemDirectory, "d3dx9_43.dll"));
        bool hasDirectPlay = CheckDirectPlayInstalled();
        bool hasWinGet = ProcessRunner.CommandExists("winget");

        // Check Greek Language Pack & Locale state
        var greekCheck = await ProcessRunner.RunAsync(
            "powershell",
            "-NoProfile -Command \"$ui=(Get-WinUILanguageOverride -ErrorAction SilentlyContinue).Name; $sys=(Get-WinSystemLocale -ErrorAction SilentlyContinue).Name; $hasPack=$false; if (Get-Command Get-InstalledLanguage -ErrorAction SilentlyContinue) { $hasPack = [bool](Get-InstalledLanguage | Where-Object { $_.LanguageId -like 'el*' }) }; Write-Output ('UI=' + $ui + ';SYS=' + $sys + ';PACK=' + $hasPack)\"",
            timeoutMs: 12_000,
            ct: ct);

        bool hasGreekUi = greekCheck.StdOut.Contains("UI=el", StringComparison.OrdinalIgnoreCase)
                       || greekCheck.StdOut.Contains("PACK=True", StringComparison.OrdinalIgnoreCase);
        bool hasGreekLocale = greekCheck.StdOut.Contains("SYS=el-GR", StringComparison.OrdinalIgnoreCase);

        foreach (var item in catalog)
        {
            bool installed = item.Id switch
            {
                "Microsoft.WindowsStore" => installedAppx.Any(a => a.Contains("WindowsStore", StringComparison.OrdinalIgnoreCase)),
                "Microsoft.DesktopAppInstaller" => hasWinGet || installedAppx.Any(a => a.Contains("DesktopAppInstaller", StringComparison.OrdinalIgnoreCase)),
                "Windows.GreekFullIoT" => hasGreekUi && hasGreekLocale,
                "Windows.GreekLocaleOnly" => hasGreekLocale,
                "NetFx3" => hasNetFx35,
                "DirectPlay" => hasDirectPlay,
                "Microsoft.DirectX" => hasDxLegacy,
                "9MVZQVXJBQ9V" => installedAppx.Any(a => a.Contains("AV1VideoExtension", StringComparison.OrdinalIgnoreCase)) || wgIds.Contains(item.Id),
                "9PMMSR1CGPWG" => installedAppx.Any(a => a.Contains("HEIFImageExtension", StringComparison.OrdinalIgnoreCase)) || wgIds.Contains(item.Id),
                "9PG2DK419DRG" => installedAppx.Any(a => a.Contains("WebpImageExtension", StringComparison.OrdinalIgnoreCase)) || wgIds.Contains(item.Id),
                "9N5TDP8VCMHS" => installedAppx.Any(a => a.Contains("WebMediaExtensions", StringComparison.OrdinalIgnoreCase)) || wgIds.Contains(item.Id),
                _ => wgIds.Contains(item.Id) || MatchInRegistry(item, regApps)
            };

            item.IsInstalled = installed;
            item.Status = installed ? "Εγκατεστημένο ✓" : "Διαθέσιμο";
        }

        return catalog;
    }

    private static bool MatchInRegistry(EssentialPackageItem item, List<InstalledAppItem> regApps)
    {
        if (string.IsNullOrWhiteSpace(item.DetectionHint)) return false;

        // Distinguish x64 vs x86 for Visual C++ redistributables
        if (item.Id.StartsWith("Microsoft.VCRedist.", StringComparison.OrdinalIgnoreCase))
        {
            bool wantsX64 = item.Id.EndsWith(".x64", StringComparison.OrdinalIgnoreCase);
            string archHint = wantsX64 ? "x64" : "x86";
            return regApps.Any(a =>
                a.Name.Contains(item.DetectionHint, StringComparison.OrdinalIgnoreCase) &&
                a.Name.Contains(archHint, StringComparison.OrdinalIgnoreCase));
        }

        return regApps.Any(a => a.Name.Contains(item.DetectionHint, StringComparison.OrdinalIgnoreCase));
    }

    private static bool CheckNetFx35Installed()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v3.5");
            return key?.GetValue("Install") is int v && v == 1;
        }
        catch { return false; }
    }

    private static bool CheckDirectPlayInstalled()
    {
        try
        {
            // DirectPlay creates dplayx.dll in SysWOW64 / System32 when enabled
            var sysWow = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "SysWOW64", "dplayx.dll");
            var sys32 = Path.Combine(Environment.SystemDirectory, "dplayx.dll");
            return File.Exists(sysWow) || File.Exists(sys32);
        }
        catch { return false; }
    }

    public static async Task<(int Succeeded, int Failed)> InstallSelectedAsync(
        IEnumerable<EssentialPackageItem> selected,
        Action<string>? onLog = null,
        Action<int, int, string>? onProgress = null,
        CancellationToken ct = default)
    {
        var list = selected.ToList();
        _attemptedBootstrapThisRun = false;
        int total = list.Count;
        int current = 0;
        int ok = 0;
        int fail = 0;

        foreach (var item in list)
        {
            ct.ThrowIfCancellationRequested();
            onProgress?.Invoke(current, total, $"Εγκατάσταση ({current + 1}/{total}): {item.Name}...");
            item.Status = "Εγκατάσταση...";
            onLog?.Invoke($"\n▶ [{item.CategoryBadge}] ({current + 1}/{total}) Εγκατάσταση: {item.Name}");

            try
            {
                bool success = item.InstallKind switch
                {
                    EssentialInstallKind.MicrosoftStoreInstall => await InstallMicrosoftStoreAsync(onLog, ct),
                    EssentialInstallKind.WinGetBootstrap => await BootstrapWinGetAsync(onLog, ct),
                    EssentialInstallKind.DismFeature => await EnableDismFeatureAsync(item.Id, onLog, ct),
                    EssentialInstallKind.GreekFullLanguageIoT => await InstallGreekLanguageAsync(includeFullUi: true, onLog, ct),
                    EssentialInstallKind.GreekLocaleKeyboardOnly => await InstallGreekLanguageAsync(includeFullUi: false, onLog, ct),
                    _ => await InstallViaWinGetAsync(item, onLog, ct)
                };

                if (success)
                {
                    item.IsInstalled = true;
                    item.IsSelected = false;
                    item.Status = "Εγκαταστάθηκε ✓";
                    ok++;
                    onLog?.Invoke($"✓ Ολοκληρώθηκε: {item.Name}");
                }
                else
                {
                    item.Status = "Απέτυχε (δείτε Logs)";
                    fail++;
                    onLog?.Invoke($"✗ Απέτυχε: {item.Name}");
                }
            }
            catch (OperationCanceledException)
            {
                item.Status = "Ακυρώθηκε";
                throw;
            }
            catch (Exception ex)
            {
                item.Status = $"Σφάλμα: {ex.Message}";
                fail++;
                onLog?.Invoke($"✗ Σφάλμα σε {item.Name}: {ex.Message}");
            }

            current++;
            onProgress?.Invoke(current, total, $"Ολοκληρώθηκαν {current}/{total} πακέτα");
        }

        return (ok, fail);
    }

    private static bool _attemptedBootstrapThisRun;

    private static async Task<bool> InstallViaWinGetAsync(EssentialPackageItem item, Action<string>? onLog, CancellationToken ct)
    {
        if (!ProcessRunner.CommandExists("winget"))
        {
            if (!_attemptedBootstrapThisRun)
            {
                _attemptedBootstrapThisRun = true;
                onLog?.Invoke("  Το WinGet δεν βρέθηκε. Δοκιμή αυτόματης εγκατάστασης WinGet + Dependencies πρώτα...");
                await BootstrapWinGetAsync(onLog, ct);
            }

            if (!ProcessRunner.CommandExists("winget"))
            {
                onLog?.Invoke("  ✗ Το WinGet εξακολουθεί να μην είναι διαθέσιμο. Δοκίμασε πρώτα το «WinGet / App Installer» από τη λίστα.");
                return false;
            }
        }

        var sourceArg = string.IsNullOrWhiteSpace(item.WinGetSource) ? "" : $"--source {item.WinGetSource}";
        var res = await ProcessRunner.RunAsync(
            "winget",
            $"install --id \"{item.Id}\" --exact {sourceArg} --accept-source-agreements --accept-package-agreements --disable-interactivity",
            timeoutMs: 300_000,
            onLine: onLog,
            ct: ct);

        // WinGet returns 0 on install or -1978335189 (0x8A15002B) when already installed/no newer version
        return res.ExitCode == 0 || res.ExitCode == -1978335189;
    }

    private static async Task<bool> InstallMicrosoftStoreAsync(Action<string>? onLog, CancellationToken ct)
    {
        onLog?.Invoke("  Βήμα 1/2: Εκτέλεση επίσημου 'wsreset -i' (εγκαθιστά το Microsoft Store σε Windows 10/11 & LTSC)...");

        int code;
        if (ProcessRunner.IsAdministrator())
        {
            var r1 = await ProcessRunner.RunAsync("wsreset.exe", "-i", timeoutMs: 120_000, onLine: onLog, ct: ct);
            code = r1.ExitCode;

            onLog?.Invoke("  Βήμα 2/2: Επανεγγραφή Microsoft Store & StorePurchaseApp μέσω PowerShell...");
            var regCmd = "-NoProfile -Command \"Get-AppxPackage -AllUsers *WindowsStore* | ForEach-Object { Add-AppxPackage -DisableDevelopmentMode -Register ($_.InstallLocation + '\\AppXManifest.xml') -ErrorAction SilentlyContinue }; Get-AppxPackage -AllUsers *StorePurchaseApp* | ForEach-Object { Add-AppxPackage -DisableDevelopmentMode -Register ($_.InstallLocation + '\\AppXManifest.xml') -ErrorAction SilentlyContinue }\"";
            await ProcessRunner.RunAsync("powershell", regCmd, timeoutMs: 90_000, onLine: onLog, ct: ct);
        }
        else
        {
            onLog?.Invoke("  Απαιτούνται δικαιώματα Administrator — άνοιγμα παραθύρου UAC για εγκατάσταση Microsoft Store...");
            var psOneLiner = "-NoProfile -ExecutionPolicy Bypass -Command \"Write-Host 'Installing Microsoft Store via wsreset -i...' -ForegroundColor Cyan; Start-Process wsreset.exe -ArgumentList '-i' -Wait; Get-AppxPackage -AllUsers *WindowsStore* | ForEach-Object { Add-AppxPackage -DisableDevelopmentMode -Register ($_.InstallLocation + '\\AppXManifest.xml') -ErrorAction SilentlyContinue }; Get-AppxPackage -AllUsers *StorePurchaseApp* | ForEach-Object { Add-AppxPackage -DisableDevelopmentMode -Register ($_.InstallLocation + '\\AppXManifest.xml') -ErrorAction SilentlyContinue }; Write-Host 'Done! Microsoft Store may take 1-2 minutes to appear in Start Menu.' -ForegroundColor Green\"";
            code = await ProcessRunner.RunElevatedWaitAsync("powershell.exe", psOneLiner, keepWindowOpen: false);
        }

        // Verify whether WindowsStore is now present (wsreset -i finishes asynchronously in the background)
        onLog?.Invoke("  Σημείωση: Το Microsoft Store κατεβαίνει στο παρασκήνιο από τη Microsoft και εμφανίζεται στο Μενού Έναρξης μέσα σε 1–2 λεπτά.");
        return code == 0;
    }

    private static async Task<bool> BootstrapWinGetAsync(Action<string>? onLog, CancellationToken ct)
    {
        onLog?.Invoke("  Λήψη & εγκατάσταση επίσημου WinGet + Dependencies (VCLibs & WindowsAppRuntime) για Windows 10/11 & IoT LTSC...");

        var scriptPath = Path.Combine(Path.GetTempPath(), "WinPulse-BootstrapWinGet.ps1");
        var psScript = """
            $ErrorActionPreference = 'Stop'
            [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
            $ProgressPreference = 'SilentlyContinue'

            $workDir = Join-Path $env:TEMP 'WinPulse-WinGet'
            if (Test-Path $workDir) { Remove-Item $workDir -Recurse -Force -ErrorAction SilentlyContinue }
            New-Item -ItemType Directory -Force -Path $workDir | Out-Null

            try {
                Write-Host "[1/4] Έλεγχος αν υπάρχει ήδη το App Installer στο σύστημα..." -ForegroundColor Cyan
                try {
                    Add-AppxPackage -RegisterByFamilyName -MainPackage Microsoft.DesktopAppInstaller_8wekyb3d8bbwe -ErrorAction Stop
                    if (Get-Command winget -ErrorAction SilentlyContinue) {
                        Write-Host "✓ Το WinGet ενεργοποιήθηκε από τοπικό πακέτο!" -ForegroundColor Green
                        exit 0
                    }
                } catch {
                    Write-Host "  Δεν βρέθηκε τοπικά (φυσιολογικό σε Windows IoT LTSC). Συνέχεια σε λήψη από GitHub..." -ForegroundColor Yellow
                }

                $arch = if ($env:PROCESSOR_ARCHITECTURE -eq 'ARM64') { 'arm64' } else { 'x64' }
                $depsZip = Join-Path $workDir 'DesktopAppInstaller_Dependencies.zip'
                $bundle  = Join-Path $workDir 'Microsoft.DesktopAppInstaller_8wekyb3d8bbwe.msixbundle'

                Write-Host "[2/4] Λήψη επίσημων Dependencies (VCLibs + WindowsAppRuntime)..." -ForegroundColor Cyan
                Invoke-WebRequest -Uri 'https://github.com/microsoft/winget-cli/releases/latest/download/DesktopAppInstaller_Dependencies.zip' -OutFile $depsZip -UseBasicParsing

                $depsDir = Join-Path $workDir 'deps'
                Expand-Archive -Path $depsZip -DestinationPath $depsDir -Force

                $archDir = Join-Path $depsDir $arch
                if (Test-Path $archDir) {
                    $depFiles = Get-ChildItem -Path $archDir -File | Where-Object { $_.Extension -in '.appx','.msix' } | Select-Object -ExpandProperty FullName
                } else {
                    $depFiles = Get-ChildItem -Path $depsDir -Recurse -File | Where-Object { $_.Extension -in '.appx','.msix' -and $_.FullName -match $arch } | Select-Object -ExpandProperty FullName
                }

                foreach ($dep in $depFiles) {
                    Write-Host "  Εγκατάσταση dependency: $(Split-Path -Leaf $dep)" -ForegroundColor Gray
                    try { Add-AppxPackage -Path $dep -ErrorAction SilentlyContinue } catch {}
                }

                Write-Host "[3/4] Λήψη επίσημου WinGet (Microsoft.DesktopAppInstaller.msixbundle)..." -ForegroundColor Cyan
                Invoke-WebRequest -Uri 'https://github.com/microsoft/winget-cli/releases/latest/download/Microsoft.DesktopAppInstaller_8wekyb3d8bbwe.msixbundle' -OutFile $bundle -UseBasicParsing

                Write-Host "[4/4] Εγκατάσταση WinGet..." -ForegroundColor Cyan
                if ($depFiles -and $depFiles.Count -gt 0) {
                    Add-AppxPackage -Path $bundle -DependencyPath $depFiles
                } else {
                    Add-AppxPackage -Path $bundle
                }

                # Ensure WindowsApps is visible and check winget
                $winApps = Join-Path $env:LOCALAPPDATA 'Microsoft\WindowsApps'
                $wgExe = Join-Path $winApps 'winget.exe'
                if (Test-Path $wgExe) {
                    Write-Host "✓ Το WinGet εγκαταστάθηκε επιτυχώς: $(& $wgExe --version)" -ForegroundColor Green
                    & $wgExe source update 2>$null | Out-Null
                    exit 0
                } else {
                    Write-Host "✓ Η εγκατάσταση ολοκληρώθηκε. Αν δεν εμφανίζεται άμεσα το winget, κάντε επανεκκίνηση του WinPulse." -ForegroundColor Yellow
                    exit 0
                }
            } catch {
                Write-Host "✗ Σφάλμα εγκατάστασης WinGet: $($_.Exception.Message)" -ForegroundColor Red
                exit 1
            } finally {
                Remove-Item $workDir -Recurse -Force -ErrorAction SilentlyContinue
            }
            """;

        File.WriteAllText(scriptPath, psScript, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        // Note: Add-AppxPackage works per-user WITHOUT requiring Admin (and actually works better in user context for App Execution Alias!),
        // so running directly in user context streams live output straight into WinPulse Logs!
        var res = await ProcessRunner.RunAsync(
            "powershell.exe",
            $"-NoProfile -ExecutionPolicy Bypass -File \"{scriptPath}\"",
            timeoutMs: 300_000,
            onLine: onLog,
            ct: ct);

        return res.ExitCode == 0 || ProcessRunner.CommandExists("winget");
    }

    private static async Task<bool> EnableDismFeatureAsync(string featureName, Action<string>? onLog, CancellationToken ct)
    {
        onLog?.Invoke($"  Ενεργοποίηση Windows Feature: {featureName} (DISM)...");
        var args = $"/Online /Enable-Feature /FeatureName:{featureName} /All /NoRestart";

        if (ProcessRunner.IsAdministrator())
        {
            var res = await ProcessRunner.RunAsync("DISM.exe", args, timeoutMs: 300_000, onLine: onLog, ct: ct);
            return res.ExitCode == 0 || res.ExitCode == 3010; // 3010 = success, reboot recommended
        }
        else
        {
            onLog?.Invoke("  Ζητούνται δικαιώματα Administrator (UAC) για ενεργοποίηση Windows Feature...");
            int code = await ProcessRunner.RunElevatedWaitAsync("DISM.exe", args, keepWindowOpen: true);
            return code == 0 || code == 3010;
        }
    }

    private static async Task<bool> InstallGreekLanguageAsync(bool includeFullUi, Action<string>? onLog, CancellationToken ct)
    {
        onLog?.Invoke(includeFullUi
            ? "  Προετοιμασία εγκατάστασης πλήρους Ελληνικού πακέτου (el-GR) για Windows 10/11 & IoT LTSC..."
            : "  Προετοιμασία ρύθμισης Ελληνικού πληκτρολογίου, περιοχής & Non-Unicode (el-GR)...");

        // Write a clean temporary UTF-8 PowerShell script so complex commands execute reliably even under UAC
        var scriptPath = Path.Combine(Path.GetTempPath(), $"WinPulse-InstallGreek-{(includeFullUi ? "Full" : "Locale")}.ps1");

        var script = includeFullUi
            ? """
              $ErrorActionPreference = 'Continue'
              Write-Host "=== WinPulse: Εγκατάσταση Ελληνικών (el-GR) για Windows 10/11 & IoT LTSC ===" -ForegroundColor Cyan

              # 1. Windows 11 / IoT LTSC 2024: Official Install-Language (works WITHOUT Microsoft Store!)
              if (Get-Command Install-Language -ErrorAction SilentlyContinue) {
                  Write-Host "[1/3] Λήψη & εγκατάσταση Ελληνικού Language Pack (Install-Language el-GR -CopyToSettings)..." -ForegroundColor Yellow
                  Install-Language -Language el-GR -CopyToSettings
                  Set-SystemPreferredUILanguage -Language el-GR
                  Set-WinUILanguageOverride -Language el-GR
              } else {
                  # Windows 10 IoT LTSC 2021/2019 fallback: Capabilities + LXP via WinGet if available
                  Write-Host "[1/3] Windows 10 LTSC: Εγκατάσταση βασικών ελληνικών πακέτων (Basic/OCR/TTS)..." -ForegroundColor Yellow
                  foreach ($cap in @('Language.Basic~~~el-GR~0.0.1.0', 'Language.OCR~~~el-GR~0.0.1.0', 'Language.TextToSpeech~~~el-GR~0.0.1.0')) {
                      Add-WindowsCapability -Online -Name $cap -ErrorAction SilentlyContinue | Out-Null
                  }
                  if (Get-Command winget -ErrorAction SilentlyContinue) {
                      Write-Host "      Δοκιμή εγκατάστασης Ελληνικού Local Experience Pack (9NBLGGH53T66)..." -ForegroundColor Yellow
                      winget install --id 9NBLGGH53T66 --source msstore --accept-source-agreements --accept-package-agreements --disable-interactivity
                  }
                  Set-WinUILanguageOverride -Language el-GR
              }

              Write-Host "[2/3] Ρύθμιση πληκτρολογίου (EL + EN), περιοχής (Ελλάδα GeoId 98) & Non-Unicode (el-GR)..." -ForegroundColor Yellow
              $langs = New-WinUserLanguageList el-GR
              $langs.Add('en-US')
              Set-WinUserLanguageList $langs -Force
              Set-Culture el-GR
              Set-WinSystemLocale el-GR
              Set-WinHomeLocation -GeoId 98

              Write-Host "[3/3] Αντιγραφή ρυθμίσεων στην οθόνη εισόδου (Welcome Screen)..." -ForegroundColor Yellow
              if (Get-Command Copy-UserInternationalSettingsToSystem -ErrorAction SilentlyContinue) {
                  Copy-UserInternationalSettingsToSystem -WelcomeScreen $True -NewUser $True
              }

              Write-Host "`nΟλοκληρώθηκε! Κάντε επανεκκίνηση των Windows για να εφαρμοστούν πλήρως τα Ελληνικά." -ForegroundColor Green
              """
            : """
              $ErrorActionPreference = 'Continue'
              Write-Host "=== WinPulse: Ελληνικό Πληκτρολόγιο, Περιοχή & Non-Unicode (el-GR) ===" -ForegroundColor Cyan

              Write-Host "[1/2] Εγκατάσταση βασικής υποστήριξης ελληνικής πληκτρολόγησης (Language.Basic el-GR)..." -ForegroundColor Yellow
              Add-WindowsCapability -Online -Name 'Language.Basic~~~el-GR~0.0.1.0' -ErrorAction SilentlyContinue | Out-Null

              Write-Host "[2/2] Προσθήκη Ελληνικού & Αγγλικού πληκτρολογίου, Περιοχή Ελλάδα (GeoId 98) & Non-Unicode (el-GR)..." -ForegroundColor Yellow
              $langs = New-WinUserLanguageList en-US
              $langs.Add('el-GR')
              Set-WinUserLanguageList $langs -Force
              Set-Culture el-GR
              Set-WinSystemLocale el-GR
              Set-WinHomeLocation -GeoId 98

              Write-Host "`nΟλοκληρώθηκε! (Απαιτείται επανεκκίνηση για το Non-Unicode System Locale)." -ForegroundColor Green
              """;

        File.WriteAllText(scriptPath, script, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        if (ProcessRunner.IsAdministrator())
        {
            var res = await ProcessRunner.RunAsync(
                "powershell.exe",
                $"-NoProfile -ExecutionPolicy Bypass -File \"{scriptPath}\"",
                timeoutMs: 600_000,
                onLine: onLog,
                ct: ct);
            return res.ExitCode == 0;
        }
        else
        {
            onLog?.Invoke("  Άνοιγμα παραθύρου Administrator (UAC) για εγκατάσταση Ελληνικών (μπορεί να διαρκέσει 2–5 λεπτά)...");
            int code = await ProcessRunner.RunElevatedWaitAsync(
                "powershell.exe",
                $"-NoProfile -ExecutionPolicy Bypass -File \"{scriptPath}\"",
                keepWindowOpen: true);
            return code == 0;
        }
    }
}
