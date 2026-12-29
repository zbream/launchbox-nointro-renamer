# Replaces the plugin in LAUNCHBOX_DIR with the latest GitHub release, or with the build in artifacts if -Local is given.
param([switch]$Local)
$ErrorActionPreference = 'Stop'
trap { [Console]::Error.WriteLine($_); exit 1 } # only the message, without PowerShell's details

if (-not $env:LAUNCHBOX_DIR) { throw 'Set LAUNCHBOX_DIR to your LaunchBox folder first.' }
if (-not (Test-Path -LiteralPath (Join-Path $env:LAUNCHBOX_DIR 'LaunchBox.exe'))) { throw "There is no LaunchBox.exe in $env:LAUNCHBOX_DIR." }
$folder = (Resolve-Path -LiteralPath $env:LAUNCHBOX_DIR).Path.TrimEnd('\') + '\'
$running = Get-Process LaunchBox, BigBox -ErrorAction SilentlyContinue |
    Where-Object { -not $_.Path -or $_.Path.StartsWith($folder, [StringComparison]::OrdinalIgnoreCase) }
if ($running) { throw 'Close LaunchBox and Big Box first. They lock the plugin while they are open.' }

$plugin = Join-Path $folder 'Plugins\NoIntroRenamer'
$temporary = Join-Path ([IO.Path]::GetTempPath()) "NoIntroRenamer-$([Guid]::NewGuid())"
try {
    if ($Local) {
        $zip = Join-Path $PSScriptRoot '..\artifacts\NoIntroRenamer.zip'
        if (-not (Test-Path -LiteralPath $zip)) { throw 'There is no build in artifacts. Run "mise run package" first.' }
    }
    else {
        gh release download --pattern NoIntroRenamer.zip --dir $temporary
        if ($LASTEXITCODE -ne 0) { throw 'The download failed.' }
        $zip = Join-Path $temporary 'NoIntroRenamer.zip'
    }

    # Extract before deleting anything, so a bad zip leaves the old plugin in place.
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::ExtractToDirectory($zip, $temporary)
    $version = (Get-Item -LiteralPath "$temporary\NoIntroRenamer\NoIntroRenamer.dll").VersionInfo.ProductVersion -replace '\+.*'

    if (Test-Path -LiteralPath $plugin) { Remove-Item -LiteralPath $plugin -Recurse -Force }
    Copy-Item -LiteralPath "$temporary\NoIntroRenamer" -Destination $plugin -Recurse
    Write-Host "Installed $version in $plugin"
}
finally {
    if (Test-Path -LiteralPath $temporary) { Remove-Item -LiteralPath $temporary -Recurse -Force }
}
