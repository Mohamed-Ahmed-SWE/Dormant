# QA report (Agent 08)

**Result: PASS**

## Essential checks

- PASS - scripts ran
- PASS - textures present
- PASS - no duplicate names
- PASS - reruns idempotent
- PASS - scale sane
- PASS - no floating props
- PASS - collision valid
- PASS - polygon budgets
- PASS - traversal validated
- PASS - lore rules
- PASS - reference composition

## Details

- Script errors: none
- Missing textures: none
- Blockers on task board: 0 
- Placeholders in scene: 0
- Duplicate object names: 0 []
- Rerun 04_architecture: same object counts = True, mesh datablock delta = 0
- Rerun 03_caravan: same object counts = True, mesh datablock delta = 0
- Scale problems: none
- Floating props (>0.35 m above terrain): 0 []
- Fully buried props: 371 [('AFT_ImpactCrater', 18.74), ('AFT_FallenRock_00', 18.65), ('AFT_FallenRock_01', 18.58), ('AFT_FallenRock_02', 18.64), ('AFT_FallenRock_03', 18.7), ('AFT_FallenRock_04', 18.63), ('AFT_FallenRock_05', 18.65), ('AFT_FallenRock_06', 18.59)]
- Large caravan prop overlaps: 0 []
- Collision mesh problems: none

| Budget | Triangles | Budget | OK |
|---|---|---|---|
| terrain_tris | 225,838 | 260,000 | yes |
| architecture_tris | 170,421 | 400,000 | yes |
| caravan_tris | 96,358 | 120,000 | yes |
| props_tris | 72,603 | 150,000 | yes |
| distant_tris | 46,200 | 60,000 | yes |
| scene_tris | 611,420 | 1,200,000 | yes |

## Lore rules

- PASS - no towers/cages/crystals/glowing rings ([])
- PASS - emission only on embers / moon (['M_Ember', 'M_FX_Moon'])
- PASS - single-block altar inside the temple hall (INT_Altar)
- PASS - bones of humans and monsters around the steps (270)
- PASS - altar dais free of snow 
- PASS - wagon present before / absent after attack 

## Reference composition (ss-arena1)

- PASS - three tiers ascending (road platform < terrace < summit) ((19.4, 153.0, 185.0))
- PASS - winding road wraps the mountain (> 90 deg) (150.0)
- PASS - stair connects terrace to the summit courtyard (31.6)
- PASS - temple behind the courtyard on the stair axis 

Traversal details: docs/gameplay_validation.md. Renders for visual comparison: previews/cinematic/.
