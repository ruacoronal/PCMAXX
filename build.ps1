# PCMAXX'i derler, testleri çalıştırır ve kök klasöre PCMAXX.exe koyar.
#   .\build.ps1                 Release derlemesi ve testler
#   .\build.ps1 -SkipTests      Yalnızca derleme
[CmdletBinding()]
param(
    [ValidateSet('Release', 'Debug')] [string] $Configuration = 'Release',
    [switch] $SkipTests
)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot

function Find-MSBuild {
    $locator = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
    if (Test-Path $locator) {
        $found = & $locator -latest -products * -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
        if ($found) { return $found }
    }
    # Her Windows 10 ve 11'de bulunan derleyici
    $builtIn = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe"
    if (Test-Path $builtIn) { return $builtIn }
    throw 'MSBuild bulunamadı. .NET Framework 4.8 ya da Visual Studio kurun.'
}

$msbuild = Find-MSBuild
Write-Host "Derleyici: $msbuild"
& $msbuild "$root\PCMAXX.sln" /nologo /verbosity:minimal /target:Rebuild "/property:Configuration=$Configuration" /property:Platform=x64
if ($LASTEXITCODE -ne 0) { throw "Derleme başarısız (kod $LASTEXITCODE)." }

if (-not $SkipTests) {
    & "$root\tests\PCMAXX.Tests\bin\$Configuration\PCMAXX.Tests.exe"
    if ($LASTEXITCODE -ne 0) { throw 'Testler geçmedi.' }
}

# Aynı dosyadır: adında "Setup" geçince kurulum penceresiyle açılır.
foreach ($name in 'PCMAXX.exe', 'PCMAXX-Setup.exe') {
    Copy-Item "$root\src\PCMAXX\bin\$Configuration\PCMAXX.exe" "$root\$name" -Force
    Write-Host "Hazır: $root\$name"
}
