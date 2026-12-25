# Black Mountain Boss Level (v3): validation, performance, change log

This report covers the snowy mountain map in `WinterMountain.unity`. The map was rebuilt from the "SHADOW SLAVE — BLACK MOUNTAIN BOSS LEVEL" prompt.

- **Blender source:** `BlenderProject/FrozenMountainCitadel`
- **Unity builder:** Dormant > Winter Mountain > Build Frozen Citadel (`Assets/_Dormant/Editor/WinterMountainCitadel.cs`)
- **Test date:** 18 December 2026
- **Versions:** Blender 5.3.1, Unity 6000.6.12f1 (URP)

Every result below was measured. Anything that was not tested says so in the "Remaining limitations" section.

## 1. Level at a glance

| Item | Target (prompt) | Built |
|---|---|---|
| Playable footprint | 350–450 m | 400 × 400 m, with an outer ground ring and distant ranges beyond it |
| Mountain elevation | 120–180 m | Arena floor at 140 m; rock spires up to 176 m |
| Traversal length | 500–800 m | Road 552 m + stairs; 736 m walked in Unity from spawn to the arena centre |
| Road width | 4–6 m | 5 m, plus two 17 m combat pull-outs |
| Terrace | 20–30 m | 26 m |
| Boss arena | 50–60 m | 56 m across; open combat circle r = 24.3 m (75.3 % of the arena) |
| Staircase | monumental | 5 m wide, 7 flights, 301 steps of 0.20 m rise / 0.30 m run, 6 landings (one is a turn) |

**Tier 1: caravan camp and road.**
- **Caravan:** compact, at the road start. One covered wagon, chains with shackles, crates, barrels, sacks, a broken wheel, and a small fire with two log benches.
- **Road:** an ancient paved road with a constant 8° grade, 15 retaining-wall runs (286 m), invisible edge blockers on exposed drops, torches at the hairpins, waystones, and rubble on the uphill banks.

**Tier 2: ruined terrace.**
- Foundation drums, broken walls, four broken pillars, and buttresses where the ground falls away.
- A shrine with a brazier serves as the checkpoint. Four braziers stand around the rim, and the centre is kept clear.

**Tier 3: summit arena.**
- A concentric carved floor with a low 0.22 m central platform.
- Eight monumental columns stand at r 25.8 m; three of them are broken, and their fallen drums lie outside the combat circle.
- A balustrade with broken runs, seven ruined wall segments on the rear arc, six braziers, and a statue on a pedestal behind the arena.
- A ring of jagged rock bodies surrounds the summit, with rock spires to the north.
- There is no temple, castle or large building.

**Destructible variants.** `VAR_DestructibleColumn` and `VAR_DestructibleBalustrade` (in `FN2_ArenaVariants`) are separate pre-fractured assets. They are imported into Unity as assets only and are not placed in the level.

## 2. Validation results

### Blender QA (`docs/qa_report.md`): PASS

- **Pipeline:** scripts ran without errors; all textures present; no duplicate names; reruns idempotent; 0 floating props.
- **Reference spec (14 checks, all PASS):**
  - three ascending tiers;
  - footprint, elevation and traversal within range;
  - road width, pull-outs, terrace size, stair width and arena size within range;
  - jagged terrain: 38 % of the map is steeper than 40°, with 272 cliff bodies placed;
  - 140 pines (limit 200);
  - no building at the summit;
  - spawn inside the caravan;
  - outliner matches the project spec.
- **Polygon budgets (LOD0, everything):**

| Budget | Built | Limit |
|---|---|---|
| Terrain | 320 k | 340 k |
| Architecture | 90 k | 450 k |
| Props | 38 k | 250 k |
| Rocks | 682 k | 5 M |
| Scene | 2.23 M | 7 M |

### Blender gameplay validation (`docs/gameplay_validation.md`): PASS

**Road**
- Worst slope 12.5°; cross-section walkable.
- **New in this version:** no blocking collider anywhere on the road or the stair walkway. This samples the centre and both edges every 2 m.

**Stairs**
- Rise 0.20 m, run 0.30 m (33.7°).
- Every flight starts and ends on a landing.
- The ramp colliders meet the floors with a 0.0 m step.
- No terrain pokes through the treads (0 of 189 samples).

