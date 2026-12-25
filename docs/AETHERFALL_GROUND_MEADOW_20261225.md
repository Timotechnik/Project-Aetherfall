# Ätherfall Boden/Wiese Grafik-Update (2026-12-25)

## Änderungen
- `Assets/Scripts/Campaign/WorldAtlas.cs`: Bodenmaterial-Gewichte für Gras/Erde/Stein/Moos/Sediment mit Hang-, Feuchte-, Ufer-, Patch- und Mikro-Noise geglättet; Wiesenverteilung dichter/natürlicher (72x72 Jitter-Samples, variable Halmlängen/-farben, weniger Rasterlook) ohne Gameplay/Story/Movement-Änderung.
- `Assets/Scripts/Campaign/WorldAtlas.cs`: Unterwuchs-Platzierung mit zusätzlicher Patch-Variation und leicht angepassten Größen für natürlichere Cluster.
- `Assets/Scripts/Campaign/WorldAtlas.cs`: Regionale Bodenfarben mit feinerem Noise und sanfteren Übergängen.
- `Assets/Resources/GroundSurface.shader`: Feinere Mikro/Makro-Detail-Abtastung für Boden/Gras/Fels, natürlicheres Gras-/Erd-Farbmuster, weichere Rauheit/Occlusion für Grasbereiche.

## Bau/Prüfung
- Keine Unity-Ausführung in dieser Aufgabe (keine laufende Unity-Session erforderlich; reine Code/Shader-Änderung).
- Statische Prüfung: `git diff --stat` (nur Grafikdateien + diese Doku).
- Unity-Build lokal (wenn Unity verfügbar, ohne andere Unity-Tasks):
  - `"<Unity>" -batchmode -nographics -projectPath <repo> -quit -logFile -buildLinux64 build/Aetherfall.x86_64`
- Schneller Sichttest im Editor: Szene mit `WorldAtlas` laden, Kamera über Wiese/Waldküste bewegen; prüfen: weiche Materialübergänge, natürliche Grasflecken, keine Story/Movement-Änderung.
