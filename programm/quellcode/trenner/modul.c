// Klangtrenner.dll: kleines VST2-Modul für Equalizer APO. Es reicht den Ton an Klangtrenner.exe weiter und mischt Stimme und Rest neu.
// Rechnet selbst nichts Schweres, damit der Windows-Audiodienst nie warten muss. Fehlt der Rechner, läuft der Ton unverändert durch.
#include <windows.h>
#include <sddl.h>
#include <string.h>
#include "gemeinsam.h"
typedef struct AEffect AEffect;
typedef intptr_t (*Verteiler)(AEffect*, int32_t, int32_t, intptr_t, void*, float);
typedef void (*Lauf)(AEffect*, float**, float**, int32_t);
struct AEffect { int32_t magic; Verteiler dispatcher; Lauf process; void (*setParameter)(AEffect*, int32_t, float); float (*getParameter)(AEffect*, int32_t);
    int32_t numPrograms, numParams, numInputs, numOutputs, flags; intptr_t r1, r2; int32_t initialDelay, q1, q2; float ioRatio; void *object, *user; int32_t uniqueID, version; Lauf processReplacing; void* processDouble; char future[56]; };

typedef struct { int64_t pos, start; int32_t d; int nass; float gs, gr, da; } Zustand;
typedef struct { AEffect e; Zustand z; int erst; } Modul;
static KtSpeicher* K; static HANDLE karte = NULL, datei = INVALID_HANDLE_VALUE;
// Beim Umstellen des Equalizers laufen für 10 ms altes und neues Modul nebeneinander. Das neue übernimmt den Stand des alten.
static Zustand vorBlock; static Modul* besitzer; static uint64_t zuletzt; static int32_t rate = 48000;

static void Oeffnen(void) {
    wchar_t name[200]; if (!GetEnvironmentVariableW(L"KLANGTRENNER_NAME", name, 200)) wcscpy(name, KT_NAME);
    SECURITY_ATTRIBUTES sa = { sizeof sa, NULL, FALSE };
    ConvertStringSecurityDescriptorToSecurityDescriptorW(L"D:(A;;GA;;;SY)(A;;GA;;;LS)(A;;GA;;;BA)(A;;GA;;;IU)", SDDL_REVISION_1, &sa.lpSecurityDescriptor, NULL);
    karte = CreateFileMappingW(INVALID_HANDLE_VALUE, &sa, PAGE_READWRITE, 0, sizeof(KtSpeicher), name);
    if (!karte) { datei = CreateFileW(KT_DATEI, GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE, NULL, OPEN_ALWAYS, FILE_ATTRIBUTE_TEMPORARY, NULL); if (datei != INVALID_HANDLE_VALUE) karte = CreateFileMappingW(datei, NULL, PAGE_READWRITE, 0, sizeof(KtSpeicher), NULL); }
    if (sa.lpSecurityDescriptor) LocalFree(sa.lpSecurityDescriptor);
    if (karte) K = (KtSpeicher*)MapViewOfFile(karte, FILE_MAP_READ | FILE_MAP_WRITE, 0, 0, sizeof(KtSpeicher));
    if (K && K->magie != KT_MAGIE) { memset(K, 0, sizeof(KtSpeicher)); MemoryBarrier(); K->magie = KT_MAGIE; }
}

static void Nass(const Zustand* z, int64_t p, int32_t d, int64_t fertig, float gs, float gr, float da, float* l, float* r) {
    int64_t q = p - d; if (q < z->start || q >= fertig || q < 0) { *l = *r = 0; return; }
    uint32_t i = (uint32_t)(q & (KT_RING - 1)) * 2; float vl = K->stimme[i], vr = K->stimme[i + 1];
    *l = da * (gr * K->ein[i] + (gs - gr) * vl); *r = da * (gr * K->ein[i + 1] + (gs - gr) * vr);
}

