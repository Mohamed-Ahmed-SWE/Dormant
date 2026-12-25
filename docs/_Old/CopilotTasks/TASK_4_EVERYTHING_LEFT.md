# TASK 4 - everything that is left (hand-off to Copilot, ~30 minutes of unattended work)

You are continuing a Unity game called **Dormant / Nightmare Seed** (3D third-person action Metroidvania based on the novel *Shadow Slave*).
Repo: `A:\Dormant`. Unity **6000.6.12f1**, URP, new Input System. Phase 01 is due **Monday 2026-12-07**.
Work through the tasks **in order**. Do as many as you can. After each task, write one line in `Docs/CopilotTasks/TASK_4_REPORT.md`
(DONE / PARTIAL / NOT DONE + what you changed + any error). If a task is blocked, write why and go to the next one. Do not stop to ask questions.

## Rules (the owner's standing instructions - do not break them)
- Work on branch `main`, in this folder. **Do NOT commit or push.** Leave everything uncommitted.
- Never click the menu **"Dormant > Build Week 1 Scenes"** (it would wipe hand-edited scenes).
- Do not edit or stage `ProjectSettings/Packages/*` or `.vscode/settings.json` (tool-generated).
- Never type passwords/credentials anywhere. Do not download anything from the internet.
- **Story / solo mode must keep working exactly as it does now.** New combat ideas (shield, sword-as-item) are for the 1v1 / LAN duel mode only.
- **Dodge/roll is parked on purpose** (`PlayerCombat.dodgeEnabled = false`). Only switch it on in Task 4 below, and only if it really works.
- Keep UI built from code like the existing UI (`UIFactory`, `UIStyle`). Match the style of neighbouring files. Keep changes small and compiling.
- Scripts live in `Assets/_Dormant/Scripts/...`, editor tools in `Assets/_Dormant/Editor/...`, data in `Assets/_Dormant/Data/...` (runtime-loaded assets go in a `Resources` folder so they ship in a build).

## How to check that your code compiles and works (the "dev bridge")
- Compile errors: Unity's log `%LOCALAPPDATA%\Unity\Editor\Editor.log` - search for `error CS`. Unity only recompiles while its window is **focused**; bring it to the front with:
  `Add-Type -Namespace W -Name U -MemberDefinition '[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);'; $p = Get-Process Unity | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1; [W.U]::SetForegroundWindow($p.MainWindowHandle)`
  (repeat it while waiting; an unfocused editor runs at ~1 fps and does not compile).
- Drive the editor without clicking: append one command per line to `Temp/ClaudeBridge/cmd.txt`, read answers in `Temp/ClaudeBridge/result.txt`
  (screenshots land next to it). Commands (see the header of `Assets/_Dormant/Editor/DevBridge/ClaudeBridge.cs`):
  `open <scenePath>`, `play`, `stop`, `wait <sec>`, `menu <Menu/Path>`, `tp x y z`, `input move x y`, `input sprint 0|1`, `input jump 0|1`, `input look x y`,
  `invoke Type.Method` (static, no args), `shot <name>`, `camshot <name> [x y z rx ry rz fov]`, `pshot <name> <right> <up> <forward> [fov]`, `state`, `enemies`, `log <text>`.
- The owner must not be playing in the same editor while you test. If a test result looks impossible, re-check focus first.

---------------------------------------------------------------------------------------------------

## Task 1 - Compile check of the pistol (5 min)
`Assets/_Dormant/Scripts/Player/PlayerGun.cs` was edited and never compiled: damage 14 + `RollDamage()` (strength/gear `PlayerCombat.DamageBonus`, crit via `CritChance`,
x1.25 when scoped), `fireInterval 0.32`, and a controls hint label (`GunHintCanvas`). Compile, fix any `error CS`.
Then sanity check: pistol hit = 14+bonus; sword combo = 10/10/20+bonus. Look at enemy `maxHealth` in `EnemyBrain` and the presets (default 30) -
a normal enemy should take about 2-3 pistol shots. Adjust `damage` if it is clearly off. (Owner complaint: the pistol was far weaker than the sword.)

