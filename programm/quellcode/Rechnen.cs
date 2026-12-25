// Filtermathematik. Rechnet genau so wie die Audio-Engine (BiQuad.cpp von Equalizer APO), damit die gezeichnete Kurve stimmt.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Text;

namespace Klangpult
{
    public class Filter
    {
        public string typ = "PK"; public double f = 1000, g, q = 1; public bool an = true;
        public Filter() { }
        public Filter(string typ, double f, double g, double q) { this.typ = typ; this.f = f; this.g = g; this.q = q; }
        public static readonly string[] Typen = { "PK", "LS", "HS", "HP", "LP", "NO" };
        [System.Web.Script.Serialization.ScriptIgnore] public bool HatPegel { get { return typ == "PK" || typ == "LS" || typ == "HS"; } }
        public void Begrenzen()
        {
            if (Array.IndexOf(Typen, typ) < 0) typ = "PK";
            f = Math.Round(Rechnen.Klemme(f, 20, 20000)); g = Math.Round(Rechnen.Klemme(g, -30, 30), 2); q = Math.Round(Rechnen.Klemme(q, 0.1, 50), 3);
        }
    }

    public struct Stufe
    {
        double b0, b1, b2, a1, a2;
        public static Stufe Bau(Filter x, double rate)
        {
            double A = Math.Pow(10, x.g / 40), w = 2 * Math.PI * x.f / rate, sn = Math.Sin(w), cs = Math.Cos(w), al = sn / (2 * x.q), be = 2 * Math.Sqrt(A) * al, b0, b1, b2, a0, a1, a2;
            switch (x.typ)
            {
                case "LS": b0 = A * ((A + 1) - (A - 1) * cs + be); b1 = 2 * A * ((A - 1) - (A + 1) * cs); b2 = A * ((A + 1) - (A - 1) * cs - be); a0 = (A + 1) + (A - 1) * cs + be; a1 = -2 * ((A - 1) + (A + 1) * cs); a2 = (A + 1) + (A - 1) * cs - be; break;
                case "HS": b0 = A * ((A + 1) + (A - 1) * cs + be); b1 = -2 * A * ((A - 1) + (A + 1) * cs); b2 = A * ((A + 1) + (A - 1) * cs - be); a0 = (A + 1) - (A - 1) * cs + be; a1 = 2 * ((A - 1) - (A + 1) * cs); a2 = (A + 1) - (A - 1) * cs - be; break;
                case "LP": b0 = (1 - cs) / 2; b1 = 1 - cs; b2 = b0; a0 = 1 + al; a1 = -2 * cs; a2 = 1 - al; break;
                case "HP": b0 = (1 + cs) / 2; b1 = -(1 + cs); b2 = b0; a0 = 1 + al; a1 = -2 * cs; a2 = 1 - al; break;
                case "NO": b0 = 1; b1 = -2 * cs; b2 = 1; a0 = 1 + al; a1 = -2 * cs; a2 = 1 - al; break;
                default: b0 = 1 + al * A; b1 = -2 * cs; b2 = 1 - al * A; a0 = 1 + al / A; a1 = -2 * cs; a2 = 1 - al / A; break;
            }
            return new Stufe { b0 = b0 / a0, b1 = b1 / a0, b2 = b2 / a0, a1 = a1 / a0, a2 = a2 / a0 };
        }
        public double Db(double f, double rate)
        {
            double s = Math.Sin(Math.PI * f / rate), p = s * s;
            double z = Math.Pow(b0 + b1 + b2, 2) - 4 * (b0 * b1 + 4 * b0 * b2 + b1 * b2) * p + 16 * b0 * b2 * p * p, n = Math.Pow(1 + a1 + a2, 2) - 4 * (a1 + 4 * a2 + a1 * a2) * p + 16 * a2 * p * p;
            return 10 * Math.Log10(Math.Max(z, 1e-26)) - 10 * Math.Log10(Math.Max(n, 1e-26));
        }
    }

    public static class Rechnen
    {
        public static readonly double[] Mitte = { 32, 64, 125, 250, 500, 1000, 2000, 4000, 8000, 16000 };
        public const double Guete = 1.0; public const int Punkte = 181;
        public static readonly double[] Raster = Enumerable.Range(0, Punkte).Select(i => 20 * Math.Pow(1000, i / (Punkte - 1.0))).ToArray();
        public static double Klemme(double v, double a, double b) { return double.IsNaN(v) ? 0 : Math.Max(a, Math.Min(b, v)); }
        public static bool Nutzbar(Filter x, double rate) { return x.an && x.f < rate * 0.49 && !(x.HatPegel && Math.Abs(x.g) < 0.05); }

