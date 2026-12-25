# Baut Klangpult.exe mit dem Compiler, der in Windows steckt. Aufruf: powershell -ExecutionPolicy Bypass -File bauen.ps1
param([string]$Ziel)   # anderer Dateiname, falls Klangpult gerade läuft
$ErrorActionPreference = 'Stop'
$q = $PSScriptRoot; $z = Split-Path $q -Parent; $csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
Set-Location $q; if (-not $Ziel) { $Ziel = "$z\Klangpult.exe" }
if (-not (Test-Path "$q\klangpult.ico")) {
    & $csc /nologo /target:exe /out:"$env:TEMP\SymbolBauen.exe" /r:System.Drawing.dll SymbolBauen.cs; if ($LASTEXITCODE) { exit 1 }
    & "$env:TEMP\SymbolBauen.exe" "$q\klangpult.ico"
}
& $csc /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /warn:3 /out:"$Ziel" /win32icon:klangpult.ico /win32manifest:app.manifest /resource:"ui.html,ui.html" /resource:"kopfhoerer.txt,kopfhoerer.txt" `
    /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:webview2\Microsoft.Web.WebView2.Core.dll /r:webview2\Microsoft.Web.WebView2.WinForms.dll `
    Rechnen.cs Ton.cs Modell.cs Engine.cs Trenner.cs Pult.cs Fenster.cs
if ($LASTEXITCODE) { exit 1 }
if ((Split-Path $Ziel -Parent) -ne $z -or -not (Test-Path "$z\WebView2Loader.dll")) { Copy-Item "$q\webview2\*.dll" (Split-Path $Ziel -Parent) -Force }
Write-Output 'Fertig.'