## Task 2 - Link the levels and build the EXE (TOP PRIORITY of the owner)
Goal: a folder (and a zip) the owner can send to a friend; the whole game runs from it: Title -> Drowned Chapel -> Forgotten Shore.
1. Build Settings already lists `Assets/_Dormant/Scenes/Title.unity`, `DrownedChapel.unity`, `ForgottenShore.unity`. Verify (`ProjectSettings/EditorBuildSettings.asset`).
2. There is **no transition between the chapel and the shore**. `SceneManager.LoadScene` is only used in `TitleScreen.EnterGame` (loads `data.sceneName`, else `firstNightmareScene`)
   and in `GameplayManager` (back to title). Check that "Play" on the title opens the Drowned Chapel (set `firstNightmareScene` if needed).
   Add a small `SceneExit` MonoBehaviour (`Scripts/World/SceneExit.cs`): trigger volume, when the player enters it shows a short fade and loads `targetScene`
   (save the game first if `SaveSystem`/slot code exists - check what `TitleScreen`/`GameplayManager` use). Place one at the end of the Chapel leading to `ForgottenShore`,
   and one at the far end of the Shore showing an end card "To be continued - the Dark City" and a button back to the title.
   Do the placing with an editor tool like `Assets/_Dormant/Editor/GunCratePlacer.cs` (menu item + `PlaceInOpenScene(bool save)`), run it once on each open scene and save the scene.
   Do NOT use the Week-1 builder menu. Don't rebuild the scenes - only add the exit objects.
3. Write `Assets/_Dormant/Editor/BuildWindows.cs`, menu **"Dormant/Build Windows EXE"**: `BuildPipeline.BuildPlayer` with the enabled scenes of `EditorBuildSettings`,
   target `StandaloneWindows64`, output `<project>/Builds/Dormant/Dormant.exe`, log `[Dormant] Build result: <summary> errors=<n> size=<MB>` and any error messages.
   Add `Builds/` to `.gitignore`. Run it through the bridge: `menu Dormant/Build Windows EXE` (takes a few minutes; watch `Editor.log`; keep Unity focused).
4. Fix build errors. Usual causes: editor-only code in runtime scripts (wrap in `#if UNITY_EDITOR`), assets only referenced by name from code
   (`Resources.Load`, `Shader.Find` e.g. the `DormantWater` shader - add to Always Included Shaders or reference it from a material), missing `Resources` folders.
5. Run the built `Dormant.exe` once (`Start-Process`), wait ~20 s, read `%USERPROFILE%\AppData\LocalLow\<Company>\<Product>\Player.log` for exceptions, fix, rebuild if needed.
6. Zip it: `Compress-Archive -Path Builds\Dormant\* -DestinationPath Builds\Dormant_Windows.zip -Force`. Report the path and size in the report.
7. Add to the report, honestly: **LAN / duel mode is not in this build** (Task 8 is not built), so the EXE only has the solo story levels.

## Task 3 - Phase 01 documents (due Monday)
Execute `Docs/CopilotTasks/TASK_3_PHASE1_DOCS.md` if it was not done yet (world bible, level flow, storyboard, credits). Use `Docs/CHAPTER_PLAN_AND_ART_REFERENCE.md`
(the owner's story summary: Black Mountain, Academy, Forgotten Shore, Dark City, Crimson Spire, Chained Isles, Nightmare Desert, Antarctica, Godgrave;
creature and loot tiers; what each concept image implies).

