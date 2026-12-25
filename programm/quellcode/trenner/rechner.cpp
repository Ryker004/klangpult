// Klangtrenner.exe: löst die Stimme mit dem neuronalen Netz UVR MDX-Net aus dem laufenden Ton, auf der Grafikkarte über DirectML.
// Wird von Klangpult gestartet, bekommt Pegel über die Eingabe ("g <Stimme> <Rest>") und endet, sobald Klangpult weg ist.
#include <windows.h>
#include <timeapi.h>
#include <dxgi1_6.h>
#include <d3d12.h>
#include <cstdio>
#include <cmath>
#include <vector>
#include <complex>
#include <string>
#include <algorithm>
#include "gemeinsam.h"
#include "onnxruntime_c_api.h"
struct IDMLDevice;
#include "dml_kurz.h"
typedef std::complex<float> cf; using std::vector;
static const int F = 2048, KTX = 32, SCHRITT = 4, FENSTER = 4;   // Frequenzen, Kontext, Takte je Durchlauf, Ausgabefenster in Takten
static const OrtApi* A; static float zielS = 1, zielR = 1;

struct Fft {
    int n = 0; vector<cf> tw; vector<int> fak;
    void Bau(int N) { n = N; tw.resize(N); for (int i = 0; i < N; i++) tw[i] = cf((float)cos(2 * M_PI * i / N), (float)-sin(2 * M_PI * i / N)); fak.clear(); int r = N; for (int p : { 4, 2, 3, 5, 7 }) while (r % p == 0) { fak.push_back(p); r /= p; } }
    static cf mal(cf a, cf b) { return cf(a.real() * b.real() - a.imag() * b.imag(), a.real() * b.imag() + a.imag() * b.real()); }
    void Teil(cf* o, const cf* x, int m0, int s, size_t fi) const {
        int p = fak[fi], m = m0 / p; if (m == 1) for (int i = 0; i < p; i++) o[i] = x[i * s]; else for (int i = 0; i < p; i++) Teil(o + i * m, x + i * s, m, s * p, fi + 1);
        if (p == 4) { for (int k = 0; k < m; k++) { cf a = o[k], b = mal(o[k + m], tw[k * s]), c = mal(o[k + 2 * m], tw[2 * k * s]), d = mal(o[k + 3 * m], tw[3 * k * s]); cf s0 = a + c, s1 = a - c, s2 = b + d, s3 = b - d, j(s3.imag(), -s3.real()); o[k] = s0 + s2; o[k + m] = s1 + j; o[k + 2 * m] = s0 - s2; o[k + 3 * m] = s1 - j; } return; }
        if (p == 2) { for (int k = 0; k < m; k++) { cf a = o[k], b = mal(o[k + m], tw[k * s]); o[k] = a + b; o[k + m] = a - b; } return; }
        cf t[7]; int np = n / p; for (int k = 0; k < m; k++) { for (int q = 0; q < p; q++) t[q] = q ? mal(o[k + q * m], tw[q * k * s]) : o[k]; for (int r = 0; r < p; r++) { cf y = t[0]; for (int q = 1; q < p; q++) y += mal(t[q], tw[(q * r % p) * np]); o[k + r * m] = y; } }
    }
    void Hin(cf* o, const cf* x) const { Teil(o, x, n, 1, 0); }
};

