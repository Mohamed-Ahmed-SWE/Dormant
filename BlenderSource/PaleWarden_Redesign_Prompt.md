# Pale Warden: visual redesign (make it serious and threatening)

You're working on **Dormant**, a dark 3D third-person action game in **Unity 6 (URP)**, with Blender available through MCP. The **Pale Warden** is a regular enemy in a snowy night level. It already has a rig, 19 animations and finished combat AI. **Its look is the problem:** it reads as goofy, not frightening. The jaw looks funny, and the creature as a whole isn't threatening.

Your job is to redesign the model's appearance so it reads as a serious, dangerous predator, **without breaking the rig, the animations or the combat code.** Read the whole brief first, then follow "Order of work" at the end.

The design must be **original.** Don't copy or imitate any existing creature from games, films or books.

---

## 1. What exists (keep it working)

- **Blender files** in `BlenderSource/`:
  - `PaleWarden.blend` is the sculpt source.
  - `PaleWarden_Rig.blend` is the game mesh `PaleWarden_Mesh`, armature `PaleWarden_Rig`, and 19 actions pushed as NLA strips.
- **The model** faces −Y in Blender and is authored about 6.5 m tall. Unity scales it by `0.42` (`CreatureVisuals.PaleWardenScale`), so it stands about **2.75 m in game**, 1.5× the 1.8 m player.
- **Bones** (30, names must not change):
  - Spine and head: `Root, Hips, Spine, Spine1, Chest, Neck, Neck1, Head, Jaw`
  - Arms: `Clav.L/R, UpperArm.L/R, Forearm.L/R, Hand.L/R, Fingers.L/R`
  - Legs: `Thigh.L/R, Shin.L/R, Foot.L/R`
  - Tail: `Tail1–Tail5`
- **Clips:** `Idle, Alert, Prowl, StrafeL, StrafeR, Burst, BrakeStop, Backstep, TurnL, TurnR, Rake_L, Rake_R, DoubleRake, Lunge, OverheadCrush, TailSweep, Flinch, Stagger, Death`.
  - The walking clips were generated with **two-bone IK against the current limb lengths**, so planted hands and feet don't slide.
- **Export:** `Assets/_Dormant/Models/PaleWarden/PaleWarden.fbx`.
  - Settings: forward −Z, up Y, apply transform, no leaf bones, deform bones only, bake NLA strips, no simplify.
  - Clip loop flags and **Animation Events** (hitboxes, trails, footsteps) live in the importer settings. Re-exporting the same file keeps them as long as clip names and lengths don't change.
- **Unity:**
  - Material `PaleWarden_Mat` (URP Lit, albedo + emission).
  - Prefab `Resources/Enemies/PaleWarden.prefab`.
  - Brain `PaleWardenBrain.cs`. It contains `BlenderTipsL/R`: the **Blender rest-pose world positions of the 4 claw tips per hand**, used for the slash trails and claw hitboxes.

## 2. Why it looks goofy now (fix every one of these)

1. **Jaw:** the lower jaw is a thin flat plank hinged at the back. It drops open like a mailbox lid, separate from the skull, with nothing connecting them.
2. **Teeth:** identical cones spaced evenly along both edges, like a comb or a picket fence. The mouth interior is a flat pink-maroon. Together these are what make it look comical.
3. **Head:** a smooth, symmetrical lofted wedge, like a crocodile toy. No bone structure, no skin over a skull, no weight.
4. **Eyes:** lilac glowing ovals with dark lid shapes. They read as cute cartoon or anime eyes, and the symmetric 5-eye pattern looks like an emoji.
5. **Horns and spikes:** smooth tubes and evenly spaced cones (spine plates, tail spikes, shoulder spikes) read as a toy dragon.
6. **Mane:** bright purple quills read as punk hair or a hedgehog.
7. **Body:** inflated tubes from a skin modifier, with uniform thickness and no anatomy. The surface noise looks melted, not like skin. The long noodle arms with a small head look comedic.
8. **Colour and value:** almost pure white and glossy under moonlight, like plastic or a snowman. There's no dark-light value structure, and the purple accents are oversaturated.

## 3. The direction: a starved apex predator

What should make it frightening is **anatomy that feels real but wrong**, plus a **low, coiled, predatory silhouette.** Less detail, but better detail.

