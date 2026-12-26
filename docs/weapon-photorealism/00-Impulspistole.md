# Impulspistole — visueller Bauplan
Status V2-VERFEINERT; TECHNISCHE PRÜFUNG VORHANDEN; ABNAHME OFFEN; WeaponStyle0; Basis b06cd8f13568819cd455a6e6932c5a49863ef0ee.
## Individuelles Designziel
Kompakte futuristische Außenhülle mit fließenden Übergängen, mattem Polymer, satiniertem Metall und dezenten cyanfarbenen Lichtflächen. Weicher digitaler Lichtimpuls, keine Hülsen.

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

## Individuelle Art Direction V2
Graphitgrau, dunkles Blau, dezentes Cyan. Kompakte, zusammenhängende Formensprache mit weichen Übergängen und kontrastierenden matten/glänzenden Außenflächen. Leuchtflächen wirken wie diffuse optische Materialien, nicht wie aufgesetzte Neonstreifen. Nahaufnahme der Polymerstruktur und des Übergangs zwischen Leuchtfläche und Gehäuse. In dunkler Umgebung darf das Gehäuse nicht vollständig verschwinden.

## Verbindlicher Qualitätsprozess V2

### A. Art Direction und Referenzen
- Erstelle ein Moodboard aus selbst erstellten oder ausdrücklich freigegebenen Referenzen für Material, Licht und fiktive Formensprache. Dokumentiere Herkunft und Rechte. Keine realen technischen Zeichnungen, Maße oder Funktionsmechanismen.
- Erstelle drei digitale Silhouettenstudien und zwei Materialvarianten. Bewerte Wiedererkennbarkeit, visuelle Kohärenz und Materialglaubwürdigkeit. Speichere die Auswahlbegründung.
- Vergleiche mit dem bisherigen Vibe-Render. Bewahre ihn unverändert als Baseline.

### B. Digitale Asset-Qualität
- Arbeite in Blender mit editierbaren Quelldateien, sinnvoll benannten Objektgruppen, reproduzierbaren Exporten und nichtdestruktiven Modellierungsschritten.
- Prüfe Oberflächennormalen, unbeabsichtigte Überlappungen, sichtbare Facettierung, Schattierungsfehler und harte Übergänge. Nutze eine konsistente visuelle Detailhierarchie; keine zufällige Dekoration zur Erhöhung der Objektzahl.
- Prüfe UV-Verzerrung mit Checker-Textur, Texturpadding bei Mipmaps und konsistente Texeldichte. Dokumentiere Mesh- und Texturstatistiken, ohne Polygonzahl als Qualitätsersatz zu verwenden.
- Bewahre hochauflösende Masterassets und separat abgeleitete Laufzeitassets. Keine realen Konstruktionsdaten oder funktionsfähigen Modelle.

### C. Materiallabor
- Prüfe jedes Material einzeln auf einer neutralen Testfläche unter weichem und hartem Licht. Albedo, Normal, Roughness, Metallic und AO einzeln visualisieren.
- Keine eingebrannten Glanzlichter im Albedo, keine Normalmap als Farbe, keine übertriebene Mikrostruktur, keine gleichmäßige Rauschverteilung. Rauheit und Gebrauchsspuren lokal variieren.
- Vergleiche neutrale, warme und kühle Beleuchtung. Materialidentität muss in allen drei Situationen erhalten bleiben.
- Dokumentiere Farbraum, Kanalpackung, Importparameter und Texturmanifest. 4K-Master sind Ziel, keine Behauptung über sichtbare Detailqualität.