struct Trenner {
    int rate = 0, hop = 0, n = 0, M = 0; Fft fft; vector<float> w, norm; float skala = 1; vector<vector<float>> spek; int64_t bild = 0; vector<cf> z, Z; vector<float> sum, tEin, tAus; int stumm = 0;
    OrtSession* sess = nullptr; OrtMemoryInfo* mi = nullptr; std::string nEin, nAus;
    void Einrichten(int r) {
        rate = r; double ziel = r * 1024.0 / 44100; int best = 0; for (int h = (int)(ziel * 0.95); h < ziel * 1.05 + 1; h++) { int q = h; for (int p : { 2, 3, 5, 7 }) while (q % p == 0) q /= p; if (q == 1 && fabs(h - ziel) < fabs(best - ziel)) best = h; }
        hop = best; n = 6 * hop; M = FENSTER * hop; fft.Bau(n); w.resize(n); for (int i = 0; i < n; i++) w[i] = (float)(0.5 - 0.5 * cos(2 * M_PI * i / n)); skala = 6144.0f / n;
        norm.assign(hop, 0); for (int j = 0; j < M; j++) norm[j % hop] += w[n - M + j] * w[n - M + j]; spek.assign(KTX, vector<float>(4 * F)); z.resize(n); Z.resize(n); sum.assign(2 * M, 0); tEin.resize(4 * F * KTX); tAus.resize(4 * F * KTX); bild = 0; stumm = 0;
    }
    void Bild(const KtSpeicher* K, int64_t ende) {   // ein Zeitfenster, das bei "ende" aufhört. Links und rechts zusammen in einer Rechnung
        for (int i = 0; i < n; i++) { int64_t p = ende - n + i; uint32_t j = (uint32_t)(p & (KT_RING - 1)) * 2; z[i] = p < 0 ? cf(0, 0) : cf(K->ein[j] * w[i] * skala, K->ein[j + 1] * w[i] * skala); }
        fft.Hin(Z.data(), z.data()); vector<float>& s = spek[bild++ % KTX];
        for (int k = 0; k < F; k++) { cf a = Z[k], b = std::conj(Z[(n - k) % n]); bool tief = k < 3; cf l = (a + b) * 0.5f, d = (a - b) * 0.5f; s[k] = tief ? 0 : l.real(); s[F + k] = tief ? 0 : l.imag(); s[2 * F + k] = tief ? 0 : d.imag(); s[3 * F + k] = tief ? 0 : -d.real(); }
    }
    bool Netz() {
        for (int t = 0; t < KTX; t++) { const float* s = spek[(bild + t) % KTX].data(); for (int i = 0; i < 4 * F; i++) tEin[i * KTX + t] = s[i]; }
        int64_t form[4] = { 1, 4, F, KTX }; OrtValue *x = nullptr, *y = nullptr; const char *ne = nEin.c_str(), *na = nAus.c_str(); size_t b = tEin.size() * 4;
        OrtStatus* f = A->CreateTensorWithDataAsOrtValue(mi, tEin.data(), b, form, 4, ONNX_TENSOR_ELEMENT_DATA_TYPE_FLOAT, &x); if (!f) f = A->CreateTensorWithDataAsOrtValue(mi, tAus.data(), b, form, 4, ONNX_TENSOR_ELEMENT_DATA_TYPE_FLOAT, &y);
        if (!f) f = A->Run(sess, nullptr, &ne, (const OrtValue* const*)&x, 1, &na, 1, &y); if (x) A->ReleaseValue(x); if (y) A->ReleaseValue(y);
        if (f) { printf("fehler %s\n", A->GetErrorMessage(f)); fflush(stdout); A->ReleaseStatus(f); return false; } return true;
    }
    // Rechnet bis "ende" und liefert die Stimme bis ende - M + hop. Bei "neu" wird der ganze Kontext aus dem Speicher aufgebaut.
    bool Schritt(KtSpeicher* K, int64_t ende, bool neu) {
        float laut = 0; for (int64_t p = ende - SCHRITT * hop; p < ende; p++) if (p >= 0) { uint32_t j = (uint32_t)(p & (KT_RING - 1)) * 2; laut = std::max(laut, std::max(fabsf(K->ein[j]), fabsf(K->ein[j + 1]))); }
        stumm = laut < 1e-6f ? stumm + 1 : 0; int neue = neu ? KTX : SCHRITT; if (neu) { std::fill(sum.begin(), sum.end(), 0.0f); if (stumm) stumm = 1; }
        for (int i = neue - 1; i >= 0; i--) Bild(K, ende - (int64_t)i * hop);
        bool leer = stumm > (KTX + 6) / SCHRITT + 1; if (!leer && !Netz()) return false;
        int zahl = neu ? SCHRITT + FENSTER - 1 : SCHRITT;
        for (int i = zahl - 1; i >= 0; i--) {
            int64_t e = ende - (int64_t)i * hop; int t = KTX - 1 - i;
            if (!leer) {
                std::fill(Z.begin(), Z.end(), cf(0, 0)); const float* o = tAus.data(); float g = 1.03f / (skala * n);
                // Rückweg über die konjugierte Hin-Transformation
                for (int k = 3; k < F; k++) { cf l(o[k * KTX + t], o[(F + k) * KTX + t]), r(o[(2 * F + k) * KTX + t], o[(3 * F + k) * KTX + t]); cf v = l + cf(-r.imag(), r.real()), u = std::conj(l) + cf(r.imag(), r.real()); Z[k] = std::conj(v) * g; Z[n - k] = std::conj(u) * g; }
                fft.Hin(z.data(), Z.data());
                for (int j = 0; j < M; j++) { int64_t p = e - M + j; int q = (int)(((p % M) + M) % M) * 2; float s = w[n - M + j] / norm[j % hop]; sum[q] += z[n - M + j].real() * s; sum[q + 1] -= z[n - M + j].imag() * s; }
            }
            for (int j = 0; j < hop; j++) { int64_t p = e - M + j; int q = (int)(((p % M) + M) % M) * 2; if (i < SCHRITT && p >= 0) { uint32_t r = (uint32_t)(p & (KT_RING - 1)) * 2; K->stimme[r] = sum[q]; K->stimme[r + 1] = sum[q + 1]; } sum[q] = sum[q + 1] = 0; }
        }
        MemoryBarrier(); K->fertig = ende - M + hop; return true;
    }
};

