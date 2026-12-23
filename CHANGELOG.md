# Changelog

[Türkçe](CHANGELOG.tr.md)

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the version numbers follow [Semantic Versioning](https://semver.org/).

## [6.6.0] - 2026-12-23

### Added
- Scheduled scans at the times you choose: morning, noon and evening. You decide what is checked: new drivers, program updates, devices that do not work, disk health and free space, crashes. You are notified after every scan, only when there is something new, or never.
- PCMAXX's own notification window with the findings, a page to open for each of them, "In 1 hour" and "Mute today". It does not take the focus and waits while a game, movie or presentation is in full screen.
- These options are offered during setup and can be changed later in Settings, where you can also show a sample notification.
- PCMAXX can update itself: it finds the new version on GitHub, downloads it, checks it against the SHA-256 value that GitHub reports and reopens in the new version. If the new version does not open, the old one is restored. It never installs without asking. Works from this version on.
- Internet speed test on the Network page: download, upload and latency.
- "Fix problem" for the internet connection: clears the DNS cache, requests a new address and restarts the network adapters, checks after each step and stops when it works. "Reset network" is a separate last resort.

### Fixed
- Program updates: one line that could not be read hid the programs after it. Only that line is skipped now, and the page says that the list is incomplete.
- Program updates: when an installer restarts the computer, the next one is no longer started. An installation that takes long is not followed by advice to restart; its real result is shown when it ends.
- Program updates: programs installed only for you are updated with your account instead of as administrator. Programs that winget wants to be chosen separately are not preselected.
- winget is only run from the protected Windows folder and only if it carries a valid Microsoft signature.
- The overview no longer says that programs were checked when they could not be.

### Changed
- An automatic scan that was already on still checks only drivers at noon and notifies only about something new until you change it in Settings.

## [6.5.0] - 2026-12-23

### Added
- Program updates on the Apps page: finds new versions of installed programs with Microsoft's winget and updates the ones you choose, one by one. Shows why a program could not be updated, and can be stopped after the running installation. Installers are downloaded from their makers and checked by winget before they are installed. The installation step has been tested only with simulated installers.
- The full scan also looks for new versions of programs, with a card on the overview.

## [6.4.1] - 2026-12-23

### Fixed
- Folders left behind by an uninstalled program: if the program had been installed directly into a folder such as `D:\Games`, that folder could be offered with everything in it. Only folders whose name matches the program are offered now. Relocated Documents, Desktop and Downloads folders, the backup folder and folders that the registry entry of another program points to are not offered.
- If the program was installed again while the list was open, its folder could still be moved. Each folder is now checked again right before it is moved.
- All security software registered with the Windows Security Center is locked in the startup list. Turning off a scheduled task now asks for confirmation too.
- The original start type of a service that is turned off is written to disk before the service is changed.
- Crashes within ten minutes of each other were shown as a single record.
- Refreshing the driver list after an action erased the difference between the last two scans.
- If the automatic scan task could not be moved during setup, the weekly maintenance task stayed in the old place as well.

## [6.4.0] - 2026-12-23

### Added
- System information page: computer, Windows, processor, motherboard, BIOS, memory modules and free slots, graphics card, displays and disks. Can be copied or saved as HTML. Serial numbers appear neither on screen nor in the copy unless you ask for them.
- Disk health: temperature, remaining life, time in use, data written and errors. The optional speed test uses its own temporary 1 GB file, can be stopped and deletes the file.
- Crashes on the History page: blue screens, unexpected shutdowns and driver crashes, with a plain explanation of the code. If the suspected driver is known, you can go to its device.
- Driver changes on the History page: which driver changed to which version and when, and what changed between the last two scans.
- Scheduled tasks and services from other publishers in the Startup section. A service that is turned off is not stopped; it is set to start manually and can be returned to its original state. Parts of Windows are not shown; security software and services from unknown publishers are locked.
- Network page: step-by-step connection test, speed comparison of DNS servers and open connections by program.
- Weekly maintenance. Off by default; scans the drivers and cleans only the harmless sections you choose. It never installs drivers and does not run on battery or in full screen.
- Folders that may have been left behind are shown after a program is uninstalled. None are preselected; the selected ones go to the Recycle Bin.

### Changed
- Security software among the startup programs can no longer be turned off.
- The rows of the sidebar are slightly closer together, so all pages are visible without scrolling.

## [6.3.0] - Not released separately, included in 6.4.0

### Added
- A list of existing backups on the Backup page: restore, open the folder and move to the Recycle Bin.
- Optional check for new versions. Off by default; reads only the latest version number from GitHub.
- Setup and removal without a window (`/kur /sessiz`, `/kaldir /sessiz`). The settings can be deleted during removal.
- A log file with the Windows commands that were run, their results and errors. It stays on the computer.
- If an operation was interrupted, you are told the next time the program opens. While an operation is running, the computer does not go to sleep by itself and Windows is kept from shutting down. If a Windows command that did not finish in time is still running in the background, this protection stays until it ends, for at most 30 more minutes. Closing the lid, pressing the power button or an empty battery cannot be prevented. There is no such protection while other programs are uninstalled, because their own uninstallers do the work.
- High contrast theme, button names that tell screen readers which item they belong to, scaling per monitor.

### Changed
- "Select all" and the counts no longer include firmware or drivers older than the installed ones. The confirmation lists the drivers by name.
- Firmware is not updated, restored from a backup or rolled back on battery power, nor if the charger is unplugged before the operation starts or during the download. PCMAXX does not restart the computer on battery while firmware is pending, and it remembers this after it is closed and reopened. The restart button of Windows itself is not blocked.
- Completed backups are marked. Older backups without the mark stay in the list but are shown as unverified; other driver folders are listed separately and cannot be deleted.
- When the dates are not conclusive, version numbers are compared, and an older version is not suggested.
- Drivers that could not be installed and the reasons are written to the history and the log file.
- After an update, PCMAXX checks whether the device works. A version you rolled back is not suggested again.
- Driver packages replaced in the last 30 days or on an unknown date are not preselected, and they are backed up before they are deleted.
- When an action cannot be undone, the Cancel button has the focus in the confirmation.

### Fixed
- Cleaning the internet cache could delete temporary copies of attachments opened in Outlook and of Office documents.
- Update files could be deleted while an update was waiting for a restart.
- Restoring a backup reported success even when no driver was installed, and did not create a restore point.
- Repairing a device could remove keyboards, mice, USB and storage devices, and ignored the exit codes of the commands.
- The background scan could overwrite settings that were being changed at the same time. A locked settings file was replaced with the defaults.
- The scheduled task was created from a temporary file that other programs could change.
- When administrator permission was given with another account, that account's files were cleaned.
- A stuck Windows command kept the program waiting forever. Only commands that read are stopped; the ones that install or delete drivers are not cut short, the remaining work stops and a restart is requested.
- A second driver operation could be started on top of a driver command still running in the background, and the running command was forgotten when the program was reopened.
- Firmware that Windows Update calls "OtherHardware" was preselected like an ordinary driver.
- When the signed-in account could not be determined, it was assumed to be the same account. Account names longer than 20 characters are now recognized too.
- Silent removal could delete another account's settings and report success. It did not delete the requested settings when the program was not installed.
- A PCMAXX open in another session was not noticed; silent setup over an open program returned 1603 instead of 1618.
- The windowless copy that runs the automatic scan could block setup and removal. It is now closed automatically.
- On old versions of Windows 10, unsupported actions looked like "nothing was found".

## [6.2.0] - 2026-12-22

### Added
- Setup: `PCMAXX-Setup.exe` or Settings > Setup. Installs to Program Files, adds PCMAXX to the Start menu and the Windows program list, and can be removed from there.
- Default apps on the Apps page: browser, email and eight file types.
- Zen Dots font for the PCMAXX lettering.

### Fixed
- With the English interface, the history was not read and was deleted on the next save.

## [6.1.0] - 2026-12-22

### Added
- English interface. The language follows Windows and can be changed in Settings.

### Changed
- The scheduled task is now called "PCMAXX". The task with the old name is removed when the automatic scan setting is changed.

## [6.0.0] - 2026-12-22

### Added
- Apps: list, sort and uninstall programs.
- Disk analysis: a map of folders and a list by size.
- Duplicate files in the cleaner. At least one copy of every file stays.
- Battery health on the Performance page.
- Command search with `Ctrl+K`, and `Ctrl+1` to `Ctrl+9` for the pages.
- Automated tests, a build script and a GitHub Actions workflow.

### Changed
- The sidebar is grouped by topic. The selected page stays visible in a small window.
- Searches ignore differences between letters such as i/ı and ş/s.
- The code was split into `Models`, `Services` and `UI` and became a WPF project.

## [5.0.0] - 2026-12-22

### Added
- Quick and full scan, and cards on the overview that lead to the right page.
- The PCMAXX name and logo. Old settings are moved automatically.

## [4.0.0]

### Added
- System and browser cleaning, large files.
- Driver rollback, backup of a single driver, history, report and live charts.
- Settings: dark theme, accent color, scheduled scan.

## [3.0.0]

### Added
- Light glass interface and 3D animations.
- Cleaning of disconnected devices and old drivers, troubleshooter, performance page.
