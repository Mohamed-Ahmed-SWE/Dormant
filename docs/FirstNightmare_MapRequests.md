# First Nightmare — map requests (WinterMountain)

The First Nightmare is becoming a story chapter (see `Docs/FirstNightmare_Story_Prompt.md`). The story code spawns its own
characters, props and triggers at runtime, so **nothing in the scene has to change for it to run**. Until something below
exists, the story uses a grey-box stand-in. All story positions live in one table: `Scripts/Story/StoryPoints.cs`.
If you move something, tell Lizard (or update that table).

## How the story uses your map today

| Story place | Uses | Point in `StoryPoints` |
|---|---|---|
| The chained march | the Mountain Road from its foot (just north of the Caravan Camp) up the spiral, past the torches | `MarchStart`, `MarchRoute` |
| The stone platform (the caravan dies here) | the road around **(80, 127)**, about 32 m up the east flank | `Platform`, `PlatformEdge` |
| The rockfall | the road just past the platform, around **(66, 155)** | `Rockfall` |
| The climb + hidden alcove | a runtime **pilgrim stair** from the road at (64.5, 150.5) up to a ledge at **(62, 128)**, ~18 m above the platform | `Alcove`, `WatchPoint` |
| The old path | down from the ledge to the road past the rockfall, then the upper rings: (43, 163) → (7, 180) → (-25, 158) → (-52, 133) → **(-39, 97)** (blood on the rocks) → (-15, 68) → (18, 86) | `BloodRocks`, `BellLedge`, `OldPath` |
| The hidden cave | your **Summit Cave** (mouth around (16, 86, 131)) | `CaveMouth`, `CaveInside` |
| The run to the temple | down the north-east shoulder from the cave to the TempleRoad, then **your WayStones** round the mesa | `MoonPath` + the TempleRoad children |
| The black temple (final boss + altar) | your **Shadow Temple** hall: door (123.5, 232), centre (138, 239), the story's black altar at **(148, 242)** | `TempleSteps`, `TempleDoor`, `HallCentre`, `Altar` |
| Side areas (optional) | **Camp_East** (Fragment pack) and **Camp_West** (Pale Warden) | `SideEast`, `SideWest` |

## Requests (most useful first)

1. **Stone platform at (80, 127).** A flat stone shelf on the outside of the road, ~25 × 15 m, ending in a **sheer drop**
   (at least 12–15 m) so a wagon can roll off it. A rock wall on the mountain side. This is the main stage of Acts 1–3.
2. **Rockfall at (66, 155).** A slide of rocks that blocks the road completely (it must look like there is no way past).
3. **The alcove at (62, 128).** A small hollow behind a ledge, high enough above the platform to **look straight down on it**
   (the night-watch scene). A climbable slope from the platform up to it.
4. **A way from the summit to the temple mesa.** Today the Summit Cave (y ≈ 85) and the temple mesa (y ≈ 52) are not
   connected by a path. A narrow path or an old stone bridge from the mountain's north-east shoulder to the mesa rim
   (near the WayStone at (94, 52, 213)) would make the final run work. The story will grey-box one if needed.
5. **Temple interior.** A hall of at least 30 m for the boss fight, columns, a partly fallen roof (moonlight), and a big
   black **altar** at the far end. Steps outside with space for piles of bones.
6. **Summit Cave.** The story needs the cave **without a lit fire** in one scene (the hero forbids fire). It hides the
   cave's `Campfire` at runtime for that scene; no change needed unless you'd rather add a cold fire pit.
7. **Side areas.** Make Camp_East and Camp_West feel like places worth a detour (a frozen corpse, a shrine, a glint of loot).

## Update - what the story builds itself now (Day 3-6)

- **The platform shelf** at (80, 127) is a grey-box cube with rock faces; the wagon goes over its east edge.
- **The rockfall** is runtime boulders at (67.5, 157). **The pilgrim stair** (stone slabs on pillars) climbs from the road at
  (64.5, 150.5) to a ledge with boulders at (62, 128); the night watch looks down from there onto the platform.
- **The TempleRoad is the big one.** Between WayStones 5 and 16 the mesa's flank is steeper than the player can walk
  (45-63 degrees at points), so the story lays **stone causeway slabs** over the steep stretches at runtime. They work, but a
  carved path (a ledge cut into the flank, about 3 m wide, never steeper than ~35 degrees) following the WayStones would look
  far better and is the single most useful map change now. If the player gets stuck anyway, after 50 s without progress
  the story offers a "follow the pull" skip to the top.
- **Temple hall:** the boss uses your hall as it is (columns, moon pools, fallen drums). The story adds a black altar at
  (148, 242) and picks larva spawn spots from your `Rubble` / `FallenSlab` objects - keep those names if you can.

Nothing here is urgent for the scene to work; each one makes its act look like the novel instead of a grey box.
