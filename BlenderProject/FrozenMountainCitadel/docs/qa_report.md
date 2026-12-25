# QA report (v3)

**Result: PASS**

- PASS - scripts ran
- PASS - textures present
- PASS - no duplicate names
- PASS - reruns idempotent
- PASS - no floating props
- PASS - polygon budgets
- PASS - traversal validated
- PASS - reference spec

## Reference spec (Black Mountain boss level prompt)

- PASS - three tiers ascending: caravan < terrace < arena ((2.0, 79.7, 139.91))
- PASS - playable footprint 350-450 m (400.0)
- PASS - mountain elevation 120-180 m (147.0)
- PASS - traversal 500-800 m (road + stairs) (671.6)
- PASS - road width 4-6 m (5.0)
- PASS - combat pull-outs on the road (2)
- PASS - terrace 20-30 m (26.0)
- PASS - staircase 4-6 m wide (5.0)
- PASS - boss arena 50-60 m (56.0)
- PASS - jagged: >= 15 % of the map steeper than 40 deg, modular cliff bodies placed ((0.38, 272))
- PASS - sparse vegetation (<= 200 pines in the map) (140)
- PASS - no temple / castle / large building at the summit ([])
- PASS - spawn in the caravan
- PASS - outliner matches the project spec

| Budget | Triangles | Limit |
|---|---|---|
| terrain_tris | 320,000 | 340,000 |
| architecture_tris | 89,729 | 450,000 |
| props_tris | 38,325 | 250,000 |
| rocks_tris | 682,356 | 5,000,000 |
| scene_tris | 2,227,518 | 7,000,000 |

Floating props: 0 []
Missing textures: none
Blockers: none
Script errors: none

Traversal: docs/gameplay_validation.md
