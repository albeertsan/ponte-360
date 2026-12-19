param([string]$ViewSource = "$PSScriptRoot\GamepadView.cs")
$ErrorActionPreference = 'Stop'
$fx = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$exe = "$PSScriptRoot\bin\AnimationPreview.exe"
$null = New-Item -ItemType Directory -Path "$PSScriptRoot\bin" -Force
$options = @('/nologo', '/optimize+', '/platform:x64', '/target:exe', '/codepage:65001', '/main:Ponte.AnimationPreview',
    "/out:$exe", "/reference:$fx\WPF\PresentationCore.dll", "/reference:$fx\WPF\PresentationFramework.dll",
    "/reference:$fx\WPF\WindowsBase.dll", "/reference:$fx\System.Xaml.dll")
$sources = @('Input','SonyReports','Profile','Visual','PadMotion','AnimationPreview') | ForEach-Object { "$PSScriptRoot\$_.cs" }
& "$fx\csc.exe" @options @sources $ViewSource
if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar a prévia.' }
& $exe "$PSScriptRoot\preview.gif"
if ($LASTEXITCODE -ne 0) { throw 'Falha ao gerar a prévia.' }