## Task 4 - Wire the Mixamo animations (`PlayerMoveset`)
14 Humanoid clips are already imported on the Paladin avatar in `Assets/_Dormant/Animation/Mixamo/` (importer: `Editor/MixamoImportSettings.cs`; menu "Dormant/Reimport Mixamo Animations"
logs every clip): Standing Dodge Forward (1.0 s), Body Block (loop), Double Dagger Stab, Hip Hop Dancing (6.3 s loop), Slow Jog Backwards, Reloading (3.3 s),
Standing 2H Magic Attack 01, Standing Idle 03, Firing Rifle (0.27 s), Hurricane Kick (1.8 s), Run Backwards, Strafing, Throw Grenade, Headbutt (2.1 s).
Plan:
- A ScriptableObject `MovesetClips` in `Assets/_Dormant/Data/Resources/` holding references to all clips (create it with an editor menu "Dormant/Build Moveset Asset"),
  so the clips are included in the EXE.
- A component `PlayerMoveset` on the player, auto-attached the same way `PlayerGun` is (`RuntimeInitializeOnLoadMethod`, see PlayerGun.cs).
- Play a clip over the Animator with `UnityEngine.Animations`/`Playables`: `AnimationPlayableUtilities.PlayClip(animator, clip, out PlayableGraph graph)`;
  `graph.Destroy()` when the clip ends (the normal controller resumes). While a move plays: `ThirdPersonController.ControlLocked = true`
  (`Assets/SourceFiles/Scripts/ThirdPersonController.cs`), unlock afterwards.
- Keys (taken already: Shift, Ctrl, R, 1-4, Tab, I, C, E, Esc, Enter): **G** dance (Hip Hop Dancing, loops, any move/jump key or G again stops), **H** headbutt, **K** hurricane kick (short cooldown).
  Emote/kick may not be used while the gun is drawn, in menus, or mid-combo.
- **Reload**: when `PlayerGun` reloads (`reloadSeconds` = 1.4 s) play the Reloading clip sped up (`graph.GetRootPlayable(0).SetSpeed(3.3f/1.4f)`).
- **Dodge**: read the dodge code in `PlayerCombat` (around lines 200-260; it reads `leftShiftKey`). Play Standing Dodge Forward (1 s), move the body ~4 m forward over that second with the
  `CharacterController`, i-frames through `Health` (`SetInvulnerable`). Only if it works in a bridge test, set `dodgeEnabled = true` and change the controls page text that says "Coming soon".
  If it does not work, leave it parked and write that in the report.
- Optional if time remains: gun-drawn locomotion with Strafing / Run Backwards.

## Task 5 - Shield + sword-as-item (owner's newest idea) - **1v1 / LAN duel mode only**
Owner's words, summarised: in story mode there is no shield and the story stays as it is. In the 1-to-1 duel mode:
1. **Hold right mouse button = raise a shield**: the shield covers the face/front of the body, the sword stays at the side. While held, front hits are blocked.
2. **The shield has durability**: after a number of blocked hits (default 6, a heavy hit counts 2) it **breaks** - it shatters into splinters/shards or vanishes, and cannot be raised
   again until the next round / respawn. Show shield durability on the HUD.
3. **The sword is an item, not a hard-wired default**: it is an inventory item that the player has from the very first moment ("like the palm of your hand"). In duel mode every player starts with
   the sword item + shield item (and picks a gun / knife / fists in the loadout).
Implementation notes:
- New `PlayerShield` component (`Scripts/Player/PlayerShield.cs`), built from primitives like the pistol/crate, attached to the left forearm; optional Body Block clip as arm pose.
- Blocking needs a damage hook: look at `Health.TakeDamage(int, GameObject)`; add a small optional `DamageFilter` delegate to `Health` (default null = no change) so the shield can reduce/zero damage from the front arc (~120 deg).
- RMB is also the pistol scope: scope when the pistol is drawn, shield when the sword/melee is out. No conflict with story mode: the shield component stays disabled unless the duel mode (or a dev hook) enables it.
- Add an `ashen_sword` item (and `shield` item) the same way `ashen_pistol` was added in `Assets/_Dormant/Editor/InventoryContentBuilder.cs`; add a `DuelLoadout` helper that grants them. **Story mode keeps the current sword behaviour.**
- Add dev hooks (`PlayerShield.DevEnable()`) and test through the bridge. Write the design into `Docs/LAN_DUEL_DESIGN.md` (new section "Shield and sword-as-item").

