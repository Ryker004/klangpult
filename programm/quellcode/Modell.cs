// Daten: Profile, Geräte, Werksprofile, Speichern.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace Klangpult
{
    public class Profil
    {
        public string id, name; public double[] regler = new double[10]; public List<Filter> filter = new List<Filter>(); public double pegel; public bool folgt, eigen;
        public double feldX, feldY, weite;   // Klangfeld: warm (-1) bis klar (1), sanft (-1) bis kräftig (1). Bühne: eng (-1) bis weit (1)
        public void Begrenzen()
        {
            if (regler == null || regler.Length != 10) regler = new double[10]; if (filter == null) filter = new List<Filter>(); if (string.IsNullOrWhiteSpace(name)) name = "Ohne Namen";
            for (int i = 0; i < 10; i++) regler[i] = Math.Round(Rechnen.Klemme(regler[i], -12, 12), 1); pegel = Math.Round(Rechnen.Klemme(pegel, -20, 10), 1); feldX = Math.Round(Rechnen.Klemme(feldX, -1, 1), 2); feldY = Math.Round(Rechnen.Klemme(feldY, -1, 1), 2); weite = Math.Round(Rechnen.Klemme(weite, -1, 1), 2); foreach (var f in filter) f.Begrenzen();
        }
        public string Inhalt() { return string.Join(";", regler.Select(v => v.ToString("0.0"))) + "|" + string.Join(";", filter.Select(f => f.typ + f.f + "/" + f.g + "/" + f.q + f.an)) + "|" + pegel + folgt + "|" + feldX + "/" + feldY + "/" + weite; }
        // Das Klangfeld als Filter: links und rechts kippt den ganzen Klang, oben und unten hebt oder senkt Bass und Höhen gemeinsam
        public List<Filter> Feld()
        {
            var l = new List<Filter>(); if (Math.Abs(feldX) >= 0.02) { l.Add(new Filter("LS", 300, Math.Round(-5 * feldX, 2), 0.5)); l.Add(new Filter("HS", 2500, Math.Round(5 * feldX, 2), 0.5)); }
            if (Math.Abs(feldY) >= 0.02) { l.Add(new Filter("LS", 90, Math.Round(7 * feldY, 2), 0.7)); l.Add(new Filter("PK", 800, Math.Round(-2 * feldY, 2), 0.5)); l.Add(new Filter("HS", 9000, Math.Round(4 * feldY, 2), 0.7)); } return l;
        }
    }
    public class Regel { public string programm, name, profil; }   // Läuft dieses Programm im Vordergrund, gilt vorübergehend dieses Profil
    // Ein Tonausgang mit allem, was nur für ihn gilt
    public class Platz
    {
        public string guid, name, chip, art, farbe = ""; public bool an = true; public string profil = "neutral", korrektur = ""; public double balance, rest; public List<Profil> profile = new List<Profil>();
        public List<Regel> regeln = new List<Regel>(); [ScriptIgnore] public string trennung = "";   // "" alles, "stimme" oder "musik". Wird nicht gespeichert, nach einem Neustart hört man immer alles. rest: Pegel des Ausgeblendeten, 0 bis 100
        [ScriptIgnore] public string gast, gastName, gastProgramm, gesperrt; [ScriptIgnore] public DateTime gastWeg;
        public string ersetzt = "";   // Kennung des Nachfolgers, wenn Windows dasselbe Gerät neu angelegt hat. Dieser Eintrag ist dann nur noch Reserve
        [ScriptIgnore] public string Welt { get { return string.IsNullOrEmpty(farbe) ? art : farbe; } }   // eigene Farbe oder die Farbwelt der Geräteart
        public Profil Aktiv { get { return profile.FirstOrDefault(p => p.id == (gast ?? profil)) ?? profile.FirstOrDefault(p => p.id == profil) ?? profile[0]; } }
    }
    // Woran Klangpult einen Tonausgang wiedererkennt, wenn Windows ihm eine neue Kennung gibt. werkname: so hieß er, bevor ihn jemand umbenannt hat
    public class Merkmal { public string guid, name, werkname = "", chip, behaelter = "", form = ""; public bool aus, geraten; }
    public class Daten { public int fassung = 1; public bool tasten = true; public List<Platz> plaetze = new List<Platz>(); public List<Merkmal> bekannt = new List<Merkmal>(); }
    public class Korrektur { public string id, name, quelle; public List<Filter> filter; }

    public static class Werk
    {
        static Profil P(string id, string name, bool folgt, params double[] r) { return new Profil { id = id, name = name, folgt = folgt, regler = r }; }
        //                                                   32    64   125   250   500    1k    2k    4k    8k   16k
        public static List<Profil> Profile(string art)
        {
            if (art == "kopfhoerer") return new List<Profil> {
                P("neutral",  "Neutral",  false,             0,    0,    0,    0,    0,    0,    0,    0,    0,    0),
                P("loudness", "Loudness", true,              7,    6,  3.5,  0.5,   -1,   -1,    0,  1.5,  3.5,    5),
                P("stimme",   "Stimme",   false,            -9,   -6,   -3,   -2,    0,  1.5,  3.5,    3,  0.5,   -2),
                P("bass",     "Bass",     false,             6,  6.5,    4,  0.5, -0.5,    0,    0,    0,    0,  0.5),
                P("klar",     "Klar",     false,            -1,   -1, -0.5, -1.5,   -1,    0,  1.5,  2.5,    2,  3.5),
                P("warm",     "Warm",     false,             2,  2.5,  2.5,  1.5,  0.5,    0,   -1,   -2,   -3,   -3),
                P("film",     "Film",     false,             4,  3.5,  1.5, -0.5,    0,  1.5,  2.5,  1.5,    1,    1),
                P("spiele",   "Schritte hören", false,      -6,   -4,   -2,    0,    1,  1.5,  3.5,    4,    1,    0) };
            // Boxen: im Tiefbass zurückhaltend, damit kleine Membranen nicht überfordert werden
            return new List<Profil> {
                P("neutral",  "Neutral",  false,             0,    0,    0,    0,    0,    0,    0,    0,    0,    0),
                P("loudness", "Loudness", true,              2,    5,    4,    1,    0,    0,    0,    1,    3,  3.5),
                P("stimme",   "Stimme",   false,            -9,   -6,   -3, -2.5, -0.5,  1.5,    3,  2.5,  0.5,   -1),
                P("bass",     "Bass",     false,             1,    5,  4.5,    1, -0.5,    0,    0,    0,    0,    0),
                P("klar",     "Klar",     false,            -1,   -1,   -1,   -2,   -1,    0,  1.5,    2,    2,    2),
                P("warm",     "Warm",     false,             0,  1.5,    2,  1.5,  0.5,    0,   -1,   -2, -2.5,   -3),
                P("film",     "Film",     false,             1,  3.5,    2, -0.5,    0,  1.5,  2.5,  1.5,    1,    1),
                P("nacht",    "Nacht",    false,           -12,   -9,   -5,   -1,    0,    1,    2,  1.5,    0,    0) };
        }
        public static Profil Original(string art, string id) { return Profile(art).FirstOrDefault(p => p.id == id); }
        public static bool Geaendert(string art, Profil p) { if (p.eigen) return false; var o = Original(art, p.id); return o != null && o.Inhalt() != p.Inhalt(); }
        public static string Art(string name) { string n = (name ?? "").ToLowerInvariant(); return n.Contains("kopfh") || n.Contains("headphone") || n.Contains("headset") || n.Contains("earphone") || n.Contains("buds") ? "kopfhoerer" : "lautsprecher"; }
        static List<Korrektur> korrekturen;
        // Je Zeile: Kennung, Name, Quelle der Messung, Filter. Zusammengestellt aus AutoEq
        public static List<Korrektur> Korrekturen
        {
            get
            {
                if (korrekturen != null) return korrekturen; var l = new List<Korrektur>(); string z; Func<string, double> zahl = v => double.Parse(v, System.Globalization.CultureInfo.InvariantCulture);
                using (var s = typeof(Werk).Assembly.GetManifestResourceStream("kopfhoerer.txt")) using (var r = new StreamReader(s, Encoding.UTF8)) while ((z = r.ReadLine()) != null) { var t = z.Split('\t'); if (t.Length == 4) l.Add(new Korrektur { id = t[0], name = t[1], quelle = t[2], filter = t[3].Split(';').Select(x => x.Split(',')).Select(x => new Filter(x[0], zahl(x[1]), zahl(x[2]), zahl(x[3]))).ToList() }); }
                return korrekturen = l;
            }
        }
        public static Korrektur NachName(string name) { name = (name ?? "").Trim(); return name == "" ? null : Korrekturen.FirstOrDefault(k => k.name.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? Finde(name); }
        public static Korrektur Finde(string id) { return string.IsNullOrEmpty(id) ? null : Korrekturen.FirstOrDefault(k => k.id == id); }
    }

    // Leitet aus einer Wunschfarbe alle sieben Töne der Oberfläche ab. Gerechnet in OKLCH, damit Gelb und Blau gleich hell wirken und die Schrift bei jeder Farbe lesbar bleibt
    public static class Farbwelt
    {
        // Reihenfolge wie in der Oberfläche: grund, hell, flaeche, flaeche2, licht, licht2, matt. Je Ton Helligkeit und Anteil der Sättigung
        static readonly double[][] Toene = { new[] { 0.177, 0.238 }, new[] { 0.324, 0.531 }, new[] { 0.254, 0.387 }, new[] { 0.351, 0.547 }, new[] { 0.771, 1.000 }, new[] { 0.917, 0.398 }, new[] { 0.748, 0.360 } }; static readonly Dictionary<string, string[]> fertig = new Dictionary<string, string[]>();
        public static string Gueltig(string f) { f = (f ?? "").Trim().ToLowerInvariant(); return System.Text.RegularExpressions.Regex.IsMatch(f, "^#[0-9a-f]{6}$") ? f : ""; }
        static double Lin(int v) { double x = v / 255.0; return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
        static double[] Rgb(double L, double a, double b) { double l = Math.Pow(L + 0.3963377774 * a + 0.2158037573 * b, 3), m = Math.Pow(L - 0.1055613458 * a - 0.0638541728 * b, 3), s = Math.Pow(L - 0.0894841775 * a - 1.291485548 * b, 3); return new[] { 4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s, -1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s, -0.0041960863 * l - 0.7034186147 * m + 1.707614701 * s }; }
        static string Hex(double L, double C, double h)
        {   // Was der Bildschirm nicht zeigen kann, wird blasser statt falsch
            Func<double, double[]> bei = c => Rgb(L, c * Math.Cos(h), c * Math.Sin(h)); Func<double, bool> geht = c => bei(c).All(v => v > -0.0005 && v < 1.0005); double gut = C; if (!geht(C)) { double u = 0, o = C; for (int i = 0; i < 24; i++) { double m = (u + o) / 2; if (geht(m)) u = m; else o = m; } gut = u; }
            return "#" + string.Concat(bei(gut).Select(v => { v = Rechnen.Klemme(v, 0, 1); return ((int)Math.Round(255 * (v <= 0.0031308 ? 12.92 * v : 1.055 * Math.Pow(v, 1 / 2.4) - 0.055))).ToString("x2"); }));
        }
        public static string[] Fuer(string farbe)
        {
            farbe = Gueltig(farbe); if (farbe == "") return null; string[] w; if (fertig.TryGetValue(farbe, out w)) return w; var c = Enumerable.Range(0, 3).Select(i => Lin(Convert.ToInt32(farbe.Substring(1 + 2 * i, 2), 16))).ToArray(); Func<double, double> dritte = v => Math.Pow(v, 1 / 3.0);
            double l = dritte(0.4122214708 * c[0] + 0.5363325363 * c[1] + 0.0514459929 * c[2]), m = dritte(0.2119034982 * c[0] + 0.6806995451 * c[1] + 0.1073969566 * c[2]), s = dritte(0.0883024619 * c[0] + 0.2817188376 * c[1] + 0.6299787005 * c[2]);
            double L = 0.2104542553 * l + 0.793617785 * m - 0.0040720468 * s, a = 1.9779984951 * l - 2.428592205 * m + 0.4505937099 * s, b = 0.0259040371 * l + 0.7827717662 * m - 0.808675766 * s, C = Math.Sqrt(a * a + b * b), h = Math.Atan2(b, a), hell = Rechnen.Klemme(L, 0.74, 0.86), satt = Math.Min(C, 0.16); if (C < 0.012) C = satt = 0;
            return fertig[farbe] = Toene.Select((t, i) => i == 4 ? Hex(hell, C, h) : Hex(t[0], satt * t[1], h)).ToArray();
        }
    }

    public static class Speicher
    {
        public static readonly JavaScriptSerializer Js = new JavaScriptSerializer { MaxJsonLength = 8000000 };
        public static string Ordner = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "daten"); static readonly object schloss = new object();
        static string Datei { get { return Path.Combine(Ordner, "einstellungen.json"); } }
        public static void Log(string t) { try { lock (schloss) { Directory.CreateDirectory(Ordner); string d = Path.Combine(Ordner, "klangpult.log"); if (File.Exists(d) && new FileInfo(d).Length > 300000) { File.Copy(d, d + ".alt", true); File.Delete(d); } File.AppendAllText(d, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + t + "\r\n", Encoding.UTF8); } } catch { } }
        static Daten Lies(string d)
        {
            var x = Js.Deserialize<Daten>(File.ReadAllText(d, Encoding.UTF8)); if (x == null || x.plaetze == null) throw new InvalidDataException("leer");
            if (x.bekannt == null) x.bekannt = new List<Merkmal>(); x.bekannt.RemoveAll(m => m == null || string.IsNullOrEmpty(m.guid));
            foreach (var p in x.plaetze)
            {
                if (p.ersetzt == null) p.ersetzt = ""; p.farbe = Farbwelt.Gueltig(p.farbe); if (p.regeln == null) p.regeln = new List<Regel>(); p.regeln.RemoveAll(r => r == null || string.IsNullOrEmpty(r.programm)); if (p.profile == null) p.profile = new List<Profil>(); foreach (var f in p.profile) f.Begrenzen(); p.balance = Rechnen.Klemme(p.balance, -100, 100); p.rest = Rechnen.Klemme(p.rest, 0, 100);
                foreach (var w in Werk.Profile(p.art)) if (p.profile.All(q => q.id != w.id)) p.profile.Add(w);   // neue Werksprofile nachreichen
            }
            return x;
        }
        public static Daten Laden()
        {
            foreach (var d in new[] { Datei, Datei + ".sicherung" }) if (File.Exists(d)) try { return Lies(d); } catch (Exception e) { Log("Einstellungen nicht lesbar (" + Path.GetFileName(d) + "): " + e.Message); try { File.Copy(d, d + ".defekt", true); } catch { } }
            return new Daten();
        }
        public static bool Sichern(Daten x)
        {
            try { Directory.CreateDirectory(Ordner); string neu = Datei + ".neu"; File.WriteAllText(neu, Js.Serialize(x), new UTF8Encoding(false)); if (File.Exists(Datei)) File.Replace(neu, Datei, Datei + ".sicherung"); else File.Move(neu, Datei); return true; }
            catch (Exception e) { Log("Speichern: " + e.Message); return false; }
        }
    }
}
