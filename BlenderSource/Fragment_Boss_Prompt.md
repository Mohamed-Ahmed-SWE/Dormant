# THE FRAGMENT: Boss Design & Implementation Prompt
*Dormant: First Nightmare final boss (WinterMountain). Replaces the placeholder "THE FROST GUARDIAN".*

---

## 0. How to use this prompt

You are building the final boss of the first Nightmare in **Dormant**, a Unity 6 (URP) third-person action game, and you have Blender and Unity MCP access. The first Nightmare is roughly half the game, so this fight is the game's main skill check. It has to feel **enormous, relentless and maddening, yet fair**: every death should feel like the player's mistake.

Build it in this order, checking with the user between stages:
1. Concept and silhouette blockout (render it and confirm with the user).
2. High sculpt, then the game mesh, bakes and parts.
3. Rig.
4. **Animation**. This gets the most time. Animation is what sells this fight.
5. Brain, attacks and phases.
6. Arena, VFX and audio.
7. Tuning and playtest.

Keep to the project's existing conventions. They are listed in §9.

> **Design note:** The model is an *original* creature. Do not copy any existing concept art, character or game creature. Everything in §2 is a fresh design written for Dormant.

---

## 1. Fantasy and pillars

**Who it is:** The Fragment is a sliver of something vast that died in the mountain long before the Nightmare began. It is a broken piece of a god-thing that never finished falling. Its body never fully fused. Heavy plates of black-veined bone and old ice **hover slightly apart from each other**, held together by taut, glowing strands of pale cold light. When it moves, the gaps open and close like breathing. When it is hurt, pieces drift outward and snap back.

**Pillars:**
1. **Scale you feel in your neck.** The player looks *up* at it constantly. Its feet are hazards, and its body shadow covers the arena.
2. **Weight before speed.** Every move has visible mass. When it *is* fast, it feels wrong and unnatural, and that is the horror.
3. **Readable but cruel.** Every attack has a tell. The tells are honest, but the timing is designed to punish panic-rolling: delays, holds, feints and follow-ups.
4. **Arena-wide threats.** Like a cosmic final boss, it owns the whole space, not just melee range: sweeping beams, falling shards, rings of light.
5. **A charge-up you dread.** Long, telegraphed, devastating attacks that the player must answer with positioning, not reflexes.

---

## 2. Visual design (original)

### 2.1 Scale and proportions (game units, metres)
- **Standing height to the top of the back plates:** about 9 m. The player is about 1.8 m, so the boss is roughly **5×** the player.
- **Body length:** about 14 m including the tail section.
- **Footprint:** a 10 × 12 m oval. Treat its feet as the main collision volumes, not its body.
- **Head:** lowered at about 4–5 m for most of the fight, so the player can reach it during punishes. It rises to 11 m+ in phase transitions and the big charge.

### 2.2 Body plan
A **hexapod colossus** with a heavy forebody and a lean rear:
- **Forelimbs (2):** very long, the length of the whole body. Each ends in a **single great blade-limb**, a fused forearm-sword of bone with a serrated cold-light edge. It stands on these like crutches when moving slowly. They are its main weapons.
- **Midlimbs (2):** shorter and thick, planted wide. These are its stable stance legs. Their feet are broad, cloven bone hooves that crack the ground.
- **Hind limbs (2):** thin and backward-jointed, raised off the ground most of the time and folded like a mantis's. They slam down in specific attacks and during walking turns.
- **Torso:** a barrel of **floating overlapping plates**. Between them, cold blue-white light and deep shadow, with ribs visible inside the gaps. The plates drift apart up to 20 cm with each breath.
- **Neck:** long and segmented, made of separate vertebra-blocks floating in a line, connected by light strands. It can coil and extend.
- **Head:** **no visible face**. A narrow, crown-like cluster of upright shard-plates is arranged in a broken ring around a **single hollow orb of light** at its centre. That is the "eye", and the only part that ever looks straight at the player. The shards rotate slowly around the orb. When it charges, they spread outward like opening petals.
- **Tail section:** short and blunt, a hanging chain of floating plates that drag and scrape snow. It is used in one sweep attack.
- **Crown halo:** a faint, almost invisible ring of hovering ice fragments behind the head. It becomes the phase-3 visual (§6).

