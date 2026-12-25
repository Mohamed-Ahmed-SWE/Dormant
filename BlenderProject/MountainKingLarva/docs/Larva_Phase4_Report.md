# Mountain King's Larva v2: Phase 4 report (playable prototype)

**Date:** 21 December 2026
**Status:** stopped for gameplay review, as the prompt requires.

Everything below was measured in Unity 6000.6 Play mode on Black Mountain. Each test used the project's real player and the Explore Map (no story) mode. Anything not listed as tested is untested.

## What exists

### Model and rig (Phases 1–3, approved)

- **Source:** the user's sculpt, welded. It arrived as 6,660 pieces split along texture seams and is now one surface.
- **Scale:** 2.5 m long, 2 m tall.
- **LODs:** 40k / 18k / 7k / 2.5k triangles.
- **Materials:** 2K baked maps on one URP material (base colour, normal, mask).
- **Skeleton:** 48 deform bones on a Generic rig. IK controls for the four limbs exist in Blender only and are not exported.

### Animation (19 clips, 30 fps, in place, no root motion)

| Group | Clips | Notes |
|---|---|---|
| Locomotion | Idle, Stalk, Walk, Run, Sprint, TurnL, TurnR | Generated gait. Planted claws and feet stay locked to the ground (IK error 0.000 m in every locomotion clip). Nominal speeds are 1.0 / 1.5 / 5 / 9 m/s; the brain plays each clip at velocity / nominal. |
| Attacks | ClawL, ClawR, Bite, TailSweepL, TailSweepR, LeapWindup, LeapAir, LeapLand | Key poses timed to the combat contract. |
| Reactions | HitL, HitR, Stagger, DeathSide | |
| Events | `Telegraph`, `Commit`, `HitboxOn`/`HitboxOff`, `Recover`, `Footstep`, `MouthOpen`, `Vocal`, `Land`, `DeathDone` | Written into the clips from `MountainKingLarva_Events.json`. |

### Unity

- **Prefab:** `Resources/Enemies/MountainKingLarva.prefab`. Its components:
  - `CharacterController`: radius 0.6, height 1.7, centred on the torso; the tail is not included.
  - `Health` (60 HP) and `SoulShardReward` (12 shards).
  - `EnemyBrain`: type presets off, so no shared enemy code was edited.
  - `MountainKingLarvaBrain`.
- **Attack data:** six `LarvaAttack` assets in `Resources/Enemies/LarvaAttacks`, editable in the Inspector.
- **Animator controller:** built by `Dormant > Larva > Build Prefab`.
- **Hurtboxes:** simplified trigger capsules and spheres on the bones, never the render mesh.

| Hurtbox | Multiplier |
|---|---|
| Head | 1.4 |
| Mouth (only while open during the bite telegraph) | 1.75 |
| Underside | 1.3 |
| Torso | 1.0 |
| Forelimbs | 0.9 |
| Hind limbs | 1.0 |
| Spine armour | 0.6 |
| Tail | 0.5 |

- **Hitboxes:** ClawL, ClawR, Jaw, Tail and Leap. Each is a capsule on the bones, checked during its attack's frame window and swept between frames. One hit per attack.
- **Pack:**
  - One committed attacker at a time, and never two leaps at once.
  - At least 0.6 s between attack starts.
  - One primary attacker, a role that rotates every 4–6 s. The others flank at about 5.5 m and only use rear attacks.

## Tests run (Play mode, real player controller)

| Test | Result |
|---|---|
| Detect, chase and attack from 15 m up the road | PASS: alert, then chase, then a leap from about 7 m, then claws and bite. |
| Damage to the player, Health API | PASS: claws 1, bite 2, leap 2. An unprotected standing player died in about 5 s (4 hits). |
| One hit per attack window | PASS: 8 attacks gave 8 hits (real damage, player healed after each). |
| Invulnerability respected | PASS by construction: damage goes through `Health.TakeDamage`, which refuses while invulnerable. A dodge with real input was not tested. |
| Leap (player 6 m ahead) | PASS: windup, then the landing check, then a fixed-target arc. The leap hit and claws followed. |
| Tail sweep (player behind) | PASS: TailSweepL hit when the player stood about 2 m behind. On the first try it was mid-attack and turned around instead. |
| Hurtbox multipliers | PASS: head 14, tail 5, torso 10, forelimb 9 from a 10-damage strike. |
| Flinch and stagger | PASS: flinch on light hits; the 3rd hit within 2 s staggers it. No flinch during a committed active window. |
| Cliff safety | PASS: on a test ledge 8 m above the player, the larva stayed on top. It never stepped off or leapt down; the landing check refuses drops over 1.6 m. |
| Stairs | PASS after a fix: it climbed from the terrace (y 79.8) to the player on flight 1 (y 84.5). Before the fix, the stair ramp was treated as a wall. |
| Pack of 3 (terrace) | PASS after a fix: max 1 committed attacker, 0 frames with two larvae leaping, 12 attack starts in 21 s. Flankers averaged 5.5 m from the player; before the fix they crowded to 1–2 m. |
| 10 larvae in a column | PASS after a fix: 9 of 10 engaged. The 10th was 18.8 m away, past the 18 m detection radius. Before the fix, larvae blocked each other's line of sight. |
| Map files | The `WinterMountain` scene file is unchanged. Larvae were spawned at runtime only. |

## Performance (editor, Play mode, terrace view)

These are editor numbers at 2560×1440, average frame time over 1–2.5 k frames. The scene is GPU-bound; the larvae add no measurable cost at this count.

| Larvae | Frame time | Triangles | Draw calls |
|---|---|---|---|
| 0 | 8.2 ms | 2.54 M | 696 |
| 1 | 7.4 ms | 2.54 M | 779 |
| 3 | 6.8 ms | 3.18 M | 744 |
| 5 | 7.0 ms | 3.02 M | 717 |
| 10 | 7.6 ms | 3.33 M | 628 |

Every count stays under the project target of 16.7 ms. CPU time for animation, the brain and physics was not profiled separately, and a player build was not tested.

## Not done yet (later phases)

- **Phase 5 clips:** double slash, frenzied assault, screech, feeding, ambush, transformation and narrative clips, knockdown / get-up, forward death, strafe and back-up.
- **VFX and audio (Agent 07):** the footstep, vocal and landing events fire but are not connected to anything yet.
- **Integration with shared code:** the larva is not in the `EnemyType` enum, so `EnemySpawnPoint` cannot place it yet; it spawns from `Resources`. Adding it needs a teammate-approved change to `EnemyPresets.cs`, `EnemySpawnPoint.cs` and `CreatureVisuals.cs`.
- **Navigation:** steering is local (wall slide, ground probes, flank flip when stuck), with no NavMesh. A player hidden behind a long wall can leave a larva circling.
- **Untested by a human:** combat feel, dodge timing against the telegraphs, the camera with several larvae close in, lock-on switching.
- **Model:** the texture layout is still the generator's fragmented one; two finger bones per hand have no weights.