static bool Gut(OrtStatus* s, const char* wo) { if (!s) return true; printf("fehler %s: %s\n", wo, A->GetErrorMessage(s)); fflush(stdout); A->ReleaseStatus(s); return false; }
static bool Laden(Trenner& T, const wchar_t* modell) {
    wchar_t p[MAX_PATH]; GetModuleFileNameW(NULL, p, MAX_PATH); std::wstring o(p); o = o.substr(0, o.find_last_of(L'\\') + 1); LoadLibraryW((o + L"DirectML.dll").c_str());
    HMODULE h = LoadLibraryW((o + L"onnxruntime.dll").c_str()); if (!h) { printf("fehler onnxruntime.dll fehlt\n"); return false; }
    A = ((const OrtApiBase*(*)())(void*)GetProcAddress(h, "OrtGetApiBase"))()->GetApi(ORT_API_VERSION); if (!A) { printf("fehler falsche Fassung von onnxruntime.dll\n"); return false; }
    OrtEnv* env; OrtSessionOptions* so; if (!Gut(A->CreateEnv(ORT_LOGGING_LEVEL_ERROR, "Klangtrenner", &env), "Umgebung") || !Gut(A->CreateSessionOptions(&so), "Optionen")) return false;
    Gut(A->DisableMemPattern(so), "Speicher"); Gut(A->SetSessionExecutionMode(so, ORT_SEQUENTIAL), "Reihenfolge");
    // Eigene Warteschlange mit hohem Vorrang, damit auch neben einem Spiel rechtzeitig gerechnet wird
    IDXGIFactory6* fab = nullptr; IDXGIAdapter1* ad = nullptr; ID3D12Device* dev = nullptr; ID3D12CommandQueue* q = nullptr; IDMLDevice* dml = nullptr; const OrtDmlApi* D = nullptr; char name[200] = "Grafikkarte";
    if (SUCCEEDED(CreateDXGIFactory1(__uuidof(IDXGIFactory6), (void**)&fab)) && SUCCEEDED(fab->EnumAdapterByGpuPreference(0, DXGI_GPU_PREFERENCE_HIGH_PERFORMANCE, __uuidof(IDXGIAdapter1), (void**)&ad))) { DXGI_ADAPTER_DESC1 de; ad->GetDesc1(&de); WideCharToMultiByte(CP_UTF8, 0, de.Description, -1, name, 200, 0, 0); }
    HMODULE hd = GetModuleHandleW(L"DirectML.dll"); typedef HRESULT (WINAPI *Neu)(ID3D12Device*, int, REFIID, void**); Neu neu = hd ? (Neu)(void*)GetProcAddress(hd, "DMLCreateDevice") : nullptr;
    static const GUID IID_Dml = { 0x6dbd6437, 0x96fd, 0x423f, { 0xa9, 0x8c, 0xae, 0x5e, 0x7c, 0x2a, 0x57, 0x3f } };
    if (!neu || FAILED(D3D12CreateDevice(ad, D3D_FEATURE_LEVEL_11_0, __uuidof(ID3D12Device), (void**)&dev))) { printf("fehler keine passende Grafikkarte\n"); return false; }
    D3D12_COMMAND_QUEUE_DESC qd = {}; qd.Type = D3D12_COMMAND_LIST_TYPE_COMPUTE; qd.Priority = D3D12_COMMAND_QUEUE_PRIORITY_HIGH; qd.Flags = D3D12_COMMAND_QUEUE_FLAG_DISABLE_GPU_TIMEOUT; if (FAILED(dev->CreateCommandQueue(&qd, __uuidof(ID3D12CommandQueue), (void**)&q))) { qd.Type = D3D12_COMMAND_LIST_TYPE_DIRECT; qd.Flags = D3D12_COMMAND_QUEUE_FLAG_NONE; dev->CreateCommandQueue(&qd, __uuidof(ID3D12CommandQueue), (void**)&q); }
    HRESULT hr = neu(dev, 0, IID_Dml, (void**)&dml); if (FAILED(hr) || !q) { printf("fehler DirectML %08lx\n", (unsigned long)hr); return false; }
    if (!Gut(A->GetExecutionProviderApi("DML", ORT_API_VERSION, (const void**)&D), "DirectML") || !Gut(D->SessionOptionsAppendExecutionProvider_DML1(so, dml, q), "Grafikkarte")) return false;
    if (!Gut(A->CreateSession(env, modell, so, &T.sess), "Modell") || !Gut(A->CreateCpuMemoryInfo(OrtArenaAllocator, OrtMemTypeDefault, &T.mi), "Speicher")) return false;
    OrtAllocator* al; char* c; A->GetAllocatorWithDefaultOptions(&al); Gut(A->SessionGetInputName(T.sess, 0, al, &c), "Eingang"); T.nEin = c; Gut(A->SessionGetOutputName(T.sess, 0, al, &c), "Ausgang"); T.nAus = c;
    T.Einrichten(48000); for (int i = 0; i < 6; i++) if (!T.Netz()) return false;
    LARGE_INTEGER f, a, b; QueryPerformanceFrequency(&f); QueryPerformanceCounter(&a); for (int i = 0; i < 5; i++) T.Netz(); QueryPerformanceCounter(&b); printf("bereit %.1f %s\n", 200.0 * (b.QuadPart - a.QuadPart) / f.QuadPart, name); fflush(stdout); return true;
}
static DWORD WINAPI Lesen(LPVOID) { char z[200]; while (fgets(z, 200, stdin)) { float a, b; if (z[0] == 'g' && sscanf(z + 1, "%f %f", &a, &b) == 2) { zielS = std::min(2.0f, std::max(0.0f, a)); zielR = std::min(2.0f, std::max(0.0f, b)); } } ExitProcess(0); return 0; }

