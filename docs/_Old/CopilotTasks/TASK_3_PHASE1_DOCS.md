# Task 3 for Copilot: Phase-1 documents (writing only, no code, no game files)

You are helping a 2-3 person university team that is building **Dormant**, a 3D third-person action-adventure
(Unity 6, URP) inspired by dark-fantasy themes. Please write documents only. Do not edit any file under `Assets/`.

## Read first (the only source you should use)
- `Docs/Reference_GameDesignGuide.txt` (our original design guide: art direction, locations, creatures, combat, quests, animation, sound).
- Do **not** quote or summarise novel chapters. Everything must be original wording. Named places may be used as names only.

## What exists in the game today (so the documents match reality)
- Title screen with 3 save slots, name entry.
- **Level 1 - The Forgotten Shore** (open terrain): black-red grit beach, dark sea you can wade into (slows you down, deep water pushes you back),
  rib-like rocks, wrecked ships, crimson coral blades, a huge black Soul Tree with blood-red leaves, a cliff gate, a ruined castle (the "Dark City").
  Place names shown on arrival: The Cliff Gate, The Crimson Labyrinth, The Ashen Barrow, The Dark City.
- **Level 2 - The Drowned Chapel** (grey-box interior): dripping cave ambience, campfire (rest and level up), enemies.
- Player: armoured Paladin (Mixamo character), light attacks, lock-on, stamina, essence, health diamonds, hotbar (4 slots), inventory ("Memories"), status/stat pages, campfire levelling.
- Dodge/roll is switched off until proper animation clips are added.
- Enemies (3 so far): Drowned Acolyte, Bell Hound, Carapace Scavenger (plus Awakened versions).

## Write these files (Markdown, English, clear headings, tables where useful)
1. `Docs/WORLD_BIBLE.md`
   - Tone and art direction (from the guide, section 1), colour palette, material language.
   - One record per **location** using the guide's "Location record" template (section 11): Forgotten Shore, Cliff Gate, Crimson Labyrinth, Ashen Barrow, Dark City, Drowned Chapel.
   - One record per **creature** using the "Enemy record" template for the 3 existing enemies, plus proposed: Armored Sentinel, Shadow Stalker, Parasite Swarm, Echo Devourer (elite), Gate Warden (boss).
2. `Docs/LEVEL_FLOW.md` - level by level, from the first minute to the end of Phase 1 and a sketch of later phases:
   for each level: goal, route, landmarks, encounters in order (quiet / clue / fight / reward / safe spot), checkpoints, quests or tasks from the guide
   (Reach the Landmark, Trace the Survivor, Threshold Fragments, Silent Bells), **music and ambient sound identity**, and what the player learns.
3. `Docs/STORYBOARD_PHASE1.md` - 8 to 12 short storyboard beats (what the player sees, hears and does), as a table: beat, location, camera, action, sound, UI shown.
4. `Docs/CREDITS_AND_LICENSES.md` - list: Poly Haven textures (CC0), Cinzel and EB Garamond fonts (SIL OFL), Mixamo character and animations (Adobe terms, in-engine use),
   Unity Starter Assets. Mark clearly anything unknown as "TO VERIFY".

## Rules
- Keep each file under about 250 lines. Be concrete (names, numbers, short lists), not vague.
- Where the guide says "proposal" or "tuning hypothesis", keep that label.
- When finished, list the four files and any questions for the team at the end of your reply.
