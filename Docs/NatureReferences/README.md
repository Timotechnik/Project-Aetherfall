# Project Aetherfall – Nature & Environment references

Stand: 03.12.2026. Vom Betreiber bereitgestellte zehn PDF-Entwürfe für die Natur-, Grafik- und Audioentwicklung. Diese Ablage ist eine Referenz, keine bereits implementierte oder freigegebene Unity-Funktion.

## Referenzindex

| Nr. | Original-PDF | Seiten | Inhalt / vorgesehene Dateien | Textfassung |
|---|---|---:|---|---|
| 1 | realistic_broadleaf_tree.pdf | 6 | Blender 4.x: prozeduraler Eichenbaum, Wurzelanläufe, Astwerk, PBR-Rinde, Blätter, GLB-Export; generate_realistic_oak.py | [Text](Extracted/realistic_broadleaf_tree.txt) |
| 2 | unity_realistic_broadleaf_tree.pdf | 9 | Unity-Eiche, Prefab, PBR-Texturen, LOD0–LOD2; Assets/Editor/RealisticBroadleafTreeUnity.cs | [Text](Extracted/unity_realistic_broadleaf_tree.txt) |
| 3 | unity_realistic_meadow.pdf | 8 | Wiesenboden, Gras, Klee, Wildblumen, LOD; Assets/Editor/RealisticMeadowGeneratorUnity.cs (Grundfassung) | [Text](Extracted/unity_realistic_meadow.txt) |
| 4 | unity_meadow_wind_shader.pdf | 5 | URP-Wind, Transluzenz, Spielerinteraktion; Assets/Shaders/RealisticMeadowWindURP.shader und Assets/Scripts/MeadowWindPlayerInteractor.cs | [Text](Extracted/unity_meadow_wind_shader.txt) |
| 5 | unity_meadow_auto_wind.pdf | 10 | Überarbeiteter Wiesen-Generator mit automatischer Windmaterial-Zuweisung und UV-Höhenkodierung; Assets/Editor/RealisticMeadowGeneratorUnity.cs | [Text](Extracted/unity_meadow_auto_wind.txt) |
| 6 | unity_terrain_scatterer.pdf | 6 | Ökologische Baum-/Wiesenverteilung, Höhen-/Hangfilter und Instancing; Assets/Editor/RealisticTerrainScattererUnity.cs | [Text](Extracted/unity_terrain_scatterer.txt) |
| 7 | unity_terrain_and_brush.pdf | 7 | Prozedurales Relief, Bachbett, vier Bodenlayer, Scene-View-Pinsel; Assets/Editor/ProceduralTerrainAndBrushTool.cs | [Text](Extracted/unity_terrain_and_brush.txt) |
| 8 | unity_water_and_atmosphere.pdf | 6 | URP-Bachwasser, Himmel, Nebel, Beleuchtung; Assets/Shaders/RealisticStreamWaterURP.shader und Assets/Editor/NatureWaterAndAtmosphereTool.cs | [Text](Extracted/unity_water_and_atmosphere.txt) |
| 9 | unity_day_night_ambient_audio.pdf | 6 | Tag-/Nacht-Zyklus und prozedurales 3D-Natur-Audio; Assets/Scripts/NatureDayNightAndAudioController.cs | [Text](Extracted/unity_day_night_ambient_audio.txt) |
| 10 | unity_weather_and_explorer.pdf | 8 | Wetter, Regen, Gewitter, Erkundungscontroller, Untergrund-Schrittgeräusche; Assets/Scripts/NatureWeatherAndPlayerController.cs | [Text](Extracted/unity_weather_and_explorer.txt) |

Gesamt: 71 Seiten. Alle zehn Textfassungen enthalten die extrahierten PDF-Seiten einschließlich der darin abgedruckten Codebeispiele. PDF-typische Zeilenumbrüche, Seitenmarker und Fußzeilen können enthalten sein. Nicht unmittelbar als kompilierbare Quelldateien behandeln. Grafiken/Originallayout sind in den Textfassungen nicht enthalten. Die unveränderten Original-PDFs sind separat unter `Originals/` nachzutragen; die SHA-256-Prüfliste liegt in `original-pdf-sha256.txt`.

## Hinweise für spätere Integration (keine Implementierungsfreigabe)

- Unity- und Blender-Baumgenerator sind alternative bzw. ergänzende Asset-Erzeugungswege. Keine unkontrollierten Duplikate im Spiel.
- Die beiden Wiesen-Dokumente enthalten eine Grundfassung und eine aktualisierte Fassung mit identischem C#-Zieldateinamen. Nicht beide gleichnamigen Klassen in Assets kopieren. Änderungen gezielt vergleichen; Wind-Shader und Interaktor berücksichtigen.
- Gelände/Vegetation: zuerst bestehende Welt- und Biomschnittstellen prüfen, dann Terrain, Baum-/Wiesenprefabs und Scatterer verbinden. Die in den Entwürfen genannten Prefab-Pfade gegeneinander prüfen.
- Wasser, Atmosphäre, Tageszeit und Wetter mit vorhandener Beleuchtung und Umgebung abgleichen; URP-Einstellungen und Depth-/Opaque-Texture-Voraussetzungen prüfen. Erkundungscontroller und Audio nicht parallel zu bereits vorhandenen Spielersystemen blind aktivieren.
- Alle Codebeispiele zunächst auf Kompatibilität, Syntax, Performance und Projektarchitektur prüfen. Die angegebenen Eigenschaften sind Beschreibungen der Entwürfe, keine durch dieses Archiv erbrachten Testergebnisse.
- Bestehende Spielcodes, Story, Map, Projektkonfiguration und laufende Agentenaufträge unverändert lassen. Diese Archivierung löst keinen Build aus. Nachfolgende Integration ist gesonderte Arbeit.
