# LAN Duel mode (1 vs 1) - design notes

Status: **partially implemented**. Phase 1 (due Monday 2026-12-07) does not need the networked mode.

Implemented so far: duel-only `Health` damage filtering, a front-arc shield with durability/HUD and a development enable hook, a temporary sword-and-shield
loadout that restores the solo save when its scene exits, weapon definition assets, and extra story-world caches. The current build still has no duel arena,
title entry, lobby, round flow, team selection, remote-player replication, LAN discovery/transport, or complete knife/fists combat.

## What the team asked for
- **Teams, not only 1v1**: the host chooses the match size (1v1, 2v2, 3v3 ... up to a cap we set), and every player picks a side:
  **Black team vs White team** (blacks together, whites together). The same Paladin model is tinted per team.
  1v1 is simply the smallest team size. **Uneven teams are allowed** (2v1, 5v1, 3v2 ...): the host sets the number on each side freely.
- **Two ways to play**: solo = the novel's story, place by place (Chapel -> Shore -> Dark City -> ...). LAN = duel mode: each player picks a weapon
  (pistol, knife, fists / boxing) and the sides hunt each other; fists use the boxing moves.
- **The host chooses the rounds to win** (any number, default 4). We only set the limits; the host picks the value in the lobby.
- The host picks the **map** from a screen of boxes with thumbnail pictures; the other player joins that room.
- Joining must be **easy**: no typing an IP address. The host presses "Host"; the other player sees the room in a list and presses "Join".
  (A copy-able code / the host's IP is only a fallback.)
- It is a **shooter**: pistols are required, plus a melee weapon (knife / the sword).
- Players hide and chase each other. Each picks a weapon loadout before the round.
- Rounds: first side to reach the host's chosen number of round wins takes the match. Idea: a big **gem in the middle** of the map as an extra objective / tie-breaker.
- **Many guns** in many shapes and colours (see the weapons list below).
- Story mode stays solo; this is a separate "Duel" entry on the title screen.

## Suggested build order (smallest working thing first)
1. **Local arena scene** with two spawn points, a round counter UI (0-0, "Round 3", "White wins the round") and a reset between rounds.
   Reuse `PlayerGun`, `Health`, `PlayerCombat`. Weapons are always owned in this mode (no crate).
2. **Networking**: no Netcode package is installed, so keep it light - a small UDP socket peer:
   - Host broadcasts "room + map id" on the LAN every second; the other player's lobby lists rooms and shows a Join button.
   - 20 Hz state packets: position, yaw, animator speed, gun drawn, health. Shots are events (origin, direction); the victim's machine applies damage.
   - The remote player is a puppet (Paladin with a black tint) driven by the packets.
3. **Map pick screen**: one box per map with a thumbnail (screenshots taken with the dev bridge `camshot`), host choice shown to both players.
4. **Weapon pick** per round: pistol or knife (+ sword), then the gem rule.

## Weapons list (user: "we need many guns, many shapes and colours")
Build guns as data (one small asset per gun: model parts, colour, damage, magazine, fire rate, scope zoom, sound pitch) so adding a gun is cheap.
First batch: Ashen Pistol (done), revolver, machine pistol, shotgun, rifle with scope, sniper (long scope), plus a knife for melee.
Each gun gets its own colour family (ash grey, rust red, bone white, ember orange, deep blue) and a different shot sound.
In story mode guns are found hidden in the world (crates, beside rocks); in duel mode every player picks a loadout before the round.

## Shield and sword-as-item

This feature is for duel mode only. Story mode keeps its current sword behavior and never enables the shield.

- Every duel loadout grants the `ashen_sword` and `shield` items from the start; the player also selects a gun, knife, or fists.
- With a melee weapon selected, holding right mouse raises a shield on the left forearm. With a pistol selected, right mouse continues to scope; there is no input conflict.
- The shield blocks damage only from its forward 120-degree arc. Attacks from behind and environmental damage are not blocked.
- Shield durability starts at 6 blocked-hit points. A normal blocked hit spends 1; a heavy blocked hit spends 2. At zero, the shield shatters, cannot be raised again that round, and its durability is shown as broken on the HUD.
- Current prototype identifies a heavy hit by damage amount (10 or greater), not by an attack-type tag; replace this threshold with explicit hit metadata before balancing duel weapons.
- Respawn / next-round reset restores durability and allows blocking again. A disabled duel shield has no effect on story-mode `Health.TakeDamage` behavior.

Implementation and verification checklist:

1. Add an optional damage-filter hook to `Health`; when no filter is installed, damage behavior must remain unchanged. The duel shield filter returns the remaining damage and consumes durability only for a valid frontal block.
2. Keep shield activation gated behind duel mode (or an explicit development hook). Do not alter the story player's default sword flow.
3. Add shield and sword inventory definitions plus a duel-only loadout grant. Keep both out of story-mode starting inventory changes.
4. Still required: test frontal, rear, and environmental hits; confirm heavy hits consume two points, the sixth normal block breaks the shield, and a new round restores it.

## Open questions for the team
- Which maps are duel maps? (Shore beach, Chapel nave, a new small arena?)
- Is the gem a pickup that gives the round, or a heal/speed power-up?
- Maximum team size (4v4?) and the maximum rounds the host may pick.

## Not decided
Whether to add the official Unity Netcode package instead of a custom socket. Custom keeps the project small; Netcode is more work to learn but safer for later.
