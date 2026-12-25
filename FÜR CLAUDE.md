# Klangpult einrichten, Anleitung für Claude

Klangpult ist ein Equalizer für alle Töne eines Windows-PCs, mit eigenen Profilen und einer eigenen Farbe je Tonausgang. Der Nutzer hat es von GitHub. Der Nutzer kann vermutlich nicht programmieren: Technik übernehmen, kurz und ohne Fachsprache erklären, eine Sache nach der anderen fragen.

**Voraussetzung:** Du kannst auf diesem PC Befehle ausführen, zum Beispiel in Claude Code oder im Bereich „Code“ der Claude-App. Kannst du das nicht, sag es und verweise auf `Installieren.cmd`: Doppelklick, danach wählt der Nutzer Farbe, Art und Modell selbst in den Einstellungen von Klangpult.

## Was auf dem PC verändert wird

Das dem Nutzer vor der Installation sagen:

- **Programm** in `%USERPROFILE%\Klangpult`, dazu eine Verknüpfung auf dem Desktop. Auf Wunsch startet es mit Windows (Eintrag „Klangpult“ unter HKCU, Run).
- **Equalizer APO 1.4.2**, eine freie Audio-Engine, wird vom Hersteller geladen und installiert. Sie hängt sich in den Windows-Audiodienst, braucht Administratorrechte und schaltet dort eine Schutzfunktion ab (`DisableProtectedAudioDG`). Kopiergeschützte Wiedergabe kann dadurch in Einzelfällen streiken.
- **Namen der Tonausgänge** in Windows, falls der Nutzer eigene Namen möchte.
- **Ein kleines Modul** in `C:\ProgramData\Klangpult`, sobald „Nur Stimme“ oder „Nur Instrumente“ benutzt wird.

Klangpult selbst lädt nichts aus dem Netz und schickt nichts weg. Nur der Einrichtungsschritt `holen` lädt eine Datei von sourceforge.net und prüft sie. Das Fenster zeichnet die WebView2-Laufzeit von Microsoft, deren Netzverkehr ist nicht geprüft, und Equalizer APO sieht gelegentlich nach neuen Fassungen. Die Programme sind nicht digital signiert, der Quelltext liegt in `programm\quellcode`. Dort baut `bauen.ps1` die `Klangpult.exe` mit dem Compiler neu, der in Windows steckt.

## Ablauf

Alle Schritte laufen über `Einrichten.ps1` im Paketordner:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File "<Paketordner>\Einrichten.ps1" -Schritt pruefen
```

Bei `pruefen`, `installieren`, `anwenden` und `status` beginnen die Ergebnisse mit OK, HINWEIS, FEHLT oder FEHLER. Die übrigen Schritte liefern Listen oder eine Anleitung für den Nutzer.

1. **Lesen.** `Einrichten.ps1` überfliegen, bei Zweifeln auch den Quelltext. Passt etwas nicht zu dieser Anleitung, aufhören und dem Nutzer sagen, was.
2. **`-Schritt pruefen`** ändert nichts. Bei FEHLT erst klären. Warnungen und Schutzfunktionen von Windows nicht selbst abschalten, das entscheidet der Nutzer.
3. **`-Schritt geraete`** listet alle Tonausgänge als JSON, ändert nichts. `vermutlich` ist nur geraten: Am Kopfhöreranschluss steht in Windows oft „Lautsprecher“, und Monitore tauchen mit ihrer Typnummer auf.
4. **Fragen.** Mit den echten Namen aus der Liste, am besten als Auswahl:
   - Welcher Ausgang sind die Kopfhörer, welcher die Boxen? Ist ein Gerät `nicht eingesteckt`, einstecken lassen und neu auflisten. Ist es `in Windows ausgeschaltet`, in den Soundeinstellungen einschalten lassen. Weitere Ausgänge dürfen bleiben, wie sie sind.
   - Welche Farbe für die Kopfhörer, welche für die Boxen? Vorschläge stehen unten, jede andere Farbe geht auch.
   - Wie sollen die beiden heißen? Der Name gilt in ganz Windows. Ohne Wunsch `name` weglassen.
   - Welches Kopfhörer-Modell genau? Dann mit `-Schritt kopfhoerer -Suche "Marke Modell"` nachsehen und den Namen Zeichen für Zeichen übernehmen. Bei mehreren Fassungen nachfragen. Steht es nicht in der Liste oder ist es unsicher, `modell` weglassen, sonst klingt es schlechter statt besser.
   - Soll Klangpult mit Windows starten? Empfehlung: ja, dann gelten Tasten und Automatik sofort.
5. **`-Schritt holen`** lädt die Installationsdatei von Equalizer APO und vergleicht die Prüfsumme. Vorher kurz sagen. Meldet der Schritt FEHLER, nichts von einer anderen Seite nehmen. Danach kopiert **`-Schritt installieren`** das Programm und öffnet es. Liegt nur der Quelltext vor, baut das Skript das Programm vorher selbst. Das Skript nimmt den kopierten Dateien den Vermerk „aus dem Internet“, sonst fragt Windows bei jedem Start nach. Dem Nutzer vorher kurz sagen.
6. **`wunsch.json`** als UTF-8 in den Paketordner schreiben, Muster unten, dann `-Schritt anwenden -Datei "<Pfad>\wunsch.json"`. Der Befehl darf beliebig oft laufen, was fehlt, bleibt unverändert.
7. **`-Schritt engine`** nur, wenn Equalizer APO fehlt oder ein Ausgang nicht freigeschaltet ist. Danach ist der Nutzer dran: Windows-Nachfrage bestätigen, Kopfhörer und Boxen anhaken, OK. Beide Geräte müssen dabei an und eingesteckt sein. Sag ihm vorher, dass dort „Unbekannter Herausgeber“ steht, dass danach noch ein Prüffenster und ein Hinweis kommen und dass sich ein Fenster hinter anderen verstecken kann. Fragt Windows nach einem Neustart, erst offene Dateien speichern lassen.
8. **`-Schritt status`** muss für Kopfhörer und Boxen „OK freigeschaltet“ zeigen. Andere Ausgänge sind egal. Dann den Nutzer Musik anmachen und zwischen „Neutral“ und „Bass“ wechseln lassen. Hört er keinen Unterschied, den PC einmal neu starten, vorher offene Dateien speichern lassen.
9. **Zum Schluss** kurz erklären: Klangpult läuft neben der Uhr weiter, das Kreuz schließt nur das Fenster. Strg + Alt + Bild ab wechselt das Profil, Strg + Alt + Pos1 schaltet zwischen allem, nur Stimme und nur Instrumenten um, das geht nur, wenn die Trennung eingerichtet ist. Alles Weitere steht in `LIESMICH.md`.

## Muster für wunsch.json

```json
{
  "ausgaenge": [
    { "id": "{Kennung aus -Schritt geraete}", "art": "kopfhoerer", "farbe": "#b794ff", "name": "Kopfhörer", "modell": "Sennheiser HD 600" },
    { "id": "{Kennung aus -Schritt geraete}", "art": "lautsprecher", "farbe": "#ffa552", "name": "Boxen" }
  ],
  "autostart": true
}
```

| Feld | Bedeutung |
|---|---|
| `id` | Kennung mit geschweiften Klammern, Pflicht |
| `art` | `kopfhoerer` oder `lautsprecher`. Bestimmt die Werksprofile und das Symbol |
| `farbe` | `#rrggbb`, leerer Text stellt auf die Farbe ab Werk |
| `name` | Neuer Name in Windows, höchstens 40 Zeichen. Nimmt Windows ihn nicht an, in den Soundeinstellungen von Hand umbenennen lassen |
| `modell` | Nur bei Kopfhörern, genau wie in der Liste. Leerer Text schaltet den Ausgleich ab |
| `profil` | Startprofil, zum Beispiel `Neutral`, `Loudness`, `Bass`, `Warm`, `Film` |
| `autostart`, `tasten` | `true` oder `false` |