## Task 6 - Inventory redesign (grid, per the owner's reference image)
Replace the list inventory `Assets/_Dormant/Scripts/UI/InventoryUI.cs` (open with **I**, close with Esc) by a grid inventory:
top tab bar (Inventory / Character / Skills / Quests / Map / Settings - only Inventory needs to work), left column with portrait + HP and MP bars and paper-doll equipment slots,
centre **item grid** with category tabs (All / Weapons / Armor / Consumables / Tools / Quest Items), right detail panel (big icon, name, stats, requirement, buttons **Equip / Drop / Inspect**),
hotbar along the bottom (reuse `HotbarUI`), a hint bar at the bottom. Keep the existing item data (`MemoryDefinition`, `ItemDatabase`, `PlayerInventory`) and the icons from `UIStyle` (the pistol icon must stay).
Read `ItemTypes.cs` and `PlayerInventory.cs` first. Build with `UIFactory`, dark panels with rounded frames like the other UI. Verify with a bridge `shot`.

## Task 7 - Many guns (data-driven) + knife
Make `PlayerGun` data-driven: one `GunDefinition` ScriptableObject per gun (name, body parts/shape, colour family, damage, magazine size, fire rate, reload time, scope zoom, sound pitch, shot sound variant).
First batch: Ashen Pistol (existing, keep behaviour), revolver, machine pistol, shotgun, scoped rifle, sniper (long scope), plus a **knife** (melee item).
Colour families: ash grey, rust red, bone white, ember orange, deep blue. In story mode guns are **found hidden in the world** (like `GunCrate`/`GunCratePlacer`: crate or beside a rock) - hide a few more on the shore
and in the chapel, never in the starting kit. In duel mode they are picked in the loadout.

## Task 8 - LAN duel mode (follow `Docs/LAN_DUEL_DESIGN.md`) - do only after Tasks 1-5
Owner requirements: **White team vs Black team**, any team sizes **including uneven** (2v1, 5v1, 3v2), each player picks a side; the **host chooses the number of rounds** (we only set limits);
host picks the **map from boxes with thumbnail pictures**; **joining must be easy - no typing an IP** (host presses Host; others see the room in a list and press Join); every player picks a weapon
(pistol / knife / fists-boxing / sword+shield) and the sides hunt each other; optional big gem in the middle; shooter style. Build order: (a) local arena scene + round counter UI + reset between rounds,
(b) lobby UI (team, rounds, map boxes), (c) light UDP networking (LAN broadcast of rooms, 20 Hz state packets, shots as events, remote player = puppet Paladin tinted black/white).
Add a "Duel" entry to the title screen. Whatever you do not finish, leave documented in `Docs/LAN_DUEL_DESIGN.md`.

## Task 9 - Art / story quick wins (from the owner's concept images, `Docs/CHAPTER_PLAN_AND_ART_REFERENCE.md`)
Branching dark-red coral instead of straight red boxes in the labyrinth, a redder horizon band and a **Crimson Spire** silhouette on the shore sky,
a Carapace Scavenger (crab-like, orange-brown shell) as the first real enemy model (`CreatureVisuals.cs` is primitive placeholders).

## Task 10 - Cleanup
Remove the `_Debug` view from `Assets/_Dormant/Shaders/DormantWater.shader`; delete the unused `PlayerDodgeFeel.cs` once Task 4 dodge works (if dodge stays parked, keep the file).
Update `Docs/TODO.md` (move finished items to "Done recently"; keep the parked dodge note if it is still parked).

## When you are done (or out of time)
Write `Docs/CopilotTasks/TASK_4_REPORT.md`: per task DONE / PARTIAL / NOT DONE, files changed, the EXE path + size, compile state, known problems. Do not commit.
