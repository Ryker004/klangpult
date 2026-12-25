# „Nur Stimme“ und „Nur Instrumente“ einrichten

Diese Funktion ist hier **nicht fertig enthalten**. Der eigene Quelltext liegt in diesem Ordner, es fehlen drei fremde Dateien. Das neuronale Netz stammt aus dem Umfeld von Ultimate Vocal Remover und hat **keine eindeutige Lizenz**: MIT gilt dort nur für den Programmcode. Ob du es für dich lädst, entscheidest du selbst. Bitte nicht zusammen mit Klangpult weiterverbreiten.

Alles kommt nach `programm\trenner`:

| Datei | Woher |
|---|---|
| `onnxruntime.dll` | NuGet, `Microsoft.ML.OnnxRuntime.DirectML` 1.24.4, darin `runtimes/win-x64/native`. SHA256 `e7eedec6a6f26dc39dc948276a75ef6d2bee3fff944d874ceed0bbd3b97bff40` |
| `DirectML.dll` | NuGet, `Microsoft.AI.DirectML` 1.15.4, darin `bin/x64-win`, eigene Lizenz von Microsoft. SHA256 `9c9e6d822561c6c41b90e6994b3e8857cf1d66dbfb1e0c4c799c7c89b4e92da1` |
| `trenner.onnx` | Netz `UVR_MDXNET_1_9703.onnx` aus https://github.com/TRvlvr/model_repo/releases/tag/all_public_uvr_models, SHA256 `229ad3bb96a037e89d8ed86732d6d3675856e6a07c3e3f02896eac01ec7ee4be`, danach umgewandelt mit `modell_bauen.py` |
| `Klangtrenner.exe`, `Klangtrenner.dll` | aus dem Quelltext hier, `bauen.ps1` |

```powershell
uv run --no-project --with onnx==1.23.2 python modell_bauen.py UVR_MDXNET_1_9703.onnx ..\..\trenner\trenner.onnx
powershell -ExecutionPolicy Bypass -File bauen.ps1
```

Beides braucht `uv` (https://docs.astral.sh/uv/). Der Ordner `programm\trenner` muss vorher da sein. Danach `Einrichten.ps1 -Schritt pruefen` und `-Schritt installieren` wiederholen.
