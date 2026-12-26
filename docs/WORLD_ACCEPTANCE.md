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

## 20 December — Wildland residency and complete sector lattice
The next block operates on the same living-world branch and production MainWorld.
- Replaced eager wildland creation with a main-thread, cooperative staged streamer. The 90 m habitat identities and all previous seeds/coordinates remain stable; 46 additional edge candidates make the 27×20 lattice span all 80 logical 240 m sectors. Invalid/water/hub candidates are still filtered. Terrain tiles, route colliders, settlements, mission props and world boundaries stay resident.
- Solid trees, crystal/rock meshes and their colliders are published atomically before a cell's plant detail. Existing 192 larger-plant candidates, 64×64 meadow strata, five blades per accepted candidate, original LOD meshes and materials are retained. Plant batches are flushed as soon as the existing 60k vertex threshold is reached; no whole-world geometry list or unique mesh accumulation. Terrain-only raycasts use the actual cached terrain colliders; the indexed fixed atlas road/structure blockers preserve the earlier physical exclusion without dependence on active neighbouring vegetation or moving actors.
- Standard render distance remains 480 m (legacy 230 m), with 115 m prefetch, another 90 m retention band, and conservative 80 m cell reach. Cooperative generation allows at most 24 slices and a soft 4 ms (legacy 2 ms) budget. It is not a guaranteed frame-time limit: atomic mesh upload / collider cooking and urgent reconstruction may exceed that budget. Mesh ownership, iterator cancellation, root disabling and range unregistration are explicit; shared tree/rock/material caches are not destroyed by eviction.
- Safety prefetch reconstructs nearby solids before checkpoint search, player relocation and boundary return, including 100 m outside the padded cell footprint. Wildlife plans are independent of current residency; actual spawning and movement require loaded scenery and a collider-clear position, with a bounded alternate-habitat search. No animal species or story progression was changed.
- The overhead map keeps the same 1024×768 real world projection, using 12 adjacent 256×256 captures of actual terrain/solid scenery with a margin. One new tile per frame; the existing geographic atlas texture remains visible until all 12 are assembled. Temporary tile residency is released after rendering; subpixel blade-level detail is omitted in the overview only, not the game. Existing gameplay residency is preserved. No new map labels, navigation or input changes.
- Editor capture explicitly materializes representative trees, all four rock variants and all five undergrowth regions from actual cells; moved inspection cameras load real local cells. A new Unity-only round-trip gate compares complete vertex, normal, UV, colour, index and transform fingerprints across opposite build orders; cancellation, mesh destruction and collider/visual agreement are checked in five regions. It intentionally fails if real reference geometry is absent. Existing non-streaming terrain and gameplay verification stays intact.

