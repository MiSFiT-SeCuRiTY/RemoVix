# 🗑️ RemoVix — Windows Software Uninstaller

**A lightweight, dark-themed software uninstaller for Windows that prioritizes safety and thoroughness.**

RemoVix is a modern, C#/.NET 8 WPF application inspired by Geek Uninstaller. It goes beyond standard uninstallation by scanning for leftover files, temporary data, and orphaned registry keys — moving everything to a backup folder so you can restore anything if needed.

---

## ✨ Key Features

| Feature | Description |
|---------|-------------|
| 🛡️ **Safety First** | Every deleted item is moved to a timestamped backup folder — nothing is permanently destroyed until you say so. |
| 📦 **Standard Uninstall** | Triggers the application's native uninstaller silently or interactively. |
| ⚡ **Force Removal** | For stubborn or broken entries: kills processes, removes files, and scrubs registry keys in one click. |
| ↩️ **Undo / Restore** | One-click restore from the backup folder — get files and registry keys back instantly. |
| 🗂️ **Registry Backups** | Exports affected registry hives before cleaning, so you can roll back registry changes safely. |
| 🌙 **Dark UI** | Sleek, high-contrast dark theme built with WPF — easy on the eyes, day or night. |
| 🔍 **Deep Scan** | Detects leftover folders, temp files, Start Menu shortcuts, and orphaned `HKLM/HKCU` keys. |
| 📊 **Portable-Ready** | No installer required — publish as a single self-contained `.exe` or framework-dependent build. |

---

## 🚀 How to Use

1. **Scan** — Launch RemoVix. It automatically enumerates all installed applications (Win32 + Store apps).
2. **Select** — Click any entry to see its install location, size, and version.
3. **Uninstall** — Press **Uninstall** to run the app's native uninstaller.
4. **Force Removal** (optional) — If the native uninstaller fails or leaves junk, press **Force Remove** to:
   - Terminate related processes
   - Delete installation folder(s)
   - Remove Start Menu shortcuts
   - Clean registry keys (with backup)
5. **Review Leftovers** — After removal, the "Leftovers" tab shows every file/key found. Review and confirm cleanup.
6. **Backups** — Open the **Backups** panel to restore any item or delete backups permanently.

---

## 🛠️ How to Build & Run

### Prerequisites
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (for building)
- [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0) (for running framework-dependent builds)
- Windows 10/11 (WPF requires Windows)

### Clone & Build
```bash
git clone https://github.com/MiSFiT-SeCuRiTY/RemoVix.git
cd RemoVix
dotnet build -c Release
```

### Run (Framework-Dependent)
```bash
dotnet run --project src/RemoVix -c Release
```
> **Note:** This build requires the **.NET 8 Desktop Runtime** installed on the target machine.

### Publish (Self-Contained, Single File)
```bash
dotnet publish src/RemoVix -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o ./publish
```
Produces a standalone `RemoVix.exe` in `./publish` — no runtime required.

---

## 📁 Project Structure

```
RemoVix/
├── src/
│   └── RemoVix/                 # Main WPF application
│       ├── Models/              # Data models (AppEntry, BackupEntry, LeftoverItem)
│       ├── Services/            # Core logic (Uninstaller, Scanner, RegistryBackup, FileBackup)
│       ├── ViewModels/          # MVVM view models (MainVM, AppListVM, LeftoverVM, BackupVM)
│       ├── Views/               # XAML views (MainWindow, AppListView, LeftoverView, BackupView)
│       ├── Converters/          # XAML value converters
│       ├── Resources/           # Styles, themes, icons (DarkTheme.xaml, Icons.xaml)
│       ├── Helpers/             # Utilities (ProcessHelper, RegistryHelper, FileSystemHelper)
│       ├── App.xaml             # Application entry + resource dictionaries
│       └── RemoVix.csproj
├── tests/
│   └── RemoVix.Tests/           # Unit & integration tests
├── assets/
│   ├── banner.svg               # Repository banner (this file)
│   └── icon.ico                 # Application icon
├── .github/
│   └── workflows/               # CI/CD pipelines
├── LICENSE                      # MIT License
├── README.md                    # This file
└── RemoVix.sln                  # Solution file
```

---

## ⚠️ Safety Disclaimer

> **RemoVix modifies your system.** While every precaution is taken (backups, confirmations, registry exports), **use at your own risk**.
>
> - Always review the "Leftovers" list before confirming deletion.
> - Keep backups until you verify the system works correctly.
> - Force Removal can break other applications if they share components — only use it on truly orphaned entries.
> - The authors are not liable for data loss, system instability, or any damages arising from use of this software.

---

## 🙏 Credits & License

**Author:** [MiSFiT-SeCuRiTY](https://github.com/MiSFiT-SeCuRiTY)

**License:** MIT — see [LICENSE](LICENSE) for details.

---

<div align="center">
  <sub>Built with ❤️ using C#, .NET 8, and WPF</sub>
</div>
