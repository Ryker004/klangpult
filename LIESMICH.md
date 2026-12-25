# Klangpult

Equalizer für alle Töne des PCs, mit eigenen Profilen und einer eigenen Farbe je Tonausgang. Stand 24.12.2026.

## Einrichten

**Mit Claude:** Den Text aus `MASTER-PROMPT.txt` in Claude Code oder in den Bereich „Code“ der Claude-App einfügen. Claude fragt nach Farben und Geräten und erledigt den Rest.

**Ohne Claude:**

1. Die ZIP-Datei ganz entpacken und `Installieren.cmd` doppelklicken. Das Skript lädt dabei Equalizer APO von sourceforge.net und prüft die Datei. Warnt Windows vor einem unbekannten Programm: Klangpult ist nicht digital signiert, weiter geht es über „Weitere Informationen“.
2. In Klangpult oben auf **Jetzt einrichten** klicken und die Windows-Nachfrage bestätigen. Auch dort steht „Unbekannter Herausgeber“.
3. In der Geräteliste **deine Kopfhörer und deine Boxen anhaken**, dann OK. Beide müssen dafür eingesteckt und an sein, Boxen am Monitor brauchen den laufenden Monitor.
4. Weitere Hinweisfenster schließen. Ist zwischen den Profilen kein Unterschied zu hören, den PC einmal neu starten.
5. Oben rechts in den **Einstellungen** Kopfhörer oder Lautsprecher, die Farbe und das Kopfhörer-Modell wählen. Das gilt immer für das Gerät, das oben angewählt ist.

Kommt später ein Gerät dazu, zeigt Klangpult bei diesem Gerät **Freischalten** an. Vorhandene Häkchen dabei stehen lassen, sonst wird der Equalizer dort wieder entfernt.

## Bedienen

| Was | Wie |
|---|---|
| Gerät wählen | Oben auf den Namen klicken. Jedes Gerät hat seine eigene Farbe. Darunter steht, wo der Ton gerade läuft |
| Profil wechseln | Links anklicken, oder Rechtsklick auf das Symbol neben der Uhr |
| Klang grob formen | **Klangfeld** unten links: Punkt nach Warm, Klar, Kräftig oder Sanft ziehen. Doppelklick stellt auf die Mitte |
| Klang genau formen | Griffe in der Kurve ziehen. Doppelklick stellt auf 0, das Mausrad geht in halben Schritten |
| Klang finden | Links unten. Sieben Hörvergleiche zwischen A und B, daraus entsteht ein eigenes Profil. Musik muss dabei laufen |
| Bühne | Kopfhörer: nach links klingt es wie Boxen vor dir, nach rechts weiter. Lautsprecher: enger oder breiter |
| Eigenes Profil | „Neues Profil“ kopiert das aktuelle Profil, danach den Namen eintippen |
| Rückgängig | Strg+Z, wiederherstellen mit Strg+Y, oder die Pfeile neben „Einfach“ |
| Vergleichen | „Vergleichen“ unten rechts gedrückt halten, dann hörst du es ohne Equalizer. Beides ist etwa gleich laut, damit nicht einfach das Lautere gewinnt |
| Nur Stimme | Über der Kurve. Löst Gesang und Sprache live heraus. Mit dem Regler „Musik dahinter“ bleibt der Rest leise dabei, ganz links ist er aus |
| Nur Instrumente | Daneben. Nimmt die Stimme heraus, zum Beispiel für Karaoke |
| Equalizer aus | Schalter oben rechts. Die Balance bleibt dabei erhalten |
| Feinarbeit | „Genau“ einschalten, Doppelklick ins Feld setzt einen Punkt. Dort liegen auch Balance und „Leise Musik voller“ |
| Farbe und Art | In den Einstellungen (Symbol oben rechts), ganz oben |
| Kopfhörer-Modell | Ebenfalls in den Einstellungen, 6.010 Modelle zum Suchen. Gleicht messbare Eigenheiten des Modells aus. Nur wählen, wenn das Modell sicher stimmt |

## Automatik und Tasten

**Automatik:** In den Einstellungen ein Programm hinzufügen und ein Profil dazu wählen. Ist das Programm im Vordergrund, wechselt Klangpult dorthin, etwa fünf Sekunden nach dem Verlassen wieder zurück. Wer währenddessen selbst ein Profil wählt, behält es, bis das Programm zwei Minuten lang nicht vorn war. Die Regeln gelten je Gerät.

