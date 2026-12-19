param([string]$Destination = "$PSScriptRoot\bin", [switch]$Test)
$ErrorActionPreference = 'Stop'
$fx = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$lib = "$PSScriptRoot\lib\netstandard2.0\Nefarius.ViGEm.Client.dll"
$installer = "$PSScriptRoot\ViGEmBus_1.22.0_x64_x86_arm64.exe"
if ((Get-FileHash -LiteralPath $installer -Algorithm SHA256).Hash -ne '89220A7865076B342892F98865F3499FB7C4CFD673159E89D352C360FD014C6A') { throw 'ViGEmBus: hash incorreto' }
if ((Get-FileHash -LiteralPath $lib -Algorithm SHA256).Hash -ne "4458301000B732D115521E99F9936F4EDB70D6CEB3036EF158715E0E6B8902E0") { throw "ViGEm.Client: hash incorreto" }
$null=New-Item -ItemType Directory -Path $Destination -Force
$base = @('/nologo','/optimize+','/platform:x64','/codepage:65001',"/reference:$fx\WPF\PresentationCore.dll","/reference:$fx\WPF\PresentationFramework.dll","/reference:$fx\WPF\WindowsBase.dll","/reference:$fx\System.Xaml.dll","/reference:$fx\netstandard.dll","/reference:$lib","/resource:$lib,client","/resource:$PSScriptRoot\Theme.xaml,theme","/resource:$PSScriptRoot\ViGEm.NET.LICENSE.txt,license")
$base += @("/resource:$installer,driver.setup","/resource:$PSScriptRoot\ViGEmBus.LICENSE.txt,driver.license","/reference:$fx\System.Windows.Forms.dll","/reference:$fx\System.Drawing.dll")
$sources = @('App','Bridge','Input','SonyReports','NativePad','Battery','Profile','Layouts','Xbox','Visual','Monitor','Mapping','Calibration','DriverSetup') | ForEach-Object { "$PSScriptRoot\$_.cs" }
$sources += @("$PSScriptRoot\Wizard.cs","$PSScriptRoot\Tray.cs","$PSScriptRoot\GamepadView.cs","$PSScriptRoot\PadMotion.cs")
if ($Test) {
    & "$fx\csc.exe" @base /target:exe /main:Ponte.Check "/out:$Destination\Check.exe" @sources "$PSScriptRoot\Check.cs"
} else {
    & "$fx\csc.exe" @base /target:winexe "/win32icon:$PSScriptRoot\Ponte.ico" "/out:$Destination\Ponte 360.exe" @sources
}
if ($LASTEXITCODE -ne 0) { throw 'Erro de compilacao' }