**Silhouette and proportion**
- The head is carried **low, below the shoulder line**, on a thick muscular neck. It should look like it's always about to strike.
- **Heavy shoulders and forearms** (it walks on its knuckles; those are its weapons). Then a **narrow, starved waist**, then strong hindquarters.
- The head is **bigger and heavier** than now, about 1.3×. A small head reads as silly.
- Read the black-fill silhouette from the side and the front. It must look menacing with no detail at all.
- **Break symmetry:** one shoulder slightly higher, one or two broken spikes or claws, uneven scars.

**Head and skull**
- A **skull you can feel under the skin:** heavy overhanging brow ridge, deep eye pits, sharp cheekbones, a long but **deep** muzzle (not flat), and two narrow slit nostrils.
- The skin is stretched tight and **split in places**, showing pale bone on the muzzle and brow.
- **Five eyes, but not cute:** small pinpoint lights deep in the sockets, with no lids, rims or sclera.
  - Two main eyes under the brow, three smaller ones placed **asymmetrically** higher on the skull.
  - Mostly in shadow, so you see a faint violet glint (`#A580CA`) rather than shapes.

**Jaw and teeth (the most important fix)**
- A **real mandible:** U-shaped, thick and wide at the hinge, tapering toward the front.
- **Jaw muscle** (a masseter mass) and skin connect it to the skull, so opening the mouth **stretches** the cheek skin instead of separating two pieces.
- When the mouth is open you should see a dark, wet throat (near-black red) and maybe skin strands, not a flat pink plate.
- **Lipless, receded gums.** The teeth are **irregular**:
  - different lengths and slight angles, crowded and overlapping
  - a few broken, needle-thin toward the front
  - **two pairs of long interlocking fangs**
- With the mouth **closed** the fangs overlap outside the jaw line, so it looks dangerous even at rest.
- Keep the hinge at the `Jaw` bone's head. If you move the bone, see section 5.

**Body anatomy**
- Visible **musculature and tendons** on the shoulders, forearms and thighs.
- **Ribs and shoulder blades pressing through** thin skin, a sunken belly, and a ridge of **vertebrae** bumps down the back.
- Long fingers with **calloused knuckles**, and thick, hooked, **blackened claws** that are chipped and uneven.

**Growths and hair**
- **Remove the purple quills.** Replace them with sparse, long, **matted strands of dark grey-black hair** hanging from the neck and shoulders, crusted with frost at the tips.
- Use few strands. It should look diseased, not fluffy.
- **Spikes:** only 3–5, **irregular broken bone growths** erupting through the skin along the spine, with raw torn edges. Tail spikes become a ridge of vertebrae with a few uneven spurs.
- **Horns:** either remove them, or make them short, cracked, backward-pointing bone with one snapped off. No smooth curved tubes.

**Skin, colour and value**
- Skin is **thin, slightly translucent grey with a cold blue tint**, not white.
- Darker and **frostbitten** at the hands, feet, mouth and tail: grey-violet to near black.
- Faint dark veins on the forearms and neck, dry cracked patches, a few old scars, frost dusting on upward-facing surfaces.
- **Value structure:** a mid-dark overall body, the palest tones only on exposed bone and the upper skull, and the darkest tones in the mouth, eye pits and claws.
- **Violet only in the eyes** (and at most a faint glow in the veins).
- Matte skin with slight sheen; teeth and bone dull ivory, not white.

**Attitude** (small pose changes, allowed)
- In the `Idle` clip, raise the shoulders slightly, lower the head, and part the jaw a few degrees so the fangs show.
- Optional extra: breath steam puffing from the mouth every 2–3 s in the cold. That's a small particle effect in `WardenFx`.

## 4. Things to avoid

- Big round or oval eyes, eyelids, or anything "expressive".
- Evenly spaced identical teeth or spikes.
- A jaw that can be read as a separate piece.
- Pure white, glossy or saturated colours.
- Inflated tube limbs and noisy "melted" displacement.
- Cartoon proportions, such as a tiny head or noodle arms.
- Copying a recognisable existing creature design.

## 5. Technical constraints (so the game keeps working)