## Farben

Klangpult leitet aus einer Farbe die ganze Oberfläche ab, dunkler Hintergrund inklusive, und hält die Schrift dabei lesbar. Zwei klar verschiedene Farben helfen, die Geräte auf einen Blick zu unterscheiden.

| Farbe | Wert | Farbe | Wert |
|---|---|---|---|
| Blau (Kopfhörer ab Werk) | `#6aaeff` | Rot | `#ff7d73` |
| Grün (Boxen ab Werk) | `#4fdc9c` | Orange | `#ffa552` |
| Türkis | `#4fc9e8` | Gelb | `#f0cf5a` |
| Indigo | `#8f9bff` | Limette | `#a5d65c` |
| Violett | `#b794ff` | Grau | `#b9bec8` |
| Rosa | `#ff8fc4` | | |

## Worauf es ankommt

- **Klangpult nicht direkt starten**, das Skript macht es über den Explorer. Nur so läuft es unabhängig von dir weiter, und der Autostart landet an der richtigen Stelle.
- **Zielordner so lassen.** Unter `%APPDATA%` oder `%LOCALAPPDATA%` sieht je nach Claude-App nur Claude den Ordner.
- **Schon Equalizer APO oder Peace da?** Klangpult sichert die bisherige `config.txt` als `config.vor-klangpult.txt` und tritt an ihre Stelle. Vorher fragen.
- **„Nur Stimme“ und „Nur Instrumente“** sind nicht dabei. Will der Nutzer sie, steht der Weg in `programm\quellcode\trenner\LIESMICH.md`. Danach misst `pruefen`, ob die Grafikkarte reicht: Alle 93 ms steht ein Durchlauf an, bis 45 ms ist genug Luft.
- **Anpassen:** Der Quelltext liegt in `programm\quellcode`, die Oberfläche in `ui.html`. Nach einer Änderung Klangpult beenden, `bauen.ps1` ausführen und `-Schritt installieren` wiederholen. Eigene Profile bleiben dabei erhalten.
- **Fehler** stehen in `%USERPROFILE%\Klangpult\daten\klangpult.log`.

## Entfernen

`-Schritt entfernen -Ja` löscht Klangpult mit allen eigenen Profilen und holt frühere Einstellungen von Equalizer APO zurück. Vorher ausdrücklich fragen. Erst danach deinstalliert der Nutzer Equalizer APO unter Installierte Apps, dabei sollten alle Tongeräte an sein, und startet den PC neu.
