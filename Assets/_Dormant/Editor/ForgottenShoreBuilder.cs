using System.Collections.Generic;
using System.IO;
using Dormant.Audio;
using Dormant.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Dormant.EditorTools
{
    /// <summary>
    /// Menu: Dormant > Build Forgotten Shore.
    /// Builds the second level as a real Unity Terrain: a black-sand beach with a dark sea and coral pillars,
    /// a cliff canyon (the gate), and a hill with the ruined Bright Castle on top. Textures are CC0 Poly Haven
    /// (Assets/_Dormant/Environment/Textures/Source), tinted dark so the sand reads black.
    /// Layout (metres, +Z = north): spawn on the beach (0,-34) -> cliff gate (0,45) -> canyon -> castle hill (0,165).
    /// </summary>
    public static class ForgottenShoreBuilder
    {
        const string ScenePath = "Assets/_Dormant/Scenes/ForgottenShore.unity";
        const string EnvDir = "Assets/_Dormant/Environment";
        const string TexDir = EnvDir + "/Textures";
        const string SrcDir = TexDir + "/Source";
        const string MatDir = EnvDir + "/Materials";
        const string LayerDir = EnvDir + "/Layers";
        const string TerrainAsset = EnvDir + "/ForgottenShore_Terrain.asset";
        const string PostProfile = "Assets/SourceFiles/Settings/Postprocessing Profile.asset";

        const float WorldX = 300f, WorldY = 80f, WorldZ = 360f;
        const float OriginX = -150f, OriginZ = -140f, BaseY = -6f;
        const int HeightRes = 513;
        const int SplatRes = 512;
        const float HillTop = 36f;
        static readonly Vector2 CastleXZ = new Vector2(0f, 165f);

        static System.Random _rnd;
        static float R(float a, float b) => a + (float)_rnd.NextDouble() * (b - a);

        // props never overlap: every placed prop claims a circle (x = world x, y = world z, z = radius)
        static readonly List<Vector3> Taken = new List<Vector3>();
        static void Claim(float x, float z, float r) => Taken.Add(new Vector3(x, z, r));
        static bool Free(float x, float z, float r)
        {
            foreach (var t in Taken)
            {
                float d = r + t.z;
                if ((x - t.x) * (x - t.x) + (z - t.y) * (z - t.y) < d * d) return false;
            }
            return true;
        }

        [MenuItem("Dormant/Open Forgotten Shore")]
        public static void Open()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorApplication.isPlaying = false; return; }
            if (!File.Exists(ScenePath)) { EditorUtility.DisplayDialog("Forgotten Shore", "Not built yet. Use Dormant > Build Forgotten Shore.", "OK"); return; }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Dormant/Build Forgotten Shore")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.isPlaying = false;
                EditorUtility.DisplayDialog("Forgotten Shore", "The game was running, so I stopped it. Choose Dormant > Build Forgotten Shore again.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!Directory.Exists(SrcDir) || Directory.GetFiles(SrcDir, "*.jpg").Length < 5)
            {
                EditorUtility.DisplayDialog("Forgotten Shore", "Missing textures in " + SrcDir, "OK");
                return;
            }

            _rnd = new System.Random(7);
            Taken.Clear();
            Claim(0f, -34f, 10f);      // player spawn
            Claim(0f, 44f, 17f);       // cliff gate
            Claim(0f, 165f, 36f);      // castle
            EnsureFolders();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            try
            {
                EditorUtility.DisplayProgressBar("Forgotten Shore", "Textures", 0.05f);
                // coarse dark-red grit for the shore, slate rock for the cliffs (design guide: avoid monochrome darkness)
                var sand = Layer("Sand", Tint("dense_sand_diff_1k", "sand_red", new Color(0.62f, 0.46f, 0.44f)), 10f, 0.10f);
                var wet = Layer("WetSand", Tint("damp_beach_sand_02_diff_1k", "sand_wet", new Color(0.22f, 0.18f, 0.20f)), 10f, 0.40f);
                var rock = Layer("Rock", Tint("dark_rock_diff_1k", "rock_dark", new Color(0.85f, 0.88f, 0.95f)), 8f, 0.18f);
                var cliff = Layer("Cliff", Tint("dark_rock_02_diff_1k", "cliff_dark", new Color(0.70f, 0.73f, 0.80f)), 10f, 0.15f);

                EditorUtility.DisplayProgressBar("Forgotten Shore", "Terrain", 0.25f);
                BuildTerrain(new[] { sand, wet, rock, cliff });

                EditorUtility.DisplayProgressBar("Forgotten Shore", "Sea, props, castle", 0.6f);
                var level = new GameObject("Level_ForgottenShore").transform;
                BuildSea(level);
                BuildCoral(level);
                BuildBeachRelics(level);
                BuildBoulders(level);
                BuildCliffGate(level);
                BuildCastle(level);
                BuildSoulTree(level);
                BuildAreaTitles(level);
                BuildBoundary(level);

                EditorUtility.DisplayProgressBar("Forgotten Shore", "Lighting, player, systems", 0.85f);
                SetupLighting();
                BuildPlayerAndSystems();
                AddAudioDirector("Music_Suspenseful.ogg");
                AddVolume();
                new GameObject("AmbientDirector").AddComponent<Dormant.World.AmbientDirector>();
                foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    c.clearFlags = CameraClearFlags.Skybox;               // the sky comes from the skybox, never a flat colour
                ForgottenShoreEnemies.PlaceInOpenScene();
                GunCratePlacer.PlaceInOpenScene(save: false);
                StarterBladePlacer.PlaceInOpenScene(save: false);

                EditorSceneManager.SaveScene(scene, ScenePath);
                RegisterInBuildSettings();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            DevFlags.Info("Forgotten Shore", "Built. The scene is open: press Play to walk the shore.\nSpawn: black-sand beach. Walk north to the cliff gate, then up the canyon to the castle on the hill.");
        }

        // ---------------------------------------------------------------------
        // Terrain
        // ---------------------------------------------------------------------

        static float Smooth(float a, float b, float v) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, v));
        static float Noise(float x, float z, float freq, float seed) => Mathf.PerlinNoise((x + seed) * freq, (z + seed) * freq) - 0.5f;

        /// <summary>Terrain height above sea level (the sea plane is at y = 0) at a world position.</summary>
        public static float Height(float x, float z)
        {
            float ax = Mathf.Abs(x);

            // beach: sea floor at -4, shoreline near z = -45, gently rising to the foot of the cliffs
            float beach = Mathf.Lerp(-4f, 0.2f, Smooth(-85f, -45f, z)) + Mathf.Lerp(0f, 1.4f, Smooth(-45f, 30f, z));
            float dunes = (Noise(x, z, 0.025f, 500f) * 2.4f + Noise(x, z, 0.09f, 300f) * 0.5f)
                          * Smooth(-50f, -20f, z) * (1f - Smooth(35f, 50f, z));
            beach += dunes;
            beach = Mathf.Max(beach, Mathf.Lerp(-100f, 0.22f, Smooth(-47f, -43f, z)));   // dry land stays above the waterline: no puddles inland

            // inland: cliff plateau (16 m) with a canyon (the gate) cut through it around x = 0
            float gap = 1f - Smooth(5f, 15f, ax);
            float plateau = 16f * Smooth(35f, 58f, z) + Noise(x, z, 0.05f, 100f) * 3f * Smooth(60f, 80f, z);
            float corridor = 14f * Smooth(48f, 110f, z);
            float inland = Mathf.Lerp(plateau, corridor, gap);
            float h = Mathf.Lerp(beach, inland, Smooth(30f, 45f, z));

            // the hill with a flat summit for the castle
            float d = Vector2.Distance(new Vector2(x, z), CastleXZ);
            float hill = 1f - Smooth(26f, 75f, d);
            float face = Noise(x, z, 0.07f, 40f) * 4f * hill * Smooth(26f, 40f, d);
            h = Mathf.Lerp(h, HillTop, hill) + face;

            // the Nightmare ends in cliffs on the sides and in the north
            float edge = Mathf.Max(Smooth(115f, 146f, ax), Smooth(195f, 218f, z));
            return h + edge * 26f;
        }

        static void BuildTerrain(TerrainLayer[] layers)
        {
            var data = MakeTerrainData(layers);
            AssetDatabase.DeleteAsset(TerrainAsset);
            AssetDatabase.CreateAsset(data, TerrainAsset);
            var go = Terrain.CreateTerrainGameObject(data);
            go.name = "Terrain_ForgottenShore";
            go.transform.position = new Vector3(OriginX, BaseY, OriginZ);
            go.isStatic = true;
        }

        /// <summary>
        /// The terrain file is binary. An old .gitattributes rule (*.asset = text, LF) rewrote its bytes in git and broke it
        /// ("Unknown error occurred while loading ForgottenShore_Terrain.asset", the player fell through the world).
        /// This rebuilds the data from the same height function and re-attaches it to the Terrain already in the shore scene.
        /// </summary>
        [MenuItem("Dormant/Repair Shore Terrain Asset")]
        public static void RepairTerrainAsset()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorApplication.isPlaying = false; return; }
            EditorSceneManager.OpenScene(ScenePath);
            var terrain = Object.FindAnyObjectByType<Terrain>();
            if (terrain == null) { Debug.LogError("[Dormant] No Terrain in the Forgotten Shore scene."); return; }

            var sand = Layer("Sand", Tint("dense_sand_diff_1k", "sand_red", new Color(0.62f, 0.46f, 0.44f)), 10f, 0.10f);
            var wet = Layer("WetSand", Tint("damp_beach_sand_02_diff_1k", "sand_wet", new Color(0.22f, 0.18f, 0.20f)), 10f, 0.40f);
            var rock = Layer("Rock", Tint("dark_rock_diff_1k", "rock_dark", new Color(0.85f, 0.88f, 0.95f)), 8f, 0.18f);
            var cliff = Layer("Cliff", Tint("dark_rock_02_diff_1k", "cliff_dark", new Color(0.70f, 0.73f, 0.80f)), 10f, 0.15f);
            var data = MakeTerrainData(new[] { sand, wet, rock, cliff });

            AssetDatabase.DeleteAsset(TerrainAsset);
            AssetDatabase.CreateAsset(data, TerrainAsset);
            terrain.terrainData = data;
            var col = terrain.GetComponent<TerrainCollider>();
            if (col != null) col.terrainData = data;
            EditorUtility.SetDirty(terrain);
            EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
            EditorSceneManager.SaveScene(terrain.gameObject.scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[Dormant] Forgotten Shore terrain asset rebuilt and re-attached.");
        }

        static TerrainData MakeTerrainData(TerrainLayer[] layers)
        {
            var data = new TerrainData { heightmapResolution = HeightRes, size = new Vector3(WorldX, WorldY, WorldZ) };

            var hm = new float[HeightRes, HeightRes];
            for (int zi = 0; zi < HeightRes; zi++)
                for (int xi = 0; xi < HeightRes; xi++)
                {
                    float x = OriginX + xi / (float)(HeightRes - 1) * WorldX;
                    float z = OriginZ + zi / (float)(HeightRes - 1) * WorldZ;
                    hm[zi, xi] = Mathf.Clamp01((Height(x, z) - BaseY) / WorldY);
                }
            data.SetHeights(0, 0, hm);

            data.terrainLayers = layers;
            data.alphamapResolution = SplatRes;
            var maps = new float[SplatRes, SplatRes, 4];
            for (int zi = 0; zi < SplatRes; zi++)
                for (int xi = 0; xi < SplatRes; xi++)
                {
                    float x = OriginX + (xi + 0.5f) / SplatRes * WorldX;
                    float z = OriginZ + (zi + 0.5f) / SplatRes * WorldZ;
                    float h = Height(x, z);
                    float dx = (Height(x + 1.5f, z) - Height(x - 1.5f, z)) / 3f;
                    float dz = (Height(x, z + 1.5f) - Height(x, z - 1.5f)) / 3f;
                    float slope = Mathf.Atan(Mathf.Sqrt(dx * dx + dz * dz)) * Mathf.Rad2Deg;

                    float cliffW = Smooth(26f, 38f, slope);
                    float wetW = (1f - Smooth(0.2f, 1.1f, h)) * (1f - cliffW);
                    float rockW = Smooth(11f, 15f, h) * (1f - cliffW);
                    float sandW = Mathf.Max(0f, 1f - cliffW - wetW - rockW);
                    float sum = sandW + wetW + rockW + cliffW;
                    maps[zi, xi, 0] = sandW / sum;
                    maps[zi, xi, 1] = wetW / sum;
                    maps[zi, xi, 2] = rockW / sum;
                    maps[zi, xi, 3] = cliffW / sum;
                }
            data.SetAlphamaps(0, 0, maps);
            return data;
        }

        // ---------------------------------------------------------------------
        // Props
        // ---------------------------------------------------------------------

        static void BuildSea(Transform parent)
        {
            var sea = GameObject.CreatePrimitive(PrimitiveType.Plane);
            sea.name = "Sea";
            sea.transform.SetParent(parent);
            // the sea only covers the water side (z < -42); dry land never has water showing through it
            sea.transform.position = new Vector3(0f, 0f, -292f);
            sea.transform.localScale = new Vector3(60f, 1f, 50f);   // 600 x 500 m
            Object.DestroyImmediate(sea.GetComponent<Collider>());
            var mr = sea.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.sharedMaterial = SeaMaterial();
            sea.AddComponent<Dormant.World.WaterSurface>();   // wading, ripples, splash and wave sounds
        }

        static void BuildCoral(Transform parent)
        {
            var root = new GameObject("CoralPillars").transform;
            root.SetParent(parent);
            // the novel's crimson coral blades: tall, thin, jagged slabs that lean in clusters
            var coral = Mat("CoralCrimson", new Color(0.30f, 0.035f, 0.05f), null, 1f, 0.45f, new Color(0.34f, 0.015f, 0.025f));

            int placed = 0, tries = 0;
            while (placed < 30 && tries++ < 600)
            {
                float x = R(-100f, 100f), z = R(-98f, 14f);
                float h = Height(x, z);
                if (h < -3.2f || h > 2.8f) continue;                       // shallows and the beach only
                if (!Free(x, z, 3.2f)) continue;
                placed++;
                Claim(x, z, 3.2f);

                int blades = Mathf.RoundToInt(R(4f, 8f));
                for (int i = 0; i < blades; i++)
                {
                    float a = R(0f, 360f) * Mathf.Deg2Rad, d = R(0f, 1.9f);
                    float ox = Mathf.Cos(a) * d, oz = Mathf.Sin(a) * d;
                    float bh = R(2.6f, 7.5f) * (1f - d / 4.5f), w = R(0.28f, 0.6f), len = R(1.1f, 2.4f);
                    var blade = Prim(PrimitiveType.Cube, "CoralBlade", root,
                        new Vector3(x + ox, Height(x + ox, z + oz) + bh * 0.5f - 0.5f, z + oz), new Vector3(w, bh, len), coral);
                    blade.transform.rotation = Quaternion.Euler(R(-11f, 11f), R(0f, 360f), R(-15f, 15f));
                }
            }
        }

        /// <summary>The Soul Tree of the Ashen Barrow: a huge black-barked tree crowned with blood-red leaves (novel, Chapter 61).</summary>
        static void BuildSoulTree(Transform parent)
        {
            var root = new GameObject("SoulTree").transform;
            root.SetParent(parent);
            var bark = Mat("SoulTreeBark", new Color(0.06f, 0.05f, 0.06f), null, 1f, 0.15f, null);
            var leaves = Mat("SoulTreeLeaves", new Color(0.42f, 0.03f, 0.05f), null, 1f, 0.3f, new Color(0.9f, 0.05f, 0.08f));
            float x = 24f, z = 118f, y = Height(x, z) - 1.5f;
            Claim(x, z, 6f);

            Prim(PrimitiveType.Cylinder, "Trunk", root, new Vector3(x, y + 5f, z), new Vector3(3.2f, 5f, 3.2f), bark);
            Prim(PrimitiveType.Cylinder, "TrunkUpper", root, new Vector3(x, y + 13f, z), new Vector3(2.2f, 4f, 2.2f), bark);
            for (int i = 0; i < 7; i++)
            {
                float a = i / 7f * 360f + R(-15f, 15f);
                var br = Prim(PrimitiveType.Cylinder, "Branch", root, new Vector3(x, y + 15f, z), new Vector3(0.7f, 4.5f, 0.7f), bark);
                br.transform.rotation = Quaternion.Euler(0f, a, 55f);
                br.transform.position += br.transform.up * 3.4f;
                var crown = Prim(PrimitiveType.Sphere, "Crown", root, br.transform.position + br.transform.up * 3.6f,
                    new Vector3(R(6f, 8.5f), R(3.2f, 4.4f), R(6f, 8.5f)), leaves);
            }
            Prim(PrimitiveType.Sphere, "CrownTop", root, new Vector3(x, y + 22f, z), new Vector3(10f, 5f, 10f), leaves);

            var l = new GameObject("SoulTreeGlow").AddComponent<Light>();
            l.transform.SetParent(root, false);
            l.transform.position = new Vector3(x, y + 19f, z);
            l.type = LightType.Point;
            l.color = new Color(1f, 0.15f, 0.12f);
            l.intensity = 9f;
            l.range = 38f;
            l.shadows = LightShadows.None;
        }

        // ---------------------------------------------------------------------
        // Beach relics from the design guide: rib-like rocks, ship timbers, stiff ropes
        // ---------------------------------------------------------------------

        static void BuildBeachRelics(Transform parent)
        {
            var root = new GameObject("BeachRelics").transform;
            root.SetParent(parent);
            var bone = Mat("Bone", new Color(0.72f, 0.69f, 0.60f), null, 1f, 0.25f, null);
            var timber = Mat("ShipTimber", new Color(0.20f, 0.13f, 0.10f), null, 1f, 0.1f, null);
            var rope = Mat("Rope", new Color(0.34f, 0.28f, 0.20f), null, 1f, 0.05f, null);

            foreach (var c in new[] { new Vector2(46f, -22f), new Vector2(-54f, 8f), new Vector2(-16f, 30f) })
            {
                if (!Spot(c.x, c.y, 11f, out float x, out float z)) continue;
                Claim(x, z, 9f);
                var cage = new GameObject("RibCage").transform;
                cage.SetParent(root);
                var rot = Quaternion.Euler(0f, R(-35f, 35f), 0f);
                var origin = new Vector3(x, Height(x, z), z);
                for (int i = 0; i < 6; i++)
                {
                    float k = Mathf.Abs(i - 2.5f);
                    Arc(cage, origin, rot, (i - 2.5f) * 3.1f, 4.4f * (1f - k * 0.13f), 0.42f, bone, -78f, 78f);
                }
                Prim(PrimitiveType.Capsule, "Spine", cage, origin + rot * new Vector3(0f, 0.15f, 0f), new Vector3(0.6f, 9.5f, 0.6f), bone)
                    .transform.rotation = rot * Quaternion.Euler(0f, 0f, 90f);
            }

            foreach (var c in new[] { new Vector2(-34f, -46f), new Vector2(58f, -40f) })
            {
                if (!Spot(c.x, c.y, 9f, out float x, out float z)) continue;
                Claim(x, z, 8f);
                var wreck = new GameObject("Shipwreck").transform;
                wreck.SetParent(root);
                var rot = Quaternion.Euler(0f, R(0f, 360f), 0f);
                var origin = new Vector3(x, Height(x, z) - 0.2f, z);
                for (int i = 0; i < 6; i++)
                {
                    float k = Mathf.Abs(i - 2.5f);
                    Arc(wreck, origin, rot, (i - 2.5f) * 2.2f, 3.5f * (1f - k * 0.12f), 0.5f, timber, -72f, i % 2 == 0 ? 72f : 40f);
                }
                Prim(PrimitiveType.Cube, "Keel", wreck, origin + rot * new Vector3(0f, 0.25f, 0f), new Vector3(0.6f, 0.5f, 13f), timber)
                    .transform.rotation = rot * Quaternion.Euler(0f, 90f, 0f);
                var mast = Prim(PrimitiveType.Cylinder, "BrokenMast", wreck, origin + rot * new Vector3(R(-2f, 2f), 1.2f, 6.5f), new Vector3(0.38f, 4.2f, 0.38f), timber);
                mast.transform.rotation = rot * Quaternion.Euler(78f, R(-20f, 20f), 0f);
                for (int i = 0; i < 4; i++)
                {
                    float px = x + R(-6f, 6f), pz = z + R(-6f, 6f);
                    Prim(PrimitiveType.Cube, "Plank", wreck, new Vector3(px, Height(px, pz) + 0.12f, pz), new Vector3(R(2.4f, 4.4f), 0.16f, 0.46f), timber)
                        .transform.rotation = Quaternion.Euler(R(-4f, 4f), R(0f, 360f), R(-4f, 4f));
                }
                for (int i = 0; i < 2; i++)
                {
                    float px = x + R(-5f, 5f), pz = z + R(-5f, 5f);
                    Prim(PrimitiveType.Cylinder, "StiffRope", wreck, new Vector3(px, Height(px, pz) + 0.1f, pz), new Vector3(0.09f, R(1.2f, 2.0f), 0.09f), rope)
                        .transform.rotation = Quaternion.Euler(0f, R(0f, 360f), 90f);
                }
            }
        }

        /// <summary>First free place near (x, z) on dry land.</summary>
        static bool Spot(float x, float z, float r, out float ox, out float oz)
        {
            for (int i = 0; i < 16; i++)
            {
                ox = x + (i == 0 ? 0f : R(-14f, 14f));
                oz = z + (i == 0 ? 0f : R(-14f, 14f));
                if (Height(ox, oz) > -0.2f && Free(ox, oz, r)) return true;
            }
            ox = x; oz = z;
            return false;
        }

        /// <summary>A curved bar (a rib, a ship frame) built from capsule segments, standing in the plane across the row direction.</summary>
        static void Arc(Transform parent, Vector3 origin, Quaternion rot, float lx, float r, float thick, Material mat, float a0, float a1)
        {
            const int seg = 7;
            Vector3 prev = Vector3.zero;
            for (int j = 0; j <= seg; j++)
            {
                float a = Mathf.Lerp(a0, a1, j / (float)seg) * Mathf.Deg2Rad;
                var p = origin + rot * new Vector3(lx, r * Mathf.Cos(a) * 0.95f - 0.5f, r * Mathf.Sin(a));
                if (j > 0)
                {
                    float len = (p - prev).magnitude;
                    var s = Prim(PrimitiveType.Capsule, "Rib", parent, (p + prev) * 0.5f, new Vector3(thick, len * 0.5f + thick * 0.4f, thick), mat);
                    s.transform.up = (p - prev).normalized;
                }
                prev = p;
            }
        }

        // ---------------------------------------------------------------------
        // Place names (novel locations) shown as the player arrives
        // ---------------------------------------------------------------------

        static void BuildAreaTitles(Transform parent)
        {
            var root = new GameObject("AreaTitles").transform;
            root.SetParent(parent);
            Zone(root, "The Cliff Gate", "The only way into the Dark City", 0f, 44f, 22f);
            Zone(root, "The Crimson Labyrinth", "A sea of coral blades", 0f, 88f, 26f);
            Zone(root, "The Ashen Barrow", "Beneath the Soul Tree", 24f, 118f, 20f);
            Zone(root, "The Dark City", "Where the Bright Castle fell", 0f, 165f, 42f);
        }

        static void Zone(Transform parent, string title, string subtitle, float x, float z, float radius)
        {
            var go = new GameObject("Zone_" + title);
            go.transform.SetParent(parent);
            go.transform.position = new Vector3(x, Height(x, z), z);
            var t = go.AddComponent<Dormant.World.AreaTitleTrigger>();
            t.title = title;
            t.subtitle = subtitle;
            t.radius = radius;
        }

        static void BuildBoulders(Transform parent)
        {
            var root = new GameObject("Boulders").transform;
            root.SetParent(parent);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(SrcDir + "/dark_rock_diff_1k.jpg");
            var rockMat = Mat("Boulder", new Color(0.85f, 0.88f, 0.95f), tex, 2f, 0.2f, null);

            int placed = 0, tries = 0;
            while (placed < 46 && tries++ < 500)
            {
                float x = R(-110f, 110f), z = R(-60f, 48f);
                if (Mathf.Abs(x) < 7f && z > 30f) continue;                // keep the gate open
                float h = Height(x, z);
                if (h < -0.3f) continue;
                var s = new Vector3(R(1.6f, 4.6f), R(1.0f, 2.8f), R(1.6f, 4.6f));
                float br = Mathf.Max(s.x, s.z) * 0.55f;
                if (!Free(x, z, br)) continue;
                placed++;
                Claim(x, z, br);
                var b = Prim(PrimitiveType.Sphere, "Boulder", root, new Vector3(x, h + s.y * 0.25f, z), s, rockMat);
                b.transform.rotation = Quaternion.Euler(R(-12f, 12f), R(0f, 360f), R(-12f, 12f));
            }
        }

        static void BuildCliffGate(Transform parent)
        {
            var root = new GameObject("CliffGate").transform;
            root.SetParent(parent);
            var stone = StoneMaterial();
            float z = 44f;
            foreach (float sx in new[] { -1f, 1f })
            {
                float x = sx * 11.5f;
                float gy = Mathf.Min(Height(x - 2f, z), Height(x + 2f, z)) - 2f;
                var p = Prim(PrimitiveType.Cube, "GatePillar", root, new Vector3(x, gy + 11f, z), new Vector3(4f, 22f, 4.5f), stone);
                p.transform.rotation = Quaternion.Euler(0f, 0f, -sx * 3f);
                Brazier(root, new Vector3(sx * 8.8f, Height(sx * 8.8f, z - 3f) + 1.1f, z - 3f));
            }
            float ly = Height(0f, z) + 19f;
            var lintel = Prim(PrimitiveType.Cube, "BrokenLintel", root, new Vector3(-7.5f, ly, z), new Vector3(10f, 2.2f, 4f), stone);
            lintel.transform.rotation = Quaternion.Euler(0f, 0f, 7f);
        }

        static void BuildCastle(Transform parent)
        {
            var root = new GameObject("BrightCastle_Ruins").transform;
            root.SetParent(parent);
            var stone = StoneMaterial();
            float cx = CastleXZ.x, cz = CastleXZ.y, y0 = HillTop - 2f;

            // curtain wall: (centre x, centre z, length, height, axisX) - broken pieces with gaps
            var walls = new (float x, float z, float len, float h, bool alongX)[]
            {
                (-14f, -22f, 16f, 8.0f, true), (14f, -22f, 16f, 6.5f, true),     // south, gate gap in the middle
                (-13f, 22f, 18f, 9.0f, true), (14f, 22f, 16f, 3.5f, true),        // north, breached
                (-22f, -12f, 20f, 7.0f, false), (-22f, 14f, 20f, 9.5f, false),    // west
                (22f, -9f, 26f, 5.0f, false), (22f, 17f, 10f, 8.0f, false),       // east
            };
            foreach (var w in walls)
            {
                var size = w.alongX ? new Vector3(w.len, w.h + 2f, 2.2f) : new Vector3(2.2f, w.h + 2f, w.len);
                Prim(PrimitiveType.Cube, "Wall", root, new Vector3(cx + w.x, y0 + (w.h + 2f) * 0.5f, cz + w.z), size, stone);
            }

            // corner towers
            float[] th = { 15f, 10f, 17f, 7f };
            var corners = new[] { new Vector2(-22f, -22f), new Vector2(22f, -22f), new Vector2(-22f, 22f), new Vector2(22f, 22f) };
            for (int i = 0; i < 4; i++)
                Prim(PrimitiveType.Cylinder, "Tower", root, new Vector3(cx + corners[i].x, y0 + (th[i] + 2f) * 0.5f, cz + corners[i].y),
                    new Vector3(7f, (th[i] + 2f) * 0.5f, 7f), stone);

            // the keep
            Prim(PrimitiveType.Cube, "Keep", root, new Vector3(cx, y0 + 9f, cz + 9f), new Vector3(16f, 18f, 14f), stone);
            Prim(PrimitiveType.Cube, "KeepTop", root, new Vector3(cx + 3f, y0 + 20f, cz + 9f), new Vector3(8f, 5f, 10f), stone);

            // gate pillars and a fallen lintel
            foreach (float sx in new[] { -1f, 1f })
            {
                Prim(PrimitiveType.Cube, "CastleGatePillar", root, new Vector3(cx + sx * 7f, y0 + 6f, cz - 22f), new Vector3(3f, 12f, 3f), stone);
                Brazier(root, new Vector3(cx + sx * 4.6f, HillTop + 1.1f, cz - 24f));
            }
            var lintel = Prim(PrimitiveType.Cube, "CastleLintel", root, new Vector3(cx - 3.5f, y0 + 12.5f, cz - 22f), new Vector3(9f, 1.8f, 3f), stone);
            lintel.transform.rotation = Quaternion.Euler(0f, 0f, 6f);

            // rubble inside the walls
            int rubble = 0, rt = 0;
            while (rubble < 18 && rt++ < 300)
            {
                float rx = R(-18f, 18f), rz = R(-18f, 8f);
                if (Mathf.Abs(rx) < 11f && rz > 0f) continue;                                              // inside the keep
                if (Mathf.Abs(Mathf.Abs(rx) - 22f) < 5f && Mathf.Abs(Mathf.Abs(rz) - 22f) < 5f) continue;  // under a tower
                rubble++;
                var s = new Vector3(R(0.8f, 2.4f), R(0.6f, 1.6f), R(0.8f, 2.4f));
                var b = Prim(PrimitiveType.Cube, "Rubble", root, new Vector3(cx + rx, HillTop + s.y * 0.3f, cz + rz), s, stone);
                b.transform.rotation = Quaternion.Euler(R(-15f, 15f), R(0f, 360f), R(-15f, 15f));
            }
        }

        static void BuildBoundary(Transform parent)
        {
            // invisible wall far out in the sea so the player cannot wade off the map
            var wall = new GameObject("SeaBoundary", typeof(BoxCollider));
            wall.transform.SetParent(parent);
            wall.transform.position = new Vector3(0f, 10f, -100f);
            wall.GetComponent<BoxCollider>().size = new Vector3(320f, 40f, 2f);
        }

        static void Brazier(Transform parent, Vector3 pos)
        {
            var glow = Mat("BrazierGlow", new Color(1f, 0.55f, 0.2f), null, 1f, 0.2f, new Color(2.2f, 0.9f, 0.3f));
            var b = Prim(PrimitiveType.Sphere, "Brazier", parent, pos, new Vector3(0.7f, 0.5f, 0.7f), glow);
            var l = new GameObject("BrazierLight").AddComponent<Light>();
            l.transform.SetParent(b.transform, false);
            l.transform.localPosition = new Vector3(0f, 1.2f, 0f);
            l.type = LightType.Point;
            l.color = new Color(1f, 0.6f, 0.28f);
            l.intensity = 6f;
            l.range = 20f;
            l.shadows = LightShadows.None;
        }

        static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.isStatic = true;
            return go;
        }

        // ---------------------------------------------------------------------
        // Player, systems, lighting
        // ---------------------------------------------------------------------

        static void BuildPlayerAndSystems()
        {
            var spawn = new GameObject("PlayerSpawn").transform;
            spawn.position = new Vector3(0f, Height(0f, -34f) + 0.15f, -34f);
            spawn.rotation = Quaternion.identity;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Dormant/Prefabs/PlayerPaladin.prefab");
            if (prefab == null) prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Dormant/Prefabs/Player.prefab");
            GameObject body = null;
            if (prefab != null)
            {
                var player = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                body = player.GetComponentInChildren<StarterAssets.ThirdPersonController>(true).gameObject;
                body.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
            }
            else Debug.LogWarning("[Dormant] No player prefab found - run Dormant > Build Week 1 Scenes once first.");

            var systems = new GameObject("_Systems");
            var hudGo = new GameObject("HUD", typeof(PlayerHUD));
            hudGo.transform.SetParent(systems.transform);
            var mgrGo = new GameObject("GameplayManager", typeof(GameplayManager));
            mgrGo.transform.SetParent(systems.transform);
            var so = new SerializedObject(mgrGo.GetComponent<GameplayManager>());
            SetString(so, "areaName", "The Forgotten Shore");
            SetString(so, "areaSubtitle", "Where the Nightmare begins");
            SetRef(so, "playerSpawn", spawn);
            SetRef(so, "player", body);
            SetRef(so, "hud", hudGo.GetComponent<PlayerHUD>());
            so.ApplyModifiedPropertiesWithoutUndo();

            new GameObject("HotbarUI", typeof(HotbarUI)).transform.SetParent(systems.transform);
            new GameObject("InventoryUI", typeof(InventoryUI)).transform.SetParent(systems.transform);
            new GameObject("StatusRunesUI", typeof(StatusRunesUI)).transform.SetParent(systems.transform);
        }

        static void SetString(SerializedObject so, string prop, string value)
        {
            var p = so.FindProperty(prop);
            if (p != null) p.stringValue = value;
        }

        static void SetRef(SerializedObject so, string prop, Object value)
        {
            var p = so.FindProperty(prop);
            if (p != null) p.objectReferenceValue = value;
        }

        static void SetupLighting()
        {
            var moon = new GameObject("Moonlight", typeof(Light)).GetComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.58f, 0.68f, 0.92f);
            moon.intensity = 2.2f;
            moon.shadows = LightShadows.Soft;
            moon.transform.rotation = Quaternion.Euler(38f, -35f, 0f);
            RenderSettings.sun = moon;

            RenderSettings.skybox = SkyMaterial();
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.46f, 0.50f, 0.58f);
            RenderSettings.ambientEquatorColor = new Color(0.32f, 0.35f, 0.40f);
            RenderSettings.ambientGroundColor = new Color(0.12f, 0.13f, 0.15f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0065f;
            RenderSettings.fogColor = new Color(0.20f, 0.22f, 0.26f);     // grey haze that the far land fades into
        }

        /// <summary>A somber grey-teal dusk sky (the novel: "somber grey sky"), no sun disc.</summary>
        static Material SkyMaterial()
        {
            string path = $"{MatDir}/ForgottenShore_Sky.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Skybox/Procedural"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_SkyTint", new Color(0.56f, 0.60f, 0.66f));
            mat.SetColor("_GroundColor", new Color(0.20f, 0.21f, 0.24f));
            mat.SetFloat("_Exposure", 1.1f);
            mat.SetFloat("_AtmosphereThickness", 0.8f);
            mat.SetFloat("_SunDisk", 0f);
            mat.DisableKeyword("_SUNDISK_SIMPLE");
            mat.DisableKeyword("_SUNDISK_HIGH_QUALITY");
            mat.EnableKeyword("_SUNDISK_NONE");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void AddVolume()
        {
            var source = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostProfile);
            if (source == null) return;

            // The shared profile has contrast 44, which crushes a night scene to black. The shore gets its own copy with a softer grade.
            string path = EnvDir + "/ForgottenShore_Post.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CopyAsset(PostProfile, path);
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null) return;
            if (profile.TryGet(out UnityEngine.Rendering.Universal.ColorAdjustments grade))
            {
                grade.contrast.Override(8f);
                grade.postExposure.Override(0.75f);
            }
            EditorUtility.SetDirty(profile);

            var vol = new GameObject("Global Volume", typeof(Volume)).GetComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
        }

        static void AddAudioDirector(string musicFile)
        {
            var go = new GameObject("SceneAudioDirector");
            var director = go.AddComponent<SceneAudioDirector>();
            var so = new SerializedObject(director);
            // no ambientLoop here: SFX_AmbienceClose is the chapel's cave drip ("tap tap"). The shore's wind and surf come from WaterSurface.
            SetRef(so, "musicLoop", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SourceFiles/SoundFX/" + musicFile));
            SetRef(so, "uiClick", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SourceFiles/SoundFX/SFX_PositiveSound01.ogg"));
            var amb = so.FindProperty("ambientVolume"); if (amb != null) amb.floatValue = 0.16f;
            var mus = so.FindProperty("musicVolume"); if (mus != null) mus.floatValue = 0.12f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void RegisterInBuildSettings()
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!list.Exists(s => s.path == ScenePath)) list.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        // ---------------------------------------------------------------------
        // Assets: folders, tinted textures, layers, materials
        // ---------------------------------------------------------------------

        static void EnsureFolders()
        {
            foreach (var dir in new[] { EnvDir, TexDir, MatDir, LayerDir })
                if (!AssetDatabase.IsValidFolder(dir))
                {
                    string parent = Path.GetDirectoryName(dir).Replace('\\', '/');
                    AssetDatabase.CreateFolder(parent, Path.GetFileName(dir));
                }
        }

        /// <summary>Reads a Poly Haven jpg, multiplies it by a colour (makes black sand from beige sand) and saves a png.</summary>
        static Texture2D Tint(string sourceName, string outName, Color tint)
        {
            string dst = $"{TexDir}/{outName}.png";
            if (!File.Exists(Path.GetFullPath(dst)))
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                ImageConversion.LoadImage(tex, File.ReadAllBytes(Path.GetFullPath($"{SrcDir}/{sourceName}.jpg")));
                var px = tex.GetPixels32();
                for (int i = 0; i < px.Length; i++)
                {
                    px[i].r = (byte)Mathf.Clamp(px[i].r * tint.r, 0f, 255f);
                    px[i].g = (byte)Mathf.Clamp(px[i].g * tint.g, 0f, 255f);
                    px[i].b = (byte)Mathf.Clamp(px[i].b * tint.b, 0f, 255f);
                }
                tex.SetPixels32(px);
                File.WriteAllBytes(Path.GetFullPath(dst), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(dst);
                var imp = (TextureImporter)AssetImporter.GetAtPath(dst);
                imp.anisoLevel = 8;
                imp.mipmapEnabled = true;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(dst);
        }

        static TerrainLayer Layer(string name, Texture2D diffuse, float tile, float smoothness)
        {
            string path = $"{LayerDir}/{name}.terrainlayer";
            var l = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (l == null)
            {
                l = new TerrainLayer();
                AssetDatabase.CreateAsset(l, path);
            }
            l.diffuseTexture = diffuse;
            l.tileSize = new Vector2(tile, tile);
            l.smoothness = smoothness;
            l.metallic = 0f;
            EditorUtility.SetDirty(l);
            return l;
        }

        static Material StoneMaterial()
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(SrcDir + "/castle_wall_slates_diff_1k.jpg");
            return Mat("CastleStone", new Color(0.50f, 0.52f, 0.57f), tex, 3f, 0.12f, null);
        }

        static Material Mat(string name, Color color, Texture2D tex, float tiling, float smooth, Color? emission)
        {
            string path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            if (tex != null)
            {
                mat.SetTexture("_BaseMap", tex);
                mat.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
            }
            mat.SetFloat("_Smoothness", smooth);
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material SeaMaterial()
        {
            string path = $"{MatDir}/Sea.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            var water = Shader.Find("Dormant/Water");
            if (water != null)
            {
                // custom dark-sea shader (swell normals, fresnel, glints, fog) on its own clean material
                string wp = $"{MatDir}/SeaWater.mat";
                var wm = AssetDatabase.LoadAssetAtPath<Material>(wp);
                if (wm == null)
                {
                    wm = new Material(water);
                    AssetDatabase.CreateAsset(wm, wp);
                }
                wm.renderQueue = (int)RenderQueue.Transparent;
                EditorUtility.SetDirty(wm);
                return wm;
            }
            mat.SetFloat("_Surface", 1f);                 // transparent
            mat.SetFloat("_Blend", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetColor("_BaseColor", new Color(0.02f, 0.07f, 0.09f, 0.82f));
            mat.SetFloat("_Smoothness", 0.95f);
            mat.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
