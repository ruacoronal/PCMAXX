<p align="center"><img src="docs/logo.png" width="96" alt=""></p>
<h1 align="center">PCMAXX</h1>
<p align="center">Driver updates, cleanup and maintenance for Windows.<br><a href="README.tr.md">Türkçe</a></p>

![Overview](docs/en/genel-bakis.png)

## Features

| | |
|---|---|
| **Updates** | Finds and installs drivers from Windows Update. Creates a restore point first and can back up the old driver. Versions you don't want can be skipped. |
| **Troubleshooter** | Shows why a device is not working and tries to repair it. Quick repairs for sound, internet, Bluetooth, printers and Windows Update. |
| **Installed drivers** | Rolls back or backs up a driver, restarts or disables a device, saves an HTML report. |
| **Backup** | Copies all third-party drivers to a folder and restores them from there. |
| **Cleaner** | Cleans browser and Windows leftovers, disconnected devices, old driver packages, large files and duplicates. |
| **Apps** | Sorts installed programs by size and date and runs their own uninstallers. Shows which app opens your links and files, and takes you to the right page of Windows Settings to change it. |
| **Disk analysis** | Shows what takes up space as a treemap and a list. |
| **Performance** | Live processor, memory and network charts, battery and drive health, power mode, startup programs. |

The **quick scan** only checks drivers, the **full scan** checks everything. `Ctrl+K` finds any page or action.

| | |
|---|---|
| ![Disk analysis](docs/en/disk.png) | ![Duplicate files](docs/en/yinelenenler.png) |
| ![Apps](docs/en/apps.png) | ![Dark theme](docs/en/koyu-performance.png) |

## Requirements

- 64-bit Windows 10 (1903) or Windows 11
- .NET Framework 4.8, which comes with these Windows versions
- Administrator permission to install, delete and repair. Without it the program opens read-only.

The interface is in English and Turkish. It follows the Windows language: Turkish if Windows is Turkish, English otherwise. You can change it in Settings.

`PCMAXX.exe` runs without installing. `PCMAXX-Setup.exe` is the same file: because of its name it opens the setup window, which installs PCMAXX to Program Files and adds it to the Start menu and the Windows program list. Neither is digitally signed, so Windows SmartScreen may show a warning.

## Safety and privacy

- Drivers only come from Windows Update. The program has no server of its own and collects no usage data.
- It asks before deleting. Large and duplicate files go to the Recycle Bin, and at least one copy of every duplicate stays.
- **The other sections of the cleaner delete permanently.** That is why cookies, history and the Recycle Bin are not preselected.
- It does not touch saved passwords, follow folder links or delete files of a running browser.
- There is no registry cleaner or "RAM booster". Neither has a measurable benefit.
- Settings and history are stored in `%LOCALAPPDATA%\PCMAXX\ayarlar.xml`.

Changing drivers always carries some risk. Keep the restore point option on and back up important files separately.

## Building

```powershell
.\build.ps1
```

This builds the program, runs the tests and puts `PCMAXX.exe` and `PCMAXX-Setup.exe` in the root folder. It uses MSBuild from Visual Studio if present, otherwise the compiler that ships with Windows. Nothing is downloaded. You can also open `PCMAXX.sln` in Visual Studio.

If scripts are disabled: `powershell -ExecutionPolicy Bypass -File build.ps1`

## Layout

```
src/PCMAXX/
  Models/      Data shown in the lists
  Services/    Code that talks to Windows; knows nothing about the interface
  UI/          Window, pages, drawing controls and themes
  Languages/   English translation (en.po)
  Assets/      Icons, 3D animations and the logo font
tests/PCMAXX.Tests/
  Fakes/       Fake services that change nothing
  Services/    Service tests (work only in temporary folders)
  UI/          Tests that use the real window with fake services
```

Code comments are in Turkish, class and method names in English. See [CONTRIBUTING.md](CONTRIBUTING.md) and [CHANGELOG.md](CHANGELOG.md).

## License

[MIT](LICENSE). Sources of the icons, animations and font: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