- **Keep bone names and hierarchy.** If you must move joints, keep each limb's joint-to-joint lengths within ±3%:
  - Arms: shoulder → elbow → wrist → knuckles
  - Legs: hip → knee → ankle → toe
- Otherwise the IK-made walking clips will slide. If limb lengths do change, **regenerate** `Prowl, Burst, StrafeL, StrafeR, TurnL, TurnR`:
  - Use two-bone IK on each limb (thigh/shin to the foot tail; upper arm/forearm to the hand tail).
  - Plant contacts that move backwards at the clip's native speed: Prowl 1.0 m/s, Burst 4.5, Strafe 1.2 sideways, Turn 120°/s, all at game scale 0.42.
  - Keep the same frame counts: 32, 12, 30, 30, 24, 24.
  - Measure planted drift ≤ 5 cm at game scale (Burst may reach about 12 cm).
- **Jaw:** the mandible, lower teeth and lower lip area are 100% `Jaw`. Cheeks and jaw muscle blend `Jaw`/`Head`. The upper teeth and skull are 100% `Head`. Add edge loops around the mouth and hinge so they deform cleanly at the 35° the clips open the jaw.
- **Skinning:** build the new mesh, then transfer weights from the old `PaleWarden_Mesh` (a Data Transfer modifier, nearest-face interpolated) and fix the jaw, fingers and spikes by hand. Rigid parts (claws, teeth, bone spikes) are weighted 100% to one bone.
- **Budget:** about 35–45k triangles, one material (two at most), 2048 textures.
- **Detail:**
  - Bake from a high-detail sculpt (multires or dynamic topology) into a **normal map**. That's where the skin, tendon, crack and scar detail must come from, not from displaced geometry.
  - Also bake albedo, roughness and emission (eyes only).
  - Add the normal map to `PaleWarden_Mat` (URP Lit `_BumpMap`).
- **Claw tips:** after the redesign, export the 8 claw-tip positions (Blender world, rest pose) and update `BlenderTipsL/R` in `PaleWardenBrain.cs`. Check the slash trails start exactly at the claw points.
- **Scale and orientation:** keep facing −Y and the same overall height, so `PaleWardenScale = 0.42` still gives about 2.75 m.
- **Export** with the same FBX settings and path. Then confirm in Unity:
  - all 19 clips are still listed with their loop flags and events
  - the prefab still uses `PaleWarden_Brain.controller`

## 6. Order of work

1. **Concept check:** sculpt the new head and jaw first, and the silhouette blockout of the body. Render front, side, three-quarter and a mouth-open close-up under dark blue night light with a cool rim light. Stop and show these before the full detail pass.
2. **Full sculpt:** anatomy, skin detail, growths, hair cards.
3. **Game mesh and UVs**, then bake albedo, normal, roughness and emission.
4. **Rig:** bind, transfer weights, then fix the jaw and fingers.
5. Check all 19 clips in Blender: no tearing at the jaw, shoulders, elbows or tail.
6. Export, then update Unity: material, normal map, claw-tip positions.
7. Play-test in `WinterMountain`.

## 7. Acceptance checks (show evidence for each)

1. A silhouette (black fill) of side and front views looks predatory and menacing, with the head carried low.
2. **Mouth closed:** interlocking fangs visible. **Mouth open:** reads as one skull with a hinged, muscled jaw, with irregular crowded teeth and a dark throat. Nothing looks like a comb, plank or mailbox.
3. The eyes read as faint pinpoints in shadowed sockets. No lids, no oval shapes.
4. No purple quills, and no evenly spaced or perfectly symmetric spikes.
5. Overall value is mid-dark, not white, and the normal-map skin detail is visible from the player camera at 3 m.
6. Every clip plays without tearing. Prowl and strafe foot drift ≤ 5 cm. The claw trails start at the claw tips.
7. ≤ 45k triangles, no Unity console errors, and the combat brain still works (it stalks, attacks and its hitboxes connect).
8. In-game screenshots from the player camera at 3 m and 8 m: idle, mid-Rake, the Overhead wind-up, and the Lunge in the air, in the level's night lighting.

Report what you changed, the final triangle count, any limb-length change and how you handled it, and which files you touched.

*If a teammate can sculpt by hand, the **head and jaw** are where hand sculpting pays off most. Everything else can be done procedurally.*
