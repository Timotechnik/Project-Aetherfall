# Sturmgewehr — visueller Bauplan
Status OFFEN; WeaponStyle1; Basis b06cd8f13568819cd455a6e6932c5a49863ef0ee.
## Individuelles Designziel
Eigenständige langgestreckte Silhouette, differenzierte matte und satinierte Außenflächen, glaubwürdige Glasoptik, lokale Kantenabnutzung. Bestehende digitale Rauch-, Licht- und Hülseneffekte prüfen.

## Produktionsplan
- Nur nicht funktionsfähige digitale Außenmodelle; keine realen Konstruktionsmaße, Innenmechanik oder Fertigungsdaten. Gameplay unverändert.
- Vorher-Bilder und bestehende Slot-Anker sichern. Drei Blender-Silhouettenentwürfe und Materialstudien erstellen; besten Entwurf dokumentieren.
- High-Poly-Außenmodell mit sauberen Rundungen, Normalen und zusammenhängenden Formflächen erstellen. Optimiertes Render-Mesh mit sauberer Topologie, UV-Padding und konsistenter Texeldichte ableiten; Details backen.
- Individuelle 4096² Albedo, Normal, Roughness, Metallic und AO erstellen. Albedo sRGB ohne eingebrannte Beleuchtung; Datenmaps linear. Lokale Gebrauchsspuren statt gleichförmigem Rauschen. Unity-Mastermaps anhand der tatsächlichen Pipeline prüfen.
- Blender-Cycles-Render mit neutralem Studiolicht und HDRI erstellen; Unity-Vergleich mit gleicher Kamera und vergleichbarer Beleuchtung. Je drei Ansichten, zwei Nahaufnahmen und vorhandene Idle/Reload/Fire-Zustände in 3840×2160 dokumentieren.
- Bestehende Sichtanker und Animationen integrieren; keine Änderungen an WeaponSystem, Schaden, Munition oder Spiellogik. Echte Gameplay-Captures und Regressionen ausführen.
- LOD, Texturkompression, RAM und FPS auf Android prüfen; Masterassets unverändert erhalten. Qualität vor Optimierung.
## Abnahme
Keine groben Primitivübergänge, unbeabsichtigten Durchdringungen, UV-Nähte, fehlenden Shader oder opaken Partikelquadrate. Projektbesitzer muss visuelle Qualität bestätigen; Auflösung und Hash allein reichen nicht. Blender-Quellen, Exporte, Texturmanifest, Renderbilder, Lizenznachweise und Prüfberichte sichern. Android-Test und Rechtefreigabe bleiben offen bis zum Nachweis. Regelmäßig committen, kein automatischer Merge.