### 2.3 Surface and materials (2 materials max, plus 1 additive FX material)
- **Bone plates:** dark slate-grey to black bone, with **blue-white veins** running through cracks. Edges are worn and chipped. The undersides are frosted white.
- **Old ice:** translucent near the edges (use smoothness and a slight emissive rim, not real transparency). It is clouded with trapped dark shapes.
- **The light strands:** an additive, emissive cylinder mesh or `LineRenderer` between plates. They pulse with breathing, flare on attacks, and go red-orange in phase 3.
- **The orb:** an HDR emissive sphere (intensity about 12) with a ring of slowly rotating shard parts around it.
- **No fur and no slime.** It is clean, cold, geological horror.

### 2.4 Silhouette tests (must pass before sculpting)
1. Black silhouette on white at 64 px tall: it must read as one creature, with the long forelimbs and raised hind limbs obvious.
2. From the player's eye level at 6 m, the head and orb must be visible over the forelimbs.
3. Viewed from straight behind: the hind limbs and tail must differ from the front view (no symmetrical blob).

### 2.5 Technical budget
- **Body:** 60–80k tris. **Floating plates:** separate skinned meshes or rigid parts, 20–30k tris total. **LOD1** at 50% and **LOD2** at 20%.
- **Textures:** 4K body albedo (smoothness in alpha), 4K normal map, and a 2K atlas for parts and emission.
- **Pipeline:** build the plates as separate rigid parts weighted 100% to their own bones. That is what makes the floating "breathing" possible (§3.3).

---

## 3. Rig

### 3.1 Skeleton (about 110 bones)
- **Core:** `Root` (ground motion), `COG`, `Spine1–4`, `Neck1–7`, `Head`, `OrbPivot`.
- **Forelimbs (each):** `Clav`, `UpperArm`, `Forearm`, `BladeBase`, `BladeTip`. `BladeTip` is an end point used for hitboxes and trails.
- **Midlimbs (each):** `Thigh`, `Shin`, `Foot`, `Toe`.
- **Hind limbs (each):** `Coxa`, `Femur`, `Tibia`, `Tarsus` (mantis fold).
- **Tail:** `Tail1–6`.
- **Plates:** one bone per floating plate, parented to the nearest spine/limb bone (about 40 bones), named `Plate_<area>_<n>`.
- **Head shards:** `Shard_01–08` around `OrbPivot`.

### 3.2 Controls for animating
- **IK** on all six limbs, with foot and blade-tip targets and pole vectors.
- A **spline-IK** neck so its curve can be posed fluidly.
- A **COG control** with a separate breathing layer.

### 3.3 Procedural layer (runtime, `FragmentBody.cs`)
- **Plate breathing:** each plate bone gets a small offset away from its parent along its normal: `sin(t·0.9 + phase_i) × 0.08–0.2 m`. It is amplified by `Exertion` (0–1, set by the brain). On hits, a spring pushes plates outward and they snap back.
- **Light strands:** drawn between plate pairs each frame. Their width and brightness follow `Exertion` and the current phase colour.
- **Head shards:** they orbit `OrbPivot` slowly. On charge-ups they spread to a radius set by `ChargeT`.
- **Foot planting:** a runtime **ground-alignment IK** per foot. Raycast down and adjust the foot target and pelvis height so feet stay on uneven arena ground. No floating or clipping.
- **Look-at:** the neck and head track the player with clamps of ±80° yaw and ±40° pitch, spread across all neck bones (not just the head). Make sure the look-at turns the head's **actual forward axis**: test it with the bind pose. This bug happened on the Warden.

---

## 4. Animation direction (top priority)

### 4.1 Principles
- **Mass is everything.** Big things accelerate and decelerate slowly. Every step has a weight shift: COG drops 20–30 cm on contact and the body settles 3–5 frames after.
- **Overlap:** the plates, neck and tail lag 2–6 frames behind the motion that drives them, then overshoot and settle.
- **Anticipation scales with damage:**
  - Light swipes: 18–24 frames.
  - Heavy slams: 30–45 frames.
  - Charge moves: 2–6 seconds.
