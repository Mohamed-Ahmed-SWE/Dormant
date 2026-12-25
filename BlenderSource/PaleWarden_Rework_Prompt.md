# Pale Warden: movement and attack rework

You're working on **Dormant**, a 3D third-person Hollow Knight–style action game built in **Unity 6 (URP)**. You have access to the Unity project (`C:\Users\ahmad\Dormant`) and to Blender through MCP. Your job is to rework how the **Pale Warden** moves and fights. Right now it plays like the monster chasing you in *Temple Run*: it runs straight at you in a constant loop and repeats one big overhead slam. It should feel like a smart, unsettling predator that hunts you, tests you, and punishes mistakes.

Read the whole brief before starting. Then work in the order given in "Order of work" at the end.

---

## 1. What exists now (don't break it)

- **Model and rig:** `BlenderSource/PaleWarden_Rig.blend`
  - The mesh is `PaleWarden_Mesh` and the armature is `PaleWarden_Rig`.
  - There are 30 bones: `Root, Hips, Spine, Spine1, Chest, Neck, Neck1, Head, Jaw, Clav.L/R, UpperArm.L/R, Forearm.L/R, Hand.L/R, Fingers.L/R, Thigh.L/R, Shin.L/R, Foot.L/R, Tail1–Tail5`.
  - The creature faces **−Y** in Blender (+Z in Unity) and is authored **6.5 m tall**.
  - The sculpt source is `BlenderSource/PaleWarden.blend`. Don't edit it for this task.
- **Existing clips** (30 fps, exported as NLA strips): `Idle, Walk, WindUp, Attack, Hit, Death`. These are placeholders; replace or extend them.
- **Export:** `Assets/_Dormant/Models/PaleWarden/PaleWarden.fbx`. Use the same settings as before: forward −Z, up Y, apply transform, no leaf bones, deform bones only, bake NLA strips.
- **In Unity:**
  - `Assets/_Dormant/Resources/Enemies/PaleWarden.prefab` holds the model, its Animator and `PaleWarden.controller`.
  - `CreatureVisuals.cs` spawns it and scales it by `PaleWardenScale = 0.42`.
  - `EnemyPresets.cs` has `EnemyType.PaleWarden`.
  - `EnemyBrain.cs` is the shared enemy AI (states Idle/Patrol/Chase/WindUp/Attack/Recover/Staggered/Dead). It sets the Animator parameters `Speed`, `WindUp`, `Attack`, `Hit` and `Die`.
  - `PaleWardenSpawns.cs` places it in `WinterMountain`.
- **Shared code:** other enemies (Drowned Acolyte, Bell Hound, Carapace Scavenger) and the boss also use `EnemyBrain`. Any change to `EnemyBrain` must keep them working exactly as before. Put the Warden's new behaviour in its own component, for example `PaleWardenBrain`, or behind data that only the Warden uses.

## 2. Size

- Final in-game height is **≈ 2.75 m**, which is **1.5× the player** (player capsule 1.8 m, eye height about 1.7 m). The Warden's head and shoulders should sit just above the player's head, with the hunched back at about 2.3 m.
- Either keep the 0.42 runtime scale, or rescale the rig in Blender to the real size and re-export with scale 1. If you rescale, **scale all Root location keys too**.
- Capsule: height ≈ 2.3 m, radius ≈ 0.6 m.
- Melee reach: about 2.4 m for swipes and about 3 m for a lunge.
- Every distance in this brief is for the 2.75 m size.

## 3. What's wrong now ("Temple Run" feel)

1. It beelines straight at the player at a constant chase speed and never slows, circles or hesitates.
2. One looping in-place walk cycle is sped up to match velocity. The feet slide, and it reads as a treadmill sprint.
3. It turns instantly (`turnSpeed 540°/s`) by snapping its whole body toward the player, with no turn animation.
4. There's only one attack: a long overhead wind-up, then a slam. It's predictable after one look, and it's the same at every distance and angle.
5. The hit is a sphere overlap at one moment in time, not tied to the claw. The visual and the damage don't line up.
6. Nothing happens if the player stands behind it, and it never backs off or repositions.
7. The attack has no weight: no anticipation detail, no hit-stop, no trail, no impact on the snow.