| Tasten | Wirkung |
|---|---|
| Strg + Alt + Bild ab | Nächstes Profil |
| Strg + Alt + Bild auf | Voriges Profil |
| Strg + Alt + Ende | Equalizer an oder aus |
| Strg + Alt + Pos1 | Alles, nur Stimme, nur Instrumente (nur wenn eingerichtet) |

Die Tasten wirken überall auf den Ausgang, über den gerade Ton läuft. Eine kleine Einblendung unten zeigt das Profil. In Spielen im exklusiven Vollbild ist sie nicht zu sehen, der Wechsel klappt trotzdem. Abschalten lassen sich die Tasten in den Einstellungen.

## Stimme und Instrumente trennen

**Nicht dabei, muss extra eingerichtet werden.** Das Netz dafür hat keine eindeutige Lizenz und wird deshalb hier nicht verteilt. Wie es geht, steht in `programm\quellcode\trenner\LIESMICH.md`. Ohne diese Einrichtung sind die beiden Knöpfe grau, alles andere läuft.

- **So geht es:** Ein neuronales Netz auf der Grafikkarte zerlegt den laufenden Ton in Stimme und Rest. Es rechnet nur auf diesem PC und nur, solange „Nur Stimme“ oder „Nur Instrumente“ gewählt ist.
- **Verzögerung:** Der Ton kommt etwa 0,2 Sekunden später. Bei Musik fällt das nicht auf, in Videos sieht man es an den Lippen, in Spielen stört es. Wird die Rechnung knapp, nimmt sich Klangpult mehr Zeit, höchstens 0,6 Sekunden.
- **Qualität:** Reste bleiben hörbar. An 14 Musikausschnitten mit bekannten Einzelspuren lag die Stimme im Mittel bei 8,8 dB, die Instrumente bei 12,9 dB (Verhältnis von Nutzsignal zu Fehler). Chöre, Hall auf der Stimme und Instrumente, die wie Stimmen klingen, sind am schwierigsten.
- **Aufwand:** Alle 93 ms ein Durchlauf, auf einer GTX 1060 dauert er etwa 12 bis 20 ms. Eine viel schwächere Grafikkarte schafft das nicht.
- **Nach einem Neustart** ist immer „Alles“ gewählt. Die Einstellung des Reglers bleibt.
- **Fehlt die Rechnung**, läuft der Ton unverändert weiter.

## Gut zu wissen

Wird es durch einen Wechsel lauter, blendet Klangpult in etwa einer Sekunde hoch, damit der Pegel auf den Ohren nicht springt.

Das Kreuz oben rechts schließt nur das Fenster. Klangpult läuft neben der Uhr weiter, damit Automatik, Tasten und „Leise Musik voller“ funktionieren. Ganz beenden: Rechtsklick auf das Symbol, „Beenden“. Der eingestellte Klang bleibt auch dann erhalten.

## Nach einem Treiberupdate

Ein neuer Grafik- oder Audiotreiber legt Tonausgänge in Windows oft neu an: mit altem Namen, wieder eingeschaltet und ohne Equalizer. Klangpult erkennt das Gerät wieder und stellt her:

- **Name**, zum Beispiel „Boxen“ statt der Typnummer deines Monitors
- **Profile**, Farbe, Balance und Kopfhörer-Modell
- **Abschaltung:** Was in Windows ausgeschaltet war, wird wieder ausgeschaltet

Danach erscheint neben der Uhr eine Meldung. **Ein Klick bleibt nötig:** Bei einem neu angelegten Gerät muss die Engine über **Freischalten** neu eingehängt werden, das erlaubt Windows nur mit deiner Bestätigung.

Läuft Klangpult während des Updates nicht, holt es das beim nächsten Start nach. Es ist dann vorsichtiger: Den Namen setzt es nur zurück, wenn der Ausgang noch seinen ursprünglichen Namen trägt, und den Standardausgang schaltet es nicht ab. Am zuverlässigsten klappt es, wenn „Mit Windows starten“ eingeschaltet ist. Hängt ein Monitor an einem anderen Bildschirmanschluss, kann ihn Windows als neues Gerät führen. Dann kopiert Klangpult nur die Profile, und das auch nur, wenn der Name passt.

