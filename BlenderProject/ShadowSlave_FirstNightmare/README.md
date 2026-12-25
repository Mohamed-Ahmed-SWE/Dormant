# Shadow Slave - First Nightmare: The Black Mountain

A Blender environment built from Python scripts, plus a Unity import, for the First Nightmare (chapters 2-14).
Its layout follows the ss-arena1 reference in three tiers:
- **Lower:** the ancient road, with the caravan's stone platform and the collapsed section.
- **Middle:** the frozen switchback ascent, with an alcove and a hidden cave, the old pilgrim path and the small terrace.
- **Upper:** the monumental stair, the round courtyard and the Nameless Temple, which has an interior hall, a dome and the altar.

## Build

The build needs Blender 4.2 or newer; it was tested with 5.3.1.

```
blender -b -P scripts/build_all.py -- --render          # everything + 10 renders
blender -b -P scripts/build_all.py -- --no-export       # skip FBX/GLB/Unity copy
blender -b -P scripts/02_terrain.py                      # any module standalone -> assets/<module>.blend
```

Inside a running Blender, use:

```
import sys; sys.path.insert(0, r"<root>/scripts"); import build_all; build_all.run(interactive=True)
```

Builds are deterministic (seed 1337 in `shared/world_layout.json`). Rerunning a build is safe: each module clears and rebuilds only its own collections, and the QA report checks this.

## Modules (one per agent)

| Agent | Script | Owns | Asset file |
|---|---|---|---|
| 01 Lore / art direction | `docs/*.md` | - | - |
| 02 Terrain / level design | `scripts/02_terrain.py` | 01, 02, 05, 06, 07, 18 | `assets/terrain.blend` |
| 03 Caravan / props | `scripts/03_caravan.py` | 03, 04, 13 | `assets/caravan.blend`, `assets/props.blend` |
| 04 Temple / architecture | `scripts/04_architecture.py` | 08 to 12 | `assets/temple.blend`, `assets/architecture_kit.blend` |
| 05 Materials | `scripts/05_materials.py` | materials | `assets/material_library.blend` |
| 06 Lighting / atmosphere | `scripts/06_lighting.py` | 14, 15, 19 | `assets/lighting.blend` |
| 07 Gameplay / collision | `scripts/07_gameplay.py` | 16, 17 | `assets/collision.blend` |
| 08 Optimise / QA | `scripts/08_optimize.py`, `scripts/validate_scene.py` | LODs, exports | `docs/qa_report.md` |

`scripts/fn_common.py` is the shared contract that every module uses: paths, the layout maths, the anchors, mesh helpers and terrain sampling.

## Outputs

- **Blender files:**
  - `ShadowSlave_FirstNightmare.blend`, the master file.
  - `ShadowSlave_FirstNightmare_Greybox.blend`, with a grey material override and the atmosphere off for renders.
- **Exports:**
  - `exports/fbx/FN_*.fbx`, one file per region group.
  - `exports/glb/ShadowSlave_FirstNightmare.glb`.
  - `exports/unity/FN_Height.raw` and `FN_Mask.raw`, with their settings in `FN_Terrain.json`.
- **Manifests:** `manifests/*.json`, which hold the anchors, materials, caravan, architecture, lighting, gameplay markers and export data.
- **Renders:** `previews/cinematic/01..10_*.png`.
- **Reports:**
  - `docs/qa_report.md`, the QA report.
  - `docs/gameplay_validation.md`, the gameplay checks.
  - `docs/canon_vs_adaptation.md`, which separates canon from adaptation.

## Caravan states

The caravan has two states: `03_Caravan_Pre_Attack` (shown by default) and `04_Caravan_Post_Attack`. To switch, call `load_module("03_caravan").set_state("post")`. In Unity, enable `FN_Caravan_Post` and disable `FN_Caravan_Pre`.

## Unity

Run `08_optimize` (it runs as part of `build_all`). It copies the FBX files and the terrain `.bytes` files to `Assets/_Dormant/Environment/FirstNightmare/`. Then use the menu **Dormant > Winter Mountain > Build First Nightmare**.

The importer then:
- Measures how Blender's axes map onto Unity's from the spawn and altar markers.
- Builds a Unity Terrain from the heightmap.
- Swaps each Blender material for the matching `Dormant/SnowSurface` material.
- Adds mesh colliders from `FN_Collision`.
- Adds fires at the `FIRE_*` anchors, rest points at `MK_Rest_*` and area titles.
- Places the player at `MK_Spawn_Player`.
- Saves `WinterMountain.unity`, which replaces the Summit Arena map.

The other builders are still in the menu.

## What is not implemented

These are deliberately left out of this build:
- Engine gameplay behaviour: Mountain King AI, triggers, state switching at runtime, and the kill plane.
- In Unity, the guardian threshold and the event markers are data only.

The LOD1 meshes exist in Blender as `MSH_*_LOD1`, but Unity does not use them yet.
