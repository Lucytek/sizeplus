# Ricostruisce SizePlus.exe con il compilatore incluso in Windows. Con -Prove crea anche la versione di prova.
param([switch]$Prove, [string]$CartellaProve = $env:TEMP)
$ErrorActionPreference = 'Stop'
$qui = Split-Path -Parent $MyInvocation.MyCommand.Path
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$rif = @('System.dll','System.Core.dll','System.Xaml.dll','System.Web.Extensions.dll','System.Windows.Forms.dll','System.Drawing.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll','WPF\WindowsBase.dll') | ForEach-Object { "/r:$fw\$_" }
# Le prove (Prove*.cs) entrano solo nella versione di prova.
$tutti = Get-ChildItem "$qui\src\*.cs" | Sort-Object Name
$sorg = $tutti | Where-Object { $_.Name -notlike 'Prove*' } | ForEach-Object { $_.FullName }
$sorgProve = $tutti | Where-Object { $_.Name -like 'Prove*' } | ForEach-Object { $_.FullName }
$comuni = @('/nologo','/utf8output','/codepage:65001','/platform:x64','/optimize+','/nowarn:0649,0169,0414',"/resource:$qui\src\Finestra.xaml,Finestra.xaml") + $rif
if ($Prove) { & "$fw\csc.exe" @comuni /target:exe /define:PROVA "/out:$CartellaProve\Prove.exe" $sorg $sorgProve }
else { & "$fw\csc.exe" @comuni /target:winexe "/win32manifest:$qui\src\app.manifest" "/win32icon:$qui\src\SizePlus.ico" "/out:$qui\SizePlus.exe" $sorg }
if ($LASTEXITCODE -ne 0) { throw 'Compilazione non riuscita' }
'Compilato'
