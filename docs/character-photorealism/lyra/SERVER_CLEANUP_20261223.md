# Serverweite Sicherung und Bereinigung – 2026-12-23 (Fortsetzung)

## Methode
- 32 Git-Projekte, 368 Dateien > 40 MB und alle laufenden Prozesse/tmux-Panes inventarisiert.
- Große Projektdateien per SHA-256 dedupliziert: 129 eindeutige Inhalte, 22,48 GB eindeutig, 9,59 GB redundant.
- Ungesicherte Arbeitsstände nicht-destruktiv als Git-Tags gesichert (temporärer Index; Worktree/Index/Branch anderer Agenten unverändert).
- Große NFS-Artefakte in die **private** `Timotechnik/Grafikprojekt-` Release-Ablage hochgeladen; keine Zugangsdaten, keine Weitergabe an öffentliche Repositories.

## GitHub-Release-Backup
- Release: `backup-20261223-nfs-artifacts` in `Timotechnik/Grafikprojekt-` (privat).
- 30 Assets, **12,99 GB**, jeweils per GitHub-Digest `sha256:…` gegen den lokalen Hash verifiziert.
- Drei Dateien > 2 GB verlustfrei geteilt (`1900M`-Teile) inkl. `*.sha256`-Prüfsummenliste: `STREAML2RA.jdlz_recompressed.bin`, `STREAML2RA.full_remaster.bin`, `0compressed.zip`.
- Ein vollständiges Manifest (`github_backup_manifest_20261223.tsv`, SHA256/Größe/Kopien/Klassifikation/Pfad) liegt ebenfalls im Release.

## Weitere gesicherte Arbeitsstände (Tags, per ls-remote verifiziert)
- Neun Backup-Tags für ungesicherte Änderungen in Project-Aetherfall, Aetherfall-meadow, freebuff-nfs-final, Nexora-freebuff, full-completion, playtest-src, DevOrchestra u. a.; HEADs wurden als Vorfahren der Tags bestätigt.

## Lokale Bereinigung
- Hardlink-Deduplizierung identischer Dateien in inaktiven Pfaden: 16 Links, **5,16 GB** freigegeben; alle Pfade und Inhalte blieben erhalten.
- 47 große lokale Kopien nach verifiziertem Release-Backup gelöscht: 19,10 GB logisch, **10,18 GB tatsächlich** freigegeben.
- Drei inaktive Projektkopien entfernt, nachdem HEAD als Vorfahre eines verifizierten Backup-Tags bestätigt war: Aetherfall-meadow-Worktree, playtest-src, DevOrchestra-aider-core.
- **Keine** laufenden Agenten, getrackten Dateien oder nicht gesicherten Daten gelöscht.

## Beibehalten und Begründung
- Aktive Agentenpfade: Project-Aetherfall, Nexora-Worktrees, freebuff-nfs-final, opencode-benchmark, survey, junie-codingkern, opencode-completion, powercoder.
- Weitere Projektkopien bleiben, weil sie laufend genutzt werden können oder nicht vollständig auf GitHub sicherbar sind (kein Remote, private/Third-Party-Inhalte, ignorierte Builds).
- `nexora-sdk/flutter` ist ein Upstream-Fremdrepo mit lokalen Änderungen und wurde nicht verändert.

## Festplattenstand
- Start dieser Fortsetzung: 18 GB frei (91 %).
- Nach Sicherung/Bereinigung: **37 GB frei (81 %)** auf `/dev/sda1` (197 GB).

## Offene Punkte
- Der Aetherfall-Entwicklungsauftrag bleibt **nicht fertig** (120-s-4K-Gameplayvideo, HUD-Aufnahme, Rollen/Aufstehen/Ragdoll, visuelle Abnahme).
- Verbleibende große Daten sind überwiegend aktive Worktrees, Toolchains oder nicht zur Veröffentlichung geeignete Third-Party-Inhalte.
