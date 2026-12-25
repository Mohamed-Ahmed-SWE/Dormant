# QA report (v2)

**Result: PASS**

- PASS - scripts ran
- PASS - textures present
- PASS - no duplicate names
- PASS - reruns idempotent
- PASS - no floating props
- PASS - polygon budgets
- PASS - traversal validated
- PASS - reference spec

## Reference spec (Frozen_Mountain_Citadel_Level_Breakdown)

- PASS - five areas in order: camp < outpost < staircase landing < summit ((2.0, 68.8, 96.9, 125.0))
- PASS - map 400 x 400 m
- PASS - traversal length 500-800 m (trail + stairs) (672.2)
- PASS - main path width 3-5 m (4.0)
- PASS - outpost platform 20-25 m (22.0)
- PASS - staircase 4-6 m wide (5.0)
- PASS - summit arena 40-50 m, altar 6-8 m ((45.0, 7.0))
- PASS - spawn in the caravan camp
- PASS - outliner matches the reference

| Budget | Triangles | Limit |
|---|---|---|
| terrain_tris | 320,000 | 340,000 |
| architecture_tris | 60,431 | 450,000 |
| props_tris | 84,127 | 250,000 |
| rocks_tris | 4,744,882 | 5,000,000 |
| scene_tris | 6,112,358 | 7,000,000 |

Floating props: 0 []
Missing textures: none
Blockers: none
Script errors: none

Traversal: docs/gameplay_validation.md
