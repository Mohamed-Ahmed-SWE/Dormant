# Dormant

A third-person dark fantasy action game made in Unity 6. You fall asleep, wake up in a Nightmare as a chained slave, and have to fight your way out.

This is a university team project. Its mood and some place names are inspired by the web novel *Shadow Slave*. It is an unofficial fan project and is not connected to the author or publisher.

![Fighting the Tide-Bound Hound](docs/screenshots/tide-bound-hound.png)

## Play it

1. Open [Game/Dormant-Windows.zip](Game/Dormant-Windows.zip) and press **Download raw file** (about 475 MB).
2. Extract the whole ZIP.
3. Run `Dormant.exe`.

It needs 64-bit Windows and a graphics card with DirectX 12 or 11. If Windows shows a warning, that is because the file is not signed.

## Intro film



https://github.com/user-attachments/assets/93174f52-924b-4673-9af4-a1837fcb033a



[Download the intro film](docs/video/Dormant-Intro.mp4) (1 minute 41 seconds, with English narration)

| | | |
|---|---|---|
| ![The howling wolf](docs/screenshots/intro/intro-1.png) | ![The armies](docs/screenshots/intro/intro-2.png) | ![The Mountain King](docs/screenshots/intro/intro-3.png) |
| ![The sleeper](docs/screenshots/intro/intro-4.png) | ![The sword](docs/screenshots/intro/intro-5.png) | ![White eyes](docs/screenshots/intro/intro-6.png) |

## Gameplay screenshots

| | |
|---|---|
| ![Forgotten Shore](docs/screenshots/forgotten-shore.png) | ![Shadow powers](docs/screenshots/shadow-powers.png) |
| ![Dark City](docs/screenshots/dark-city.png) | ![Winter Mountain](docs/screenshots/winter-mountain.png) |

## Features

**Story**
- Three story chapters: the Frozen Mountain, the Forgotten Shore and the Dark City
- An intro film, storyboard pictures and English voice lines
- An appraisal at the end of the first chapter that grades how you played and gives you a power

**Combat**
- Sword attacks, dodge, lock-on, kick and headbutt
- Six shadow powers: Shadow Step, Blink, Vanish, Flight, Shadow Blades and Nightfall
- Wolves, larvae, skeletons and other creatures with their own moves
- Bosses: the Mountain King, the Tide-Bound Hound, the Drowned Carapace and the Bound Sovereign

**Other**
- Three save slots, inventory, status page and rest points
- Team Battle on two maps, with bots or over a local network

## Controls

| Action | Keyboard and mouse |
|---|---|
| Move / look | WASD / mouse |
| Jump / sprint | Space / hold Left Ctrl or Shift |
| Dodge | Tap Left Shift |
| Attack / lock on | Left mouse / middle mouse or Tab |
| Kick / headbutt | K / H |
| Shadow Step (aspect power) | Q |
| Blink / Vanish | X / Z |
| Flight | V, then Space up, Ctrl down, click to dive |
| Shadow Blades / Nightfall | T / R |
| Interact or rest | F |
| Inventory / status / pause | I / C / Esc |

The basic controls also work with a gamepad. Blink, Vanish, Flight, Shadow Blades and Nightfall are keyboard only.

## Tech stack

| Area | Tools |
|---|---|
| Engine | Unity 6 (6000.6.12f1), Universal Render Pipeline |
| Code | C# |
| Input and camera | Unity Input System, Cinemachine |
| Local network play | C# LAN rooms |
| 3D models and film | Blender |

## Project structure

```
Assets/_Dormant/Scripts/     Game code: player, combat, enemies, story, UI, audio
Assets/_Dormant/Editor/      Tools that build the levels and check the game
Assets/_Dormant/Scenes/      Title, story levels and team maps
Assets/_Dormant/Resources/   Creatures, voices, music and the film
BlenderSource/, BlenderProject/   Blender files and scripts for the models, maps and film
Game/                        The Windows build
docs/                        Screenshots, video and design notes
```

## Open the project in Unity

1. Install [Git LFS](https://git-lfs.com), or use GitHub Desktop, which includes it.
2. Clone this repository. **Download ZIP** may leave out the large files.
3. In Unity Hub, press **Add** and choose the cloned folder. Use Unity **6000.6.12f1**.
4. Open `Assets/_Dormant/Scenes/Title.unity` and press **Play**.

The first time takes a while, because Unity has to import all the files.

See [CREDITS.md](CREDITS.md) for the assets used.

## Team

- **Mohamed Ahmed** ([Mohamed-Ahmed-SWE](https://github.com/Mohamed-Ahmed-SWE)): player and combat, powers, team battle and LAN, Forgotten Shore and Dark City, Mountain King, intro film, Windows build
- **Lizard** ([Lizard-27](https://github.com/Lizard-27)): core systems, save slots, inventory and stats, First Nightmare story, Pale Warden and Fragment
- **marwanhassan6** ([marwanhassan6](https://github.com/marwanhassan6)): Black Mountain and Frozen Citadel maps, Mountain King's Larva
- **Fady Mahrous**: team member
- **Abdelrahman Mahdy**: team member

AI tools helped with parts of the code, models, voices and film.

## License

Copyright (c) 2026 the Dormant team. All rights reserved. You can view the code and play the game, but you may not copy, reuse or redistribute it without written permission. See [LICENSE](LICENSE).

Third-party assets keep their own licenses, listed in [CREDITS.md](CREDITS.md).