static void Rechne(AEffect* e, float** ein, float** aus, int32_t n) {
    Modul* m = (Modul*)e->object; Zustand* z = &m->z; uint64_t t = GetTickCount64(); int i;
    if (n <= 0) return;
    if (!K || n > KT_RING / 16) { if (ein[0] != aus[0]) memcpy(aus[0], ein[0], n * 4); if (ein[1] != aus[1]) memcpy(aus[1], ein[1], n * 4); return; }
    int pause = t - zuletzt > 250;
    if (m->erst || pause) {
        if (!pause && besitzer != m && vorBlock.pos + n == K->kopf) *z = vorBlock;          // gleicher Block, den das alte Modul eben hatte
        else { int nass = pause ? 0 : vorBlock.nass; if (!pause) *z = vorBlock; z->pos = K->kopf; if (pause) { z->start = z->pos; z->nass = 0; z->d = 0; z->da = 0; } else z->nass = nass; }
        z->gs = K->gStimme; z->gr = K->gRest; m->erst = 0;
    }
    zuletzt = t; vorBlock = *z; besitzer = m; int64_t p = z->pos;
    if (p + n > K->kopf) {
        for (i = 0; i < n; i++) { uint32_t j = (uint32_t)((p + i) & (KT_RING - 1)) * 2; K->ein[j] = ein[0][i]; K->ein[j + 1] = ein[1][i]; }
        if (K->rate != (uint32_t)rate) K->rate = rate; if (K->block < (uint32_t)n) K->block = n; MemoryBarrier(); K->kopf = p + n;
    }
    K->herzModul = t; z->pos = p + n;
    int da = K->bereit && t - K->herzRechner < 1500 && K->verzug && K->rechnerRate == (uint32_t)rate; int64_t fertig = K->fertig; MemoryBarrier();
    int rampe = n < 256 ? n : 256; float zs = K->gStimme, zr = K->gRest, k = 1.0f / (0.012f * rate);
    if (!z->nass) {
        if (!da) { for (i = 0; i < n; i++) { float l = ein[0][i], r = ein[1][i]; aus[0][i] = l; aus[1][i] = r; } K->nass = 0; return; }
        // Umschalten: das Original blendet aus, danach geht es nach der Rechenzeit genau an dieser Stelle weiter
        for (i = 0; i < n; i++) { float a = i < rampe ? 1.0f - (float)i / rampe : 0; aus[0][i] = ein[0][i] * a; aus[1][i] = ein[1][i] * a; }
        z->nass = 1; z->start = p + rampe / 2; z->d = K->verzug; z->da = 0; z->gs = zs; z->gr = zr; K->nass = 1; return;
    }
    int32_t dn = da ? (int32_t)K->verzug : z->d; int wechsel = dn != z->d;
    for (i = 0; i < n; i++) {
        float l, r, l2, r2; z->gs += k * (zs - z->gs); z->gr += k * (zr - z->gr);
        // Reicht die Rechnung nicht, blendet der Ton sanft aus statt zu knacken
        float frei = (float)(fertig - (p + i - dn)) / 128.0f; float war = z->da; z->da += 1.0f / 256; if (z->da > frei) z->da = frei; if (z->da > 1) z->da = 1; if (z->da < 0) z->da = 0;
        if (war > 0 && z->da <= 0 && p + i - dn > z->start + 512) K->luecken++;
        Nass(z, p + i, dn, fertig, z->gs, z->gr, z->da, &l, &r);
        if (wechsel) { float a = (float)(i + 1) / n; Nass(z, p + i, z->d, fertig, z->gs, z->gr, z->da, &l2, &r2); l = a * l + (1 - a) * l2; r = a * r + (1 - a) * r2; }
        if (!da) { float a = i < rampe ? (float)i / rampe : 1; l = l * (1 - a) + ein[0][i] * a; r = r * (1 - a) + ein[1][i] * a; }
        aus[0][i] = l; aus[1][i] = r;
    }
    z->d = dn; if (!da) { z->nass = 0; z->da = 0; } K->nass = z->nass;
}
static void Dazu(AEffect* e, float** ein, float** aus, int32_t n) { Rechne(e, ein, aus, n); }
static void Setzen(AEffect* e, int32_t i, float w) { (void)e; (void)i; (void)w; }
static float Holen(AEffect* e, int32_t i) { (void)e; (void)i; return 0; }
static intptr_t Verteile(AEffect* e, int32_t was, int32_t i, intptr_t w, void* p, float o) {
    (void)i; (void)w;
    switch (was) {
        case 1: if (besitzer == e->object) besitzer = NULL; HeapFree(GetProcessHeap(), 0, e->object); return 1;
        case 10: if (o > 7999) rate = (int32_t)(o + 0.5f); return 1;
        case 45: case 48: if (p) strcpy((char*)p, "Klangtrenner"); return 1;
        case 47: if (p) strcpy((char*)p, "Klangpult"); return 1;
        case 58: return 2400;
    }
    return 0;
}
__declspec(dllexport) AEffect* VSTPluginMain(void* host) {
    (void)host; if (!K) Oeffnen(); Modul* m = (Modul*)HeapAlloc(GetProcessHeap(), HEAP_ZERO_MEMORY, sizeof(Modul)); if (!m) return NULL;
    AEffect* e = &m->e; e->magic = 0x56737450; e->dispatcher = Verteile; e->process = Dazu; e->processReplacing = Rechne; e->setParameter = Setzen; e->getParameter = Holen;
    e->numPrograms = 1; e->numInputs = e->numOutputs = 2; e->flags = 1 << 4; e->ioRatio = 1; e->object = m; e->uniqueID = 0x4B54524E; e->version = 100; m->erst = 1; return e;
}
BOOL WINAPI DllMain(HINSTANCE h, DWORD grund, LPVOID r) { if (grund == DLL_PROCESS_ATTACH) DisableThreadLibraryCalls(h); if (grund == DLL_PROCESS_DETACH && !r) { if (K) UnmapViewOfFile(K); if (karte) CloseHandle(karte); if (datei != INVALID_HANDLE_VALUE) CloseHandle(datei); } return TRUE; }
