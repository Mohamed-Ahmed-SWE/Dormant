# Dormant — Phase 1 Level Flow

## Scope and status key

- **Current:** included in the Phase 1 project brief.
- **Proposal:** a design target that still needs implementation or review.
- The flow below uses the original design guide and the supplied prototype-state notes. It does not summarize novel chapters.

## First minute

| Time / beat | Flow | Status |
|---|---|---|
| 0:00 | Title screen presents three save slots; a new slot asks for the player's name. | Current |
| 0:10 | Begin on the Forgotten Shore and establish the dark sea, black-red grit, rib-like rocks, and a distant landmark. | Current |
| 0:20 | Let the player walk the open beach and see the shipwreck route. | Current terrain; route framing is a tuning task |
| 0:30 | Introduce shallow water: wading slows movement; deeper water pushes the player back. | Current |
| 0:40 | Point toward a named arrival landmark such as the Cliff Gate or the Soul Tree. | Names / landmarks current; exact camera beat is a proposal |
| 0:50 | Give a first readable enemy encounter with space to retreat and learn light attacks and lock-on. | Enemies and controls current; encounter order is a proposal |

## Level 1 — The Forgotten Shore

- **Goal:** Reach the Cliff Gate and establish a route into the next area. This is the Phase 1 use of the guide's Reach the Landmark quest.
- **Route:** Title → beach arrival → wreckage field → optional rock/coral side paths → Cliff Gate → Drowned Chapel transition. The exact branch order is a **proposal**.
- **Landmarks:** Soul Tree, rib-like rocks, wrecked ships, crimson coral blades, Cliff Gate, and the distant Dark City.
- **Traversal:** open beach for orientation; optional side paths for clues. Wading slows movement; deep water returns the player toward shore.
- **Encounter rhythm (proposal):**
  1. Quiet arrival and distant landmark.
  2. Clue at wreckage: cloth, scratches, or distant audio for Trace the Survivor.
  3. First fight in an open pocket; keep enemy telegraphs visible.
  4. Reward pocket with one Threshold Fragment or a small upgrade material.
  5. Short pressure beat near the gate, followed by space to regroup.
  6. Gate interaction and onward route.
- **Checkpoint:** a shore rest point is **not confirmed** in the project-state notes. **Proposal:** place one before a longer gate or elite sequence, not directly beside a future boss.
- **Quests / tasks:**
  - **Reach the Landmark:** route marker → debris field → gate mechanism → survive an elite encounter → reach a rest point. Gate/elite/rest placement remains a proposal.
  - **Trace the Survivor:** follow sparse physical and audio clues. A rescue-versus-resource choice is a proposal; no NPC is confirmed.
  - **Threshold Fragments:** five visually distinct placements: wreckage, bridge, crypt, elevated platform, elite. These are guide placements; not all are confirmed in the current shore.
- **Music / ambient:** low sparse drone during exploration, heavy surf, low wind, distant metal creaks; raise encounter rhythm only when danger begins.
- **Player learns:** use distant silhouettes to orient, read water boundaries, follow environmental clues, and enter a fight with room to observe.

## Level 2 — The Drowned Chapel

- **Goal:** make the interior a safe-to-dangerous loop around its campfire, with enemy encounters between regroup opportunities.
- **Route:** arrival from the shore → quiet orientation → clue or route choice → enemy encounter → reward pocket → campfire → next route. The precise grey-box path order is **to confirm**.
- **Landmarks:** the campfire is the confirmed rest-and-level-up point. Additional landmarks are proposals until the blockout is reviewed.
- **Encounter rhythm:** preserve quiet intervals; do not put combat at every corner. The three current enemy types are Drowned Acolyte, Bell Hound, and Carapace Scavenger, plus Awakened versions.
- **Checkpoint:** campfire rest is current. Confirm whether it is also the respawn checkpoint before documenting it as one.
- **Quests / tasks:**
  - **Threshold Fragments:** a bridge, crypt, elevated platform, and elite are guide-suggested placements; add only where the actual route supports them.
  - **Silent Bells:** **Proposal:** three sound-based mechanisms in separate chambers. Carvings and echoes teach the sequence; a wrong input triggers a hazard pulse, not an instant kill. Reward: shortcut door.
- **Music / ambient:** dripping cave ambience and strong echo; sparse low drone in exploration; rising rhythm in combat. Use a short pause or duck in the mix before important tells.
- **Player learns:** manage health, stamina, and essence; read silhouettes and attack tells; use the campfire to rest and level up; use inventory Memories and the four-slot hotbar.
- **Control note:** dodge/roll is switched off until suitable animation clips are added. Do not design a Phase 1 encounter that requires dodge timing.

## Phase 1 completion target

1. The player can start from a save slot and understand the first objective.
2. The Forgotten Shore route demonstrates landmark navigation, water boundaries, and at least one fair encounter.
3. The Cliff Gate gives a legible route transition, even if its mechanism is still a grey-box interaction.
4. The Drowned Chapel demonstrates an interior encounter, an enemy roster, and campfire rest/level-up.
5. HUD, hotbar, inventory, status pages, lock-on, light attacks, stamina, essence, and health diamonds remain readable.
6. Dodge/roll remains disabled until its animation is ready; unfinished quest choices and reward drops are labelled proposals.

## Later phases (sketch)

- **Phase 2 — Vertical slice:** one polished player, two basic enemies, one elite, one boss, a short main quest, checkpoint, and a complete loot loop.
- **Phase 3 — Art pass:** PBR materials, modular architecture, decals, foliage, lighting, fog, and VFX within a performance budget.
- **Phase 4 — Polish:** animation blending, camera collision, hit feedback, sound mix, accessibility, and playtesting.
- **Future progression proposal:** add a city route, optional crypts, a boss arena, and shortcuts only after traversal and encounter pacing are validated.
