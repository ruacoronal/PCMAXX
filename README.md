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
| **Backup** | Copies all third-party drivers to a folder and restores them from there. Lists the backups in the backup folder chosen in Settings; others can be restored by picking their folder. |
| **Cleaner** | Cleans browser and Windows leftovers, disconnected devices, old driver packages, large files and duplicates. |
| **Apps** | Finds new versions of installed programs with Microsoft's winget and updates the ones you choose. Sorts programs by size and date and runs their own uninstallers. Afterwards it shows folders that may have been left behind. Shows which app opens your links and files, and takes you to the right page of Windows Settings to change it. |
| **Disk analysis** | Shows what takes up space as a treemap and a list. |
| **Performance** | Live processor, memory and network charts, battery and drive health, power mode. Startup programs, scheduled tasks and services from other publishers can be turned off and back on. |
| **System information** | Processor, motherboard, BIOS, memory modules and free slots, graphics, displays and disks. Disk temperature, remaining life and an optional speed test. Can be copied or saved as HTML; serial numbers stay hidden unless you ask. |
| **Network** | Checks the router, the internet, DNS and websites separately, measures your internet speed, compares DNS servers and shows which program is connected where. Tries to fix a broken connection step by step. |
| **History** | What was done, which driver changed to which version and when, and blue screens and crashes with a plain explanation. |

The **quick scan** only checks drivers, the **full scan** checks everything. `Ctrl+K` finds any page or action. **Scheduled scans** check the computer in the morning, at noon or in the evening and tell you the result in a notification; choose them during setup or in Settings. **Weekly maintenance**, off by default, scans the drivers and cleans only the harmless sections you choose. It never installs drivers and does not run on battery or in full screen.

| | |
|---|---|
| ![Disk analysis](docs/en/disk.png) | ![Duplicate files](docs/en/yinelenenler.png) |
| ![System information](docs/en/sistem.png) | ![Crash history](docs/en/cokmeler.png) |
| ![Notification](docs/en/bildirim.png) | ![Internet speed](docs/en/ag-hiz.png) |
| ![Apps](docs/en/apps.png) | ![Dark theme](docs/en/koyu-performance.png) |

## Requirements

- 64-bit Windows 10 (1903) or Windows 11
- Windows 10 version 2004 or later to repair, disable or remove devices
- .NET Framework 4.8, which comes with these Windows versions
- Administrator permission to install, restore, repair and remove drivers and devices, and to turn scheduled tasks and services off or on. Without it those actions are turned off, but the program can still scan, delete your own leftover files, move files and backups to the Recycle Bin and start the uninstallers of other programs.

The interface is in English and Turkish. It follows the Windows language: Turkish if Windows is Turkish, English otherwise. You can change it in Settings.

`PCMAXX.exe` runs without installing. `PCMAXX-Setup.exe` is the same file: because of its name it opens the setup window, which installs PCMAXX to Program Files and adds it to the Start menu and the Windows program list. Neither is digitally signed, so Windows SmartScreen may show a warning.

To install and remove without a window, as administrator:

```powershell
Start-Process .\PCMAXX-Setup.exe "/kur /sessiz" -Wait -PassThru
Start-Process "$env:ProgramFiles\PCMAXX\PCMAXX.exe" "/kaldir /sessiz" -Wait -PassThru
```

Add `/ayarlarisil` when removing to delete the settings too. This only works with the signed-in user's own account; with another account, such as SYSTEM, nothing is removed and 1625 is returned. Exit codes: 0 done, 740 needs administrator, 1618 PCMAXX is open: when removing, any copy in your session, including a portable one, and the installed copy in any session; when installing, the installed copy (the background scan is closed automatically and does not count), 1625 the user's settings cannot be reached, 1638 a newer version is installed, 1603 error.

## Safety and privacy

- Drivers only come from Windows Update. PCMAXX has no server of its own and collects no usage data.
- Program updates use Microsoft's winget. When you open that tab or run a full scan, winget reads its list of versions from Microsoft; when you update, it downloads the installer from the maker's address in that list and checks it before installing. This needs winget ("App Installer" from the Microsoft Store). PCMAXX cannot go back to the old version of a program. The installation step has been tested only with simulated installers, so start with a single program.
- It only checks for a new PCMAXX version if "Keep PCMAXX up to date" is on or you press the button. It then reads the latest release from GitHub. If you agree, it downloads that file from GitHub, compares it with the SHA-256 value GitHub reports and replaces itself. This protects against damaged and swapped downloads, not against someone who takes over the GitHub account.
- The Network page sends requests only when you start a test: to your router, your DNS servers, 1.1.1.1 or 8.8.8.8, Microsoft's connection check page, for the comparison also to the Cloudflare, Google, Quad9 and OpenDNS servers, and for the speed test up to 400 MB of random data to and from Cloudflare.
- Scheduled scans only read; they install nothing. They ask Windows Update, winget and, if you turned it on, GitHub for new versions. The notification window is drawn by PCMAXX, so the "Do not disturb" setting of Windows does not hide it. Use "Mute today" or Settings instead.
- Causes of crashes are likelihoods based on what Windows recorded, not certainties.
- It asks before deleting, except for weekly maintenance if you turn it on. Large and duplicate files go to the Recycle Bin, and at least one copy of every duplicate stays.
- Folders left behind by an uninstalled program are found by name, and folders that the registry entry of another program points to are left out. Two kinds of programs cannot be recognized this way: MSI programs that do not report a folder, and portable programs that leave no entry. **Look inside a folder before you move it.** None are preselected, and the ones you choose go to the Recycle Bin.
- **The other sections of the cleaner delete permanently.** That is why cookies, history and the Recycle Bin are not preselected.
- It does not touch saved passwords, follow folder links or delete files of a running browser.
- There is no registry cleaner or "RAM booster". Neither has a measurable benefit.
- Settings and history are stored in `%LOCALAPPDATA%\PCMAXX\ayarlar.xml`, and a log of the commands that were run in `kayit.txt` and the driver versions seen by the scans in `suruculer.xml` next to it. None of them leave the computer.
- The original start type of a service you turn off is kept in the registry under `HKLM\SOFTWARE\PCMAXX.KapatilanHizmetler`. It stays there if you remove PCMAXX, so turn services back on first if you want them as they were.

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
