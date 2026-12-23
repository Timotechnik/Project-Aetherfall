# Serverweite Sicherung und Bereinigung – Abschlussstand 2026-12-23

## NEXORA-Testumgebung: unangetastet
- NEXORA inklusive Serverdiensten, Datenbanken, Geräteidentitäten, Zertifikaten, Konfigurationen und Testdaten ist ausgenommen. Keine Löschung, kein Neustart, keine Konfigurationsänderung, kein Eingriff.
- Die drei Nexora.Server-Prozesse (PIDs 1173724/1177315/1482218) laufen unverändert.

## df/du-Differenz – anhand tatsächlich belegter Blöcke
- `df /dev/sda1`: Größe 211.157.901.312 B, belegt **152.915.726.336 B (142,4 GiB)**, verfügbar 49.610.227.712 B (46,2 GiB).
- Reservierte Blöcke: Größe − belegt − verfügbar = **8.631.947.264 B (8,04 GiB)**.
- Von `developer` lesbar (`du -x -s /`): **121.738.084.352 B (113,4 GiB)**.
- Differenz belegt−du: **31.177.641.984 B (29,0 GiB)** = 8,04 GiB reserviert + ca. 21,0 GiB nicht lesbare, root-eigene Daten/Metadaten (kein sudo; u. a. `/root`, `/var/lib/postgresql`, `/home/debian`, `/home/devorchestra-test`, `/usr/share/ollama`). Keine Änderung daran.
- Gelöschte, noch offene Dateien auf dem Root-Dateisystem: nur **11,90 MB** (alte Nexora.Server.dll). Die 35,07 GB `/memfd:doublemapper` sind RAM-/tmpfs-gestützt und belegen **keine** Plattenblöcke auf `/dev/sda1`.

## GitHub-Sicherungen (verifiziert)
- Private Release `backup-20261223-nfs-artifacts` in `Timotechnik/Grafikprojekt-`: alle Assets per GitHub-SHA256-Digest geprüft; große Dateien > 2 GB verlustfrei geteilt mit Prüfsummenlisten.
- Zuletzt ergänzt: `inactive-unbacked-20261223.tar.gz` (145.555.478 B, SHA256 `31d3ba35…`) plus Prüfsumme, beide Digests auf GitHub verifiziert; danach lokale Quellen entfernt.
- Datenbank-Dump `nx_backup_20261223.dump` (894.857 B, SHA256 `249d5a92…`) im selben privaten Release.
- Neun Backup-Tags für ungesicherte Arbeitsstände, per `ls-remote` verifiziert.

## Flutter-SDK
- Drei lokale SDK-Anpassungen waren nicht rekonstruierbar (keine Git-Objekte/Patches/Backups). SDK exakt als **Flutter 3.38.10 / Dart 3.10.9** neu installiert; `flutter doctor` funktional (Android-/Linux-Toolchain, Netzwerk, Geräte). Der Verlust bleibt dokumentiert.

## Abschluss der lokalen Bereinigung
- Freigegeben insgesamt: **ca. 29 GB** (18 GB → 47 GB frei; 143 GB belegt, 76 %).
- Entfernt: Hardlink-Duplikate (5,16 GB), 47 große Kopien (10,18 GB tatsächlich), 9 inaktive Git-Kopien (4,48 GB), 6 abgeleitete NFS-Bäume (4,5 GB), `full-completion/work` (2,2 GB) und zuletzt die übrigen nicht auf GitHub sicherbaren inaktiven Verzeichnisse nach Archive-Verifikation.
- Keine laufenden Aufträge, Werkzeuge oder NEXORA-Daten gelöscht.

## Verbleibende Belegung (Auswahl, ~87 GB Home)
| Verzeichnis | Größe | Begründung |
| --- | ---: | --- |
| `~/Unity` | 18 GB | notwendige Unity-Toolchain für laufende Agenten |
| `~/development` | 28 GB | überwiegend laufende Worktrees (Project-Aetherfall, freebuff-nfs-final, survey, junie-codingkern, opencode-completion) |
| `~/.local` | 8,6 GB | installierte Werkzeuge (u. a. Blender) |
| `~/.gradle` | 7,7 GB | Build-Cache für laufende Android-Arbeiten |
| `~/nexora-sdk` | 4,1 GB | Android-SDK und Flutter 3.38.10 (notwendige Werkzeuge) |
| `~/.junie`, `~/.hermes`, `~/.vibe` | ca. 8,1 GB | Agenten-Sessions/Caches laufender oder fortsetzbarer Arbeiten |
| `~/opencode-completion.*` | 2,5 GB | laufender Auftrag |
| `~/.cache`, `~/.npm*`, `~/.pub-cache` | ca. 5,4 GB | Werkzeug-/Paketcaches aktiver Arbeiten |
| `~/shader-build`, `~/work` | ca. 2,0 GB | Build-Werkzeuge |
| `~/.android` | 1,2 GB | Emulator/AVD für Tests |
- Zusätzlich belegt: Betriebssystem (`/usr` 9,8 GB, `/var` 0,7 GB) und ca. 21 GB root-eigene, nicht lesbare Daten (NEXORA/andere Dienste, nicht verändert).

## Offene, nicht lösbare Punkte
- 35,07 GB werden von den drei laufenden Nexora.Server-Prozessen als RAM-gestützte memfd-Zuordnungen gehalten; ohne Neustart (nicht beauftragt) nicht freigebbar.
- Verlust der drei Flutter-SDK-Anpassungen ist irreversibel.
- Aetherfall-Entwicklungsauftrag bleibt **nicht fertig** (120-s-4K-Gameplayvideo, HUD, Rollen/Aufstehen/Ragdoll, visuelle Abnahme).
