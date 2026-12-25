# Gameplay validation (v3)

Player: {'radius': 0.28, 'height': 1.8, 'step': 0.25, 'slope_limit_deg': 45.0, 'walk': 2.0, 'sprint': 5.34, 'jump_m': 1.2, 'roll_m': 3.7, 'camera_distance': 7.0, 'abilities': "walk / sprint / roll / jump (measured from the project's player)"}

Boss: {'name': 'The Mountain King', 'radius': 1.6, 'height': 6.2, 'lunge_m': 6.0, 'note': 'BossEncounter spawns it at most 6 m from its anchor, 16 m trigger; size from the MountainKing prefab x3 scale'}

**Overall: PASS**

- PASS - road slope (terrain under the centre line) (worst_deg=12.5, at=(7.6, -14.7), length_m=551.8)
- PASS - road cross-section walkable (tilted_samples=0, width_m=5.0)
- PASS - spawn inside the caravan camp (spawn=[-4.0, -147.0, 2.0])
- PASS - trail starts at the camp gate 
- PASS - trail reaches the outpost floor (dz=-0.05)
- PASS - stair geometry walkable (riser=0.2, tread=0.3, slope_deg=33.7, width=5.0, flights=7, steps=301)
- PASS - first flight starts on the outpost floor 
- PASS - every flight ends on a landing and the next starts there 
- PASS - last flight ends on the summit 
- PASS - stair ramp colliders meet the floors (<= 0.3 m step) (worst_m=0.0)
- PASS - terrain never above the stair treads (buried=0, samples=189)
- PASS - no blocking collider on the road or the stair walkway (hits=[], count=0)
- PASS - arena: nothing solid inside the open combat circle (open_radius=24.3, intruders=[])
- PASS - arena: open area >= 75 % of the arena (open_fraction=0.753, diameter_m=56.0)
- PASS - arena: diameter 50-60 m (diameter_m=56.0)
- PASS - arena: room to dodge a lunge (boss r + lunge + two rolls fit inside the open radius) (spare_m=9.3)
- PASS - arena: the boss can turn anywhere (open diameter >> boss size) (open_diameter=48.6)
- PASS - arena: camera clearance between perimeter columns (gap_between_columns_m=17.1, columns=8)
- PASS - arena: the cliff edge is blocked all round except the entrance (blocked_m=179.1, circumference_m=179.7)
- PASS - arena: central platform lower than the step offset (no trip) (height_m=0.22)
- PASS - terrace: centre clear (r - 3 m) (intruders=[])
