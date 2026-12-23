# Serverweite Sicherung und Bereinigung – Stand 2026-12-23

## NEXORA-Testumgebung: ausdrücklich ausgenommen
- Die installierte NEXORA-Testumgebung (Serverdienste, Datenbanken, Geräteidentitäten, Zertifikate, Konfigurationen, Testdaten) ist vom Bereinigungsauftrag ausgeschlossen.
- Keine Löschung, keine Dienstneustarts, keine Konfigurationsänderungen und keine Eingriffe. Die drei laufenden Nexora.Server-Prozesse (PIDs 1173724/1177315/1482218) bleiben unverändert aktiv.
- Die zuvor gesicherten Erkenntnisse bleiben dokumentiert: 35,07 GB der Belegung sind 3 × 11,69 GB anonyme `/memfd:doublemapper`-Runtime-Zuordnungen, keine persistenten Projektdaten. Ein Neustart ist nicht beauftragt.
- Der PostgreSQL-Dump `nx_backup_20261223.dump` (SHA256 verifiziert) liegt im privaten Release; er dient nur der Datensicherheit.

## Ergebnis (außerhalb NEXORA)
- 197 GB gesamt, **143 GB belegt, 47 GB frei (76 %)**; zu Beginn 18 GB frei → **ca. 29 GB freigegeben**.
- Keine kostenpflichtigen Dienste, keine neuen Produktbuilds oder Projektversionen.

## GitHub-Sicherungen (verifiziert)
- Private Release `backup-20261223-nfs-artifacts` in `Timotechnik/Grafikprojekt-`: alle Assets per GitHub-SHA256-Digest geprüft; Dateien > 2 GB verlustfrei geteilt inkl. Prüfsummenlisten.
- Zuletzt ergänzt: `nfs-full-completion-work-20261223.tar.gz` (709.347.062 B, SHA256 `6113c5e6…`) plus Prüfsummendatei – beide Digests auf GitHub verifiziert, danach lokales `full-completion/work` entfernt (2,2 GB).
- Neun Backup-Tags für ungesicherte Arbeitsstände, per `ls-remote` verifiziert.

## Flutter-SDK: Verlustuntersuchung
- Das SDK wurde fälschlich als inaktive Projektkopie gelöscht (2,2 GB).
- Wiederherstellung der drei lokalen Anpassungen **erfolglos**: kein Git-Objektspeicher, keine Patches/Diffs in Agentenprotokollen, Shell-History oder Checkpoints; keine Sicherung.
- SDK exakt als **Flutter 3.38.10 / Dart 3.10.9** aus dem offiziellen Tag installiert. `flutter doctor`: Android-Toolchain ✓, Linux-Toolchain ✓, Netzwerk ✓, Geräte ✓ (kosmetische Channel-Warnung). Die drei Anpassungen bleiben verloren.

## Verifizierte Löschungen
- Hardlink-Deduplizierung inaktiver identischer Dateien: **5,16 GB**.
- 47 große lokale Kopien nach Release-Verifikation: 19,10 GB logisch, **10,18 GB tatsächlich**.
- Neun inaktive Git-Kopien mit GitHub-erreichbarem HEAD: **4,48 GB**.
- Sechs abgeleitete NFS-Extraktions-/Paketbäume (Original im Release): **4,5 GB**.
- `full-completion/work` nach Release-Verifikation: **2,2 GB**.

## Beibehaltene Belegung (außerhalb NEXORA)
- `~/development` 31 GB: überwiegend **laufende** Worktrees (Project-Aetherfall, freebuff-nfs-final, survey, junie-codingkern, opencode-completion).
- `~/Unity` 18 GB, `~/.gradle` 7,7 GB, `~/.local` 8,6 GB, `~/nexora-sdk` 4,0 GB: notwendige Werkzeuge/Caches für laufende Arbeiten.
- Agenten-Sessions/Caches (`.junie`, `.hermes`, `.vibe`, `.opencode`) ca. 8,3 GB.
- Repositories ohne GitHub-Remote oder ohne erreichbaren HEAD bleiben erhalten; keine dauerhafte Ablage vorhanden.

## Offene Punkte
- Verlust der drei Flutter-SDK-Anpassungen ist nicht rückgängig zu machen.
- NEXORA bleibt unangetastet; die 35,07 GB werden ohne Neustart nicht freigegeben.
- Aetherfall-Entwicklungsauftrag bleibt **nicht fertig** (120-s-4K-Gameplayvideo, HUD, Rollen/Aufstehen/Ragdoll, visuelle Abnahme).
