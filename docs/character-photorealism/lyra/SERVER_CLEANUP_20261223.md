# Serverweite Sicherung und Bereinigung – Stand 2026-12-23

## Ergebnis
- 197 GB gesamt, **145 GB belegt, 45 GB frei (77 %)**; zu Beginn 18 GB frei → **ca. 27 GB freigegeben**.
- Keine kostenpflichtigen Dienste, keine neuen Produktbuilds oder Projektversionen.

## GitHub-Sicherungen (verifiziert)
- Private Release `backup-20261223-nfs-artifacts` in `Timotechnik/Grafikprojekt-`: **32 Assets, ca. 13 GB**, alle per GitHub-SHA256-Digest geprüft. Dateien > 2 GB verlustfrei geteilt inkl. Prüfsummenlisten.
- Zusätzlich: Datenbank-Dump `nx_backup_20261223.dump` (894.857 B, SHA256 `249d5a92…`) plus Prüfsummendatei, verifiziert im selben privaten Release.
- Neun Backup-Tags für ungesicherte Arbeitsstände, per `ls-remote` verifiziert.

## Flutter-SDK: Verlustuntersuchung
- Das SDK wurde fälschlich als inaktive Projektkopie gelöscht (2,2 GB).
- Wiederherstellung der drei lokalen Anpassungen **erfolglos**: kein Git-Objektspeicher mehr vorhanden, keine Patches/Diffs in Agentenprotokollen, Shell-History oder Checkpoints; Logs referenzieren nur `bin/dart`, `bin/flutter` und `.git`. Keine Sicherung vorhanden.
- SDK exakt als **Flutter 3.38.10 / Dart 3.10.9** aus dem offiziellen Tag neu installiert. `flutter doctor`: Android-Toolchain ✓, Linux-Toolchain ✓, Netzwerk ✓, Geräte ✓; kosmetische Warnung „unknown channel/upstream“ durch flachen Tag-Checkout. Die drei SDK-Anpassungen bleiben verloren.

## Nexora.Server-Prozesse und 35,07 GB
- PIDs: **1173724** (`https://127.0.0.1:5443`), **1177315** (`http://127.0.0.1:5444`) aus `nexora-freebuff-20261211.cXVInt/work`; **1482218** (`https://0.0.0.0:5445`) aus `nexora-hr-worktree`.
- Die 35,07 GB sind **9 eindeutige gelöschte FDs**: 3 × 11,69 GB `/memfd:doublemapper (deleted)` – anonyme .NET-Runtime-Speicherzuordnungen, **keine persistenten Projektdaten**. Dazu nur kleine gelöschte DLL/Log-FDs.
- Persistente Daten: PostgreSQL-Datenbank `nx` (19 MB, Dump gesichert), Identity-/Storage-Verzeichnisse unter `nexora-https-test/{identity,storage}` sowie für PID 1482218 `/tmp/opencode/nexora-personal/{identity,storage}`. Das letzte Verzeichnis wurde bei einer früheren Temp-Bereinigung entfernt und ist auf tmpfs **nicht wiederherstellbar** – möglicher Datenverlust, offen dokumentiert.
- **Kontrollierte Freigabe vorbereitet, nicht ausgeführt:** DB-Dump verifiziert; die Prozesse haben PPID 1 und keine systemd-Unit, Neustart benötigt die Original-Umgebung inkl. Secrets. Ohne ausdrückliche Genehmigung der Auftraggeber wurden sie nicht unterbrochen. Freigabe nur durch geordnetes Beenden/Neustarten aller drei Dienste möglich.

## Verifizierte Löschungen
- Hardlink-Deduplizierung inaktiver identischer Dateien: **5,16 GB**.
- 47 große lokale Kopien nach Release-Verifikation: 19,10 GB logisch, **10,18 GB tatsächlich**.
- Neun inaktive Git-Kopien mit GitHub-erreichbarem HEAD: **4,48 GB**.
- Sechs abgeleitete NFS-Extraktions-/Paketbäume (Original im Release): **4,5 GB**.

## Beibehaltene Belegung
- `~/development` 31 GB: überwiegend **laufende** Worktrees (Project-Aetherfall, Nexora-freebuff, Nexora-HR, freebuff-nfs-final, survey, junie-codingkern, opencode-completion).
- `~/Unity` 18 GB, `~/.gradle` 7,7 GB, `~/.local` 8,6 GB, `~/nexora-sdk` 4,0 GB (inkl. Flutter 3.38.10): notwendige Werkzeuge/Caches für laufende Arbeiten.
- Agenten-Sessions/Caches (`.junie`, `.hermes`, `.vibe`, `.opencode`) ca. 8,3 GB.
- Repositories ohne GitHub-Remote oder ohne erreichbaren HEAD bleiben erhalten; keine dauerhafte Ablage vorhanden.

## Offene Punkte
- Freigabe der 35,07 GB erfordert Genehmigung zum Neustart der drei Nexora.Server.
- Verlust der drei Flutter-SDK-Anpassungen und der `/tmp/opencode/nexora-personal`-Daten ist nicht rückgängig zu machen.
- Aetherfall-Entwicklungsauftrag bleibt **nicht fertig** (120-s-4K-Gameplayvideo, HUD, Rollen/Aufstehen/Ragdoll, visuelle Abnahme).
