# Gameplay validation (Agent 07)

Player model: radius 0.4 m, height 1.8 m, max slope 40.0 deg, step 0.45 m, jump gap 1.5 m. **No Shadow abilities** are assumed (First Nightmare).

Engine status: markers and collision are engine-independent data. Behaviour (AI, triggers, state switching) is **not** implemented here; the Unity importer only places markers, colliders and the spawn.

**Overall: PASS**

## Route slopes (sampled on the final terrain every ~2 m)

| Route | Worst slope (deg) | At | Samples over limit |
|---|---|---|---|
| ancient_road | 24.9 | (-198.9, -91.2, 44.8) | 0 |
| frozen_ascent | 31.1 | (-156.3, -89.9, 84.7) | 0 |
| pilgrim_path | 8.3 | (-105.5, 77.0, 152.4) | 0 |

## Junctions

| Junction | dxy (m) | dz (m) | OK |
|---|---|---|---|
| road->ascent | 5.48 | 0.23 | yes |
| ascent->pilgrim | 0.0 | 0.0 | yes |
| pilgrim->terrace | 0.85 | 0.2 | yes |

## Checks

- PASS - collapsed road impassable (gap_depth_m=12.2, gap_length_m=62.7)
- PASS - staircase (slope_deg=31.6, riser_m=0.18)
- PASS - stair foot on terrace (dz=0.3)
- PASS - stair top on plateau (dz=0.16)
- PASS - temple gate clearance (gate_w_m=8.0, gate_h_m=13.0)
- PASS - temple interior: portico -> altar dais walkable (oriented boxes, 0.5 m grid, player r 0.4) (start_blocked=False, goal_blocked=False, free_fraction=0.65)
- PASS - caravan platform combat space (pre-attack props) (free_fraction=0.98, area_m2=899)

Markers written: 92 (manifests/gameplay_markers.json).
