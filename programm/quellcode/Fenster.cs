// Programmstart, Fenster und Symbol neben der Uhr.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Klangpult
{
    public static class Autostart
    {
        const string Ort = @"Software\Microsoft\Windows\CurrentVersion\Run"; static string Befehl { get { return "\"" + Application.ExecutablePath + "\" --still"; } }
        public static bool Lesen() { try { using (var k = Registry.CurrentUser.OpenSubKey(Ort)) return k != null && (k.GetValue("Klangpult") as string) == Befehl; } catch { return false; } }
        public static void Setzen(bool an) { using (var k = Registry.CurrentUser.CreateSubKey(Ort)) { if (an) k.SetValue("Klangpult", Befehl); else k.DeleteValue("Klangpult", false); } }
    }

    // Farbwelt je Geräteart, passend zur Oberfläche
    public static class Farben
    {
        static Color Ton(string welt, int i, Color sonst) { var f = Farbwelt.Fuer(welt); return f == null ? sonst : ColorTranslator.FromHtml(f[i]); }   // welt ist eine eigene Farbe oder die Geräteart
        public static Color Grund(string art) { return Ton(art, 0, art == "kopfhoerer" ? Color.FromArgb(0x07, 0x11, 0x24) : Color.FromArgb(0x04, 0x14, 0x0f)); }
        public static Color Flaeche(string art) { return Ton(art, 2, art == "kopfhoerer" ? Color.FromArgb(0x0f, 0x20, 0x42) : Color.FromArgb(0x0b, 0x2c, 0x21)); }
        public static Color Licht(string art) { return Ton(art, 4, art == "kopfhoerer" ? Color.FromArgb(0x6a, 0xae, 0xff) : Color.FromArgb(0x4f, 0xdc, 0x9c)); }
    }

    // Kurze Einblendung am unteren Bildrand, wenn ein Profil per Taste oder automatisch wechselt. Nimmt weder Klicks noch Tasten an
    class Einblendung : Form
    {
        static Einblendung offen; readonly string oben, unten, art; readonly double[] kurve; readonly float s; readonly System.Windows.Forms.Timer uhr = new System.Windows.Forms.Timer { Interval = 30 }; int zeit;
        public static void Zeige(string oben, string unten, string art, double[] kurve) { if (offen != null && !offen.IsDisposed) offen.Close(); offen = new Einblendung(oben, unten, art, kurve); offen.Show(); }
        Einblendung(string oben, string unten, string art, double[] kurve)
        {
            this.oben = oben; this.unten = unten; this.art = art; this.kurve = kurve; using (var g = CreateGraphics()) s = g.DpiX / 96f; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; BackColor = Farben.Flaeche(art); DoubleBuffered = true; Opacity = 0; Size = new Size((int)(330 * s), (int)(74 * s));
            var f = Screen.PrimaryScreen.WorkingArea; Location = new Point(f.Left + (f.Width - Width) / 2, f.Bottom - Height - (int)(48 * s)); using (var p = Rund(new RectangleF(0, 0, Width, Height), 16 * s)) Region = new Region(p);
            uhr.Tick += (a, b) => { zeit += 30; Opacity = zeit < 150 ? 0.97 * zeit / 150 : zeit < 1700 ? 0.97 : Math.Max(0, 0.97 * (1 - (zeit - 1700) / 260.0)); if (zeit > 1960) Close(); }; uhr.Start();
        }
        protected override void Dispose(bool d) { if (d) uhr.Dispose(); base.Dispose(d); }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x80 | 0x20 | 0x8000000 | 0x80000 | 0x8; return c; } }   // kein Fokus, durchklickbar, immer vorn
        static GraphicsPath Rund(RectangleF r, float k) { var p = new GraphicsPath(); k *= 2; p.AddArc(r.X, r.Y, k, k, 180, 90); p.AddArc(r.Right - k, r.Y, k, k, 270, 90); p.AddArc(r.Right - k, r.Bottom - k, k, k, 0, 90); p.AddArc(r.X, r.Bottom - k, k, k, 90, 90); p.CloseFigure(); return p; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit; var licht = Farben.Licht(art);
            using (var b = new LinearGradientBrush(ClientRectangle, Farben.Flaeche(art), Farben.Grund(art), 90f)) g.FillRectangle(b, ClientRectangle);
            using (var f1 = new Font("Segoe UI Semibold", 13f)) using (var f2 = new Font("Segoe UI", 9f)) using (var hell = new SolidBrush(Color.FromArgb(0xee, 0xf4, 0xff))) using (var matt = new SolidBrush(Color.FromArgb(190, 0xc8, 0xd8, 0xee))) using (var sf = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            { g.DrawString(oben, f1, hell, new RectangleF(20 * s, 12 * s, 200 * s, 28 * s), sf); g.DrawString(unten, f2, matt, new RectangleF(21 * s, 40 * s, 200 * s, 20 * s), sf); }
            if (kurve != null && kurve.Length > 1) { var p = kurve.Select((v, i) => new PointF(Width - 100 * s + i * 78 * s / (kurve.Length - 1), Height / 2f - (float)Math.Max(-12, Math.Min(12, v)) * 1.7f * s)).ToArray(); using (var w = new Pen(Color.FromArgb(60, licht), 6 * s) { LineJoin = LineJoin.Round }) g.DrawLines(w, p); using (var w = new Pen(licht, 2 * s) { LineJoin = LineJoin.Round }) g.DrawLines(w, p); }
        }
    }

    // Empfängt Aufrufe aus anderen Fäden und die Tastenkürzel
    class Bruecke : Control
    {
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint taste); [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
        public Action<int> Taste = delegate { };
        // Strg+Alt mit Bild auf, Bild ab, Ende und Pos1. Buchstaben scheiden aus, Strg+Alt ist auf deutschen Tastaturen dasselbe wie Alt Gr
        public bool Tasten(bool an) { bool gut = true; uint[] t = { 0x21, 0x22, 0x23, 0x24 }; for (int i = 0; i < t.Length; i++) { UnregisterHotKey(Handle, i + 1); if (an) gut &= RegisterHotKey(Handle, i + 1, 0x4003, t[i]); } return gut; }
        protected override void WndProc(ref Message m) { if (m.Msg == 0x312) Taste(m.WParam.ToInt32()); base.WndProc(ref m); }
    }

    public class HauptFenster : Form
    {
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int w, int g);
        readonly WebView2 web = new WebView2(); bool bereit;
        public HauptFenster()
        {
            Text = "Klangpult"; Icon = Programm.Symbol; BackColor = Farben.Grund(Pult.Platz(Pult.Ansicht) == null ? "kopfhoerer" : Pult.Platz(Pult.Ansicht).Welt); AutoScaleMode = AutoScaleMode.Dpi; float dpi; using (var g = CreateGraphics()) dpi = g.DpiX / 96f;
            try { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Accessibility")) if (k != null) dpi *= Math.Max(100, Math.Min(225, Convert.ToInt32(k.GetValue("TextScaleFactor", 100)))) / 100f; } catch { }
            var f = Screen.PrimaryScreen.WorkingArea; Size = new Size(Math.Min((int)(1240 * dpi), f.Width - 40), Math.Min((int)(860 * dpi), f.Height - 40)); MinimumSize = new Size((int)(920 * dpi), (int)(680 * dpi)); StartPosition = FormStartPosition.CenterScreen;
            if (Programm.Abseits) { StartPosition = FormStartPosition.Manual; Location = new Point(-6000, 0); ShowInTaskbar = false; }
            web.Dock = DockStyle.Fill; web.DefaultBackgroundColor = BackColor; Controls.Add(web); Load += Laden;
        }
        protected override bool ShowWithoutActivation { get { return Programm.Abseits; } }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); int an = 1; DwmSetWindowAttribute(Handle, 20, ref an, 4); Titel(); }
        string titelArt; void Titel() { var p = Pult.Platz(Pult.Ansicht); string art = p == null ? "kopfhoerer" : p.Welt; if (art == titelArt || !IsHandleCreated) return; titelArt = art; var c = Farben.Grund(art); int f = c.R | c.G << 8 | c.B << 16; DwmSetWindowAttribute(Handle, 35, ref f, 4); }
        async void Laden(object s, EventArgs e)
        {
            try
            {
                var u = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Speicher.Ordner, "fenster"), null); await web.EnsureCoreWebView2Async(u); var c = web.CoreWebView2;
                c.Settings.AreDefaultContextMenusEnabled = false; c.Settings.IsStatusBarEnabled = false; c.Settings.AreDevToolsEnabled = false; c.Settings.IsPasswordAutosaveEnabled = false; c.Settings.IsGeneralAutofillEnabled = false;
                c.NewWindowRequested += (a, b) => { b.Handled = true; }; bool geladen = false; c.NavigationStarting += (a, b) => { if (geladen) b.Cancel = true; geladen = true; };
                c.WebMessageReceived += (a, b) => { try { Empfang(Speicher.Js.Deserialize<Dictionary<string, object>>(b.WebMessageAsJson)); } catch (Exception x) { Speicher.Log("Befehl: " + x); } };
                c.ProcessFailed += (a, b) => { if (b.ProcessFailedKind != CoreWebView2ProcessFailedKind.BrowserProcessExited && b.ProcessFailedKind != CoreWebView2ProcessFailedKind.RenderProcessExited) { Speicher.Log("Anzeige erholt sich: " + b.ProcessFailedKind); return; } Speicher.Log("Anzeige abgestürzt: " + b.ProcessFailedKind); BeginInvoke(new Action(Close)); };
                c.NavigateToString(Programm.Seite());
            }
            catch (Exception x) { Speicher.Log("Fenster: " + x); MessageBox.Show("Das Fenster konnte nicht geladen werden:\n" + x.Message, "Klangpult"); Close(); }
        }
        void Empfang(Dictionary<string, object> m)
        {
            if ((string)m["a"] == "programme") { Programm.Programme(); return; }
            if ((string)m["a"] == "bereit") { bereit = true; Schicken(Pult.Modelle()); Pult.Lauschen(true); Schicken(Pult.Zustand()); return; }
            string h = Pult.Befehl(m); Schicken(Pult.Zustand()); if (h != null) Schicken(Speicher.Js.Serialize(new { art = "hinweis", text = h }));
        }
        public void Schicken(string json) { Titel(); if (bereit && !IsDisposed && web.CoreWebView2 != null) web.CoreWebView2.PostWebMessageAsJson(json); }
        public bool Sichtbar { get { return bereit && Visible && WindowState != FormWindowState.Minimized; } }
    }

    class DunkleFarben : ProfessionalColorTable
    {
        readonly Color g, h, l; public DunkleFarben(string art) { g = Farben.Grund(art); h = Farben.Flaeche(art); l = ControlPaint.Light(h, 0.15f); }
        public override Color ToolStripDropDownBackground { get { return g; } } public override Color ImageMarginGradientBegin { get { return g; } } public override Color ImageMarginGradientMiddle { get { return g; } } public override Color ImageMarginGradientEnd { get { return g; } }
        public override Color MenuItemSelected { get { return h; } } public override Color MenuItemBorder { get { return h; } } public override Color MenuBorder { get { return l; } } public override Color SeparatorDark { get { return l; } } public override Color SeparatorLight { get { return g; } }
        public override Color CheckBackground { get { return h; } } public override Color CheckSelectedBackground { get { return l; } } public override Color CheckPressedBackground { get { return l; } } public override Color ButtonSelectedBorder { get { return h; } }
        public override Color MenuItemSelectedGradientBegin { get { return h; } } public override Color MenuItemSelectedGradientEnd { get { return h; } } public override Color MenuItemPressedGradientBegin { get { return h; } } public override Color MenuItemPressedGradientEnd { get { return h; } }
    }

    public static class Programm
    {
        public static Icon Symbol; public static bool Abseits; static string uiDatei; static HauptFenster fenster; static NotifyIcon leiste; static Bruecke bruecke; static Anzeige anzeige; static bool fertig; static int takt;
        static string Rohr { get { return (Abseits ? "Klangpult-Probe-" : "Klangpult-") + Environment.UserName; } }
        public static string Seite() { if (uiDatei != null) return Gefaerbt(File.ReadAllText(uiDatei, Encoding.UTF8)); using (var s = typeof(Programm).Assembly.GetManifestResourceStream("ui.html")) using (var r = new StreamReader(s, Encoding.UTF8)) return Gefaerbt(r.ReadToEnd()); }
        // Das Fenster öffnet gleich in der richtigen Farbe, statt erst blau aufzuleuchten
        static string Gefaerbt(string seite) { var p = Pult.Platz(Pult.Ansicht); if (p == null) return seite; var f = Farbwelt.Fuer(p.farbe); return seite.Replace("<body data-geraet=\"kopfhoerer\">", "<body data-geraet=\"" + p.art + "\"" + (f == null ? "" : " style=\"" + string.Concat("grund hell flaeche flaeche2 licht licht2 matt".Split(' ').Select((n, i) => "--" + n + ":" + f[i] + ";")) + "\"") + ">"); }
        static string Nach(string[] a, string n) { int i = Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }

        // Feste Kennung für die Taskleiste. Ohne sie richtet sich Windows nach der Verknüpfung, über die gestartet wurde, und zeigt neben dem angehefteten Symbol ein zweites
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SetCurrentProcessExplicitAppUserModelID(string id);

        [STAThread]
        public static void Main(string[] args)
        {
            try { SetCurrentProcessExplicitAppUserModelID(Application.ExecutablePath); } catch { }
            uiDatei = Nach(args, "--ui"); Abseits = args.Contains("--abseits"); string d = Nach(args, "--daten"); if (d != null) Speicher.Ordner = Path.GetFullPath(d); Engine.NurProbe = Abseits || args.Contains("--probe"); bool neu; int ge = Array.IndexOf(args, "--geraete"); if (ge >= 0 && ge + 1 < args.Length) { Geraeteliste(args[ge + 1]); return; }
            int ei = Array.IndexOf(args, "--einrichten"); if (ei >= 0 && ei + 1 < args.Length) try { args[ei + 1] = File.ReadAllText(args[ei + 1], Encoding.UTF8); } catch (Exception e) { Speicher.Log("Einrichten: " + e.Message); return; }   // schon hier lesen, damit eine laufende Fassung nur den Inhalt braucht
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Speicher.Log("Absturz: " + e.ExceptionObject);
            using (var m = new Mutex(true, Abseits ? "Local\\Klangpult-Probe" : "Local\\Klangpult", out neu))
            {
                if (!neu) { if (!args.Contains("--still")) Rufen(args); return; }
                Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); Application.ThreadException += (s, e) => Speicher.Log("Fehler: " + e.Exception);
                try { Symbol = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { Symbol = SystemIcons.Application; }
                bruecke = new Bruecke(); bruecke.CreateControl(); var griff = bruecke.Handle; Pult.AutostartLesen = Autostart.Lesen; if (Engine.NurProbe) Pult.AutostartSetzen = an => Speicher.Log("Probe, Autostart nicht geändert: " + an); else Pult.AutostartSetzen = Autostart.Setzen; Pult.Neu = Zeichnen; Pult.Melden = t => { if (fenster != null && !fenster.IsDisposed) fenster.Schicken(Speicher.Js.Serialize(new { art = "hinweis", text = t })); }; Engine.Geaendert = () => Im(Zeichnen); Trenner.Geaendert = () => Im(() => { Pult.Ausgeben(); Zeichnen(); }); Pult.Aufgeraeumt = Aufgeraeumt;
                if (Engine.NurProbe) { Pult.Windows.Umbenennen = (g, n) => { Speicher.Log("Probe, nicht umbenannt: " + g + " in " + n); return true; }; Pult.Windows.Abschalten = g => { Speicher.Log("Probe, nicht ausgeschaltet: " + g); return true; }; Pult.Windows.Lautstaerke = (g, w) => true; }
                bruecke.Taste = Taste; Pult.TastenGeaendert = () => { if (!Abseits && !bruecke.Tasten(Pult.D.tasten)) Pult.Melden("Ein Tastenkürzel ist schon von einem anderen Programm belegt."); };
                Speicher.Log("Start" + (Abseits ? " (Probe)" : "")); Pult.Start(); Pult.Lauschen(true); Pult.Ausgeben(); if (!Abseits) { Leiste(); if (!bruecke.Tasten(Pult.D.tasten)) Speicher.Log("Tastenkürzel teilweise belegt"); }
                anzeige = new Anzeige(w => Im(() => { if (fenster != null && fenster.Sichtbar) fenster.Schicken("{\"art\":\"ton\",\"w\":[" + string.Join(",", w.Select(v => ((int)Math.Round(v)).ToString())) + "]}"); }));
                var uhr = new System.Windows.Forms.Timer { Interval = 250 }; uhr.Tick += (s, e) => { try { Takt(); } catch (Exception x) { Speicher.Log("Takt: " + x.Message); } }; uhr.Start();
                var rampe = new System.Windows.Forms.Timer { Interval = 100 }; rampe.Tick += (s, e) => { if (Pult.Steigt) Pult.Ausgeben(); }; rampe.Start();
                new Thread(Lauscher) { IsBackground = true }.Start(); SystemEvents.SessionEnded += (s, e) => Schluss();
                SystemEvents.PowerModeChanged += (s, e) => { if (e.Mode == PowerModes.Resume) Engine.NochmalSchreiben(); };
                bool nurBefehl = Ausfuehren(args); if (!args.Contains("--still") && !nurBefehl) Zeigen(); Application.Run(); Schluss();
            }
        }
        // Eine laufende Tonaufnahme kann den Ruhezustand verhindern, deshalb pausiert die Anzeige nach drei Minuten ohne Eingabe
        [StructLayout(LayoutKind.Sequential)] struct Eingabe { public uint groesse, zeit; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref Eingabe e);
        static uint Ruhe() { var e = new Eingabe { groesse = 8 }; return GetLastInputInfo(ref e) ? unchecked((uint)Environment.TickCount - e.zeit) : 0; }
        static void Takt()
        {
            takt++; { bool offen = fenster != null && !fenster.IsDisposed && fenster.Sichtbar; if (offen != Pult.FensterOffen) { Pult.FensterOffen = offen; Pult.Ausgeben(); } } bool neu = Pult.Lauschen(false);
            if (takt % 4 == 0 && !Abseits) { var w = Pult.Vordergrund(Vorn()); if (w != null) { neu = true; if (w == Pult.Jetzt && w.an) Einblenden(w, w.gast == null ? "Wieder wie vorher" : "Automatisch für " + w.gastName); } } if (takt % 6 == 0 && Engine.Schritt != "laeuft") neu |= Pult.Abgleich(); if (takt % 12 == 0 && fenster != null && fenster.Sichtbar && Engine.Schritt != "laeuft") neu |= Verbindung(); Pult.Berichten(); Pult.Sichern(false); if (takt % 4 == 0) Trenner.Takt();
            bool s = fenster != null && !fenster.IsDisposed && fenster.Sichtbar; anzeige.Ziel(Pult.Ansicht, s && (Abseits || Ruhe() < 180000) && Pult.Ausgaenge.Any(a => a.guid == Pult.Ansicht && a.da)); if (neu && s) Zeichnen();
        }
        static string verbunden = ""; static bool Verbindung() { string v = Engine.Da + string.Join(",", Pult.Ausgaenge.Select(a => Engine.Aktiv(a.guid) + "" + Engine.Uebergangen(a.guid))); bool n = v != verbunden; verbunden = v; if (n) Engine.NochmalSchreiben(); return n; }
        static void Zeichnen() { if (fenster != null && !fenster.IsDisposed) fenster.Schicken(Pult.Zustand()); }
        static void Im(Action a) { try { bruecke.BeginInvoke(a); } catch { } }
        static void Zeigen()
        {
            if (fenster == null || fenster.IsDisposed) { var s = Pult.Jetzt; if (s != null) Pult.Ansicht = s.guid; fenster = new HauptFenster(); fenster.FormClosed += (a, b) => { Pult.Vergleich = false; Pult.ProbeAus(); Pult.Ausgeben(); fenster = null; if (Abseits) Beenden(); }; }
            fenster.Show(); if (Abseits) return; if (fenster.WindowState == FormWindowState.Minimized) fenster.WindowState = FormWindowState.Normal; fenster.Activate();
        }
        static void Leiste()
        {
            var menue = new ContextMenuStrip { ForeColor = Color.FromArgb(0xe8, 0xf0, 0xf6), Font = new Font("Segoe UI", 9.5f) };
            menue.Opening += (s, e) =>
            {
                e.Cancel = false; menue.Items.Clear(); var j = Pult.Jetzt; menue.Renderer = new ToolStripProfessionalRenderer(new DunkleFarben(j == null ? "kopfhoerer" : j.Welt)) { RoundedEdges = false };
                foreach (var a in Pult.Ausgaenge.Where(x => x.da).OrderByDescending(x => x.standard))
                {
                    var p = Pult.Platz(a.guid); string id = a.guid; ToolStripItemCollection wohin = menue.Items;
                    if (p != j) { var u = new ToolStripMenuItem(a.name) { ForeColor = menue.ForeColor }; u.DropDown.Renderer = menue.Renderer; u.DropDown.ForeColor = menue.ForeColor; menue.Items.Add(new ToolStripSeparator()); menue.Items.Add(u); wohin = u.DropDownItems; wohin.Add(new ToolStripMenuItem("Ton hier ausgeben", null, (q, r) => { Ton.AlsStandard(id); Pult.Abgleich(); Zeichnen(); }) { ForeColor = menue.ForeColor }); wohin.Add(new ToolStripSeparator()); }
                    else wohin.Add(new ToolStripMenuItem(a.name) { Enabled = false });
                    foreach (var x in p.profile) { string pid = x.id; wohin.Add(new ToolStripMenuItem(x.name.Replace("&", "&&"), null, (q, r) => Pult.Waehle(id, pid)) { Checked = p.an && p.Aktiv.id == pid, ForeColor = menue.ForeColor }); }
                    wohin.Add(new ToolStripSeparator()); wohin.Add(new ToolStripMenuItem("Equalizer aus", null, (q, r) => Pult.Schalte(id, !p.an)) { Checked = !p.an, ForeColor = menue.ForeColor });
                    if (p == j && Trenner.Da) { wohin.Add(new ToolStripSeparator()); foreach (var x in new[] { "", "stimme", "musik" }) { string art = x; wohin.Add(new ToolStripMenuItem(x == "" ? "Alles hören" : x == "stimme" ? "Nur Stimme" : "Nur Instrumente", null, (q, r) => Pult.Trenne(id, art)) { Checked = p.trennung == x, ForeColor = menue.ForeColor }); } }
                }
                menue.Items.Add(new ToolStripSeparator()); menue.Items.Add(new ToolStripMenuItem("Klangpult öffnen", null, (q, r) => Zeigen()) { ForeColor = menue.ForeColor }); menue.Items.Add(new ToolStripMenuItem("Beenden", null, (q, r) => Beenden()) { ForeColor = menue.ForeColor });
            };
            leiste = new NotifyIcon { Icon = Symbol, Text = "Klangpult", ContextMenuStrip = menue, Visible = true }; leiste.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) Zeigen(); };
            leiste.BalloonTipClicked += (s, e) => { Zeigen(); if (Pult.Ausgaenge.Any(a => a.guid == zeigeGeraet)) { Pult.Ansicht = zeigeGeraet; Zeichnen(); } };
        }
        static string zeigeGeraet = "";
        static void Aufgeraeumt(string text, string guid)
        {
            Speicher.Log("Meldung: " + text); if (leiste == null) return; zeigeGeraet = guid; if (text.Length > 250) text = text.Substring(0, 249) + "…"; leiste.ShowBalloonTip(15000, "Klangpult hat Tonausgänge wiedererkannt", text, ToolTipIcon.None);
        }
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow(); [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        static uint vornPid; static string vornName = "";
        // Nur der Name des Programms im Vordergrund, dafür muss kein fremder Prozess geöffnet werden
        static string Vorn() { uint pid; GetWindowThreadProcessId(GetForegroundWindow(), out pid); if (pid == 0) return ""; if (pid != vornPid) { vornPid = pid; try { using (var p = Process.GetProcessById((int)pid)) vornName = p.ProcessName; } catch { vornName = ""; } } return vornName; }
        static void Einblenden(Platz p, string unten) { try { var x = p.Aktiv; Einblendung.Zeige(p.an ? x.name : "Equalizer aus", unten ?? p.name, p.Welt, p.an ? Pult.Bild(p, x) : null); } catch (Exception e) { Speicher.Log("Einblendung: " + e.Message); } }
        static void Taste(int id)
        {
            var p = Pult.Jetzt; if (p == null) return;
            if (id == 4) { string h = Pult.Trenne(p.guid, p.trennung == "" ? "stimme" : p.trennung == "stimme" ? "musik" : ""); try { Einblendung.Zeige(h ?? Pult.TrennName(p), h == null ? p.name : "", p.Welt, null); } catch (Exception e) { Speicher.Log("Einblendung: " + e.Message); } return; }
            if (id == 3) Pult.Schalte(p.guid, !p.an); else { int i = p.profile.IndexOf(p.Aktiv), n = p.profile.Count; Pult.Waehle(p.guid, p.profile[(i + (id == 1 ? n - 1 : 1)) % n].id); } Einblenden(Pult.Platz(p.guid), null);
        }
        // Offene Programme für die Automatik, dazu bekannte Spiele und Player als Vorschlag
        static readonly Dictionary<string, string> bekannt = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { { "cs2", "Counter-Strike 2" }, { "VALORANT-Win64-Shipping", "VALORANT" }, { "Overwatch", "Overwatch" }, { "Spotify", "Spotify" }, { "vlc", "VLC" }, { "Discord", "Discord" } };
        public static void Programme()
        {
            new Thread(() =>
            {
                var l = new SortedDictionary<string, string>(StringComparer.CurrentCultureIgnoreCase); string[] weg = { "Klangpult", "explorer", "TextInputHost", "ApplicationFrameHost", "SystemSettings", "ShellExperienceHost" };
                foreach (var p in Process.GetProcesses()) using (p) try { if (p.MainWindowHandle == IntPtr.Zero || p.MainWindowTitle == "" || weg.Contains(p.ProcessName) || l.ContainsKey(p.ProcessName)) continue; string n; if (!bekannt.TryGetValue(p.ProcessName, out n)) { n = p.ProcessName; try { string b = p.MainModule.FileVersionInfo.FileDescription; if (!string.IsNullOrWhiteSpace(b)) n = b.Trim(); } catch { } } l[p.ProcessName] = n; } catch { }
                string j = Speicher.Js.Serialize(new { art = "programme", offen = l.Select(x => new { programm = x.Key, name = x.Value }).ToArray(), vorschlag = bekannt.Where(x => !l.ContainsKey(x.Key)).Select(x => new { programm = x.Key, name = x.Value }).ToArray() }); Im(() => { if (fenster != null && !fenster.IsDisposed) fenster.Schicken(j); });
            }) { IsBackground = true }.Start();
        }
        static void Beenden() { Schluss(); Application.Exit(); }
        static void Schluss() { if (fertig) return; fertig = true; Pult.Vergleich = false; Pult.ProbeAus(); Pult.Sichern(true); Pult.TrennungAus(); for (int i = 0; i < 40 && Pult.Steigt; i++) { Engine.Ausgeben(); Thread.Sleep(100); Pult.Ausgeben(); } for (int i = 0; i < 5 && !Engine.Ausgeben(); i++) Thread.Sleep(100); Trenner.Ende(); anzeige.Ende(); if (leiste != null) leiste.Visible = false; Speicher.Log("Ende"); }

        // ---------- Befehlszeile: Klangpult.exe --profil Bass [--geraet Kopfhörer] | --nur stimme|instrumente|alles | --aus | --an | --beenden ----------
        static bool Ausfuehren(string[] a)
        {
            if (a.Contains("--beenden")) { Im(Beenden); return true; }
            string wunsch = Nach(a, "--einrichten"); if (wunsch != null) { var b = Pult.Uebernehmen(wunsch); foreach (var z in b) Speicher.Log("Einrichten: " + z); try { File.WriteAllLines(Path.Combine(Speicher.Ordner, "einrichtung.txt"), b.ToArray(), Encoding.UTF8); } catch (Exception e) { Speicher.Log("Einrichten: " + e.Message); } return true; }
            if (a.Contains("--engine")) { if (Engine.NurProbe) Speicher.Log("Probe, Engine nicht gestartet"); else Engine.Einrichten(); return true; }
            string nur = Nach(a, "--nur"); if (nur != null) { if (Pult.Jetzt != null) Pult.Trenne(Pult.Jetzt.guid, nur == "instrumente" ? "musik" : nur); return true; }
            string g = Nach(a, "--geraet"), p = Nach(a, "--profil"); if (p == null && !a.Contains("--an") && !a.Contains("--aus")) return false;
            var w = g == null ? Pult.Jetzt : Pult.D.plaetze.Where(x => x.ersetzt == "" && x.name.Equals(g, StringComparison.CurrentCultureIgnoreCase)).OrderByDescending(x => Pult.Ausgaenge.Any(q => q.guid == x.guid && q.da)).FirstOrDefault(); if (w == null) return true; if (p != null) Pult.Waehle(w.guid, p); else Pult.Schalte(w.guid, a.Contains("--an")); return true;
        }
        // Alle Tonausgänge als Datei, damit sie sich vor der Einrichtung zuordnen lassen. Ändert nichts
        static void Geraeteliste(string ziel)
        {
            var l = Ton.Alle().Where(x => x.status == 1 || x.status == 2 || x.status == 8).OrderByDescending(x => x.standard).ThenBy(x => x.status).Select(x => new { id = x.guid, name = x.name, anschluss = x.chip, zustand = x.status == 1 ? "bereit" : x.status == 2 ? "in Windows ausgeschaltet" : "nicht eingesteckt", hierLaeuftDerTon = x.standard, vermutlich = Werk.Art(x.name), freigeschaltet = Engine.Aktiv(x.guid), verbesserungenAus = Engine.Uebergangen(x.guid) }).ToArray();
            File.WriteAllText(ziel, Speicher.Js.Serialize(new { engine = Engine.Da, ausgaenge = l }), new UTF8Encoding(false));
        }
        static void Rufen(string[] a) { try { using (var c = new NamedPipeClientStream(".", Rohr, PipeDirection.Out)) { c.Connect(1500); var b = Encoding.UTF8.GetBytes(Speicher.Js.Serialize(a)); c.Write(b, 0, b.Length); } } catch (Exception e) { Speicher.Log("Aufruf: " + e.Message); } }
        static void Lauscher()
        {
            while (true) try { using (var s = new NamedPipeServerStream(Rohr, PipeDirection.In, 1)) { s.WaitForConnection(); using (var r = new StreamReader(s, Encoding.UTF8)) { var a = Speicher.Js.Deserialize<string[]>(r.ReadToEnd()) ?? new string[0]; Im(() => { if (!Ausfuehren(a)) Zeigen(); }); } } } catch (Exception e) { Speicher.Log("Lauscher: " + e.Message); Thread.Sleep(1000); }
        }
    }
}
