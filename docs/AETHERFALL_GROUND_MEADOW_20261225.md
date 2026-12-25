# Ätherfall Boden/Wiese Grafik-Update (2026-12-25)

## Änderungen
- `Assets/Scripts/Campaign/WorldAtlas.cs`: Bodenmaterial-Gewichte für Gras/Erde/Stein/Moos/Sediment mit Hang-, Feuchte-, Ufer-, Patch- und Mikro-Noise geglättet; Wiesenverteilung dichter/natürlicher (72x72 Jitter-Samples, variable Halmlängen/-farben, weniger Rasterlook) ohne Gameplay/Story/Movement-Änderung.
- `Assets/Scripts/Campaign/WorldAtlas.cs`: Unterwuchs-Platzierung mit zusätzlicher Patch-Variation und leicht angepassten Größen für natürlichere Cluster.
- `Assets/Scripts/Campaign/WorldAtlas.cs`: Regionale Bodenfarben mit feinerem Noise und sanfteren Übergängen.
- `Assets/Resources/GroundSurface.shader`: Feinere Mikro/Makro-Detail-Abtastung für Boden/Gras/Fels, natürlicheres Gras-/Erd-Farbmuster, weichere Rauheit/Occlusion für Grasbereiche.

## Prüfung (tatsächlich ausgeführt)
- Ressourcen vor Start: `Mem 11Gi total, 8.2Gi available`, `57G` frei auf `/`; keine laufenden Unity-Prozesse.
- Unity EditMode Batchmode: `xvfb-run -a /home/developer/Unity/Hub/Editor/6000.3.31f1/Editor/Unity -batchmode -nographics -projectPath <worktree> -runTests -testPlatform EditMode -logFile Logs/editmode3.log -quit` => Exit 0 (`Exiting batchmode successfully now!`).
- Echter Render-Nachweis (Unity Batchmode, `MainWorld` + `WorldAtlas.Build` + `MeadowRenderer`): `Logs/capture7.log` enthält `AETHERFALL_CAPTURE_SHOT ground_close/mid/wide` und `AETHERFALL_CAPTURE_DONE`.
- Gefundener/fixter Fehler: doppelte lokale Variable `slope` in `WorldAtlas.cs` (CS0128) beim ersten Unity-Testlauf; behoben, danach EditMode grün.
- Visuelle Nachweise: `docs/evidence/aetherfall-ground-meadow-20261225/ground_close.png`, `ground_mid.png`, `ground_wide.png`.

## Bau/Prüfung lokal
- Unity-Build lokal (wenn gewünscht, ohne andere Unity-Tasks):
  - `xvfb-run -a /home/developer/Unity/Hub/Editor/6000.3.31f1/Editor/Unity -batchmode -nographics -projectPath <repo> -quit -logFile Logs/build.log -buildLinux64 build/Aetherfall.x86_64`
- Sichttest im Editor: Szene `MainWorld` laden, Kamera über Wiese/Waldküste bewegen; prüfen: weiche Materialübergänge, natürliche Grasflecken, keine Story/Movement-Änderung.
