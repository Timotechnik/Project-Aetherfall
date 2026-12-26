# Freebuff – Bauplan V00–V08: echte Ätherfall-Bilder nach Main-Konsolidierung

**Datum:** 26.12.2026 · **Auftrag:** [Issue #39](https://github.com/Timotechnik/Project-Aetherfall/issues/39) · **Ausführender:** bestehende Freebuff-Sitzung, kein Agentenstart durch diesen Plan.

## Ziel und Grenzen

Zeige Timo, wie die **tatsächlich integrierte spielbare MainWorld** jetzt aussieht. Ausgangspunkt ist der geprüfte Implementierungscommit `fa4d674eb2258399c61212fff62b925caa711d12` oder ein nachweislich neuerer kompatibler Main-Stand. Der Dokumentationscommit dieses Bauplans zählt nicht als Grafikänderung. Erst prüfe, dann rendere und sichere. Alte Dateien aus `Assets/Resources/ControlImages/` und alten Capture-Ordnern sind nur Vergleichsmaterial, niemals neue Evidenz. Es geht um Bilder und notwendige Korrekturen am Capture bzw. nachweisbaren Integrationsfehlern, nicht um einen neuen Weltbau, APK, Video oder Hardware-Benchmarks. Qualität vor Schönfärberei.

## V00 – Arbeitsumgebung sichern

1. Im vorhandenen Projekt `/home/developer/development/grafikprojekt/Project-Aetherfall` arbeiten, nicht unnötig neu klonen. Zuerst lesend:
   ```bash
   cd /home/developer/development/grafikprojekt/Project-Aetherfall
   df -h . /tmp
   df -i . /tmp
   free -h
   git status --short --branch
   git remote -v
   git fetch origin --prune
   git log -5 --oneline origin/main
   git branch -r --no-merged origin/main
   pgrep -af 'Unity|Xvfb' || :
   ```
2. Laufende Entwicklungsarbeiten und offene PRs abgleichen. Relevante neue Commits inhaltlich prüfen; keine fremden uncommitteten Dateien staschen, löschen, überschreiben oder mitrendern. Bei sauberem Checkout aktuellen Main per Fast-Forward laden; sonst isolierten Worktree nur bei Bedarf und ausreichendem Speicher verwenden. Kein Force-Push. Arbeitskopie/Worktree eindeutig dokumentieren.
3. Nur eine Unity-Instanz für diesen Auftrag; keine fremden Prozesse beenden (insbesondere kein globales `pkill -f Unity`). Wenn Unity bereits von einem anderen Auftrag genutzt wird, zunächst Referenzmatrix und alle anderen Vorbereitungsschritte erledigen. Keine willkürlichen Zeit- oder Speichergrenzen; keine mehrstündigen Aufträge ohne ausdrückliche Zustimmung. Rechen-, Disk- und Renderbudget anhand der tatsächlichen Maschine abschätzen. Keine neuen Agenten oder kostenpflichtigen Ressourcen.
4. `ProjectSettings/ProjectVersion.txt` verlangt Unity 6000.3.31f1. Installationspfad, Lizenz, Grafikbackend (GPU oder Software), freier Speicher und Editor-Ausführung prüfen. Keine Version stillschweigend wechseln.

## V01 – Referenzen und tatsächlich integrierte Codes prüfen (vor dem Rendern)

1. Lies `docs/MAIN-CONSOLIDATION-AUDIT-20261226.md`, `Docs/NatureReferences/README.md`, sämtliche zehn Dateien in `Docs/NatureReferences/Extracted/` und die zugehörigen aktiven Baupläne/Issues #17–24, #32, #35, #38 mit den jüngsten Entscheidungen. Original-PDFs sind im bekannten Main nicht enthalten; falls die Betreiberdateien autorisiert lokal vorliegen, SHA256 mit `original-pdf-sha256.txt` vergleichen und auch die visuellen Vorlagen lesen. Wenn nicht vorhanden: ausdrücklich ORIGINAL_PDF_NOT_AVAILABLE. Keine nicht zugänglichen Bilder erfinden.
2. Erstelle `reference-matrix.md`: je Referenz: Dateiname/Seiten, Sollmerkmale, tatsächliche produktive Datei/Klasse/Shader, Laufzeit-Anbindung, Bild-ID, sichtbarer Ist-Befund/Abweichung, Status PASS/FAIL/NOT_RUN. Nicht einfach Codebeispiele aus PDFs in Assets kopieren: sie können veraltet sein. Vorhandene Systeme verwenden.
3. Kontrolliere in der realen Szene die wiederhergestellte Sechs-Arten-Wiese inklusive UV3/Wind, acht Vegetationsarten, neun PBR-Layer (Albedo+Roughness, Normal+Height+AO), Bodenklumpen 24×3 LOD, Waldarten (ausschließlich europäische), Fels, Straßen, Ufer, Wasser, Tageslicht/Nebel. Prüfe, dass `GroundSurface`, `GroundRoad`, `GroundClutter` die richtigen PBR-Daten nutzen. Der separate alte Sieben-Layer-Editor-Referenzshader ist nicht der Produktionsshader. Aktive Figuren-/Animations-/Gameplay-Anbindung nur prüfen, nicht stillschweigend ersetzen.
4. Keine Fotorealismusbehauptung nur aufgrund von Code oder 4K-Auflösung. Wenn ein Merkmal sichtbar nicht erreicht ist, dokumentieren; rein visuelle Qualitätsverbesserungen sind anderer Auftrag.

## V02 – Reproduzierbaren Renderlauf vorbereiten

Alle Ausgabedateien in einem neuen, leeren Ordner außerhalb von Assets. Nicht den alten Ordner löschen. Beispiel (aus dem sauberen Arbeitscheckout ausführen, Pfad prüfen):

```bash
set -euo pipefail
PROJECT="$(pwd -P)"
SHA="$(git rev-parse HEAD)"
test "$SHA" = "$(git rev-parse origin/main)"
test -z "$(git status --porcelain --untracked-files=normal)"
UNITY=/home/developer/Unity/Hub/Editor/6000.3.31f1/Editor/Unity
test -x "$UNITY"
STAMP="$(date -u +%Y%m%dT%H%M%SZ)"
RUN="$(mktemp -d "/tmp/aetherfall-fb39-${SHA:0:12}-${STAMP}-XXXXXX")"
mkdir -p "$RUN/world" "$RUN/details" "$RUN/previews"
printf '%s\n' "$SHA" > "$RUN/source-commit.txt"
printf '%s\n' "$RUN"
export AETHERFALL_CAPTURE_COMMIT="$SHA"
export AETHERFALL_CAPTURE_DIRECTORY="$RUN/world"
```

Wenn eine notwendige Korrektur vorgenommen wurde, erst vollständig integrieren, committen und auf GitHub Main verifizieren; dann SHA neu ermitteln und einen frischen Run anlegen. Nur die tatsächlich gerenderte Quellcode-ID verwenden. Dokumentations-/Evidenzcommit darf danach folgen, ohne den Render-SHA nachträglich umzuschreiben. Generierte Unity-Dateien und Abhängigkeiten inventarisieren; bei unbeabsichtigter Produktionsänderung nicht als sauberer Referenzlauf ausgeben.

## V03 – Echte vollständige Welt rendern

Bestehender Einstieg `Assets/Editor/ProjectBuilder.cs`: `Aetherfall.Editor.ProjectBuilder.CaptureCompleteWorld`. Er generiert die produktive MainWorld, führt `WorldSurfaceRegressionChecks.Run()` und Shaderprüfung aus, lädt die Szene und wechselt in Playmode. Er beendet den Editor selbst nach dem vollständigen Lauf.

```bash
set +e
xvfb-run -a "$UNITY" -batchmode \
  -projectPath "$PROJECT" \
  -executeMethod Aetherfall.Editor.ProjectBuilder.CaptureCompleteWorld \
  -logFile "$RUN/unity-world.log"
RC=$?
set -e
printf '%s\n' "$RC" > "$RUN/world-exit-code.txt"
test "$RC" -eq 0
python3 Tools/verify_complete_world_preview.py "$RUN/world" --commit "$SHA" \
  | tee "$RUN/verify-world.log"
```

**Wichtig:** kein `-quit` (würde vor asynchronem Capture abschalten), kein `-nographics` (keine Render-Hardware), kein Abbruch nach 7, 8 oder 9 gefundenen PNGs. Auf regulären Unity-Exit und fertiges Manifest warten. Bei Agenten-Tool-Timeout den einen Prozess in einer bestehenden autorisierten Shell überwachen (PID/Log/Prozessstatus), nicht einen zweiten starten. Bei Fortschritt weiterlaufen lassen, keine künstliche Wartezeit. Alle 10–30 Minuten kurzen belegten Status melden. Keine fremden Prozesse terminieren. Bei nachgewiesenem Stillstand den konkreten eigenen Prozess sicher beenden, Grund erfassen und reparieren.

**Verpflichtende Originale 3840×2160:**

| ID | Name im bestehenden Capture | Motiv |
|---|---|---|
| 01–05 | world-region-00-4k.png bis world-region-04-4k.png | Alle fünf Regionen mit realer Wiesenvegetation |
| 06 | world-forest-4k.png | Europäischer Wald, Baumkronen, Rinde, Unterwuchs |
| 07 | world-rocks-4k.png | Felsen, Schichtung und Einbettung |
| 08 | world-road-4k.png | Straße, Randstreifen, Übergang zu Gelände |
| 09 | world-water-4k.png | Ufer und Wasser, Kamera auf trockenem Land |

Zusätzlich zwingend: `complete-world-preview.json`, `complete-world-coverage.json`, `SHA256SUMS`, `WORLD_COVERAGE_PASS`, `COMPLETE_WORLD_PREVIEW_PASS`, Verifier `COMPLETE_WORLD_EVIDENCE_PASS`. Der bestehende Verifier prüft neun 4K-PNGs inklusive CRC/Scanlines/Hashes, 80 Sektoren, alle geeigneten Zellen und Baumarten. Keine Anforderungen entfernen, nur fachlich nachweisbare Testinkonsistenzen mit Geometrie-/Verhaltensbeleg korrigieren. Compiler-/Shaderfehler, Exceptions, Exitcode ungleich 0 oder fehlende Evidenz sind kein PASS.

## V04 – Vier zusätzliche tatsächliche Spielansichten

Erzeugung ebenfalls in der echten MainWorld, aus demselben Quellcommit. Bestehende Kamera-/Streamingfunktionen wiederverwenden (insbesondere `CaptureViewWithoutViewmodel`, `PrepareWorldCamera` und bei Third-Person die produktive Spielerkamera). Falls der normale Capture diese Motive nicht bietet, einen kleinen Editor-only fokussierten Capture-Einstieg ergänzen, ohne zusätzliche Gameplay-Systeme zu bauen. Über normalen Playmode/Bootstrap gehen; keine isolierte Demo/Studio-Szene. Separates Verzeichnis `details/`, damit der 9er-Verifier unverändert bleibt. Keine komplette, unverhältnismäßig große Gameplay-/Wildlife-Testsequenz nur für vier Bilder starten.

| Datei | Inhalt und Kameraposition |
|---|---|
| detail-ground.png | 0,30 m über realem Boden: Erde, einzelne Bodenklumpen, Grasnarbe, Übergang zu Kies; 4K sofern Ressourcen zulassen, mindestens nativ 1280×720 |
| detail-meadow.png | 1,65 m über Boden, normale Blickrichtung, FOV 60°: dichte Wiese, Kräuter, Blüten, natürliche Farbvariation und Tiefenstaffelung |
| detail-third-person.png | Spielbare Figur in Third-Person, vollständig sichtbar, echte aktive Welt; Lyra nur dann benennen, wenn tatsächlich Lyra integriert ist; keine erfundene Figur |
| detail-shore.png | 1,65 m über trockenem Ufer, Wasserlinie, Ufervegetation und Reflexion im realen Tageslicht |

Je Aufnahme Kamera-Weltkoordinaten, Rotation, FOV, Seed (oder deterministische Seed-Policy), Tageszeit, Wetter, Auflösung, Szene, aktiven Renderer und sichtbare Assetfamilien protokollieren. Kein Blick unter Wasser; keine Kamerakollision, keine schwebende Perspektive, keine unsichtbaren LODs. Kein nachträgliches Hinzufügen von Grafik. Falls eine Ansicht wegen real fehlender Figur/Runtime-Integration nicht möglich ist, konkrete Blockade dokumentieren und andere Ansichten fertigstellen; nicht durch ein KI- oder Archivbild ersetzen.

## V05 – Sichtprüfung und vier schnell sichtbare Vorschauen

1. Öffne jedes echte PNG in voller Auflösung. Falls Freebuff keinen eigenen Bildbetrachter hat, gültigen autorisierten Betrachtungsweg verwenden; andernfalls VISUAL_NOT_RUN statt falscher Sichtprüfung. Kontrolliere nicht nur Dateizahl. Sichtcheck: keine schwarzen/pinken Flächen, keine unterirdische Kamera, keine fehlenden Texturen oder harte Kachelgrenzen, Wiederholungen, leere Wiesen, kantige Geometrie, sichtbare LOD-Löcher, unnatürliches Wasser, schwebende Felsen, Fehlfarben, Figur/Animation soweit sichtbar.
2. Je Bild eine Zeile in `visual-review.md`: tatsächlicher Befund und Referenzkriterien; technische Integrität getrennt von ästhetischer Bewertung. Vorherige Kontrollbilder nur im ausdrücklich markierten Alt/Neu-Vergleich verwenden, nach Möglichkeit identische Kamera und Licht. Gleiche Hashes zu alten Bildern untersuchen; nicht blind umbenennen. Keine KI-Verbesserung, kein Filter, keine Retusche, kein Upscaling.
3. Vier frische **1280×720** Vorschauen `control-1.png` (Wiese/Spielperspektive), `control-2.png` (Wald), `control-3.png` (Boden), `control-4.png` (Ufer) per hochwertiger Skalierung ausschließlich aus den echten frischen Originalen erzeugen. Falls Detailoriginal bereits 1280×720 ist, unverändert kopieren. Zuordnung Original→Vorschau mit SHA256 dokumentieren. Alle vier aus unterschiedlichen Motiven. Sie sind Vorschauen, kein Ersatz für die 4K-Originale.
4. Wenn ein Capture technisch fehlschlägt: erste echte Fehlermeldung im Log analysieren; aktiven Code, Signatur, Aufrufer, Datenformat und Testannahme prüfen. Beispiel: UV-Indizes nur anhand der tatsächlichen Mesh-Topologie und UV-Endpunktprüfung ändern. Keine Dummy-Rückgaben (z. B. leerer Boss-Status), kein Abschwächen/Entfernen relevanter Regressionen. Gezielte Fixes und Tests committen, Main integrieren, neuen Renderlauf vom finalen SHA erzeugen. Keine bloßen Erfolgsmarker. Ästhetische Schwächen ohne technische Fehler ehrlich erfassen, nicht unaufgefordert einen mehrstündigen Grafikumbau starten.

## V06 – Nachweis und Rückgabe auf GitHub

1. Ziel `docs/visual-verification/20261226/<render-sha>/` (bei neuem Tag tatsächliches Datum) mit Bericht, Referenzmatrix, Prüflogs, Manifesten, SHA256SUMS und vier Vorschauen. Originale dort in `world/` und `details/` oder bei großen Dateien als dediziertes GitHub-Release-Asset am exakten Rendercommit speichern; keine Drittanbieter und keine permanente Serverablage. Keine redundanten Kopien in Assets/Resources, die die APK vergrößern. Einmalige vollständige Ausgabe, keine unnötigen Archive.
2. Original- und Vorschau-Hashes, tatsächliche PNG-Auflösung, Dateigrößen, Source-Commit, Unity-Version, Gerät, Exitcode, Teststatus und GitHub-Pfade protokollieren. Für jedes Bild eigener direkter GitHub-Link; in Issue #39 vier Vorschau-Links zuerst, danach neun Originale und vier Details. Absolute Links auf die finale Evidenzrevision, keine bloßen lokalen Pfade.
3. Falls Gerätegrenzen oder GitHub-Dateigrößen blockieren, geeignete zulässige GitHub-Ablage wählen; nicht Originale als angebliche 4K-Vorschauen komprimieren oder Daten verlieren. Kein Upload an andere Dienste.
4. Bei Codeänderungen Syntax/Regression und vollständige Integration in `main`; danach finaler Unity-Run. Evidenz/Report speichern, Push und unabhängige Rückleseprüfung des tatsächlichen GitHub-Main und Bilddateien (Download + SHA256-Abgleich; Release-Assets ebenfalls) durchführen. Nachweis der Herkunft Render-SHA ≠ späterer Evidence-only-Commit ist zulässig, sofern Quellfiles unverändert und der technische Nachweis exakt zu Render-SHA passt. Bei konkurrierenden Main-Codeänderungen Kompatibilität prüfen und bei Einfluss auf Darstellung erneuten Renderlauf starten. Keine erfundene Main-Gleichheit.

## V07 – Bereinigung und Abschluss

Erst nachdem alle benötigten Dateien vollständig und hashverifiziert auf GitHub liegen: eigene temporäre Run-Ordner, eigene Worktrees/Klone, Build-/Render-/Cache-Dateien und eigene temporäre Kopien bereinigen; fremde Arbeitsdaten, laufende Prozesse und ungesicherte Änderungen niemals löschen. Vorher/Nachher `df -h`, `git status`, eigene Pfade dokumentieren. GitHub ist dauerhafte Ablage; lokale Auftragsdaten nicht zurücklassen. Bei Upload-Fehler Daten nicht vernichten. Keine eigenmächtige Komplettlöschung des von anderen Agenten benutzten Projektverzeichnisses.

## V08 – Abnahmecheckliste und Ergebnisformat

- [ ] V00 Speicher, Main, Branches, laufende Arbeit und Unity geprüft.
- [ ] V01 alle 10 Referenzen gelesen; Code-/Bild-Zuordnung und fehlende Originale dokumentiert.
- [ ] Unity-Kompilierung, WorldSurfaceRegressionChecks, Shaderpreflight und echter MainWorld Playmode: PASS.
- [ ] Neun tatsächliche 3840×2160 Originale: vollständige Coverage, Manifest, Verifier PASS.
- [ ] Vier zusätzliche aktuelle Spielansichten und vier eindeutig zugeordnete Vorschauen.
- [ ] Jede Aufnahme tatsächlich visuell geprüft und sichtbare Qualitätsmängel erfasst.
- [ ] Korrekturen (falls nötig) vollständig implementiert, in Main integriert und unabhängig geprüft.
- [ ] Alle Dateien und Prüfnachweise auf GitHub gesichert, Hash-Abgleich, Main-Stand verifiziert.
- [ ] Alle eigenen temporären Auftragsdaten verifiziert bereinigt, keine fremden Arbeiten betroffen.

Ergebnis in Issue #39: Rendercommit, Evidenzcommit, Bildlinks, konkreter Vergleich mit Referenzen, Test-/Blockerstatus und Bereinigungsnachweis. Status **CAPTURE_TECHNICAL_PASS / VISUAL_REVIEW_PENDING** nur wenn die technischen Gates tatsächlich bestanden sind; Sichtfreigabe durch Timo bleibt ausstehend und darf nicht fingiert werden. Produkt bleibt NOT_READY (keine Android-Hardwareabnahme). Bei tatsächlicher technischer Grenze: BLOCKED mit belegtem Grund und bereits gesichertem Resultat; offene Schritte nicht als abgeschlossen markieren. Kein künstliches Stoppen vor 100 % Umsetzung, Integration, tatsächlicher Prüfung, gesicherter Ablage und Bereinigung des beauftragten Bildauftrags.
