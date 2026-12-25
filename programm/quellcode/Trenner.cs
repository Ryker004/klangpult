// Stimme und Instrumente trennen: startet Klangtrenner.exe, sobald es gebraucht wird, und reicht die Pegel weiter.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;

namespace Klangpult
{
    public static class Trenner
    {
        public static volatile bool Bereit, Fliesst; public static volatile string Fehler = ""; public static volatile int Verzug, Luecken;
        public static string Modul = @"C:\ProgramData\Klangpult\Klangtrenner.dll"; public static Action Geaendert = delegate { };
        static readonly object schloss = new object(); static Process p; static bool soll; static string pegel = "", gesendet = ""; static DateTime ausSeit, absturz; static int abstuerze;
        static string Teil(string n) { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "trenner", n); }
        public static bool Da { get { return Engine.NurProbe || new[] { "Klangtrenner.exe", "Klangtrenner.dll", "trenner.onnx", "onnxruntime.dll", "DirectML.dll" }.All(n => File.Exists(Teil(n))); } }
        public static bool Laeuft { get { return p != null; } }

        // Wird bei jeder Änderung aufgerufen und tut nur etwas, wenn sich etwas geändert hat
        public static void Soll(bool an, double stimme, double rest)
        {
            lock (schloss)
            {
                if (an) { pegel = "g " + stimme.ToString("0.0000", CultureInfo.InvariantCulture) + " " + rest.ToString("0.0000", CultureInfo.InvariantCulture); if (p == null) { if (!Engine.NurProbe && Fehler == "") Starten(); } else Senden(); }
                else if (soll) ausSeit = DateTime.UtcNow; soll = an;
            }
        }
        public static void NeuerVersuch() { lock (schloss) { Fehler = ""; abstuerze = 0; } }
        static void Senden() { if (p == null || pegel == gesendet) return; try { p.StandardInput.WriteLine(pegel); p.StandardInput.Flush(); gesendet = pegel; } catch { } }
        static void Starten()
        {
            try
            {
                Bereitlegen(); var q = new Process { EnableRaisingEvents = true, StartInfo = new ProcessStartInfo(Teil("Klangtrenner.exe"), "--modell \"" + Teil("trenner.onnx") + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, WorkingDirectory = Path.GetDirectoryName(Teil("x")) } };
                q.OutputDataReceived += (s, e) => { if (e.Data != null) Zeile(q, e.Data); }; q.Exited += (s, e) => Weg(q); p = q; gesendet = ""; Bereit = Fliesst = false; q.Start(); q.BeginOutputReadLine(); Senden(); Speicher.Log("Klangtrenner gestartet");
            }
            catch (Exception e) { p = null; Fehler = "Der Klangtrenner ließ sich nicht starten."; Speicher.Log("Klangtrenner: " + e.Message); ThreadPool.QueueUserWorkItem(x => Geaendert()); }
        }
        // Der Windows-Audiodienst darf nicht im Benutzerordner lesen, deshalb liegt das Modul in ProgramData. Die Prüfsumme im Namen erlaubt eine neue Fassung, während die alte noch geladen ist
        static void Bereitlegen()
        {
            string o = @"C:\ProgramData\Klangpult"; Directory.CreateDirectory(o); var b = File.ReadAllBytes(Teil("Klangtrenner.dll")); string ziel; using (var h = SHA256.Create()) ziel = Path.Combine(o, "Klangtrenner-" + BitConverter.ToString(h.ComputeHash(b)).Replace("-", "").Substring(0, 8).ToLowerInvariant() + ".dll");
            if (!File.Exists(ziel) || !File.ReadAllBytes(ziel).SequenceEqual(b)) File.WriteAllBytes(ziel, b); Modul = ziel; foreach (var alt in Directory.GetFiles(o, "Klangtrenner-*.dll")) if (!alt.Equals(ziel, StringComparison.OrdinalIgnoreCase)) try { File.Delete(alt); } catch { }
        }
        static void Zeile(Process q, string z)
        {
            if (q != p) return; var t = z.Split(' ');
            if (t[0] == "bereit") { Bereit = true; Speicher.Log("Klangtrenner " + z); Geaendert(); }
            else if (t[0] == "fehler") Speicher.Log("Klangtrenner " + z);
            else if (t[0] == "stand" && t.Length >= 6) { int v, l; int.TryParse(t[1], out v); int.TryParse(t[3], out l); bool f = t[4] == "1" && t[5] == "1", neu = f != Fliesst || Math.Abs(v - Verzug) > 5; if (l > Luecken) Speicher.Log("Klangtrenner: " + l + " Aussetzer, Verzögerung " + v + " ms, Rechenzeit " + t[2] + " ms"); Luecken = l; Verzug = v; Fliesst = f; if (neu) Geaendert(); }
        }
        static void Weg(Process q)
        {
            lock (schloss)
            {
                if (q != p) return; p = null; Bereit = Fliesst = false; if (!soll) return; if ((DateTime.UtcNow - absturz).TotalSeconds > 60) abstuerze = 0; absturz = DateTime.UtcNow; int code = -1; try { code = q.ExitCode; } catch { }
                Speicher.Log("Klangtrenner unerwartet beendet (" + code + ")"); if (++abstuerze >= 3 || code == 2) Fehler = "Die Grafikkarte konnte Stimme und Musik gerade nicht trennen."; else Starten();
            }
            Geaendert();
        }
        // Nach dem Ausschalten bleibt der Rechner kurz bereit, damit ein schneller Wechsel sofort klappt
        public static void Takt() { lock (schloss) if (!soll && p != null && (DateTime.UtcNow - ausSeit).TotalSeconds > 20) Beenden(); }
        public static void Ende() { lock (schloss) { soll = false; Beenden(); } }
        static void Beenden() { var q = p; p = null; Bereit = Fliesst = false; if (q == null) return; try { q.StandardInput.Close(); if (!q.WaitForExit(1500)) q.Kill(); } catch { } Speicher.Log("Klangtrenner beendet"); }
    }
}
