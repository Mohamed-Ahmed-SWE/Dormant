# TASK 6 — Finish the Phase 1 / Arena checklist (Copilot)

Project: `C:\Users\Mohamed\Desktop\Game Programming\Project\Dormant` (Unity 6000.6.12f1, URP, C#).
Scripts live in `Assets/_Dormant/Scripts/...` (NOT in a root `Scripts/` folder).

## Rules (read first)
1. **Keep Unity open** and use the Unity MCP (Refresh Unity → Read Console → Play) for every task. No task is DONE without a Play-mode check in `Assets/_Dormant/Scenes/TeamArena.unity` (or the scene named in the task).
2. After every task: **0 red errors in the Console**. Fix your own errors before moving on.
3. Work **one task at a time, in order**. After each one, append one line to `Docs/CopilotTasks/TASK_6_REPORT.md`:
   `Task N — DONE | PARTIAL | BLOCKED: what changed, files touched, how you tested it in Play mode.`
4. Never reset, rewrite or reformat a whole file. Make small, focused edits. Do not touch the `ProjectSettings` or `Packages` folders.
5. Palette for anything visual (**no green anywhere**): background `#0B0F14`, cold blue `#5B7FA6`, bone text `#E8E2D6`, ember accent `#E8762B`. Fonts: use what UIStyle/UIFactory already use.

---

## Task 0 — Verify Claude's fixes (Play mode, TeamArena)
Claude just changed these files. Test them and only fix them if they are broken:
- `PlayerCombat.cs` — stamina (the bar) must recover while walking and fighting, and must not wait for the player to stand still. Sprinting drains it slowly.
- `ArenaCrate.cs` + `PlayerInventory.cs` (`FreeHotbarSlotOrCurrent`) — 2nd/3rd gun from a crate goes to the **next free hotbar slot**, not over slot 1.
- `PlayerInventory.DropMemory` + `ItemPickup.WaitForPlayerToLeave` — dropping from the inventory puts an orange cube **on the floor**; it is not picked up again until the player walks off it and back on.
- `PlayerMoveset.cs` — reload plays on the **upper body only** (AvatarMask on a layer mixer); legs keep walking.
- `PlayerGun.cs` `ApplyScope` — with a gun drawn the camera goes **over the right shoulder**, so the crosshair is not on the player's body.
- `PlayerGun.SpawnImpact` — no more "Setting the duration while system is still playing" errors.

## Task 1 — HUD: nothing overlaps (`UI/PlayerHUD.cs`, `UI/HotbarUI.cs`, `UI/StatusRunesUI.cs`)
At 1920×1080 and 1280×720:
- Top-left: name + health/lives + stamina, stacked with ≥8px spacing.
- Top-centre: team score only.
- Top-right: kill feed.
- Bottom-centre: hotbar (4 slots, numbers 1-4, selected slot ember outline).
- Bottom-right: ammo `12 / 60` + XP/level.
- Centre: crosshair only.
Anchors and pivots must use these corners (no hard-coded screen pixels). Take a screenshot at both resolutions to confirm nothing overlaps.

## Task 2 — Lives + XP (solo and LAN)
- Each player has **3 lives** per match (in `DuelMatch.cs`/`TeamArenaController.cs`, wherever the respawn is handled). Health 0 → lose a life → respawn. 0 lives → spectate until the round ends.
- **XP**: +100 kill, +25 assist (damage within 5s), +10 crate opened. Level every 500 XP. Show it on the HUD (Task 1 position) with a small "+100" popup.
- In LAN, sync lives and XP the same way score is already synced (look at `LanMatch`/`LanNet` messages). Keep the existing message format and only add fields at the end.

## Task 3 — Death → fall → fade → respawn
- On death: disable control and play a ragdoll-ish fall (rotate the body 90° over 0.4s with a slight bounce if there is no death clip). Wait 1.2s, fade the screen to black over 0.4s, teleport to a spawn point away from the enemies, fade in, and give 1.5s of invulnerability (`Health.SetInvulnerable`). Same for bots (`TeamActor.cs`) without the screen fade.

## Task 4 — Fire while moving
- The player must be able to fire while walking and running. No forced stop and no waiting to recover. Moving only increases spread (bloom): walking ×1.4, sprinting ×2. Sprinting while firing drops to a run (no sprint while the trigger is held).

## Task 5 — Guns: size, grip, scope (`Player/GunDefinition.cs` + `Resources/Guns/*.asset`)
- Add `viewScale` (default 1), `gripOffset`, `gripEuler` to GunDefinition and apply them when the gun model is attached to the hand.
- Tune the sniper so it looks like the rifle in size (it is too big now), and make sure every gun sits in the right hand.
- Scope: normal guns zoom FOV to **≈45** (not stronger). Sniper to ≈20. The hands/gun stay visible for non-sniper aim.
- Optional (only if everything else is done): **V** toggles first-person while a gun is drawn.

## Task 6 — Settings: sensitivity + theme (`UI/InventoryUI.cs` settings tab or a new `UI/SettingsUI.cs`)
- Sliders: Look sensitivity (0.1–3), Aim sensitivity, Scope sensitivity, toggle Invert Y. Save them to PlayerPrefs (`sens_look`, `sens_aim`, `sens_scope`, `invert_y`) and apply them live.
- Theme dropdown: **Cold Blue** (default) / **Ember**. Store it in PlayerPrefs `ui_theme`. UIStyle reads it and recolours accents. No green.
- Reachable from Esc pause menu and from the Title screen.

## Task 7 — Hit feedback
- When the player hits: a small hit-marker X at the crosshair (white, red on a kill) and a short tick sound.
- When the player gets hit: the screen edge flashes ember for 0.2s, a small camera shake, and a direction arrow showing where the shot came from.

## Task 8 — LAN lobby polish (`UI/LanLobbyUI.cs`)
- On the Title screen, replace the big "LAN" text with a **small round icon button** (network glyph) in a corner with the tooltip "LAN".
- Room screen: a panel with a title "ROOM", a list of players as rows (`Player 1   (You)`, ember for the host), Ready ✓, a Start button (host only) and Leave. Default names are already `Player 1`, `Player 2`… (do not change `LanSession.Numbered`).

## Task 9 — Title screen, Hollow Knight style (`UI/TitleScreen.cs`, scene `Title.unity`)
- Dark background (`#0B0F14`) with slow floating dust (reuse `World/Ambient/FloatingDust.cs`), the logo "DORMANT" glowing softly in the centre, and a quiet vertical menu under it: Continue / New Game / Arena / Settings / Quit (+ the small LAN icon from Task 8).
- Menu items: bone text, and on hover a small ember ornament on both sides (no big boxes).
- Music: a looping ambient track through `SceneAudioDirector` if a clip exists in `Assets/Audio`; otherwise leave a clearly named empty slot and say so in the report.

## Task 10 — Story mode, first location (only after 0-9)
- After the name entry: a **manhwa-style intro** of 5–6 still panels (`Image` + fade + one line of text each, skippable with Space). Use placeholders if there is no art: dark panels with a coloured silhouette.
- `DrownedChapel`: the first 5 minutes teach the goal **without instruction text**: light leads the player to the first item, a closed gate shows the goal, and the first enemy is placed so it can be seen before it attacks.

## Task 11 — Project cleanup and organisation (LAST, only after Tasks 0-10)
The course asks for a clean project: materials, scenes, scripts and so on each in their own folder.
**Move assets only from inside Unity** (MCP / `AssetDatabase.MoveAsset`) so the `.meta` files and GUIDs move with them and no reference breaks. Never move them in File Explorer.

Target layout under `Assets/_Dormant/`:
```
Animations/   (clips, controllers, AvatarMasks)
Audio/        (Music/, SFX/)
Materials/    (Environment/, Characters/, Weapons/, VFX/, UI/)
Models/       (Characters/, Weapons/, Environment/)
Prefabs/      (Player/, Enemies/, Weapons/, Pickups/, UI/, World/)
Resources/    (DO NOT rename anything inside: code loads "Guns/<id>", "MovesetClips" etc. by path)
Scenes/       (Title, DrownedChapel, ForgottenShore, TeamArena, TeamArena2)
Scripts/      (keep the current sub-folders: Audio, Combat, Core, Duel, Enemies, Items, Player, UI, World, Editor)
Settings/     (URP assets, Input Actions, Volume profiles)
Textures/  Fonts/  VFX/
```
Rules:
1. **Do not delete anything.** Anything unused (e.g. `Assets/SourceFiles` template content: TimmyRobot, Moon, Candy/Circuit/Grid textures, GetStarted_Scene, unused demo materials) goes into `Assets/_Unused/`. Before moving each item, search for references (`AssetDatabase.GetDependencies` over all scenes and prefabs). **If something is still used** (e.g. TimmyRobot by PaladinPlayerSwap), leave it and write it in the report.
2. Do not touch `Packages/`, `ProjectSettings/`, or third-party folders that code or packages expect at a fixed path (Starter Assets, TextMesh Pro, Plugins).
3. Move loose root folders (`Assets/Materials`, `Assets/Prefabs`, `Assets/Audio`, `Assets/VFX`, `Assets/UI`, `Assets/Skyboxes`, `Assets/Scenes`) into the matching `_Dormant` sub-folder if they are ours. Leave empty folders removed.
4. Docs: keep `Docs/` outside `Assets` with only the useful files (STORYBOARD_PHASE1, WORLD_BIBLE, LEVEL_FLOW, LAN_DUEL_DESIGN, TODO, CopilotTasks/*). Move outdated or duplicate docs into `Docs/_Old/`.
5. **No secrets in the project:** if any file contains a password, token or key (e.g. a GitHub password text file), do NOT open or copy it. Write its path in the report so the owner can delete it.
6. After moving: Refresh, **0 red errors**, then open every scene in Build Settings and press Play in each one for 10 seconds. No missing scripts, no pink materials. Check that `File > Build Settings` still lists all 5 scenes.
7. In the report, list: what moved where, what went to `_Unused`, and anything left in place and why.

## Final
Write a summary at the end of `TASK_6_REPORT.md`: a table of tasks with DONE / PARTIAL / BLOCKED and anything the team must do by hand (screenshots, audio clips, art).
