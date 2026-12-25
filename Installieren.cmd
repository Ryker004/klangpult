@echo off
chcp 65001 >nul
rem Installiert Klangpult ohne Claude. Farben, Art und Modell lassen sich danach in den Einstellungen waehlen
if not exist "%~dp0Einrichten.ps1" (
  echo Bitte zuerst die ZIP-Datei ganz entpacken, dann noch einmal doppelklicken.
  pause
  exit /b 1
)
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Einrichten.ps1" -Schritt holen
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Einrichten.ps1" -Schritt installieren
echo.
pause
