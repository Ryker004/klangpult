<#
Richtet Klangpult ein. Jeder Schritt lässt sich einzeln aufrufen:

  powershell -NoProfile -ExecutionPolicy Bypass -File Einrichten.ps1 -Schritt pruefen
  ... -Schritt geraete                        zeigt alle Tonausgänge, ändert nichts
  ... -Schritt kopfhoerer -Suche "HD 600"     sucht in der Liste der Kopfhörer-Modelle
  ... -Schritt holen                          lädt Equalizer APO 1.4.2 von der offiziellen Seite und prüft die Datei
  ... -Schritt installieren                   kopiert das Programm und startet es
  ... -Schritt anwenden -Datei wunsch.json    übernimmt Farben, Namen, Geräteart und Modell
  ... -Schritt engine                         startet die Einrichtung der Audio-Engine Equalizer APO
  ... -Schritt status                         zeigt, was läuft
  ... -Schritt entfernen -Ja                  macht alles rückgängig und löscht Klangpult

Ohne Angabe wird installiert. -Ziel legt einen anderen Ordner fest. -Probe testet, ohne an Windows etwas zu ändern.
#>
param([ValidateSet('pruefen','geraete','kopfhoerer','holen','installieren','anwenden','engine','status','entfernen')][string]$Schritt = 'installieren', [string]$Suche, [string]$Datei, [string]$Ziel = "$env:USERPROFILE\Klangpult", [switch]$Ja, [switch]$Probe)
$ErrorActionPreference = 'Stop'; try { [Console]::OutputEncoding = [Text.Encoding]::UTF8 } catch { }
$paket = Join-Path $PSScriptRoot 'programm'; $Ziel = [IO.Path]::GetFullPath($Ziel).TrimEnd('\'); $daten = "$Ziel\daten"
# Aus dem Quelltext gibt es noch kein fertiges Programm: mit dem Compiler bauen, der in Windows steckt
if (-not (Test-Path -LiteralPath "$paket\Klangpult.exe") -and (Test-Path -LiteralPath "$paket\quellcode\bauen.ps1")) { [void](& powershell -NoProfile -ExecutionPolicy Bypass -File "$paket\quellcode\bauen.ps1") }
$quelle = if (Test-Path -LiteralPath "$paket\Klangpult.exe") { $paket } elseif (Test-Path -LiteralPath "$Ziel\Klangpult.exe") { $Ziel } else { $null }
if (-not $quelle) { 'FEHLT Der Ordner "programm" ist nicht da. Die ZIP-Datei bitte zuerst ganz entpacken.'; exit 1 }
function Laufend { @(Get-Process Klangpult -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq "$Ziel\Klangpult.exe" }) }
# Ohne den Weg über die Shell, damit kein zweites Fenster aufgeht. Liefert den gestarteten Prozess
function Rufe([string]$exe, [string[]]$werte) {
  if ($Probe) { $werte = @('--abseits', '--daten', $daten) + $werte }
  $i = New-Object Diagnostics.ProcessStartInfo $exe, (($werte | ForEach-Object { if ($_ -match '\s') { '"' + $_ + '"' } else { $_ } }) -join ' '); $i.UseShellExecute = $false; $i.WorkingDirectory = Split-Path $exe; [Diagnostics.Process]::Start($i)
}
function Ausgaenge { $t = [IO.Path]::GetTempFileName(); try { $p = Rufe "$quelle\Klangpult.exe" @('--geraete', $t); if (-not $p.WaitForExit(15000)) { $p.Kill(); throw 'Die Geräteliste kam nicht.' }; Get-Content -LiteralPath $t -Raw -Encoding UTF8 | ConvertFrom-Json } finally { Remove-Item -LiteralPath $t -ErrorAction SilentlyContinue } }
function ApoOrdner { try { (Get-ItemProperty 'HKLM:\SOFTWARE\EqualizerAPO' -ErrorAction Stop).ConfigPath } catch { $null } }
function Starten {
  if (Laufend) { return $true }
  # Über den Explorer, damit Klangpult unabhängig von dem Programm läuft, das dieses Skript aufgerufen hat
  if ($Probe) { [void](Rufe "$Ziel\Klangpult.exe" @()) } else { Start-Process explorer.exe -ArgumentList ('"' + "$Ziel\Klangpult.lnk" + '"') }
  for ($i = 0; $i -lt 60; $i++) { Start-Sleep -Milliseconds 250; if (Laufend) { Start-Sleep 2; return $true } }; return $false
}
function Beenden { if (-not (Laufend)) { return $true }; [void](Rufe "$Ziel\Klangpult.exe" @('--beenden')); for ($i = 0; $i -lt 80; $i++) { if (-not (Laufend)) { return $true }; Start-Sleep -Milliseconds 250 }; return $false }
function Uebernehmen([string]$d) {
  $e = "$daten\einrichtung.txt"; Remove-Item -LiteralPath $e -ErrorAction SilentlyContinue; [void](Rufe "$Ziel\Klangpult.exe" @('--einrichten', $d))
  for ($i = 0; $i -lt 60; $i++) { Start-Sleep -Milliseconds 250; if (Test-Path -LiteralPath $e) { Start-Sleep -Milliseconds 200; return @(Get-Content -LiteralPath $e -Encoding UTF8) } }; return @('FEHLER Klangpult hat nicht geantwortet. Hinweise stehen in ' + "$daten\klangpult.log")
}

