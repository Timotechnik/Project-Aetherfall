# Serverweite Sicherung und Bereinigung – Stand 2026-12-23

## Ergebnis
- Belegung: 197 GB gesamt, **145 GB belegt, 45 GB frei (77 %)**.
- Zu Beginn der Bereinigung: 18 GB frei (91 %). Freigegeben: **ca. 27 GB**.
- Keine kostenpflichtigen Dienste, keine neuen Produktbuilds, keine neuen Projektversionen.

## Gesicherte Daten (GitHub, verifiziert)
- Private Release-Ablage `backup-20261223-nfs-artifacts` in `Timotechnik/Grafikprojekt-`: **30 Assets, 12,99 GB**, jedes per GitHub-Digest `sha256:…` verifiziert. Drei Dateien > 2 GB wurden verlustfrei geteilt (1900-MB-Teile) inkl. SHA256-Listen. Das Manifest mit allen Hashes liegt im Release.
- Neun Backup-Tags für ungesicherte Arbeitsstände; HEADs als Vorfahren der Tags bestätigt.
- Keine Zugangsdaten veröffentlicht.

## Verifizierte Löschungen
- Hardlink-Deduplizierung identischer Dateien in inaktiven Pfaden: **5,16 GB** (keine Pfad- oder Inhaltsverluste).
- 47 große lokale Kopien nach Release-Verifikation: 19,10 GB logisch, **10,18 GB tatsächlich**.
- Neun inaktive Git-Projektkopien mit GitHub-erreichbarem HEAD: **4,48 GB** (u. a. full-completion/repo, junie-jarvis-server/jarvis, freebuff-powercoder-knowledge).
- Sechs abgeleitete NFS-Extraktions-/Paketbäume, deren Original-ISO und eindeutige Großdateien im Release liegen: **4,5 GB** (game-source, iso, tmpu28yc07b, remaster-1.0.22-integrated, server-worker/product-work, full-completion/work/game-direct).

## Vorfall und Wiederherstellung (transparent)
- Der automatische Klassifizierer hat fälschlich das Flutter-SDK `nexora-sdk/flutter` (2,2 GB) als inaktive Projektkopie entfernt. Es ist ein **notwendiges Werkzeug** für laufende Nexora-Arbeiten.
- Wiederhergestellt aus dem offiziellen Flutter-Tag **3.38.10** (exakt die in der App dokumentierte Version), inkl. Dart-SDK-Bootstrap. Verifiziert: `Flutter 3.38.10 • Dart 3.10.9`.
- Drei lokale, nicht committete SDK-Anpassungen waren nicht mehr rekonstruierbar und sind verloren. Keine Projektquellen, nur SDK-lokale Änderungen.
- Der Klassifizierer wurde danach nicht weiter auf Toolchains angewendet.

## Verbleibende Belegung – Zusammensetzung
| Verzeichnis | Größe | Zuordnung / Begründung |
| --- | ---: | --- |
| `/usr` | 9,8 GB | Betriebssystem und Systempakete – notwendig |
| `/var`, `/etc`, `/boot` | < 1 GB | Betriebssystem/Logs – notwendig |
| `~/Unity` | 18 GB | Unity 6000.3.31f1 Toolchain für laufende Unity-Agenten – notwendig |
| `~/development` | 31 GB | überwiegend laufende Worktrees: Project-Aetherfall (aktiv), Nexora-freebuff, Nexora-HR, freebuff-nfs-final, survey, junie-codingkern; Rest gesicherte NFS-Pakete/Tools |
| `~/.gradle` | 7,7 GB | Gradle-Cache für laufende Android-Builds – nicht ohne Risiko löschbar |
| `~/.local` | 8,6 GB | installierte Werkzeuge (u. a. Blender) – notwendig |
| `~/nexora-sdk` | 4,0 GB | Android-SDK und wiederhergestelltes Flutter 3.38.10 – notwendig |
| `~/.junie`, `~/.hermes`, `~/.vibe`, `~/.opencode` | ca. 8,3 GB | Agenten-Sessions/Caches laufender oder fortsetzbarer Arbeiten |
| `~/opencode-completion.*` | 2,5 GB | laufender Auftrag (Prozess aktiv) |
| `~/.cache`, `~/.npm`, `~/.npm-global`, `~/.pub-cache` | ca. 5,4 GB | Werkzeug-/Paketcaches – regenerierbar, aber von aktiven Agenten genutzt |
| `~/shader-build`, `~/work`, `~/nexora-packages` | ca. 2,3 GB | Build-Werkzeuge (wine/vkd3d/mingw) |
| `~/.android` | 1,2 GB | Android-Emulator/AVD – für Geräte-/Emulatortests |
| übrige Home-Verzeichnisse | < 1 GB | Konfiguration/kleine Tools |

## Nicht freigebbar: 35 GB von laufenden Diensten gehaltene, bereits gelöschte Dateien
- Drei laufende `Nexora.Server`-dotnet-Prozesse (PIDs 1173724, 1482218, 1177315) halten zusammen **35,07 GB** gelöschter Dateien offen.
- Diese Differenz zwischen `du` (116 GB) und `df` (145 GB belegt) ist damit erklärt.
- Freigabe nur durch Neustart der Dienste möglich; das würde laufende Agenten unterbrechen und wurde daher **nicht** getan.

## Beibehaltene Projektkopien
- Aktive Agentenpfade: Project-Aetherfall, Nexora-Worktrees, freebuff-nfs-final, opencode-benchmark, survey, junie-codingkern, opencode-completion, powercoder.
- Repositories ohne GitHub-Remote oder ohne auf GitHub erreichbaren HEAD (lokale Benchmarks, Fixtures, .codex-Plugins) – Daten bleiben mangels dauerhafter Ablage erhalten.
- `nexora-sdk/flutter` als notwendige Toolchain.
- Nicht löschbar ohne Unterbrechung laufender Dienste: die 35 GB deleted-open-Dateien.

## Offene Punkte des Entwicklungsauftrags
- Der Aetherfall-Entwicklungsauftrag bleibt **nicht fertig**: 120-s-4K-Gameplayvideo, HUD-Aufnahme, Rollen/Aufstehen/Ragdoll und visuelle Abnahme sind offen.
