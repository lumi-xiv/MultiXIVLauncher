# Builds the launcher and its updater, and puts them in the zip that players download.
# Installed launchers (4.1.0 and later) update themselves from this zip. Do not change its name, nor the place of
# MultiXIVLauncher.exe, MultiXIVLauncher.dll and MultiXIVUpdater.exe in it: they would refuse it.
# Also works on your own computer: pwsh .github/package.ps1
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

$root = Split-Path $PSScriptRoot
$app = Join-Path $root 'artifacts\app'
$zip = Join-Path $root 'artifacts\MultiXIVLauncher.zip'
if (Test-Path $app) { Remove-Item $app -Recurse }

# .NET is not included: the zip stays around 1 MB, and Windows offers the download when it is missing.
$options = '-c', 'Release', '-r', 'win-x64', '--self-contained', 'false', '-p:DebugType=embedded', '-o', $app
dotnet publish "$root\MultiXIVLauncher" @options

# In a single file, so that a copy of it can work alone while it replaces all the others.
dotnet publish "$root\Updater" @options -p:PublishSingleFile=true

Copy-Item "$root\LICENSE.txt", "$root\THIRD-PARTY-NOTICES.txt" $app
Compress-Archive "$app\*" $zip -Force

$version = (Get-Item "$app\MultiXIVLauncher.exe").VersionInfo.FileVersion
"MultiXIVLauncher $version, SHA-256 $((Get-FileHash $zip).Hash)"
