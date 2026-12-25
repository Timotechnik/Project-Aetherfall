# Ätherfall PBR/Wasser/Beleuchtung – Stand 2026-12-25

Basis: `1a91835` (`review/aetherfall-ground-meadow-20261225`).

## Umgesetzt (Code, committed/pushed)
- `Assets/Resources/GroundSurface.shader`: CC0-adapted PBR-Albedo/Normal/Roughness/AO für Gras/Boden/Fels in Terrain-Materialpfad verdrahtet (proceduraler Detailanteil bleibt als Variation, keine 1:1-Texturübernahme).
- `Assets/Scripts/Campaign/WorldAtlas.cs`: lädt adaptierte PBR-Texturen (`Assets/Resources/PBR/*`) für Bodenmaterial.
- `Assets/Resources/SurfaceWater.shader`: Uferband/Foam-Übergang verstärkt (shore distance + Wind/Wellen), weichere Küsten-Transparenz/Farbe.
- `Assets/Scripts/World/DynamicWeatherAndZones.cs`: natürliche Außenraum-Ambientbeleuchtung (Trilight) + optional Custom-Reflection-Cubemap-Hook (`Resources/PBR/kloppenheim_06_puresky_2k`), ohne HDRI-Decode-Abhängigkeit im Runtime-Pfad.
- CC0-Quellen/Build-Nachweis bereits in `Tools/graphics/asset_manifest.json`, `Tools/graphics/asset_lock.json` (Poly Haven/ambientCG, CC0, SHA256 dokumentiert; Rohdownloads nach Generierung entfernt).

## Prüfungen
- Unity EditMode Batchmode (6000.3.31f1, xvfb): `exit 0` nach Änderungen (`Logs/editmode-pbr5.log` lokal im Lauf).
- Kein paralleler Unity-Lauf; Ressourcen vor Lauf geprüft.

## Offene Abnahme / Blocker
- 720p-Kontrollbilder und finale 3x4K-Aufnahmen (Wiese/Wald/Ufer) wurden in dieser Session nicht erzeugt: Unity Batchmode-Capture-Versuche im Headless-xvfb-Lauf endeten mit Segmentation Fault / nicht abgeschlossenem Capture-ExecuteMethod. Keine visuellen Artefakte konnten damit abschließend selbst geprüft werden.
- Spiel-/Gerätelaufzeitabnahme (PC/Android FPS/Qualitätsprofile) nicht durchgeführt.
