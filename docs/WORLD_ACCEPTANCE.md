# World acceptance — living-world review, 2026-12-20

Basis: world integration commit `9e94d9dedf4262cb5d9a3e743d08dddadaf8d695` (Issues #17–24).
This is a continuation of that world, not a separate scenario. Main and the Lyra review branch are untouched.

## Implementation
- The single always-running reference deer is replaced by deterministic habitat records on the existing 240 m sector grid. Each suitable sector can hold at most three deer, using the existing 13-bone weighted organic mesh. Seeds do not modify Unity's global random stream.
- Habitat and movement use the authoritative atlas surface, including slope, shore distance, road mask and vegetation. Settlements and mission areas are excluded; solid collider checks and herd spacing prevent spawning inside scenery or another deer. The existing surface sampler interpolates the actual terrain triangles.
- Needs advance only during local active play. Thirst, forage, fatigue, dawn/dusk, weather and direct player/group alerts drive actual resting, grazing, water-seeking, drinking and fleeing. Inland moisture forage is an explicit design choice where the atlas has no reachable water. No new lakes, animals, story IDs or underwater terrain were invented.
- Actors are activated gradually at 36–210 m and retired outside 275 m, with 12 rigs maximum (6 legacy). Pooled actors have independent needs records and shared material. No full-world skinned allocation; no permanent simulation of distant animals. Positions and needs remain in memory during pooling, not across a save/load.
- Existing editor capture now selects real habitat members, verifies habitat records and population limits, and requires a multi-animal 3840×2160 scene capture plus existing skin/pose/weather and gait captures.
- Existing WorldSurfaceRegressionChecks now include behaviour and state transitions; the source checker protects the integration. No threshold was lowered.
- Spatial wind/foliage and shore-water loops are derived from actual nearby atlas samples, with road exclusions, weather strength, fades and two local emitters. Non-spatial rain follows the existing precipitation zone and roof shelter; fog and dust do not trigger rain. The three original generated clips contain no recorded calls or external samples; audio audition remains open. Editor tests check the source samples, deterministic PCM output, finite bounds and zero endpoints.
- Meadow patches keep one consistent 19×19 candidate lattice; medium/far tiers use deterministic nested subsets, so retained plants do not move on LOD change. New patches remain near-only, existing patches survive one extra ring, and old LODs stay until the new mesh has been generated. Frame generation is limited by both the patch count and a post-patch stopwatch threshold, not a hard maximum frame time. Maximum retained grid: 81 quality / 49 legacy patches, including empty cells; actual RAM/FPS impact remains unmeasured.
- Other animal species, birds, insects and predator/prey interactions remain unimplemented: original species templates explicitly required by #23 are missing. Additional animation and photorealistic art review remain necessary.

The existing static CI failed before this work because its asset-rights hash inventory was stale. Textual entries were updated from their exact bytes without changing provenance or rights statuses. Binary SHA-256 values for GroundDetail, GroundRoadForest and GroundSecondary were obtained from the real GitHub source-run 50655992989 against commit d1fdd81 and recorded exactly; the inventory check remains fail-closed and reports missing/stale paths and hashes. GitHub source-run 50656093523 at ed1b05b verified the complete 565-row inventory, 28-component SBOM, and all source checks including 272 compiled wildlife assertions. Meadow streaming changes add one source to the inventory and require the new HEAD CI to revalidate.

## Verification status
| Gate | Result at this review |
|---|---|
| Static/numerical source checks | PASS: `python3 -B Tools/verify_performance.py` on all pinned source inputs (includes grid/route/terrain checks and checked integration hooks). |
| Independent .NET rules | PASS for wildlife at ed1b05b (272 assertions from GitHub run 50656093523). The harness now includes source-linked meadow rules for nested LOD and retention; rerun at new HEAD. NOT_RUN locally because the SDK is absent. |
| Actual Unity compilation / editor behavioural and mesh regressions | NOT_RUN; Unity Editor and C# toolchain are absent from this execution environment. |
| PlayMode habitat/locomotion, real 4K scene render | NOT_RUN; requires the actual Unity environment. |
| Full #17–24 masterplan | OPEN (complete species/template inventory, visual quality, terrain/architecture/streaming and full-world runtime acceptance still need verification). |
| Android ARM64, installation, PS5/HUD, 30 FPS | NOT_RUN; no standalone APK from this block. |

Unity continuation: run the existing `Aetherfall.Editor.ProjectBuilder.CaptureGameplayViews` entry point with the real Unity 6000.3.31f1 in Xvfb on this exact review branch, using a fresh capture output directory and `AETHERFALL_CAPTURE_COMMIT` set to the checked-out SHA. The routine invokes WorldSurfaceRegressionChecks before entering play, then produces integrated MainWorld captures including `deer-habitat-herd-4k.png`. Inspect the log, image, visible gait, terrain contact and actual runtime performance. No PASS for missing captures; do not close issues or merge to main until independent full acceptance is done.
