# Task 5 — Fix list from the owner's play test (2026-12-07)

You are GitHub Copilot working inside the Unity 6 project `Dormant` (URP, C#). Read `Docs/TODO.md`,
`Docs/LAN_DUEL_DESIGN.md` and the scripts named below before you change anything. Work one task at a time,
in the order below. After each task: make sure the Unity Console shows 0 compile errors, then add one line to
`Docs/CopilotTasks/TASK_5_REPORT.md` in the format `Task N — DONE / PARTIAL / NOT DONE: what changed, which files, what you tested`.
Never say DONE unless you tested it in Play mode. Do not delete working systems. Do not commit or push.

Rules for every task:
- Keep all names/strings in one place (existing UI style/string helpers); no copied art or text from the novel.
- Prefer small, readable changes in the existing scripts over new frameworks.
- Avoid per-frame allocations and new `Update()` loops where an event works.

---

## Task 1 — Bullets must stop at walls and bodies (CRITICAL)
Files: `Scripts/Player/PlayerGun.cs`, `Scripts/Duel/TeamActor.cs` (if it fires too).
Problem: shots pass through walls and through characters; the tracer looks like a faint line of light.
Do:
1. Hit detection = one `Physics.Raycast` (or `RaycastAll` sorted by distance) from the camera centre to find the aim point,
   then a second ray from the muzzle to that point. Use a `LayerMask` that includes world geometry and hurtboxes and
   excludes the shooter's own colliders. Damage ONLY the first collider hit. If the first hit is a wall, no damage.
2. Spawn the impact effect at `hit.point` facing `hit.normal` (spark/dust; blood-like dark particles on creatures).
3. Replace the light-line tracer with a short, bright, fast-moving streak (a `TrailRenderer` or a stretched quad that
   travels muzzle → hit point in ~0.05 s, then fades). It must end exactly at the hit point.
Test: shoot a wall with an enemy behind it → enemy takes 0 damage, impact appears on the wall.

## Task 2 — Gun size and grip per weapon
Files: `Scripts/Player/GunDefinition.cs`, `Scripts/Player/PlayerGun.cs`, `Editor/ArsenalBuilder.cs`, the assets in `Data/Resources/Guns/`.
Problem: some guns are held correctly, others float or look too big (the sniper is huge).
Do: add to `GunDefinition`: `public float viewScale = 1f; public Vector3 gripOffset; public Vector3 gripEuler;`
Apply them where the gun mesh is parented to the hand bone. Tune each asset so every gun sits in the right hand,
barrel forward, roughly real-world size relative to the Paladin (pistol ≈ hand length, sniper ≈ 1.1 m).
Test: equip every gun one by one and take a screenshot of each; list them in the report.

## Task 3 — Aiming / scope view
Files: `Scripts/Player/PlayerGun.cs` (camera + scope part).
Problem: the scope is zoomed far too much in normal aim, the body fills the screen and the player cannot see ahead.
Do:
1. Normal aim (RMB, no scope): over-the-shoulder camera — move the camera right and closer, FOV −10 only. The character
   stays visible on the left third of the screen; the crosshair is centred.
2. Scoped guns: RMB first goes to shoulder aim; only `sniperScope` guns switch to the black round lens with `scopeFov`.
3. Optional first-person view toggle (V key): camera at the head bone, character head hidden, hands + gun visible.
Test: aim with pistol, rifle and sniper; the path ahead must stay visible in all three.

## Task 4 — Mouse sensitivity settings
Files: `Scripts/UI/TitleScreen.cs` (settings panel), the camera/look code in `PlayerGun.cs` / player camera.
Do: a Settings panel (title screen + pause menu) with sliders: Look sensitivity, Aim sensitivity multiplier,
Scope sensitivity multiplier, Invert Y toggle, Camera shake on/off. Save with `PlayerPrefs`. Apply instantly.
Test: change each slider, restart the game, values are kept and the camera speed really changes.

## Task 5 — Fire while moving / no "stand still to recover"
Files: `PlayerGun.cs`, `PlayerCombat.cs`.
Problem: after shooting/attacking the player must stand still before the next shot or move works.
Do: find the state/lock that blocks input after a shot (fire interval, recoil recovery or an animation lock) and let
movement and the next shot happen as soon as `fireInterval` passes, while walking or running.
Test: hold W and fire repeatedly — no pause, no freeze.

## Task 6 — Real death, then respawn
Files: `Scripts/Combat/Health.cs`, `Scripts/Player/PlayerStats.cs`, `Scripts/World/GameplayManager.cs`, `Scripts/Duel/DuelMatch.cs`.
Problem: death is instant and looks wrong.
Do (solo and LAN):
1. On death: disable input, play a death animation (Mixamo "Dying" or ragdoll on the Paladin rig), body falls and stays ~2 s,
   camera slowly pulls up and the screen fades to black (1 s).
2. Solo: respawn at the last campfire (fade in). LAN: respawn at the team's spawn after the round rule allows it.
3. Enemies: play a death fall too (no instant vanish), then sink/fade after 3 s. Loot/XP only once.
Test: die to an enemy, die in LAN; both show the fall, fade and respawn.

## Task 7 — Health as lives + XP (solo and LAN)
Files: `PlayerStats.cs`, `Scripts/UI/PlayerHUD.cs`, `Health.cs`.
Do: show health as **lives** (the existing diamonds = hearts, e.g. 5). Healing restores one life at a time and costs
essence (hold R). Add XP: kills give XP, an XP bar under the lives; level up shows a short rune text + sound.
In LAN, each player has lives per round and earns XP per kill shown on the scoreboard.
Test: take damage, heal, kill 3 enemies, see XP fill and a level-up.

## Task 8 — LAN lobby polish
Files: `Scripts/UI/LanLobbyUI.cs`, `Scripts/Duel/LanSession.cs`, `TitleScreen.cs`.
Do:
1. The big "LAN" word/button becomes a small icon button (network icon) on the title screen; clicking it opens the LAN panel.
2. Do NOT ask for a name every time. Default name = `Player 1`, `Player 2` … in join order. Show it in the lobby with
   "(You)" next to your own name and a small pencil button to rename. The solo story keeps its own name entry.
3. Room list: one card per room with the map thumbnail, host name, team sizes (White x/y · Black x/y), rounds to win,
   and a Join button. Inside the room: two columns (White team | Black team), each player row shows name + ready state.
Test: open two game instances on the same PC/LAN, host and join without typing an IP.

## Task 9 — One colour palette (no green)
Files: `Scripts/UI/UIStyle.cs` (all colours live here).
Do: replace every green accent. Palette: cold world = near-black blue `#0B0F14`, steel blue `#5B7FA6`, pale bone `#E8E2D6`;
warm accent = ember orange `#E8762B` for fire, damage, the selected item. Panels: dark, translucent, thin bone-white border.
Test: screenshot title, HUD, inventory, LAN lobby — no green anywhere.

## Task 10 — Feedback you can feel
Files: `UIEffects.cs`, `PlayerGun.cs`, `PlayerCombat.cs`, `EnemyBrain.cs`.
Do: when an enemy is hit → white flash on its material for 0.08 s + small particles + hit sound; hit marker on the crosshair.
When the player is hit → red vignette + short camera shake. Successful parry → slow-mo 0.15 s + bright spark.
Test: each event shows a visual + a sound, not only text.

---
When all tasks are done, update `Docs/TODO.md` (move finished items to "Done recently").
