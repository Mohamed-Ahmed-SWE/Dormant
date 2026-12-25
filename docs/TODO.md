# Dormant - open TODO list

## Parked on purpose (remind the user to fix these)
- **Dodge**: ON since 2026-12-04 (tap Left Shift / B, Mixamo Standing Dodge Forward, i-frames, goes the way you face when no direction is held). Still to polish: a back-step clip, and delete `PlayerDodgeFeel.cs` (unused) once nobody needs it.
- **Start kit**: the hero starts with NO sword and NO shield. The Novice's Blade is a glowing pickup 3 m in front of the spawn in the Chapel and the Shore (`Dormant > Place Starter Blade`); the baked shield mesh on the model is hidden. The duel shield (`PlayerShield`) draws its own. Decide with the team if the Shore should also keep one.
- **Moveset polish**: the Mixamo Playables foundation and G/H/K/reload hooks are in place. Verify controls in a standalone build, then add remaining stances,
  jump variants, and emotes (wave, bow, clap, sit by fire). Verify G / H / K and the reload clip with the key command (see `ClaudeBridge`: `key G`).
- **Enemy models**: current primitive creatures (`CreatureVisuals.cs`) are placeholders (Blender models later). Missing from the design guide:
  Armored Sentinel, Shadow Stalker, Parasite Swarm, Echo Devourer (elite), Gate Warden (boss).
- **Level 2+ build**: Dark City streets (castle at z=165 on the shore map is only an outline), Drowned Chapel upgrade, a third level. Level-by-level
  sound identity: shore = wind + surf (done), chapel = cave drips, city = distant metal creaks, labyrinth = insects + coral hum.
- **LAN Duel**: the duel-only shield/loadout hooks exist, but there is no arena, lobby, round flow, remote-player replication, or LAN transport yet.
  Keep the remaining design and acceptance checklist in `Docs/LAN_DUEL_DESIGN.md`.
- **More guns**: data-driven gun definitions and hidden caches exist for the revolver, machine pistol, shotgun, and scoped rifle. The sniper definition is not
  placed in the world; the knife exists as an item but is not yet a playable melee moveset. Test balance and each weapon before release.
- **Mixamo clips** (`Assets/_Dormant/Animation/Mixamo`) are referenced from `Resources/MovesetClips.asset`; reload, dance, headbutt and kick hooks exist.
  Dodge is wired through the same graph (PlayerMoveset plays it while PlayerCombat is Rolling).
- **More moves (user asked, 2x)**: stances and poses - crouch, sit, jump variants, run variants - plus dances and boxing / fists-only fighting
  (two bare hands, for when the ammo is out and the sword is away). All from Mixamo; needs the user's Mixamo sign-in and per-file download approval.
  Plan: one `PlayerMoveset` component (PlayableGraph over the Animator) + a small emote wheel; the duel mode (see LAN_DUEL_DESIGN.md) can use the fists too.
- **Chapter plan + art reference** (`Docs/CHAPTER_PLAN_AND_ART_REFERENCE.md`): verify the shore's crimson coral, horizon band, and Crimson Spire visually; add
  real creature meshes later (the Carapace Scavenger is still primitive-built) and revisit the pistol-offhand/sword pose.
- **Documents**: `Docs/CopilotTasks/TASK_3_PHASE1_DOCS.md` (world bible, level flow, storyboard, credits) is ready to hand to Copilot.
- **Cleanup**: `PlayerDodgeFeel.cs` is unused now; delete it.

## Done recently
- Ashen Pistol: a Tool Memory found in a crate hidden behind a boulder on the shore (press E); draw with its hotbar key, LMB fires, R reloads.
- In-game UI restyled (rounded framed panels, item emblems, aligned HUD corner, hotbar with key badges).
- Creatures now follow the terrain (gravity + collisions) and spawn clear of props.
- Surf + wind replace the chapel drip sound on the shore; softer splash and wading sounds.
- Shore dressing from the guide: rib-like rocks, shipwrecks, ropes; place names on arrival; softer post-processing grade for the shore.
- Mixamo clips are stored in a Resources-backed moveset asset; the player has Playables hooks for dance, headbutt, kick, and reload.
- Inventory is now a code-built grid with category tabs, equipment, vitals, item details, Equip/Drop/Inspect, and hotbar assignment.
- Inventory grid layout fixed: item cards were invisible (a Mask on a transparent image), panels overlapped, tabs wrapped, HOTBAR label hidden. Dev bridge got a `key` command to press keys in Play mode.
- Duel-only damage filtering, temporary sword/shield loadout, shield durability, and shield HUD hooks are implemented; story mode does not enable them.
- GunDefinition assets cover the pistol, revolver, machine pistol, shotgun, scoped rifle, sniper, and knife; four additional firearm caches are placed in the Chapel/Shore.
- The shore has a Crimson Spire/horizon-band art tool, and the Carapace Scavenger's primitive shell palette is orange-brown.
- Removed the water shader's debug rendering branch. The dodge is enabled (Shift tap).

