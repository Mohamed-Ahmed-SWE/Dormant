# Copilot task 1 - Research the novel "Shadow Slave" for the game

You are helping a university team build **Dormant / Nightmare Seed**, a 3D third-person action-adventure
(Metroidvania) game in Unity, based on the web novel / manhwa **Shadow Slave** (author: Guiltythree).
The main developer (Claude) needs a clean, structured information file so the game's maps, monsters and story
match the novel. **You only do research and write ONE new file. Do not touch any other file in the repo.**

## Where to look (use all of them, in this order)
1. The manhwa chapter the team already uses (image pages, no text): https://vortexscans.org/series/shadow-slave/chapter-1
   Open it, look at every image page and describe what you actually SEE (places, creatures, colours, mood, clothing, items).
2. The Shadow Slave wiki: https://shadowslave.fandom.com (search: Forgotten Shore, Nightmare Spell, First Nightmare, Second Nightmare,
   Nightmare Creatures, Aspects, Memories, Echoes, Soul Shard, Soul Sea, Awakened, Sleepers, Cursed Sleepers, Corrupted, Fallen, Transcendent, Rank).
3. A normal web search for anything the wiki does not cover.

## What to write
Create exactly one file: `Docs/NOVEL_NOTES.md`. Write in English, in your OWN words (short summaries, at most 3 sentences per entry,
no long copied passages, no quotes longer than a few words). After every entry add `Source:` with the URL or "manhwa ch.1 page N".
If something is a guess, write `(UNSURE)` next to it. NEVER invent details - an empty section is better than a made-up one.

Sections, in this order:

### 1. World in 10 lines
What the Nightmare Spell is, what Sleepers/Awakened/Masters/Saints/Sovereigns/Supremes/Transcendents are, what Memories and Echoes are,
what Soul Shards and the Soul Sea are, what "Aspect" and "True Name" mean, ranks of beings (Dormant, Awakened, Fallen, Corrupted, Transcendent...).

### 2. Locations (one block each)
For EVERY location that appears in the novel or the manhwa (Forgotten Shore, the Bright Castle, the Dark City / Shadow gates, Hollow Mountain,
Ivory Tower, Dormant's real-world places, the Nightmare trials, Dream Realm ...), give:
- Name | Which Nightmare/arc | Chapters (if known)
- Look: terrain, sky, light, colours, materials (sand, bone, black stone, coral, ruins ...), weather/sound/atmosphere
- Landmarks the player could walk to
- Creatures that live there
- 2-3 "set piece" ideas that fit a 3D action game (a cliff gate, a ruined hall, a boss arena ...)

### 3. Nightmare Creatures / monsters (one block each)
Name | Rank | Where | Look (size, colour, body parts) | How it fights (attacks, speed, weak point) | What it drops (Soul Shards, Memory, Echo)
Include every creature mentioned in the first 100 chapters: e.g. Carapace Scavenger (crab-like), Sand creatures, Memory Demons, Corrupted beasts,
Fallen Devil/Demon ranks, the Weaver, Nightmare Creature types by rank. Mark (UNSURE) if you are not certain of a name.

### 4. Characters (main + important side characters, max 15)
Name | Role | Look (hair, eyes, clothes, build) | Aspect / abilities | Personality in one line | First appears

### 5. Aspects, Memories and Echoes that appear early (first ~60 chapters)
Name | What it does | Rank | Owner (if any)

### 6. Story outline, only the first Nightmare (the Forgotten Shore trial)
Numbered list of events, one line each, in order, with chapter numbers if known.

### 7. Visual reference list
A bullet list of the most visual scenes (10-20 of them) the artists should reproduce in 3D, each with one line describing colours and lighting.

### 8. Arabic summary (5-8 lines)
Short plain Arabic (Egyptian is fine) summary of the story and the world, for the university documents.

## Rules
- ONE new file only: `Docs/NOVEL_NOTES.md`. Do not edit code, scenes, assets or other docs. Do not run Unity.
- Do not reproduce song lyrics or long copyrighted text. Summarise.
- Keep it under ~600 lines. Facts over style.
- When finished, reply with: the number of locations, creatures and characters you documented, and a list of everything marked (UNSURE).
