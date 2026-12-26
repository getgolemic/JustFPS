# Builds "JustFPS.exe" in this folder with the C# compiler that ships with Windows. Nothing to install.
# -Test also builds and runs the tests; -Previews <folder> saves preview images.
# -Zip makes the portable download in the "release" folder.
param([switch]$Test, [string]$Previews, [switch]$Zip)
$ErrorActionPreference = 'Stop'

$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$common = @('/nologo', '/optimize+', '/warn:4', '/platform:x64', '/highentropyva+', "/lib:$fw\WPF",
    '/r:WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll,System.Core.dll,System.Drawing.dll,System.Windows.Forms.dll,UIAutomationProvider.dll,UIAutomationTypes.dll')
$out = Join-Path $PSScriptRoot 'build'
New-Item -ItemType Directory -Force $out | Out-Null

& "$fw\csc.exe" @common /target:winexe "/win32icon:$PSScriptRoot\assets\logo.ico" "/resource:$PSScriptRoot\assets\logo.ico,logo.ico" "/out:$PSScriptRoot\JustFPS.exe" "$PSScriptRoot\src\*.cs"
if ($LASTEXITCODE) { exit 1 }

if ($Test -or $Previews) {
    & "$fw\csc.exe" @common /target:exe /main:JustFps.Tests "/out:$out\Tests.exe" "$PSScriptRoot\src\*.cs" "$PSScriptRoot\tests\*.cs"
    if ($LASTEXITCODE) { exit 1 }
    if ($Previews) { & "$out\Tests.exe" $Previews } else { & "$out\Tests.exe" }
    if ($LASTEXITCODE) { exit 1 }
}

if ($Zip) {
    # Only these files go in, never the settings.ini of whoever builds it
    $version = ([version](Get-Item "$PSScriptRoot\JustFPS.exe").VersionInfo.FileVersion).ToString(3)
    $stage = "$out\zip\JustFPS"
    New-Item -ItemType Directory -Force $stage, "$PSScriptRoot\release" | Out-Null
    Copy-Item "$PSScriptRoot\JustFPS.exe" $stage -Force
    Copy-Item "$PSScriptRoot\assets\portable-readme.txt" "$stage\README.txt" -Force
    Copy-Item "$PSScriptRoot\LICENSE" "$stage\LICENSE.txt" -Force
    $file = "$PSScriptRoot\release\JustFPS-$version-portable.zip"
    Compress-Archive -Path $stage -DestinationPath $file -Force
    "Made $file"
}
