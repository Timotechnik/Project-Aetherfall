# Project Aetherfall

## Verbindliches Release-Ziel (17.12.2026)

Android ARM64 ist das einzige aktuelle Release-Ziel. Die tatsächliche Hardware des Ziel-Smartphones bestimmt die Leistungsbudgets; Laptop-VRAM ist keine Grenze. Keine pauschale Detailreduktion für den Acer. PC-Builds und deren Optimierung sind separate spätere Aufgaben. Ältere Desktop-Build-Anleitungen sind nur Referenz und keine Freigabebedingung. Die vollständige signierte APK muss auf dem Zielgerät installiert und mit Touch, PS5-Bluetooth-Controller und Screen Mirroring praktisch geprüft werden. Ziel sind mindestens 30 FPS unter repräsentativer Last; Grafikqualität, Kampagne, Audio und Stabilität bleiben Abnahmebedingungen. Gerätespezifikationen und Messwerte sind vor Freigabe zu belegen. Ein Testbuild ist keine Vollversion. Siehe [Masterauftrag #10](https://github.com/Timotechnik/Project-Aetherfall/issues/10).

First-Person-Sci-Fi-Prototyp um die Gemeinden von Sektor 09. Kaelen verfolgt
den Ursprung des Absturzes durch Hafen, Kristall-Brüche, Industrie, Oberstadt
und Monolith. Die Ausrüstung umfasst den Kinetik-Handschuh, fünf Waffen und
einen Buggy. Lore-Terminals, Tresore und Relais ergänzen die Kampagne.

## Lokal mit Unity starten und bauen

1. Im Unity Hub **6000.3.31f1 (Unity 6.3 LTS)** installieren und dieses Repository als Projekt öffnen.
2. **Assets/Scenes/MainWorld.unity** laden und **Play** drücken. Die Szene
   erzeugt die Welt beim Start.
3. Für einen lokalen Build **File → Build Settings** öffnen, **Windows x86_64**
   oder **Android** wählen und **Build** anklicken. Die entsprechenden Module
   im Unity Hub ergänzen. Android verwendet SDK/Target API 37, NDK r27c und OpenJDK 17;
   Unity 6.3 benötigt mindestens Android 7.1 (API 25).
4. Zum Neuanlegen der Startszene steht **Aetherfall → 1. Generate Complete
   Playable Scene** zur Verfügung. Die eingecheckte Startszene ist bereits
   unter den Build-Szenen registriert.

Unter Windows: WASD/Pfeiltasten bewegen, Maus blickt, Shift sprintet, Leertaste
springt, Linksklick feuert, R lädt nach, 1–5 oder Mausrad wechseln die Waffe.
G oder Rechtsklick aktiviert den Handschuh. Linksklick wirft gehaltene
Objekte. E aktiviert Relais und wechselt zwischen Fahrer- und Fußmodus.
Im Buggy nutzt Shift den Boost und Rechtsklick die Magnetwinde. Tab öffnet
das Datapad, Esc pausiert und F5 speichert. Auf Android stehen dafür
Touch-Schaltflächen bereit.

Im Pausenmenü lassen sich **Kompaktes HUD** und **Große Untertitel**
unabhängig einstellen. Das kompakte HUD behält Missionsziel, Anzug, Munition
und Interaktionshinweise sichtbar. Auf Touch-Displays halten sich die Menüs
an den von Unity gemeldeten sicheren Bildschirmbereich.

## GitHub Actions

`static-checks.yml` prüft auf Ubuntu 24.04 Quelltests mit nur lesenden
Repositoryrechten; es erstellt keinen Build. Die Workflows für einen Android-
Testbuild und die Sprachvorbereitung starten ausschließlich manuell. Alle
verwendeten Actions sind auf Commit-SHAs festgelegt.

Der Android-Build benötigt die vorhandenen Unity-Lizenz-Secrets in der
Repositorykonfiguration. Secrets gehören niemals in Issues, Chatnachrichten,
Logs oder Artefakte. Dieses Repository fragt keine neuen Lizenz- oder
persönlichen Angaben an. Unity lokal zu starten benötigt eine lokal aktivierte
Installation mit Android-Plattformmodul.

Build- und Sprachdateien werden nicht als GitHub-Artefakt hochgeladen oder
veröffentlicht. Der Unity-Lauf verwendet Ubuntu 24.04 und die Version aus
`ProjectSettings/ProjectVersion.txt`; die manuelle Sprachvorbereitung installiert
`espeak-ng` und `ffmpeg` aus den Ubuntu-Paketquellen. Installiere diese Tools
nicht außerhalb eines ausdrücklich gestarteten Audio-/Buildlaufs.

Das aktuelle Android-Artefakt ist ein lokaler Testbuild, kein Store-Release.
Der Android-Manifestnachweis, Geräteleistung und vollständige Rechteprüfung
müssen vor einer Weitergabe neu geprüft werden. Der Sicherheits-/Rechtsbericht
steht unter `docs/SECURITY-LEGAL-ACCEPTANCE.md`.
Der manuelle APK-Workflow bleibt bis zur Besitzerbestätigung einer sicheren
Android-JDK-Zertifikatskette gesperrt. Ein erfolgreicher künftiger
`sign_test_apk.py`-Lauf schreibt `ProjectAetherfall.apk.manifest.json` mit
Commit, Toolchain, Signatur- und Dateihash; dieses lokale Manifest wird nicht
hochgeladen. Die CycloneDX-1.6-Eingabeinventare stehen in
`docs/SOFTWARE_BOM.cdx.json` und `docs/ASSET_RIGHTS_INVENTORY.csv`.
Der Freigabewert `AETHERFALL_ANDROID_JDK_SECURITY_VERIFIED=true` ist derzeit
nicht gesetzt und ersetzt keine technische Prüfung. Eine unsignierte Ausgabe
wird nur mit einem nicht im Repository gespeicherten Testkeystore signiert,
der exakt zum bestehenden Zertifikat passt; ohne diese GitHub-Secrets stoppt
der Signierer statt einen neuen Update-Schlüssel zu erzeugen.

## Kampagne

| Kapitel | Hauptmissionen | Nebenmissionen |
| --- | ---: | ---: |
| Unter der Wasserlinie | 6 | 12 |
| Das Gewicht des Lichts | 6 | 11 |
| Die zweite Schicht | 6 | 11 |
| Die Namen über den Wolken | 6 | 11 |
| Der Horizont gehört allen | 6 | 11 |
| Gesamt | 30 | 56 |

Unter **Datapad → Missionen** lassen sich freigeschaltete Einsätze auswählen,
Teilziele und Hinweise nachlesen sowie abgeschlossene Handlungsstränge prüfen.
Die Hauptgeschichte wird der Reihe nach freigeschaltet. Nebenmissionen
ergeben sich aus Hauptmissionen oder früheren Nebenhandlungen. Einige ändern
die Stimmen im Epilog. Nach Abschluss der Hauptgeschichte bleiben offene
Nebenmissionen zugänglich.

Schlüsselgespräche mit Lyra, Nera, Selin, Yara, Meret, Bo, Imani, Mara und
Vex sind als Dialogszenen spielbar. Die Antwortoptionen erscheinen am
Bildschirm und lassen sich per Maus, Touch oder den Tasten 1 und 2 wählen.
Mit E oder Enter zum nächsten Satz und mit Esc das Gespräch unterbrechen.
Entscheidungen werden beim Abschließen des Gesprächs mit dem Missionsstand
gespeichert. Spätere Figuren reagieren darauf. Der Epilog und das Datapad
halten die Folgen fest. Bereits abgeschlossene Ziele erhalten bei älteren
Spielständen keine rückwirkend gewählten Antworten.

In 15 Ermittlungen sammelst du je drei Belege, darunter Mitschnitte,
Schriftstücke und verdeckte Fundstücke. Das Datapad sichert jede gefundene
Spur. Am Auswertungspult stellst du die Belege gegenüber und wählst per
Tastatur, Maus oder Touch einen Befund. Unstimmige Deutungen geben einen
Hinweis und lassen sich erneut prüfen. Ein abgeschlossener Fall bleibt im
Missionsprotokoll nachlesbar.

Unter **Datapad → Sektoren → Siedlungen** kannst du fünf zivile Orte
markieren und ihre Gespräche nachlesen. In den Höfen öffnen sich Räume,
wenn die dazugehörigen Aufgaben gelöst sind. Entscheidungen werden auch
an der Wasserverteilung, der Anhörung und am Archiv im Atemgarten sichtbar.

Die fünf Kapitelhöhepunkte haben eigene Anlagen mit sichtbaren Zustandsänderungen:
das Ebbewerk mit Gegengewicht und Hubtor, den Lastaufzug am Glasfall,
den zivilen Versorgungszug, den Stimmhof mit drei getrennten Freigaben
und die Überladungskammer mit fünf Leitungen und Druckwarnung.
Erfolgreich abgeschlossene Anlagen behalten ihren Zustand im Spielstand.


Die fünf Dateien unter `Assets/Resources/Campaign` enthalten Ausgangslagen,
Schauplätze, Dialogzeilen, Teilziele und Ergebnisse. Die Zeitwerte in den
Dateien ergeben zusammen **35 Stunden geplanten Umfang**. Die tatsächliche
Spieldauer ist noch nicht durch vollständige Testdurchläufe gemessen.
Die Schauplätze verwenden prozedurale Geometrie, Dialoge erscheinen als Text.

Vorhandene Spielstände behalten Ausrüstung, Sammelobjekte und Spielerwerte.
Der bisherige Sechs-Akte-Fortschritt beginnt mit der neuen Handlung am
ersten Kapitel, da es dafür keine eindeutige Entsprechung gibt.


## Prüfung vor dem Export

`python3 Tools/verify_campaign.py` prüft die Inhaltsverweise, Freischaltungen,
Entscheidungen, Ermittlungsakten und Siedlungen. In Unity lädt **Aetherfall →
2. Kampagnendaten prüfen** die Daten über dieselben Klassen wie beim Spielen.
Für die Laufzeitprüfung dient anschließend der Play-Modus mit einem
durchgehenden Durchlauf, inklusive Tod, Laden nach Etappen und Wechsel
zwischen Haupt- und Nebenmission. Währenddessen bleibt der Export manuell.

### Robuste Offline-Spielstände

Ältere direkte JSON- und Format-2-Spielstände bleiben lesbar. Auf Android
schreibt Format 3 den Inhalt mit `AES/GCM/NoPadding` und einem pro Installation
erzeugten, nicht exportierbaren `AndroidKeyStore`-Schlüssel. Jede Verschlüsselung
verwendet eine frische 96-Bit-IV; die authentifizierten Zusatzdaten binden
Paket-ID, Format und Revision. Ein 128-Bit-Tag erkennt Manipulationen. Eine
SHA-256-Prüfsumme bleibt als zusätzliche Korruptionsprüfung erhalten, ist aber
nicht der kryptografische Schutz. Gültige ältere Klartextkopien werden erst
entfernt, nachdem der neue AEAD-Slot verifiziert wurde. Ohne verfügbaren
Keystore-Schlüssel wird ein verschlüsselter Spielstand nicht still ersetzt;
unlesbare oder semantisch ungültige Dateien erfordern weiterhin eine
ausdrückliche Bestätigung. Nicht-Android-/Editor-Speicherstände bleiben für
Entwicklungstests im älteren Klartextformat 2; daraus folgt keine
Verschlüsselungszusage für diese Umgebungen. Hardwarebindung des Android-Schlüssels
und Wiederherstellung auf echten Geräten sind nicht nachgewiesen.

Die beiden wechselnden Slots (`aetherfall_save.json` und
`aetherfall_save.json.bak`) schützen den neuesten gültigen Stand vor einem
abgebrochenen Schreibvorgang. Alte `.tmp`-Dateien bleiben lesbar, bis ein neuer
verschlüsselter Stand erfolgreich verifiziert ist. Speichern meldet
Schreib-/Prüffehler im HUD und Menü; bei manuellem Fehlschlag bleibt das Menü
offen. Eine neue Kampagne wird erst nach erfolgreichem Schreiben aktiviert.
Der Kampagnenvalidator prüft Missionsvoraussetzungen und tatsächliche IDs aus
den Ressourcen vor Spielstart. `Datenschutz & Rechte` bietet die Bestätigung
zum Löschen der Save-Slots, des Keystore-Schlüsselaliases und der sieben
Aetherfall-Settings.

`PYTHONDONTWRITEBYTECODE=1 python3 Tools/verify_save_crypto.py` kompiliert und
prüft dieselbe Java-AES-GCM-Klasse, die der Android-Player verwendet, mit einem
temporären Host-Testschlüssel (Rundlauf, Zufalls-IV, falscher Schlüssel,
veränderte AAD und Ciphertext sowie beschädigte Envelope-Version). Dies ersetzt
keinen Android-Keystore-Test auf einem Gerät.

**Aetherfall → 4. Spielstand-Wiederherstellung prüfen** führt isolierte Tests
mit temporären Dateien aus (Rundlauf, abgebrochener Schreibvorgang, Prüfsumme,
Schreibfehler, semantisch ungültige Daten, parallele Schreibvorgänge,
Übergrößen, Kampagnenneustart, Bestätigungs- und Löschpfade sowie Migration). Keine vorhandenen
Spielstände werden dabei verändert. Der Test muss in Unity ausgeführt werden;
die laufende Android-App muss zusätzlich praktisch auf Pausieren und
Prozessabbruch getestet werden.

## Datenschutz, Rechte und Altersfreigabe

Die Runtime fordert keine persönlichen Angaben an. Android-Spielstände sind
im privaten App-Speicher zusätzlich mit AES-GCM verschlüsselt; der Schlüssel
liegt im Android Keystore, während der Editor Testspielstände unverschlüsselt
im Format 2 schreibt. Spielstandsdaten sind
Kampagnenfortschritt, Spielposition, Spielzeit, Upgrades, Munition und
Sammelobjekte; die sieben verwendeten `PlayerPrefs` enthalten ausschließlich
Empfindlichkeit, Lautstärke, Dialogfluss und HUD-/Untertitelpräferenzen. Das
Pausenmenü `Datenschutz & Rechte` beschreibt diese Daten und bietet eine
Bestätigung zum Entfernen von Spielstand, Recovery-Kopien, Keystore-Alias und
den Aetherfall-Einstellungen. Das Android-Quellmanifest entfernt `INTERNET` und
setzt App-Backup sowie Klartextverkehr explizit auf aus. Der vorhandene APK-Build
wurde noch nicht neu erzeugt: seine tatsächliche Manifestdatei enthält weiterhin
`INTERNET` und belegt weder die neuen Attribute noch die Verschlüsselung. Der
APK-Prüfer weist solche Builds zurück. Eine Wiederherstellung über Geräte- oder
Systembackups sowie der Keystore auf Android-Geräten sind noch nicht getestet.

`docs/ASSET_RIGHTS_INVENTORY.csv` führt Projektdateien mit SHA-256-Belegen
auf. Die 402 lokal generierten, Git-ignorierten Sprachdateien sind mit
Audio-Byte-Hashes gelistet, aber nicht im Branch enthalten; in einem frischen
Checkout prüft der Inventurlauf ihre Identitätsschlüssel, nicht fehlende
Audio-Bytes. Eine Projekt-`LICENSE`, vollständige `NOTICE` und Herkunftsnachweise
fehlen;
auch für die Terraintextur und die per eSpeak NG erzeugten 402 Sprachzeilen
gibt es noch keine belegte Nutzungs-/Weitergabefreigabe. Das Input System ist
unter der Unity Companion License lizenziert; die Engine-/Notice-Pflichten
müssen vor einer Verteilung bestätigt werden. Details stehen in
`docs/THIRD_PARTY_NOTICES.md`.
Der Test enthält Kampf-/Schusswaffendarstellungen und besitzt keine bestätigte
offizielle Altersfreigabe. Bis diese Nachweise vorliegen, sind keine öffentliche
Veröffentlichung und keine Weitergabe freigegeben.

Kontrollpunkte benötigen tragfähigen, ausreichend ebenen, festen Boden und
die vollständige Stehhöhe. Bewegliche Kapitelplattformen, Tore, Wasserobjekte
und temporäre Missionsgegenstände werden nicht als Speicheruntergrund
verwendet. Nach dem Wiederaufbau der Welt werden auch ältere gespeicherte
Positionen erneut geprüft. Bei Kollision sucht der Einstieg zuerst eine
freie Position in derselben Höhenlage im Umkreis bis 24 m, danach den
Startbereich. Fortschritt und Inventar bleiben dabei erhalten.
**Aetherfall → 5. Kontrollpunkt-Kollisionen prüfen** testet diese Regeln
mit temporärer isolierter Testgeometrie in der Editor-Physik; das Spiel
muss anschließend an realen Missionsorten geprüft werden.


### Gegnernavigation und Deckung

Wächter und Mutanten prüfen Sichtlinien vom tatsächlichen Augenpunkt, ohne
einen Vorwärtsversatz, der nahe dünne Wände überspringt. Ein Treffer wird
nach der Angriffswarnung nur bei erneut bestätigter Sicht ausgelöst.
Die Bewegung prüft Boden, Zielkapsel und den überspannten Körperbereich
auf Kollision, auch bei niedrigen Hindernissen und bei größeren Zeitschritten.
Eigene Collider und Trigger blockieren diese Abfragen nicht; gefüllte
Abfragepuffer werden konservativ als blockiert behandelt. Vier
Ausweichrichtungen ergänzen die direkte Verfolgung, ohne pro Prüfung Arrays
anzulegen. Das ist lokale Hindernisvermeidung und noch keine vollständige
globale Wegplanung. Figuren werden nicht als Speicheruntergrund akzeptiert.

**Aetherfall → 6. Gegner-Kollisionen prüfen** testet Sicht und Bewegung
mit eigenen temporären Collidern im Unity-Editor. Die tatsächliche
Navigation auf den Missionswegen und die Android-Framezeit sind danach
weiterhin im Spiel zu prüfen.

## Weltatlas und vollständige Gesprächszuordnung

Die Weltkarte unter **Datapad → Sektoren → Weltkarte** zeigt die Position
von Kaelen, den aktuellen Missionsort, fünf Regionen, 45 Ortsprofile und
66 zusammenhängende Wege. Ein Ortsmarker öffnet die Ortsgeschichte und
verfügbare Ziele. Die Straßen folgen diesem Atlas statt eines automatisch
berechneten Minimalnetzes. Die Landschaft besitzt ein festes, begehbares
Relief mit freigehaltenen Stations- und Straßenbereichen sowie 14 Typen
regionaler Kulissen. Die Kulissen sind prozedural und nicht kollidierend;
die vorhandenen Missionsbauten bleiben physisch erhalten.

Alle 91 Gesprächsziele besitzen eigene Dialogszenen; bestehende
Entscheidungen, Ermittlungen, Missionsnummern und Spielstände bleiben
unverändert. Die 264 Teilziele und das Zeitbudget von 2100 Minuten bleiben
erhalten. Die Inhaltsprüfung erfasst zusätzlich die vollständige Dialog-
und Atlasabdeckung. Unity-Playtest, visuelle Abnahme, tatsächliche Dauer
und die abschließende Build-Prüfung stehen weiterhin aus.

Die Kartentextur stammt aus demselben Relief wie das Weltgelände. Regionale
Filter, Maßstab, Ortsliste und die tatsächliche aktive Zielposition
unterstützen die Orientierung; die fünf Siedlungen haben eigene Zufahrten.
Das Relief hält die separaten Siedlungshöfe, die Missionsflächen und die
Straßen frei. Zusätzliche Kulissen werden nur an geeigneten Positionen
außerhalb vorhandener Schauplätze gesetzt.

## Außenbezirke und Erkundung

Sektor 09 wurde auf 2.400 × 1.800 Meter (4,32 km²) vergrößert, ohne die
Koordinaten der Hauptgeschichte zu verschieben. 54 Teilziele aus 54 Nebenmissionen
liegen nun an 25 neuen Außenorten, die über eigene Nebenstraßen mit dem
bestehenden Netz verbunden sind. Insgesamt gibt es 70 Missionsorte und
116 Atlasrouten sowie fünf Siedlungszufahrten. Die Außenorte besitzen
zweckbezogene, physische Kulissen und freie Missionsflächen. Das Zeitbudget
bleibt 35 Stunden; die tatsächliche Dauer muss im Spiel gemessen werden.

30 versteckte Feldarchive (sechs pro Region) liegen abseits der Straßen.
Innerhalb von 30 m erscheint zu Fuß ein schwacher Signalhinweis; innerhalb
von 2,2 m wird die Kassette automatisch geborgen. Keine exakte Markierung
vor dem Fund. Im Datapad unter Lore → Feldarchive stehen die gefundenen
Texte; danach erscheint ein cyanfarbener Punkt auf der Weltkarte.
Die Funde werden separat gespeichert, alte Logs und Missionsfortschritt
bleiben kompatibel. Ein neuer Spielstand setzt die Archive zurück.

Von den 30 Feldarchiven liegen zehn zwischen den Außenorten, mindestens
100 Meter von jedem Missionsort entfernt. Alle Funde liegen abseits der
Atlasrouten. So gibt es auf längeren Erkundungswegen auch unabhängige
Entdeckungen statt ausschließlich Ziele direkt am nächsten Schauplatz.

## Umweltgeschichte

Jeder der 70 Missionsorte besitzt einen individuellen, räumlich platzierten
Szenenaufbau mit einem lesbaren Ortsnamen, einem konkreten historischen
Gegenstand und einem an eine vorhandene Mission gebundenen Zustandswechsel.
Die 16 Kulissentypen stellen z. B. Rettungsliegen, Probenstände, Filterpfänder,
Schichttafeln, getrennte Wasserkreise, Briefregister und zivile Freigaben dar.
Die Ortskarte zeigt den zum aktuellen Fortschritt passenden Text, nicht die
spätere Auflösung. Beim Laden wird der sichtbare Zustand aus den vorhandenen
Missionsabschlüssen rekonstruiert; dafür ist kein neuer Spielstand nötig.
Die Szenen sind nicht kollidierend und liegen außerhalb der Missionsflächen.
Die fünf Bodenmaterialien zeigen regional passende Salz-/Schlicklinien,
Mineraladern, Schlacke, Moos und dunkles gebrochenes Gestein. Das Gelände
bedeckt auch die ebenen Flächen. Diese prozeduralen Modelle sind noch keine
finale visuelle Abnahme; ein Unity-Playtest ist weiterhin erforderlich.

Die Ortsgeschichten werden nach einem Besuch im Datapad sichtbar und mit
stabilen Ortskennungen gespeichert. Vor Ort zeigt ein kurzer HUD-Text die
aktuelle Spur; spätere Zustände erscheinen erst nach Abschluss der
zugehörigen Mission. Ortskulissen und Statusmarkierungen besitzen eine
entfernungsbasierte Aktivierung. 25 zusätzliche Landschaftskorridore
(fünf je Region) zeigen zwischen den Missionsorten z.B. Seemauern,
Rettungskähne, Glasadern, Lastseilanker, Schlacke, Gleisreste, Windschutz,
Hochbeete und Monolith-Isolatoren. Alle Korridore liegen abseits der
Fahrbahnen, mindestens 90 Meter von den Missionszentren entfernt.
Die alten überlagernden Bodenplatten wurden entfernt, sodass die neuen
regionalen Bodenmaterialien auch im Startgebiet sichtbar bleiben.

## Offline-Sprachausgabe und Umgebungston

Vor dem ersten Unity-Import/Export lokal Python 3, FFmpeg und eSpeak NG
installieren und im Projektverzeichnis ausführen:

```bash
python3 Tools/generate_voices.py
python3 Tools/generate_voices.py --verify
````

Die Routine erzeugt für alle Dialogzeilen, Entscheidungsantworten von Kaelen,
Reaktionen, Siedlungsdialoge und Epiloge deutsche Ogg-Audiodateien mit stabilen
SHA-256-Kennungen. Die manuell ausgelöste CI führt die Routine vor Unity aus.
Ein Build ohne vollständige Audiodateien wird abgebrochen, auch im Editor.
Die generierten Dateien sind nicht versioniert. Die Standardstimmen sind
synthetische eSpeak-Stimmen für eine funktionale Offline-Vertonung, noch
keine professionellen Sprachaufnahmen. Für natürlichere Offline-Stimmen
kann die gleiche Routine mit lokal installierten Piper-Modellen und einer
JSON-Zuordnung (Sprechername oder default → ONNX-Pfad) ausgeführt werden:

```bash
python3 Tools/generate_voices.py --engine piper --models voices.local.json
python3 Tools/generate_voices.py --verify
````

Die fertige APK/EXE enthält die Audio-Clips, benötigt weder eine Online-API
noch eine installierte TTS-Engine. Im Dialog bleiben Untertitel sichtbar;
automatischer Wechsel nach dem gesprochenen Satz ist abschaltbar. Entscheidungen
werden erst nach der gesprochenen Antwort und Reaktion übernommen. Unterbrechen
stoppt die Stimme. Die Pauseneinstellungen regeln Gesamt-, Sprach-, Musik- und
Umgebungslautstärke separat. Fünf regionale Ambience-Schleifen, räumliche
Ortsquellen und Untergrund-Schrittgeräusche werden offline prozedural erzeugt;
bei Dialogen wird die Geräuschkulisse abgesenkt. Die Klangkulissen sind
synthetische Annäherungen, keine aufgenommenen Naturgeräusche.

Die Dialogoberfläche lässt den Blick auf die Spielwelt frei. Die 70 räumlichen
Geräuschquellen nutzen 14 unterschiedliche ortstypische Klangprofile,
darunter Pumpen, Fährbecken, Metallgerüste, Messlabore, Seilbrücken und
Reaktoren. Nach dem zugehörigen Missionsabschluss werden die betreffenden
Quellen ruhiger. Dazu kommen sporadische regionale Klangereignisse,
Landegeräusche und ein geschwindigkeitsabhängiger Buggy-Motor. Die
synthetischen Geräusche sind zur weiteren Audiogestaltung austauschbar.

Während eines Gesprächs erscheinen die tatsächlich beteiligten Sprecher neben
dem Missionskontakt. Die Kamera orientiert sich weich zur aktiven Figur;
NPC-Stimmen werden räumlich aus ihrer Position wiedergegeben. Der sichtbare
Mund und einfache Armgesten folgen der Audio-Amplitude. Zusätzliche Figuren
sind nur während des Gesprächs vorhanden und besitzen keine Kollision.
Die Platzhalterfiguren sind noch keine finalen Gesichtsmodelle: Die
Animation ist amplitudenbasiert und keine phonemgenaue Lippensynchronisation.

### Sprachabnahme ohne Unity-Export

Der separat manuell auslösbare Workflow **Audio preparation and voice QA**
erstellt ausschließlich Audiodateien, Mundbewegungs-Hüllkurven und einen
QA-Bericht. Er führt weder Unity noch einen APK-/EXE-Build aus. Alternativ:

```bash
python3 Tools/generate_voices.py --catalog audio-qa/recording-script.tsv
python3 Tools/generate_voices.py --report audio-qa/render-report.json
python3 Tools/generate_voices.py --verify --report audio-qa/verify-report.json
```

Der Generator dekodiert jede Ogg-Datei vollständig und weist fehlende,
beschädigte oder nahezu stumme Aufnahmen zurück. Die 50-Hz-Hüllkurven
synchronisieren die Mundanimation unabhängig von der Lautstärke.
Ein Unity-Export ohne vollständige Hüllkurven wird abgewiesen.

Für finale eingesprochene Aufnahmen dient der TSV-Katalog als Sprecherbuch.
Lege pro Kennung die aufgenommene WAV-Datei unter <Kennung>.wav in einen
lokalen Ordner und führe aus:

```bash
python3 Tools/generate_voices.py --engine recorded --recordings /pfad/zu/aufnahmen
python3 Tools/generate_voices.py --verify
```

Sowohl professionelle Aufnahmen als auch lokal generierte Piper-Stimmen
verwenden dieselben stabilen Kennungen. Die manuelle Standard-CI erzeugt
weiterhin eSpeak-Entwicklungsstimmen; die finalen freigegebenen Aufnahmen
müssen bei der späteren Release-Konfiguration gesondert verwendet werden.
Wenn lokal weder FFmpeg noch eine TTS-Engine vorhanden ist, bricht der
Generator mit `VOICE_TOOLCHAIN_BLOCKED` ab, statt ein leeres Paket zu erzeugen.

### Original-Soundtrack

Der eigenständige Soundtrack wird ohne externe Bibliotheken und ohne fremde
Samples aus `Tools/generate_soundtrack.py` erzeugt:

```bash
python3 Tools/generate_soundtrack.py
python3 Tools/verify_audio.py --report audio-qa/audio-qa.json
```

Die 15 versionierten WAV-Schleifen (fünf Regionen × Erkundung/Spannung/Kampf,
je 8 Sekunden, 16 kHz mono) liegen unter `Assets/Resources/Music` und stehen
unter CC0-1.0. `MusicDirector` blendet sie mit 2,4 Sekunden Crossfade, nutzt
Regions-, Wetter-, Tageszeit- und Kampfzustand und senkt die Musik während
Dialogen ab. Die Pauseneinstellungen besitzen einen eigenen Musikregler.
`DialogueVisemeTimeline` wählt aus dem Dialogtext zeitlich passende Mundformen
(offen, weit, rund, geschlossen) und kombiniert sie mit der vorhandenen
50-Hz-Audiohüllkurve; die Textzuordnung ist eine deutsche Visem-Approximation,
keine echte Phonemannotation. Sie läuft auch bei pausierter Spielzeit.
Details, vollständiges Sprachinventar mit 402 Zeilen/51 Rollen, QA-Befunde,
Android-/Windows-Budget und offene TTS-Blocker stehen in
`Docs/AudioPackage.md`.

## Missionsvertiefung – Feldaufgaben

Alle 86 Missionen besitzen eine individuelle Feldaufgabe an einem bestehenden
Teilziel. Drei beschriftete Prüfstationen und eine Bestätigung am ursprünglichen
Ziel ergänzen Beweis-, Bergungs-, Verteidigungs- und Begleitaufgaben. Reparaturen
nutzen eine fachlich begründete Schaltfolge mit Rücksetzung bei Fehlern; Scans
sichern drei zusammenhängende Informationen. Vor vorhandenen Ermittlungen
bleibt die ursprüngliche Auswertung vollständig erhalten. Die 264 bisherigen
Teilziel-IDs und Missionsfreischaltungen bleiben unverändert. Zwischenstände
innerhalb einer Feldaufgabe werden bei Wechsel/Neuladen neu begonnen, wie die
bisherigen nicht abgeschlossenen Reparatur- und Verteidigungsziele. Die
Platzierung nutzt lokale Boden-/Kollisionsabfragen. Ein Unity-Playtest und die
Messung des tatsächlichen Spielzeitgewinns stehen aus.

30 neue Scan-Feldaufgaben enthalten je drei individuell formulierte Belege,
eine Frage, eine belegte Schlussfolgerung und zwei falsche Alternativen.
Der bestehende Auswertungsdialog unterstützt auch diese Fälle. Die Position
der richtigen Antwort variiert. Die 15 ursprünglichen Ermittlungen und ihre
persistierten Beweis-IDs bleiben unangetastet.

Bei den elf vertieften Bergungsmissionen wird, sofern eine sichere Position
gefunden wird, eine zusätzliche physische Zwischenaufnahme eingerichtet.
Sie verlangt das Ablegen des Frachtstücks vor der endgültigen Übergabe.
Sieben Begleitmissionen suchen geschützte Zwischenpunkte mit Kollisionsprüfung;
bei fünf Verteidigungsmissionen muss die örtliche Übertragung gegen Annäherung
von Gegnern gesichert werden. Die Fortschrittsanzeige zeigt die Sicherung in
Prozent. Die konkrete Platzierung und das Zusammenspiel mit den späteren
Gegner-/Landschaftsvorschlägen müssen im Spiel geprüft werden.

Feldaufgaben speichern nun die bereits bestätigten Stationen und den Abschluss
separat pro ursprünglicher Teilziel-ID. Missionswechsel, Tod und Laden setzen
die vorhandenen Feldbelege nicht zurück. Ein falscher Schaltvorgang setzt nur
die betroffene Schaltfolge zurück. Frachtpositionen, laufende Gefechte und
Begleitpositionen bleiben wie bisher nicht persistierte Laufzeitabschnitte.

## Lebendige Siedlungen (erster Arbeitsblock)

30 zivile Bewohnerprofile (sechs pro Region) besitzen individuelle Namen,
Berufe, missionsabhängige Freischaltung, Tages- und Nachtaufgaben sowie
versetzte Ruhezeiten. Sie bewegen sich zwischen kollisionsgeprüften Punkten
im öffentlichen Siedlungshof; bei fehlendem sicherem Weg wird kein Bewohner
an der betreffenden Stelle erzeugt. Figuren außerhalb der Spielnähe werden
deaktiviert. Bestehende Gesprächspartner und Missionen bleiben unabhängig.
Die Weltzeit startet um 08:00 und läuft auf Basis der gespeicherten Spielzeit
mit einem 24-Minuten-Tag weiter. Sonnenlicht, Umgebungslicht, regionaler Nebel
und wechselnde Wetterintensität passen sich weich an. Uhrzeit und Wetter
stehen im HUD. Laufzeit-, Navigations- und Grafikabnahme stehen noch aus.

Zehn zivile Reiseprofile auf bestehenden Außenrouten (zwei pro Region) werden
nach konkreten Story-Meilensteinen freigeschaltet. Die Reisenden laufen
zwischen sicheren Wegabschnitten am Rand der Fahrbahn; die Route wird anhand
von Bodenneigung, Kollisionen und Mindestabständen zu Missionszentren geprüft.
Die Position folgt der gespeicherten Weltzeit. In der Nähe zeigt das HUD Name,
Beruf und Zweck der Reise. Bei einer nicht begehbaren Route wird der Reisende
nicht aktiviert. Es handelt sich nicht um zusätzliche Pflichtmissionen.

### Zivile Versorgung und freiwillige Hilfe

Fünf der vorhandenen Bewohner bieten regionale Versorgungsstellen an. Zehn
optionale, zeitabhängig sichtbare Hilfeereignisse ergänzen die zivilen Wege:
je zwei sichere Prüf-/Reparaturpunkte, die nach Story-Meilensteinen verfügbar
werden. Die Platzierung erfolgt nur auf kollisionsgeprüftem Boden abseits
der Missionszentren. Begonnene Ereignisse bleiben verfügbar. Je Abschluss
werden einmalig zwei Versorgungsmarken gutgeschrieben. Ein Verband kostet
1 Marke (+35 Leben), ein einmaliger Ersatzkern je Siedlung 3 Marken. Marken,
Prüfstatus und Kernkäufe werden im Spielstand gespeichert; alte Spielstände
bleiben kompatibel. Missionen und Ortsgespräche haben Vorrang bei der Eingabe.
Dies sind optionale physische Interaktionen, keine neuen Missions- oder
Sprachdialog-IDs. Keine Build-/Laufzeitprüfung in diesem Arbeitsblock.

Die zivilen Arbeitsplätze besitzen nun sichtbare regionaltypische Arbeitskisten,
Messgeräte und Versorgungsbehälter. Sie erscheinen nur während der Tätigkeit
und werden bei Ruhe oder Entfernung deaktiviert. Fünf missionsabhängige
Nachtlichter (ohne Echtzeitschatten, nur in Spielnähe aktiv) beleuchten die
Siedlungshöfe. Freiwillige Hilferufe zeigen Entfernung und Richtung, bleiben
aber vor der Entdeckung ohne feste Kartenmarke. Die Charakter-Rigs selbst
bleiben unverändert. Die Weg- und Grafikabnahme im laufenden Spiel ist offen.


## Performanceprüfung im Unity-Editor

Die Welt verwendet wiederverwendete Geländekacheln und Texturen. Straßen,
Ortskulissen und unbewegliche Bauten blenden sich weit außerhalb des
Sichtbereichs aus. Inaktive Darstellungsgruppen behalten ihre Kollision.
Geteilte Materialien mit Farbwerten pro Objekt vermeiden Materialkopien.
Die Umgebungstöne laden regional; nahe Ortsquellen benutzen einen Pool.
Zivile Wege speichern ihre Distanzen vorab und Bodenproben der Bewohner
laufen in kurzen Intervallen.

`python3 Tools/verify_performance.py` prüft Geländekacheln, identische
Freihaltezonen an Straßen und die sichere Wiederverwendung von Regionsabfragen.

**Aetherfall → 3. Performance messen (20 Sekunden)** misst in MainWorld
während des aktiven Spiels. Die Konsole zeigt durchschnittliche FPS,
p95-Framezeit, größte Framezeit, Unity-Speicher, GC-Ereignisse und
sichtbare Gruppen. Für den Vergleich dieselbe Strecke und dieselben
Editor-Grafikeinstellungen nutzen. Eine zweite Messung nach Tod oder
Neuladen kann die einmalige Geländeberechnung pro Play-Sitzung bestätigen.
Die Editor-Messung setzt keinen Windows- oder Android-Export voraus.

## Sprecherfiguren und Gesichtsanimation

`StoryActorDesign` liefert für alle 51 Sprecher stabile Profile. Die
Hauptfiguren (`Kaelen`, `Lyra`, `Nera`, `Selin`, `Yara`, `Meret`, `Bo`,
`Imani`, `Mara`, `Tarek`, `Vex`) besitzen eigene Farb-, Körper-, Gesichts- und
Ausrüstungswerte; weitere Rollen nutzen einen deterministischen Namens-Hash
mit vier Frisuren und begrenzten Proportionen. Die Rigs verwenden weiterhin
primitive Shared-Meshes und das gemeinsame Primitive-Material mit
`MaterialPropertyBlock`-Farben statt individueller Textur- oder Materialkopien.

Die Vokale und ausgewählten deutschen Diphthonge im Dialogtext steuern eine
clipzeit-gebundene Visemfolge; die bestehende 50-Hz-Hüllkurve ergänzt die
Öffnungsstärke. Das ist eine stabile Graphem-Approximation, keine echte
Phonemannotation. `python3 Tools/verify_story_actor_designs.py` und
`python3 Tools/verify_dialogue_visemes.py` prüfen die Katalog-/Runtimebindung;
Editor-Menütests 10 und 11 prüfen Viseme und alle Sprecherprofile.

Ein Charakter erzeugt quellseitig ungefähr 60 primitive Teile; die meisten
Kind-Collider werden deaktiviert. Android-Renderer-/Draw-Call-Zahlen,
Speicherbelegung und FPS sind nicht auf einem Gerät gemessen; Nahaufnahme,
Animation und Safe-Area bleiben visuell abzunehmen.

## Archon und Munition

Die Zielrichtung der Gravitationswelle steht zu Beginn der 1,2 Sekunden
langen Warnung fest. Der Archon zeigt die Schusslinie und den Countdown an.
Der Kampfradius beträgt 55 Meter. Nach Abbruch werden Kampfobjekte entfernt
und die ursprüngliche Schwerkraft wiederhergestellt.

Beim Nachladen wandern Patronen erst am Ende der Animation ins Magazin.
Waffenwechsel, Nahkampf, Greifen und Einsteigen können den Vorgang abbrechen.
Die Impulspistole besitzt unbegrenzte Reserve. Pro abgeschlossener Hauptmission
gibt es bis zur Reservegrenze 30 Gewehrpatronen, 8 Schrotpatronen, 6 Bolzen
und eine Rakete. Nach Tod bei Verteidigung oder Begleitung gelten diese Mengen
als Mindestbestand inklusive Magazin. Beim Übergang zum Archon und beim Tod
im Bossziel gelten 90, 16, 12 und 3. Ein Missionswechsel gewährt keinen Bonus.

`python3 Tools/verify_combat_budget.py` prüft die Zahlen als Modell.
**Aetherfall → 7. Munitionsversorgung prüfen** testet den C#-Code im Editor.
Spielbalance, Warnzeit, Deckung und Steuerung sind am Gerät zu prüfen.

## Bergung und Magnetwinde

Am Ausgangspunkt lässt sich versetzte Fracht zu Fuß mit der Aktionstaste
zurückholen. Das gilt auch für das Gegengewicht im Ebbewerk. Bei einem
blockierten Rückholpunkt prüft das Spiel benachbarte Ablageplätze. Die
Zwischenprüfung bleibt nach einem Missionswechsel oder Neustart gespeichert.
Die Kiste selbst beginnt nach dem Laden wieder am Ausgangspunkt.

Für die Übergabe die Fracht von Handschuh und Winde lösen und 0,4 Sekunden
ruhig auf dem Boden der Aufnahme liegen lassen. Im Buggy zieht R1, die
Handschuhtaste oder ein Rechtsklick eine freie Last vor dem Fahrzeug heran.
Erneutes Drücken, Aussteigen oder ein Hindernis löst die Verbindung.

## Begleitung, Verteidigung und Plattformen

Bei einer Trennung ab 24 m oder einer Fahrt im Buggy wartet die Begleitperson.
Die Markierung führt zu ihr zurück. Zu Fuß in höchstens 4 m Entfernung mit
freier Sicht die Aktionstaste drücken, um die Begleitung fortzusetzen.
Bei einem Missionswechsel startet die Begleitung erneut.

Verteidigungswellen starten erst bei freien Plätzen für die gesamte Gruppe.
Nach jeder abgeschlossenen Welle wird gespeichert. Der Spielstand enthält
auch die bisherige Übertragungszeit. Eine beim Laden noch laufende Welle
beginnt erneut. Für die letzte Bestätigung zu Fuß zum Posten zurückkehren.

Aufzug und Zug lassen sich nach einer verpassten Fahrt an der Abfahrt
zurückrufen. Den Schacht und das Gleis freihalten. Die Plattform wartet,
wenn sie die Spielfigur sonst treffen würde. Die Prüfung deckt zu Fuß
gehende Spieler ab. Fahrzeugkollisionen sind separat zu prüfen.

`python3 Tools/verify_mission_routes.py` modelliert die Koordinaten der
Einsätze und die Plattformgeometrie. Die Editorprüfungen 4 und 9 kontrollieren
Spielstände und Aufstellflächen. Die tatsächlichen Wege und Fahrten brauchen
noch einen Durchlauf in MainWorld.

## Inventar, Ausrüstung und Charakterfortschritt

`Assets/Resources/InventoryProgression.txt` ist der datengetriebene Katalog mit
stabilen IDs für fünf Waffen, fünf Munitionsarten, Ausrüstung, Ressourcen und
drei Upgradepfade. Neue Inventarstände werden mit `saveVersion` 2 normalisiert;
das bestehende Speicherformat und die Format-3-AES-GCM-Verschlüsselung bleiben
unverändert. Alte `weaponAmmo`-/`weaponReserve`-Arrays und die gespeicherte
Waffenauswahl werden beim Laden in IDs überführt und weiterhin gespiegelt.
Unbekannte IDs, Duplikate, negative Mengen und Werte über den Kataloglimits
werden verworfen, zusammengeführt oder begrenzt.

Hauptmissionen geben einmalig `100 + 20 × Kapitel` Erfahrung, Nebenmissionen
`40 + 10 × Kapitel`. Das Level ist `1 + floor(sqrt(Erfahrung / 100))`, auf
Stufe 10 begrenzt; es wird aus abgeschlossenen Missionsdaten rekonstruiert.
Jeder der drei Upgradepfade hat sechs Stufen. Die Kaufkosten steigen pro zwei
Stufen von 1 auf 2 und 3 Kerne; ein vollständiger Pfad kostet 12 Kerne, alle
drei zusammen 36. Vorhandene Hauptmissions-, Tresor-, Relais- und zivile
Versorgungsbelohnungen bleiben erhalten und nutzen jetzt begrenzte Bestände
sowie persistente Einmal-IDs.

Im Datapad unter **Werkbank** sind Level, XP, Kernbestand, Upgradestufen und
Waffenauswahl sichtbar. Maus, Zifferntasten 1–5 und Controller-Steuerkreuz
verwenden dieselben Equip- und Freischaltungsregeln. `Tools/verify_inventory.py`
prüft Katalog und Integration; **Aetherfall → 8. Inventory progression
regressions** deckt Migration, Limits, Belohnungen,
Upgrades, Ausrüstung, Munition und den Save-Rundlauf im Editor ab. Geräteeingabe
und tatsächliche Fortschrittsbalance bleiben separat zu prüfen.


## Combined ground PBR
Seven 4K material sets are integrated with nine-channel terrain. Unity and device acceptance pending. See Artifacts/Ground-PBR-Server-Checklist.md.
