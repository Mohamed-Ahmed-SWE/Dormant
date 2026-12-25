# BUILD PROMPT — Dormant, First Nightmare: "The Black Mountain"

> Paste this whole file to Claude. It is the full brief for turning the First Nightmare (scene `WinterMountain`, "The Snowy Mountains") from "follow the light, kill creatures, kill the guardian" into a **story chapter** that adapts the novel's First Nightmare (Shadow Slave, chapters 2–15) into playable quests, side quests and choices that change the Spell's final rating.
>
> **Hard deadline: 7 days to the uni hand-in.** Build the MUST list first, in the order of the day plan (§11). Everything marked STRETCH is only started when every MUST item works in Play mode.

---

## 0. How to work on this

- You (Claude) build everything in Unity through MCP (`execute_code`, scripts, assets) and in Blender through MCP when a model is needed. The user (Lizard) runs git and pushes; there is no shell on his PC.
- The **map belongs to a teammate**. Do not reshape terrain or move his objects in `WinterMountain.unity`. Spawn story actors, props, triggers and markers **at runtime from code** (same pattern as `PaleWardenSpawns.cs` / `FragmentGroup.cs`), with all positions in one data table so they are easy to move. If the map is missing something the story needs, write it into `Docs/FirstNightmare_MapRequests.md` for the teammate (see §10) and use a temporary grey-box stand-in spawned from code.
- Keep every novel name in **one swappable table** (`StoryNames.cs`, §9.1). No other file may hard-code "Auro", "Mountain King", "Bloodbane", etc.
- **Never copy the novel's text.** All dialogue, Spell messages and descriptions are written fresh, in our own words. Events and names are adapted; sentences are not.
- Test each act in Play mode before moving on. Use `Captures/` (git-ignored) for screenshots, never `Assets/Screenshots`.
- After each day, give Lizard a short report: what works, what to push, what is next. Ask him before anything irreversible or before replacing a teammate's system.

---

## 1. What already exists (read these first)

| System | File | What it does now | What changes |
|---|---|---|---|
| Story objectives | `Scripts/World/ObjectiveTracker.cs` | `ChapterOne()` = 5 steps: find out where you are → follow the light → kill creatures → kill the Guardian → gate | **Replaced for WinterMountain** by the new `StoryDirector` (§9.2). Keep ChapterTwo/Three untouched. |
| Nightmare record | `Scripts/World/NightmareTracker.cs`, `Core/SaveData.cs` (`NightmareRecord`) | Tracks deaths, time, damage, kills, relics, boss fight; calls the appraisal when the boss dies | Extend the record with Fate points, deeds and the kill list (§6, §9.4). |
| Appraisal | `Core/AspectCatalog.cs` (`NightmareAppraisal`), `UI/AppraisalScreen.cs` | Weighted categories → % → grade D..S → Aspect (D/C Titan, B Glacier, A/S Shade, S + True Name) | Add the **Fate** category (biggest weight), a rating word, the Spell's remark and the kill list (§7). |
| Boss trigger | `Scripts/World/BossEncounter.cs` | WinterMountain: "THE FROST GUARDIAN" (Carapace Scavenger ×2 HP) at `SnowyMountainsBossSpot (0,1,-62)` next to the camp | Chapter one's boss becomes **the Mountain King at the Shadow Temple** (§5 Act 7). Do not break Chapter 2/3 bosses. |
| Intro panels | `UI/MangaIntro.cs` | 6 caption panels after naming the save | Add the vision panel(s) of Act 0. |
| Guide light | `World/GuideWisp.cs` | A cold light that leads the player | Not used during the march (the chain leads); can return on the climb as the "Mark of Divinity" pull toward the temple. |
| Enemies | `Enemies/CreatureVisuals.cs`, `EnemyBrain.cs`, `EnemyPresets.cs`, `PaleWardenBrain.cs`, `FragmentBrain.cs`, `World/FragmentGroup.cs`, `World/PaleWardenSpawns.cs` | Pale Warden mob, Fragment packs (2 default packs near the camp), Bell Hound / Acolyte / Scavenger | Fragments and Pale Warden move **off the main route into optional side areas** (§8). Add Larva + Mountain King. |
| Player | `Player/PlayerCombat.cs`, `PlayerInventory.cs`, `PlayerStats.cs`, `SwordRig.cs` | Sword combo, roll (0.9 s i-frames), 5 health diamonds, stamina, essence, Memories, Starter Blade pickup | Add **Chained** and **Unarmed/Chain-fist** states (§9.5). Starter Blade is not placed in WinterMountain; the first weapon is the veteran's broken sword. |
| Campfires | `World/Campfire.cs` | Rest + level up | Bonfires on the platform, in the alcove, and NOT in the cave (Hero forbids fire). |
| HUD text | `UI/RuneText.cs`, `PlayerHUD.ShowRune / ShowAreaTitle` | Rune-style messages | Spell messages use these (§9.6). |

**Map today (`WinterMountain`, terrain 480 × 520, origin (-240,-4,-200)):**

| Zone (AreaTitles) | Where | Story use |
|---|---|---|
| The Caravan Camp — `Camp_Caravan` | (0, 0, -88), campfire + 6 covered wagons + tents | **The stone platform** where the caravan dies (Acts 1 end – 3) |
| The Mountain Road — `MountainRoad` | torches from (5,2,-44) climbing NE | The road past the camp; blocked by the **rockfall** in Act 4 |
| `Camp_West` (-64,1,-60), `Camp_East` (60,1,-104) | small abandoned camps | Side areas (§8) |
| The Summit Cave — `SummitCave` | (21, 85, 127) | **The hidden cave / crevice** of Act 6 |
| The Shadow Peak | (25, 85, 131) | Climb end / view of the temple |
| `TempleRoad` (WayStones) | (68,6,260) → … → (153,52,197) | **The old pilgrim path** (Acts 4–7) |
| The Shadow Temple | (130, 53, 235), `ShadowMountain` obsidian spires around it | **The ruined black temple + altar** (Act 7, boss) |
| `PlayerSpawn` | (2, 0.2, -94) — inside the camp | Moves: the story starts **down the road**, below the camp (§10) |

Coordinates are from the scene on 17 Dec 2026; re-read them in the editor before relying on them.

---

## 2. Decisions already made (do not re-ask)