## 4. Movement: how it should move

**Body language.** It's a gaunt ambush predator that moves on its knuckles and feet like a stalking big cat crossed with a starving ape. Its head stays low and level, with the shoulders above the head, and it **constantly tracks the player with its head and eyes**, even while its body moves in a different direction. It shouldn't feel heavy like a gorilla, but light, tense and deliberate.

**Distance bands** (choose behaviour from distance and line of sight):

| Band | Distance | Behaviour |
|---|---|---|
| Unaware | outside 14 m or not seen | Idle and patrol: slow prowl, stops to sniff the snow, head sweeps, occasional twitchy head tilts |
| Noticed | first sighting | **Alert:** freezes, head snaps toward the player, a short low hiss with the jaw parting (0.8 s), then it moves. Play it once per engagement only. |
| Stalk | 6–14 m | **Doesn't charge.** Circles the player in an arc (strafe, about 1.2 m/s), keeps facing them, closes the distance slowly. Sometimes stops to "measure" (0.5–1.2 s), then picks a new arc direction. |
| Close in | 3.5–6 m | Either a short fast **burst** of 2–3 bounding strides on all fours (4–5 m/s for about 0.6 s, then it brakes), or the **Lunge** attack (see section 5) |
| Melee | under 3.5 m | Attacks, or steps sideways or back to reset its spacing. It never stands still in front of the player. |
| Behind it | player in the rear 120° within 3 m | **Tail Sweep**, or a fast 180° pivot |

**Locomotion rules**
- **No foot sliding.** Either use root motion for walk, prowl, strafe and burst, or keep speeds matched to the stride. Feet in contact with the ground must not drift more than 5 cm.
- **Separate clips** for: `Prowl` (slow walk), `StrafeL/StrafeR` (sideways circling), `Burst` (gallop/bound), `Backstep` (a quick hop backward), `TurnL90 / TurnR90 / Turn180` (turning in place), `BrakeStop`.
- **Turning.** In-place turns use the turn clips once the angle passes 60°. While moving, rotate at no more than 150°/s and lean into turns: roll the spine about 8° into the curve.
- **Acceleration.** Ease in and out. It takes about 0.3 s to reach burst speed and brakes with a short skid (play `BrakeStop`).
- **Head look.** Add a look-at layer (a Head/Neck aim constraint through Animation Rigging, or a LateUpdate override weighted 0.7 on `Head` and 0.3 on `Neck1`) so the head follows the player within ±70° while the body animates. Ease the weight off during attack active frames.
- **Navigation.** Keep moving around props. Steer around obstacles (raycasts or a NavMesh if one exists) instead of pushing into them; it got stuck on a wagon before.

## 5. Attacks: the moveset

Four main attacks and one punisher. Frame data is at 30 fps for the 2.75 m size. **Telegraph** is the readable warning; **Active** is when the hitbox can deal damage; **Recovery** is the punish window. Damage is in player hit points (the player has 5).

| Attack | Range / when | Telegraph | Active | Recovery | Damage | Notes |
|---|---|---|---|---|---|---|
| **Rake** (one diagonal claw swipe) | 0–2.4 m, in front | 10 f (0.33 s): the striking arm draws back, the shoulder rolls, the claws spread and **glint** | 4 f | 14 f | 1 | Fast poke that breaks player greed. Tracks the player through the telegraph, then **locks direction** at frame 8. |
| **Double Rake** (left-then-right combo) | 0–2.6 m | 12 f for the first hit, then a **variable gap of 4 or 10 frames** before the second | 4 f + 4 f | 20 f | 1 + 1 | The second swipe steps forward 0.6 m. The random gap stops players from rolling on rhythm. |
| **Lunge** (pounce gap-closer) | 3.5–7 m | 14 f: crouches low, back legs coil, tail lifts, eyes flare | 6 f (in the air) | 22 f, lands on all fours, recovers slowly | 2 | Covers 4–5 m with root motion. Slight homing until frame 10, then fixed. Lands with a two-handed downward slash and a **frost burst** on the snow. Best punish window. |
| **Overhead Crush** (the current slam, rebuilt) | 0–2.8 m, after 2 hits in a row or below 50% HP | 20 f: rears up on its hind legs, **both** claws up, jaw opens, a low inhale sound | 5 f | 26 f, claws stuck in the snow for a moment | 2 | Make it rarer and heavier. A ground crack decal and a small shockwave (1.5 m ring, 1 damage) stop players from hugging its feet. |
| **Tail Sweep** (punisher) | player behind it within 3 m | 8 f: the tail coils and the hips twist | 5 f | 12 f | 1 | A horizontal 160° arc behind it. Knocks the player back 2 m. |