int wmain(int argc, wchar_t** argv) {
    std::wstring modell = L"trenner.onnx", name = KT_NAME, ein, aus; int prate = 48000;
    for (int i = 1; i + 1 < argc; i++) { std::wstring s = argv[i]; if (s == L"--modell") modell = argv[++i]; else if (s == L"--name") name = argv[++i]; else if (s == L"--ein") ein = argv[++i]; else if (s == L"--aus") aus = argv[++i]; else if (s == L"--rate") prate = _wtoi(argv[++i]); }
    Trenner T; SetPriorityClass(GetCurrentProcess(), HIGH_PRIORITY_CLASS); timeBeginPeriod(1); PROCESS_POWER_THROTTLING_STATE ps = { 1, PROCESS_POWER_THROTTLING_EXECUTION_SPEED | 4, 0 }; SetProcessInformation(GetCurrentProcess(), ProcessPowerThrottling, &ps, sizeof ps);
    if (!Laden(T, modell.c_str())) { fflush(stdout); return 2; }
    if (!ein.empty()) {   // Probe an einer Datei (2 Kanäle, float), so schnell es geht
        KtSpeicher* K = (KtSpeicher*)calloc(1, sizeof(KtSpeicher)); FILE* f = _wfopen(ein.c_str(), L"rb"); vector<float> x; float b[4096]; size_t l; while ((l = fread(b, 4, 4096, f)) > 0) x.insert(x.end(), b, b + l); fclose(f); T.Einrichten(prate); int64_t len = x.size() / 2, geschrieben = 0, sch = SCHRITT * T.hop; vector<float> y(x.size(), 0); bool neu = true;
        for (int64_t e = sch; e < len + sch + T.M; e += sch) { for (int64_t p = e - sch; p < e; p++) for (int c = 0; c < 2; c++) K->ein[(p & (KT_RING - 1)) * 2 + c] = p < len ? x[p * 2 + c] : 0; T.Schritt(K, e, neu); neu = false; for (; geschrieben < std::min((int64_t)K->fertig, len); geschrieben++) for (int c = 0; c < 2; c++) y[geschrieben * 2 + c] = K->stimme[(geschrieben & (KT_RING - 1)) * 2 + c]; }
        f = _wfopen(aus.c_str(), L"wb"); fwrite(y.data(), 4, y.size(), f); fclose(f); return 0;
    }
    CreateThread(NULL, 0, Lesen, NULL, 0, NULL); KtSpeicher* K = nullptr; HANDLE karte = NULL; int64_t ende = 0; bool neu = true; int extra = 0, knapp = 0, spaet = 0; double msMittel = 0; uint64_t meldung = 0, knappZeit = 0; LARGE_INTEGER f, a, b; QueryPerformanceFrequency(&f);
    for (;;) {
        uint64_t t = GetTickCount64();
        if (!K) {
            karte = OpenFileMappingW(FILE_MAP_READ | FILE_MAP_WRITE, FALSE, name.c_str());
            if (!karte && name == KT_NAME) { HANDLE d = CreateFileW(KT_DATEI, GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE, NULL, OPEN_EXISTING, 0, NULL); if (d != INVALID_HANDLE_VALUE) { karte = CreateFileMappingW(d, NULL, PAGE_READWRITE, 0, 0, NULL); CloseHandle(d); } }
            if (karte) K = (KtSpeicher*)MapViewOfFile(karte, FILE_MAP_READ | FILE_MAP_WRITE, 0, 0, sizeof(KtSpeicher)); if (!K) { if (karte) CloseHandle(karte); Sleep(30); continue; }
            K->luecken = 0; K->bereit = 0; T.rate = 0; printf("verbunden\n"); fflush(stdout);
        }
        K->gStimme = zielS; K->gRest = zielR; K->herzRechner = t; int r = K->rate; if (r < 8000 || r > 200000) { Sleep(10); continue; }
        if (r != T.rate) { K->bereit = 0; T.Einrichten(r); extra = r * 40 / 1000; neu = true; K->verzug = (T.M - T.hop) + SCHRITT * T.hop + extra; K->rechnerRate = r; K->fertig = 0; }
        int64_t kopf = K->kopf, sch = SCHRITT * T.hop; MemoryBarrier(); K->bereit = 1;
        if (neu || kopf < ende - sch) { ende = (kopf / sch) * sch; if (!neu) { neu = true; } if (ende <= 0) ende = sch; }
        if (kopf < ende) { Sleep(t - K->herzModul > 1000 ? 15 : 1); if (t - meldung > 1000) { meldung = t; printf("stand %d %.1f %u %d %d\n", (int)(1000.0 * K->verzug / r), msMittel, K->luecken, (int)K->nass, (int)(t - K->herzModul < 1000)); fflush(stdout); } continue; }
        if (kopf - ende >= sch) { ende = (kopf / sch) * sch; neu = true; spaet++; }
        int64_t vorher = K->fertig; bool warNeu = neu; QueryPerformanceCounter(&a); if (!T.Schritt(K, ende, neu)) return 3; QueryPerformanceCounter(&b); double ms = 1000.0 * (b.QuadPart - a.QuadPart) / f.QuadPart; msMittel = msMittel ? msMittel * 0.95 + ms * 0.05 : ms; neu = false; ende += sch;
        // Wird es wiederholt knapp, bekommt die Rechnung mehr Zeit, höchstens 400 ms zusätzlich
        int64_t rest = vorher - (K->kopf - K->verzug); if (!warNeu && K->nass && rest < (int64_t)K->block + 160) { if (t - knappZeit > 10000) knapp = 0; knappZeit = t; if (++knapp >= 2 && extra < r * 400 / 1000) { extra += r * 25 / 1000; K->verzug = (T.M - T.hop) + sch + extra; knapp = 0; } }
    }
}