        // Regler beeinflussen sich gegenseitig. Hier werden die Filter so berechnet, dass die Kurve genau durch jeden Reglerknopf läuft.
        public static List<Filter> AusReglern(double[] ziel, double rate)
        {
            var aus = new List<Filter>(); int n = Mitte.Length; if (ziel.All(v => Math.Abs(v) < 0.05)) return aus;
            var g = (double[])ziel.Clone();
            for (int runde = 0; runde < 8; runde++)
            {
                var m = new double[n, n + 1];
                for (int j = 0; j < n; j++)
                {
                    double probe = Math.Abs(g[j]) < 0.5 ? (g[j] < 0 ? -0.5 : 0.5) : g[j]; bool geht = Mitte[j] < rate * 0.49; var s = geht ? Stufe.Bau(new Filter("PK", Mitte[j], probe, Guete), rate) : new Stufe();
                    for (int i = 0; i < n; i++) m[i, j] = geht && Mitte[i] < rate * 0.49 ? s.Db(Mitte[i], rate) / probe : (i == j ? 1 : 0);
                }
                for (int i = 0; i < n; i++) m[i, n] = ziel[i];
                var neu = Gauss(m, n); double weg = 0; for (int i = 0; i < n; i++) { neu[i] = Klemme(neu[i], -30, 30); weg = Math.Max(weg, Math.Abs(neu[i] - g[i])); g[i] = neu[i]; }
                if (weg < 0.01) break;
            }
            for (int i = 0; i < n; i++) if (Math.Abs(g[i]) >= 0.05) aus.Add(new Filter("PK", Mitte[i], Math.Round(g[i], 2), Guete));
            return aus;
        }
        static double[] Gauss(double[,] m, int n)
        {
            for (int s = 0; s < n; s++)
            {
                int p = s; for (int i = s + 1; i < n; i++) if (Math.Abs(m[i, s]) > Math.Abs(m[p, s])) p = i;
                if (p != s) for (int k = 0; k <= n; k++) { double t = m[s, k]; m[s, k] = m[p, k]; m[p, k] = t; }
                for (int i = s + 1; i < n; i++) { double q = m[i, s] / m[s, s]; if (q != 0) for (int k = s; k <= n; k++) m[i, k] -= q * m[s, k]; }
            }
            var x = new double[n]; for (int i = n - 1; i >= 0; i--) { double v = m[i, n]; for (int k = i + 1; k < n; k++) v -= m[i, k] * x[k]; x[i] = v / m[i, i]; }
            return x;
        }
        public static double[] Kurve(IEnumerable<Filter> filter, double rate, double[] wo)
        {
            var r = new double[wo.Length]; foreach (var x in filter) if (Nutzbar(x, rate)) { var s = Stufe.Bau(x, rate); for (int i = 0; i < wo.Length; i++) r[i] += s.Db(Math.Min(wo[i], rate * 0.499), rate); }
            return r;
        }
        static string Z(double v, string form) { return v.ToString(form, CultureInfo.InvariantCulture); }
        // Schreibweise der Audio-Engine. Frequenzen immer ganzzahlig, denn „1.000“ läse sie als Tausenderpunkt.
        public static string AlsText(Filter x)
        {
            string typ = x.typ == "LS" ? "LSC" : x.typ == "HS" ? "HSC" : x.typ == "LP" ? "LPQ" : x.typ == "HP" ? "HPQ" : x.typ;
            return "Filter: ON " + typ + " Fc " + Z(Math.Round(x.f), "0") + " Hz" + (x.HatPegel ? " Gain " + Z(x.g, "0.00") + " dB" : "") + " Q " + Z(x.q, "0.000");
        }
        public static string Pegel(double db) { return "Preamp: " + Z(db, "0.00") + " dB"; }
        // Höchster Punkt der Summenkurve. Schmale Spitzen liegen oft zwischen den Rasterpunkten, deshalb zusätzlich rund um jede Filterfrequenz messen
        public static double Spitze(List<Filter> alle, double rate)
        {
            var wo = new List<double>(Raster); foreach (var x in alle) if (Nutzbar(x, rate)) { wo.Add(x.f); foreach (double d in new[] { 0.03, 0.08, 0.2, 0.45 }) { wo.Add(x.f * (1 + d / x.q)); wo.Add(x.f / (1 + d / x.q)); } }
            return Math.Ceiling(Math.Max(0, Kurve(alle, rate, wo.Where(f => f >= 5 && f < rate * 0.499).ToArray()).Max()) * 10 - 1e-6) / 10;
        }
        // Grobe Lautheit einer Kurve: Mittel zwischen 100 und 8000 Hz
        public static double Laut(double[] kurve) { double s = 0; int n = 0; for (int i = 0; i < Punkte; i++) if (Raster[i] >= 100 && Raster[i] <= 8000) { s += kurve[i]; n++; } return s / n; }