**Choosing an attack**
- Pick from the attacks that are valid for the current distance and angle, using weights. Rake 40, Double Rake 30, Lunge (only in its range) 50, Overhead 15 (35 when the conditions are met).
- Never use the same attack 3 times in a row.
- Minimum 0.6 s between attacks, plus each attack's own recovery.
- After 2 attacks in a row, 50% chance to **Backstep** or strafe-reset instead of pressing on.
- **Aggression ramp:** at 50% HP, telegraphs get 15% faster and the Double Rake can extend to a third swipe.

**Hit detection (replace the sphere overlap)**
- Attach trigger capsules to the bones: a 0.5 m capsule on each `Fingers.L/R` (claws), one along `Tail3–Tail5`, and a small sphere on `Jaw`.
- Turn each one on **only during that attack's active frames**, using **Animation Events** in the clips (`HitboxOn(name)` / `HitboxOff(name)`) so the timing always matches the animation.
- One hit per attack per target. Damage comes from the attack's data, not one global number.
- While a hitbox is live, **sweep** it from the previous frame to this frame (a capsule cast) so fast swipes don't skip through the player.

**Readability and feel**
- **Telegraph cues** stack: a pose change, then the claw glint and eye flare (eye emission ×2.5 for the telegraph), then a sound cue. The player should be able to read every attack with the sound off.
- **Hit-stop:** when an attack connects, freeze both the Warden's and the player's animation for 70 ms (Overhead: 110 ms). Add a small camera shake (Overhead only: amplitude 0.15, 0.2 s).
- **Getting hit:** the Warden has 55% stagger resistance. Light flinch (additive layer, it doesn't cancel attacks) when it resists. Full `Hit` stagger otherwise, and always **after a Lunge or Overhead whiff**, which is the reward for dodging.
- **Recovery must look vulnerable:** slow, heavy breathing, claws dragging, head low.

## 6. Slash VFX: make the claws look sharp

The current attack has no trail at all. Each claw slash should read as **three or four thin parallel cuts from the claw tips**, not one big generic arc.

- **Shape:** sharp, tapered crescents that are thin and blade-like. They're thickest at a third of the way along the swing and taper to needle points at both ends. Give each strand a slightly ragged, broken edge (a noise-eroded alpha) so it looks torn through the air, not drawn with a marker. Space the strands 6–8 cm apart, following the actual claw tips.
- **How to build it:** a Trail Renderer (or a baked mesh arc) on an empty at the tip of each finger (four per hand), emitting **only during active frames** plus 2 frames on each side. Trail lifetime 0.12–0.18 s, width curve 0 → 0.06 → 0 m. An alternative is one pre-authored crescent mesh per attack, oriented to the swing and animated with a UV scroll and alpha erosion over 0.15 s.
- **Colour** (the game's palette):
  - Core: near-white with a cold tint (`#E9E2F5`).
  - Glowing edge: Lilac `#A580CA`.
  - Outer haze: Violet `#4A1985` fading to transparent.
  - Use additive or soft-additive blending, HDR intensity 2–3 on the core so it catches the bloom.
- **Motion:** add 2–3 faint **speed lines** behind the arc and a slight forward **smear** of the claw itself (stretch the hand's scale 1.3× along the swing for 2 frames on the fastest frame).
- **Frost detail:** shed a handful of tiny ice shards and frost sparkles (8–15 particles, short life, gravity 0.5) from the trail, as if the cold is torn off the claws.
- **On hit:** three short **gash marks** at the contact point (a quick decal or screen-space flash in the hit direction), a burst of violet sparks, and a brief white flash on the player. On the snow, slashes that hit the ground leave **three claw furrows** (a decal) that fade over 6 s.
- **Per attack:**
  - **Rake:** one hand, four strands, diagonal.
  - **Double Rake:** mirrored arcs, the second one brighter.
  - **Lunge:** two-handed downward X-cross, plus a frost burst ring on landing.
  - **Overhead:** two vertical strands per hand with a heavy afterimage, then a ground crack decal, snow plume and a 1.5 m shockwave ring of frost.
  - **Tail Sweep:** a wide flat arc made of bone-white spikes with a dust and snow sweep. No claw strands.
- **Telegraph glint:** a tiny star-shaped flare (lilac) on the claw tips during the last 4 frames of the telegraph, plus the eye flare.
- **Performance:** at most about 60 live particles per Warden, and no per-frame allocations. Pool decals (at most 8 active).

## 7. Animation production notes (Blender)

- The rig has no IK. Either add IK controls (hands and feet) in a copy of the rig for authoring, then **bake to the deform bones** before export, or keep keying FK.
- **Rotation conventions:** the earlier clips rotate bones around creature-space axes using `q_local = B⁻¹ · R_axis · B`, where `B` is the bone's rest matrix. In that convention, a negative angle around +X swings an arm or leg forward, a positive angle around +X pitches the head and chest down, and a positive angle around Z yaws toward the creature's left (+X).
- **Contacts:** hands and feet that are planted must stay put. Use the knuckles as contact points for the front limbs.
- **Weight and spacing:** every attack needs anticipation, a 2–3 frame smear on the strike, overshoot, and a settle. No linear interpolation in strikes.
- **Clips to deliver:**
  - Movement: `Idle, Alert, Prowl, StrafeL, StrafeR, Burst, BrakeStop, Backstep, TurnL90, TurnR90, Turn180`.
  - Attacks: `Rake_L, Rake_R, DoubleRake, Lunge, OverheadCrush, TailSweep`.
  - Reactions: `Flinch` (additive), `Stagger, Death`.
  - Loops (`Idle, Prowl, Strafe, Burst`) must loop seamlessly with matching first and last frames.
- **Events:** add Animation Events for hitboxes, footsteps (for snow puffs and sound) and VFX spawn points. Name them consistently and list them in a comment in the brain script.

## 8. Code architecture

- New `PaleWardenBrain` (or a strategy object used by `EnemyBrain` only when `Type == PaleWarden`) that owns: distance bands, stalking, attack selection, and turning and steering.
- Attack data in a **ScriptableObject** per attack: range, angle, telegraph/active/recovery, damage, hitboxes, VFX prefab, weight, cooldown, homing. The brain reads data; tuning happens in the Inspector.
- Animator: a locomotion blend tree driven by `MoveX/MoveZ` (strafe and forward) plus `Speed`. The attack is chosen by `AttackId` (int) and the `Attack` trigger. Separate `Flinch` additive layer. Death stays a trigger.
- Keep using the existing `Health`, `LockOnTarget`, `SoulShardReward` and the slow (Frost Lance) system: `SlowFactor` must slow animation speed and timings too.
- Keep the Warden lock-on-able. The lock-on point should be on the chest, not the feet.

## 9. Acceptance checks (prove each one in Play mode)

1. Ten seconds of footage of it stalking: it circles, pauses and closes in. It never runs in a straight line for more than 2 s.
2. No visible foot sliding while prowling, strafing or bursting.
3. Every attack is readable with the sound muted, and dodging is possible after one or two tries.
4. Damage only happens when a claw (or tail) visibly touches the player. Standing just outside the trail never hurts.
5. Standing behind it triggers the Tail Sweep or a pivot, never free hits forever.
6. The slash trails show four thin violet-white strands per hand and leave furrows in the snow.
7. Other enemies and the boss behave exactly as before.
8. No console errors. Under 60 particles per Warden. 60 fps holds with three Wardens on screen.

## 10. Order of work

1. Size confirm (section 2).
2. Locomotion clips.
3. `PaleWardenBrain` stalking and movement.
4. Attack clips with events.
5. Hitboxes and attack data.
6. Slash VFX.
7. Hit-stop, reactions and tuning.
8. The acceptance checks, with a short video or screenshots for each.

Report what changed, which files changed, and any number you tuned away from this brief, with the reason.
