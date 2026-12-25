# Naming conventions

| Prefix | Meaning |
|---|---|
| `TER_` | terrain chunks (01) |
| `ROAD_` | ancient road dressing (02) |
| `DST_` | destroyed road (05) |
| `ASC_` | frozen ascent (06) |
| `PIL_` | pilgrim path (07) |
| `TRC_` | intermediate terrace (08) |
| `STR_` | staircase (09) |
| `CRT_` | summit courtyard (10) |
| `TMP_` | temple exterior (11) |
| `INT_` | temple interior (12) |
| `CAR_` | caravan pre-attack (03) |
| `AFT_` | caravan post-attack (04) |
| `PRP_` | environmental props (13) |
| `LGT_` / `FX_` / `FIRE_` | lights, fire point lights, fire VFX anchors (14) |
| `ATM_` | atmosphere: fog volumes, snow emitters (15) |
| `COL_` | collision (16) |
| `MK_` | gameplay markers (17) |
| `DIS_` | distant mountains (18) |
| `CAM_` | cameras (19) |
| `MSH_` | mesh prototype datablocks for instancing |
| `M_` | materials (see material_contract.json) |
| `*_LOD1`, `*_LOD2` | lower detail variants (08_optimize) |

Numbers are two-digit (`_01`). Snake-free CamelCase for the thing name. No spaces.