        // Liest Text im Format von Equalizer APO, Peace und AutoEq, mit denselben Umrechnungen wie die Engine (BiQuadFilterFactory.cpp)
        public static List<Filter> Lesen(string text, out int ausgelassen)
        {
            var aus = new List<Filter>(); ausgelassen = 0;
            foreach (var roh in (text ?? "").Split('\n'))
            {
                string z = roh.Trim().Replace(',', '.'); if (z.Length == 0 || z[0] == '#' || z.StartsWith("Preamp", StringComparison.OrdinalIgnoreCase)) continue;
                var m = Regex.Match(z, @"^Filter[^:]*:\s*(ON|OFF)\s+([A-Za-z]+)(.*)$", RegexOptions.IgnoreCase); if (m.Success && m.Groups[2].Value.ToUpperInvariant() == "NONE") continue;
                var x = m.Success && aus.Count < 40 ? AusZeile(m.Groups[2].Value.ToUpperInvariant(), m.Groups[3].Value) : null; if (x == null) { ausgelassen++; continue; }
                x.an = m.Groups[1].Value.ToUpperInvariant() == "ON"; x.Begrenzen(); aus.Add(x);
            }
            return aus;
        }
        static double Finde(string z, string muster) { var m = Regex.Match(z, muster, RegexOptions.IgnoreCase); double v; return m.Success && double.TryParse(Regex.Replace(m.Groups[1].Value, @"\s", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : double.NaN; }
        static Filter AusZeile(string name, string rest)
        {
            string t; switch (name) { case "PK": case "PEQ": case "MODAL": t = "PK"; break; case "LS": case "LSC": t = "LS"; break; case "HS": case "HSC": t = "HS"; break; case "LP": case "LPQ": t = "LP"; break; case "HP": case "HPQ": t = "HP"; break; case "NO": t = "NO"; break; default: return null; }
            bool kante = t == "LS" || t == "HS"; var fm = Regex.Match(rest, @"\sFc\s*([0-9.\s]+?)\s*Hz", RegexOptions.IgnoreCase); if (!fm.Success) return null;
            string fs = Regex.Replace(fm.Groups[1].Value, @"\s", ""); double f; if (!double.TryParse(fs, NumberStyles.Float, CultureInfo.InvariantCulture, out f) || f <= 0) return null;
            if (fs.Length >= 5 && fs[fs.Length - 4] == '.') f *= 1000;   // „1.250“ ist ein Tausenderpunkt
            double g = Finde(rest, @"\sGain\s*([-+0-9.]+)\s*dB"); if (double.IsNaN(g)) { if (t == "PK" || kante) return null; g = 0; }
            double q = Finde(rest, @"\sQ\s*([0-9.]+)"), bw = Finde(rest, @"\sBW\s+Oct\s*([0-9.]+)"), steil = Finde(rest, @"^\s*([0-9.]+)\s*dB"), A = Math.Pow(10, g / 40), S = double.NaN;
            if (!kante && bw > 0) { double w = 2 * Math.PI * f / 48000; q = 1 / (2 * Math.Sinh(Math.Log(2) / 2 * bw * w / Math.Sin(w))); }
            if (kante && steil > 0) S = steil / 12; bool genannt = q > 0 || S > 0;
            if (!genannt) { if (t == "PK") return null; if (kante) S = 0.9; else q = t == "NO" ? 30 : Math.Sqrt(0.5); }
            if (kante)
            {
                if (S > 0) q = 1 / Math.Sqrt(Math.Max(0.01, (A + 1 / A) * (1 / S - 1) + 2)); else S = 1 / ((1 / (q * q) - 2) / (A + 1 / A) + 1);
                if (genannt && name.Length == 2) { double k = Math.Pow(10, Math.Abs(g) / 80 / S); f = t == "LS" ? f * k : f / k; }   // „LS“ nennt die Eckfrequenz, „LSC“ die Mitte
            }
            return new Filter(t, f, g, q);
        }
    }
}
