# Baut Klangtrenner.exe und Klangtrenner.dll. Der C-Compiler (Zig) kommt bei Bedarf über uv, installiert wird nichts.
# Aufruf: powershell -ExecutionPolicy Bypass -File bauen.ps1 [-Ziel Ordner]
param([string]$Ziel)
$q = $PSScriptRoot; if (-not $Ziel) { $Ziel = Join-Path (Split-Path (Split-Path $q)) 'trenner' }; Set-Location $Ziel
$zig = 'run', '--no-project', '--with', 'ziglang==0.17.1', 'python', '-m', 'ziglang'
& uv @zig cc -O2 -target x86_64-windows-gnu -shared -s -o "$Ziel\Klangtrenner.dll" "$q\modul.c" -ladvapi32; if ($LASTEXITCODE) { exit 1 }
& uv @zig c++ -O3 -ffast-math -target x86_64-windows-gnu '-mcpu=x86_64_v3' -municode -s -w -I "$q\include" -o "$Ziel\Klangtrenner.exe" "$q\rechner.cpp" -ld3d12 -ldxgi -ldxguid -lwinmm; if ($LASTEXITCODE) { exit 1 }
Remove-Item "$Ziel\modul.lib", "$Ziel\Klangtrenner.lib" -ErrorAction SilentlyContinue
Write-Output 'Fertig.'