**Arena**
- Nothing solid inside r 24.3 m.
- Dodge room: boss radius + 6 m lunge + two 3.7 m rolls still leaves 9.3 m to spare.
- Camera gap between the perimeter columns: 17.1 m.
- The edge is blocked for 179.1 m of the 179.7 m circumference; the only opening is the stair entrance.
- The central platform is 0.22 m high, below the player's 0.25 m step offset.

**Terrace:** centre clear.

### Unity, editor checks

- The scene compiles and builds with no errors.
- Blender-to-Unity axis error: 0.000 m.
- 496 material slots remapped; 0 missing.
- 401 cliff and rubble instances placed: 0 floating, and none of their colliders reach into the arena circle.

### Unity Play mode, with the project's real player CharacterController

The tests used the player's own controller (height 1.8 m, radius 0.28 m, step 0.25 m, slope limit 45°). The teammates' story components were switched off for the test, because they take over the player in editor Play mode (see the limitations section).

| Test | Result |
|---|---|
| Walk spawn → road → terrace → 7 flights + 6 landings → arena centre (164 waypoints) | **PASS** after two fixes (see below): 736 m, 0 stuck points; terrace reached at y 79.8, arena at y 140.0 |
| Push outward from the arena centre in 16 directions | **PASS:** 15 directions stopped by the balustrade or columns at 25–28 m with no fall. The 16th walks out of the stair entrance and down the stairs, as designed |
| Push outward from the terrace centre in 12 directions | **PASS:** 10 stopped at the rim (12.6 m). The other two leave by the stair foot and the road entry, as designed |
| Road shoulders: push off the falling side at 14 points | 11 blocked by walls or edge blockers. 3 let the player walk off onto slopes (35°, 23° and one shallow): at the west hairpin and at (66, −122). None is a sheer drop, and the player can walk back up |
| Boss encounter (`BossEncounter` at `SnowyMountainsBossSpot` −35.16, 140.2, 127.58) | **PASS:** no trigger at 17.7 m. At 13.5 m, THE MOUNTAIN KING spawned on the arena floor (collider bottom 3 cm above the floor) and moved toward the player. The anchor sits on the central platform |
| Pale Warden regular spawn (PlayerSpawn + (−64, 0, 20)) | Valid ground at (−68, 8.3, −127): 15° slope, no overlapping colliders, 69 m from the road start |

**Bugs the Play-mode walk found and fixed:**
1. **Retaining-wall colliders blocked the road at the west hairpin (−55, −93).** A wall run switched sides of the road at the bend, and its 3 m collider boxes bridged across the road. Fix: a run now breaks when the wall changes side, boxes are 2 m long and centred on the wall, and a new Blender check guards against any blocker on the road or stairs.
2. **A 1.1 m lip at the top of flight 3, where it meets the turn landing.** The landing floor disc and one walk box overhung the last steps. Fix: the floor is trimmed flush with the end of the ramp, and the exit walk box only extends forward.

## 3. Performance (Unity editor, Play mode)

- **Measured:** dev PC, 2560 × 1440, PC quality tier (4 shadow cascades, shadow distance 50 m), editor statistics.
- **Project target:** 60 fps (16.7 ms) at 1080p.

| View | Frame time | Triangles | Draw calls | SetPass |
|---|---|---|---|---|
| Camp, behind spawn, looking up the mountain | 6.0 ms | 8.19 M | 1,970 | 228 |
| Same view, story NPCs hidden | 5.1 ms | 3.05 M | 1,886 | 162 |
| Road, first pull-out | 5.1 ms | 7.72 M* | 1,737 | 208 |
| Terrace, looking at the stairs | 5.2 ms | 1.21 M | 1,157 | 112 |
| Stairs, turn landing | 4.6 ms | 0.55 M | 719 | 75 |
| Arena entrance | 4.3 ms | 0.50 M | 895 | 88 |
| Arena centre, looking back down at the camp | 5.8 ms | 7.30 M* | 1,747 | 200 |
| Overview from the valley | 8.1 ms | 8.18 M* | 2,015 | 198 |

\* These views include the story caravan's characters:
- 16 skinned "Slave" meshes of about 130 k triangles each, with no LODs.
- They are the teammates' story assets, not map geometry.
- They add about 5 M triangles whenever the camp is in view.

**Map-only cost:** 0.5–3 M triangles and 700–1,900 draw calls.

**Every view is under the 16.7 ms target:** 4.3–8.1 ms, which is about 120–230 fps. These are editor numbers. A player build was not profiled.

Rock bodies use a LODGroup (LOD0 → LOD1 at 18 % of screen height, culled at 1.2 %). The 978 Blender instances share 44 prototypes.

