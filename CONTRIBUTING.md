# Contributing

[Türkçe](CONTRIBUTING.tr.md)

1. Open an issue for bugs and ideas first. Talking before starting a large change saves time for both sides.
2. Work on your own branch and keep the change small.
3. `.\build.ps1` must finish without errors. Compiler warnings count as errors.
4. If the behaviour changes, add a test and a line to [CHANGELOG.md](CHANGELOG.md). Add the Turkish line to [CHANGELOG.tr.md](CHANGELOG.tr.md) if you can; otherwise a maintainer does it.

Issues and pull requests are welcome in English and Turkish.

## Code rules

- **C# 5.** The project must also build with the compiler that ships with Windows. Do not use `$""`, `?.`, `nameof` or `out var`.
- **No packages.** Do not add NuGet dependencies.
- `Services` knows nothing about the interface. Errors the user will see are reported with `UserException`, in a sentence that says what to do.
- Every method that changes the computer must be `virtual` and have a counterpart in `tests/PCMAXX.Tests/Fakes`.
- Windows commands, services, scheduled tasks, event log and WMI records, disks, the network, the clock and special folders are only used through `Platform`. The `FakePlatform` in the tests fails the test on every unexpected command. Commands that only read run with `Commands.Run` and are stopped when time runs out; commands that change the system run with `Commands.Change` and are never cut short.
- Watch out for culture-sensitive comparisons: in Turkish, `I` and `i` are different letters. Use `Ordinal` or `CultureInvariant` for technical text.
- Class and method names are in English, code comments in Turkish.

## Interface texts

Texts are written in Turkish in the code: `Lang.T("{0} dosya", count)` in C#, `{l:T 'Ayarlar'}` in XAML. Their English versions are in `src/PCMAXX/Languages/en.po`:

```
msgid "{0} dosya"
msgstr "{0} {0:file|files}"
```

`{0:file|files}` writes the first word if the number is 1, otherwise the second. A text without a translation fails the tests. Do not build sentences from pieces; word order differs between languages.

## Tests

```powershell
$tests = ".\tests\PCMAXX.Tests\bin\Release\PCMAXX.Tests.exe"
& $tests                             # all
& $tests Duplicate                   # names that contain "Duplicate"
& $tests --culture=en-US             # with English regional settings
& $tests --machine                   # also the ones that read this computer
& $tests --screenshots pictures      # screenshots with sample data (--english: in English)
```

The tests do not install drivers, uninstall programs or delete files outside their own temporary folders. New tests must follow the same rule.

## Animation files

The `Assets/Clips/*.clip` files are frames rendered in advance from 3D models. `UI/Clips.cs` reads the format.
