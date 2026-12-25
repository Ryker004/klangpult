// Der Kern: hält Geräte und Profile zusammen, rechnet Kurven und Pegel, beantwortet die Oberfläche. Läuft nur im Fenster-Faden.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Klangpult
{
    public static class Pult
    {
        public static Daten D; public static List<Ausgang> Ausgaenge = new List<Ausgang>(); public static string Ansicht = ""; public static bool Vergleich;
        public static Action Neu = delegate { }; public static Func<bool> AutostartLesen = () => false; public static Action<bool> AutostartSetzen = delegate { };
        static readonly Dictionary<string, double> faktor = new Dictionary<string, double>(), prozent = new Dictionary<string, double>(); static readonly Dictionary<string, Stack<string>> frueher = new Dictionary<string, Stack<string>>(), spaeter = new Dictionary<string, Stack<string>>(); public static Action<string> Melden = delegate { };
        static bool ungesichert; static int fehlversuche; static string listenfehler; static DateTime geaendertUm;
        class AusgangVergleich : IEqualityComparer<Ausgang> { public bool Equals(Ausgang a, Ausgang b) { return a.guid == b.guid && a.name == b.name && a.standard == b.standard && a.rate == b.rate && a.da == b.da; } public int GetHashCode(Ausgang a) { return a.guid.GetHashCode(); } }

        public static void Start() { D = Speicher.Laden(); Abgleich(); Ansicht = StandardGuid(); Ausgeben(); }
        static string StandardGuid() { var s = Ausgaenge.FirstOrDefault(a => a.standard) ?? Ausgaenge.FirstOrDefault(a => a.da) ?? Ausgaenge.FirstOrDefault(); return s == null ? "" : s.guid; }
        public static Platz Platz(string guid) { return D.plaetze.FirstOrDefault(p => p.guid == guid); }
        public static Platz Jetzt { get { return Platz(StandardGuid()); } }
        static Ausgang Von(Platz p) { return Ausgaenge.FirstOrDefault(a => a.guid == p.guid); }
        static double Rate(Platz p) { var a = Von(p); return a == null || a.rate < 8000 ? 48000 : a.rate; }

        // Gleicht die gespeicherten Geräte mit Windows ab. Schläft der Monitor, verschwindet sein Tonausgang aus Windows.
        // Bekannte Geräte bleiben deshalb als „nicht verbunden“ in der Liste.
        public static bool Abgleich()
        {
            List<Ausgang> alle; try { alle = Windows.Alle(); } catch (Exception e) { if (listenfehler != e.Message) { listenfehler = e.Message; Speicher.Log("Geräteliste: " + e.Message); } return false; } listenfehler = null;
            Wiedererkennen(alle); var neu = alle.Where(a => a.status == 1).ToList();
            foreach (var q in D.plaetze.Where(q => q.ersetzt == "" && alle.All(n => n.guid != q.guid)).ToList()) { int s = Windows.Status(q.guid); var m = Bekannt(q.guid); if (s != 4 && s != 8 || m != null && m.aus) continue; Fern(neu, q); }
            foreach (var q in D.plaetze.Where(q => q.ersetzt == "" && alle.Any(n => n.guid == q.guid && n.status == 8)).ToList()) Fern(neu, q);
            neu = neu.OrderBy(a => { int i = D.plaetze.FindIndex(q => q.guid == a.guid); return i < 0 ? 999 : i; }).ToList();
            if (neu.SequenceEqual(Ausgaenge, new AusgangVergleich())) return false; Ausgaenge = neu; bool frisch = false;
            foreach (var a in neu)
            {
                var p = Platz(a.guid);
                if (p == null) { p = Frisch(a); D.plaetze.Add(p); }
                if (p.name != a.name || p.chip != a.chip) frisch = true; p.name = a.name; p.chip = a.chip;
            }
            if (Platz(Ansicht) == null || neu.All(a => a.guid != Ansicht)) Ansicht = StandardGuid(); if (frisch) Merke(); Ausgeben(); return true;
        }
        static Platz Frisch(Ausgang a) { string art = Werk.Art(a.name); return new Platz { guid = a.guid, name = a.name, chip = a.chip, art = art, profile = Werk.Profile(art) }; }
        static void Fern(List<Ausgang> l, Platz q) { var vorher = Ausgaenge.FirstOrDefault(a => a.guid == q.guid); l.Add(new Ausgang { guid = q.guid, name = q.name, chip = q.chip, da = false, rate = vorher == null ? 48000 : vorher.rate }); }

        // ---------- Wiedererkennen: Ein Treiberupdate legt Tonausgänge unter neuer Kennung an, mit altem Namen, ohne Profile und wieder eingeschaltet ----------
        public class Zugriff { public Func<List<Ausgang>> Alle = Ton.Alle, Verzeichnis = Ton.Verzeichnis; public Func<string, int> Status = Ton.Status; public Func<string, Ausgang> Nachlesen = Ton.Nachlesen; public Func<string, string, bool> Umbenennen = Ton.Umbenennen; public Func<string, double, bool> Lautstaerke = Ton.SetzeLautstaerke; public Func<string, bool> Abschalten = Ton.Abschalten, Freigeschaltet = g => !Engine.Da || Engine.Aktiv(g); public Func<DateTime> Uhr = () => DateTime.UtcNow; }
        public static Zugriff Windows = new Zugriff(); public static Action<string, string> Aufgeraeumt = delegate { };
        const int Geduld = 20;                                        // so viele Sekunden darf Windows brauchen, bis ein neuer Ausgang vollständig beschrieben und der alte abgemeldet ist
        class Neuling { public DateTime um; public string name; public Fund fund; }
        class Fund { public string guid, name; public bool profile, benannt, aus, nameOffen, ausOffen; }
        static List<Ausgang> beimStart; static readonly Dictionary<string, Neuling> neulinge = new Dictionary<string, Neuling>(); static readonly List<Fund> funde = new List<Fund>(); static DateTime letzterFund;
        static Merkmal Bekannt(string guid) { return D.bekannt.FirstOrDefault(m => m.guid == guid); }
        static Merkmal Notiz(Ausgang a, string werkname) { return Notiz(a, werkname, false); }
        static Merkmal Notiz(Ausgang a, string werkname, bool geraten) { return new Merkmal { geraten = geraten, guid = a.guid, name = a.name, werkname = werkname, chip = a.chip, behaelter = a.behaelter, form = a.form, aus = a.aus }; }
        static bool Echt(string behaelter) { return !string.IsNullOrEmpty(behaelter) && behaelter != "-"; }
        static bool Heisst(Merkmal m, string name) { return m.name == name || m.werkname == name; }
        // Frisch heißt: vor den Augen von Klangpult entstanden. Alles andere kann schon jemand umbenannt oder benutzt haben
        static bool IstFrisch(string guid) { return beimStart.All(x => x.guid != guid); }
        // Wie hieß ein Gerät, bevor es umbenannt wurde? Windows behält alte Einträge desselben Geräts. Eindeutig oder gar nicht
        static string Werkname(Ausgang a)
        {
            var andere = beimStart.Where(x => x.form == a.form && x.name != "" && x.name != a.name).ToList(); var l = andere.Where(x => Echt(a.behaelter) && x.behaelter == a.behaelter).Select(x => x.name).Distinct().ToList();
            if (l.Count == 0 && !a.form.StartsWith("9/")) l = andere.Where(x => x.chip == a.chip).Select(x => x.name).Distinct().ToList(); return l.Count == 1 ? l[0] : "";   // 9 sind Bildschirme, da gehört der Name zum Monitor und nicht zum Anschluss
        }

        static void Wiedererkennen(List<Ausgang> alle)
        {
            if (beimStart == null) beimStart = Windows.Verzeichnis();
            if (D.bekannt.Count == 0) foreach (var q in D.plaetze.Where(q => q.ersetzt == ""))
            {   // Erster Lauf mit dieser Fassung: Bekannt ist, was schon Profile hat. Der Rest durchläuft die normale Prüfung
                var a = alle.FirstOrDefault(x => x.guid == q.guid) ?? Windows.Nachlesen(q.guid); if (a != null) { D.bekannt.Add(Notiz(a, Werkname(a), true)); D.fassung = 2; Merke(); }
            }
            foreach (var a in alle)
            {
                var m = Bekannt(a.guid); if (m == null || a.name == "") continue; bool aus = a.status == 1 ? false : a.status == 2 || m.aus; string b = a.behaelter == "" ? m.behaelter : a.behaelter;
                if (m.name == a.name && m.chip == a.chip && m.aus == aus && m.behaelter == b && m.form == a.form) continue;
                // Heißt er jetzt so, wie der geratene Werksname lautet, war das in Wahrheit der eigene Name von früher
                if (m.geraten && m.name != a.name && m.werkname == a.name) { m.werkname = m.name; m.geraten = false; } m.name = a.name; m.chip = a.chip; m.aus = aus; m.behaelter = b; m.form = a.form; Merke();
            }
            foreach (var g in neulinge.Keys.Where(g => alle.All(x => x.guid != g)).ToList()) neulinge.Remove(g);
            foreach (var a in alle.Where(x => Bekannt(x.guid) == null).ToList())
            {
                Neuling n; if (!neulinge.TryGetValue(a.guid, out n)) neulinge[a.guid] = n = new Neuling { um = Windows.Uhr(), name = a.name, fund = new Fund { guid = a.guid } }; if (n.name == "") n.name = a.name;
                bool reif = (Windows.Uhr() - n.um).TotalSeconds >= Geduld; if (!reif && (a.name == "" || a.behaelter == "")) continue;
                // Ein unsicherer Fund wartet die Geduld ab, vielleicht meldet sich der alte Ausgang gerade erst ab
                bool sicher; var alt = Vorgaenger(a, n.name, alle, out sicher); if (!reif && !(alt != null && sicher)) continue;
                if (alt != null) { if (!Erben(alt, a, n, alle, sicher, reif)) continue; }
                else { bool frisch = IstFrisch(a.guid); D.bekannt.Add(Notiz(a, frisch ? n.name : Werkname(a), !frisch)); D.fassung = 2; var p = Platz(a.guid); if (p != null) p.ersetzt = ""; }
                neulinge.Remove(a.guid); Merke();
            }
        }

        // Sucht den Ausgang, der dieser neue früher war. Sicher ist das nur, wenn der alte verschwunden ist und die Gerätekennung stimmt,
        // oder wenn beide keine haben und es nach Chip und Bauart nur diesen einen gibt. Unsicher werden nur Profile kopiert.
        static Merkmal Vorgaenger(Ausgang a, string ankunft, List<Ausgang> alle, out bool sicher)
        {
            sicher = true; var weg = D.bekannt.Where(m => alle.All(x => x.guid != m.guid)).ToList(); var neue = alle.Where(x => Bekannt(x.guid) == null).ToList();
            Func<Merkmal, bool> gleich = m => Echt(a.behaelter) ? m.behaelter == a.behaelter && m.form == a.form : a.behaelter == "-" && m.behaelter == "-" && m.chip == a.chip && m.form == a.form;
            var k = weg.Where(gleich).ToList(); var n = neue.Where(x => gleich(Notiz(x, ""))).ToList();
            // Mehrere Ausgänge am selben Gerät, etwa Spiel und Chat bei einem Headset: Nur der Name entscheidet, sonst bleibt es offen
            if (D.bekannt.Count(gleich) > 1 || n.Count > 1) { k = k.Where(m => Heisst(m, ankunft)).ToList(); n = n.Where(x => x.name == a.name).ToList(); if (k.Count == 0) return null; sicher = n.Count == 1 && k.Select(m => m.name + m.aus).Distinct().Count() == 1; return k.Last(); }
            if (k.Count == 1 && n.Count == 1) return k[0];
            // Nur ähnlich: gleicher Chip, gleiche Bauart, gleicher Name. Der alte darf auch bloß „nicht eingesteckt“ sein
            sicher = false; return D.bekannt.LastOrDefault(m => m.chip == a.chip && m.form == a.form && (Heisst(m, ankunft) || gleich(m) && Echt(a.behaelter)) && alle.All(x => x.guid != m.guid || x.status == 8));
        }

        // Gibt false zurück, wenn es später noch einmal versucht werden soll
        static bool Erben(Merkmal alt, Ausgang a, Neuling n, List<Ausgang> alle, bool sicher, bool reif)
        {
            var f = n.fund; bool frisch = IstFrisch(a.guid); string werkname = n.name == alt.name || !frisch && n.name != alt.werkname ? alt.werkname : n.name;
            if (sicher)
            {
                var w = Windows.Nachlesen(alt.guid); string name = w == null || w.name == "" ? alt.name : w.name; bool aus = w == null ? alt.aus : w.aus;
                // Hat jemand den neuen Ausgang schon selbst umbenannt, während Klangpult nicht lief, bleibt sein Name
                if (name != a.name && name != alt.werkname && (frisch || alt.werkname == a.name))
                {
                    if (Windows.Umbenennen(a.guid, name)) { Speicher.Log("Name wiederhergestellt: " + a.name + " heißt wieder " + name); a.name = name; f.benannt = true; }
                    else if (!reif) return false; else { Speicher.Log("Name nicht wiederhergestellt: " + a.name + ", früher " + name); f.nameOffen = true; }
                }
                // Nie den einzigen Ausgang abschalten und nie einen, den jemand inzwischen benutzt
                if (aus && a.status == 1 && (frisch || !a.standard) && alle.Any(x => x.status == 1 && x.guid != a.guid))
                {
                    if (Windows.Abschalten(a.guid)) { Speicher.Log("Wieder ausgeschaltet: " + a.name); a.status = 2; a.aus = true; a.standard = false; f.aus = true; }
                    else if (!reif) return false; else { Speicher.Log("Nicht wieder ausgeschaltet: " + a.name); f.ausOffen = true; }
                }
            }
            var q = Platz(alt.guid); var da = Platz(a.guid);
            if (q != null && (da == null || da.ersetzt != "" || Unberuehrt(da)))
            {
                var k = Speicher.Js.Deserialize<Platz>(Speicher.Js.Serialize(q)); k.guid = a.guid; k.name = a.name; k.chip = a.chip; k.ersetzt = ""; frueher.Remove(a.guid); spaeter.Remove(a.guid);
                if (da != null) D.plaetze.Remove(da); D.plaetze.Insert(D.plaetze.IndexOf(q) + 1, k); Speicher.Log("Neue Kennung, Profile kopiert: " + a.name); f.profile = true;
                // Der alte Eintrag bleibt als Reserve liegen, ältere Reserven desselben Geräts fallen weg
                if (sicher) { q.ersetzt = a.guid; D.plaetze.RemoveAll(x => x != q && x.ersetzt == alt.guid && alle.All(y => y.guid != x.guid)); if (Ansicht == alt.guid) Ansicht = a.guid; }
            }
            else if (da != null) da.ersetzt = "";
            if (sicher) D.bekannt.Remove(alt); D.bekannt.Add(Notiz(a, werkname, werkname == alt.werkname && alt.geraten)); f.name = a.name;
            if (f.profile || f.benannt || f.aus || f.nameOffen || f.ausOffen) { funde.Add(f); letzterFund = Windows.Uhr(); } return true;
        }
        static bool Unberuehrt(Platz p) { var n = Frisch(new Ausgang { guid = p.guid, name = p.name, chip = p.chip }); return Speicher.Js.Serialize(n) == Speicher.Js.Serialize(p); }

        // Meldet gesammelt, was wiederhergestellt wurde, sobald einige Sekunden Ruhe ist. Abgeschaltetes, an dem nichts zu tun war, bleibt unerwähnt
        public static void Berichten()
        {
            if (funde.Count == 0 || (Windows.Uhr() - letzterFund).TotalSeconds < 8) return; var l = funde.ToList(); funde.Clear(); Func<IEnumerable<Fund>, List<string>> namen = x => x.Select(f => "„" + f.name + "“").Distinct().ToList();
            var s = new List<string>(); var wach = l.Where(f => Ausgaenge.Any(a => a.guid == f.guid && a.da)).ToList(); var zu = wach.Where(f => !Windows.Freigeschaltet(f.guid)).ToList();
            Action<IEnumerable<Fund>, string, string, string> satz = (x, eins, viele, ende) => { var n = namen(x); if (n.Count > 0) s.Add(string.Join(" und ", n) + (n.Count == 1 ? eins : viele) + ende); };
            satz(wach.Where(f => f.benannt && f.profile), " hat", " haben", " Name und Profile zurück."); satz(wach.Where(f => !f.benannt && f.profile), " hat", " haben", " die Profile zurück."); satz(wach.Where(f => f.benannt && !f.profile), " hat", " haben", " den Namen zurück."); satz(l.Where(f => f.aus), " ist", " sind", " wieder ausgeschaltet.");
            satz(wach.Where(f => f.nameOffen), " ließ", " ließen", " sich nicht umbenennen."); satz(l.Where(f => f.ausOffen), " ließ", " ließen", " sich nicht ausschalten."); if (zu.Count > 0) s.Add("Damit der Equalizer bei " + string.Join(" und ", namen(zu)) + " wirkt, hier klicken und „Freischalten“ wählen.");
            if (s.Count > 0) Aufgeraeumt(string.Join(" ", s), zu.Count > 0 ? zu[0].guid : wach.Count > 0 ? wach[0].guid : "");
        }

        // ---------- Rechnen ----------
        static double Faktor(Platz p) { double f; return p.Aktiv.folgt && faktor.TryGetValue(p.guid, out f) ? f : 1; }
        static List<Filter> Kette(Platz p, Profil x, double mal)
        {
            var l = Rechnen.AusReglern(x.regler.Select(v => v * mal).ToArray(), Rate(p));
            foreach (var f in x.filter.Concat(x.Feld())) l.Add(mal == 1 || !f.HatPegel ? f : new Filter(f.typ, f.f, Math.Round(f.g * mal, 2), f.q) { an = f.an }); return l;
        }
        static List<Filter> Ausgleich(Platz p) { var k = Werk.Finde(p.korrektur); return k == null ? new List<Filter>() : k.filter; }
        // Bühne: weiter oder enger über Mitte und Seite. Beim Kopfhörer heißt enger, dass jedes Ohr wie bei Boxen leise und etwas später auch die andere Seite hört
        static string Raum(Platz p, double w, out double spitze)
        {
            spitze = 0; if (Math.Abs(w) < 0.03) return ""; Func<double, string> z = v => v.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture);
            if (w > 0 || p.art != "kopfhoerer") { double s = w > 0 ? 1 + 0.7 * w : 1 + 0.9 * w, a = (1 + s) / 2, b = (1 - s) / 2; if (w > 0) spitze = 20 * Math.Log10(s); return "Copy: L=" + z(a) + "*L+" + z(b) + "*R R=" + z(b) + "*L+" + z(a) + "*R\r\n"; }
            // Nur der Unterschied zwischen links und rechts wandert, tiefe Töne mehr, hohe kaum. Was beide gleich spielen (Gesang, Dialoge), bleibt dadurch unverändert. Der Tiefpass verzögert um 0,3 ms, so viel später käme der Ton von einer Box am anderen Ohr an
            double k = -0.36 * w; spitze = 20 * Math.Log10(1 + 0.56 * k); return "Copy: QUER=" + z(-k) + "*L+" + z(k) + "*R\r\nChannel: QUER\r\nFilter: ON LPQ Fc 1000 Hz Q 0.500\r\nChannel: L R\r\nCopy: L=L+QUER R=R+-1*QUER\r\nChannel: ALL\r\n";
        }
        // Klangfinder: zwei Fassungen im Wechsel, beide gleich laut, damit nicht einfach die lautere gewinnt. Gespeichert wird dabei nichts
        static Profil probe; const double ProbeLaut = -12; static bool ProbeHier(Platz p) { return probe != null && FensterOffen && p.guid == Ansicht; }   // im verkleinerten Fenster ruht die Probe
        // Wird es irgendwo lauter (Aus, anderes Profil, Rückgängig), steigt der Pegel mit 9 dB pro Sekunde statt schlagartig. Leiser geht sofort.
        public static bool Steigt; static readonly Dictionary<string, double> ist = new Dictionary<string, double>(); static readonly Dictionary<string, DateTime> wann = new Dictionary<string, DateTime>();
        static double Sanft(string guid, double soll)
        {
            double v; DateTime w, jetzt = DateTime.UtcNow; if (!ist.TryGetValue(guid, out v)) v = soll; if (!wann.TryGetValue(guid, out w)) w = jetzt;
            v = Math.Min(soll, v + 9 * Rechnen.Klemme((jetzt - w).TotalSeconds, 0, 0.12)); if (soll - v < 0.02) v = soll; else Steigt = true; ist[guid] = v; wann[guid] = jetzt; return v - soll;
        }

        public static string Text()
        {
            Steigt = false; var s = new StringBuilder("# Von Klangpult geschrieben. Änderungen in dieser Datei werden überschrieben.\r\n");
            foreach (var p in D.plaetze)
            {
                if (p.profile.Count == 0 || p.ersetzt != "") continue; double rate = Rate(p), rand; bool prob = ProbeHier(p); var x = prob ? probe : p.Aktiv; bool schief = Math.Abs(p.balance) >= 1; string titel = "\r\n# " + p.name.Replace(":", " ") + ", ", ort = "\r\nDevice: " + p.guid + "\r\n" + (Trennt(p) ? "Channel: L R\r\nVSTPlugin: Library " + Trenner.Modul + "\r\nChannel: ALL\r\n" : "");
                if (!p.an && !prob) { double rest = Sanft(p.guid, 0); if (rest == 0 && !schief && !Trennt(p)) continue; s.Append(titel + "Equalizer aus" + ort + Rechnen.Pegel(rest) + "\r\n"); }
                else
                {
                    var aus = Ausgleich(p); string raum = Raum(p, x.weite, out rand); var kette = aus.Concat(Kette(p, x, prob ? 1 : Faktor(p))).ToList(); double vor = x.pegel - rand - Rechnen.Spitze(aus.Concat(Kette(p, x, 1)).ToList(), rate); if (prob) vor = Math.Min(vor, ProbeLaut - Rechnen.Laut(Rechnen.Kurve(kette, rate, Rechnen.Raster))); double laut = vor + Rechnen.Laut(Rechnen.Kurve(kette, rate, Rechnen.Raster)), ziel = Vergleich && p.guid == Ansicht ? Math.Min(0, laut) : laut, sanft = Sanft(p.guid, ziel);
                    // „Ohne Equalizer“: gleich laut wie mit, damit nicht einfach das Lautere gewinnt
                    s.Append(titel + "Profil " + x.name.Replace(":", " ") + ort); if (Vergleich && p.guid == Ansicht) s.Append(Rechnen.Pegel(ziel + sanft) + "\r\n");
                    else { s.Append(Rechnen.Pegel(vor + sanft) + "\r\n"); foreach (var f in kette) if (Rechnen.Nutzbar(f, rate)) s.Append(Rechnen.AlsText(f) + "\r\n"); s.Append(raum); }
                }
                if (schief) s.Append("Channel: " + (p.balance > 0 ? "L" : "R") + "\r\n" + Rechnen.Pegel(Math.Max(-60, 20 * Math.Log10(Math.Max(1e-3, 1 - Math.Abs(p.balance) / 100)))) + "\r\nChannel: ALL\r\n");
            }
            return s.ToString();
        }
        // ---------- Nur Stimme, nur Instrumente ----------
        // Das Modul steht ganz vorn in der Kette, damit es immer den unveränderten Ton bekommt. Es läuft nur dort, wo gerade Ton ausgegeben wird
        static bool Trennt(Platz p) { return p.trennung != "" && Trenner.Bereit && p.guid == StandardGuid(); }
        static double RestPegel(double r) { return r < 0.5 ? 0 : Math.Pow(10, (-40 + 0.4 * r) / 20); }
        static void Trennen() { var j = Jetzt; if (j == null || j.trennung == "") { Trenner.Soll(false, 1, 1); return; } double r = RestPegel(j.rest); Trenner.Soll(true, j.trennung == "stimme" ? 1 : r, j.trennung == "stimme" ? r : 1); }
        public static string TrennName(Platz p) { return p.trennung == "stimme" ? "Nur Stimme" : p.trennung == "musik" ? "Nur Instrumente" : "Alles hören"; }
        // Liefert einen Hinweis, wenn es nicht geht
        public static string Trenne(string guid, string art)
        {
            var p = Platz(guid); if (p == null) return null; if (art != "stimme" && art != "musik") art = ""; if (art != "" && !Trenner.Da) return "Der Klangtrenner fehlt im Ordner von Klangpult."; if (art != "" && !Windows.Freigeschaltet(guid)) return "Dafür muss „" + p.name + "“ erst freigeschaltet sein.";
            if (art != "") Trenner.NeuerVersuch(); p.trennung = art; Ausgeben(); Neu(); return null;
        }
        public static void TrennungAus() { foreach (var p in D.plaetze) p.trennung = ""; Ausgeben(); }

        public static void Ausgeben() { try { Trennen(); Engine.Schreiben(Text()); } catch (Exception e) { Speicher.Log("Rechnen: " + e); } }

        static double[] Rund(double[] a) { return a.Select(v => Math.Round(v, 2)).ToArray(); }
        static readonly double[] Klein = Enumerable.Range(0, 25).Select(i => 25 * Math.Pow(640, i / 24.0)).ToArray();
        public static string Zustand()
        {
            var z = new Dictionary<string, object>(); z["art"] = "zustand"; bool da = Engine.Da; z["engine"] = new { da = da, schritt = Engine.Schritt, nach = Engine.Nachtraeglich, fehler = Engine.Fehler != "", probe = Engine.NurProbe };
            z["geraete"] = Ausgaenge.Select(a => { var p = Platz(a.guid); return new { id = a.guid, name = a.name, chip = a.chip, standard = a.standard, da = a.da, farbe = p.art, an = p.an, verbunden = da && Engine.Aktiv(a.guid), uebergangen = da && Engine.Uebergangen(a.guid) }; }).ToArray();
            z["ansicht"] = Ansicht; { var fg = Platz(Ansicht); z["farben"] = fg == null ? null : Farbwelt.Fuer(fg.farbe); } z["autostart"] = AutostartLesen(); z["tasten"] = D.tasten; z["probe"] = probe != null; z["mitte"] = Rechnen.Mitte; var g = Platz(Ansicht); if (g == null) return Speicher.Js.Serialize(z);
            double rate = Rate(g); var x = g.Aktiv; var voll = Rechnen.Kurve(Kette(g, x, 1), rate, Rechnen.Raster); var aus = Rechnen.Kurve(Ausgleich(g), rate, Rechnen.Raster); double f = Faktor(g), pr;
            z["geraet"] = new { id = g.guid, name = g.name, art = g.art, farbe = g.farbe, an = g.an, balance = g.balance, regeln = g.regeln, gast = g.gast == null ? null : g.gastName, windows = prozent.TryGetValue(g.guid, out pr) && Ausgaenge.Any(a => a.guid == g.guid && a.da) ? Math.Round(pr) : -1, korrektur = g.korrektur, zurueck = frueher.ContainsKey(g.guid) && frueher[g.guid].Count > 0, vor = spaeter.ContainsKey(g.guid) && spaeter[g.guid].Count > 0 };
            z["trennung"] = new { da = Trenner.Da, art = g.trennung, rest = g.rest, bereit = Trenner.Bereit, fliesst = Trenner.Fliesst, verzug = Trenner.Verzug, fehler = Trenner.Fehler };
            z["profile"] = g.profile.Select(p => new { id = p.id, name = p.name, eigen = p.eigen, geaendert = Werk.Geaendert(g.art, p), bild = Rund(Rechnen.Kurve(Kette(g, p, 1), rate, Klein)) }).ToArray();
            z["profil"] = new { id = x.id, name = x.name, eigen = x.eigen, regler = x.regler, filter = x.filter, pegel = x.pegel, folgt = x.folgt, x = x.feldX, y = x.feldY, weite = x.weite, faktor = f, laut = prozent.TryGetValue(g.guid, out pr) ? Math.Round(pr) : -1, geaendert = Werk.Geaendert(g.art, x) };
            z["kurve"] = Rund(voll); z["freiBeiReglern"] = Rund(Rechnen.Kurve(x.filter.Concat(x.Feld()), rate, Rechnen.Mitte)); z["wirkt"] = f < 0.995 ? Rund(Rechnen.Kurve(Kette(g, x, f), rate, Rechnen.Raster)) : null; z["ausgleich"] = g.korrektur == "" ? null : Rund(aus); double rand; Raum(g, x.weite, out rand); z["schutz"] = Math.Round(rand + Rechnen.Spitze(Ausgleich(g).Concat(Kette(g, x, 1)).ToList(), rate), 1);
            return Speicher.Js.Serialize(z);
        }
        public static string Modelle() { return Speicher.Js.Serialize(new { art = "modelle", modelle = Werk.Korrekturen.Select(k => new { id = k.id, name = k.name, quelle = k.quelle }).ToArray() }); }

        // ---------- Lautstärke verfolgen, damit Loudness bei leiser Musik stärker wirkt ----------
        public static bool FensterOffen;
        public static bool Lauschen(bool immer)
        {
            bool neu = false, sicht = false;
            foreach (var a in Ausgaenge.Where(q => q.da))
            {
                var p = Platz(a.guid); if (p == null || !immer && !(p.an && p.Aktiv.folgt) && !(FensterOffen && a.guid == Ansicht)) continue; double v, db; if (!Ton.Lautstaerke(a.guid, out v, out db)) continue;
                double f = Math.Round((0.25 + 0.75 * Rechnen.Klemme(-db / 24, 0, 1)) * 20) / 20, alt, altp; if (!faktor.TryGetValue(a.guid, out alt) || Math.Abs(alt - f) > 0.001) { faktor[a.guid] = f; if (p.Aktiv.folgt) neu = true; }
                if (!prozent.TryGetValue(a.guid, out altp) || Math.Abs(altp - v) > 0.4) { prozent[a.guid] = v; if (a.guid == Ansicht) sicht = true; }
            }
            if (neu) Ausgeben(); return neu || sicht;
        }

        // ---------- Sichern und Rückgängig ----------
        static void Merke() { ungesichert = true; geaendertUm = DateTime.UtcNow; }
        public static void Sichern(bool sofort) { if (ungesichert && (sofort || (DateTime.UtcNow - geaendertUm).TotalMilliseconds > 800)) { if (Speicher.Sichern(D)) { ungesichert = false; fehlversuche = 0; } else { geaendertUm = DateTime.UtcNow.AddSeconds(1); if (++fehlversuche == 4) Melden("Deine Änderungen lassen sich gerade nicht speichern. Klangpult versucht es weiter."); } } }
        static void Schnappschuss(Platz p)
        {
            spaeter.Remove(p.guid); Stack<string> s; if (!frueher.TryGetValue(p.guid, out s)) frueher[p.guid] = s = new Stack<string>(); string j = Speicher.Js.Serialize(p); if (s.Count > 0 && s.Peek() == j) return; s.Push(j);
            if (s.Count > 80) { var l = s.Take(60).Reverse().ToArray(); s.Clear(); foreach (var e in l) s.Push(e); }
        }

        // An und Aus gehören nicht zum Verlauf, sonst schaltet Rückgängig unerwartet den Equalizer um
        static Platz Hole(Dictionary<string, Stack<string>> von, Dictionary<string, Stack<string>> nach, Platz g)
        {
            Stack<string> s, z; if (!von.TryGetValue(g.guid, out s)) return null; string jetzt = Speicher.Js.Serialize(g);
            while (s.Count > 0)
            {
                var alt = Speicher.Js.Deserialize<Platz>(s.Pop()); alt.an = g.an; alt.guid = g.guid; alt.name = g.name; alt.chip = g.chip; alt.ersetzt = g.ersetzt; alt.farbe = g.farbe; alt.art = g.art; alt.regeln = g.regeln; alt.trennung = g.trennung; alt.gast = g.gast; alt.gastName = g.gastName; alt.gastProgramm = g.gastProgramm; alt.gastWeg = g.gastWeg; alt.gesperrt = g.gesperrt; if (Speicher.Js.Serialize(alt) == jetzt) continue;
                if (!nach.TryGetValue(g.guid, out z)) nach[g.guid] = z = new Stack<string>(); z.Push(jetzt); D.plaetze[D.plaetze.IndexOf(g)] = alt; return alt;
            }
            return null;
        }

        // ---------- Befehle ----------
        static double Zahl(Dictionary<string, object> m, string k, double sonst) { object v; if (!m.TryGetValue(k, out v) || v == null) return sonst; try { return Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture); } catch { return sonst; } }
        static string Wort(Dictionary<string, object> m, string k) { object v; return m.TryGetValue(k, out v) && v != null ? v.ToString() : ""; }
        static bool Ja(Dictionary<string, object> m, string k) { object v; return m.TryGetValue(k, out v) && v is bool && (bool)v; }
        static string Kennung() { return "e" + Guid.NewGuid().ToString("N").Substring(0, 10); }
        static string Eindeutig(Platz p, string name, string ohne) { name = (name ?? "").Trim(); if (name.Length == 0) name = "Mein Klang"; if (name.Length > 40) name = name.Substring(0, 40); string n = name; for (int i = 2; p.profile.Any(q => q.id != ohne && q.name.Equals(n, StringComparison.CurrentCultureIgnoreCase)); i++) n = name + " " + i; return n; }
        static Profil Kopie(Profil x) { return Speicher.Js.Deserialize<Profil>(Speicher.Js.Serialize(x)); }

        // Liefert einen Hinweistext für die Oberfläche oder null
        public static string Befehl(Dictionary<string, object> m)
        {
            string a = Wort(m, "a"), hinweis = null; var g = Platz(Ansicht);
            switch (a)
            {
                case "ansicht": if (Ausgaenge.Any(x => x.guid == Wort(m, "id"))) { Ansicht = Wort(m, "id"); Vergleich = false; probe = null; Lauschen(true); } Ausgeben(); return null;
                case "ausgabe": if (!Ton.AlsStandard(Wort(m, "id"))) hinweis = "Windows hat den Wechsel nicht angenommen."; Abgleich(); return hinweis;
                case "autostart": AutostartSetzen(Ja(m, "wert")); return null;
                case "einrichten": Engine.Einrichten(); return null;
                case "tasten": D.tasten = Ja(m, "wert"); Merke(); TastenGeaendert(); return null;
            }
            if (g == null) return null; var p = g.Aktiv; int i = (int)Zahl(m, "i", -1);
            switch (a)
            {
                case "merken": Schnappschuss(g); return null;
                case "trennung": return Trenne(g.guid, Wort(m, "wert"));
                case "farbe": g.farbe = Farbwelt.Gueltig(Wort(m, "wert")); break;
                case "art": Umstellen(g, Wort(m, "wert")); break;
                case "rest": g.rest = Math.Round(Rechnen.Klemme(Zahl(m, "w", 0), 0, 100)); break;
                case "vergleich": Vergleich = Ja(m, "wert"); Ausgeben(); return null;
                case "an": g.an = Ja(m, "wert"); break;
                case "profil": if (g.profile.Any(q => q.id == Wort(m, "id"))) { g.profil = Wort(m, "id"); Selbst(g); } Lauschen(true); break;
                case "feld": p.feldX = Zahl(m, "x", 0); p.feldY = Zahl(m, "y", 0); break;
                case "weite": p.weite = Zahl(m, "w", 0); break;
                case "lautstaerke": { double w = Rechnen.Klemme(Zahl(m, "w", 50), 0, 100); if (Windows.Lautstaerke(g.guid, w)) prozent[g.guid] = w; Lauschen(true); return null; }
                case "regelNeu": { string pr = Wort(m, "programm"); if (pr == "" || g.regeln.Count >= 40 || g.regeln.Any(r => r.programm.Equals(pr, StringComparison.OrdinalIgnoreCase))) return null; g.regeln.Add(new Regel { programm = pr, name = Wort(m, "name") == "" ? pr : Wort(m, "name"), profil = g.profile.Any(q => q.id == Wort(m, "profil")) ? Wort(m, "profil") : g.profil }); g.gesperrt = null; } break;
                case "regel": { var r = g.regeln.FirstOrDefault(q => q.programm == Wort(m, "programm")); if (r == null || g.profile.All(q => q.id != Wort(m, "profil"))) return null; r.profil = Wort(m, "profil"); if (g.gesperrt == r.programm) g.gesperrt = null; if (g.gast != null && g.gastProgramm == r.programm) g.gast = r.profil; Lauschen(true); } break;
                case "regelWeg": g.regeln.RemoveAll(q => q.programm == Wort(m, "programm")); if (g.gastProgramm == Wort(m, "programm")) { g.gast = g.gastName = g.gastProgramm = null; Lauschen(true); } break;
                case "probe": probe = new Profil { id = "probe", name = "Klangfinder", regler = Liste(m, "regler") }; probe.Begrenzen(); Ausgeben(); return null;
                case "probeEnde": probe = null; Ausgeben(); return null;
                case "probeFertig": { probe = null; Schnappschuss(g); var n = new Profil { id = Kennung(), eigen = true, name = Eindeutig(g, Wort(m, "name"), null), regler = Liste(m, "regler") }; g.profile.Add(n); g.profil = n.id; g.an = true; Selbst(g); hinweis = "„" + n.name + "“ ist gespeichert und eingeschaltet."; } break;
                case "regler": if (i >= 0 && i < 10) p.regler[i] = Zahl(m, "w", 0); break;
                case "pegel": p.pegel = Zahl(m, "w", 0); break;
                case "folgt": Schnappschuss(g); p.folgt = Ja(m, "wert"); Lauschen(true); break;
                case "balance": g.balance = Math.Round(Rechnen.Klemme(Zahl(m, "w", 0), -100, 100)); break;
                case "korrektur": Schnappschuss(g); g.korrektur = Werk.Finde(Wort(m, "id")) == null ? "" : Wort(m, "id"); break;
                case "vergessen": if (Ausgaenge.Any(x => x.guid == g.guid && x.da)) return null; D.plaetze.RemoveAll(x => x == g || x.ersetzt == g.guid); D.bekannt.RemoveAll(x => x.guid == g.guid && Windows.Status(x.guid) != 8); frueher.Remove(g.guid); Ausgaenge = Ausgaenge.Where(x => x.guid != g.guid).ToList(); Ansicht = StandardGuid(); Merke(); Ausgeben(); return "„" + g.name + "“ ist aus der Liste entfernt.";
                case "filterNeu": if (p.filter.Count >= 40) return "Mehr als 40 Punkte sind nicht vorgesehen."; Schnappschuss(g); p.filter.Add(new Filter("PK", Zahl(m, "f", 1000), Zahl(m, "g", 0), 1.4)); break;
                case "filter":
                    {
                        if (i < 0 || i >= p.filter.Count) return null; var f = p.filter[i];
                        if (m.ContainsKey("typ")) { string t = Wort(m, "typ"); if (t == "NO" && f.q < 4) f.q = 8; else if (t != "PK" && t != "NO" && f.typ != t) f.q = 0.707; f.typ = t; }
                        f.f = Zahl(m, "f", f.f); f.g = Zahl(m, "g", f.g); f.q = Zahl(m, "q", f.q); if (m.ContainsKey("an")) f.an = Ja(m, "an");
                    }
                    break;
                case "filterWeg": if (i < 0 || i >= p.filter.Count) return null; Schnappschuss(g); p.filter.RemoveAt(i); break;
                case "neu": { Schnappschuss(g); var n = Kopie(p); n.id = Kennung(); n.eigen = true; n.name = Eindeutig(g, Wort(m, "name"), null); g.profile.Add(n); g.profil = n.id; Selbst(g); } break;
                case "umbenennen": if (!p.eigen) return null; Schnappschuss(g); p.name = Eindeutig(g, Wort(m, "name"), p.id); break;
                case "loeschen": if (!p.eigen) return null; Schnappschuss(g); { int w = g.profile.IndexOf(p); g.profile.Remove(p); if (g.profil == p.id) g.profil = g.profile[Math.Max(0, w - 1)].id; if (g.gast == p.id) g.gast = g.gastName = null; Lauschen(true); hinweis = "„" + p.name + "“ ist gelöscht. Mit Rückgängig holst du es zurück."; } break;   // Regeln bleiben stehen, damit sie nach Rückgängig wieder gelten
                case "werk": { var o = Werk.Original(g.art, p.id); if (o == null) return null; Schnappschuss(g); g.profile[g.profile.IndexOf(p)] = o; } break;
                case "uebertragen": { var z = Platz(Wort(m, "ziel")); if (z == null || z == g) return null; Schnappschuss(z); var n = Kopie(p); n.id = Kennung(); n.eigen = true; n.name = Eindeutig(z, p.name, null); if (z.art != g.art) n.weite = 0; z.profile.Add(n); hinweis = "„" + n.name + "“ liegt jetzt auch bei " + z.name + "."; } break;
                case "einfuegen":
                    {
                        int weg; var l = Rechnen.Lesen(Wort(m, "text"), out weg); if (l.Count == 0) return "Darin stehen keine Filter. Erwartet werden Zeilen wie „Filter 1: ON PK Fc 1000 Hz Gain 3 dB Q 1.4“.";
                        Schnappschuss(g); var n = new Profil { id = Kennung(), eigen = true, name = Eindeutig(g, Wort(m, "name") == "" ? "Eingefügt" : Wort(m, "name"), null), filter = l }; g.profile.Add(n); g.profil = n.id; Selbst(g); hinweis = l.Count + " Filter übernommen." + (weg > 0 ? " " + weg + (weg == 1 ? " Zeile" : " Zeilen") + " ausgelassen, weil Klangpult sie nicht kennt oder das Limit von 40 Filtern erreicht ist. Der Klang kann vom Original abweichen." : "");
                    }
                    break;
                case "kopieren": { var s = new StringBuilder(); double rate = Rate(g); var k = Kette(g, p, 1); s.AppendLine(Rechnen.Pegel(p.pegel - Rechnen.Spitze(k, rate))); foreach (var f in k) if (Rechnen.Nutzbar(f, rate)) s.AppendLine(Rechnen.AlsText(f)); System.Windows.Forms.Clipboard.SetText(s.ToString()); return "„" + p.name + "“ liegt als Text in der Zwischenablage."; }
                case "zurueck": g = Hole(frueher, spaeter, g); if (g == null) return null; break;
                case "vor": g = Hole(spaeter, frueher, g); if (g == null) return null; break;
                default: return null;
            }
            foreach (var q in g.profile) q.Begrenzen(); Merke(); Ausgeben(); return hinweis;
        }
        static double[] Liste(Dictionary<string, object> m, string k) { object v; var l = m.TryGetValue(k, out v) ? v as System.Collections.IEnumerable : null; var r = new double[10]; int i = 0; if (l != null) foreach (var e in l) if (i < 10) try { r[i++] = Convert.ToDouble(e, System.Globalization.CultureInfo.InvariantCulture); } catch { } return r; }
        public static Action TastenGeaendert = delegate { };
        public static void ProbeAus() { if (probe != null) { probe = null; Ausgeben(); } }

        public static double[] Bild(Platz p, Profil x) { return Rechnen.Kurve(Kette(p, x, 1), Rate(p), Klein); }

        // ---------- Automatik: Profil je Programm im Vordergrund ----------
        // Wer während der Automatik selbst ein Profil wählt, behält es, bis das Programm zwei Minuten nicht vorn war. Der Umweg über Taskleiste oder Klangpult zählt mit
        static void Selbst(Platz p) { if (p.gastProgramm != null && (p.gast != null || (Windows.Uhr() - p.gastWeg).TotalSeconds < 60)) p.gesperrt = p.gastProgramm; p.gast = p.gastName = null; }
        // Gibt den Ausgang zurück, dessen Profil gerade automatisch gewechselt hat. Kurzes Wechseln zu einem anderen Fenster ändert nichts
        public static Platz Vordergrund(string programm)
        {
            if (string.IsNullOrEmpty(programm) || programm.Equals("Klangpult", StringComparison.OrdinalIgnoreCase)) return null; Platz neu = null, hier = Jetzt; Action<Platz> melde = q => { if (neu != hier) neu = q; };   // gemeldet wird vorrangig der Ausgang, über den gerade Ton läuft
            var jetzt = Windows.Uhr();
            foreach (var p in D.plaetze.Where(q => q.ersetzt == "" && (q.regeln.Count > 0 || q.gast != null)))
            {
                var r = p.regeln.FirstOrDefault(q => q.programm.Equals(programm, StringComparison.OrdinalIgnoreCase));
                if (r != null) { p.gastWeg = jetzt; if (programm.Equals(p.gesperrt, StringComparison.OrdinalIgnoreCase) || p.gast == r.profil || p.profile.All(q => q.id != r.profil)) continue; p.gast = r.profil; p.gastName = r.name; p.gastProgramm = r.programm; melde(p); }
                else { double weg = (jetzt - p.gastWeg).TotalSeconds; if (p.gast != null && weg >= 5) { p.gast = p.gastName = null; melde(p); } if (weg >= 120) p.gesperrt = null; }
            }
            if (neu != null) { probe = null; Lauschen(true); Ausgeben(); } return neu;
        }
        // Kopfhörer oder Lautsprecher: Unveränderte Werksprofile werden gegen die der anderen Art getauscht, alles Eigene bleibt
        static void Umstellen(Platz g, string art)
        {
            if (art != "kopfhoerer" && art != "lautsprecher" || art == g.art) return; var bleibt = g.profile.Where(q => q.eigen || Werk.Geaendert(g.art, q)).ToList(); g.art = art; if (art != "kopfhoerer") g.korrektur = "";
            g.profile = Werk.Profile(art).Select(w => bleibt.FirstOrDefault(q => q.id == w.id) ?? w).Concat(bleibt.Where(q => Werk.Original(art, q.id) == null)).ToList(); if (g.profile.All(q => q.id != g.profil)) g.profil = "neutral"; g.regeln.RemoveAll(r => g.profile.All(q => q.id != r.profil)); g.gast = g.gastName = null; frueher.Remove(g.guid); spaeter.Remove(g.guid);
        }

        // ---------- Einrichtung aus einer Datei: Klangpult.exe --einrichten wunsch.json. Liefert je Zeile, was passiert ist ----------
        public class Wunsch { public string id, name, art, farbe, modell, profil; }
        public class Wuensche { public List<Wunsch> ausgaenge = new List<Wunsch>(); public bool? autostart, tasten; }
        public static List<string> Uebernehmen(string json)
        {
            var b = new List<string>(); Wuensche w; try { w = Speicher.Js.Deserialize<Wuensche>(json); } catch (Exception e) { b.Add("FEHLER Die Datei ist kein gültiges JSON: " + e.Message); return b; } if (w == null) { b.Add("FEHLER Die Datei ist leer."); return b; } Abgleich();
            foreach (var x in w.ausgaenge ?? new List<Wunsch>())
            {
                var g = Platz(x.id ?? ""); if (g == null) { b.Add("FEHLER Diesen Ausgang kennt Klangpult nicht, er ist ausgeschaltet oder nicht eingesteckt: " + x.id); continue; } var tat = new List<string>();
                if (x.art != null) { if (x.art != "kopfhoerer" && x.art != "lautsprecher") b.Add("FEHLER art muss kopfhoerer oder lautsprecher sein, nicht " + x.art); else { Umstellen(g, x.art); tat.Add(x.art == "kopfhoerer" ? "Kopfhörer" : "Lautsprecher"); } }
                if (x.farbe != null) { string f = Farbwelt.Gueltig(x.farbe); if (f == "" && x.farbe != "") b.Add("FEHLER farbe braucht die Form #rrggbb, nicht " + x.farbe); else { g.farbe = f; tat.Add("Farbe " + (f == "" ? "ab Werk" : f)); } }
                if (x.modell != null) { var k = Werk.NachName(x.modell); if (x.modell != "" && k == null) b.Add("FEHLER Dieses Kopfhörer-Modell steht nicht in der Liste: " + x.modell); else if (k != null && g.art != "kopfhoerer") b.Add("FEHLER Ein Kopfhörer-Modell passt nur zu einem Kopfhörer: " + g.name); else { g.korrektur = k == null ? "" : k.id; tat.Add(k == null ? "kein Ausgleich" : "abgestimmt auf " + k.name); } }
                if (x.profil != null) { var q = g.profile.FirstOrDefault(y => y.id == x.profil || y.name.Equals(x.profil, StringComparison.CurrentCultureIgnoreCase)); if (q == null) b.Add("FEHLER Dieses Profil gibt es nicht: " + x.profil); else { g.profil = q.id; tat.Add("Profil " + q.name); } }
                string n = (x.name ?? "").Trim(); if (n != "" && n != g.name) { string vorher = g.name; if (n.Length > 40) n = n.Substring(0, 40); if (Windows.Umbenennen(g.guid, n)) { g.name = n; tat.Add("heißt in Windows jetzt „" + n + "“, vorher „" + vorher + "“"); } else b.Add("FEHLER Windows hat den Namen nicht angenommen: " + n); }
                b.Add("OK " + g.name + ": " + string.Join(", ", tat));
            }
            if (w.autostart != null) { try { AutostartSetzen(w.autostart.Value); b.Add("OK Mit Windows starten: " + (w.autostart.Value ? "an" : "aus")); } catch (Exception e) { b.Add("FEHLER Autostart: " + e.Message); } }
            if (w.tasten != null) { D.tasten = w.tasten.Value; TastenGeaendert(); b.Add("OK Tastenkürzel: " + (w.tasten.Value ? "an" : "aus")); }
            Merke(); Abgleich(); Ausgeben(); Sichern(true); Neu(); return b;
        }

        // Für das Symbol neben der Uhr, die Tasten und die Befehlszeile
        public static void Waehle(string guid, string profil) { var p = Platz(guid); if (p == null) return; var x = p.profile.FirstOrDefault(q => q.id == profil || q.name.Equals(profil, StringComparison.CurrentCultureIgnoreCase)); if (x == null) return; p.profil = x.id; p.an = true; Selbst(p); probe = null; Lauschen(true); Merke(); Ausgeben(); Neu(); }
        public static void Schalte(string guid, bool an) { var p = Platz(guid); if (p == null) return; p.an = an; probe = null; Merke(); Ausgeben(); Neu(); }
    }
}
