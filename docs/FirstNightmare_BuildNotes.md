# First Nightmare - build notes (story chapter)

What exists, how to test it, and what's left. Code: `Assets/_Dormant/Scripts/Story/`. Everything is spawned at runtime in
WinterMountain; the scene file is not touched.

## Beats (StoryScript*.cs)

| Act | Beats | What happens |
|---|---|---|
| 1 | a1-march, a1-camp | Chained march (MarchLine), whip, chasm, Bloodbane palming (SQ1), camp on the shelf, ration + warn choices |
| 2 | a2-attack, a2-free, a2-gambit | Rockfall + King lands, shield choice (slow-mo), chained larva fight + strangle, key, free Shifty/Scholar, run/hide/fight, wagon gambit (noose, wedges, ring, throw, push meter) |
| 3 | a3-flagons, a3-veteran, a3-night | 6 flagons (poison with Bloodbane; Scholar may notice), Shifty's rings (SQ3), the veteran (kill / water / leave; sword, cloak, boots, Silver Bell), fire: hand out flagons, talks (Scholar's secret), sleep |
| 4 | a4-rockfall, a4-watch | Rockfall, pilgrim stair climb (ice slips without boots, keep/drop the sword), ledge camp, night watch blind test (learned-blind), Shifty's boot theft if betrayed |
| 5 | a5-oldpath, a5-bait | Poisoned Shifty falls (grab prompt), blood on the rocks, Scholar's bait proposal: silent / expose / bell lure / kill him |
| 6 | a6-cave, a6-hero | Cold cave, the knight's speech (poisoned variant), outside: bell + hold breath / duel (DuelBrain) / bargain |
| 7 | a7-path, a7-king | Guide wisp to the TempleRoad, sound-stealth hunt (NoiseSystem, KingBrain hunt mode, stones on Q/LB), guardians shred a larva, boss in the hall (KingBrain boss mode), altar + shadows |
| 8 | a8-appraisal | Appraisal with the Fate ledger |

## New systems (this build)
- `StoryKing` - the King on the Pale Warden rig (scale 0.62, milky eyes, short arms). `KingBrain` - blind hunter / boss.
- `LarvaBrain`, `DuelBrain` (the knight), `StoryFollower` (companions), `StoryGuide` (violet wisp along a route).
- `NoiseSystem` + `PlayerNoise` - running (17 m), walking (2.5 m), attacks/rolls (11-13 m), getting hit (16 m), stones (26 m), bell (60 m). Rings show on the ground.
- `StoryUI.Meter` (push / hold), `StoryUI.BossBar`, choices are now queued (a second choice waits instead of hiding the first).
- `Resources/Story/CoveredWagon.prefab`, `CaravanFire.prefab` - copies of the camp's wagon and fire (the scene ones are static-batched, so runtime clones of them rendered at the camp).
- `StoryAutoPilot` (editor only) - test pilot: answers choices, uses interactables, walks/teleports to goals, chips enemies.

## Testing
- `F8` / `Shift+F8` jump beats in Play mode, or from code: `StoryDirector.Instance.Jump("a4-watch")`.
- Flags can be set before a jump to test a route: `StoryFlags.Set("bell")`, `StoryFlags.SetInt("berries", 4)`, etc.
- Autopilot: `StoryAutoPilot.Begin("1,0,2", god: true)` - comma list = answers for the next choices.
- A full autopilot run (start to appraisal) passed; grade A "Excellent".

## Known issues / next
- The TempleRoad flank is too steep in places; runtime causeways cover it, plus a "follow the pull" skip after 50 s stuck. A carved path from the map would be better (see MapRequests).
- Remove the editor-only berry bypass? (Done - removed.) Remove `StoryAutoPilot` from builds if wanted (it does nothing outside the editor).
- Balance: King/Hero damage and HP need a real-player pass (King boss 520 HP, -15% per death; Hero 140 / 70 poisoned).
- Delete `Assets/Screenshots` and `Scripts/World/FragmentArena.cs` (+ .meta) - leftovers.