1. **Names:** novel names, all in one swappable table. The player is **Nael** (original character, takes Sunny's place as the nameless temple slave). Sunny never appears.
2. **Final boss:** **the Mountain King**, stalking the player the whole chapter, final fight at the Shadow Temple.
3. **Rating:** the Spell rewards **how far you bend fate** — cruel *or* kind. The fated history is "the whole caravan dies on the platform, the young Awakened soldier walks away". Every deed that changes that story earns Fate.
4. **Length:** **30–45 minutes** for a first playthrough of the main route (side areas extra).
5. **The chained march** is a **playable cinematic** and must be the standout sequence of the chapter (§5 Act 1).
6. **Start kit:** chained and **unarmed**. First kill is with the chain. First weapon = the dying veteran's broken sword.
7. **Fragments / Pale Warden:** optional side areas off the main road, guarding relics and side quests.
8. **Damage rule:** no single hit from anything in this chapter deals more than **2** (the player has 5 diamonds).

---

## 3. Source: the novel's First Nightmare, beat by beat (paraphrased reference, ch. 2–15)

Use this as the adaptation source. Chapter numbers are for checking, not for quoting.

| Ch. | What happens | Game use |
|---|---|---|
| 2 | A vision: time runs backwards over a lonely moonlit mountain; human bones on an ancient road turn back into a slave caravan climbing in the clamour of chains. He wakes shackled in the line, feet bleeding, freezing. The Spell names his Aspect **Temple Slave** (a born slave of the last temple of the Shadow God, which the Empire's soldiers destroyed). A broad-shouldered slave mocks him; a veteran soldier whips him for stumbling. | Act 0 vision + Act 1 start |
| 3 | The road climbs, paved then broken, a sheer drop on the left. Slaves who collapse are unchained and **thrown into the chasm**. Red **Bloodbane** berries grow from the snow where blood was spilled; a shifty slave crawls for them and a scholarly slave warns him: a few berries can kill a man. Attributes: **[Fated]** (improbable things gather around him), **[Mark of Divinity]** (a trace of the divine; opens certain sacred places), **[Child of Shadows]** (shadows accept him; he sees in the dark). Camp in a widened clearing against a rock wall; the heavy supply wagon (water, food) is pushed forward as a windbreak; a bonfire; the weak are pushed to the cold edge of the circle; rations are a few sips of icy water and mouldy bread. He recognises the place from the vision. Thunder above. | Act 1 core |
| 4 | Rocks and ice rain down; the **Mountain King** lands between caravan and cliff: ~4 m, stumpy legs, gaunt hunched torso, **two long clawed arms and two shorter human-like arms**, ragged yellow-grey fur, **five milky eyes**, a fanged maw, worm-like things crawling under its skin. A Tyrant — far stronger than anything a First Nightmare should hold. He uses the broad-shouldered slave as a shield; the corpse, still chained to him, **transforms into a Larva** (bone spikes, claws, split fanged face). He pins its arms with the chain, the two other slaves pull the chain taut, and he **strangles it**. Spell: slain a dormant beast, Mountain King's Larva. | Act 2 |
| 5 | More corpses rise as larvae. The **young soldier** ("Hero", later named by the Spell as Auro of the Nine) kills one in a single stroke, holds three, and **throws him a small iron key**. He unlocks himself and frees the shifty slave ("Shifty") and the scholar ("Scholar"). Shifty wants to run; Scholar says the fire is their only chance until sunrise. He decides to fight the tyrant. | Act 2 |
| 6–7 | **The wagon gambit.** The supply wagon stands sideways at the platform's upper end, back to the drop, held by two wooden **wedges**. Hero hurls a burning log and duels the King to hold its attention. He follows the wagon's chain to its torn end, relocks a dead slave's shackles round the chain to make a **noose**, orders Shifty and Scholar to knock out the wedges and push on "Now!", and casts the loop. It misses the ankle — the King flinches into it and it closes **round its neck**. The wagon is too slow; he pushes too; Hero slams into the King's leg; the King grabs the chain; the wagon tips over the edge and drags the King into the dark. Carnage: only three slaves and Hero live. Hero wants to go back down at sunrise; he answers that they can't, because the tyrant is still alive. | Act 2 climax |
| 8 | No Spell message for the King, so it lives. Hero hands out tasks: he butchers the dead oxen, Scholar gathers firewood, Shifty finds warm clothes (and pulls rings off the dead), and **he collects the water flagons from the dead soldiers** (the main water went over with the wagon). He finds the dying **veteran who whipped him**, picks up the man's broken sword and cuts his throat. Spell: slain a dormant human; a Memory — the **Silver Bell** (a small keepsake of a lost home; its ring carries for miles). He takes the veteran's fur cloak and boots — warm for the first time. A sleepless night by the fire. | Act 3 |
| 9 | Dawn. A fresh **rockfall** has destroyed the road to the pass. Shifty calls him cursed and wants him left behind; Hero says nobody is left behind. Scholar remembers an **old pilgrim path** to the peak — the Empire's road was built over parts of it. They climb a steep, icy slope; he drops his heavy sword to keep up. (Lore: the First Nightmare's boon lets you sense Soul Cores; beasts have one, the King has **five**; Sleepers enter the Dream Realm after; Aspects rank Dormant → … → Divine; a True Name is the highest honour.) | Act 4 |
| 10 | Night in a hidden **alcove** behind a ledge. Shifty is feverish and drinks his whole flagon. On his watch, he sees the King on the platform **eating the dead**; he knocks a stone loose, the King looks straight at him — and turns away. **It is blind.** Next day Shifty slips on ice and dies on the rocks below. | Act 4 |
| 11 | Scholar quietly takes Shifty's supplies. The old path: narrow, cut into black rock, winding up like a sleeping dragon's tail. **Shifty's body has vanished** — the King is following. Scholar: if it follows the smell of blood, use bait — and proposes bleeding **the boy** and leaving him on the path. | Act 5 |
| 12 | Hero asks why not Scholar, who is closer to death. Hero reveals he knows Scholar is a **disgraced noble** and knows his crimes ("Your Grace"); he **breaks both of Scholar's legs** and drags him off as bait; screams. They shelter in a narrow **crevice cave**; Hero forbids a fire and says the boy feels like a shadow. | Act 5–6 |
| 13 | Hero admits he meant to kill him in his sleep — mercy, he says, better than the King's maw; his life is sworn to a duty and is not his to spend. Hero collapses vomiting blood: **he poisoned every flagon but his own with Bloodbane** while collecting them. Hero's long-Awakened Soul Core fights the poison. Hero wounds him; he runs to the path under the moon; Hero corners him, sword drawn — and he **rings the Silver Bell**. (The bell vanishes.) He holds his breath. | Act 6 |
| 14 | The blind King, drawn by the bell, seizes Hero from behind and drags him away. He climbs to the peak: a snow plateau, a **ruined black-marble temple**, columns, broken gates, moonlight through a fallen roof, **bones of men and monsters on the steps** — killed by **invisible guardians** that let him pass because of his divine mark. Inside, one clean thing: a black marble **altar**. He lies on it to die; the King comes in; his blood falls on the altar and is drunk by the stone. The Spell: the gods are dead, but the Shadow God stirs and sends a blessing — the shadows of the hall come alive and **tear the King apart**. | Act 7 |
| 15 | The appraisal in a void of stars: the Memory **Puppeteer's Shroud** (from the King); a summary of his deeds; the kill list (a larva, three dormant humans, an Awakened human — Auro of the Nine, an Awakened tyrant — the Mountain King); the Shadow God's blessing; the rating **glorious** with a jab at his treachery; a **True Name**; his Aspect evolves from Temple Slave to a **Divine** Aspect. (Later the novel suggests the rating measures how far the challenger changed the flow of fate — our rating rule.) | Act 8 |

**What we change on purpose:** Nael can choose *differently* at every key beat. The novel's path is one route (very high Fate, treacherous). A merciful route must be able to reach the same top rating by changing fate in other ways (§6).

---

## 4. The chapter in one page

**Pitch:** You wake chained in a slave caravan on a black mountain. You know — from a vision — that everyone here dies tonight. The mountain, the soldiers, your fellow slaves and a blind tyrant all want you dead. Every choice you make bends fate a little further. At the top, a dead god's temple waits. The Spell is watching.

**Structure (target minutes for a first run of the main route):**

| Act | Name | Where | Minutes | Core play |
|---|---|---|---|---|
| 0 | The Vision | Manga panels | 1 | Bones on the road run backwards into a caravan |
| 1 | The Chained March | Road below the camp → camp | 7–9 | Playable cinematic march, talk, steal berries unseen, rations, camp |
| 2 | The Fall of the Caravan | Camp (stone platform) | 6–8 | King lands, larva chain-strangle, key, free slaves, **Wagon Gambit** |
| 3 | The Night of Flagons | Camp | 4–6 | Scavenging tasks, **poison the flagons?**, **the veteran**, Silver Bell, cloak |
| 4 | The Climb | Rockfall → slope → alcove → old path | 6–8 | Climb, cold, night watch: **the King is blind**, Shifty's fate |
| 5 | The Smell of Blood | Old path | 3–5 | Scholar's bait plan — your choice decides who bleeds |
| 6 | Moment of Truth | Summit Cave | 3–5 | Hero's confession; poison / bell / duel / bargain |
| 7 | The Black Temple | Pilgrim path → Shadow Temple | 6–8 | Sound-stealth chase, invisible guardians, **Mountain King boss**, the altar |
| 8 | Appraisal | Void of stars | 1–2 | Deeds, kill list, rating word, remark, Aspect, True Name, Memory |

Total ≈ 37–52 min with dialogue; the MUST version should land at 30–45.

---

## 5. Acts in detail (beats → gameplay → choices → Fate)

Notation: **[MUST]** / **[STRETCH]**. Fate points are listed in §6; here they are flagged as ⟨Fate: deed-id⟩.

### Act 0 — The Vision [MUST]
- After naming the save, `MangaIntro` plays its panels, then **two new panels**: (1) a moonlit peak and bones half-buried on an old road; (2) the bones "unwinding" into a line of chained figures climbing backwards. Caption ideas (write final text fresh): *"A road no one remembers. Bones the snow never finished hiding."* / *"Then time ran backwards — and you were in the line."*
- Fade into Act 1 mid-step. No menu, no tutorial wall.

### Act 1 — The Chained March [MUST — the showcase]
**Goal:** the most memorable 8 minutes of the game. The player is never "in a cutscene"; the camera stays third-person, the chain does the leading, the world does the talking.

Setup
- Night falling, wind, snow. ~16 slaves in one line, wrists shackled, a single long chain running through every pair of cuffs, sagging and clinking between them. Nael is near the back, between **the broad-shouldered slave** (ahead) and **Shifty** (behind); **Scholar** is behind Shifty. ~6 soldiers on foot, 2 riders, the **veteran** with the whip, **Hero** riding up and down the line. The heavy **supply wagon** (oxen) leads; the main chain is fixed to its rear.
- Nael's model: thin, barefoot, rags, cuffs. The Paladin armour is **not** worn in this chapter (swap the outfit or use a separate slave model; see §9.10).

How it plays (chain-march controller, §9.5)
- The line moves along a spline at a set pace. Nael can **drift left/right within the chain's slack** (≈1.2 m), **slow down** (chain pulls taut, wrists hurt, the man behind curses) or **hurry** (bump into the slave ahead). He cannot leave the line or attack.
- **Stamina = cold.** Stamina drains slowly while marching; falling to zero = **stumble** (scripted fall, chain yanks the neighbours). The first stumble is forced: the veteran rides back and **whips** Nael (1 damage, can't kill; screen flash; the slaves laugh or look away).
- **Look / Talk:** hold the camera on a nearby person and press E to talk without breaking step. 2–3 short exchanges each, written fresh, revealing character (Broad-Shoulders: bitter about the Empire, thinks the boy will die tonight; Shifty: whines about food, eyes everyone's boots; Scholar: gentle, educated, oddly calm — knows plants and the mountain's history; Hero: will not answer a slave, but looks up at the peak, troubled).
- **The runes:** about one minute in, the Spell speaks for the first time (rune text): *Aspirant — First Trial*, then the status runes open by themselves once: **Aspect: Temple Slave (Dormant)**, Attributes **[Fated] [Mark of Divinity] [Child of Shadows]**. Short, then closes. From now on the runes menu shows them.
- **Child of Shadows:** as night falls, the player sees clearly in the dark (the post-process darkens for NPC POV shots, not for Nael). This matters later (night watch, cave, stealth).

Scripted moments along the road (each triggered by spline distance)
1. **The chasm:** a slave ahead collapses; two soldiers unlock him and **throw him off the road** into the dark. The chain closes the gap. Nobody speaks. (No gore; a scream fading.)
2. **Bloodbane:** red berries glow against the snow where that slave bled. Shifty lunges for them; Scholar stops him and explains they kill. → **Side quest SQ1 "Bloodbane"** starts (§8): Nael can **palm berries** when no soldier is looking (soldier view cones visible as a faint cold shimmer when Nael crouches/slows; a "watched" eye icon on HUD). Getting seen = whipped + berries taken. Max 6 berries over the road.
3. **Hero rides by**, stops, stares at the mountain top for a long beat; a soldier asks him something; he answers curtly. (Foreshadowing.)
4. **The broad-shouldered slave** shoves Nael toward the drop "by accident" if Nael bumped him earlier (small risk beat: press dodge-direction to brace; failing = a stumble).
5. **[STRETCH] Rings of the dead:** a frozen corpse from an earlier caravan beside the road; Shifty notes its ring. Plants SQ "Rings" (Act 3).

Arrival at camp (the stone platform)
- The road widens against a rock wall; the wagon is pushed forward as a windbreak; the oxen are unhitched; soldiers light a big bonfire and **herd the slaves into a circle**. The chain keeps Nael on the **cold outer edge** (stamina regen slower there).
- **Rations:** a soldier hands out a sip of water and mouldy bread. Choice: eat it / give it to Shifty (+trust, tiny Fate) / give it to Broad-Shoulders.
- **Déjà vu:** standing at the edge, Nael recognises the place from the vision (white flash of the bones over the real snow). Inner voice: he knows the caravan dies here, tonight.
- **Choice — Warn them?** (talk to Hero or Scholar): Hero dismisses a slave's ravings; Scholar listens and quietly moves closer to the rock wall. (Tiny Fate if warned; it changes who survives the first impact — Scholar takes no damage.)
- Thunder above. Rocks and ice start to fall. → Act 2.

Readability / feel targets
- Audio: chain clink loop tied to step cadence, wind, the whip crack, distant rumble. Music almost silent until the camp.
- Camera: lower and closer than normal; slight sway; occasional slow pull-outs to show the line snaking up the mountain under the moon.
- Must not be boring: something happens every 40–60 seconds; the walk itself must take < 4 minutes of real time (shorten the spline if needed).

### Act 2 — The Fall of the Caravan [MUST]
Beats and play
1. **Impact:** ice and rock rain down (telegraphed shadows on the snow, 1 damage each, dodgeable within chain slack). The **Mountain King** lands between the caravan and the cliff wall (cinematic: 3–4 s, camera low, five milky eyes, it "listens" — head tilting toward sounds, the first hint it's blind).
2. It swipes into the line. **Broad-Shoulders dies** — automatically, or Nael can **pull him in front** as a shield (prompt during a slow-mo window): ⟨Fate: shield⟩, otherwise Nael takes 2 damage.
3. **The Larva:** Broad-Shoulders' corpse, still chained to Nael, twists into a Larva. **Chain fight tutorial (§9.5 Chain-fist):** Nael is unarmed and chained to it. Moves: chain-whip (short reach), **Bind** (wrap the chain round it when it lunges — timing prompt), then **Strangle** (hold attack; Shifty and Scholar pull the chain taut automatically if they are alive and adjacent; mash/hold to finish). Spell: slain a dormant beast, Mountain King's Larva. ⟨Fate: first-larva⟩
4. **More larvae** rise from the dead (3–4). Hero cuts one down in one stroke, holds the others, and **throws Nael the key** (it lands near him; pick up = unlock = full movement, chain-fist stays as a weapon: Nael keeps a 1 m length of chain wrapped round his fist until he gets the sword).
   - **Alt [STRETCH]:** if Nael is quick, he can take a key from a dead soldier before Hero throws one ⟨Fate: own-key⟩ (Hero then never "saves" him).
5. **Free them?** Shifty and Scholar are still chained and panicking. Unlock them (E, 2 s each, larvae pressure) or leave them. ⟨Fate: freed-shifty / freed-scholar⟩ Left chained = they die in the fight (fated). Leaving them makes Act 2's gambit harder (Nael alone must knock both wedges).
6. **The decision:** Shifty: "Run!" / Scholar: "The fire is the only thing keeping us alive." / Nael's options:
   - **Run down the road** → the King hears you; it ends badly (death → retry this beat). One dialogue line hints "Running is what the dead did."
   - **Hide by the fire** → after 30 s the King finishes the soldiers and comes for the fire → forced into the gambit with fewer helpers.
   - **Fight it — the Wagon Gambit** (main route).

The Wagon Gambit [MUST — chapter's first big set piece]
- Objective chain shown top-centre, each step a world marker:
  1. **Find the wagon's chain** — follow it from the wagon brace to its torn end (marker on the end).
  2. **Make a noose** — interact: relock a dead slave's shackles round the chain (2 s, larvae can interrupt).
  3. **Get the wedges ready** — tell Shifty/Scholar to stand at the wedges (dialogue command) or, if they're dead, Nael must pull both wedges himself later (harder: run between wheels during the throw window).
  4. **Wait for Hero's distraction** — Hero hurls a burning log at the King and duels it (scripted AI, he survives this beat). The King's attention is on him.
  5. **Throw the noose** — aim mode (hold RMB): a loop arc preview; release when the King steps into the marked zone. Hit chance is generous; on a **miss**, the King **flinches into it** anyway (as in the novel) *only if* [Fated] procs (§9.7, 50%), otherwise re-pick the chain (10 s) and try again. On hit: loop closes round its neck.
  6. **"Now!"** — the helpers knock the wedges; the wagon rolls **too slowly**; prompt: **Push** (mash/hold, stamina drains). Hero slams the King's leg (scripted). The King grabs the chain and starts pulling (tension meter). Push wins → the wagon tips over the edge and drags the King into the chasm.
- If the King wins the tug: the chain snaps, King roars, kills a helper if any, gambit restarts from step 4 (Hero distracts again). No game over unless Nael dies.
- After: carnage, quiet, fire crackling. Hero offers his hand (take it / refuse). Survivors gather. Hero: "At first light we go back down." Nael (forced line, inner voice first): the Spell never said it died. → ⟨Fate: wagon-gambit⟩.

### Act 3 — The Night of Flagons [MUST]
Hero hands out tasks (dialogue): he butchers the oxen, Scholar gathers firewood, Shifty finds warm clothes, **Nael gathers the water flagons from the dead soldiers** (the main water went over the cliff).

The flagon round (main quest, 6 flagons on soldier bodies around the platform, marked when near):
- Each pickup: if Nael carries Bloodbane (SQ1), a choice appears: **[Take]** or **[Poison it]** (squeeze berries in, 1 berry per flagon). Nael's own flagon is always clean. Hero, Scholar and Shifty will each be given one flagon at the fire (Nael chooses who gets which, or poisons all).
  - Every poisoned flagon that reaches someone = ⟨Fate: poison-*⟩ and sets its drinker's `poisoned` flag (Act 4–6 effects).
  - **Risk [STRETCH]:** Scholar, who knows Bloodbane, notices a red stain if Nael poisons in his line of sight → confrontation (lie / threaten / let him have a clean one).
- **The veteran (SQ2 "The Whip Remembers"):** among the bodies, the veteran who whipped Nael is alive, crawling for a broken sword. Choices:
  - **Kill him** with his own broken sword ⟨Fate: veteran-killed⟩ → Spell: slain a dormant human of unknown name. Nael gets the **Broken Sword** (first real weapon, low damage, chipped), the **Silver Bell** Memory (Spell message; a lost home's keepsake; its ring carries for miles — "probably useless" inner voice), the **fur cloak** (cold: halves stamina drain) and **boots** (no more ice slips on the climb).
  - **Give him water** ⟨Fate: veteran-mercy⟩ → he says something unexpectedly human (a home, a daughter's bell), gives Nael the **Silver Bell** himself, and dies. Nael still takes the sword, cloak and boots after.
  - **Leave him** → he dies; Nael can loot after (sword + cloak + boots, no Bell ⇒ Act 6 bell route impossible unless found elsewhere: **[STRETCH]** the bell is also in Shifty's ring-loot).
- **SQ3 "Rings of the Dead" [STRETCH]:** Shifty strips rings. Catch him (talk) → he begs you to keep quiet (+trust) or tell Hero (Hero takes the rings, Shifty hates you: he'll try to steal your boots at night, Act 4).
- **The fire:** sit and talk (one exchange each; the last chance to learn **Scholar's secret** — Shifty whispers that Scholar was "someone important" in the capital and why he was chained: crimes against his own household; sets `knows-scholar-secret`).
- Night passes (fade). Hero sharpening his sword is the last shot. Dawn: load supplies, look back at the platform (the place the caravan was meant to die). Spell-ish whisper (no message — the absence is the point).

### Act 4 — The Climb [MUST core / STRETCH extras]
1. **The rockfall:** the road ahead is gone — a fresh slide into the chasm. Shifty: leave the cursed boy behind. Hero: nobody is left behind. Scholar: an **old pilgrim path** ran to the peak; the Empire built its road over parts of it; remnants should be above. → Climb.
2. **The slope [MUST]:** a steep icy climb up the mountainside (teammate's terrain + a few runtime ledge props): stamina-based climbing on marked holds or just steep walkable slope with **ice slips** (no boots = slip chance on ice patches). **Weight:** carrying the broken sword *and* a full rucksack slows stamina regen — inner voice suggests dropping the sword (choice; dropping it = unarmed again until the temple ⟨tiny Fate? no⟩; keep it = slower climb).
3. **The alcove (night) [MUST]:** behind a ledge, a hidden alcove; fire (rest point = checkpoint). Shifty is feverish if poisoned (shaky camera when you look at him, he drinks his whole flagon). Hero takes first watch, then wakes Nael.
4. **Night watch — "The Blind King" [MUST]:** Nael watches the platform far below — the King is there, **eating the dead** (silhouette by the dying bonfire, seen thanks to Child of Shadows). Gameplay: a small stealth puzzle — **knock a loose stone** (interact) → the King's head snaps up, looks straight at Nael… and turns away. A second test (stay still vs. move) confirms it. Inner voice works it out: it never tracked them by sight; it only reacted to sound. ⟨Fate: learned-blind⟩ → unlocks the **sound-stealth** rules for the rest of the chapter (§9.8). (If the player skips the watch by sleeping, Scholar figures it out on Act 5 — no Fate.)
5. **Shifty's fate (at dawn, on the climb):**
   - **Poisoned:** fever, he lags; on an icy rock he slips and falls to his death (scripted, unless Nael grabs him — a fast prompt; even saved, the poison kills him by the cave unless SQ "Antidote" [STRETCH] snow-root is found).
   - **Not poisoned + you kept SQ3 quiet:** he survives the climb.
   - **Not poisoned + you told Hero:** at night he tries to steal your boots/knife → a short fight (or he slips away and later turns up as bait for the King).
6. **Off-route side areas** open along the climb (§8): Fragments' snowfield, the Pale Warden's hollow, abandoned camps.

### Act 5 — The Smell of Blood [MUST]
- On the old path (cut into black rock, winding like a sleeping dragon's tail — use the TempleRoad waystones): **Shifty's body is gone** (if he died) — blood on the rocks, no corpse. Hero grips his sword. Scholar reasons: it follows us — by where we go, or by blood. Then he proposes **bleeding the boy** and leaving him as bait so two can live.
- **Choice (the chapter's central moral beat):**
  1. **Stay silent** → Hero decides (novel route): he turns it back on Scholar — he knows who Scholar was and what he did — breaks his legs and drags him away as bait. Screams. ⟨Fate: scholar-bait-hero⟩
  2. **Expose Scholar** (needs `knows-scholar-secret`): Nael tells Hero the truth first; Hero does the same, but now *Nael* sealed it ⟨Fate: scholar-exposed⟩ (+treachery flavour).
  3. **Offer the bell instead** (needs Silver Bell + `learned-blind`): "It hunts by sound, not blood. I can lead it away." → **Lure sequence [MUST if this option exists]:** Nael goes back down alone, rings the bell at a far ledge (the bell is **single-use** — Act 6 will need another way), and sneaks back while the King searches; Scholar lives (crippled by the climb, slow) ⟨Fate: lure-saved-scholar⟩. Hero is impressed — and more afraid of Nael.
  4. **[STRETCH] Kill Scholar yourself** before he finishes talking ⟨Fate: scholar-killed⟩ (Hero calls it murder; trust 0).
- The survivors reach the **crevice cave** (SummitCave) at sunset. Hero forbids fire ("the beast is too close"). Hero says Nael feels like a shadow — he can't sense him at all.

### Act 6 — Moment of Truth [MUST]
- In the dark cave (Child of Shadows lets the player see; Hero sees nothing), Hero speaks: he meant to kill Nael in his sleep — a mercy compared to the King's maw. His life isn't his own; he is sworn to a duty and cannot die before it's done. (Write this as a quiet, sincere, chilling speech — he is not a villain in his own eyes.)
- **What happens depends on the run:**
  - **Poisoned Hero** (he drank a poisoned flagon): he collapses, vomits blood. Nael tells him (choice of tone: cold / almost sorry). His Awakened core fights the poison — he is **weakened, not dead**. He wounds Nael (scripted 1 dmg) as Nael escapes to the path under the moon.
  - **Not poisoned:** he simply draws his sword when Nael tries to leave.
- **Outside on the path — the ending of Hero** (Hero is a mini-boss here: Awakened human, sword + spear, fast; damage ≤ 2 per hit; much slower/weaker if poisoned):
  1. **The Bell** (needs the bell unused): Hero demands last words; Nael rings the bell and holds his breath (prompt: **Hold breath** — any movement/noise = the King takes Nael instead). The King seizes Hero from behind. ⟨Fate: hero-bell⟩ Spell: slain an Awakened human, **Auro of the Nine** (the name appears only now — the player never knew it).
  2. **Duel** (always possible): fight Hero. Poisoned = fair fight; clean = very hard (but winnable). Win → Hero dies ⟨Fate: hero-duel⟩. Lose → retry checkpoint.
  3. **Bargain** (needs `learned-blind` + at least one companion alive + `lure-saved-scholar` or `freed-*` trust): Nael proves the King is blind and that two can reach the peak if one leads it away. Hero chooses to **stay and hold the path** ("my duty can wait one night" is too sentimental — write it better). Hero's fate is left open (he does not appear in the kill list); the King arrives wounded at the temple ⟨Fate: hero-bargain⟩.
- Whatever happens, Nael runs for the peak. The King's roar behind.

### Act 7 — The Black Temple [MUST]
1. **The pilgrim path at night (sound-stealth chase):** follow the waystones up to the plateau. The King hunts by sound: sprinting, rolling, fighting and ice-cracking make noise rings (§9.8); crouch-walking is silent; thrown stones (pick up) create lures. The Mark of Divinity pulls Nael toward the temple (a faint dark-violet glow on the waystones — reuse GuideWisp tinted).
2. **The plateau:** a ruined black-marble temple, broken gates, columns, snow inside, moonlight through the fallen roof, bones of men and beasts on the steps. **Invisible guardians:** shimmering distortions; anything that is not divine-marked that crosses the steps is cut down (show a larva get shredded as a demonstration). They let Nael pass (a cold whisper / the Mark glows).
3. **Boss: the Mountain King [MUST]** — arena = the temple hall (the guardians do not touch the King: it is too strong / it forces its way in, losing part of its fur, which explains "wounded").
   - It is **blind**: it attacks the **last noise**. The player's light/heavy attacks, rolls, sprinting and hits taken all make noise; moving slowly is silent. Pillars and moonlight pools structure the room; shadows hide nothing from it — sound does.
   - **Five eyes = five Soul Cores** (glowing weak points on the head/chest that only open when it rears to "listen"). Break all five (or bring it to 0 HP) to stagger it into the final beat.
   - Moves (all ≤ 2 damage, readable tells): long-arm claw sweep (2), short-arms grab (1 + pin, mash out), leap toward a noise (2, AoE 3 m), **Larva birth** (spits/tears 2 larvae from the dead on the floor — every bone pile is a spawner), roar (pushback, no damage, shakes snow from the roof = falling-ice hazards 1).
   - Phase 2 at 50%: faster, the worms under its skin glow, it starts **sniffing blood**: if Nael is below 3 health it tracks him even when silent → pressure to heal or finish.
   - Tools: thrown stones (lure), the **Silver Bell if still unused** (a huge lure: it charges the bell spot — set it near a column for a free punish window), the broken sword (if kept), chain-fist.
   - Fallback difficulty: if the player dies 3 times, the King loses one core at start of each retry (the Spell's "Fated" mercy; costs Fate −2 each time).
4. **The altar (finale):** at the end, Nael — wounded — reaches the black altar (QTE-free: walk to it, it's a long walk while the King follows). He bleeds on it (the stone drinks the blood). The Spell speaks of dead gods who still listen; the **Shadow God's blessing**: the shadows of the hall come alive and tear the King apart (cinematic: shadow tendrils from every column; keep it non-gory, silhouettes). Spell: slain an Awakened tyrant, Mountain King. → ⟨Fate: king-slain⟩ ⟨Fate: blessing⟩.
   - If the player did **not** learn the King is blind and did not keep the bell: the boss is still beatable, just harder.

### Act 8 — Appraisal [MUST]
Extend `AppraisalScreen` (keep its style). Order:
1. Void of stars and silver threads.
2. **Memory received: Puppeteer's Shroud** (Awakened rank armour Memory, a new item: +1 max health or +stagger resist; name in `StoryNames`).
3. "Your trial is over." + a **3–5 line summary of what Nael did**, generated from deeds (e.g. "A nameless slave climbed the Black Mountain. He poisoned the water of those who would sell him. He turned a tyrant's hunger on a knight. He bled on a dead god's altar, and the dead god answered.").
4. **Kill list** (from §9.4): dormant beasts (larvae ×N), dormant humans ×N (veteran, Scholar/Shifty if by Nael's hand or poison), Awakened human (Auro of the Nine, if he died by Nael's doing), Awakened tyrant (Mountain King).
5. The existing category lines (now including **Fate**, §7), the % and the **rating word** with the letter: D *Meagre*, C *Adequate*, B *Commendable*, A *Excellent*, S *Glorious*.
6. **The Spell's remark** (one line, chosen by the dominant style of the run, §7.3).
7. Aspect awakening: **Temple Slave (Dormant)** evolves into Titan / Glacier / **Shade** (existing mapping). S also grants the True Name (replace `TrueNameForS` "Warden's Bane" with a fresh name that fits the temple, e.g. *"Moonless"* or *"Altar-Born"* — not the novel's; put it in `StoryNames`).
8. Wake on the Forgotten Shore (existing).

---

## 6. The Fate Ledger (the rating system)

**Rule:** the fated history is *the caravan dies on the platform; the temple slave dies with it; the young Awakened soldier leaves the mountain alive; the tyrant lives.* Every deed that changes a line of that history earns Fate. Cruel and kind changes both count. Fate is stored as points + deed ids in `NightmareRecord` (§9.4).

| Deed id | When | Fate | Flavour |
|---|---|---|---|
| `survived-platform` | Nael alive after the wagon falls | 10 | core |
| `first-larva` | strangled the first larva with the chain | 3 | cunning |
| `shield` | pulled Broad-Shoulders in front of the claw | 2 | ruthless |
| `own-key` [STRETCH] | took a key from a dead soldier before Hero threw one | 2 | cunning |
| `freed-shifty` / `freed-scholar` | unlocked them during the attack | 3 each | mercy |
| `warned` | warned Scholar before the attack | 1 | mercy |
| `wagon-gambit` | dragged the King off the cliff | 10 | cunning |
| `poison-hero` / `poison-scholar` / `poison-shifty` | each poisoned flagon that was drunk | 4 each | treachery |
| `veteran-killed` | killed the veteran | 3 | ruthless |
| `veteran-mercy` | gave the veteran water | 3 | mercy |
| `learned-blind` | discovered the King is blind on watch | 5 | cunning |
| `shifty-survived` | Shifty reaches the cave alive | 6 | mercy |
| `scholar-survived` | Scholar reaches the cave alive | 6 | mercy |
| `scholar-exposed` | Nael exposed Scholar to Hero | 3 | treachery |
| `lure-saved-scholar` | led the King away with the bell | 6 | cunning + mercy |
| `scholar-killed` [STRETCH] | killed Scholar himself | 3 | ruthless |
| `hero-bell` | the King took Hero at the bell | 12 | treachery |
| `hero-duel` | killed Hero in a duel | 12 | ruthless |
| `hero-bargain` | Hero chose to stay and hold the path | 10 | mercy |
| `king-slain` | the Mountain King died at the altar | 20 | core |
| `blessing` | received the Shadow God's blessing | 5 | core |
| `side-*` | each side quest completed (§8) | 1–3 | discovery |
| retry mercy | each boss retry with a removed core | −2 | — |

- **Fate score** = points / **FateMax** (start with FateMax = 80, tune so that both the full treacherous route and the full merciful route reach ≥ 95% Fate, and a "did nothing extra" run lands ≈ 55–60%).
- Sanity check (rough): Treacherous = 10+3+2+10+12(poison ×3)+3+5+3+12+20+5 ≈ 85. Merciful = 10+3+6+1+10+3+5+6+6+6+10+20+5 ≈ 91. Minimal = 10+3+10+20+5 = 48. Good — tune numbers, keep the shape.

### 6.1 Style counters (for the remark and the summary)
Each deed also adds to one of: **treachery**, **ruthless**, **cunning**, **mercy**. The highest decides the Spell's remark (§7.3).

---

## 7. Appraisal math changes (`NightmareAppraisal.Evaluate`)

### 7.1 Weights
| Category | Now | New |
|---|---|---|
| **Fate** (new) | — | **40** |
| Deaths | 25 | 15 |
| Time | 15 | 5 |
| Damage taken | 15 | 10 |
| Creatures slain (larvae + side mobs) | 15 | 10 |
| Relics discovered | 10 | 10 |
| The Guardian (Mountain King fight) | 20 | 10 |

Time thresholds must be re-tuned for a 30–45 min chapter (now 5/8/12/20 min → 30/40/50/70 min).

### 7.2 Grades and Aspect — unchanged mapping
S ≥ 90, A ≥ 75, B ≥ 55, C ≥ 35, D below. D/C Titan (Common) · B Glacier (Rare) · A/S Shade (Divine) · S also True Name. Show the rating **word** next to the letter.

### 7.3 Remarks (write fresh, one per style, short, a little cruel — the Spell is not kind)
- treachery: e.g. *"Not one hand you shook reached the summit."*
- ruthless: e.g. *"You paid for every step in someone else's blood."*
- cunning: e.g. *"You taught a tyrant to fear a slave."*
- mercy: e.g. *"You dragged the doomed further than fate allowed."*
- tie / low Fate: e.g. *"The mountain expected less. So did I."*

---

## 8. Quests and side quests

### 8.1 Main quest chain (StoryDirector objectives)
| Id | Objective text (top-centre) | Done when |
|---|---|---|
| MQ1 | Keep pace with the line | arrives at camp |
| MQ2 | Survive the night (King lands) | first larva dead |
| MQ3 | Free yourself | key used |
| MQ4 | Bring down the tyrant (gambit steps as sub-objectives) | wagon over the edge |
| MQ5 | Gather the soldiers' flagons (0/6) | all 6 collected |
| MQ6 | Find a way past the rockfall | alcove reached |
| MQ7 | Keep watch | watch scene ends |
| MQ8 | Follow the old path | crossroads beat |
| MQ9 | Reach shelter before nightfall | cave |
| MQ10 | Escape | Hero beat resolved |
| MQ11 | Reach the summit | temple steps |
| MQ12 | Survive the Mountain King / Reach the altar | blessing |

### 8.2 Side quests
| Id | Name | Where | MUST/STRETCH | Reward | Fate |
|---|---|---|---|---|---|
| SQ1 | **Bloodbane** — palm berries without being seen | the march | MUST | enables poisoning | — |
| SQ2 | **The Whip Remembers** — the veteran's end | platform | MUST | Broken Sword, Silver Bell, cloak, boots | 3 |
| SQ3 | **Rings of the Dead** — Shifty's looting | platform | STRETCH | trust / boots-theft event | 1 |
| SQ4 | **Bones in the Snow** — find the 3 spots where the vision showed bones (memory flashes) | road + platform | STRETCH | lore + 1 relic | 1 |
| SQ5 | **Pilgrim's Way** — touch all waystones on the old path (each a short carved line of temple lore) | TempleRoad | STRETCH (cheap: reuse WayStones) | Mark of Divinity glow stronger; reveals a shortcut | 2 |
| SQ6 | **The Frozen Pack** — the Fragment snowfield: a pack guards an Imperial deserter's frozen camp with a **Memory** (e.g. a better sword) | `Camp_East` area | MUST-lite (spawn exists) | relic + shards | 2 |
| SQ7 | **The Pale Hollow** — the Pale Warden guards a shrine to the War God with a relic | `Camp_West` area | MUST-lite | relic | 2 |
| SQ8 | **Antidote** — snow-root on a ledge that can save a poisoned companion | climb | STRETCH | changes Shifty/Scholar fate | (via survive deeds) |

Side areas must be **clearly optional** (off the chain/road, signposted by a torch, a corpse, or a sound) and their mobs must not wander onto the story path. Move the default Fragment packs (`FragmentSpawns.Packs`, now at (40,-80) and (-48,-72), right beside the camp) and the Pale Warden (`PaleWardenSpawns` offset (12,22) from PlayerSpawn) into these side areas, and make them **dormant until Act 3 ends** (not present during the march and the attack).

---

## 9. Systems to build

### 9.1 `StoryNames.cs` [MUST]
Static class with every proper noun: Player default (Nael), Hero / "Auro of the Nine", Scholar, Shifty, Broad-Shoulders, the Veteran, the Empire, the War God, the Shadow God, the Mountain King, Larva, Bloodbane, Silver Bell, Puppeteer's Shroud, Black Mountain, Shadow Temple, Temple Slave, True Name for S. Everything else references these.

### 9.2 `StoryDirector` (WinterMountain) [MUST]
- A state machine of **Acts → Beats**, each beat with: enter actions (spawn/position actors, play lines, set objective), an update condition, exit actions. Data in C# tables (no scene edits). Debug: `StoryDirector.Jump(act, beat)` from `execute_code` for testing.
- Replaces `ObjectiveTracker.ChapterOne()` (route WinterMountain to the director; leave the other chapters).
- **Checkpoints** at the start of every act and before the gambit, the Hero beat and the boss. Death = reload the checkpoint (counts a death in the record). Story flags persist in the save.
- Save/load: `SaveData.story` (act, beat, flags) so quitting mid-chapter resumes at the last checkpoint.

### 9.3 Dialogue + choices [MUST]
- Bottom subtitle bar: speaker name (from StoryNames) + line, auto-advance with a per-line time, Space to skip.
- Choice box: 2–4 options, keyboard/gamepad, optional timer for tense beats. Options can be locked behind flags (show greyed with a hint like "[You don't know enough]").
- "Talk while walking" mode for the march (no time stop).
- Inner voice style is the existing `Nael: "..."` lines.
- UI palette: #080121, #120239, #260656, #4A1985, #A580CA — no gold/orange.

### 9.4 Record extensions [MUST]
`NightmareRecord`: `int fate; List<string> deeds; int treachery, ruthless, cunning, mercy; int larvae, humansDormant; bool heroKilled; bool kingSlain; List<string> companionsAlive;` + `FateLedger.Add(id)` that is idempotent per id. `NightmareTracker` writes the kill list.

### 9.5 Player states [MUST]
- **Chained (march):** spline-follow controller — pace from the line, lateral slack, slow/hurry, stumble, no combat; camera tuned (§5 Act 1). Implement as a component that overrides ThirdPersonController input while active.
- **The chain itself:** one visual chain through all cuffs (segmented mesh or LineRenderer with sag between wrist bones), the clink audio, tension shader/colour when taut.
- **Chain-fist (unarmed):** a short-reach whip combo using the chain, a **Bind** (counter on a lunge) and **Strangle** (hold) finisher on larvae. Replaced by the sword when picked up (can be re-equipped).
- **Broken Sword:** a low-damage version of the existing sword moveset (reuse SwordRig with a broken-blade mesh: a box shortened + jagged end).
- **Cold:** stamina drain while outdoors at night; bonfires and the fur cloak reduce it. Simple, no new HUD (stamina bar turns pale blue).
- Roll i-frames: normal everywhere in this chapter.

### 9.6 Spell messages [MUST]
`SpellVoice.Say(params string[] lines)` → rune text, one line at a time, with a soft chime; used for: First Trial, Aspect/attributes, every kill of a named type, Memories received, the blessing, "nightmare is over".

### 9.7 [Fated] attribute [STRETCH]
Small, readable luck: improbable good/bad things around Nael (the noose miss turning into a hit, a falling rock missing him by inches, a larva tripping). Implement as a few scripted 50% rolls at specific beats + a tiny crit chance on the chain, never random punishment.

### 9.8 Noise & the blind hunter [MUST]
- `NoiseSystem.Emit(position, radius, loudness)` from: footsteps when sprinting, rolls, attacks, hits, stones thrown, ice cracking, the bell (huge radius).
- The Mountain King (and its larvae in Act 7) path to the **last loud noise** in range; ignore silent targets within 2 m only if the player stands still (so hugging is risky but possible). Blood rule in Phase 2.
- Feedback: faint white sound rings on the ground (toggle in settings), and the King's head tracking.

### 9.9 NPC actors [MUST]
- **Companions** (Hero, Scholar, Shifty): follow-the-player AI on the climb (CharacterController + simple waypoint follow, no NavMesh needed if the path is a spline), idle "sit by fire" poses, talk targets. Hero has a combat AI in Acts 2 and 6 (Act 2: scripted duel loop with the King; Act 6: mini-boss).
- **March NPCs:** slaves, soldiers, riders, the veteran — spline followers with simple anims; soldiers have view cones during SQ1.

### 9.10 Models and animation (biggest risk in 7 days)
- **Humans:** use free CC0/royalty-free character models (Quaternius CC0 humans are already used for creatures; Mixamo characters need Lizard's sign-in) + Mixamo animations (walk, chained walk, idle, sit, fall, fight). Variants by material tint and hats/hoods. Nael's **slave outfit**: simplest is a separate slave model for this chapter that gets swapped back to the Paladin at the appraisal; otherwise hide armour meshes and tint.
- **Larva [MUST]:** a slave body reshaped: reuse a human model + bone-spike meshes (cones) on back/arms + crawl/crouch Mixamo anims, or a quick Blender mesh on the same rig. Small (1.6 m), fast, weak (1 damage).
- **Mountain King [MUST, two tiers]:**
  - **MVP:** derive from the **Pale Warden** rig/model (it already is a gaunt long-armed knuckle-walker): scale to ~4 m, ragged yellow-grey fur shell (Blender: particle hair → baked cards, or displacement + fur albedo), **five milky eyes** (emissive spheres), **two extra short arms** (parented meshes on the chest bone, simple procedural animation), worm bulges (animated normal-map scroll). Reuse its locomotion and attack clips; add "listen" (head tilt) and "grab".
  - **Full [STRETCH]:** a dedicated sculpt/rig/anim set like the Fragment pipeline (SDF sculpt → bake → rig → clips → `FragmentMotion`-style root table).
- **Temple guardians:** no model — a heat-haze distortion volume + sound.
- **The temple, altar, bones:** check the teammate's Shadow Temple; add altar/bones/columns as runtime props if missing (request the rest in §10).

### 9.11 Audio [MUST basic]
Chain clink, whip, wind, bonfire, King's breathing/roar/click (it is blind — give it a clicking/sniffing sound), larva shriek, bell (clean high ring), temple choir drone at the blessing. CC0 sources only; log them in `Docs/CREDITS_AND_LICENSES.md`.

---

## 10. Map requests for the teammate (write to `Docs/FirstNightmare_MapRequests.md`)

Keep it short and concrete; he owns the map. Grey-box everything from code until he delivers.

1. **The march road** — a narrow road with a **sheer drop on the left**, climbing ~250–350 m from near the south edge up to `Camp_Caravan`. Width ~4 m. Torches optional (soldiers carry torches anyway). New `PlayerSpawn` (march start) at its bottom.
2. **The stone platform** — `Camp_Caravan` must sit **against a rock wall on one side and a cliff edge with a chasm on the other**, with a clear 20–30 m strip where the wagon can roll off. Remove tents/extra wagons that block it (or tell me and I'll hide them at runtime).
3. **The rockfall** — the Mountain Road past the camp blocked by a slide (rocks + a gap over the chasm) within ~40 m.
4. **The slope** — a climbable steep slope from beside the rockfall up to a **ledge with a hidden alcove** that looks down on the platform (line of sight to the camp for the night watch).
5. **The old path** — from above the alcove, a narrow path cut into black rock, linking to the **TempleRoad** waystones; a spot where a body could fall onto rocks below (Shifty).
6. **The crevice cave** — the `SummitCave` entrance should be a narrow crevice behind tall rocks; inside small and dark.
7. **The temple** — `Shadow Temple`: broken gates, columns, partly fallen roof (moonlight shafts), a hall ≥ 30 m long for the boss, a large **black altar** at the far end, steps outside with room for bone piles.
8. **Side areas** — the east snowfield/abandoned camp (Fragment pack), the west hollow/shrine (Pale Warden) reachable from the road or the climb, visibly off-route.

---

## 11. 7-day plan

| Day | Build | Done when |
|---|---|---|
| 1 | `StoryNames`, `StoryDirector` (acts/beats/checkpoints/save), dialogue + choices UI, `SpellVoice`, `FateLedger` + record, appraisal Fate category + rating word + remark. Grey-box spawner for story props. Move side mobs + make them dormant. | Can jump to any beat; a test choice adds Fate and shows in a debug appraisal |
| 2 | **The March**: chain-march controller, chain visual, slave/soldier line, whip, chasm beat, Bloodbane palming + view cones, rations, camp arrival, vision flash | Walk the march start→camp in ≤ 4 min, all scripted beats fire |
| 3 | **Fall of the Caravan**: falling ice, King MVP model v0 (Warden-derived), larva v0, chain-fist + strangle, key, freeing, **Wagon Gambit** (noose, wedges, push, tug) | Gambit completes and fails correctly |
| 4 | **Night of Flagons + Climb**: flagon round + poisoning, veteran choices, sword/bell/cloak/boots, rockfall, slope, alcove checkpoint, night watch / blind test, Shifty outcomes | A poisoned run and a clean run both reach the old path |
| 5 | **Smell of Blood + Moment of Truth**: bait choice (3 options), bell lure, cave speech, Hero mini-boss + bell/duel/bargain endings; companion follow AI | All Hero endings reachable |
| 6 | **Black Temple**: NoiseSystem, stealth chase, guardians, **Mountain King boss**, altar + blessing cinematic, appraisal with kill list + summary + Puppeteer's Shroud | Full chapter playable start→Shore |
| 7 | Polish + test: full treacherous run, full merciful run, minimal run; Fate tuning (§6); audio pass; bug list; performance check; short report + push list | Three runs graded as intended, no console errors |

**If behind schedule, cut in this order:** SQ3, SQ4, SQ8, `own-key`, `scholar-killed`, [Fated] procs, Scholar noticing the poison, bargain ending, Phase 2 blood rule, dedicated King model (keep the Warden-derived one).

---

## 12. Acceptance checks (run before calling it done)

1. New save → vision → march → … → appraisal → wakes on the Forgotten Shore, no console errors.
2. **Treacherous run** (palm berries, poison all, kill veteran, stay silent at bait, bell on Hero, kill King) ⇒ Fate ≥ 95%, remark = treachery, kill list shows larvae, ≥ 3 dormant humans, Auro of the Nine, Mountain King.
3. **Merciful run** (no berries, free both, warn, veteran water, learn blind, bell lure for Scholar, Shifty survives, bargain, kill King) ⇒ Fate ≥ 95%, remark = mercy, Auro not in the kill list.
4. **Minimal run** (only required beats) ⇒ Fate ≈ 55–60%, grade ≤ B if played cleanly.
5. Every hit in the chapter ≤ 2 damage. Dying anywhere reloads the last checkpoint, keeps flags, counts a death.
6. Quit mid-act → continue resumes at the checkpoint with the same choices.
7. Side mobs never appear during the march/attack and never path onto the main route.
8. The march takes ≤ 4 min of walking and something happens at least every minute.
9. No novel sentences in any line of text (spot-check dialogue against the chapters).
10. Chapter 2/3 objectives and bosses still work.

---

## 13. Rules and constraints

- Damage cap 2 per hit; player 5 health diamonds; roll 0.9 s i-frames.
- Unity 6 URP; `execute_code` is CodeDom C# 6 (no local functions, `f` suffix on floats, `UnityEngine.Object`).
- Don't edit `WinterMountain.unity` without asking; runtime spawning only. Don't touch the teammate's Chapter 2/3 scripts beyond hooks.
- Tone: grim, quiet, cold; violence implied more than shown; no gore close-ups.
- Copyright: adapted events + swappable names; every sentence original; credits for every external asset.
- Report daily: what works, files to push, what's next, anything needing Lizard's sign-in (Mixamo) or the teammate (map).

---

## 14. Open questions to ask Lizard only if they block work

- Which human models are allowed (Mixamo needs his sign-in; Quaternius CC0 is free)?
- Can the teammate deliver the platform cliff + rockfall + alcove by Day 3? If not, grey-box from code.
- True Name for an S rating (fresh, not the novel's).
- Does the Forgotten Shore intro need a line acknowledging the chosen route (e.g. Nael remembers the bell)?
