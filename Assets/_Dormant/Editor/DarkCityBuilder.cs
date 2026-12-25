using System.Collections.Generic;
using System.IO;
using Dormant.Audio;
using Dormant.UI;
using Dormant.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Dormant.EditorTools
{
    /// <summary>
    /// Menu: Dormant > Dark City > Build.  Chapter 3, "The Dark City": a huge abandoned gothic city under a blood-red moon.
    /// Layout (metres, +Z = north): arrival plaza (0,-115) -> Silent Streets (main street x -9..9, z -100..60) with the old house
    /// where the Slave is first glimpsed -> district gate (z 62) -> road to the core (z 70..100) -> the Central Square
    /// (circle centred (0,142), r 44) -> the cathedral at z 186 whose door is the exit, guarded by The Bound Sovereign.
    /// Buildings are generated meshes (walls, cornices, pointed windows, gable/spire roofs, damage) using CC0 Poly Haven textures.
    /// </summary>
    public static class DarkCityBuilder
    {
        const string ScenePath = "Assets/_Dormant/Scenes/DarkCity.unity";
        const string EnvDir = "Assets/_Dormant/Environment";
        const string Dir = EnvDir + "/DarkCity";
        const string TexDir = Dir + "/Textures";
        const string MatDir = Dir + "/Materials";
        const string SrcDir = EnvDir + "/Textures/Source";
        const string ModelDir = EnvDir + "/PolyHaven/Models";
        const string TerrainAsset = Dir + "/DarkCity_Terrain.asset";
        const string PostProfile = "Assets/SourceFiles/Settings/Postprocessing Profile.asset";

        const float WorldX = 340f, WorldY = 60f, WorldZ = 420f;
        const float OriginX = -170f, OriginZ = -155f, BaseY = -2f;
        const int HeightRes = 513, SplatRes = 1024;
        static readonly Vector2 Square = new Vector2(0f, 142f);
        const float SquareR = 44f;
        const float CathedralFrontZ = 186f;

        static System.Random _rnd;
        static float R(float a, float b) => a + (float)_rnd.NextDouble() * (b - a);
        static bool Chance(float p) => _rnd.NextDouble() < p;

        // materials
        static Material _brick, _brickRed, _trim, _roof, _wood, _paneDark, _paneLit, _iron, _rubble, _cloth, _rune, _glow, _purple;

        // ---------------------------------------------------------------------
        // Menu
        // ---------------------------------------------------------------------

        [MenuItem("Dormant/Dark City/Open")]
        public static void Open()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorApplication.isPlaying = false; return; }
            if (File.Exists(ScenePath) && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Dormant/Dark City/Build")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorApplication.isPlaying = false; return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            _rnd = new System.Random(33);
            EnsureFolders();
            AssetDatabase.Refresh();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            try
            {
                EditorUtility.DisplayProgressBar("Dark City", "Materials and terrain", 0.05f);
                MakeMaterials();
                BuildTerrain();

                var level = new GameObject("Level_DarkCity").transform;
                EditorUtility.DisplayProgressBar("Dark City", "Streets", 0.3f);
                var streets = Group(level, "Buildings_Streets");
                Debug.Log("[DarkCity] > BuildStreetRows");
                BuildStreetRows(streets);
                Debug.Log("[DarkCity] > BuildOldHouse");
                BuildOldHouse(streets);
                Debug.Log("[DarkCity] > BuildDistrictGate");
                BuildDistrictGate(streets);
                EditorUtility.DisplayProgressBar("Dark City", "Square and cathedral", 0.5f);
                var sq = Group(level, "Buildings_Square");
                Debug.Log("[DarkCity] > BuildSquareRing");
                BuildSquareRing(sq);
                Debug.Log("[DarkCity] > BuildCathedral");
                BuildCathedral(sq);
                Debug.Log("[DarkCity] > BuildSkyline");
                BuildSkyline(Group(level, "Skyline"));
                EditorUtility.DisplayProgressBar("Dark City", "Props", 0.7f);
                var props = Group(level, "Props");
                Debug.Log("[DarkCity] > BuildLamps");
                BuildLamps(props);
                Debug.Log("[DarkCity] > BuildDebris");
                BuildDebris(props);
                Debug.Log("[DarkCity] > BuildSquareProps");
                BuildSquareProps(props);
                Debug.Log("[DarkCity] > BuildRunes");
                BuildRunes(props);
                Debug.Log("[DarkCity] > BuildBanners");
                BuildBanners(props);
                Debug.Log("[DarkCity] > BuildBoundary");
                BuildBoundary(level);
                Debug.Log("[DarkCity] > BuildAreaTitles");
                BuildAreaTitles(level);
                Debug.Log("[DarkCity] > BuildMist");
                BuildMist(level);

                EditorUtility.DisplayProgressBar("Dark City", "Lighting, player, enemies", 0.88f);
                Debug.Log("[DarkCity] > SetupLighting");
                SetupLighting();
                Debug.Log("[DarkCity] > BuildPlayerAndSystems");
                BuildPlayerAndSystems();
                AddAudioDirector();
                Debug.Log("[DarkCity] > AddVolume");
                AddVolume();
                new GameObject("AmbientDirector").AddComponent<AmbientDirector>();
                foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    c.clearFlags = CameraClearFlags.Skybox;
                Debug.Log("[DarkCity] > BuildExitAndPortal");
                BuildExitAndPortal(level);
                Debug.Log("[DarkCity] > BuildSlaveGlimpses");
                BuildSlaveGlimpses(level);
                Debug.Log("[DarkCity] > PlaceEnemies");
                PlaceEnemies();
                StarterBladePlacer.PlaceInOpenScene(save: false);

                EditorSceneManager.SaveScene(scene, ScenePath);
                Register();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }
            finally { EditorUtility.ClearProgressBar(); }
            Debug.Log("[DarkCity] built");
        }

        /// <summary>Points the end of the Forgotten Shore at the Dark City instead of the "to be continued" card.</summary>
        [MenuItem("Dormant/Dark City/Link Shore Exit")]
        public static void LinkShoreExit()
        {
            const string shore = "Assets/_Dormant/Scenes/ForgottenShore.unity";
            if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorApplication.isPlaying = false; return; }
            var scene = EditorSceneManager.OpenScene(shore);
            int n = 0;
            foreach (var e in Object.FindObjectsByType<SceneExit>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                e.Configure("DarkCity", false, "The gate opens onto the Dark City.");
                EditorUtility.SetDirty(e);
                n++;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[DarkCity] Shore exits linked: {n}");
        }

        static Transform Group(Transform parent, string name)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent, false);
            return g;
        }

        static void EnsureFolders()
        {
            foreach (var d in new[] { Dir, TexDir, MatDir })
                if (!AssetDatabase.IsValidFolder(d))
                    AssetDatabase.CreateFolder(Path.GetDirectoryName(d).Replace('\\', '/'), Path.GetFileName(d));
        }

        static void Register()
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!list.Exists(s => s.path == ScenePath)) list.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        // ---------------------------------------------------------------------
        // Terrain
        // ---------------------------------------------------------------------

        static float Smooth(float a, float b, float v) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, v));
        static float Noise(float x, float z, float f, float seed) => Mathf.PerlinNoise((x + seed) * f, (z + seed) * f);

        public static float Height(float x, float z)
        {
            float h = 0.12f + (Noise(x, z, 0.05f, 11f) - 0.5f) * 0.5f + (Noise(x, z, 0.3f, 4f) - 0.5f) * 0.08f;
            // the city lies in a bowl: ground rises steeply outside the outer ring of buildings
            float ex = Mathf.Max(0f, Mathf.Abs(x) - 118f), ez = Mathf.Max(0f, Mathf.Max(-130f - z, z - 232f));
            float edge = Mathf.Sqrt(ex * ex + ez * ez);
            h += Smooth(0f, 36f, edge) * 30f * (0.7f + 0.6f * Noise(x, z, 0.04f, 70f));
            return h;
        }

        static void BuildTerrain()
        {
            var cobble = Layer("Cobble", Tint("cobblestone_floor_04", "city_cobble", new Color(1.0f, 0.95f, 1.0f)), "cobblestone_floor_04", 5f, 0.25f);
            var mossy = Layer("Mossy", Tint("mossy_cobblestone", "city_mossy", new Color(0.85f, 0.95f, 0.85f)), "mossy_cobblestone", 5f, 0.2f);
            var rub = Layer("Rubble", Tint("rubble", "city_rubble", new Color(0.9f, 0.85f, 0.88f)), "rubble", 4f, 0.1f);
            var wall = Layer("BrokenWall", Tint("broken_wall", "city_broken", new Color(0.85f, 0.85f, 0.9f)), "broken_wall", 6f, 0.15f);

            var data = new TerrainData();
            AssetDatabase.DeleteAsset(TerrainAsset);
            AssetDatabase.CreateAsset(data, TerrainAsset);
            data.heightmapResolution = HeightRes;
            data.size = new Vector3(WorldX, WorldY, WorldZ);
            var hm = new float[HeightRes, HeightRes];
            for (int zi = 0; zi < HeightRes; zi++)
                for (int xi = 0; xi < HeightRes; xi++)
                {
                    float x = OriginX + xi / (float)(HeightRes - 1) * WorldX;
                    float z = OriginZ + zi / (float)(HeightRes - 1) * WorldZ;
                    hm[zi, xi] = Mathf.Clamp01((Height(x, z) - BaseY) / WorldY);
                }
            data.SetHeights(0, 0, hm);
            data.terrainLayers = new[] { cobble, mossy, rub, wall };
            data.alphamapResolution = SplatRes;
            var maps = new float[SplatRes, SplatRes, 4];
            for (int zi = 0; zi < SplatRes; zi++)
                for (int xi = 0; xi < SplatRes; xi++)
                {
                    float x = OriginX + (xi + 0.5f) / SplatRes * WorldX;
                    float z = OriginZ + (zi + 0.5f) / SplatRes * WorldZ;
                    float street = (1f - Smooth(8.5f, 11f, Mathf.Abs(x))) * Smooth(-132f, -126f, z) * (1f - Smooth(98f, 104f, z));
                    float alley = (1f - Smooth(2.4f, 3.6f, Mathf.Abs(z + 38f))) + (1f - Smooth(2.4f, 3.6f, Mathf.Abs(z - 12f)));
                    alley = Mathf.Clamp01(alley) * (1f - Smooth(16f, 30f, Mathf.Abs(x)));
                    float sqd = Vector2.Distance(new Vector2(x, z), Square);
                    float plaza = 1f - Smooth(SquareR - 2f, SquareR + 3f, sqd);
                    float arrival = (1f - Smooth(26f, 32f, Vector2.Distance(new Vector2(x, z), new Vector2(0f, -120f))));
                    float paved = Mathf.Clamp01(Mathf.Max(Mathf.Max(street, alley), Mathf.Max(plaza, arrival)));
                    float n = Noise(x, z, 0.09f, 90f);
                    float n2 = Noise(x, z, 0.4f, 5f);
                    float rubbleW = (1f - paved) * 0.75f + paved * Smooth(0.62f, 0.82f, n) * 0.65f;
                    float mossW = (1f - paved) * 0.25f * Smooth(0.3f, 0.7f, n2) + paved * Smooth(0.55f, 0.75f, n2) * 0.45f;
                    float wallW = (1f - paved) * Smooth(0.55f, 0.8f, Noise(x, z, 0.15f, 33f)) * 0.5f;
                    float cobW = Mathf.Max(0.02f, 1f - rubbleW - mossW - wallW);
                    float sum = cobW + mossW + rubbleW + wallW;
                    maps[zi, xi, 0] = cobW / sum; maps[zi, xi, 1] = mossW / sum; maps[zi, xi, 2] = rubbleW / sum; maps[zi, xi, 3] = wallW / sum;
                }
            data.SetAlphamaps(0, 0, maps);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            var go = Terrain.CreateTerrainGameObject(data);
            go.name = "Terrain_DarkCity";
            go.transform.position = new Vector3(OriginX, BaseY, OriginZ);
            go.isStatic = true;
        }

        static Texture2D Tint(string source, string outName, Color tint)
        {
            string outPath = $"{TexDir}/{outName}.png";
            var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            src.LoadImage(File.ReadAllBytes($"{SrcDir}/{source}_diff_1k.jpg"));
            var px = src.GetPixels();
            for (int i = 0; i < px.Length; i++) px[i] = new Color(px[i].r * tint.r, px[i].g * tint.g, px[i].b * tint.b, 1f);
            src.SetPixels(px);
            File.WriteAllBytes(outPath, src.EncodeToPNG());
            Object.DestroyImmediate(src);
            AssetDatabase.ImportAsset(outPath);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
        }

        static Texture2D Normal(string name)
        {
            string path = $"{SrcDir}/{name}_nor_gl_1k.jpg";
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti != null && ti.textureType != TextureImporterType.NormalMap)
            {
                ti.textureType = TextureImporterType.NormalMap;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static TerrainLayer Layer(string name, Texture2D diffuse, string normalName, float tile, float smooth)
        {
            string path = $"{Dir}/Layer_{name}.terrainlayer";
            AssetDatabase.DeleteAsset(path);
            var l = new TerrainLayer { diffuseTexture = diffuse, normalMapTexture = Normal(normalName), tileSize = new Vector2(tile, tile), smoothness = smooth };
            AssetDatabase.CreateAsset(l, path);
            return l;
        }

        // ---------------------------------------------------------------------
        // Materials
        // ---------------------------------------------------------------------

        static Material Mat(string name, Color color, string diffuseSource, string normalName, float smooth, float metallic = 0f, Color? emission = null)
        {
            string path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, path); }
            mat.SetColor("_BaseColor", color);
            mat.SetTexture("_BaseMap", diffuseSource == null ? null : AssetDatabase.LoadAssetAtPath<Texture2D>($"{SrcDir}/{diffuseSource}_diff_1k.jpg"));
            if (normalName != null)
            {
                mat.SetTexture("_BumpMap", Normal(normalName));
                mat.EnableKeyword("_NORMALMAP");
            }
            mat.SetFloat("_Smoothness", smooth);
            mat.SetFloat("_Metallic", metallic);
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                mat.SetColor("_EmissionColor", emission.Value);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void MakeMaterials()
        {
            _brick = Mat("City_Brick", new Color(0.55f, 0.52f, 0.58f), "dark_brick_wall", "dark_brick_wall", 0.12f);
            _brickRed = Mat("City_BrickRuin", new Color(0.62f, 0.55f, 0.55f), "castle_brick_broken_06", "castle_brick_broken_06", 0.1f);
            _trim = Mat("City_Trim", new Color(0.62f, 0.62f, 0.68f), "broken_wall", "broken_wall", 0.15f);
            _roof = Mat("City_Roof", new Color(0.42f, 0.44f, 0.52f), "roof_slates_02", "roof_slates_02", 0.3f);
            _wood = Mat("City_Wood", new Color(0.16f, 0.11f, 0.08f), null, null, 0.1f);
            _paneDark = Mat("City_WindowDark", new Color(0.015f, 0.018f, 0.03f), null, null, 0.85f);
            _paneLit = Mat("City_WindowLit", new Color(0.1f, 0.05f, 0.02f), null, null, 0.3f, 0f, new Color(2.4f, 1.15f, 0.4f));
            _iron = Mat("City_Iron", new Color(0.07f, 0.07f, 0.09f), null, null, 0.5f, 0.8f);
            _rubble = Mat("City_RubbleProp", new Color(0.5f, 0.48f, 0.5f), "rubble", "rubble", 0.08f);
            _cloth = Mat("City_Banner", new Color(0.30f, 0.04f, 0.06f), null, null, 0.1f);
            _cloth.SetFloat("_Cull", 0f);
            _glow = Mat("City_LampGlow", new Color(1f, 0.6f, 0.25f), null, null, 0.3f, 0f, new Color(3.2f, 1.5f, 0.5f));
            _purple = Mat("City_PurpleGlow", new Color(0.2f, 0.08f, 0.35f), null, null, 0.4f, 0f, new Color(1.8f, 0.5f, 3.2f));
            // rune texture: glowing violet glyph circle, alpha-cut so the stone shows through
            var rt = RuneTexture();
            _rune = Mat("City_Rune", new Color(0f, 0f, 0f), null, null, 0.1f, 0f, new Color(2.2f, 0.55f, 4f));
            _rune.SetTexture("_BaseMap", rt);
            _rune.SetTexture("_EmissionMap", rt);
            _rune.SetColor("_EmissionColor", Color.white * 3f);
            _rune.SetColor("_BaseColor", new Color(0.55f, 0.18f, 1f));
            _rune.EnableKeyword("_ALPHATEST_ON");
            _rune.SetFloat("_AlphaClip", 1f); _rune.SetFloat("_Cutoff", 0.45f);
            _rune.SetFloat("_Cull", 0f);
            EditorUtility.SetDirty(_rune);
        }

        static Texture2D RuneTexture()
        {
            const int S = 256;
            string path = TexDir + "/rune_circle.png";
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            var px = new Color[S * S];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(1f, 1f, 1f, 0f);
            void Plot(float x, float y, float r)
            {
                for (int yy = (int)(y - r - 1); yy <= y + r + 1; yy++)
                    for (int xx = (int)(x - r - 1); xx <= x + r + 1; xx++)
                    {
                        if (xx < 0 || yy < 0 || xx >= S || yy >= S) continue;
                        if ((xx - x) * (xx - x) + (yy - y) * (yy - y) <= r * r) px[yy * S + xx] = new Color(1f, 1f, 1f, 1f);
                    }
            }
            void Line(Vector2 a, Vector2 b, float r)
            {
                int n = (int)((b - a).magnitude * 1.5f) + 1;
                for (int i = 0; i <= n; i++) { var p = Vector2.Lerp(a, b, i / (float)n); Plot(p.x, p.y, r); }
            }
            var c = new Vector2(S / 2f, S / 2f);
            for (int ring = 0; ring < 3; ring++)
            {
                float rad = new[] { 120f, 100f, 62f }[ring];
                for (int i = 0; i < 720; i++) { float a = i * Mathf.PI / 360f; Plot(c.x + Mathf.Cos(a) * rad, c.y + Mathf.Sin(a) * rad, ring == 0 ? 2.4f : 1.8f); }
            }
            // glyph ticks between the outer rings, a star inside
            for (int i = 0; i < 24; i++)
            {
                float a = i * Mathf.PI * 2f / 24f;
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float len = (i % 2 == 0) ? 14f : 8f;
                Line(c + d * 102f, c + d * (102f + len * 1.2f), 1.8f);
                if (i % 3 == 0) { var p = new Vector2(-d.y, d.x); Line(c + d * 108f + p * 5f, c + d * 108f - p * 5f, 1.6f); }
            }
            for (int i = 0; i < 5; i++)
            {
                float a1 = i * Mathf.PI * 2f / 5f + Mathf.PI / 2f, a2 = (i + 2) * Mathf.PI * 2f / 5f + Mathf.PI / 2f;
                Line(c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * 62f, c + new Vector2(Mathf.Cos(a2), Mathf.Sin(a2)) * 62f, 2f);
            }
            Plot(c.x, c.y, 7f);
            tex.SetPixels(px);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.mipmapEnabled = true;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ---------------------------------------------------------------------
        // Mesh builder (all geometry of one building ends up in a few meshes, one per material)
        // ---------------------------------------------------------------------

        sealed class MB
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector2> U = new List<Vector2>();
            public readonly List<int> T = new List<int>();
            public float Scale = 3f;

            Vector2 UV(Vector3 p, Vector3 r, Vector3 u) => new Vector2(Vector3.Dot(p, r) / Scale, Vector3.Dot(p, u) / Scale);

            /// <summary>A flat quad from its bottom-left corner. "hint" is the direction the visible side must face.</summary>
            public void Face(Vector3 bl, Vector3 right, Vector3 up, Vector3 hint)
            {
                if (Vector3.Dot(Vector3.Cross(up, right), hint) < 0f) { bl += right; right = -right; }
                var rn = right.normalized; var un = up.normalized;
                if (Mathf.Abs(Vector3.Dot(rn, un)) > 0.01f) un = (un - rn * Vector3.Dot(un, rn)).normalized;
                int i = V.Count;
                var a = bl; var b = bl + up; var c = bl + up + right; var d = bl + right;
                V.Add(a); V.Add(b); V.Add(c); V.Add(d);
                U.Add(UV(a, rn, un)); U.Add(UV(b, rn, un)); U.Add(UV(c, rn, un)); U.Add(UV(d, rn, un));
                T.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }

            public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 hint)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), hint) < 0f) { var t = b; b = c; c = t; }
                var n = Vector3.Cross(b - a, c - a).normalized;
                var r = Mathf.Abs(n.y) > 0.9f ? Vector3.right : Vector3.Cross(Vector3.up, n).normalized;
                var u = Vector3.Cross(n, r).normalized;
                int i = V.Count;
                V.Add(a); V.Add(b); V.Add(c);
                U.Add(UV(a, r, u)); U.Add(UV(b, r, u)); U.Add(UV(c, r, u));
                T.AddRange(new[] { i, i + 1, i + 2 });
            }

            public void Box(Vector3 c, Vector3 size, bool bottom = false)
            {
                var h = size * 0.5f;
                Face(c + new Vector3(h.x, -h.y, h.z), new Vector3(-size.x, 0, 0), new Vector3(0, size.y, 0), Vector3.forward);
                Face(c + new Vector3(-h.x, -h.y, -h.z), new Vector3(size.x, 0, 0), new Vector3(0, size.y, 0), Vector3.back);
                Face(c + new Vector3(h.x, -h.y, -h.z), new Vector3(0, 0, size.z), new Vector3(0, size.y, 0), Vector3.right);
                Face(c + new Vector3(-h.x, -h.y, h.z), new Vector3(0, 0, -size.z), new Vector3(0, size.y, 0), Vector3.left);
                Face(c + new Vector3(-h.x, h.y, -h.z), new Vector3(size.x, 0, 0), new Vector3(0, 0, size.z), Vector3.up);
                if (bottom) Face(c + new Vector3(-h.x, -h.y, -h.z), new Vector3(size.x, 0, 0), new Vector3(0, 0, size.z), Vector3.down);
            }

            /// <summary>Square-section beam between two points.</summary>
            public void Beam(Vector3 p, Vector3 q, float t)
            {
                var d = (q - p).normalized;
                var s = Mathf.Abs(d.y) > 0.95f ? Vector3.right : Vector3.up;
                var a = Vector3.Cross(d, s).normalized * t * 0.5f;
                var b = Vector3.Cross(d, a).normalized * t * 0.5f;
                Face(p - a - b, q - p, a * 2f, -b);
                Face(p - a + b, q - p, a * 2f, b);
                Face(p - a - b, q - p, b * 2f, -a);
                Face(p + a - b, q - p, b * 2f, a);
            }

            public void Pyramid(Vector3 baseCenter, float hx, float hz, float height)
            {
                var apex = baseCenter + Vector3.up * height;
                var p0 = baseCenter + new Vector3(-hx, 0, -hz); var p1 = baseCenter + new Vector3(-hx, 0, hz);
                var p2 = baseCenter + new Vector3(hx, 0, hz); var p3 = baseCenter + new Vector3(hx, 0, -hz);
                Tri(p0, p1, apex, new Vector3(-1, 0.5f, 0)); Tri(p1, p2, apex, new Vector3(0, 0.5f, 1));
                Tri(p2, p3, apex, new Vector3(1, 0.5f, 0)); Tri(p3, p0, apex, new Vector3(0, 0.5f, -1));
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name, indexFormat = V.Count > 60000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                m.SetVertices(V); m.SetUVs(0, U); m.SetTriangles(T, 0);
                m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
                return m;
            }
        }

        sealed class Parts
        {
            public MB Wall = new MB(), Trim = new MB { Scale = 2.5f }, Roof = new MB { Scale = 2.2f }, Wood = new MB { Scale = 1f },
                      Dark = new MB(), Lit = new MB();
        }

        static GameObject Emit(Parts p, Transform parent, string name, Vector3 pos, float yaw, Material wallMat)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            void Add(MB mb, Material mat, string n)
            {
                if (mb.T.Count == 0) return;
                var go = new GameObject(n, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(root, false);
                go.GetComponent<MeshFilter>().sharedMesh = mb.ToMesh(name + "_" + n);
                go.GetComponent<MeshRenderer>().sharedMaterial = mat;
                go.isStatic = true;
            }
            Add(p.Wall, wallMat, "Wall"); Add(p.Trim, _trim, "Trim"); Add(p.Roof, _roof, "Roof");
            Add(p.Wood, _wood, "Wood"); Add(p.Dark, _paneDark, "Panes"); Add(p.Lit, _paneLit, "PanesLit");
            root.gameObject.isStatic = true;
            return root.gameObject;
        }

        // ---------------------------------------------------------------------
        // Building
        // ---------------------------------------------------------------------

        sealed class Style
        {
            public int Floors = 3; public bool Damaged; public bool Tower; public float LitChance = 0.18f;
            public bool Door = true; public bool Red; public bool Gable = true; public bool Flat; public bool Sides;
        }

        static void Windows(Parts p, Vector3 origin, Vector3 R, Vector3 N, float W, int floors, float floorH, bool skipMiddleGround, float litChance)
        {
            int n = Mathf.Max(1, Mathf.FloorToInt((W - 1.6f) / 2.7f));
            float step = W / n;
            for (int f = 0; f < floors; f++)
            {
                float y0 = f * floorH + 1.05f;
                for (int i = 0; i < n; i++)
                {
                    if (f == 0 && skipMiddleGround && i == n / 2 && n % 2 == 1) continue;
                    if (Chance(0.06f)) continue;                                   // a bricked-up or blown-out gap
                    float cx = step * (i + 0.5f);
                    Window(p, origin + R * cx, R, N, 1.15f, 1.55f, y0, Chance(litChance));
                }
            }
        }

        static void Window(Parts p, Vector3 c, Vector3 R, Vector3 N, float w, float h, float y0, bool lit)
        {
            var up = Vector3.up;
            var mb = lit ? p.Lit : p.Dark;
            var paneBase = c + up * y0 + N * 0.05f;
            mb.Face(paneBase - R * (w * 0.5f), R * w, up * h, N);
            // pointed arch: a short fan from the top centre
            var archBase = paneBase + up * h; float rad = w * 0.5f;
            var prev = archBase - R * rad;
            for (int i = 1; i <= 4; i++)
            {
                float a = Mathf.PI * (1f - i / 4f);
                var pt = archBase + R * (Mathf.Cos(a) * rad) + up * (Mathf.Sin(a) * rad * 1.35f);
                mb.Tri(prev, pt, archBase, N); prev = pt;
            }
            // stone frame: two strips and a sill, flat and just proud of the pane
            var fb = c + up * y0 + N * 0.11f; float t = 0.18f;
            p.Trim.Face(fb - R * (w * 0.5f + t), R * t, up * (h + rad * 0.9f), N);
            p.Trim.Face(fb + R * (w * 0.5f), R * t, up * (h + rad * 0.9f), N);
            p.Trim.Face(fb - R * (w * 0.5f + 0.2f) - up * 0.16f, R * (w + 0.4f), up * 0.16f, N);
        }

        static GameObject Building(Transform parent, string name, Vector3 pos, float yaw, float w, float d, float floorH, Style s)
        {
            var p = new Parts();
            int floors = s.Floors;
            float h = floors * floorH;
            float hx = w * 0.5f, hz = d * 0.5f;
            var faces = new[]
            {
                (o: new Vector3(hx, 0, hz), R: new Vector3(-1, 0, 0), N: new Vector3(0, 0, 1), W: w),
                (o: new Vector3(-hx, 0, -hz), R: new Vector3(1, 0, 0), N: new Vector3(0, 0, -1), W: w),
                (o: new Vector3(hx, 0, -hz), R: new Vector3(0, 0, 1), N: new Vector3(1, 0, 0), W: d),
                (o: new Vector3(-hx, 0, hz), R: new Vector3(0, 0, -1), N: new Vector3(-1, 0, 0), W: d),
            };
            // walls, plinth, floor bands
            p.Wall.Box(new Vector3(0, h * 0.5f - 0.3f, 0), new Vector3(w, h + 0.6f, d));
            p.Trim.Box(new Vector3(0, 0.45f, 0), new Vector3(w + 0.5f, 0.9f, d + 0.5f));
            for (int f = 1; f <= floors; f++)
                p.Trim.Box(new Vector3(0, f * floorH - 0.1f, 0), new Vector3(w + 0.45f, 0.32f, d + 0.45f));
            // corner pilasters
            foreach (var sx in new[] { -1f, 1f }) foreach (var sz in new[] { -1f, 1f })
                p.Trim.Box(new Vector3(sx * hx, h * 0.5f, sz * hz), new Vector3(0.7f, h, 0.7f));

            for (int i = 0; i < 4; i++)
            {
                var f = faces[i];
                bool front = i == 0;
                if (front || (i >= 2 && s.Sides)) Windows(p, f.o, f.R, f.N, f.W, floors, floorH, front && s.Door, s.LitChance);
                if (front && s.Door) Door(p, f.o + f.R * (f.W * 0.5f), f.R, f.N);
            }

            // roof
            if (s.Flat) { p.Trim.Box(new Vector3(0, h + 0.25f, 0), new Vector3(w + 0.5f, 0.5f, d + 0.5f)); }
            else Roof(p, w, d, h, s.Damaged);
            if (!s.Flat && Chance(0.5f))
            {
                float cx = R(-hx * 0.5f, hx * 0.5f);
                p.Wall.Box(new Vector3(cx, h + Mathf.Min(w, d) * 0.45f + 0.8f, hz * 0.3f), new Vector3(1.1f, 3.2f, 1.1f));
                p.Trim.Box(new Vector3(cx, h + Mathf.Min(w, d) * 0.45f + 2.5f, hz * 0.3f), new Vector3(1.5f, 0.3f, 1.5f));
            }
            if (s.Tower)
            {
                float tx = hx - 1.6f, tz = -hz + 1.6f, th = h + 7f;
                p.Wall.Box(new Vector3(tx, th * 0.5f, tz), new Vector3(3.6f, th, 3.6f));
                p.Trim.Box(new Vector3(tx, th - 0.5f, tz), new Vector3(4.1f, 0.5f, 4.1f));
                p.Roof.Pyramid(new Vector3(tx, th, tz), 2.3f, 2.3f, 9f);
                p.Dark.Face(new Vector3(tx - 0.25f, th - 3.5f, tz - 1.82f), new Vector3(0.5f, 0, 0), new Vector3(0, 2.2f, 0), Vector3.back);
                p.Dark.Face(new Vector3(tx - 1.82f, th - 3.5f, tz + 0.25f), new Vector3(0, 0, -0.5f), new Vector3(0, 2.2f, 0), Vector3.left);
            }
            var go = Emit(p, parent, name, pos, yaw, s.Red ? _brickRed : _brick);
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0, h * 0.5f, 0); col.size = new Vector3(w, h, d);
            if (s.Tower)
            {
                var tc = go.AddComponent<BoxCollider>();
                tc.center = new Vector3(hx - 1.6f, (h + 7f) * 0.5f, -hz + 1.6f); tc.size = new Vector3(3.6f, h + 7f, 3.6f);
            }
            return go;
        }

        static void Door(Parts p, Vector3 c, Vector3 R, Vector3 N)
        {
            var up = Vector3.up;
            p.Dark.Face(c - R * 0.95f + N * 0.05f, R * 1.9f, up * 2.5f, N);
            var ab = c + up * 2.5f + N * 0.05f;
            var prev = ab - R * 0.95f;
            for (int i = 1; i <= 8; i++)
            {
                float a = Mathf.PI * (1f - i / 8f);
                var pt = ab + R * (Mathf.Cos(a) * 0.95f) + up * (Mathf.Sin(a) * 1.3f);
                p.Dark.Tri(prev, pt, ab, N); prev = pt;
            }
            p.Trim.Face(c - R * 1.25f + N * 0.12f, R * 0.3f, up * 2.8f, N);
            p.Trim.Face(c + R * 0.95f + N * 0.12f, R * 0.3f, up * 2.8f, N);
            p.Trim.Box(c + N * 0.7f + up * 0.12f, new Vector3(Mathf.Abs(R.x) > 0.5f ? 3.4f : 1.4f, 0.24f, Mathf.Abs(R.z) > 0.5f ? 3.4f : 1.4f));
            p.Wood.Face(c - R * 0.7f + N * 0.09f, R * 1.4f, up * 2.2f, N);
        }

        static void Roof(Parts p, float w, float d, float h, bool damaged)
        {
            bool alongX = w >= d;
            var A = alongX ? Vector3.right : Vector3.forward;
            var P = alongX ? Vector3.forward : Vector3.right;
            float len = Mathf.Max(w, d), span = Mathf.Min(w, d) * 0.5f;
            float rh = span * 1.1f;                          // steep, gothic
            float ov = 0.55f;
            var baseC = new Vector3(0, h, 0);
            var ridge = Vector3.up * rh;
            for (int side = -1; side <= 1; side += 2)
            {
                var e0 = baseC - A * (len * 0.5f + ov) + P * ((span + ov) * side) - Vector3.up * 0.2f;
                var r0 = baseC - A * (len * 0.5f + ov) + ridge;
                var alongV = A * (len + ov * 2f);
                var upV = r0 - e0;
                var hint = P * side + Vector3.up;
                if (damaged && side == 1)
                {
                    float cut0 = 0.28f, cut1 = 0.66f;
                    p.Roof.Face(e0, alongV * cut0, upV, hint);
                    p.Roof.Face(e0 + alongV * cut1, alongV * (1f - cut1), upV, hint);
                    for (int i = 0; i < 4; i++)
                    {
                        float t = Mathf.Lerp(cut0, cut1, (i + 0.5f) / 4f);
                        p.Wood.Beam(e0 + alongV * t, r0 + alongV * t, 0.22f);
                    }
                    p.Wood.Beam(e0 + alongV * cut0 + upV * 0.5f, e0 + alongV * cut1 + upV * 0.5f, 0.2f);
                }
                else p.Roof.Face(e0, alongV, upV, hint);
            }
            // gable ends
            p.Wall.Tri(baseC + A * (len * 0.5f) + P * span, baseC + A * (len * 0.5f) - P * span, baseC + A * (len * 0.5f) + Vector3.up * (rh * 0.91f), A);
            p.Wall.Tri(baseC - A * (len * 0.5f) + P * span, baseC - A * (len * 0.5f) - P * span, baseC - A * (len * 0.5f) + Vector3.up * (rh * 0.91f), -A);
            p.Trim.Beam(baseC - A * (len * 0.5f + ov) + ridge, baseC + A * (len * 0.5f + ov) + ridge, 0.3f);
        }

        // ---------------------------------------------------------------------
        // City layout
        // ---------------------------------------------------------------------

        static float Ground(float x, float z) => Height(x, z);

        static GameObject PlaceBuilding(Transform parent, string name, float cx, float cz, float yaw, float w, float d, Style s, float floorH = 3.4f)
        {
            float y = Ground(cx, cz) - 0.25f;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var g = Building(parent, name, new Vector3(cx, y, cz), yaw, w, d, floorH, s);
            return g;
        }

        static Style RandomStyle(int minF, int maxF, bool allowFlat = false)
        {
            return new Style
            {
                Floors = _rnd.Next(minF, maxF + 1), Damaged = Chance(0.3f), Tower = Chance(0.16f),
                Red = Chance(0.3f), LitChance = R(0.12f, 0.4f), Flat = allowFlat && Chance(0.15f)
            };
        }

        static void BuildStreetRows(Transform parent)
        {
            // main street: left row faces +x (yaw 90 puts local +z along +x), right row faces -x (yaw -90)
            foreach (int sideSign in new[] { -1, 1 })
            {
                float z = -102f;
                int idx = 0;
                while (z < 56f)
                {
                    float d = R(10f, 16f);
                    bool skip = false;
                    foreach (float a in new[] { -38f, 12f })                        // alleys, 6.6 m wide
                    {
                        if (z < a - 3.3f && z + d > a - 3.3f) { d = a - 3.3f - z; if (d < 7f) { z = a + 3.5f; skip = true; break; } }
                        else if (z >= a - 3.3f && z < a + 3.3f) { z = a + 3.5f; skip = true; break; }
                    }
                    if (skip) continue;
                    if (sideSign == -1 && z + d > -16f && z < 8f)                    // the old house stands here
                    {
                        if (z < -16f && -16f - z >= 7f) d = -16f - z; else { z = 8f; continue; }
                    }
                    float w = R(12f, 17f);
                    var st = RandomStyle(2, 4);
                    float cx = sideSign * (10.5f + w * 0.5f);
                    float cz = z + d * 0.5f;
                    PlaceBuilding(parent, $"House_{(sideSign < 0 ? "W" : "E")}{idx++}", cx, cz, sideSign < 0 ? 90f : -90f, d, w, st);   // w/d swapped: frontage runs along z
                    z += d + R(0.2f, 1.2f);
                }
            }
            // arrival plaza walls
            for (int i = 0; i < 5; i++)
            {
                float cx = -48f + i * 24f;
                if (Mathf.Abs(cx) < 12f) continue;
                PlaceBuilding(parent, "ArrivalHouse_" + i, cx, -140f, 0f, 18f, 12f, RandomStyle(3, 4));
            }
            PlaceBuilding(parent, "ArrivalTowerW", -30f, -118f, 90f, 14f, 14f, new Style { Floors = 4, Tower = true, Red = true, Damaged = true });
            PlaceBuilding(parent, "ArrivalTowerE", 30f, -118f, -90f, 14f, 14f, new Style { Floors = 5, Tower = true, Damaged = true });
        }

        static void BuildOldHouse(Transform parent)
        {
            // set back from the street behind a low broken wall; the Slave is glimpsed in its yard
            PlaceBuilding(parent, "OldHouse", -26f, -4f, 90f, 12f, 11f, new Style { Floors = 2, Damaged = true, Red = true, LitChance = 0.6f });
            var yard = new Parts();
            yard.Wall.Scale = 2f;
            for (int i = 0; i < 6; i++)
            {
                float zz = -10f + i * 2.3f;
                if (i == 2 || i == 3) { yard.Trim.Box(new Vector3(0f, 0.25f, zz), new Vector3(0.8f, 0.5f, 2.0f)); continue; }   // a gap where the wall fell
                yard.Wall.Box(new Vector3(0f, 0.7f * R(0.7f, 1.2f), zz), new Vector3(0.7f, 1.4f * R(0.6f, 1.1f), 2.2f));
            }
            var go = Emit(yard, parent, "OldHouse_YardWall", new Vector3(-12.2f, Ground(-12.2f, 0f) - 0.1f, 2f), 0f, _brickRed);
            go.AddComponent<BoxCollider>().size = new Vector3(0.8f, 1.2f, 12.3f);
            go.GetComponent<BoxCollider>().center = new Vector3(0f, 0.6f, -4.25f);
        }

        static void BuildDistrictGate(Transform parent)
        {
            // two big towers and a bridge over the street at z=62, the iron gate hanging open
            PlaceBuilding(parent, "GateTowerW", -16f, 64f, 90f, 12f, 12f, new Style { Floors = 5, Tower = true, Red = true, Damaged = true, Door = false });
            PlaceBuilding(parent, "GateTowerE", 16f, 64f, -90f, 12f, 12f, new Style { Floors = 5, Tower = true, Door = false });
            var bridge = new Parts();
            bridge.Wall.Box(new Vector3(0f, 0f, 0f), new Vector3(20f, 3.2f, 5.5f));
            bridge.Trim.Box(new Vector3(0f, -1.7f, 0f), new Vector3(20.6f, 0.5f, 6f));
            bridge.Trim.Box(new Vector3(0f, 1.8f, 0f), new Vector3(20.6f, 0.4f, 6f));
            var arch = Emit(bridge, parent, "GateBridge", new Vector3(0f, Ground(0f, 64f) + 12.3f, 64f), 0f, _brick);
            arch.AddComponent<BoxCollider>().size = new Vector3(20f, 3.2f, 5.5f);
            for (int i = 0; i < 2; i++)
                PlaceModel("large_iron_gate", new Vector3(i == 0 ? -4.2f : 4.2f, Ground(0f, 64f), 64f), i == 0 ? 80f : -100f, 7f, parent, i == 0);
        }

        static void BuildSquareRing(Transform parent)
        {
            for (int ring = 0; ring < 2; ring++)
            {
                float r = ring == 0 ? SquareR + 11f : SquareR + 32f;
                int n = ring == 0 ? 22 : 26;
                for (int i = 0; i < n; i++)
                {
                    float a = i * 360f / n;
                    // angle measured from south (the street entrance) clockwise; keep the entrance and the cathedral side open
                    float fromSouth = Mathf.Abs(Mathf.DeltaAngle(a, 180f));
                    float fromNorth = Mathf.Abs(Mathf.DeltaAngle(a, 0f));
                    if (ring == 0 && (fromNorth < 26f || fromSouth < 16f)) continue;
                    if (ring == 1 && (fromNorth < 18f || fromSouth < 24f)) continue;
                    float rad = a * Mathf.Deg2Rad;
                    float x = Square.x + Mathf.Sin(rad) * r, z = Square.y + Mathf.Cos(rad) * r;
                    float yaw = Mathf.Atan2(Square.x - x, Square.y - z) * Mathf.Rad2Deg;
                    var st = RandomStyle(ring == 0 ? 3 : 4, ring == 0 ? 5 : 7);
                    st.Door = ring == 0;
                    PlaceBuilding(parent, $"SquareHouse_{ring}_{i}", x, z, yaw, R(13f, 17f), R(11f, 15f), st);
                }
            }
        }

        static void BuildSkyline(Transform parent)
        {
            // tall silhouettes behind everything, so the street never ends in an empty slope
            for (int i = 0; i < 46; i++)
            {
                float x, z;
                int edge = _rnd.Next(4);
                if (edge == 0) { x = R(-150f, 150f); z = R(-150f, -140f); }
                else if (edge == 1) { x = R(-150f, -62f); z = R(-120f, 230f); }
                else if (edge == 2) { x = R(62f, 150f); z = R(-120f, 230f); }
                else { x = R(-130f, 130f); z = R(232f, 246f); }
                if (Mathf.Abs(x) < 50f && z < 120f && z > -110f) continue;
                var st = RandomStyle(4, 8); st.Tower = Chance(0.35f); st.Door = false;
                PlaceBuilding(parent, "Far_" + i, x, z, _rnd.Next(4) * 90f + R(-8f, 8f), R(12f, 20f), R(12f, 20f), st);
            }
        }

        static void BuildCathedral(Transform parent)
        {
            float cz = CathedralFrontZ + 24f;
            var p = new Parts();
            float W = 24f, L = 46f, H = 17f;
            p.Wall.Box(new Vector3(0, H * 0.5f, 0), new Vector3(W, H, L));
            p.Trim.Box(new Vector3(0, 0.6f, 0), new Vector3(W + 1f, 1.2f, L + 1f));
            p.Trim.Box(new Vector3(0, H - 0.2f, 0), new Vector3(W + 0.8f, 0.5f, L + 0.8f));
            // nave roof (steep) with a spire at the crossing
            Roof(p, W, L, H, false);
            // buttresses with tall windows between them
            for (int i = 0; i < 6; i++)
            {
                float z = -L * 0.5f + 4f + i * 7.6f;
                foreach (var sx in new[] { -1f, 1f })
                {
                    p.Trim.Box(new Vector3(sx * (W * 0.5f + 0.6f), H * 0.5f, z), new Vector3(1.4f, H, 1.8f));
                    p.Trim.Box(new Vector3(sx * (W * 0.5f + 1.4f), H * 0.35f, z), new Vector3(1.0f, H * 0.7f, 1.4f));
                    var N = new Vector3(sx, 0, 0); var Rr = new Vector3(0, 0, sx);
                    if (i < 5) Window(p, new Vector3(sx * W * 0.5f, 0, z + 3.8f), Rr, N, 1.8f, 7.5f, 3.2f, Chance(0.5f));
                }
            }
            // facade at +z? the front faces the square, i.e. local -z. Towers flank it
            foreach (var sx in new[] { -1f, 1f })
            {
                float tx = sx * (W * 0.5f - 2.8f), tz = -L * 0.5f + 3.2f, th = 34f;
                p.Wall.Box(new Vector3(tx, th * 0.5f, tz), new Vector3(7f, th, 7f));
                p.Trim.Box(new Vector3(tx, 18f, tz), new Vector3(7.6f, 0.6f, 7.6f));
                p.Trim.Box(new Vector3(tx, th - 0.4f, tz), new Vector3(8f, 0.8f, 8f));
                p.Roof.Pyramid(new Vector3(tx, th, tz), 4.2f, 4.2f, 17f);
                for (int k = 0; k < 3; k++)
                {
                    Window(p, new Vector3(tx, 0, tz - 3.5f), new Vector3(1, 0, 0), Vector3.back, 1.3f, 3.2f, 21f + k * 4.2f, k == 1);
                    Window(p, new Vector3(tx + sx * 3.5f, 0, tz), new Vector3(0, 0, sx), new Vector3(sx, 0, 0), 1.3f, 3.2f, 21f + k * 4.2f, false);
                }
            }
            // great rose window and portal on the front
            var front = new Vector3(0, 0, -L * 0.5f);
            for (int ring = 0; ring < 3; ring++)
            {
                float rr = 4.6f - ring * 1.4f;
                var cc = front + new Vector3(0, 13.2f, -0.12f - ring * 0.02f);
                var mb = ring == 1 ? p.Lit : (ring == 0 ? p.Trim : p.Dark);
                var prev = cc + new Vector3(rr, 0, 0);
                for (int i = 1; i <= 24; i++)
                {
                    float a = i * Mathf.PI * 2f / 24f;
                    var pt = cc + new Vector3(Mathf.Cos(a) * rr, Mathf.Sin(a) * rr, 0);
                    mb.Tri(prev, pt, cc, Vector3.back); prev = pt;
                }
            }
            p.Trim.Box(front + new Vector3(0, 4.2f, -0.6f), new Vector3(10.5f, 8.4f, 1.2f));
            p.Dark.Face(front + new Vector3(4.2f, 0, -1.25f), new Vector3(-8.4f, 0, 0), new Vector3(0, 6.6f, 0), Vector3.back);
            var ab = front + new Vector3(0, 6.6f, -1.25f);
            var prevp = ab + new Vector3(-4.2f, 0, 0);
            for (int i = 1; i <= 12; i++)
            {
                float a = Mathf.PI * (1f - i / 12f);
                var pt = ab + new Vector3(Mathf.Cos(a) * 4.2f, Mathf.Sin(a) * 3.4f, 0);
                p.Dark.Tri(prevp, pt, ab, Vector3.back); prevp = pt;
            }
            p.Trim.Box(front + new Vector3(0, 0.3f, -3.6f), new Vector3(13f, 0.6f, 5f));
            p.Trim.Box(front + new Vector3(0, 0.15f, -6.4f), new Vector3(15f, 0.3f, 2f));

            var go = Emit(p, parent, "Cathedral", new Vector3(0f, Ground(0f, cz) - 0.3f, cz), 0f, _brick);
            var bc = go.AddComponent<BoxCollider>(); bc.center = new Vector3(0, H * 0.5f, 0); bc.size = new Vector3(W, H, L);
            foreach (var sx in new[] { -1f, 1f })
            {
                var tcol = go.AddComponent<BoxCollider>(); tcol.center = new Vector3(sx * (W * 0.5f - 2.8f), 17f, -L * 0.5f + 3.2f); tcol.size = new Vector3(7f, 34f, 7f);
            }
            // violet light spilling out of the rose window
            var l = new GameObject("RoseLight").AddComponent<Light>();
            l.transform.position = new Vector3(0f, Ground(0f, cz) + 13f, CathedralFrontZ - 4f);
            l.type = LightType.Point; l.color = new Color(0.65f, 0.3f, 1f); l.range = 34f; l.intensity = 6f;
        }

        // ---------------------------------------------------------------------
        // Props
        // ---------------------------------------------------------------------

        static GameObject Prim(PrimitiveType t, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool collider = false)
        {
            var go = GameObject.CreatePrimitive(t);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.isStatic = true;
            return go;
        }

        /// <summary>World bounds computed from the mesh corners and current transforms (Renderer.bounds can be stale right after a scale change).</summary>
        static Bounds MeshWorldBounds(GameObject go)
        {
            var b = new Bounds(); bool first = true;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds; var m = mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var w = m.MultiplyPoint3x4(c);
                    if (first) { b = new Bounds(w, Vector3.zero); first = false; } else b.Encapsulate(w);
                }
            }
            return b;
        }

        static GameObject PlaceModel(string id, Vector3 pos, float yaw, float targetHeight, Transform parent, bool mirror = false)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}/{id}/{id}.fbx");
            if (prefab == null) { Debug.LogWarning("[DarkCity] missing model " + id); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ModelDir}/{id}/textures/{id}_diff_1k.jpg");
            string matPath = $"{MatDir}/Model_{id}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                mat.SetTexture("_BaseMap", tex);
                mat.SetColor("_BaseColor", new Color(0.62f, 0.62f, 0.68f));
                mat.SetFloat("_Smoothness", 0.25f);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            foreach (var r in go.GetComponentsInChildren<Renderer>()) { var arr = new Material[r.sharedMaterials.Length]; for (int i = 0; i < arr.Length; i++) arr[i] = mat; r.sharedMaterials = arr; }
            var b = MeshWorldBounds(go);
            if (b.size.y > 0.001f)
            {
                float k = targetHeight / b.size.y;
                go.transform.localScale = Vector3.one * k;
                b = MeshWorldBounds(go);
                go.transform.position += new Vector3(0f, pos.y - b.min.y, 0f);
            }
            if (mirror) go.transform.localScale = new Vector3(-go.transform.localScale.x, go.transform.localScale.y, go.transform.localScale.z);
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
                if (r.GetComponent<Collider>() == null) r.gameObject.AddComponent<MeshCollider>();
            go.isStatic = true;
            return go;
        }

        static void Lamp(Transform parent, Vector3 pos, float yaw, bool lit, float tilt)
        {
            var root = new GameObject(lit ? "Lamp" : "BrokenLamp").transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(pos, Quaternion.Euler(tilt, yaw, 0f));
            Prim(PrimitiveType.Cylinder, "Post", root, pos + root.up * 2.2f, new Vector3(0.18f, 2.2f, 0.18f), _iron, true).transform.SetParent(root, true);
            Prim(PrimitiveType.Cylinder, "Base", root, pos + root.up * 0.35f, new Vector3(0.34f, 0.35f, 0.34f), _iron).transform.SetParent(root, true);
            var arm = Prim(PrimitiveType.Cube, "Arm", root, pos + root.up * 4.35f + root.forward * 0.3f, new Vector3(0.1f, 0.1f, 0.8f), _iron);
            arm.transform.SetParent(root, true);
            var lantern = Prim(PrimitiveType.Cube, "Lantern", root, pos + root.up * 4.1f + root.forward * 0.62f, new Vector3(0.42f, 0.6f, 0.42f), lit ? _glow : _iron);
            lantern.transform.SetParent(root, true);
            Prim(PrimitiveType.Cube, "Cap", root, pos + root.up * 4.5f + root.forward * 0.62f, new Vector3(0.55f, 0.12f, 0.55f), _iron).transform.SetParent(root, true);
            if (lit)
            {
                var pool = GameObject.CreatePrimitive(PrimitiveType.Quad);
                pool.name = "LightPool";
                Object.DestroyImmediate(pool.GetComponent<Collider>());
                pool.transform.SetParent(root, true);
                pool.transform.position = new Vector3(pos.x + root.forward.x * 0.6f, Ground(pos.x, pos.z) + 0.07f, pos.z + root.forward.z * 0.6f);
                pool.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                pool.transform.localScale = new Vector3(15f, 15f, 1f);
                var pmr = pool.GetComponent<MeshRenderer>(); pmr.sharedMaterial = PoolMaterial(); pmr.shadowCastingMode = ShadowCastingMode.Off;
                var l = new GameObject("LampLight").AddComponent<Light>();
                l.transform.SetParent(root, true);
                l.transform.position = pos + root.up * 4.0f + root.forward * 0.62f;
                l.type = LightType.Point; l.color = new Color(1f, 0.62f, 0.3f); l.range = 17f; l.intensity = 5.5f; l.shadows = LightShadows.None;
                l.gameObject.AddComponent<LampFlicker>();
            }
        }

        static Material _pool;
        /// <summary>A soft warm additive disc laid on the ground under each lit lamp: the pool of lamplight.</summary>
        static Material PoolMaterial()
        {
            if (_pool != null) return _pool;
            string tp = TexDir + "/light_pool.png";
            const int S = 128;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = (x - S / 2f) / (S / 2f), dy = (y - S / 2f) / (S / 2f);
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    a = a * a * 0.9f;
                    px[y * S + x] = new Color(1f, 1f, 1f, a);
                }
            tex.SetPixels(px);
            File.WriteAllBytes(tp, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(tp);
            var ti = (TextureImporter)AssetImporter.GetAtPath(tp); ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport();
            string path = MatDir + "/City_LightPool.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(mat, path); }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tp));
            mat.SetColor("_BaseColor", new Color(1.0f, 0.55f, 0.22f, 1f));
            mat.SetFloat("_Surface", 1f); mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", 5f); mat.SetFloat("_DstBlend", 1f); mat.SetFloat("_ZWrite", 0f); mat.SetFloat("_Cull", 0f);
            mat.renderQueue = 3000; mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            EditorUtility.SetDirty(mat);
            _pool = mat;
            return mat;
        }

        static void BuildLamps(Transform parent)
        {
            var g = Group(parent, "Lamps");
            for (float z = -110f; z < 60f; z += 17f)
                foreach (var sx in new[] { -1f, 1f })
                {
                    float zz = z + (sx > 0 ? 8f : 0f);
                    float x = sx * 8.4f;
                    bool lit = Chance(0.68f);
                    Lamp(g, new Vector3(x, Ground(x, zz), zz), sx > 0 ? 270f : 90f, lit, lit ? 0f : R(8f, 22f));
                }
            for (float z = 66f; z < 100f; z += 17f)
                foreach (var sx in new[] { -1f, 1f })
                    Lamp(g, new Vector3(sx * 6.2f, Ground(sx * 6.2f, z), z), sx > 0 ? 270f : 90f, true, 0f);
            for (int i = 0; i < 10; i++)
            {
                float a = i * 36f * Mathf.Deg2Rad;
                float x = Square.x + Mathf.Sin(a) * (SquareR - 5f), z = Square.y + Mathf.Cos(a) * (SquareR - 5f);
                if (Mathf.Abs(Mathf.DeltaAngle(i * 36f, 180f)) < 20f) continue;
                Lamp(g, new Vector3(x, Ground(x, z), z), i * 36f + 180f, i % 3 != 1, i % 3 == 1 ? 14f : 0f);
            }
            // arrival plaza braziers-lamps
            foreach (var sx in new[] { -1f, 1f }) Lamp(g, new Vector3(sx * 9f, Ground(sx * 9f, -112f), -112f), sx > 0 ? 270f : 90f, true, 0f);
        }

        static void Cart(Transform parent, Vector3 pos, float yaw, bool tipped)
        {
            var root = new GameObject("WreckedCart").transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(pos, Quaternion.Euler(tipped ? R(8f, 16f) : 0f, yaw, tipped ? R(14f, 28f) : 0f));
            var bed = Prim(PrimitiveType.Cube, "Bed", root, pos + root.up * 0.75f, new Vector3(1.6f, 0.15f, 2.8f), _wood, true); bed.transform.SetParent(root, true);
            foreach (var sx in new[] { -0.8f, 0.8f })
            {
                var side = Prim(PrimitiveType.Cube, "Side", root, pos + root.right * sx + root.up * 1.05f, new Vector3(0.1f, 0.55f, 2.8f), _wood); side.transform.SetParent(root, true);
                var wheel = Prim(PrimitiveType.Cylinder, "Wheel", root, pos + root.right * (sx * 1.15f) + root.up * 0.55f + root.forward * (sx > 0 ? 0.3f : -0.4f), new Vector3(1.1f, 0.06f, 1.1f), _wood); wheel.transform.SetParent(root, true);
                wheel.transform.rotation = root.rotation * Quaternion.Euler(0f, 0f, 90f);
            }
            var shaft = Prim(PrimitiveType.Cube, "Shaft", root, pos + root.up * 0.7f + root.forward * 3.1f, new Vector3(0.14f, 0.14f, 2.4f), _wood); shaft.transform.SetParent(root, true);
            shaft.transform.rotation = root.rotation * Quaternion.Euler(-6f, 0f, 0f);
        }

        static void RubblePile(Transform parent, Vector3 pos, float radius)
        {
            var g = new GameObject("RubblePile").transform;
            g.SetParent(parent, false);
            int n = _rnd.Next(7, 14);
            for (int i = 0; i < n; i++)
            {
                float a = R(0f, 6.28f), rr = R(0f, radius) * (1f - i / (float)n * 0.4f);
                var p = pos + new Vector3(Mathf.Cos(a) * rr, 0f, Mathf.Sin(a) * rr);
                p.y = Ground(p.x, p.z) + R(0.1f, 0.45f);
                var c = Prim(i % 4 == 0 ? PrimitiveType.Cube : PrimitiveType.Sphere, "Chunk", g, p, new Vector3(R(0.4f, 1.3f), R(0.3f, 0.9f), R(0.4f, 1.2f)), _rubble, i < 3);
                c.transform.rotation = Quaternion.Euler(R(0, 40f), R(0, 360f), R(0, 40f));
            }
            if (Chance(0.5f)) Prim(PrimitiveType.Cube, "Beam", g, pos + Vector3.up * 0.9f, new Vector3(0.22f, 0.22f, 3.2f), _wood).transform.rotation = Quaternion.Euler(R(-10f, 25f), R(0, 360f), R(-10f, 10f));
        }

        static void BuildDebris(Transform parent)
        {
            var g = Group(parent, "Debris");
            // piles and wrecked carts along both sides of the street and in the arrival plaza
            for (float z = -118f; z < 100f; z += R(7f, 13f))
            {
                float side = Chance(0.5f) ? -1f : 1f;
                float x = side * R(5.2f, 8.4f);
                if (z > 55f && z < 70f) continue;
                if (Chance(0.55f)) RubblePile(g, new Vector3(x, Ground(x, z), z), R(1.0f, 2.2f));
                else if (Chance(0.5f)) Cart(g, new Vector3(x, Ground(x, z), z), R(-35f, 35f) + (side > 0 ? 90f : -90f), Chance(0.5f));
                else
                {
                    var crate = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}/wooden_crate_01/wooden_crate_01.fbx");
                    var barrel = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}/Barrel_01/Barrel_01.fbx");
                    var src = Chance(0.5f) ? crate : barrel;
                    if (src != null)
                    {
                        var inst = (GameObject)PrefabUtility.InstantiatePrefab(src, g);
                        inst.transform.SetPositionAndRotation(new Vector3(x, Ground(x, z), z), Quaternion.Euler(0f, R(0, 360f), 0f));
                        foreach (var r in inst.GetComponentsInChildren<MeshRenderer>()) if (r.GetComponent<Collider>() == null) r.gameObject.AddComponent<MeshCollider>().convex = false;
                    }
                }
            }
            // barricade across the alleys
            foreach (float az in new[] { -38f, 12f })
                foreach (var sx in new[] { -1f, 1f })
                    RubblePile(g, new Vector3(sx * 22f, Ground(sx * 22f, az), az), 2.6f);
            // a heap in the middle of the street forcing a weave
            RubblePile(g, new Vector3(-3f, Ground(-3f, -62f), -62f), 2.4f);
            Cart(g, new Vector3(3.5f, Ground(3.5f, -2f), -2f), 20f, true);
            RubblePile(g, new Vector3(2f, Ground(2f, 36f), 36f), 2f);
        }

        static void BuildSquareProps(Transform parent)
        {
            var g = Group(parent, "Square");
            // ring of gothic statues, one of them fallen
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f * Mathf.Deg2Rad;
                float x = Square.x + Mathf.Sin(a) * 26f, z = Square.y + Mathf.Cos(a) * 26f;
                if (Mathf.Abs(Mathf.DeltaAngle(i * 45f, 180f)) < 20f && false) continue;
                float y = Ground(x, z);
                var plinth = new Parts();
                plinth.Trim.Box(new Vector3(0, 0.6f, 0), new Vector3(2.6f, 1.2f, 2.6f));
                plinth.Trim.Box(new Vector3(0, 1.35f, 0), new Vector3(3.0f, 0.3f, 3.0f));
                var pl = Emit(plinth, g, "Plinth_" + i, new Vector3(x, y, z), 0f, _trim);
                pl.AddComponent<BoxCollider>().size = new Vector3(2.8f, 1.5f, 2.8f); pl.GetComponent<BoxCollider>().center = new Vector3(0, 0.75f, 0);
                if (i == 5) { PlaceModel("gothic_statue", new Vector3(x + 3.2f, y, z - 1f), 40f, 1.4f, g); continue; }
                PlaceModel(i % 4 == 2 ? "horse_statue_01" : "gothic_statue", new Vector3(x, y + 1.5f, z), i * 45f + 180f, i % 4 == 2 ? 3.6f : 4.6f, g);
            }
            // the sealed seat of the bound power: a dais ringed by tall spikes, violet light
            float cy = Ground(Square.x, Square.y);
            var dais = new Parts();
            dais.Trim.Box(new Vector3(0, 0.25f, 0), new Vector3(14f, 0.5f, 14f));
            dais.Trim.Box(new Vector3(0, 0.6f, 0), new Vector3(10f, 0.3f, 10f));
            var dgo = Emit(dais, g, "Dais", new Vector3(Square.x, cy, Square.y), 45f, _trim);
            dgo.AddComponent<BoxCollider>().size = new Vector3(14f, 0.8f, 14f); dgo.GetComponent<BoxCollider>().center = new Vector3(0, 0.4f, 0);
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f * Mathf.Deg2Rad;
                var pos = new Vector3(Square.x + Mathf.Sin(a) * 6.4f, cy + 0.8f, Square.y + Mathf.Cos(a) * 6.4f);
                var spike = Prim(PrimitiveType.Cube, "Spike", g, pos + Vector3.up * 1.6f, new Vector3(0.5f, 3.6f, 0.5f), _iron, true);
                spike.transform.rotation = Quaternion.Euler(R(-6f, 6f), i * 45f, R(-6f, 6f));
                Prim(PrimitiveType.Sphere, "SpikeGem", g, pos + Vector3.up * 3.6f, new Vector3(0.45f, 0.65f, 0.45f), _purple);
            }
            var l = new GameObject("DaisLight").AddComponent<Light>();
            l.transform.position = new Vector3(Square.x, cy + 3f, Square.y);
            l.type = LightType.Point; l.color = new Color(0.6f, 0.25f, 1f); l.range = 30f; l.intensity = 5f;
            // barricade carts at the street mouth of the square
            Cart(g, new Vector3(-10f, Ground(-10f, 104f), 104f), 70f, true);
            Cart(g, new Vector3(11f, Ground(11f, 106f), 106f), 110f, false);
            for (int i = 0; i < 9; i++)
            {
                float a = R(0f, 6.28f), rr = R(14f, 40f);
                float x = Square.x + Mathf.Cos(a) * rr, z = Square.y + Mathf.Sin(a) * rr;
                RubblePile(g, new Vector3(x, Ground(x, z), z), R(1f, 2f));
            }
        }

        static void BuildRunes(Transform parent)
        {
            var g = Group(parent, "Runes");
            // the great circle on the square
            Rune(g, new Vector3(Square.x, Ground(Square.x, Square.y) + 0.03f, Square.y), Quaternion.Euler(90f, 0f, 0f), 46f);
            Rune(g, new Vector3(Square.x, Ground(Square.x, Square.y) + 0.8f, Square.y), Quaternion.Euler(90f, 0f, 0f), 9f);
            // wall marks along the street, like the ones in the chapel, pointing toward the core
            for (float z = -92f; z < 58f; z += 21f)
                foreach (var sx in new[] { -1f, 1f })
                {
                    if (Chance(0.35f)) continue;
                    float x = sx * 10.45f;
                    Rune(g, new Vector3(x, Ground(x, z) + R(2.3f, 3.6f), z + R(-3f, 3f)), Quaternion.Euler(0f, sx > 0 ? -90f : 90f, 0f), R(1.6f, 2.6f));
                }
            // ground trail of smaller circles leading north up the road to the core
            for (float z = 72f; z < 98f; z += 8f)
                Rune(g, new Vector3(0f, Ground(0f, z) + 0.03f, z), Quaternion.Euler(90f, 0f, 0f), 3.4f);
            Rune(g, new Vector3(0f, Ground(0f, -120f) + 0.03f, -120f), Quaternion.Euler(90f, 0f, 0f), 5f);
        }

        static void Rune(Transform parent, Vector3 pos, Quaternion rot, float size)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Rune";
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(parent, false);
            q.transform.SetPositionAndRotation(pos, rot);
            q.transform.localScale = new Vector3(size, size, 1f);
            var mr = q.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _rune;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            q.isStatic = true;
        }

        static void BuildBanners(Transform parent)
        {
            var g = Group(parent, "Banners");
            for (float z = -88f; z < 56f; z += 26f)
            {
                float side = Chance(0.5f) ? 1f : -1f;
                float x = side * 10.5f;
                var b = Prim(PrimitiveType.Quad, "Banner", g, new Vector3(x - side * 0.05f, Ground(x, z) + 7.5f, z), new Vector3(1.6f, 4.6f, 1f), _cloth);
                b.transform.rotation = Quaternion.Euler(0f, side > 0 ? -90f : 90f, R(-4f, 4f));
                Prim(PrimitiveType.Cylinder, "Pole", g, new Vector3(x - side * 0.25f, Ground(x, z) + 9.8f, z), new Vector3(0.07f, 0.9f, 0.07f), _iron).transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            }
            for (int i = 0; i < 6; i++)
            {
                float a = (i * 55f + 20f) * Mathf.Deg2Rad;
                float x = Square.x + Mathf.Sin(a) * (SquareR + 1f), z = Square.y + Mathf.Cos(a) * (SquareR + 1f);
                if (Mathf.Abs(Mathf.DeltaAngle(i * 55f + 20f, 180f)) < 20f) continue;
                var b = Prim(PrimitiveType.Quad, "SquareBanner", g, new Vector3(x, Ground(x, z) + 6f, z), new Vector3(2.0f, 6f, 1f), _cloth);
                b.transform.rotation = Quaternion.LookRotation(new Vector3(Square.x - x, 0f, Square.y - z));
            }
        }

        static void BuildBoundary(Transform parent)
        {
            string[] names = { "North", "South", "East", "West" };
            Vector3[] pos = { new Vector3(0, 15, 246f), new Vector3(0, 15, -146f), new Vector3(150f, 15, 50f), new Vector3(-150f, 15, 50f) };
            Vector3[] size = { new Vector3(310, 50, 2), new Vector3(310, 50, 2), new Vector3(2, 50, 400), new Vector3(2, 50, 400) };
            for (int i = 0; i < 4; i++)
            {
                var w = new GameObject("Boundary_" + names[i], typeof(BoxCollider));
                w.transform.SetParent(parent, false);
                w.transform.position = pos[i];
                w.GetComponent<BoxCollider>().size = size[i];
            }
        }

        static void BuildAreaTitles(Transform parent)
        {
            var root = Group(parent, "AreaTitles");
            Zone(root, "The Dark City", "A city that forgot how to die", 0f, -112f, 30f);
            Zone(root, "The Silent Streets", "Nothing here is asleep", 0f, -50f, 30f);
            Zone(root, "The Old House", "Someone lived here once", -16f, 0f, 14f);
            Zone(root, "The District Gate", "The road to the core", 0f, 64f, 18f);
            Zone(root, "The Bound Square", "Where the power is chained", Square.x, Square.y, 40f);
        }

        static void Zone(Transform parent, string title, string subtitle, float x, float z, float radius)
        {
            var go = new GameObject("Zone_" + title);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x, Ground(x, z), z);
            var t = go.AddComponent<AreaTitleTrigger>();
            t.title = title; t.subtitle = subtitle; t.radius = radius;
        }

        /// <summary>Low drifting ash over the streets: gives depth and motion to the fog.</summary>
        static void BuildMist(Transform parent)
        {
            foreach (var spec in new[] { (new Vector3(0f, 6f, -50f), new Vector3(30f, 10f, 170f)), (new Vector3(0f, 6f, 142f), new Vector3(90f, 12f, 90f)) })
            {
                var go = new GameObject("Ash");
                go.transform.SetParent(parent, false);
                go.transform.position = spec.Item1;
                var ps = go.AddComponent<ParticleSystem>();
                var main = ps.main; main.loop = true; main.startLifetime = 14f; main.startSpeed = 0.3f; main.startSize = 0.06f;
                main.startColor = new Color(0.8f, 0.6f, 0.55f, 0.55f); main.gravityModifier = 0.01f; main.maxParticles = 2200; main.simulationSpace = ParticleSystemSimulationSpace.World;
                var em = ps.emission; em.rateOverTime = 150f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = spec.Item2;
                var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
                vel.x = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f); vel.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f); vel.y = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
                var r = go.GetComponent<ParticleSystemRenderer>();
                r.material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                r.material.SetColor("_BaseColor", new Color(0.85f, 0.7f, 0.65f, 0.7f));
            }
        }

        // ---------------------------------------------------------------------
        // Lighting, player, systems
        // ---------------------------------------------------------------------

        static void SetupLighting()
        {
            // the blood moon: a dim red directional light whose disc is drawn by the procedural sky, hanging over the far end of the street
            var moon = new GameObject("BloodMoon", typeof(Light)).GetComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(1f, 0.16f, 0.10f);
            moon.intensity = 1.5f;
            moon.shadows = LightShadows.Soft;
            moon.transform.rotation = Quaternion.Euler(24f, 188f, 0f);
            RenderSettings.sun = moon;
            var fill = new GameObject("ColdFill", typeof(Light)).GetComponent<Light>();
            fill.type = LightType.Directional; fill.color = new Color(0.55f, 0.45f, 0.95f); fill.intensity = 0.5f; fill.shadows = LightShadows.None;
            fill.transform.rotation = Quaternion.Euler(52f, 18f, 0f);

            string path = MatDir + "/DarkCity_Sky.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (sky == null) { sky = new Material(Shader.Find("Skybox/Procedural")); AssetDatabase.CreateAsset(sky, path); }
            sky.SetColor("_SkyTint", new Color(0.42f, 0.12f, 0.30f));
            sky.SetColor("_GroundColor", new Color(0.12f, 0.07f, 0.12f));
            sky.SetFloat("_Exposure", 0.62f);
            sky.SetFloat("_AtmosphereThickness", 0.55f);
            sky.SetFloat("_SunSize", 0.05f);
            sky.SetFloat("_SunSizeConvergence", 3f);
            sky.EnableKeyword("_SUNDISK_HIGH_QUALITY");
            sky.DisableKeyword("_SUNDISK_NONE"); sky.DisableKeyword("_SUNDISK_SIMPLE");
            sky.SetFloat("_SunDisk", 2f);
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.34f, 0.26f, 0.44f);
            RenderSettings.ambientEquatorColor = new Color(0.26f, 0.20f, 0.30f);
            RenderSettings.ambientGroundColor = new Color(0.08f, 0.07f, 0.10f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0105f;
            RenderSettings.fogColor = new Color(0.20f, 0.11f, 0.19f);
        }

        static void AddVolume()
        {
            var source = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostProfile);
            if (source == null) return;
            string path = Dir + "/DarkCity_Post.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CopyAsset(PostProfile, path);
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null) return;
            if (profile.TryGet(out UnityEngine.Rendering.Universal.ColorAdjustments grade)) { grade.contrast.Override(14f); grade.postExposure.Override(0.9f); }
            if (profile.TryGet(out UnityEngine.Rendering.Universal.Bloom bloom)) { bloom.intensity.Override(0.9f); bloom.threshold.Override(1.0f); }
            EditorUtility.SetDirty(profile);
            var vol = new GameObject("Global Volume", typeof(Volume)).GetComponent<Volume>();
            vol.isGlobal = true; vol.sharedProfile = profile;
        }

        static void BuildPlayerAndSystems()
        {
            var spawn = new GameObject("PlayerSpawn").transform;
            spawn.position = new Vector3(0f, Ground(0f, -118f) + 0.15f, -118f);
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
            var systems = new GameObject("_Systems");
            var hudGo = new GameObject("HUD", typeof(PlayerHUD)); hudGo.transform.SetParent(systems.transform);
            var mgrGo = new GameObject("GameplayManager", typeof(GameplayManager)); mgrGo.transform.SetParent(systems.transform);
            var so = new SerializedObject(mgrGo.GetComponent<GameplayManager>());
            SetString(so, "areaName", "The Dark City");
            SetString(so, "areaSubtitle", "A city that forgot how to die");
            SetRef(so, "playerSpawn", spawn); SetRef(so, "player", body); SetRef(so, "hud", hudGo.GetComponent<PlayerHUD>());
            so.ApplyModifiedPropertiesWithoutUndo();
            new GameObject("HotbarUI", typeof(HotbarUI)).transform.SetParent(systems.transform);
            new GameObject("InventoryUI", typeof(InventoryUI)).transform.SetParent(systems.transform);
            new GameObject("StatusRunesUI", typeof(StatusRunesUI)).transform.SetParent(systems.transform);
        }

        static void SetString(SerializedObject so, string prop, string value) { var p = so.FindProperty(prop); if (p != null) p.stringValue = value; }
        static void SetRef(SerializedObject so, string prop, Object value) { var p = so.FindProperty(prop); if (p != null) p.objectReferenceValue = value; }

        static void AddAudioDirector()
        {
            var director = new GameObject("SceneAudioDirector").AddComponent<SceneAudioDirector>();
            var so = new SerializedObject(director);
            SetRef(so, "musicLoop", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SourceFiles/SoundFX/Music_Suspenseful.ogg"));
            SetRef(so, "uiClick", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SourceFiles/SoundFX/SFX_PositiveSound01.ogg"));
            var amb = so.FindProperty("ambientVolume"); if (amb != null) amb.floatValue = 0.16f;
            var mus = so.FindProperty("musicVolume"); if (mus != null) mus.floatValue = 0.14f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------------------------------------------------------------------
        // Story pieces: the exit through the cathedral door, the portal, the Slave
        // ---------------------------------------------------------------------

        static void BuildExitAndPortal(Transform parent)
        {
            float y = Ground(0f, CathedralFrontZ);
            var door = new GameObject("SceneExit_EndOfNightmare");
            door.transform.SetParent(parent, false);
            door.transform.position = new Vector3(0f, y + 3f, CathedralFrontZ + 2.5f);
            var box = door.AddComponent<BoxCollider>(); box.size = new Vector3(9f, 6f, 4f); box.isTrigger = true;
            var exit = door.AddComponent<SceneExit>();
            exit.Configure("", true, "DORMANT\n\nThe Spell is watching.");

            var portal = new GameObject("FinalPortal");
            portal.transform.SetParent(parent, false);
            portal.transform.position = new Vector3(0f, y + 3.3f, CathedralFrontZ + 1.2f);
            var comp = portal.AddComponent<DarkCityPortal>();
            var disc = Prim(PrimitiveType.Quad, "PortalDisc", portal.transform, portal.transform.position, new Vector3(6.8f, 6.8f, 1f), PortalMaterial());
            disc.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            var l = new GameObject("PortalLight").AddComponent<Light>();
            l.transform.SetParent(portal.transform, true);
            l.transform.position = portal.transform.position + Vector3.back * 2.5f;
            l.type = LightType.Point; l.color = new Color(0.6f, 0.25f, 1f); l.range = 22f; l.intensity = 7f;
            var so = new SerializedObject(comp);
            SetRef(so, "disc", disc.transform); SetRef(so, "glow", l);
            so.ApplyModifiedPropertiesWithoutUndo();
            portal.SetActive(true);
            // door model in front of the black doorway is part of the cathedral mesh; add an iron gate leaning open beside the portal
            PlaceModel("large_castle_door", new Vector3(-6.1f, y, CathedralFrontZ - 0.9f), 120f, 6.2f, parent);
            PlaceModel("large_castle_door", new Vector3(6.1f, y, CathedralFrontZ - 0.9f), -120f, 6.2f, parent, true);
        }

        static Material PortalMaterial()
        {
            string tp = TexDir + "/portal_swirl.png";
            const int S = 256;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = (x - S / 2f) / (S / 2f), dy = (y - S / 2f) / (S / 2f);
                    float r = Mathf.Sqrt(dx * dx + dy * dy), a = Mathf.Atan2(dy, dx);
                    float arms = 0.5f + 0.5f * Mathf.Sin(a * 3f + r * 11f);
                    float edge = Mathf.Clamp01((1f - r) * 5f);
                    float v = Mathf.Clamp01(arms * (1f - r * 0.6f)) * edge;
                    px[y * S + x] = new Color(0.55f + 0.4f * v, 0.2f + 0.2f * v, 1f, edge * (0.35f + 0.65f * v));
                }
            tex.SetPixels(px);
            File.WriteAllBytes(tp, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(tp);
            var ti = (TextureImporter)AssetImporter.GetAtPath(tp); ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport();

            string path = MatDir + "/City_Portal.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(mat, path); }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tp));
            mat.SetColor("_BaseColor", new Color(1.3f, 0.8f, 2f, 1f));
            mat.SetFloat("_Surface", 1f); mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", 5f); mat.SetFloat("_DstBlend", 10f); mat.SetFloat("_ZWrite", 0f); mat.SetFloat("_Cull", 0f);
            mat.renderQueue = 3000; mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void BuildSlaveGlimpses(Transform parent)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Dormant/Prefabs/Slave.prefab");
            if (prefab == null) { Debug.LogWarning("[DarkCity] Slave prefab missing: run Dormant > Setup Slave Character"); return; }
            // Beat 3: in the old house's yard, he speaks and fades before the player can reach him
            var a = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            a.name = "Slave_OldHouse";
            a.transform.position = new Vector3(-17.5f, Ground(-17.5f, -3f), -3f);
            a.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            var ga = a.AddComponent<SlaveGlimpse>();
            ga.lines = new[]
            {
                "The Slave: \"You shouldn't be here...\"", "Nael: \"Who are you?\"", "The Slave: \"A prisoner... just like you.\"",
                "Nael: \"What is this place?\"", "The Slave: \"A city that forgot how to die.\""
            };
            ga.triggerRange = 9f;
            // Beat 7: when the Sovereign falls he appears over the dais for a moment, then leaves with the dark energy
            var b = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            b.name = "Slave_AfterGuardian";
            b.transform.position = new Vector3(Square.x, Ground(Square.x, Square.y) + 0.8f, Square.y + 6f);
            var gb = b.AddComponent<SlaveGlimpse>();
            gb.lines = new[]
            {
                "Nael: \"What's inside that creature?\"", "The Slave: \"Something that should never be free.\"",
                "The Slave: \"The Spell is watching you, Sleeper.\""
            };
            gb.onBossDefeated = true;
            gb.secondsPerLine = 2.8f;
        }

        // ---------------------------------------------------------------------
        // Enemies: awakened versions of the old monsters
        // ---------------------------------------------------------------------

        static void PlaceEnemies()
        {
            var group = new GameObject("Enemies").transform;
            const Dormant.Enemies.EnemyRank A = Dormant.Enemies.EnemyRank.Awakened;
            const Dormant.Enemies.EnemyType Ac = Dormant.Enemies.EnemyType.DrownedAcolyte, Hd = Dormant.Enemies.EnemyType.BellHound, Sc = Dormant.Enemies.EnemyType.CarapaceScavenger;
            var spots = new (Dormant.Enemies.EnemyType t, float x, float z, float yaw, float patrol)[]
            {
                (Ac, -4f, -84f, 0f, 4f), (Ac, 5f, -70f, 180f, 4f), (Sc, -2f, -52f, 0f, 3f),
                (Hd, 3f, -30f, 180f, 8f), (Ac, -5f, -22f, 0f, 3f), (Hd, 0f, -8f, 180f, 8f), (Sc, 4f, 6f, 180f, 3f),
                (Ac, -4f, 26f, 180f, 3f), (Hd, 4f, 40f, 180f, 8f), (Sc, 0f, 52f, 180f, 2f),
                (Ac, -3f, 78f, 180f, 3f), (Ac, 3f, 84f, 180f, 3f), (Hd, 0f, 94f, 180f, 8f),
                (Sc, -14f, 124f, 140f, 3f), (Sc, 14f, 126f, 220f, 3f), (Hd, 0f, 112f, 180f, 8f),
                (Ac, -16f, 148f, 90f, 3f), (Ac, 16f, 148f, 270f, 3f), (Hd, -8f, 164f, 180f, 8f), (Hd, 8f, 164f, 180f, 8f)
            };
            Physics.SyncTransforms();
            foreach (var s in spots)
            {
                var go = Dormant.Enemies.CreatureVisuals.CreateEnemy(s.t, A, new Vector3(s.x, Ground(s.x, s.z) + 0.4f, s.z), s.yaw, s.patrol, group);
                Physics.SyncTransforms();
            }
        }
    }
}