- **Holds:** big attacks freeze at full wind-up for 6–20 frames. The length is randomised by the brain (§5.3), which is what defeats roll-spamming.
- **Contact frames** get a 2–3 frame hit-stop on the boss itself, plus camera shake and ground decals.
- **Recovery** must leave **real punish windows**, 40–80 frames on the big moves. Fair and aggravating means: punishing when you fail, rewarding when you read it.
- **Root motion:** all locomotion and gap-closers use **root motion** from the `Root` bone, with the brain scaling distance to the target. This avoids the Warden's "sliding Temple Run" problem.
- **Turning:**
  - A creature this size cannot spin. It turns in **steps** with dedicated clips (45°/90°/180°, each foot re-planting).
  - The 180° turn is an attack in itself: a turning blade sweep.
- **Framerate:** author at 30 fps and sample at 60.

### 4.2 Required clip list

**Locomotion:**

| Clip | Frames | Notes |
|---|---|---|
| `Idle_Breath` | 120 loop | Plates breathe, head sways, one forelimb blade drags slowly in the snow |
| `Idle_Menace` | 90 loop | Lowered, orb fixed on the player, slight rocking |
| `Walk` | 64 loop | Six-limb gait: blades plant like crutches, midlimbs stride, hind limbs fold. About 2.2 m/s |
| `Stalk_Strafe_L/R` | 72 loop | Circles the player sideways, head locked on |
| `Lurch` | 40 loop | Fast, wrong-looking gallop: blades pull the body forward in big heaves. About 7 m/s |
| `Turn_45_L/R`, `Turn_90_L/R`, `Turn_180_L/R` | 36 / 50 / 70 | Stepped turns |
| `Step_Back` | 40 | Retreat hop on the midlimbs |
| `Stagger_Light` | 30 | Additive, on a separate layer |
| `Stagger_Heavy` | 120 | Collapses onto the midlimbs, head hits the ground, **crit window** (§5.6) |
| `Phase2_Transition`, `Phase3_Transition` | 300 each | Cinematic but playable around: the boss is invulnerable while dangerous FX play |
| `Death` | 420 | Plates drift apart in slow motion, strands snap one by one, the orb collapses to a point and goes out |

**Attacks:** one clip per attack in §5. Every clip carries animation events: `HitboxOn(id)`, `HitboxOff(id)`, `TrailOn(limb)`, `TrailOff(limb)`, `Impact(pos-bone)`, `Shake(strength)`, `Hold` (the brain may extend it), `FxCue(name)`, `SfxCue(name)`.

### 4.3 Animation quality checklist (verify every clip)
- [ ] No foot sliding on planted limbs (check positions in the Blender graph editor, under 2 cm of drift).
- [ ] The COG weight shift is visible on every footfall.
- [ ] The neck and tail follow through, with no rigid "statue" frames.
- [ ] Wind-up silhouettes are distinct from each other. A player must be able to tell attacks apart from **pose alone at 20 m**.
- [ ] Blade arcs are smooth: plot the blade-tip path with no kinks, and use the curves to set ease-in/out.
- [ ] Recovery poses read as vulnerable: head lowered, blades planted, plates "open".
- [ ] Every clip blends from `Idle_Menace` in 6–10 frames without a pop.

---

## 5. Combat design

### 5.1 Numbers and constraints

**Damage cap: no single hit deals more than 2.** The base player HP is 5.

| Tier | Damage | Used for |
|---|---|---|
| Light | 1 | Swipes, sweeps, shard rain, ring pulses |
| Heavy | 2 | Slams, charges, grabs, the big charge-ups |

Multi-hit attacks are allowed, but each hit is capped at 2. Add **0.35 s of post-hit invulnerability** so a combo cannot chain 3+ hits from one attack string. Make combos deadly through **follow-ups the player walks into**, not damage stacking.

**Boss HP:** 1800 (Phase 1: 100–65%, Phase 2: 65–30%, Phase 3: 30–0%). The player's sword deals 10/10/20, so that is roughly a 6–8 minute fight when played well.

**Stance (poise):** 300 points. The player's hits fill it at 1 per damage point, and it decays after 4 s without damage. When it breaks, the boss plays `Stagger_Heavy` (§5.6).

**Hitboxes:** capsules on blade bones, feet, tail and head, swept with sub-steps like the Warden's `OverlapCapsule` approach. AoE uses sphere or cone checks.

