# ⚡ WinPulse

**Lightweight, native Windows software updater, diagnostics advisor, safe cleaner, and Windows 10/11 & IoT LTSC essentials toolkit.**

Built on native **WPF (.NET Framework 4.8)** — **zero Electron, zero WebView bloat, zero background daemons (0 MB RAM when closed)**, and **zero external runtime dependencies** (runs out of the box on clean Windows 10, Windows 11, and Windows 10/11 IoT Enterprise LTSC).

---

## ✨ Features

* **⬆ Multi-Source Updater:** Scans and updates apps in parallel across **WinGet** (including `Unknown` versions), **Microsoft Store**, **Chocolatey**, **npm**, **pip**, and **cargo**, with 1-click WinGet `Pin` support.
* **📦 Full Installed Apps Inventory + Backup/Restore:** Scans the Windows Registry (64-bit, 32-bit, User), cross-references which apps are managed vs unmanaged, searches WinGet IDs on demand, and supports **1-click Backup / Restore (`winget export` / `import`)**.
* **🛠 Smart Diagnostics & Fixes:** Detects WinGet source issues, `Unknown`-version packages, Chocolatey lock issues, orphaned Registry entries, duplicate managers, pending reboots, startup items, plus quick tools (**Flush DNS**, **Game Mode**, **SFC**, **DISM**).
* **🧹 Safe Cleaner (Preview First):** Measures exact MB/GB before touching anything and safely skips in-use files (`%TEMP%`, WinGet temp installers, Chocolatey/npm/pip caches, Crash Dumps, Windows Update cache, Recycle Bin, and **GPU Shader Cache** for DirectX/NVIDIA/AMD).
* **🎮 Essentials, Store & Gaming Runtimes (IoT / LTSC Ready):**
  * **Microsoft Store** installation/repair (`wsreset -i` + Appx re-registration) & **WinGet** bootstrap (`aka.ms/getwinget`)
  * **Greek Language Pack (`el-GR`) for Windows 10/11 IoT LTSC** — full Greek UI (`Install-Language el-GR -CopyToSettings` without Store) *or* English UI + Greek keyboard, region (`GeoId 98`), and Non-Unicode locale
  * **All-in-One Gaming Runtimes:** Visual C++ 2005–2022 (x64 & x86), DirectX End-User Runtime, .NET 8/10 & .NET Framework 3.5, DirectPlay, OpenAL, NVIDIA PhysX, XNA 4.0, WebView2, Java 21 JRE
  * **Native Media Codecs:** AV1, HEIF, WebP, Web Media Extensions
  * **Lightweight Utilities:** 7-Zip, Everything, VLC, PowerToys
  * **1-Click "Select All Missing"** & live determinate progress bar (`X/Y • %`)
* **🌐 Bilingual UI (`EL` / `EN`):** Auto-detects Windows language (Greek / English) with a 1-click live toggle in both WinPulse and Setup.
* **🔔 Optional Weekly Notifications (0 Background Footprint):** Uses native Windows Task Scheduler (`WinPulse.exe --notify`) — checks once a week, notifies only if updates exist, and exits immediately.

---

## ⬇ Download

Download either edition from the **[Releases](../../releases)** page (zero extra files or runtime dependencies — works out of the box on Windows 10, Windows 11, and Windows 10/11 IoT Enterprise LTSC):

* **Installer (~150 KB):** `WinPulse-Setup-1.3.1.exe` — installs with Start Menu/Desktop shortcuts & Windows Apps uninstall support
* **Portable (~206 KB):** `WinPulse-Portable-1.3.1.exe` — single standalone `.exe`, zero installation, run directly from any folder or USB drive

---

## 🛠 Build from Source

Requires the **.NET SDK** (tested with .NET 10 SDK targeting `net48` using Windows .NET Framework 4.8.1 Reference Assemblies):

```powershell
.\Build-Setup.ps1
```

Outputs both `dist\WinPulse-Setup-1.3.1.exe` and `dist\WinPulse-Portable-1.3.1.exe`.

---

## 📄 License

[MIT](LICENSE)
