# Audio-Paket und Reproduktion

## Sprachinventar

`python3 Tools/generate_voices.py --inventory audio-qa/voice-inventory.json` zählt ausschließlich aus den tatsächlichen Dialog-, Siedlungs-, Entscheidungs-, Reaktions- und Epilogdaten:

- 402 eindeutige Sprachzeilen
- 51 Sprecherrollen
- 37.165 Zeichen
- vollständiger Aufnahmekatalog: `audio-qa/recording-script.tsv`

Der Generator bevorzugt in dieser Reihenfolge lokal freigegebene Aufnahmen, lokale Piper-ONNX-Modelle und erst danach eSpeak-Entwicklungsstimmen. Es gibt keinen Netzwerk-, Cloud- oder kostenpflichtigen TTS-Fallback.

Auf dem aktuellen Entwicklungsrechner ist `ffmpeg` unter `/usr/bin/ffmpeg` vorhanden. Es fehlen `espeak-ng`, `espeak`, `piper`, lokale Piper-Modelle und freigegebene Aufnahmen. Der ehrliche Blocker für den Standardgenerator ist:

```text
VOICE_TOOLCHAIN_BLOCKED: missing local tools: espeak; no download or paid fallback attempted
```

Im aktuellen, git-ignorierten Arbeitsverzeichnis liegen bereits 402 `.ogg`-Clips mit Metadaten `voice-v2 espeak`; der lokale Verifikationslauf bestätigt 2.564,13 Sekunden decodierbare Sprache für alle 402 Zeilen. Diese Clips wurden in diesem Arbeitsblock weder neu erzeugt noch verändert und werden nicht in den Branch aufgenommen. Ein frischer Checkout enthält sie daher nicht; Herkunfts-/Weitergaberechte sind weiterhin ungeklärt. Die lokale Reproduktion bleibt bis zu einer verfügbaren Engine blockiert. Sobald eine lokale Engine oder freigegebene Aufnahmen vorliegen:

```bash
python3 Tools/generate_voices.py --engine recorded --recordings /pfad/zu/aufnahmen
python3 Tools/generate_voices.py --verify --report audio-qa/verify-report.json
```

oder mit lokalen Piper-Modellen:

```bash
python3 Tools/generate_voices.py --engine piper --models voices.local.json
python3 Tools/generate_voices.py --verify --report audio-qa/verify-report.json
```

`Assets/Resources/Voice/` bleibt bewusst lokal generiert und nicht versioniert. Der Build-Preprocessor verweigert weiterhin ein unvollständiges Sprachpaket.

## Original-Soundtrack

`python3 Tools/generate_soundtrack.py` erzeugt deterministisch 15 originale WAV-Schleifen. `--verify` regeneriert sie nur im Speicher und vergleicht Samples, Header, Metadaten und Manifest, ohne Dateien zu überschreiben:

- fünf Regionen: Hafen, Brüche, Industrie, Oberstadt, Monolith
- drei Stimmungen je Region: Erkundung, Spannung, Kampf
- 8,0 Sekunden je Schleife, 16 kHz mono, 16 Bit PCM
- 15 × 256.044 Byte = 3.840.660 Byte, circa 3,8 MB
- Manifest: `Assets/Resources/Music/manifest.json`
- Lizenz: CC0-1.0, keine fremden Samples oder Netzwerkdienste

Reproduktion und Prüfung:

```bash
python3 Tools/generate_soundtrack.py --verify
python3 Tools/verify_audio.py --report audio-qa/audio-qa.json
```

Der QA-Bericht prüft vollständige WAV-Dekodierung, Format, Länge, Spitzenpegel, RMS, Stilleanteil, 16-Bucket-Hüllkurven, SHA-256, Lizenz und die erwartete Trackmenge.

`audio-qa/audio-qa.json` hält den technischen Prüflauf fest. Die vorhandenen
lokalen Voice-Clips werden mit `ffmpeg` dekodiert, aber wegen ihres ignorierten
Status nicht in den Branch aufgenommen; eine bestandene Audio-QA ersetzt keine
Rechte- oder Weitergabefreigabe.

## Laufzeit-Mix

`MusicDirector` hält dauerhaft genau zwei AudioSources für weiche Crossfades. Die Musikauswahl folgt Region, aktueller Stimmung, Boss-/Kampfnähe, Gesundheit, Wetter und Tageszeit aus dem bestehenden `DynamicWeatherAndZones`-Zustand. Weltlogik wird dabei nicht verändert.

- Crossfade: 2,4 Sekunden
- Nachtabsenkung: bis 18 Prozent leiser
- Dialog-Ducking: Musik auf 18 Prozent, Umgebung auf 24 Prozent; Sprache bleibt separat
- Pause: Musik auf 42 Prozent
- getrennte Lautstärke: `volume`, `musicVolume`, `speechVolume`, `environmentVolume`
- neue dauerhafte Audioquellen: zwei, ausschließlich für den Musik-Crossfade

Die vorhandenen regionalen Umgebungsbetten, räumlichen Ortsquellen, Schrittgeräusche, Fahrzeuggeräusche und Sprachclips bleiben unverändert nutzbar.

## Dialog-Viseme

`DialogueVoice` wertet während der Clipwiedergabe die Textsegmente über
`DialogueVisemeTimeline` gegen `AudioSource.time` aus. Deutsche Vokale,
Diphthonge, „sch“ und bilabiale Verschlüsse wählen offene, weite, runde,
neutrale oder geschlossene Mundformen; die vorhandene 50-Hz-Hüllkurve steuert
zusätzlich die Öffnungsstärke. `ConversationCast` animiert nur den aktiven
Sprecher, und die Gesten verwenden unskalierte Zeit.

Die Zuordnung ist eine deterministische Graphem-/Visem-Approximation, keine
echte Phonemannotation oder artikulatorisch geprüfte Lippen-Synchronisation.
`python3 Tools/verify_dialogue_visemes.py` kontrolliert die Runtime-Verdrahtung;
der Editor-Menütest `Aetherfall/10. Dialogue viseme regressions` deckt
Formen, Diphthonge sowie ungültige Clip-Zeitwerte ab. Eine manuelle
Spiel-/Geräteabnahme bleibt offen.

## Budget

Das Musikpaket ist mit knapp 3,8 MB unkomprimiert klein genug für Android und Windows. Die Importer-Metadaten verwenden Streaming, sodass im Normalfall nur die aktuell hörbaren Crossfade-Clips dekodiert werden. Die Erzeugung läuft ausschließlich offline zur Entwicklungszeit; im Spiel findet keine Musik-Synthese und kein Netzwerkzugriff statt.
