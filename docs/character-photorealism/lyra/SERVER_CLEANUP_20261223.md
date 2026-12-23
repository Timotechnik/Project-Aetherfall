# Serverweite Sicherung und Bereinigung – 2026-12-23

## Umfang und Methode
- Serverweite Bestandsaufnahme aller Git-Projekte unter `/home/developer` (32 Repositories), Speicherverbraucher und laufender Prozesse.
- Aktive Agenten wurden anhand laufender Prozesse, deren Arbeitsverzeichnisse und tmux-Sessions identifiziert und **nicht verändert**.
- Ungesicherte Arbeit wurde **nicht-destruktiv** als Git-Tag gesichert: temporärer Index, keine Änderung an Worktree, Index oder Branch anderer Agenten.
- Zugangsdaten und Dateien > 40 MB wurden ausgeschlossen; keine Secrets veröffentlicht.

## Geschützte aktive Arbeitsdaten
- `/home/developer/development/grafikprojekt/Project-Aetherfall` (+ Worktrees `Aetherfall-meadow-issue35`, `u-bernimm-...`)
- `/home/developer/development/nexora-freebuff-20261211.cXVInt/work`, `nexora-hr-worktree`, `freebuff-nfs-final`
- `/home/developer/development/opencode-benchmark`, `survey.nODqC7/repo`, `junie-codingkern-issue4/jarvis`, `opencode-completion.drqom3pd/source`
- Laufende Agenten/Services: opencode, dotnet-Nexora-Server, kilo, cline, powercoder u. a.; deren Verzeichnisse blieben unangetastet.

## Auf GitHub gesicherte ungesicherte Arbeitsstände (Tag → Commit, per ls-remote verifiziert)

| Repository | Backup-Tag | Commit |
| --- | --- | --- |
| `/home/developer/development/devorchestra-aider-core-20261210` | `backup-20261223-180108-fd3ea51f-devorchestra-aider-core-20261210-` | `2341685bcd8d2d7c235910b973d7c8e306c0c043` |
| `/home/developer/development/devorchestra-rc1-review` | `backup-20261223-180108-5534d705-devorchestra-rc1-review-` | `c11febf280e6740e8ba2dbe1428e5d6453e85f82` |
| `/home/developer/development/freebuff-nfs-final` | `backup-20261223-180108-5dc944f-freebuff-nfs-final-` | `c9626efe0c6b6e58e4ed68c2b478fa694340ceaa` |
| `/home/developer/development/grafikprojekt/Aetherfall-meadow-issue35` | `backup-20261223-180108-7553bd4-Aetherfall-meadow-issue35-` | `51a5c31da8d5b6386e5385d3c0c768bcda4677b7` |
| `/home/developer/development/grafikprojekt/Project-Aetherfall` | `backup-20261223-180108-9e94d9d-Project-Aetherfall-` | `2db648a6305d77cbb6398ab8b3bb74fab8b1318e` |
| `/home/developer/development/grafikprojekt/full-completion/repo` | `backup-20261223-180108-599a4c5-repo-` | `925fa8747ba9548515c4c59dad1753eebd549bf7` |
| `/home/developer/development/grafikprojekt/playtest-src.YziZD7` | `backup-20261223-180108-2db4084-playtest-src.YziZD7-` | `50766f7e17f23f1be31930709967349b12bd8969` |
| `/home/developer/development/junie-jarvis-server-20261211/devorchestra-reference` | `backup-20261223-180108-9ed893f4-devorchestra-reference-` | `e18a3fe9fc08182db18dd9d149c1892842bd6f95` |
| `/home/developer/development/nexora-freebuff-20261211.cXVInt/work` | `backup-20261223-180108-cad64b5f-work-` | `b669c53f56a8388c4f6c53fb371e603807600567` |

Alle neun Tags wurden direkt gegen GitHub geprüft: lokaler Commit = entfernter Tag-Commit.

## Nicht gesichert / ausgeschlossen
- Dateien über 40 MB (GitHub-Limit 100 MB pro Datei): u. a. `STREAML2RA.jdlz_recompressed.bin` (2,2 GB), Remaster-Tarballs (353 MB) und `STREAML2RA.BUN` (532 MB). Diese verbleiben lokal; ein GitHub-Upload ist ohne Git LFS bzw. Release-Assets technisch nicht möglich.
- Repositories ohne GitHub-Remote (lokale Benchmarks, Fixtures, einzelne Arbeitskopien): kein zugehöriges GitHub-Repository vorhanden; Daten blieben unangetastet.
- `flutter/flutter` (`nexora-sdk/flutter`) ist ein Upstream-Fremdrepository; dort wurden keine Backups gepusht.

## Lokale Löschung
- Entfernt: eigener abgeschlossener Auftrags-Worktree `Project-Aetherfall-weapon-photorealism` (2,6 GB) und `/tmp/opencode` (1,5 GB) nach verifizierter Sicherung des Aetherfall-Branches.
- **Keine weiteren Projektkopien gelöscht**: alle übrigen Repositories gehören laufenden oder potenziell fortsetzbaren Agenten bzw. enthalten nicht auf GitHub sicherbare Build-Artefakte. Löschung wäre Datenverlust und verstieße gegen den Schutz fremder Arbeitsdaten.

## Festplattenstand nach Bereinigung
- `/dev/sda1`: 197 GB, 171 GB belegt, **18 GB frei (91 %)**.
- Große Verbraucher bleiben: Unity-Toolchain 18 GB, grafikprojekt 36 GB (überwiegend aktive Worktrees), nexora-SDK 5,4 GB, Gradle-Caches 7,7 GB, Agenten-Sessions/Caches.
- Eine weitere Freigabe erfordert die ausdrückliche Stilllegung der anderen Agenten bzw. Git-LFS/Release-Ablage für Großartefakte.

## Offene Punkte des Entwicklungsauftrags
- Der Aetherfall-Entwicklungsauftrag bleibt **nicht fertig**: 120-s-4K-Gameplayvideo und visuelle Abnahme sind offen (siehe `STATUS.md` und `GAMEPLAY_VIDEO_REPAIR.md`).
- HUD ist IMGUI und wird in der headless RenderTexture nicht erfasst; Rollen/Aufstehen/Ragdoll sind nicht implementiert.
