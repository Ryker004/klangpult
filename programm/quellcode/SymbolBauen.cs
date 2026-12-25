// Zeichnet das Programmsymbol „Klangsonne“: eine Schallwelle in Form einer Sonne, ohne Hintergrund. Aufruf: SymbolBauen.exe ziel.ico
using System; using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging; using System.IO; using System.Linq;
static class S
{
    static GraphicsPath Balken(float x, float y, float b, float h) { var p = new GraphicsPath(); float d = Math.Min(b, h); p.AddArc(x, y, d, d, 180, 180); p.AddArc(x, y + h - d, d, d, 0, 180); p.CloseFigure(); return p; }
    static void Zeichne(Graphics c, int g)
    {
        c.SmoothingMode = SmoothingMode.AntiAlias; c.PixelOffsetMode = PixelOffsetMode.HighQuality;
        // Höhen im Verhältnis zum Feld. Ganz klein bleiben fünf Balken übrig, bis 30 Pixel sitzen alle auf ganzen Pixeln
        float[] h = g < 20 ? new[] { 0.5f, 0.82f, 1f, 0.82f, 0.5f } : new[] { 0.40f, 0.70f, 0.90f, 1f, 0.90f, 0.70f, 0.40f }; int n = h.Length; float b, l;
        if (g < 20) { b = 2; l = 1; } else if (g < 28) { b = 2; l = 1; } else if (g < 32) { b = 3; l = 1; } else { b = g * 7f / 64; l = g * 1.9f / 64; }
        float x = (g - n * b - (n - 1) * l) / 2, hoch = g * 60f / 64; if (g < 32) { x = (float)Math.Floor(x); hoch = Math.Min(g, n * b + (n - 1) * l); }
        using (var f = new LinearGradientBrush(new RectangleF(0, 0, g, g), Color.White, Color.White, 90f))
        {
            f.InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(0xff, 0xd8, 0x3d), Color.FromArgb(0xff, 0xd8, 0x3d), Color.FromArgb(0xff, 0x7a, 0x2f), Color.FromArgb(0xf0, 0x21, 0x8c), Color.FromArgb(0xf0, 0x21, 0x8c) }, Positions = new[] { 0f, 0.05f, 0.5f, 0.95f, 1f } };
            for (int i = 0; i < n; i++) { float q = h[i] * hoch; if (g < 32) q = (float)Math.Round(q / 2) * 2 + (g % 2); using (var p = Balken(x + i * (b + l), (g - q) / 2, b, q)) c.FillPath(f, p); }
        }
    }
    static void Main(string[] a)
    {
        int[] gr = { 16, 20, 24, 30, 32, 36, 40, 48, 60, 64, 72, 96, 128, 256 };
        var bilder = gr.Select(g => { using (var b = new Bitmap(g, g)) { using (var c = Graphics.FromImage(b)) Zeichne(c, g); using (var m = new MemoryStream()) { b.Save(m, ImageFormat.Png); return m.ToArray(); } } }).ToArray();
        using (var f = new BinaryWriter(File.Create(a[0])))
        {
            f.Write((short)0); f.Write((short)1); f.Write((short)gr.Length); int o = 6 + 16 * gr.Length;
            for (int i = 0; i < gr.Length; i++) { f.Write((byte)(gr[i] % 256)); f.Write((byte)(gr[i] % 256)); f.Write((short)0); f.Write((short)1); f.Write((short)32); f.Write(bilder[i].Length); f.Write(o); o += bilder[i].Length; }
            foreach (var x in bilder) f.Write(x);
        }
    }
}
