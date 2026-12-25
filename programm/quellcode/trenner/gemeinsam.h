// Gemeinsamer Speicher zwischen dem Modul in der Tonkette (Windows-Audiodienst) und dem Rechner (Klangtrenner.exe)
#pragma once
#include <stdint.h>
#define KT_MAGIE 0x4B545232u
#define KT_RING (1 << 18)
#define KT_NAME L"Global\\Klangpult-Trenner"
#define KT_DATEI L"C:\\ProgramData\\Klangpult\\strom.bin"
typedef struct {
    volatile uint32_t magie, rate, block, verzug;      // Takt des Tons, größter Block, Verzögerung in Abtastwerten
    volatile int64_t kopf, fertig;                     // so viele Werte sind eingegangen, bis hierhin ist die Stimme berechnet
    volatile uint64_t herzModul, herzRechner;          // Lebenszeichen, GetTickCount64
    volatile uint32_t bereit, rechnerRate, luecken, nass;
    volatile float gStimme, gRest;                     // Pegel der Stimme und des Rests
    char frei[4096 - 72];
    float ein[2 * KT_RING], stimme[2 * KT_RING];
} KtSpeicher;
