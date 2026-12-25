# Klangpult

**Equalizer für alle Töne eines Windows-PCs**, mit eigenen Profilen und einer eigenen Farbe je Tonausgang. Kopfhörer und Boxen behalten jeweils ihren eigenen Klang.

*English: A system-wide equalizer for Windows with separate profiles and colors per audio output, built on Equalizer APO. Interface and docs are in German. Your own AI assistant can translate and adapt it, the full source is included.*

- **Klang formen:** Kurve ziehen, einen Punkt auf dem Klangfeld verschieben oder sich mit sieben Hörvergleichen hinführen lassen
- **Kopfhörer ausgleichen:** 6.010 Modelle aus AutoEq
- **Automatik:** Profil wechselt je nach Programm, dazu Tasten für überall
- **Alles lokal:** Klangpult selbst schickt nichts ins Netz

## Einrichten mit Claude

Diesen Text in Claude Code oder in den Bereich „Code“ der Claude-App einfügen, den Rest macht Claude:

```text
Ich möchte das Programm „Klangpult“ einrichten, einen Equalizer für Windows. Es liegt hier: https://github.com/Ryker004/klangpult
Lade die ZIP-Datei der neuesten Version unter „Releases“ in meine Downloads und entpack sie dort.

Richte es bitte komplett für mich ein:

1. Lies die Datei „FÜR CLAUDE.md“ in dem Ordner. Schau kurz in die Skripte, ob sie wirklich nur das tun, was dort steht, und sag mir in zwei, drei Sätzen, was auf meinem PC verändert wird.
2. Sieh nach, welche Tonausgänge mein PC hat. Frag mich, welcher davon meine Kopfhörer und welcher meine Boxen sind, wie sie heißen sollen und welches Kopfhörer-Modell ich genau habe.
3. Frag mich nach meinen Farben, eine für die Kopfhörer und eine für die Boxen.
4. Installier danach alles, trag meine Antworten ein und prüf, ob es läuft.

Ich kann nicht programmieren, also erklär es einfach und übernimm die Technik. Sag mir genau, wo ich selbst klicken muss. Frag mich, bevor du etwas überschreibst, das schon auf meinem PC ist.
```

## Einrichten ohne Claude

1. Unter **Releases** die neueste `Klangpult.zip` laden und **ganz entpacken**.
2. `Installieren.cmd` doppelklicken. Dabei wird Equalizer APO 1.4.2 vom Hersteller geladen und geprüft.
3. In Klangpult auf **Jetzt einrichten** klicken und Kopfhörer und Boxen anhaken.

Die Programme sind nicht digital signiert, Windows warnt deshalb vielleicht. Alles Weitere steht in der [Anleitung](LIESMICH.md).

**Vorher wissen:** Equalizer APO hängt sich in den Windows-Audiodienst und schaltet dort eine Schutzfunktion ab. Kopiergeschützte Wiedergabe kann dadurch in Einzelfällen streiken.

## Selbst anpassen

Der Quelltext liegt in [programm/quellcode](programm/quellcode), die Oberfläche komplett in `ui.html`. `bauen.ps1` baut das Programm mit dem Compiler, der in Windows steckt, es muss nichts installiert werden.

## Nur Stimme, nur Instrumente

Klangpult kann Gesang und Musik live trennen. Das neuronale Netz dafür hat **keine eindeutige Lizenz** und liegt deshalb nicht bei. Der eigene Teil des Codes ist dabei, der Weg zum Selbsteinrichten steht [hier](programm/quellcode/trenner/LIESMICH.md). Ohne diesen Schritt sind die beiden Knöpfe grau, alles andere läuft.

## Lizenz

Der eigene Code steht unter der [MIT-Lizenz](LICENSE): benutzen, ändern und weitergeben ist erlaubt. Fremde Bestandteile behalten ihre eigene Lizenz, siehe [Tabelle in der Anleitung](LIESMICH.md#fremde-bestandteile) und Ordner [lizenzen](lizenzen).
