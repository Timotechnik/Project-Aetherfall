# Drittanbieter-Komponentenregister (vorläufig)

**Kein Lizenzgewähr, keine vollständige NOTICE und keine Weitergabefreigabe.** Dieses Register verhindert ausdrücklich, dass unbekannte Herkunft als „eigene“ oder pauschal lizenzierte Arbeit ausgegeben wird. Es enthält keine kopierten Lizenztexte. Vor jeder Veröffentlichung müssen Rechteinhaber, exakte Versionen, Lizenztexte und sämtliche Pflichten vom Projektinhaber bestätigt werden.

Maschinenlesbarer Komponenten-Snapshot (CycloneDX 1.6): `docs/SOFTWARE_BOM.cdx.json`. Er dokumentiert ausdrücklich ungeprüfte/gesperrte Toolchainstände und ist keine APK-SBOM, da kein neuer Build erzeugt wurde.

## Laufzeit und Projektdateien

| Komponente / Inhalt | Quelle und Version | Lizenz-/Rechtestand | Auslieferung |
|---|---|---|---|
| Unity Editor und Unity Runtime | `ProjectSettings/ProjectVersion.txt`, Unity `6000.3.31f1` | Unity-Editor-/Engine-Lizenzbedingungen; konkreter Nutzungs-/Distributionsumfang ist vom Betreiber zu bestätigen. | Engine und Runtime werden in Android-Builds eingebettet. |
| Unity Input System | `com.unity.inputsystem 1.7.0`, `Packages/packages-lock.json`, Registry `packages.unity.com` | Offizielle Paketseite nennt die **Unity Companion License for Unity-dependent projects**. Weitergabe setzt die zugehörigen Bedingungen und eine gültige Engine-Lizenz voraus; Prüfung der enthaltenen Third-Party Notices bleibt offen. | Paketcode ist Build-Eingabe und Unity-Runtime-Abhängigkeit, nicht als separate Bibliothek im `Assets/`-Verzeichnis. |
| Unity UI / eingebaute Module | `com.unity.ugui 2.0.0` und `com.unity.modules.* 1.0.0`, Lockfile-Quelle `builtin` | Unity-Companion-/Engine-Bedingungen; einzelne Paketnotices im Projekt nicht vendort. | Unity-gebundene Build-/Runtime-Abhängigkeit. |
| Projekt-Assets und Gameplay-Code | Pfad-/SHA-256-Liste: `docs/ASSET_RIGHTS_INVENTORY.csv` | Urheber-/Herkunftsnachweis fehlt; Lizenz- und Weitergaberechte sind nicht belegt. | Bestandteil des Quellprojekts; **nicht zur Weitergabe freigegeben**. |

## Build-only- und generierte Inhalte

| Komponente | Version / belegte Quelle | Lizenz-/Sicherheitsstand | Bestandteil der APK? |
|---|---|---|---|
| eSpeak NG / eSpeak | Ubuntu-24.04-APT-Name aus manuellem Workflow; Paketversion nicht gepinnt. Lokale `engine.txt`: `voice-v2 espeak`. Upstream eSpeak NG beschreibt GPL-3.0-or-later; siehe [COPYING](https://github.com/espeak-ng/espeak-ng/blob/master/COPYING). | APT-Binary/Voice-Daten wurden nicht geladen oder versionsgeprüft. Daraus folgt keine Lizenz für synthetische Audioausgaben; die 402 erzeugten Spielclips bleiben **nicht freigegeben**, bis Text-, Stimm- und Output-Rechte verifiziert sind. | Programm/Modelldaten nicht beabsichtigt; die 402 lokal Git-ignorierten `.ogg`-Clips sind in `docs/ASSET_RIGHTS_INVENTORY.csv` je Dateihash gelistet, aber nicht im Branch enthalten. |
| FFmpeg | Ubuntu-24.04-APT-Name aus manuellem Workflow; Paketversion und Buildoptionen nicht gepinnt. Upstream weist auf LGPL-2.1-or-later im Standardfall und mögliche GPL-Komponenten hin; siehe [FFmpeg Legal](https://ffmpeg.org/legal.html). | Paket wurde nicht installiert. Kein Nachweis der konkreten Ubuntu-Binary-Konfiguration. Lizenz des Tools sagt nicht, wem Ausgabeaudio gehört. | FFmpeg-Programm/Bibliotheken nicht beabsichtigt; Ausgabeclips sind separates, rechteungeklärtes Material. |
| GitHub Actions | `actions/checkout@de0fac2e4500dabe0009e67214ff5f5447ce83dd`, `game-ci/unity-builder@1d4ee0697f193f54668e98961d79907911f4b4f2` | Vollständige Action-Commits gepinnt. Action-Lizenzen sind Buildwerkzeug und nicht Game-Code; keine Action wird als Runtime-Komponente gebündelt. | Nein. |

## Offizielle Paket-/Rechtsquellen

- [Unity eMudhra Advisory](https://unity.com/security/unity-emudhra-compromise), [Unity Brotli Advisory](https://unity.com/security/unity-brotli-decoder-vulnerability), [OpenJDK Advisory 2026-10-24](https://openjdk.org/groups/vulnerability/advisories/2026-10-24) und [Adoptium eMudhra Truststore-Update](https://adoptium.net/news/2026/10/temurin-october-2026-emudhra), geprüft am 2026-12-18. Lokale Truststore-Einträge allein zertifizieren den GameCI-Build nicht.
- [Unity Input System 1.7.0 Lizenzseite](https://docs.unity3d.com/Packages/com.unity.inputsystem@1.7/license/LICENSE.html) und [Unity Companion License](https://unity3d.com/legal/licenses/unity_companion_license), geprüft am 2026-12-18.
- [eSpeak NG Upstream-Lizenz](https://github.com/espeak-ng/espeak-ng/blob/master/COPYING), geprüft am 2026-12-18. Die Rechte an Ausgabeclips wurden nicht aus der Programmlizenz abgeleitet.
- [FFmpeg Upstream-Lizenzübersicht](https://ffmpeg.org/legal.html), geprüft am 2026-12-18. Konkrete APT-Buildoptionen wurden nicht festgestellt.
- Für deutsche Nutzungs-/Altersfreigabefragen siehe die eng begrenzte Szenarioanalyse und amtlichen Quellen in `docs/SECURITY-LEGAL-ACCEPTANCE.md`.

Vor Store- oder öffentlicher Downloadfreigabe sind die unbestätigten Projekt- und Voice-Rechte, die Paket-Notices, die Engine-Lizenz, Marken, offizielle Altersbewertung und tatsächliches APK-Merge-Manifest als **Release-Blocker** aufzulösen.