switch ($Schritt) {
  'pruefen' {
    $s = Join-Path $PSScriptRoot 'Prüfsummen.txt'
    if (Test-Path -LiteralPath $s) { $falsch = @(); $n = 0; foreach ($z in Get-Content -LiteralPath $s -Encoding UTF8) { if ($z -notmatch '^([0-9A-F]{64})  (.+)$') { continue }; $n++; $p = Join-Path $PSScriptRoot $Matches[2]; $soll = $Matches[1]; if (-not (Test-Path -LiteralPath $p) -or (Get-FileHash -LiteralPath $p).Hash -ne $soll) { $falsch += $p } }; if ($falsch) { 'FEHLT Beschädigt oder unvollständig: ' + ($falsch -join ', ') } else { "OK $n Dateien vollständig" } }
    $b = [Environment]::OSVersion.Version.Build; $arch = (Get-CimInstance Win32_Processor | Select-Object -First 1).Architecture
    if ($arch -ne 9) { 'FEHLT Klangpult braucht einen PC mit Intel- oder AMD-Prozessor (x64).' } elseif ($b -lt 19041) { "FEHLT Windows ist zu alt (Build $b, nötig 19041)." } else { "OK Windows, Build $b" }
    $net = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full' -ErrorAction SilentlyContinue).Release; if ($net -ge 528040) { 'OK .NET Framework 4.8 oder neuer' } else { 'FEHLT .NET Framework 4.8, von Microsoft oder über Windows Update' }
    $k = 'Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}'; $w = foreach ($o in "HKLM:\SOFTWARE\WOW6432Node\$k", "HKLM:\SOFTWARE\$k", "HKCU:\Software\$k") { (Get-ItemProperty $o -ErrorAction SilentlyContinue).pv }; $w = $w | Where-Object { $_ -and $_ -ne '0.0.0.0' } | Select-Object -First 1
    if ($w) { "OK WebView2 $w" } else { 'FEHLT WebView2-Laufzeit von Microsoft, ohne sie öffnet sich das Fenster nicht: https://developer.microsoft.com/microsoft-edge/webview2/' }
    $sac = (Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\CI\Policy' -ErrorAction SilentlyContinue).VerifiedAndReputablePolicyState; if ($sac -eq 1) { 'FEHLT Die intelligente App-Steuerung von Windows ist an. Sie blockiert Programme ohne Signatur, also auch Klangpult. Ob sie aus soll, entscheidet nur der Besitzer des PCs.' } elseif ($sac -eq 2) { 'HINWEIS Die intelligente App-Steuerung prüft gerade noch. Schaltet Windows sie später ein, kann sie Klangpult blockieren.' }
    $c = ApoOrdner; if ($c) { 'OK Equalizer APO ist schon installiert'; $t = Get-Content -LiteralPath "$c\config.txt" -Raw -ErrorAction SilentlyContinue; if ($t -and $t -notmatch 'Include: klangpult\.txt') { 'HINWEIS Es gibt schon eigene Einstellungen in Equalizer APO, vielleicht über Peace. Klangpult sichert sie als config.vor-klangpult.txt und tritt an ihre Stelle. Vorher fragen.' } } else { 'HINWEIS Equalizer APO fehlt noch, das kommt im Schritt engine' }
    if (@('Klangtrenner.exe', 'trenner.onnx', 'onnxruntime.dll', 'DirectML.dll' | Where-Object { -not (Test-Path -LiteralPath "$quelle\trenner\$_") })) { 'HINWEIS Nur Stimme und Nur Instrumente sind nicht eingerichtet, alles andere geht. Anleitung: quellcode\trenner\LIESMICH.md'; break }
    # Trennung von Stimme und Instrumenten: Startet kurz das Netz und misst, wie lange die Grafikkarte für einen Durchlauf braucht. Ein Durchlauf steht alle 93 ms an
    $i = New-Object Diagnostics.ProcessStartInfo "$quelle\trenner\Klangtrenner.exe", ('--modell "' + "$quelle\trenner\trenner.onnx" + '" --name Local\Klangpult-Test'); $i.UseShellExecute = $false; $i.CreateNoWindow = $true; $i.RedirectStandardInput = $true; $i.RedirectStandardOutput = $true; $i.StandardOutputEncoding = [Text.Encoding]::UTF8; $i.WorkingDirectory = "$quelle\trenner"
    try { $p = [Diagnostics.Process]::Start($i); $a = $p.StandardOutput.ReadLineAsync(); $z = if ($a.Wait(40000)) { $a.Result } else { 'keine Antwort' }; try { $p.StandardInput.Close(); if (-not $p.WaitForExit(3000)) { $p.Kill() } } catch { } } catch { $z = $_.Exception.Message }
    if ($z -match '^bereit ([\d.]+) (.*)$') { $ms = [double]::Parse($Matches[1], [Globalization.CultureInfo]::InvariantCulture); $g = $Matches[2]; if ($ms -le 45) { "OK Nur Stimme und Nur Instrumente: $ms ms auf $g" } elseif ($ms -le 80) { "HINWEIS Nur Stimme und Nur Instrumente laufen auf $g knapp ($ms ms), beim Spielen kann es stocken" } else { "HINWEIS $g ist für Nur Stimme und Nur Instrumente zu langsam ($ms ms). Alles andere geht." } }
    elseif ($z -match 'onnxruntime\.dll fehlt') { 'HINWEIS Für Nur Stimme und Nur Instrumente fehlt vermutlich die Visual-C++-Laufzeit von Microsoft: https://aka.ms/vs/17/release/vc_redist.x64.exe . Alles andere geht.' } else { "HINWEIS Nur Stimme und Nur Instrumente gehen hier nicht ($z). Alles andere geht." }
  }
  'geraete' { $a = Ausgaenge; $a.ausgaenge | ConvertTo-Json -Depth 4 }
  'kopfhoerer' {
    $worte = @($Suche -split '\s+' | Where-Object { $_ }); if (-not $worte) { 'Bitte mit -Suche "Marke Modell" aufrufen.'; exit 1 }
    $l = foreach ($z in [IO.File]::ReadLines("$quelle\quellcode\kopfhoerer.txt")) { $t = $z.Split([char]9); $alle = $true; foreach ($x in $worte) { if ($t[1].IndexOf($x, [StringComparison]::OrdinalIgnoreCase) -lt 0) { $alle = $false; break } }; if ($alle) { '{0}   (Messung: {1})' -f $t[1], $t[2] } }
    $l = @($l); if ($l.Count) { $l | Select-Object -First 40; if ($l.Count -gt 40) { "... und $($l.Count - 40) weitere, bitte genauer suchen" } } else { 'Kein Treffer. Mit weniger Wörtern versuchen, sonst ohne Ausgleich lassen.' }
  }
  'holen' {
    $o = Join-Path $quelle 'engine'; $z = Join-Path $o 'EqualizerAPO-x64-1.4.2.exe'; $soll = '7403BE7427BBE1936A40DDED082829B6E217FC4F5990FEE5CBA501F0AE055AFA'
    if (-not (Test-Path -LiteralPath $z)) {
      'Lade Equalizer APO 1.4.2 von sourceforge.net, dem Ort des Herstellers ...'; [void](New-Item -ItemType Directory -Force -Path $o); [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12; $ProgressPreference = 'SilentlyContinue'
      try { Invoke-WebRequest 'https://sourceforge.net/projects/equalizerapo/files/1.4.2/EqualizerAPO-x64-1.4.2.exe/download' -OutFile "$z.teil" -UseBasicParsing -UserAgent 'curl/8.0' } catch { "FEHLER Der Download ging nicht: $($_.Exception.Message)"; exit 1 }
      if ((Get-FileHash -LiteralPath "$z.teil").Hash -ne $soll) { Remove-Item -LiteralPath "$z.teil"; 'FEHLER Die geladene Datei hat nicht die erwartete Prüfsumme und wurde verworfen.'; exit 1 }; Move-Item -LiteralPath "$z.teil" -Destination $z
    }
    if ((Get-FileHash -LiteralPath $z).Hash -eq $soll) { 'OK Equalizer APO 1.4.2 liegt bereit, Prüfsumme stimmt' } else { 'FEHLER Die vorhandene Datei hat nicht die erwartete Prüfsumme: ' + $z; exit 1 }
  }
  'installieren' {
    if ($quelle -ne $paket) { 'FEHLT Bitte aus dem entpackten Paket aufrufen.'; exit 1 }
    $fremd = @(Get-Process Klangpult -ErrorAction SilentlyContinue | Where-Object { $_.Path -ne "$Ziel\Klangpult.exe" }); if ($fremd -and -not $Probe) { 'FEHLER Es läuft schon ein Klangpult aus einem anderen Ordner: ' + $fremd[0].Path; exit 1 }
    if (-not (Beenden)) { 'FEHLER Das laufende Klangpult ließ sich nicht beenden. Bitte neben der Uhr mit Rechtsklick beenden.'; exit 1 }
    [void](New-Item -ItemType Directory -Force -Path $Ziel); Get-ChildItem -LiteralPath $paket -Force | Copy-Item -Destination $Ziel -Recurse -Force; foreach ($d in 'Einrichten.ps1', 'LIESMICH.md') { Copy-Item -LiteralPath (Join-Path $PSScriptRoot $d) -Destination $Ziel -Force }; Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'lizenzen') -Destination $Ziel -Recurse -Force
    # Nimmt den Vermerk „aus dem Internet“ von diesen Dateien. Sonst fragt Windows bei jedem Start nach, auch beim Anmelden
    Get-ChildItem -LiteralPath $Ziel -Recurse -File | Where-Object { $_.FullName -notlike "$daten\*" } | Unblock-File
    $w = New-Object -ComObject WScript.Shell; $orte = @($Ziel); if (-not $Probe) { $orte += [Environment]::GetFolderPath('Desktop') }; foreach ($o in $orte) { $v = $w.CreateShortcut((Join-Path $o 'Klangpult.lnk')); $v.TargetPath = "$Ziel\Klangpult.exe"; $v.WorkingDirectory = $Ziel; $v.Description = 'Equalizer mit Profilen je Tonausgang'; $v.Save() }
    "OK Installiert in $Ziel"; if (Starten) { 'OK Klangpult läuft' } else { 'FEHLER Klangpult ist nicht gestartet. Hinweise stehen in ' + "$daten\klangpult.log"; exit 1 }
    if (-not (ApoOrdner)) { 'HINWEIS Als Nächstes in Klangpult oben auf „Jetzt einrichten“ klicken, sonst ändert sich am Ton noch nichts.' }
  }
  'anwenden' {
    if (-not $Datei -or -not (Test-Path -LiteralPath $Datei)) { 'FEHLT Bitte mit -Datei eine vorhandene Datei angeben.'; exit 1 }; if (-not (Test-Path -LiteralPath "$Ziel\Klangpult.exe")) { 'FEHLT Klangpult ist noch nicht installiert.'; exit 1 }
    if (-not (Starten)) { 'FEHLER Klangpult ist nicht gestartet.'; exit 1 }; $r = Uebernehmen ((Resolve-Path -LiteralPath $Datei).ProviderPath); $r; if ($r -match '^FEHLER') { exit 1 }
  }
  'engine' {
    if (-not (Test-Path -LiteralPath "$Ziel\Klangpult.exe")) { 'FEHLT Klangpult ist noch nicht installiert.'; exit 1 }
    if (-not (Starten)) { 'FEHLER Klangpult ist nicht gestartet.'; exit 1 }; [void](Rufe "$Ziel\Klangpult.exe" @('--engine'))
    'OK Angestoßen. Jetzt ist der Mensch am PC dran:'; '1. Die Windows-Nachfrage bestätigen. Dort steht „Unbekannter Herausgeber“, Equalizer APO ist nicht digital signiert.'; '2. In der Geräteliste die Kopfhörer und Lautsprecher anhaken, die Klangpult steuern soll. Vorhandene Häkchen stehen lassen. Dann OK.'; '3. Danach prüft ein zweites Fenster den Ton, der dabei kurz aussetzen kann, und es folgt noch ein Hinweis. Beide schließen.'; '4. Tut sich scheinbar nichts, steckt das Fenster oft hinter anderen und blinkt nur in der Taskleiste.'; '5. Fragt Windows nach einem Neustart: erst offene Dateien speichern. Ohne Unterschied zwischen den Profilen ist der Neustart nötig.'
  }
  'status' {
    if (Laufend) { 'OK Klangpult läuft' } elseif (Test-Path -LiteralPath "$Ziel\Klangpult.exe") { 'HINWEIS Klangpult ist installiert, läuft aber nicht' } else { 'FEHLT Klangpult ist nicht installiert' }
    $c = ApoOrdner; if ($c) { 'OK Equalizer APO ist installiert'; if ((Get-Content -LiteralPath "$c\config.txt" -Raw -ErrorAction SilentlyContinue) -match 'Include: klangpult\.txt') { 'OK Klangpult ist in Equalizer APO eingehängt' } else { 'HINWEIS Klangpult ist noch nicht eingehängt, das passiert beim nächsten Start von selbst' } } else { 'FEHLT Equalizer APO, Schritt engine' }
    foreach ($a in (Ausgaenge).ausgaenge) { $z = if ($a.zustand -ne 'bereit') { 'HINWEIS ' + $a.zustand } elseif (-not $a.freigeschaltet) { 'FEHLT nicht freigeschaltet, Schritt engine und dort anhaken' } elseif ($a.verbesserungenAus) { 'HINWEIS Audioverbesserungen sind in Windows aus, der Equalizer wird übergangen' } else { 'OK freigeschaltet' }; '{0}: {1} ({2}){3}' -f $z, $a.name, $a.anschluss, $(if ($a.hierLaeuftDerTon) { ', hier läuft der Ton' }) }
    if (Test-Path -LiteralPath "$daten\klangpult.log") { 'Letzte Einträge im Protokoll:'; Get-Content -LiteralPath "$daten\klangpult.log" -Tail 6 -Encoding UTF8 }
  }
  'entfernen' {
    if (-not $Ja) { 'Das löscht Klangpult mit allen eigenen Profilen. Zum Ausführen -Ja anhängen.'; exit 1 }; if (-not (Test-Path -LiteralPath "$Ziel\Klangpult.exe")) { 'FEHLT In diesem Ordner liegt kein Klangpult: ' + $Ziel; exit 1 }
    if (Starten) { $t = "$daten\abschied.json"; [IO.File]::WriteAllText($t, '{"autostart":false}'); Uebernehmen $t }; if (-not (Beenden)) { 'FEHLER Klangpult ließ sich nicht beenden. Bitte neben der Uhr mit Rechtsklick beenden und erneut versuchen.'; exit 1 }
    if (-not $Probe) {
      Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name Klangpult -ErrorAction SilentlyContinue   # falls Klangpult nicht mehr startet und es selbst nicht austragen konnte
      $c = ApoOrdner; if ($c -and (Get-Content -LiteralPath "$c\config.txt" -Raw -ErrorAction SilentlyContinue) -match 'Include: klangpult\.txt') { if (Test-Path -LiteralPath "$c\config.vor-klangpult.txt") { Copy-Item -LiteralPath "$c\config.vor-klangpult.txt" -Destination "$c\config.txt" -Force; 'OK Frühere Einstellungen von Equalizer APO zurückgeholt' } else { [IO.File]::WriteAllText("$c\config.txt", ''); 'OK Aus Equalizer APO ausgehängt' }; Remove-Item -LiteralPath "$c\klangpult.txt" -ErrorAction SilentlyContinue }
      $v = Join-Path ([Environment]::GetFolderPath('Desktop')) 'Klangpult.lnk'; if ((Test-Path -LiteralPath $v) -and (New-Object -ComObject WScript.Shell).CreateShortcut($v).TargetPath -eq "$Ziel\Klangpult.exe") { Remove-Item -LiteralPath $v }
      if (Test-Path 'C:\ProgramData\Klangpult') { try { Remove-Item 'C:\ProgramData\Klangpult' -Recurse -Force } catch { 'HINWEIS C:\ProgramData\Klangpult ist noch in Benutzung, nach einem Neustart von Hand löschen' } }
    }
    Set-Location $env:TEMP; foreach ($d in 'Klangpult.exe', 'Klangpult.lnk', 'Microsoft.Web.WebView2.Core.dll', 'Microsoft.Web.WebView2.WinForms.dll', 'WebView2Loader.dll', 'engine', 'trenner', 'quellcode', 'lizenzen', 'daten', 'LIESMICH.md', 'Einrichten.ps1') { $p = Join-Path $Ziel $d; for ($i = 0; (Test-Path -LiteralPath $p) -and $i -lt 20; $i++) { try { Remove-Item -LiteralPath $p -Recurse -Force } catch { Start-Sleep -Milliseconds 300 } }; if (Test-Path -LiteralPath $p) { "HINWEIS Blieb liegen: $p" } }
    if (-not (Get-ChildItem -LiteralPath $Ziel -Force)) { try { Remove-Item -LiteralPath $Ziel } catch { "HINWEIS Der leere Ordner $Ziel ist noch geöffnet und kann von Hand weg" } }; 'OK Klangpult ist entfernt'; 'HINWEIS Umbenannte Tonausgänge behalten ihren Namen. Equalizer APO bei Bedarf in Windows unter Installierte Apps deinstallieren und danach neu starten.'
  }
}
