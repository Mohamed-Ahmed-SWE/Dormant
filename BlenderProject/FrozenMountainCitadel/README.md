# Black Mountain Boss Level (v3)

This is the snowy mountain map for `WinterMountain.unity`. It is built in Blender from scripts and then built into Unity.

`docs/BlackMountain_v3_Report.md` has:
- the validation results;
- performance numbers;
- the change log;
- the remaining limitations.

## Level flow

**Tier 1: caravan and road**
- **Caravan:** compact and set at the road start. One wagon, chains, supplies, damaged equipment and a small fire. The player spawns here.
- **Road:** an ancient paved road with retaining walls, torches, waystones and two combat pull-outs.
  - Width 5 m; length 552 m; constant 8° grade.

**Tier 2: ruined terrace (26 m)**
- Foundations, broken walls and pillars.
- A shrine checkpoint and braziers.
- The centre is clear for combat.

**Staircase**
- 5 m wide; 301 steps (0.20 m rise / 0.30 m run) in 7 flights.
- 6 landings, one of them a turn.
- The stairs climb a rocky spine.

**Tier 3: summit arena (56 m, floor at 140 m)**
- Concentric carved floor with a low central platform.
- 8 monumental columns (3 broken).
- Damaged balustrade, ruined rear walls, braziers and a rear statue.
- At least 75 % of the floor is open for the boss fight.
- The Mountain King spawns here: `BossEncounter.SnowyMountainsBossSpot`.

The playable area is 400 × 400 m. The route from spawn to the arena is about 736 m. Beyond the edge, an outer ground ring and distant ranges hide the edge of the map.

## Build

Blender 4.2 or newer; tested with 5.3.1. From the command line:

```
blender -b -P scripts/build_all.py -- --render
```

Inside a running Blender:

```
build_all.run(interactive=True)
```

What the build does:
- Saves `FrozenMountainCitadel.blend`.
- Exports the FBX groups and manifests that Unity reads.
- Writes `docs/qa_report.md` and `docs/gameplay_validation.md`.

`scripts/fn_layout.py` holds the layout: road, heightfield, stairs, summit and spires. It has no Blender code.

The scripts follow the eight agent modules:

| Script | Covers |
|---|---|
| `02_environment.py` | Terrain, rock bodies, vegetation |
| `03_props.py` | Camp, road dressing |
| `04_architecture.py` | Terrace, stairs, arena, destructible variants |
| `05_materials.py` | Materials |
| `06_lighting.py` | Lighting |
| `07_gameplay.py` | Collision, markers, validation |
| `08_optimize.py` | LODs, instancing, export |
| `validate_scene.py` | QA |

## Unity

Run **Dormant > Winter Mountain > Build Frozen Citadel**. It builds and saves `WinterMountain.unity`:
- **Terrain:** built from the heightmap, with 5 layers (snow, dark rock, cobbles, camp ground, slate).
- **Rock bodies:** instanced from `FN2_Cliffs` with a LODGroup and a MeshCollider on LOD1.
- **Collision:** BoxColliders from the Blender walk and solid lists. Round floors use MeshColliders.
- **Atmosphere:** moonlight, a navy skybox, valley mist, fog, colour grading, snowfall and fire lights.

## Verified in Play mode

All checks used the project's real player CharacterController:
- **Full walk:** spawn to the arena centre, 736 m, with no stuck points.
- **Edges:** pushes against the arena and terrace edges never fall off. The only exits are the stair entrance and the road entry.
- **Boss:** the Mountain King spawns on the arena floor at the 16 m trigger range.
- **Performance:** frame time 4–8 ms at 1440p in the editor.

The report has the details and the known limitations.