**Hurtboxes:** trigger capsules on every limb segment, the neck and the head (copy the Warden's `AddHurtboxes` pattern).

**Damage multipliers (rewards aggression to the right places):**

| Target | Damage | Stance |
|---|---|---|
| Legs | 1.0× | 1.5× |
| Head and orb | 1.5× (only reachable when lowered) | 1.0× |
| Plates | 0.7× | 1.0× |

**Roll i-frames:** currently 0.02–0.9 s of a 1.0 s roll, far too generous for this fight, and the main reason enemies feel dodgeable "with your eyes closed". Recommend changing them globally to **0.06–0.42 s**. If the user wants to keep the global value, add a boss-arena override instead.

### 5.2 Moveset (Phase 1)
Frame data is at 30 fps. "Tel" is the telegraph (wind-up), "Act" the active frames, "Rec" the recovery.

| # | Name | Range | Tel / Act / Rec | Dmg | Description and counterplay |
|---|---|---|---|---|---|
| 1 | **Crutch Swipe** | 0–9 m front | 20 / 6 / 30 | 1 | A forelimb blade sweeps horizontally at knee height. Tracks until frame 14. Roll *through* it, toward the boss. |
| 2 | **Double Crutch** | 0–10 m | 22 / 6 + 10 gap + 6 / 36 | 1 + 1 | Left then right swipe. The gap is randomised to 6–16 frames to catch rhythm-rollers. |
| 3 | **Pillar Drop** | 3–11 m | 34 (+ hold 0–14) / 4 / 60 | 2 | One blade rises vertically and slams. It leaves a 1.5 m ground fissure that lingers 3 s and deals 1 to anyone standing in it. **Big punish window.** |
| 4 | **Hoof Quake** | 0–6 m around midlimbs | 26 / 3 / 40 | 1 | Both midlimbs stomp, sending a 6 m shockwave ring. Punishes players hugging the legs. Jumping is not in the game, so the counter is to roll *out* early. |
| 5 | **Mantis Strike** | 4–14 m | 18 / 4 / 44 | 2 | The hind limbs unfold over the body and stab down in a scorpion-like arc. Fast (a surprise) but rare; cooldown 12 s. |
| 6 | **Plate Drag** | rear, 0–9 m | 16 / 8 / 28 | 1 | The tail chain sweeps 160°. The answer to players camping behind it. |
| 7 | **Lurching Charge** | 12–30 m | 30 / about 60 travel / 50 | 2 | Gallops at the player along a curve. Tracks until 8 m out, then commits. Ends in a skid; the blades plough two furrows. Dodge sideways late. |
| 8 | **Stepping Turn Sweep** | player behind | 70 (the 180° turn) | 1 | A turning attack: one blade trails at waist height through the whole turn. |

### 5.3 Anti-roll-spam tools (use on every heavy)
- **Variable holds:** a `Hold` event at wind-up peak. The brain extends it by `Random(0, holdMax)` frames, and up to 2× that if the player rolled during the telegraph.
- **Delayed second hits:** Double Crutch's gap and Pillar Drop's fissure.
- **Feints:** 20% of Pillar Drops cancel into Crutch Swipe at frame 26.
- **Roll reading:** if the player rolls before `tel - 8`, 60% chance to hold until the roll's i-frames end, then strike. Reuse the Warden's roll-read logic.
- **Tracking:** strong turn speed until a lock frame, then commit. Track slowly after the lock (40°/s) so the player must dodge *across* the attack, not just away from it.

### 5.4 Unique charge-up moves

**C1: Sunder Bloom** (Phase 1 at 75% HP once, then every ~45 s)
1. **Wind-up, 4.0 s:**
   - The boss rears on its midlimbs. The head rises to 11 m and the shards bloom open around the orb.
   - Light strands across the whole body pull taut and brighten. Plates drift far apart, making the body visibly "unfold".
   - Snow lifts off the ground around it in a 25 m circle.
   - A low rising tone; the music cuts to a drone.
2. **Release:** the orb fires a **downward collapse**. It deals **2** damage in a 9 m radius instantly, then **three expanding rings** pulse out to 30 m, 0.8 s apart. Each ring deals 1 and must be rolled through individually.
3. **Counterplay:**
   - Get out of the 9 m radius during the wind-up, then time three rolls.
   - The fastest players can deal heavy head damage (1.5×) during the first 1.5 s of wind-up, while the head is still lowering.

**C2: Fracture Lance** (Phase 2+, every ~35 s)
1. **Wind-up, 2.5 s:**
   - Both forelimb blades plunge into the ground and the boss anchors.
   - A thin **beam line** draws on the ground from the boss toward the player. It tracks slowly at 30°/s.
   - The orb charges, with shards spinning faster.
2. **Release:** a **sweeping beam** fires along the ground line, then **sweeps 120°** over 1.6 s. Damage: 2 on first contact, then 1 per 0.5 s while touching. Ice shards burst along its path and linger 2 s.
3. **Counterplay:**
   - Move *perpendicular* to the tracking line during the wind-up so the sweep starts away from you.
   - Or close in fast: the beam can't hit within 3 m of the blades.

**C3: The Long Fall** (Phase 3 only, used once, then every ~60 s)
1. **Wind-up, 6.0 s:** the boss's arena-wide signature.
   - It **leaps** out of the arena (a cloud of snow and shards) and disappears.
   - The sky darkens. A huge **shadow** circle (12 m) appears on the ground and follows the player at 70% of their sprint speed.
   - Meanwhile, **shard rain** falls: small 1.5 m targets, 1 damage each, 0.6 s warning.
2. **Release:** the boss crashes down where the shadow stopped. It deals **2** in 6 m, **1** in 12 m, and knockback. The arena floor cracks and 4 fissures radiate out, lingering 6 s.
3. **Counterplay:**
   - Sprint to lock the shadow's position, then change direction in the last 1.5 s. The shadow keeps going and stops 1 s before impact.
   - Dodge the shard rain while doing so.
   - **The boss is exposed for 4 s after landing** (blades stuck in the ground), with a guaranteed crit window on its lowered head.

### 5.5 Phases

**Phase 1 (100–65%): "The Stalker"**
- Uses moves 1–8 and Sunder Bloom.
- Stays mostly within 15 m and favours swipes and slams.
- The light strands are pale blue.

**Phase 2 (65–30%): "Unravelling"**
- **Transition (10 s):** plates tear off its back and orbit it as a slow **shield ring**. The strands turn white-gold. Unlocks Fracture Lance.
- **New moves:**

| # | Name | Tel / Act / Rec | Dmg | Description |
|---|---|---|---|---|
| 9 | **Orbiting Plates** | 24 / — / — | 1 per hit | Three of the shield plates launch at the player in sequence, 0.5 s apart. They are homing early, then fly straight; roll each. |
| 10 | **Blade Cascade** | 26 / 4+4+4+4 / 50 | 1 each | A four-strike combo, alternating blades while stepping forward. The last strike is delayed randomly by 0–18 frames. |
| 11 | **Anchor Spin** | 40 / 30 / 70 | 2 | Plants both blades and spins its body 360°. The hind limbs and tail sweep the full ring at 8 m. Huge punish afterwards (dizzy recovery). |

- **Change to existing moves:** all Phase 1 moves gain +1 possible follow-up (e.g. Crutch Swipe can chain into Hoof Quake).
- **Tempo:** cooldowns −20% and move speed +15%.

**Phase 3 (30–0%): "Fragment Ascendant"**
- **Transition (10 s):**
  - The boss **rises onto its hind limbs**, with its forebody held high like a rearing mantis.
  - The crown halo becomes fully visible as a ring of hovering ice.
  - The strands turn red-orange and the arena sky darkens.
  - The music shifts to the final theme.
- **New moves:**
  - **The Long Fall**.
  - **Halo Rain:** the halo fragments fire downwards in a spiral pattern around the player. 1 damage each, 1.2 s of telegraph per volley.
  - **Desperate Lurch:** Lurching Charge chained ×3 across the arena, with sharp turns between each.
- **Tempo:** attack chains are 1–2 attacks longer. Holds are longer and more common, and it feints more. Rare (10%) **delayed** Pillar Drop holds of up to 40 frames.
- **Fairness rule:** during Phase 3, at least one **guaranteed punish window** of 3+ s must occur every 15 s. Track this in the brain.

### 5.6 Stance break and crits
On stance break, `Stagger_Heavy` plays. The head drops to the ground for **4 s**, the orb is exposed, and the player's attacks on it deal **2×**. A special "visceral" hit (`Attack` while standing within 2.5 m of the orb) deals 120 damage with a unique camera beat. Optional; do it if time allows.

### 5.7 Behaviour (brain)
- Reuse the Warden's architecture: a state machine, `ScriptableObject` attacks (extend `WardenAttack` → `BossAttack` with charge-up and phase-gating fields), and weighted selection by range, angle, cooldown and recently-used penalties.
- **Never repeat the same attack 3× in a row.**
- **Pacing loop:** aggression (2–4 attacks) → reposition/stalk (1.5–3 s) → aggression. Insert charge-ups when off cooldown and the player is in their best-counter range bracket.
- **Camera support:** the lock-on target should be the **orb** when the head is low and the **chest plate** when it's high. Add a "boss lock" mode that keeps both the boss and the player framed, wider FOV (+10°).

---

## 6. Arena (WinterMountain summit)
- **Shape:** a 60 m roughly circular frozen plateau with a broken ring of ancient standing stones. The stones provide **no cover** from beams, which pass through them; they are landmarks only. Gentle bumps test the foot IK.
- **Entry:** fog gate → 10 s intro. The Fragment is curled like a dead thing, half buried in snow. It **unfolds** as the player approaches (piece by piece, plates lifting).
- **Phase-3 sky:** a darker skybox tint and falling ice motes swirling upward around the boss.
- **Fissure decals:** pooled, maximum 12 (reuse the `WardenFx` decal pool).

---

## 7. VFX and audio
- **Blade trails:** wide, glacial, slightly jagged, with a bright core and a cold outer smear (reuse `WardenFx` strand trails, scaled up).
- **Impacts:** ice shards, a snow plume, a ground crack decal and a dust ring sized to the attack.
- **Charge-ups:** bloom on the orb, strands brightening, particles drawn inward. **Audio:** rising tone, choir-like breath, the music ducking.
- **Body audio:** plates clink and grind every step. The strands hum, and their pitch rises with `Exertion`.
- **Music:** Phase 1 is a heavy drone plus percussion. Phase 2 adds strings. Phase 3 is the full choir theme. Death is silence, then one note.

---

## 8. Acceptance tests
1. **Silhouette:** passes §2.4 (renders sent to the user).
2. **Animation:** every clip passes §4.3. Send the user a turnaround GIF of `Walk`, `Lurch`, `Pillar Drop` and `Sunder Bloom`.
3. **Damage cap:** automated test shows no hit ever deals more than 2, and the post-hit invulnerability works.
4. **Fairness playtest** (simulated dodger bots like the Warden test):
   - A bot that rolls the instant the telegraph starts must take **far** more hits than one that rolls at `tel - 4`.
   - A bot that never attacks must die within 3 minutes.
   - A perfect-timing bot must survive Phase 1 without taking damage.
5. **Performance:** boss plus arena FX at 60+ fps in the editor with all Phase 3 effects active.
6. **Readability:** at 20 m, a tester can name each attack from its wind-up pose alone.

---

## 9. Project conventions (must follow)
- **Unity 6 URP.** Code lives in `Assets/_Dormant/Scripts/Enemies/` and `World/`. The boss is spawned through `BossEncounter.cs` (rename the boss to **"THE FRAGMENT"**).
- **Shared components:**
  - `Health` (with `DamageFilter`); add a boss stance component.
  - `EnemyBrain.ExternalControl = true` lets the custom brain take over.
  - `LockOnTarget`.
  - `CameraShake`.
  - The `WardenFx` patterns.
- **Blender:** export the FBX with `apply_scale_options='FBX_SCALE_ALL'`, **`bake_space_transform=True`**, `add_leaf_bones=False` and all actions. Clip take names are `Rig|ActionName`, so set the `ModelImporter` clips to match.
- **Runtime prefab:** in `Resources/Enemies/`. Rebuild it from the FBX after every re-export, and remap its materials.
- **Hurtboxes:** trigger capsules on bones, layer **Ignore Raycast**. All boss queries use `QueryTriggerInteraction.Ignore`.
- **Damage cap:** never exceed **2 per hit**.