### D. Reproduzierbare Bildprüfung
- Blender Cycles: neutrale Studioansicht, weiches Tageslicht, gerichtetes Streiflicht und dunkle Spielumgebung. Kamera, Belichtung, Farbmanagement, Renderparameter und Beleuchtung protokollieren.
- Je Beleuchtung mindestens eine Gesamtansicht; zusätzlich drei Perspektiven, zwei Nahaufnahmen und eine Silhouettenansicht. Originalauflösung 3840×2160; Objekt ausreichend groß im Bild, keine abgeschnittenen Bereiche.
- Unity: identische Asset-Version, vergleichbare Kamera und Lichtbedingungen. Side-by-side-Vergleich erstellen. Abweichungen nach Geometrie, Material, Shader, Farbmanagement oder Beleuchtung klassifizieren.
- Bestehende digitale Sichtanimationen als Bildsequenz oder kurzes Video prüfen. Keine Funktionsänderungen. Keine Comic-Sterne, opaken Partikelquadrate, Magenta-Shader oder ungewollte Überstrahlung.
- Bildhashes und Nicht-Leer-Prüfung sind technische Kontrollen, keine visuelle Abnahme.

### E. Bewertungsmatrix
Bewerte jede Kategorie von 0 bis 5: Silhouette/Formensprache, Oberflächenqualität, Materialglaubwürdigkeit, Beleuchtung, Detailkonsistenz, digitale Effekte, Unity-Übereinstimmung. 0 = fehlt, 1 = Platzhalter, 2 = deutlich stilisiert, 3 = brauchbar aber sichtbar künstlich, 4 = überzeugend realistisch, 5 = Referenzqualität. Ziel mindestens 4 in jeder Kategorie, keine kritischen sichtbaren Fehler. Bewertung mit konkreten Bildausschnitten begründen; endgültige Freigabe ausschließlich durch Projektbesitzer. Keine erfundenen Messwerte.

### F. Integration und Freigabe
- Gameplay- und Slot-Verträge unverändert; Regressionen für vorhandene Sichtanimationen, Inventar und Controller ausführen.
- Android-LOD und Texturkompression erst nach Freigabe der Mastergrafik. Speicher, Framezeiten und FPS auf echtem Zielgerät messen; fehlendes Gerät als offenen Gate dokumentieren.
- Lieferumfang: Blender-Quellen, Laufzeitassets, Texturen, Materialdefinitionen, Vergleichsbilder, Prüfprotokoll, Rechteinventur und Commit-Referenzen. Große Binärdateien nur über vorhandene geeignete Repository-Mechanismen; keine fremden Arbeitsstände überschreiben.
- Bei unzureichender Bildqualität gezielt nacharbeiten und erneut rendern. Keine Fertigmeldung aufgrund bestandener statischer Tests. Keine automatische Zusammenführung.

## V2-Umsetzung und Nachweise
- Editierbarer Blender-Master: `art/weapon-photorealism/blender/Weapon0_impulse-pistol.blend`; Unity-Export: `Assets/Resources/Weapons/Models/Weapon0.fbx`.
- Silhouetten- und Materialstudien: `docs/weapon-photorealism/studies/`; UV-/Materiallabor und Rendervergleiche: gleiches Verzeichnis.
- Die Sichtanimation und `MuzzleAnchor` bleiben erhalten; keine Änderung an `WeaponSystem`, Munition, Schaden oder Spiellogik.
- V2-Korrekturen: niedrig profilierte Visierform, Slide-Serrationen, recessed Panel-Nähte und Fasteners, reduzierte Normal-/Rauheitsvariation sowie bound-basierte Gesamtbild-Einpassung. Die groben Tarnflecken auf dem Receiver wurden durch die Metallic-Quelle identifiziert und durch nahezu konstante Metallic-Werte behoben; Albedo und Roughness tragen die lokale Abnutzung weiter.
- Bildnachweise: `renders/`, `studies/`, `uv/` und `comparisons/` unter `docs/weapon-photorealism/`; provisorische Bewertung und offene Gates in `QUALITY_REPORT.md`.
- Die finale visuelle Besitzerfreigabe sowie Android-Zielgerät-/FPS-Messung bleiben ausdrücklich offene Gates.
