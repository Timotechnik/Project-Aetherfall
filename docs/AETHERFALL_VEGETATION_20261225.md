# Ätherfall Vegetation Vollausbau (2026-12-25)

## Abdeckung
- Bäume (nur europäische Arten): Stieleiche, Rotbuche, Waldkiefer, Hainbuche, Birke über regionale Varianten; realistische Stämme/Rinde/Wurzeln, natürliche Verzweigungen, einzelne Blätter/Nadeln, unterschiedliche Kronenformen (`Assets/Scripts/World/VegetationGeometry.cs`).
- Blumen (heimische Wildblumen): Gänseblümchen, Kornblume, Wiesensalbei-artig, Klatschmohn, Butterblume/Dotterblume mit unterschiedlichen Höhen/Farben/Blütenformen.
- Sträucher: 3 Varianten (aufrecht/breit/beerig-blühend), unterschiedliche Größen, natürliche Verzweigungen, dichtes Blattwerk.
- Weitere Pflanzen: Farne, Kräuter (Schafgarbe-/Wegerich-artig), Moospolster, bodennaher Efeu, Uferpflanzen (Schilf/Rohrkolben-artig).
- Natürliche Verteilung: Wald/Lichtung/Wiese/Unterholz/Ufer über Noise-Patches, Shore-/Habitat-Checks; fließende Übergänge, keine Story/Movement-Änderung.
- Wind: `Vegetation.shader` nutzt Windstärke + Ast-/Blatt-Flattern + Spielerbewegungs-Interaktion (bestehender Kanal), blatt-/stammgewichtet.
- Boden/Wiese bleibt erhalten (vorheriger Stand c1494adb).

## Integration
- `WorldAtlas.BuildWildUndergrowth`: mischt Sträucher, Farne, Moose, Efeu, Kräuter, Wildblumen, Uferpflanzen zonen-/uferabhängig.
- `MeadowRenderer`: detaillierte Nahpatches + reduzierte Fernpatches (LOD/Budget), natürliche Blüten/Gras/Uferpflanzen-Verteilung.
- `WorldRenderRange`/LODGroups bleiben aktiv (Baum-LOD nah/fern, Patch-Radius/Budget nach Qualität).

## Prüfung (Unity, tatsächlich)
- Ressourcen vor Start: 11Gi RAM (8.4Gi verfügbar), 57G frei; keine laufenden Unity-Prozesse.
- EditMode: `xvfb-run -a /home/developer/Unity/Hub/Editor/6000.3.31f1/Editor/Unity -batchmode -nographics -projectPath <wt> -runTests -testPlatform EditMode -logFile Logs/editmode-veg4.log -quit` => Exit 0.
- Render-Capture (MainWorld + WorldAtlas.Build + MeadowRenderer): `Logs/veg-capture2.log` enthält `AETHERFALL_VEG_SHOT ...` und `AETHERFALL_VEG_CAPTURE_DONE`.
- Fix während Prüfung: C#-String-Escape-Compilefehler in `VegetationGeometry.cs` korrigiert; danach EditMode grün.

## Visuelle Nachweise
- `docs/evidence/aetherfall-vegetation-20261225/meadow_close.png`
- `docs/evidence/aetherfall-vegetation-20261225/meadow_flowers.png`
- `docs/evidence/aetherfall-vegetation-20261225/forest_wide.png`
- `docs/evidence/aetherfall-vegetation-20261225/forest_close.png`
- `docs/evidence/aetherfall-vegetation-20261225/shore_bank.png`

## Bau/Prüfung lokal
- `xvfb-run -a /home/developer/Unity/Hub/Editor/6000.3.31f1/Editor/Unity -batchmode -nographics -projectPath <repo> -runTests -testPlatform EditMode -logFile Logs/editmode.log -quit`
- Optional Build: `xvfb-run -a /home/developer/Unity/Hub/Editor/6000.3.31f1/Editor/Unity -batchmode -nographics -projectPath <repo> -quit -logFile Logs/build.log -buildLinux64 build/Aetherfall.x86_64`