Verification: source regression CI run 50658564327 (#404) at c79c8d1 passed the 568-entry asset evidence inventory, 28-component SBOM, mission checks and all source checks, including 1,244,005 actual compiled C# assertions. That count includes repeated deterministic grid residency assertions; it is not a count of individually authored PlayMode tests. At the sampled positions, the policy admitted at most 240 standard, 112 legacy retention candidates and 16 urgent candidates (before habitat/empty filtering), not measured live memory. The subsequent map-tile/road-blocker commit 61d2ed1 also passed independent source CI (run 50658981598, #405): 1,250,499 compiled C# assertions, 12 atlas tiles, at most 100 candidate cells for one tile, 568 current asset rows and 28 SBOM components. Locally the full Python performance/source verification passed again; the SDK remains absent here.

Remaining acceptance: actual Unity compilation and PlayMode round-trip, 4K screenshots and full atlas assembly on the real renderer, device memory/frame-time profiling (including first-time tree cache and checkpoint rebuild), Android APK/G6, art approval and remaining #17–24 content. The new code has not been installed or visually accepted. Do not equate rule/source checks with Unity or device PASS. The root terrain itself is still resident, not fully streamed; sectors do not yet have asynchronous multithreaded terrain generation.

Follow-up review: normal wildlife refresh now invokes the bounded alternate-position search directly (including the original 36–210 m spawn bounds on every candidate), rather than bypassing it when its first position is blocked. This preserves both collision safety and the population cap.

## Civilian living settlements — next implementation block
- The existing 30 residents (six per settlement, five settlements) retain their authored IDs, mission unlocks, names, shifts and day/night duties. Sixty duty profiles map to nine concrete activity families. Work equipment is now fixed in the world instead of being carried along by the worker: instruments, repair benches, sorting/crate stations, watch posts, medical supplies, seedlings, radios and ledgers. Existing segmented character models are reused, with role-specific ambient hand/arm poses and moving tools at work.
- Courtyard routes use the actual courtyard floor, physical capsule checks, mission-visit exclusion and a weighted connected graph. Six deterministic layout variants reserve distinct day/night/rest anchors before unlocking any actor. Furniture footprints remain excluded during movement. Each accepted plan requires all three routes per resident; blocked routes wait or detour rather than teleport. This is a runtime planning policy, not yet proof all five actual courtyards pass in Unity.
- The existing clock controls duty transitions, mobile patrol/carry routes, paired meeting windows and weather pauses with hysteresis. Meetings require both unlocked residents to arrive nearby. They alternate ambient gestures; authored dialogue retains precedence. Storm pause is not a simulated shelter interior or a new conversation system. No new resident identities, economy, dialogue lines or mission progression changes.
- Ten existing civilian journeys follow the sampled road spline and terrain-checked shoulders, with distance/time progression, resident scenery prefetch, collision checks and spacing from the player or other traffic. Checkpoints use road-side grounding and keep the existing encounter/progression gates. No replacement straight-line route or off-world alternate spawn.
- The editor verification entry checks all 30 residents' planned physical routes and 90 distinct plots; two 3840 × 2160 staged reference captures use the real settlement architecture, production resident models and fixed props. These previews are not proof of actual unlocked gameplay.
- Added source-linked deterministic rule regression coverage for all minute-level daily schedule samples, role assignments, paired meetings, storm hysteresis, fixture crossings, blocked graph detours and repeatable journey phases. Python source checks also cover the integration edges. Actual Unity compilation, physical graph validation, visual capture, scene playthrough, Android device and art acceptance remain open in this environment. No claim of 4K capture or a new APK is made by this source-only run.

Verification evidence: GitHub source regression run 50660746988, at c674e8fcd46f69a932cc9f1bde3333bca559c1bf, completed successfully. the earlier implementation checkpoint (43ccd97) failed on a duplicate local variable name in the C# test harness; the follow-up corrected that compile error without changing the production schedule rules. The successful run reports CIVILIAN_RULES_PASS (30 profiles, nine duty families, 43,200 minute-level cases plus fixture, route and traffic checks) and WILDLIFE_RULES_PASS (1,469,484 assertions across all linked production-rule suites). Mission route, campaign, release guardrails, asset inventory (571 rows) and 28-component SBOM checks passed. The local Python performance/source verification returned 0; standalone campaign verification in the partial local snapshot could not read the omitted workflow file, but the complete repository checkout passed in CI. These are source and pure-rule checks, not Unity or Android runtime acceptance. Main is not merged.

## 22 December — Regional precipitation and wetness continuity (Issue #23)

Continuation of living-world commit `43ac72ea1ece7b57e970894f6800c193ada17b46` on an isolated weather review branch. No changes to the authored world layout, player controls, Lyra assets, story or animal identities.

- Regional weather now shares one source-linked rule set: zones 0 and 3 emit rain, zones 1/2/4 emit aerosols (mist or dust). Rain uses a separate bounded world-space emitter with falling stretched transparent particles; aerosols retain the existing regional drift. Visual rain, listener rain audio and sheltered emission use the same threshold. Entering shelter or teleporting clears both emitters; weather particles carry no colliders and no per-particle actors. Upper bounds are 192 rain and 96 aerosol particles, and 38/96 rain or 12/24 aerosol emissions per real second in legacy/quality modes at full strength. These are configuration limits, not GPU benchmarks.
- Ground wetness no longer instantaneously follows storm strength. A bounded 600-second history (10-second bins, at most 62 samples, refreshed at most once per saved gameplay second except region/time changes) reconstructs the local rain film from the existing deterministic Perlin weather. Wetting and drying use an exponential response with daylight, wind and regional humidity; non-rain regions have only baseline humidity, not a fictional rain film. The value is independent of the listener's roof. Region changes blend the rendered global scalar over time. Existing terrain, asphalt, rock and foliage consumers are preserved; the global scalar remains a near-player approximation, not independently simulated precipitation for every remote terrain pixel.
- Source checks protect the shared rain/audio/material integration. The independent .NET harness links the exact production weather rules and checks thresholds, roof exclusion, particle budgets, invalid inputs, time replay, drying, constant-forcing step subdivision, bounded work and region transitions. Editor preflight additionally samples the real Perlin field, while the actual MainWorld capture gate requires both live emitters and verifies their separate capacities/world-space falling rain configuration.

Verification in this environment: **8 local targeted Python source integration checks passed** (foliage, ground, rock, asphalt, water, celestial cycle, capture isolation, habitat audio). Full checkout source CI must pass at the committed HEAD; no local .NET SDK or Unity installation is available. The new Unity editor/play-mode gate and real rain/clear-sky 4K rendering, visual rain/streak quality, sheltered view, material drying, Android GPU/RAM/frame time, PS5/HUD and full Issue #23/#17 acceptance remain NOT_RUN. Rain streaks are a bounded local visual effect, not individual physical droplet collision or a full-world weather fluid simulation. No isolated APK and no issue closure.

Unity acceptance must run the same `Aetherfall.Editor.ProjectBuilder.CaptureGameplayViews` path at this committed branch and additionally inspect the actual rain-enabled zones in live gameplay (open sky, shelter, region crossing, save/reload and post-rain drying). Capture real matched camera views at 4K and profile the actual Android target. Report any missing render or runtime gate as blocked, not PASS.

Verified source CI: [run 51146564662 (#448)](https://github.com/Timotechnik/Project-Aetherfall/actions/runs/51146564662) completed successfully against `7a77515bddacd29fbebe409986126115463efe42`. Its actual log contains `REGIONAL_WEATHER_RULES_PASS 31561 assertions` and `WILDLIFE_RULES_PASS 1501045 assertions` (aggregate linked C# rules, including the repeated lattice and schedule cases). The complete checkout source regression, save-crypto/Keystore, asset inventory (572 rows), SBOM (28 components), campaign, combat and mission route checks passed. The runnable Unity assembly, visual/PlayMode rain acceptance and Android target measurements are still NOT_RUN; the source CI is not evidence that these gates passed.

## 22 December — Distance-dependent undergrowth geometry and safe replacement (Issues #20, #24)

Continuation of the integrated weather review HEAD `8115078237acb025facc6cd1204a0a9b42837497`.
This block changes world undergrowth only: no Lyra/character-model changes, no new
species/locations, no change to missions, controls, water, terrain relief or rock/tree colliders.

- The existing 90 m habitat cells and 240 m sector ownership, seeds, plant/grass
  candidates, placement, terrain filters, scale, leaf and blade counts remain unchanged.
  Near meshes keep precisely the original tessellation. Farther away only the analytic
  blade/leaf/stem tessellation is reduced; no silhouette cards are substituted.
- Wild undergrowth now selects full, medium or far geometry using the closer of the
  player/camera distances to the padded cell footprint. Full-detail enter/exit are
  70/100 m (50/75 m in the existing legacy mode); medium enter/exit are 180/225 m
  (120/160 m legacy). These are initial conservative source parameters, not visually
  approved distances. The existing meadow density tiers also use the corresponding
  tessellation, keeping the near tier exact.
- A five-section authored grass blade has 11 vertices and nine triangles;
  medium has seven vertices/five triangles, far five vertices/three triangles.
  Each retained blade's base, tip, curve, wind endpoint weights and placement are
  unchanged. Leaves keep the same petiole/tip and analytic contour function with
  fewer intermediate samples, stems use fewer radial sides.
  The triangle ratio is a geometric count, **not an FPS or GPU-time measurement**.
- A cell keeps its old, visible detail until a complete replacement is ready.
  Each replacement is created under an inactive root; the existing main-thread
  work-slice/time budget is used, at most one unfinished detail job globally.
  If a newer tier is selected, or a distant job delays urgent near work, the hidden
  job and unique meshes are disposed, not the visible stage. Empty cells stay
  cached, and eviction/disposal also clears pending work. Solid scenery and its
  collision-prefetch behavior are untouched. Editor reference capture explicitly
  builds full tessellation in a temporary scope; player residency is preserved.
- The standalone .NET production-rule harness tests boundaries, camera-band
  hysteresis, direct jumps, invalid inputs, profile budgets across the atlas,
  tessellation monotonicity and pending-build eligibility. Unity regression code
  additionally checks actual blade/leaf counts, nondegenerate topology, base/tip
  and wind endpoints; the real-world round-trip gate is extended to exercise
  near → medium → far → cancelled upgrade → near in all five regions, checking
  previous-view retention, stale mesh disposal, vertex count decreases and
  identical full-detail/solid fingerprints on return.

Verification at initial implementation: three local targeted Python source suites
passed (regional undergrowth, meadow variants, landscape streaming); whitespace
check passed. A separate analytical equal-density lattice calculation over 308
sampled player/profile placements produced 40–47% of the former grass-blade
triangles for initially requested cells. This is a geometric model, not measured
scene geometry, frame rate or memory. Full repository CI is required against
this review branch. Unity/Android are not installed locally; the actual Unity
mesh tests, playable world capture and target device GPU/CPU/RAM quality and
smoothness gates still require execution. Visual matching and threshold tuning
must be performed with the same cameras before claiming no visible quality loss.
No issue closure, no isolated APK, and no merge into main.

Verified CI: [run 51153430463](https://github.com/Timotechnik/Project-Aetherfall/actions/runs/51153430463) completed successfully against `c040b8d04c415af8d93ce1b4de99bc7c3382669a`. The real job log reports `UNDERGROWTH_LOD_RULES_PASS 605 assertions, 308 atlas/profile samples` and `WILDLIFE_RULES_PASS 1501650 assertions` (aggregate linked C# rules), alongside all source regression, campaign, combat, route, release-guardrail, AES-GCM/Keystore, asset-inventory (572 rows) and SBOM (28 components) checks. Initial run 51153246692 stopped on six stale source-byte inventory hashes; the following commit refreshed exactly those hashes while preserving all rights/owner-review flags. No Unity rendering/assembly or Android device benchmark was performed by this CI; these gates remain NOT_RUN.

## 22 December — Production ground materials (Issue #18)

On top of the undergrowth LOD review, nine original ground families have been baked at full 4096 x 4096 resolution: Earth, Sand, Grass, Rock, Mud, Gravel, Moss, Asphalt, ForestFloor. Each has a color/roughness master, normal/height/AO master, and 16-bit height master. **27 masters were actually generated and decoded locally**; the 18 mip-ready 1024 x 1024 runtime derivatives and their hashes are committed under `GroundMaterials/Runtime`. Full-resolution raw masters are reproducible from `Tools/bake_ground_materials.py` and not duplicated in Git history (about 630 MiB). No snow map, external texture or invented location is used.

The editor import gate validates byte hashes, source hash, complete family order and dimensions, creates shared mipmapped texture arrays under Resources/GeneratedGround, and refuses stale/missing data. BuildFromCI, scene generation and CaptureGameplayViews prepare these assets; the editor play gate also prepares them. The real WorldAtlas terrain and paved road meshes now share the same nine-family material source. Ground and physical surface sampling use all nine weights globally; erosion, terrain heights, reference-tree/vegetation gates, mission sites and colliders have not been expanded or altered. Physical road coverage stays consistent with the visible ground. Material-specific pigments, sand ripples, stone shapes, fissures, leaf litter and roughness/ambient occlusion are generated without directional light baked into color. Triplanar projection is used for steep faces, near-normal response fades 14–32 m, and baked color fetches fade 42–95 m (shorter legacy range); the far palette is calculated from the real derivatives. Existing regional wetness controls appearance and local depressions can acquire a water-film highlight. One bounded, collider-free near-camera mesh adds grape-sized gravel and curled litter where the sampled ground is suitable (max 588 candidates, legacy 300), with no detail on roads or in water. Capture cameras refresh the same mesh and restore the player-camera view.

Next preview: use `Aetherfall.Editor.ProjectBuilder.CaptureGameplayViews` on this branch. Existing real MainWorld captures automatically use the new materials. It additionally requests one 3840 x 2160 in-world view per family, records sample weight/position/actual hit shader and SHA-256, and reports a capture failure if no real visible sample can be found. These are capture instructions, not images claimed to have been rendered. Existing dry/wet comparisons remain enabled.

Offline verification: 3 numerical tests (including nine-family repeatability, physical normal/height correspondence and periodic noise), runtime PNG signature/CRC/scanline decode and SHA verification for 18/18 assets, full 27/27 master PNG verification, and targeted terrain, weather, asphalt, integration source checks. The local checkout does not contain Unity or the complete campaign data. Actual Unity compilation, texture-array import, live surface captures, visual photorealism review, complete PlayMode and Android performance/installation remain **NOT_RUN**. This branch is a review candidate, not an accepted Issue #18 or standalone APK. Owner approval of generated artwork and final visual quality remains required.

## 22 December — Combined world build candidate
Base `0971c8564ffd6719bd3da736290e7f33befeeabe` already contains the world integration, living world, weather/hydrology, undergrowth LOD and nine-material ground production branches. This review is deliberately separate from main's divergent ground experiments and Lyra's independently edited character branch.

- Grass in eligible wild habitat cells now uses a nonoverlapping 90 m footprint clipped at the map edge, rather than an 82 m footprint displaced randomly in each cell. The ground sampler supplies density, slope, shore and road gates for both wild grass and near-player meadows. Existing tree/rock placements and large-plant sites are unchanged. Terrain-only raycasts retain the fixed obstacle checks for wild grass. Real visual coverage and vegetation alignment still require Unity review.
- Trees use three real mesh LODs, with original high and medium builders retained and a simplified third canopy with fewer sprays/leaves and leaf sections. The third renderer does not cast shadows. No new tree species, colliders or gameplay sites added. Far ground uses the material tint instead of allocating grass geometry across the entire solid-scenery distance. The undergrowth prefetch/retention ranges are separate from those of collidable scenery; the existing renderer hysteresis is included in the shorter budget.
- Source-only verification: targeted tree/meadow/wildland integration checks passed. Added production-linked rule assertions and a Unity-only test of the actual three-level tree geometry across all 40 regional form/variant combinations. Full CI and actual Unity compile, rendered scene and device profile must succeed before acceptance. No fabricated FPS, screenshot or APK.

### One real complete-world Unity run (not a staged asset showcase)
- The new editor entry `Aetherfall.Editor.ProjectBuilder.CaptureCompleteWorld` regenerates MainWorld from the same GameBootstrap used by the game. It performs the existing material/mesh preflight, checks actual terrain/road collision geometry and settlement routes and wildlife habitat records. It samples 64 genuine terrain triangles in each of the 80 geographical sectors (including the shortened northern row), then runs the existing solid/undergrowth generators for every eligible 90 m cell, one temporary cell at a time. Counts come from the production mesh and placement paths, not a pre-generated inventory. Mesh totals include all generated LOD assets, not frame draw counts. Empty or excluded cells are explicitly permitted where terrain, missions or habitat forbid vegetation.
- Nine separate 3840 × 2160 views (five habitat regions, forest, rock, road and water) use actual camera-centred scenery residency, the existing nearby meadow generator, production textures, normal LODs, real colliders and camera-scoped distance/frustum/shadow visibility. The preview does not move campaign objects or introduce isolated sample models. The runtime weather is the current scene's live weather state, not independent weather simulation for each distant camera. No GPU frame-rate claim follows from these images.
- `Tools/build_complete_world.sh --preview-only` invokes the real Unity editor with a graphics device (Xvfb on Linux), validates the 80-sector report, verifies exactly nine non-empty, SHA-256-pinned 4K PNG data streams and generates SHA256SUMS. Use an isolated test checkout/profile, Unity 6000.3.31f1, the existing offline voice generation dependencies, and a valid Unity license. It emits progress and logs, exits nonzero on any failure, and writes under `build/world-preview/<full Git commit>/`. The optional `--android` flag additionally regenerates the same MainWorld, builds ARM64 Android, and uses the existing approved signing and APK validation path (requires the existing test signing credentials and Android toolchain). No security or artifact-upload guardrail was removed.
- The previous commit's source verification succeeded ([run 51184640328](https://github.com/Timotechnik/Project-Aetherfall/actions/runs/51184640328)). Local evidence-verifier contract tests exercise valid PNG parsing, malformed/truncated/wrong-size PNG rejection, incomplete coverage and mismatched family counts. Those synthetic test fixtures are not rendered game images.
- **Open gates:** Unity is not installed/licensed in this coding environment, so actual C# Unity compilation, MainWorld PlayMode execution, picture review, APK creation/installation and Android fps/GPU/RAM are NOT_RUN until the new command succeeds on the Unity machine. The separate Lyra review branch is intentionally not merged while its skinning and movement fixes are in progress. Main is unchanged. No completed masterplan or photorealism/owner acceptance is asserted.

## 23 December — European tree production code and distance budget

On the merged world/Lyra branch, replace the generic regional tree geometry with
seven habitat-selected original species: oak, beech, birch, spruce, pine, willow
and alder. Each uses three distinct height/radius/crown age stages and two shared
geometry variants (42 combinations before the reference-oak material flag).
The production cell generator selects the species and age from stable coordinate
hashes, real moisture and shore samples; additional isolated riparian candidates
use the existing route, structure, mission and water clearances. No story site,
road or terrain height has changed. Local spacing rejects coincident trunks.
The existing reference-sector oak stays oak.

A continuous tapered spline trunk, buried buttress-root sweeps, attached main and
lateral branches, terminal shoots, species foliage contours and drooping willow
shoots replace the former regional recolouring. All LODs retain main branch
anchors; only the fine twig and leaf geometry is reduced. Bark/foliage wind
weights are continuous by tree height, including at the joints. The trunk
collider follows the species and age radius and length; tree inclination no
longer follows the full slope normal. High/medium LOD screen heights are
0.24/0.07, and the final LOD is 0.008, with its own instanced shader variant
that omits four detail texture fetches and disables shadow casting.
These are source-level workload changes, not GPU measurements.

The source-linked .NET harness checks the seven profiles, all age stages,
determinism, bounded cache keys, crown envelopes and habitat selection.
The Unity geometry regression iterates all 42 species/age/form combinations
and three actual LOD meshes, checking finite vertices, complete indices,
nondegenerate triangles, deterministic repeat geometry and root burial.
These editor checks are authored for the next Unity run; no new screenshot,
video, Unity compilation, FPS measurement or visual quality acceptance is claimed.

### Close-range plant placement and full species coverage gate

Commit b72c8b2 passed all source regression checks in GitHub run 51222401975,
including the compiled tree rules. High-density near meadow patches now check
the actual terrain triangle height against fixed, sector-indexed collider
obstructions. The settlement architecture is indexed after reconstruction
and one physics transform sync, before the first gameplay frame; dynamic
actors and wildland cells are not added to the index. The sampled terrain
height is reused, avoiding a duplicate terrain ray for every candidate.
Distant wildland and meadow meshes share the texture-free low-cost
vegetation shader variant.

The real MainWorld coverage walk now records species and age counts from every
actual tree's three LOD meshes, including per-sector counts, with an explicit
failure for mismatched LOD identities, absent species/ages or inconsistent totals.
No new location or forced species instance is inserted for the sake of passing
this test. The evidence parser and six fixture tests (including preservation of
total counts while dropping a species) exercise the report contract. Actual
Unity coverage and collision/visual checks remain for the existing Unity build
machine. No video or screenshots have been rendered in this task.

### Ambient native aerial fauna

Commit c20a4f3 passed the complete source regression in GitHub run 51223071947.
New original procedural blackbird and peacock butterfly bodies use closed,
smoothly tessellated mesh profiles, feather strips, patterned curved wing
geometry, eyes, beak, legs and paired articulated wings. A single shared
vertex-colour material, with no imported models or image textures, supplies
both species. Four birds and ten butterflies maximum (two/four legacy)
are pooled near the active player; distant animals have no active update.
At most one successful activation per 0.45 seconds. Candidate paths must
pass the actual meadow, dry-ground, slope, road, fixed obstruction and
resident-collision gates. Birds fly, glide, land and fold their wings;
butterflies flutter and close their wings at rest. Nearby player movement
interrupts rest; storms and nighttime suppress activity. The runtime
checks motion against scenery through a swept central body volume.
These are ambient, non-colliding creatures: no changes to quests, saves,
controls, combat or the existing deer population.

The world installation uses the same WorldAtlas; the real editor regression
constructs and validates the six actual body/wing meshes and the mandatory
shader is checked by the existing build entry point. Production-linked
C# rules cover habitat/weather exclusions, population caps, residency
hysteresis, bounded flight and grounded endpoints. These meshes are original
procedural additions, not externally supplied species templates or
photorealistic art-approval evidence. The remaining boar/fox/hare and other
terrestrial species have no supplied approved templates. No Unity rendering,
build, video, device FPS or full masterplan acceptance is claimed here.


### Shared, non-recording Unity preflight

The complete source regression for fb81429 passed in GitHub run 51224034325.
The Unity menu Aetherfall / Verify world code and assets now prepares the
verified nine-family runtime material arrays, checks the mandatory imported
shaders (including aerial fauna) and runs the existing production-linked
terrain, water, road, vegetation and animal mesh checks. Both the actual
Android build method and Lyra's existing MainWorld gameplay preview call the
same preflight and abort if a check fails. The non-recording preflight does
not call the ground material raster differential test; that remains mandatory
in the existing full visual capture path, which requires a graphics device.
The new code does not start a build, render or record a video by itself.
Unity compilation, execution of these checks, actual visual quality and the
Android/device acceptance gates have not been independently run here.

## 23 December — Natural human action pass

The real first-person PlayerController now runs a bounded sprint/crouch roll
(Shift+C while moving, or hold the existing sprint control and tap crouch
on touch/PS5), using the existing collision capsule and movement API.
Rolling requires dry grounded movement, sufficient energy, no aiming or held
freight; wall contact or losing ground cancels it. The capsule bottom is
preserved, standing clearance is checked, and weapon/new-grab actions are
suppressed while the body is locked. The camera and equipment react to the
body compression without a disorienting full first-person camera revolution.
Landing severity uses pre-contact downward speed; short steps remain normal,
hard landings have a finite recovery. Vehicle/death/teleport reset transient
motion. No mission, damage multiplier, save, input mapping or item authority
has changed; the existing glove remains the actual freight manipulation path.
Production timing/gates are source-linked in the existing .NET harness.
Unity runtime, collision edge cases and visual acceptance remain NOT_RUN here.
