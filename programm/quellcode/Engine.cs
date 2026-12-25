// Verbindung zur Audio-Engine Equalizer APO: Zustand erkennen, Einstellungen schreiben, Einrichtung starten.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace Klangpult
{
    public static class Engine
    {
        const string Schluessel = @"SOFTWARE\EqualizerAPO", Geraete = @"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render\", Summe = "7403BE7427BBE1936A40DDED082829B6E217FC4F5990FEE5CBA501F0AE055AFA";
        const string Vorher = "{EACD2258-FCAC-4FF4-B36D-419E924A6D79}", Nachher = "{EC1CC9CE-FAED-4822-828A-82A81A6F018F}";
        public static bool NurProbe;                                  // Testbetrieb: nichts an Windows weitergeben
        public static volatile string Schritt = "", Fehler = ""; public static volatile bool Nachtraeglich; public static Action Geaendert = delegate { };
        static string Wert(string name) { try { using (var k = Registry.LocalMachine.OpenSubKey(Schluessel)) return k == null ? null : k.GetValue(name) as string; } catch { return null; } }
        public static bool Da { get { string p = Wert("InstallPath"); return p != null && File.Exists(Path.Combine(p, "EqualizerAPO.dll")); } }

        // Ist die Engine bei diesem Ausgang eingehängt?
        public static bool Aktiv(string guid)
        {
            try { using (var k = Registry.LocalMachine.OpenSubKey(Geraete + guid + @"\FxProperties")) { if (k == null) return false; foreach (var n in new[] { 1, 2, 5, 6, 7 }) { string v = k.GetValue("{d04e05a6-594b-4fb6-a80d-01af5eed7d1d}," + n) as string; if (v != null && (v.Equals(Vorher, StringComparison.OrdinalIgnoreCase) || v.Equals(Nachher, StringComparison.OrdinalIgnoreCase))) return true; } } } catch { }
            return false;
        }
        // Stehen die „Audioverbesserungen“ in Windows auf Aus, wird jeder Equalizer übergangen.
        public static bool Uebergangen(string guid)
        {
            try { using (var k = Registry.LocalMachine.OpenSubKey(Geraete + guid + @"\FxProperties")) { object v = k == null ? null : k.GetValue("{1da5d803-d492-4edd-8c23-e0c0ffee7f0e},5"); return v is int && (int)v != 0; } } catch { return false; }
        }

        // ---------- Schreiben: immer nur der neueste Stand, höchstens etwa zehnmal pro Sekunde ----------
        static readonly AutoResetEvent wecker = new AutoResetEvent(false); static volatile string offen; static string zuletzt; static Thread faden;
        public static void Schreiben(string text) { offen = text; if (faden == null) { faden = new Thread(Schreiber) { IsBackground = true, Name = "Schreiber" }; faden.Start(); } wecker.Set(); }
        public static void NochmalSchreiben() { zuletzt = null; wecker.Set(); }
        static void Schreiber()
        {   // Ist die Datei gerade gesperrt, wird es mit wachsendem Abstand erneut versucht
            int fehl = 0; while (true) { wecker.WaitOne(); if (Ausgeben()) { fehl = 0; if (Fehler != "") { Fehler = ""; Geaendert(); } Thread.Sleep(90); } else { fehl++; if (fehl == 6) { Fehler = "ja"; Geaendert(); } Thread.Sleep(Math.Min(5000, 200 * fehl)); wecker.Set(); } }
        }
        static string gemeldet;
        static readonly object schloss = new object();
        public static bool Ausgeben()
        {
            lock (schloss)
            {
                string t = offen; if (t == null || t == zuletzt) return true;
                try
                {
                    if (NurProbe) { Directory.CreateDirectory(Speicher.Ordner); Datei(Path.Combine(Speicher.Ordner, "klangpult.txt"), t); zuletzt = t; return true; }
                    string o = Wert("ConfigPath"); if (!Da || string.IsNullOrEmpty(o) || !Directory.Exists(o)) return true;
                    Einhaengen(o); Datei(Path.Combine(o, "klangpult.txt"), t); zuletzt = t; gemeldet = null; return true;
                }
                catch (Exception e) { if (gemeldet != e.Message) { gemeldet = e.Message; Speicher.Log("Engine schreiben: " + e.Message); } return false; }
            }
        }
        static void Datei(string pfad, string text)
        {
            var b = new UTF8Encoding(false).GetBytes(text);
            for (int i = 0; ; i++) try { using (var f = new FileStream(pfad, FileMode.Create, FileAccess.Write, FileShare.None)) f.Write(b, 0, b.Length); return; } catch (IOException) { if (i >= 40) throw; Thread.Sleep(5); }
        }
        static void Einhaengen(string ordner)
        {
            const string zeile = "Include: klangpult.txt"; string c = Path.Combine(ordner, "config.txt"), alt = File.Exists(c) ? File.ReadAllText(c) : null;
            if (alt != null) foreach (var z in alt.Split('\n')) if (z.Trim() == zeile) return;
            if (alt != null) { string s = Path.Combine(ordner, "config.vor-klangpult.txt"); if (File.Exists(s)) s = Path.Combine(ordner, "config.vor-klangpult-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt"); File.Copy(c, s); }
            if (!File.Exists(Path.Combine(ordner, "klangpult.txt"))) Datei(Path.Combine(ordner, "klangpult.txt"), "# leer\r\n");
            Datei(c, "# Klangpult steuert den Klang. Die vorherige Fassung liegt in config.vor-klangpult.txt\r\n" + zeile + "\r\n"); Speicher.Log("In config.txt eingehängt");
        }

        // ---------- Einrichtung ----------
        public static void Einrichten()
        {
            if (Schritt == "laeuft") return; Nachtraeglich = Da; Schritt = "laeuft"; Geaendert();
            new Thread(() =>
            {
                try
                {
                    if (Da) Starte(Path.Combine(Wert("InstallPath"), "DeviceSelector.exe"), "");
                    else
                    {
                        string p = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "engine", "EqualizerAPO-x64-1.4.2.exe"); if (!File.Exists(p)) throw new FileNotFoundException("Die Installationsdatei fehlt im Ordner „engine“.");
                        using (var s = File.OpenRead(p)) using (var h = SHA256.Create()) if (BitConverter.ToString(h.ComputeHash(s)).Replace("-", "") != Summe) throw new InvalidDataException("Die Installationsdatei wurde verändert. Sie wird deshalb nicht gestartet.");
                        Starte(p, "/S");
                    }
                    Schritt = Da ? "fertig" : "Die Einrichtung wurde nicht abgeschlossen."; Speicher.Log("Einrichtung: " + Schritt); NochmalSchreiben();
                }
                catch (Win32Exception e) { Schritt = e.NativeErrorCode == 1223 ? "Du hast die Windows-Nachfrage abgelehnt. Ohne sie lässt sich der Ton nicht verändern." : e.Message; Speicher.Log("Einrichtung: " + e.Message); }
                catch (Exception e) { Schritt = e.Message; Speicher.Log("Einrichtung: " + e.Message); }
                Geaendert();
            }) { IsBackground = true }.Start();
        }
        static void Starte(string pfad, string arg) { using (var p = Process.Start(new ProcessStartInfo(pfad, arg) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(pfad) })) if (p != null) p.WaitForExit(); }
    }
}