## 4. Change log (v2.1 → v3)

**Layout**
- Rebuilt around an explicit road: 552 m at a constant grade, with hairpins, two pull-outs and retaining walls. It replaces the wandering trail.
- The terrace sits where the road arrives.
- The staircase climbs a rocky spine to a summit mesa at 140 m. The summit is ringed by jagged rock bodies and spires.

**Terrain**
- The massif is shaped around the road, the stairs and the summit.
- Ridged arêtes, softened strata and steep detail replace the smooth hills.
- Modular rock bodies are placed on 40–80° slopes, cut banks and the summit tower: 320 bodies, 20 spire columns and 68 tower bodies.

**Tier 1**
- The camp is compacted: one wagon, chains, supplies, damaged equipment and a small fire. No tents, cages or palisade.
- The road gets retaining walls, edge blockers, torches and waystones. Fences and banners removed.

**Tier 2**
- The terrace gets ruins: foundations, broken walls, pillars and buttresses.
- A shrine checkpoint and braziers; the centre is kept clear.

**Tier 3**
- Concentric arena, low platform, 8 monumental columns (3 broken), damaged balustrade, ruined rear walls, braziers and a rear statue.
- Arches, altar and dais removed.
- Destructible column and balustrade variants are exported as separate assets.

**Materials**
- Charcoal rock, grey slate carving and paving, dirty-white snow, aged wood and rusted iron.
- Snow placement follows surface orientation (flat ledges), not uniform coverage.

**Lighting (Unity)**
- Less blue overall: a navy night skybox with a few faint stars and the moon painted in.
- A cool moonlight key with a trilight ambient.
- Amber torches and braziers.
- Low valley mist particles and exp² fog.
- Colour grading: lower saturation, slight warm balance, vignette.
- Snowfall rate reduced.

**Gameplay markers:** spawn, 3 encounter areas, boss arena / boss spawn / arena entrance / boss trigger, 2 rest points, an arena-approach checkpoint, 4 collectibles and a kill plane.

**Code**
- `BossEncounter.SnowyMountainsBossSpot` moved to the arena centre (−35.16, 140.2, 127.58).
- The Unity builder gained rock-body instancing, terrain layers, atmosphere and grading.

**Pipeline**
- A new "no blocking collider on the walkable route" check.
- Blockers on the task board are now cleared at the start of each build, so stale entries no longer show in the QA report.

## 5. Remaining limitations (not done or not tested)

**Story mode uses an older map.**
- In editor Play mode (no GameSession), `StoryDirector.WantsStory` is true. The teammates' scripted caravan story then runs, and the BossEncounter does not attach automatically.
- That story's `StoryPoints` table was written for an earlier layout (cone mountain, summit cave, temple mesa). Its points do not match this map.
- This was not changed, because it belongs to the story code.
- The boss test here added the encounter by hand, the same way the game does outside story mode.

**The boss fight was not playtested by a person.**
- Arena space, dodge room, column gaps and edge blocking are verified by measurement, and the spawn was verified in Play mode.
- Actual combat feel and the Cinemachine camera colliding with the columns mid-fight still need a hands-on test.

**Destructible variants are assets only.** No destruction system exists in the project, and the prompt said not to invent combat systems.

**Road shoulders.** At the west hairpin and near (66, −122), the player can step off the road onto a 23–35° slope and walk back. Walls or blockers could be added if these should be sealed.

**No shortcut back down.** There is no route from the terrace to the lower road other than the road itself (by design).

**Performance**
- Measured in the editor only. No player build, no lower quality tiers.
- The story NPCs' meshes need LODs. They are a teammate asset.

**Screenshots**
- `after_*` was taken before the two collision fixes. Those fixes were collider changes, plus a 1.5 m trim of the turn-landing floor.
- `final_*` was taken after them.

**The ChatGPT share link could not be opened.** The attached prompt text was used instead.

## 6. Screenshots (`MapShots/`)

| Set | Files |
|---|---|
| Before (v2.1) | `before_1…8`, contact sheet `_before.jpg` |
| After (v3) | `after_1…11`, contact sheet `_after.jpg` |
| Final | `final_1…10`, contact sheet `_final.jpg`, top-down `_final_topdown.jpg`:<br>• Tier 1 from spawn, road walls, pull-out<br>• Tier 2 terrace<br>• Turn landing<br>• Arena entrance, arena centre, boss view<br>• Valley overview, orthographic top-down |
