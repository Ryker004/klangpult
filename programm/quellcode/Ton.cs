// Tonausgänge von Windows: Liste, Standardgerät, Lautstärke und die Anzeige des laufenden Tons.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace Klangpult
{
    [StructLayout(LayoutKind.Sequential)] public struct PSchluessel { public Guid g; public int n; public PSchluessel(string g, int n) { this.g = new Guid(g); this.n = n; } }
    [StructLayout(LayoutKind.Explicit, Size = 24)] public struct PWert { [FieldOffset(0)] public ushort vt; [FieldOffset(8)] public IntPtr p; [FieldOffset(8)] public int i; }
    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore { [PreserveSig] int GetCount(out int c); [PreserveSig] int GetAt(int i, out PSchluessel k); [PreserveSig] int GetValue(ref PSchluessel k, out PWert v); [PreserveSig] int SetValue(ref PSchluessel k, ref PWert v); [PreserveSig] int Commit(); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice { [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore s); [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id); [PreserveSig] int GetState(out int s); }
    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection { [PreserveSig] int GetCount(out int c); [PreserveSig] int Item(int i, out IMMDevice d); }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator { [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out IMMDeviceCollection c); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice d); [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice d); }
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume { void a1(); void a2(); [PreserveSig] int GetChannelCount(out int c); void a3(); [PreserveSig] int SetMasterVolumeLevelScalar(float v, IntPtr wer); [PreserveSig] int GetMasterVolumeLevel(out float db); [PreserveSig] int GetMasterVolumeLevelScalar(out float v); }
    [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient { [PreserveSig] int Initialize(int mode, uint flags, long dauer, long periode, IntPtr format, IntPtr sitzung); [PreserveSig] int GetBufferSize(out uint n); [PreserveSig] int GetStreamLatency(out long l); [PreserveSig] int GetCurrentPadding(out uint n); [PreserveSig] int IsFormatSupported(int m, IntPtr f, out IntPtr g); [PreserveSig] int GetMixFormat(out IntPtr f); [PreserveSig] int GetDevicePeriod(out long a, out long b); [PreserveSig] int Start(); [PreserveSig] int Stop(); [PreserveSig] int Reset(); [PreserveSig] int SetEventHandle(IntPtr h); [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioCaptureClient { [PreserveSig] int GetBuffer(out IntPtr d, out uint n, out uint flags, out ulong pos, out ulong zeit); [PreserveSig] int ReleaseBuffer(uint n); [PreserveSig] int GetNextPacketSize(out uint n); }
    [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig { void a1(); void a2(); void a3(); void a4(); void a5(); void a6(); void a7(); void a8(); void a9(); void a10(); [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int rolle); [PreserveSig] int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string id, int sichtbar); }
    [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")] class PolicyConfig { }

    // behaelter: Kennung des angeschlossenen Geräts (bei Monitoren aus dessen Seriendaten), überlebt Treiberupdates. „-“ heißt: hat keine, leer heißt: nicht lesbar
    // form: Bauart des Anschlusses. status: 1 aktiv, 2 deaktiviert, 4 nicht vorhanden, 8 nicht eingesteckt
    public class Ausgang { public string guid, name, chip, behaelter = "", form = ""; public int status = 1; public double rate = 48000; public bool standard, da = true, aus; }

    public static class Ton
    {
        const string Vorsatz = "{0.0.0.00000000}.";
        static readonly Guid IClient = typeof(IAudioClient).GUID, IVolume = typeof(IAudioEndpointVolume).GUID, ICapture = typeof(IAudioCaptureClient).GUID;
        static IMMDeviceEnumerator Liste() { return (IMMDeviceEnumerator)new MMDeviceEnumerator(); }
        internal static void Frei(object o) { if (o != null && Marshal.IsComObject(o)) try { Marshal.ReleaseComObject(o); } catch { } }
        static string Guid_(IMMDevice d) { string id; d.GetId(out id); int p = id.LastIndexOf('.'); return id.Substring(p + 1).ToLowerInvariant(); }
        static string Text(IPropertyStore s, string g, int n) { var k = new PSchluessel(g, n); PWert v; if (s.GetValue(ref k, out v) != 0 || v.vt != 31) return ""; string t = Marshal.PtrToStringUni(v.p); Marshal.FreeCoTaskMem(v.p); return t ?? ""; }
        static string Kennung(IPropertyStore s, string g, int n)
        {
            var k = new PSchluessel(g, n); PWert v; if (s.GetValue(ref k, out v) != 0) return ""; if (v.vt == 19) return v.i.ToString(); if (v.vt != 72 && v.vt != 31) return "";
            string t = v.vt == 31 ? Marshal.PtrToStringUni(v.p) : ((Guid)Marshal.PtrToStructure(v.p, typeof(Guid))).ToString(); Marshal.FreeCoTaskMem(v.p); return (t ?? "").ToLowerInvariant();
        }
        static Ausgang Merkmale(IMMDevice d, IPropertyStore s)
        {
            string b = Kennung(s, "8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c", 2); if (b == "00000000-0000-0000-ffff-ffffffffffff" || b == "00000000-0000-0000-0000-000000000000") b = "-";
            return new Ausgang { guid = Guid_(d), name = Text(s, "a45c254e-df1c-4efd-8020-67d146a850e0", 2), chip = Text(s, "b3f8fa53-0004-438e-9003-51a46e139bfc", 6), behaelter = b, form = Kennung(s, "1da5d803-d492-4edd-8c23-e0c0ffee7f0e", 0) + "/" + Kennung(s, "1da5d803-d492-4edd-8c23-e0c0ffee7f0e", 8) };
        }
        internal static IMMDevice Geraet(string guid) { var l = Liste(); try { IMMDevice d; return l.GetDevice(Vorsatz + guid, out d) == 0 ? d : null; } finally { Frei(l); } }

        public static string Standard() { IMMDeviceEnumerator l = null; IMMDevice d = null; try { l = Liste(); return l.GetDefaultAudioEndpoint(0, 1, out d) == 0 ? Guid_(d) : ""; } catch { return ""; } finally { Frei(d); Frei(l); } }
        // 1 aktiv, 2 deaktiviert, 4 nicht vorhanden (etwa Monitor im Ruhezustand), 8 nicht eingesteckt
        public static int Status(string guid) { IMMDevice d = null; try { int s; d = Geraet(guid); return d != null && d.GetState(out s) == 0 ? s : 0; } catch { return 0; } finally { Frei(d); } }
        // Alle Ausgänge außer den nicht vorhandenen, also auch deaktivierte und nicht eingesteckte
        public static List<Ausgang> Alle()
        {
            var aus = new List<Ausgang>(); IMMDeviceCollection c = null; int n; string st = Standard(); var l = Liste();
            try
            {
            // Der Audiodienst startet manchmal neu. Dann lieber den alten Stand behalten als eine leere Liste melden
            if (l.EnumAudioEndpoints(0, 1 | 2 | 8, out c) != 0 || c.GetCount(out n) != 0) throw new InvalidOperationException("Der Windows-Audiodienst antwortet gerade nicht");
            for (int i = 0; i < n; i++)
            {
                IMMDevice d = null; IPropertyStore s = null; object o = null;
                try
                {
                if (c.Item(i, out d) != 0 || d.OpenPropertyStore(0, out s) != 0) continue;
                var a = Merkmale(d, s); int z; if (d.GetState(out z) != 0) continue; a.status = z; a.aus = z == 2; a.standard = a.guid == st;
                var iid = IClient; IntPtr f; if (z == 1 && d.Activate(ref iid, 23, IntPtr.Zero, out o) == 0 && ((IAudioClient)o).GetMixFormat(out f) == 0) { a.rate = Marshal.ReadInt32(f, 4); Marshal.FreeCoTaskMem(f); }
                aus.Add(a);
                }
                finally { Frei(o); Frei(s); Frei(d); }
            }
            return aus;
            }
            finally { Frei(c); Frei(l); }
        }
        // Alles, was Windows je angelegt und behalten hat, auch verschwundene Ausgänge. Nur beim Start gebraucht
        public static List<Ausgang> Verzeichnis()
        {
            var aus = new List<Ausgang>(); IMMDeviceCollection c = null; int n; var l = Liste();
            try
            {
                if (l.EnumAudioEndpoints(0, 15, out c) != 0 || c.GetCount(out n) != 0) return aus;
                for (int i = 0; i < n; i++) { IMMDevice d = null; IPropertyStore s = null; try { if (c.Item(i, out d) == 0 && d.OpenPropertyStore(0, out s) == 0) aus.Add(Merkmale(d, s)); } finally { Frei(s); Frei(d); } }
                return aus;
            }
            finally { Frei(c); Frei(l); }
        }
        // Liest einen Ausgang nach, den es gerade nicht mehr gibt. Windows bewahrt Name und Abschaltung alter Kennungen auf.
        public static Ausgang Nachlesen(string guid)
        {
            IMMDevice d = null; IPropertyStore s = null;
            try
            {
                d = Geraet(guid); if (d == null || d.OpenPropertyStore(0, out s) != 0) return null; var a = Merkmale(d, s); int z; d.GetState(out z); a.status = z;
                using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render\" + guid)) { object v = k == null ? null : k.GetValue("DeviceState"); if (!(v is int)) return null; a.aus = ((int)v & 0x10000000) != 0; }
                return a;
            }
            catch { return null; } finally { Frei(s); Frei(d); }
        }
        public static bool Umbenennen(string guid, string name)
        {
            IMMDevice d = null; IPropertyStore s = null; var k = new PSchluessel("a45c254e-df1c-4efd-8020-67d146a850e0", 2); var v = new PWert { vt = 31, p = Marshal.StringToCoTaskMemUni(name) };
            try { d = Geraet(guid); return d != null && d.OpenPropertyStore(2, out s) == 0 && s.SetValue(ref k, ref v) == 0 && s.Commit() == 0; } catch { return false; } finally { Marshal.FreeCoTaskMem(v.p); Frei(s); Frei(d); }
        }
        public static bool Abschalten(string guid) { object p = null; try { p = new PolicyConfig(); return ((IPolicyConfig)p).SetEndpointVisibility(Vorsatz + guid, 0) == 0; } catch { return false; } finally { Frei(p); } }
        public static bool AlsStandard(string guid) { var p = (IPolicyConfig)new PolicyConfig(); try { bool gut = true; for (int r = 0; r < 3; r++) gut &= p.SetDefaultEndpoint(Vorsatz + guid, r) == 0; return gut; } finally { Frei(p); } }
        public static bool SetzeLautstaerke(string guid, double prozent) { IMMDevice d = null; object o = null; try { d = Geraet(guid); var iid = IVolume; return d != null && d.Activate(ref iid, 23, IntPtr.Zero, out o) == 0 && ((IAudioEndpointVolume)o).SetMasterVolumeLevelScalar((float)Rechnen.Klemme(prozent / 100, 0, 1), IntPtr.Zero) == 0; } catch { return false; } finally { Frei(o); Frei(d); } }
        // Lautstärke als Prozent und Dezibel
        public static bool Lautstaerke(string guid, out double prozent, out double db)
        {
            prozent = 100; db = 0; IMMDevice d = null; object o = null; try { d = Geraet(guid); var iid = IVolume; if (d == null || d.Activate(ref iid, 23, IntPtr.Zero, out o) != 0) return false; var v = (IAudioEndpointVolume)o; float a, b; v.GetMasterVolumeLevelScalar(out a); v.GetMasterVolumeLevel(out b); prozent = a * 100; db = b; return true; } catch { return false; } finally { Frei(o); Frei(d); }
        }
    }

    // Hört den Ton des gewählten Ausgangs mit und zerlegt ihn in Frequenzen, nur für die Anzeige. Nichts wird gespeichert.
    public class Anzeige
    {
        public const int Baender = 90; const int N = 4096;
        volatile string ziel; volatile bool lauf = true; volatile bool sichtbar; readonly Action<double[]> raus; readonly float[] ring = new float[N]; int kopf; readonly double[] glatt = new double[Baender];
        public Anzeige(Action<double[]> raus) { this.raus = raus; for (int i = 0; i < Baender; i++) glatt[i] = -90; new Thread(Arbeit) { IsBackground = true, Name = "Anzeige" }.Start(); }
        public void Ziel(string guid, bool an) { ziel = guid; sichtbar = an; }
        public void Ende() { lauf = false; }
        void Arbeit()
        {
            while (lauf)
            {
                if (!sichtbar || string.IsNullOrEmpty(ziel)) { Thread.Sleep(150); continue; }
                try { Hoeren(ziel); } catch (Exception e) { Speicher.Log("Anzeige: " + e.Message); Thread.Sleep(3000); }
            }
        }
        void Hoeren(string guid)
        {
            var d = Ton.Geraet(guid); object o = null, co = null; var iid = typeof(IAudioClient).GUID; if (d == null || d.Activate(ref iid, 23, IntPtr.Zero, out o) != 0) { Ton.Frei(d); Thread.Sleep(2000); return; }
            var c = (IAudioClient)o; IntPtr f; Marshal.ThrowExceptionForHR(c.GetMixFormat(out f)); int kan = Marshal.ReadInt16(f, 2), rate = Marshal.ReadInt32(f, 4), bits = Marshal.ReadInt16(f, 14);
            try
            {
                Marshal.ThrowExceptionForHR(c.Initialize(0, 0x20000, 2000000, 0, f, IntPtr.Zero)); var ci = typeof(IAudioCaptureClient).GUID; Marshal.ThrowExceptionForHR(c.GetService(ref ci, out co)); var cap = (IAudioCaptureClient)co; Marshal.ThrowExceptionForHR(c.Start());
                var puffer = new float[0]; bool still = false; Array.Clear(ring, 0, N);
                while (lauf && sichtbar && ziel == guid)
                {
                    uint paket; bool kam = false; int hr = cap.GetNextPacketSize(out paket); if (hr != 0) return;
                    while (paket > 0)
                    {
                        IntPtr p; uint n, fl; ulong x, y; if (cap.GetBuffer(out p, out n, out fl, out x, out y) != 0) return; int m = (int)n * kan; if (puffer.Length < m) puffer = new float[m];
                        if ((fl & 2) == 0 && bits == 32) { Marshal.Copy(p, puffer, 0, m); for (int i = 0; i < n; i++) { float s = 0; for (int k = 0; k < kan && k < 2; k++) s += puffer[i * kan + k]; ring[kopf] = s * 0.5f; kopf = (kopf + 1) % N; } kam = true; }
                        cap.ReleaseBuffer(n); cap.GetNextPacketSize(out paket);
                    }
                    if (!kam) { bool ruhe = true; for (int i = 0; i < Baender; i++) { glatt[i] = Math.Max(-90, glatt[i] - 4); if (glatt[i] > -89) ruhe = false; } if (!(ruhe && still)) raus((double[])glatt.Clone()); still = ruhe; }
                    else { still = false; Rechne(rate); raus((double[])glatt.Clone()); }
                    Thread.Sleep(40);
                }
            }
            finally { try { c.Stop(); } catch { } Marshal.FreeCoTaskMem(f); Ton.Frei(co); Ton.Frei(c); Ton.Frei(d); }
        }
        readonly double[] re = new double[N], im = new double[N];
        void Rechne(int rate)
        {
            for (int i = 0; i < N; i++) { re[i] = ring[(kopf + i) % N] * (0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (N - 1))); im[i] = 0; }
            Fft(re, im);
            for (int b = 0; b < Baender; b++)
            {
                double f1 = 20 * Math.Pow(1000, b / (double)Baender), f2 = 20 * Math.Pow(1000, (b + 1) / (double)Baender), a = f1 * N / rate, z = f2 * N / rate, e = 0; int i1 = (int)Math.Ceiling(a), i2 = (int)Math.Floor(z);
                if (i2 < i1) { double mitte = (a + z) / 2; int u = Math.Max(1, (int)mitte); double t = mitte - (int)mitte; e = (Kraft(u) * (1 - t) + Kraft(u + 1) * t) * (z - a); } else for (int i = Math.Max(1, i1); i <= i2 && i < N / 2; i++) e += Kraft(i);
                double db = 10 * Math.Log10(e + 1e-12); glatt[b] = db > glatt[b] ? glatt[b] + (db - glatt[b]) * 0.6 : Math.Max(db, glatt[b] - 2.2);
            }
        }
        double Kraft(int i) { return i >= N / 2 ? 0 : (re[i] * re[i] + im[i] * im[i]) * 16.0 / ((double)N * N); }
        static void Fft(double[] r, double[] m)
        {
            int n = r.Length; for (int i = 1, j = 0; i < n; i++) { int b = n >> 1; for (; (j & b) != 0; b >>= 1) j ^= b; j ^= b; if (i < j) { double t = r[i]; r[i] = r[j]; r[j] = t; t = m[i]; m[i] = m[j]; m[j] = t; } }
            for (int l = 2; l <= n; l <<= 1) { double w = -2 * Math.PI / l, wr = Math.Cos(w), wi = Math.Sin(w); for (int i = 0; i < n; i += l) { double cr = 1, ci = 0; for (int k = 0; k < l / 2; k++) { int u = i + k, v = u + l / 2; double xr = r[v] * cr - m[v] * ci, xi = r[v] * ci + m[v] * cr; r[v] = r[u] - xr; m[v] = m[u] - xi; r[u] += xr; m[u] += xi; double nr = cr * wr - ci * wi; ci = cr * wi + ci * wr; cr = nr; } } }
        }
    }
}