## Wenn nichts zu hören ist

- **Kein Unterschied zwischen den Profilen:** PC einmal neu starten.
- **Weiterhin nichts:** In den Windows-Soundeinstellungen beim Gerät die Audioverbesserungen prüfen. Stehen sie auf „Aus“, übergeht Windows jeden Equalizer. Klangpult meldet das oben im Fenster.
- **Ein Streamingdienst oder geschützter Film streikt:** Die Engine schaltet eine Schutzfunktion im Windows-Audiodienst ab (`DisableProtectedAudioDG`). Das kann kopiergeschützte Wiedergabe stören.

## Befehlszeile

```
Klangpult.exe --profil Bass
Klangpult.exe --profil Nacht --geraet Boxen
Klangpult.exe --nur stimme
Klangpult.exe --nur instrumente
Klangpult.exe --nur alles
Klangpult.exe --aus
Klangpult.exe --an
Klangpult.exe --einrichten wunsch.json
Klangpult.exe --beenden
```

## Aufbau

| Ort | Inhalt |
|---|---|
| `Klangpult.exe` | Das Programm |
| `daten\einstellungen.json` | Alle Profile, daneben eine `.sicherung` |
| `daten\klangpult.log` | Protokoll, nur lokal |
| `trenner\` | Klangtrenner.exe mit Netz und Laufzeit, nur wenn selbst eingerichtet |
| `engine\` | Installationsdatei von Equalizer APO 1.4.2, geladen mit `-Schritt holen` |
| `quellcode\` | Quelltext, `bauen.ps1` baut Klangpult.exe neu |
| `lizenzen\` | Lizenzen der fremden Bestandteile |

Für die Trennung hängt vorn in der Kette ein kleines Modul, `C:\ProgramData\Klangpult\Klangtrenner-….dll`. Es reicht den Ton an `trenner\Klangtrenner.exe` weiter und mischt das Ergebnis. Quelltext in `quellcode\trenner\`.

Klangpult greift selbst nicht in den Ton ein. Es schreibt die Einstellungen in `C:\Program Files\EqualizerAPO\config\klangpult.txt`, die Engine im Windows-Audiodienst rechnet damit. War dort schon eine `config.txt`, liegt sie daneben als `config.vor-klangpult.txt`. Klangpult selbst lädt nichts aus dem Netz und öffnet keinen Port. Für die WebView2-Laufzeit von Microsoft, die das Fenster zeichnet, ist das nicht geprüft. Die Engine legt eine eigene Update-Prüfung an, die gelegentlich nach neuen Fassungen sieht.

## Entfernen

1. Im Ordner Klangpult diesen Befehl ausführen, er löscht das Programm mit allen Profilen und holt frühere Einstellungen von Equalizer APO zurück: `powershell -ExecutionPolicy Bypass -File Einrichten.ps1 -Schritt entfernen -Ja`
2. Alle Tongeräte einschalten und in Windows unter Installierte Apps „Equalizer APO“ deinstallieren. Ausgeschaltete Geräte überspringt die Deinstallation, dort bliebe ein toter Verweis zurück.
3. Den PC neu starten.

Umbenannte Tonausgänge behalten ihren Namen, das lässt sich in den Windows-Soundeinstellungen ändern.

## Fremde Bestandteile

| Teil | Von | Lizenz |
|---|---|---|
| Equalizer APO 1.4.2, **nicht enthalten**, `-Schritt holen` lädt es vom Hersteller | Jonas Thedering, https://sourceforge.net/projects/equalizerapo/ (dort auch der Quelltext) | GPL 2 |
| AutoEq, Ausgleichskurven für 6.010 Kopfhörer | Jaakko Pasanen, https://github.com/jaakkopasanen/AutoEq | MIT, die Messungen stammen von den dort genannten Quellen |
| ONNX Runtime 1.24.4, nur zwei Kopfdateien für den Klangtrenner | Microsoft | MIT |
| WebView2 | Microsoft | BSD-artig |

Das Netz und die Laufzeit für „Nur Stimme“ und „Nur Instrumente“ sind nicht enthalten, siehe `programm\quellcode\trenner\LIESMICH.md`.
