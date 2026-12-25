# Copilot task 2 - Ambient effect scripts for the maps (new files only)

Project: Unity 6 (URP) game "Dormant". Namespace for new code: `Dormant.World`. **Create only NEW files** inside
`Assets/_Dormant/Scripts/World/Ambient/` (create the folder). Do **not** edit any existing script, scene, prefab or asset.
Do not create .meta files (Unity makes them). Each script must compile on its own, with no new packages, using only
`UnityEngine` (and `UnityEngine.Rendering` if needed). Keep every script under ~120 lines, with `[DisallowMultipleComponent]`
and a short summary comment. Use `[SerializeField]` private fields with sensible defaults so a component can be dropped on an
object with no setup.

Write these components:

1. `LightFlicker` - for torches, braziers, candles. Perlin-noise intensity + slight colour shift + tiny position jitter of the light.
   Fields: baseIntensity (auto-read from the Light on Awake), flickerAmount (0.35), speed (6), warmShift.
2. `WaterMotion` - for the sea plane. Scrolls the material's `_BaseMap` offset slowly in two directions and bobs the object's Y by a few
   centimetres with a sine. Fields: scrollA (Vector2), scrollB, bobHeight (0.12), bobSpeed (0.35). Use `Renderer.material`
   (instance), URP property name `_BaseMap` (use `mainTextureOffset` as fallback).
3. `FogPulse` - slowly breathes `RenderSettings.fogDensity` around its starting value (+/- 15 %) and restores it on disable.
4. `FloatingDust` - spawns ONE child `ParticleSystem` by code (no assets): tiny soft white/blue motes drifting slowly in a box around the
   camera, additive particle shader `Universal Render Pipeline/Particles/Unlit` (fallback `Sprites/Default`), 60 particles, very low alpha.
   Fields: boxSize (Vector3 30,12,30), colour, count.
5. `Parallax Clouds` is NOT needed. Instead write `SlowRotate` - rotates an object around an axis at degrees/second (for runes, rings).
6. `AmbientDirector` - one component that, on Awake, adds `FloatingDust` to the main camera if missing and adds `LightFlicker` to every
   Light whose GameObject name contains "Brazier", "Torch" or "Candle" in the scene. Nothing else.

When finished, reply with a table: file name, public fields, and anything you were unsure about. Do not wire them into scenes -
the main developer will do that after review.
