using System.Collections.Generic;
using System.IO;
using Dormant.Audio;
using Dormant.Combat;
using Dormant.Player;
using Dormant.UI;
using Dormant.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Dormant.EditorTools
{
    /// <summary>
    /// Menu: Dormant > Build Week 1 Scenes.
    /// Rebuilds the Title scene and the Drowned Chapel grey-box from scratch, creates the Player prefab variant
    /// and sets the build scene list. Safe to run again (it overwrites those two scenes).
    /// Once the level designer starts hand-editing the chapel, stop re-running the chapel part.
    /// </summary>
    public static class Week1SceneBuilder
    {
        const string Root = "Assets/_Dormant";
        const string ScenesDir = Root + "/Scenes";
        const string MatDir = Root + "/Materials";
        const string PrefabDir = Root + "/Prefabs";
        const string TitlePath = ScenesDir + "/Title.unity";
        const string ChapelPath = ScenesDir + "/DrownedChapel.unity";
        const string PlayerSource = "Assets/_Unused/Prefabs/PlayerRobot.prefab";
        const string PlayerVariant = PrefabDir + "/Player.prefab";
        const string PostProfile = "Assets/SourceFiles/Settings/Postprocessing Profile.asset";

        static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();

        [MenuItem("Dormant/Build Week 1 Scenes")]
        public static void BuildAll()
        {
            EnsureFolders();
            BuildTitleScene();
            BuildChapelScene();
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(TitlePath, true),
                new EditorBuildSettingsScene(ChapelPath, true),
            };
            EditorSceneManager.OpenScene(TitlePath);
            Debug.Log("[Dormant] Week 1 scenes built: Title + DrownedChapel. Press Play in Title to start.");
        }

        [MenuItem("Dormant/Open Title Scene")]
        public static void OpenTitle() => EditorSceneManager.OpenScene(TitlePath);

        [MenuItem("Dormant/Open Drowned Chapel")]
        public static void OpenChapel() => EditorSceneManager.OpenScene(ChapelPath);

        static void EnsureFolders()
        {
            foreach (var dir in new[] { Root, ScenesDir, MatDir, PrefabDir })
            {
                if (AssetDatabase.IsValidFolder(dir)) continue;
                var parent = Path.GetDirectoryName(dir).Replace('\\', '/');
                AssetDatabase.CreateFolder(parent, Path.GetFileName(dir));
            }
        }

        // =====================================================================
        // Title
        // =====================================================================

        static void BuildTitleScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.04f, 0.06f);

            AddAudioDirector("Music_Ethereal.ogg");
            new GameObject("TitleScreen", typeof(TitleScreen));

            EditorSceneManager.SaveScene(scene, TitlePath);
        }

        // =====================================================================
        // Drowned Chapel grey-box
        // =====================================================================

        static void BuildChapelScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupLighting();
            AddAudioDirector("Music_Suspenseful.ogg");

            var level = new GameObject("Level_DrownedChapel").transform;
            BuildLayout(level);

            // spawn point (start courtyard, facing north toward the routes)
            var spawn = new GameObject("PlayerSpawn").transform;
            spawn.position = new Vector3(0f, 0.1f, -8f);
            spawn.rotation = Quaternion.identity;

            var player = CreatePlayer(spawn);

            // practice dummies in the start courtyard
            var dummies = new GameObject("TrainingDummies").transform;
            Dummy(dummies, new Vector3(-5f, 0f, 3f));
            Dummy(dummies, new Vector3(0f, 0f, 5f));
            Dummy(dummies, new Vector3(5f, 0f, 3f));

            // systems
            var systems = new GameObject("_Systems");
            var hudGo = new GameObject("HUD", typeof(PlayerHUD));
            hudGo.transform.SetParent(systems.transform);
            var mgrGo = new GameObject("GameplayManager", typeof(GameplayManager));
            mgrGo.transform.SetParent(systems.transform);
            var mgr = new SerializedObject(mgrGo.GetComponent<GameplayManager>());
            mgr.FindProperty("playerSpawn").objectReferenceValue = spawn;
            mgr.FindProperty("player").objectReferenceValue = player;
            mgr.FindProperty("hud").objectReferenceValue = hudGo.GetComponent<PlayerHUD>();
            mgr.ApplyModifiedPropertiesWithoutUndo();

            // post-processing from the template
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostProfile);
            if (profile != null)
            {
                var vol = new GameObject("Global Volume", typeof(Volume)).GetComponent<Volume>();
                vol.isGlobal = true;
                vol.sharedProfile = profile;
            }

            EditorSceneManager.SaveScene(scene, ChapelPath);
            // Memories, hotbar, inventory and status runes (also available as its own menu item)
            InventoryContentBuilder.ApplyToOpenChapel();
            EditorSceneManager.SaveScene(scene, ChapelPath);
        }

        static void SetupLighting()
        {
            var sun = new GameObject("Moonlight", typeof(Light)).GetComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(0.55f, 0.65f, 0.85f);
            sun.intensity = 0.35f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.10f, 0.12f, 0.16f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.022f;
            RenderSettings.fogColor = new Color(0.04f, 0.06f, 0.09f);
        }

        /// <summary>
        /// The template's PlayerRobot prefab keeps its controller on a child called "Robot"
        /// (cameras are siblings). Our components go on that child. Returns the Robot object.
        /// </summary>
        static GameObject CreatePlayer(Transform spawn)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerSource);
            GameObject variant = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerVariant);

            if (variant == null)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
                inst.name = "Player";
                var body = inst.GetComponentInChildren<StarterAssets.ThirdPersonController>(true).gameObject;
                // the template's own fall-respawn script conflicts with GameplayManager
                foreach (var r in body.GetComponents<MonoBehaviour>())
                    if (r != null && r.GetType().Name == "RespawnPlayer") Object.DestroyImmediate(r);
                var health = body.AddComponent<Health>();
                var so = new SerializedObject(health);
                so.FindProperty("maxHealth").intValue = 5;
                so.ApplyModifiedPropertiesWithoutUndo();
                body.AddComponent<PlayerLockOn>();
                body.AddComponent<PlayerCombat>();
                variant = PrefabUtility.SaveAsPrefabAsset(inst, PlayerVariant);
                Object.DestroyImmediate(inst);
            }

            var player = (GameObject)PrefabUtility.InstantiatePrefab(variant);
            var robot = player.GetComponentInChildren<StarterAssets.ThirdPersonController>(true).gameObject;
            robot.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
            return robot;
        }

        static void Dummy(Transform parent, Vector3 pos)
        {
            var d = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            d.name = "TrainingDummy";
            d.transform.SetParent(parent);
            d.transform.position = pos + Vector3.up;
            d.GetComponent<Renderer>().sharedMaterial = Mat("Dummy", new Color(0.55f, 0.45f, 0.32f));
            var h = d.AddComponent<Health>();
            var so = new SerializedObject(h);
            so.FindProperty("maxHealth").intValue = 60;
            so.ApplyModifiedPropertiesWithoutUndo();
            d.AddComponent<LockOnTarget>();
            d.AddComponent<TrainingDummy>();
        }

        // ---------------------------------------------------------------------
        // Layout (metres, +Z = north). Floors have their top surface at y = 0.
        //
        //   Start courtyard  z -12..12   (spawn, campfire, dummies)
        //   Junction hall    z  12..24
        //   Three routes     z  24..64   Shadow (west, roofed) | Fire (centre, braziers) | Guard (east, columns)
        //                    cross-passages at z 44 (shadow<->fire) and z 52 (fire<->guard)
        //   Antechamber      z  64..78   (second campfire, boss door)
        //   Bell arena       z  78..110  (Bell Warden fight, week 2)
        // ---------------------------------------------------------------------

        const float WallH = 6f;

        static void BuildLayout(Transform level)
        {
            var stone = Mat("Stone_Floor", new Color(0.22f, 0.23f, 0.25f));
            var wall = Mat("Stone_Wall", new Color(0.32f, 0.33f, 0.36f));
            var shadow = Mat("Route_Shadow", new Color(0.20f, 0.16f, 0.28f));
            var fire = Mat("Route_Fire", new Color(0.36f, 0.22f, 0.14f));
            var guard = Mat("Route_Guard", new Color(0.20f, 0.27f, 0.36f));
            var bell = Mat("Arena_Bell", new Color(0.30f, 0.28f, 0.22f));
            var water = Mat("Dark_Water", new Color(0.02f, 0.05f, 0.08f));
            var accent = Mat("Accent_Gate", new Color(0.79f, 0.70f, 0.49f));
            var runeShadow = Mat("Rune_Shadow", new Color(0.46f, 0.28f, 0.72f), true);
            var runeFire = Mat("Rune_Fire", new Color(0.95f, 0.38f, 0.12f), true);
            var runeGuard = Mat("Rune_Guard", new Color(0.24f, 0.58f, 0.86f), true);

            // ---- Start courtyard ----
            var start = Zone(level, "Zone_StartCourtyard");
            Floor(start, -12, 12, -12, 12, stone);
            WallZ(start, -12, -12, 12, wall);
            WallX(start, -12, -12, 12, wall);
            WallX(start, 12, -12, 12, wall);
            WallZ(start, 12, -12, 12, wall, new Vector2(-4, 4));
            Arch(start, new Vector3(0f, 0f, 12f), 8f, wall, accent);
            Campfire(start, "Campfire_Start", new Vector3(0f, 0f, -3f));
            ScatterStones(start, new Vector3(-8f, 0f, 5f), new Vector3(-3f, 0f, 7f), wall);
            ScatterStones(start, new Vector3(8f, 0f, 5f), new Vector3(3f, 0f, 7f), wall);

            // ---- Junction hall ----
            var junction = Zone(level, "Zone_Junction");
            Floor(junction, -30, 34, 12, 24, stone);
            WallZ(junction, 12, -30, -12, wall);
            WallZ(junction, 12, 12, 34, wall);
            WallX(junction, -30, 12, 24, wall);
            WallX(junction, 34, 12, 24, wall);
            WallZ(junction, 24, -30, 34, wall, new Vector2(-28, -22), new Vector2(-10, 10), new Vector2(18, 32));
            Arch(junction, new Vector3(-25f, 0f, 24f), 6f, shadow, runeShadow);
            Arch(junction, new Vector3(0f, 0f, 24f), 14f, fire, runeFire);
            Arch(junction, new Vector3(25f, 0f, 24f), 14f, guard, runeGuard);
            RuneMarker(junction, new Vector3(-25f, 0f, 20f), runeShadow);
            RuneMarker(junction, new Vector3(0f, 0f, 20f), runeFire);
            RuneMarker(junction, new Vector3(25f, 0f, 20f), runeGuard);

            // ---- Shadow route (west): narrow, roofed, dark, pillars to hide behind ----
            var sh = Zone(level, "Zone_Route_Shadow");
            Floor(sh, -28, -22, 24, 64, shadow);
            WallX(sh, -28, 24, 64, wall);
            WallX(sh, -22, 24, 64, wall, new Vector2(42, 46));
            Box(sh, "Roof", new Vector3(-25f, 4.75f, 44f), new Vector3(7f, 0.5f, 40f), wall);
            for (int i = 0; i < 4; i++)
                Box(sh, "CoverPillar", new Vector3(i % 2 == 0 ? -26.6f : -23.4f, 1.5f, 30f + i * 9f), new Vector3(1.2f, 3f, 1.2f), wall);

            // ---- Fire route (centre): open courtyard with braziers and oil jars ----
            var fi = Zone(level, "Zone_Route_Fire");
            Floor(fi, -10, 10, 24, 64, fire);
            WallX(fi, -10, 24, 64, wall, new Vector2(42, 46));
            WallX(fi, 10, 24, 64, wall, new Vector2(50, 54));
            for (int i = 0; i < 6; i++)
            {
                float x = i % 2 == 0 ? -6f : 6f;
                float z = 30f + (i / 2) * 12f;
                Brazier(fi, new Vector3(x, 0f, z));
                Cylinder(fi, "OilJar", new Vector3(x * 0.5f, 0.4f, z + 3f), new Vector3(0.6f, 0.4f, 0.6f), fire);
            }

            // ---- Guard route (east): wide hall, two rows of columns ----
            var gu = Zone(level, "Zone_Route_Guard");
            Floor(gu, 18, 32, 24, 64, guard);
            WallX(gu, 18, 24, 64, wall, new Vector2(50, 54));
            WallX(gu, 32, 24, 64, wall);
            for (int i = 0; i < 5; i++)
            {
                Box(gu, "Column", new Vector3(21f, WallH / 2f, 28f + i * 8f), new Vector3(1.4f, WallH, 1.4f), wall);
                Box(gu, "Column", new Vector3(29f, WallH / 2f, 28f + i * 8f), new Vector3(1.4f, WallH, 1.4f), wall);
            }
            PointLight(gu, "HallLamp", new Vector3(25f, 4.5f, 36f), new Color(0.7f, 0.8f, 1f), 1.5f, 14f);
            PointLight(gu, "HallLamp", new Vector3(25f, 4.5f, 54f), new Color(0.7f, 0.8f, 1f), 1.5f, 14f);

            // ---- Cross-passages so players can mix routes ----
            var cross = Zone(level, "Zone_CrossPassages");
            Floor(cross, -22, -10, 42, 46, stone);
            WallZ(cross, 42, -22, -10, wall);
            WallZ(cross, 46, -22, -10, wall);
            Floor(cross, 10, 18, 50, 54, stone);
            WallZ(cross, 50, 10, 18, wall);
            WallZ(cross, 54, 10, 18, wall);

            // ---- Antechamber ----
            var ante = Zone(level, "Zone_Antechamber");
            Floor(ante, -30, 34, 64, 78, stone);
            WallZ(ante, 64, -30, 34, wall, new Vector2(-28, -22), new Vector2(-10, 10), new Vector2(18, 32));
            WallX(ante, -30, 64, 78, wall);
            WallX(ante, 34, 64, 78, wall);
            WallZ(ante, 78, -30, 34, wall, new Vector2(-4, 4));
            Arch(ante, new Vector3(0f, 0f, 78f), 8f, wall, accent);
            Campfire(ante, "Campfire_Boss", new Vector3(0f, 0f, 70f));
            var gate = Box(ante, "BossGate_Mist", new Vector3(0f, 2.5f, 78f), new Vector3(8f, 5f, 0.2f), accent);
            Object.DestroyImmediate(gate.GetComponent<Collider>()); // walk-through marker for now

            // ---- Bell arena ----
            var arena = Zone(level, "Zone_BellArena");
            Floor(arena, -16, 16, 78, 110, bell);
            WallX(arena, -16, 78, 110, wall);
            WallX(arena, 16, 78, 110, wall);
            WallZ(arena, 110, -16, 16, wall);
            for (int i = 0; i < 3; i++)
            {
                float z = 86f + i * 10f;
                Box(arena, "StainedGlass", new Vector3(-15.35f, 3.2f, z), new Vector3(0.18f, 2.8f, 3.2f), runeShadow);
                Box(arena, "StainedGlass", new Vector3(15.35f, 3.2f, z), new Vector3(0.18f, 2.8f, 3.2f), runeGuard);
            }
            foreach (var p in new[] { new Vector3(-11, 0, 83), new Vector3(11, 0, 83), new Vector3(-11, 0, 105), new Vector3(11, 0, 105) })
            {
                Cylinder(arena, "BellPillar", p + Vector3.up * 6f, new Vector3(2f, 6f, 2f), wall);
                Cylinder(arena, "Bell", p + Vector3.up * 13f, new Vector3(2.2f, 0.9f, 2.2f), accent);
            }
            var bossMarker = new GameObject("BossSpawn_BellWarden").transform;
            bossMarker.SetParent(arena);
            bossMarker.position = new Vector3(0f, 0f, 100f);
            bossMarker.rotation = Quaternion.Euler(0f, 180f, 0f);

            // ---- Flood water below everything (falling in respawns you) ----
            var w = Box(level, "DarkWater", new Vector3(2f, -6f, 49f), new Vector3(140f, 0.2f, 150f), water);
            Object.DestroyImmediate(w.GetComponent<Collider>());
        }

        // ---------------- helpers ----------------

        static Transform Zone(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent);
            return t;
        }

        static GameObject Box(Transform parent, string name, Vector3 centre, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = centre;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.isStatic = true;
            return go;
        }

        static GameObject Cylinder(Transform parent, string name, Vector3 centre, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = centre;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.isStatic = true;
            return go;
        }

        static void Floor(Transform parent, float x0, float x1, float z0, float z1, Material mat) =>
            Box(parent, "Floor", new Vector3((x0 + x1) / 2f, -0.5f, (z0 + z1) / 2f), new Vector3(x1 - x0, 1f, z1 - z0), mat);

        /// <summary>Wall running along X at a fixed z, from x0 to x1, with optional gaps (x ranges).</summary>
        static void WallZ(Transform parent, float z, float x0, float x1, Material mat, params Vector2[] gaps)
        {
            foreach (var seg in Segments(x0, x1, gaps))
                Box(parent, "Wall", new Vector3((seg.x + seg.y) / 2f, WallH / 2f, z), new Vector3(seg.y - seg.x, WallH, 1f), mat);
        }

        /// <summary>Wall running along Z at a fixed x, from z0 to z1, with optional gaps (z ranges).</summary>
        static void WallX(Transform parent, float x, float z0, float z1, Material mat, params Vector2[] gaps)
        {
            foreach (var seg in Segments(z0, z1, gaps))
                Box(parent, "Wall", new Vector3(x, WallH / 2f, (seg.x + seg.y) / 2f), new Vector3(1f, WallH, seg.y - seg.x), mat);
        }

        static IEnumerable<Vector2> Segments(float a, float b, Vector2[] gaps)
        {
            var list = new List<Vector2>(gaps);
            list.Sort((p, q) => p.x.CompareTo(q.x));
            float cur = a;
            foreach (var g in list)
            {
                if (g.x > cur) yield return new Vector2(cur, g.x);
                cur = Mathf.Max(cur, g.y);
            }
            if (b > cur) yield return new Vector2(cur, b);
        }

        static void Campfire(Transform parent, string name, Vector3 pos)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent);
            root.position = pos;
            var logs = Cylinder(root, "Logs", pos + Vector3.up * 0.15f, new Vector3(1.2f, 0.15f, 1.2f), Mat("Campfire_Logs", new Color(0.25f, 0.15f, 0.1f)));
            Object.DestroyImmediate(logs.GetComponent<Collider>());
            var flame = Cylinder(root, "Flame", pos + Vector3.up * 0.6f, new Vector3(0.5f, 0.35f, 0.5f), Mat("Campfire_Flame", new Color(1f, 0.55f, 0.2f), true));
            Object.DestroyImmediate(flame.GetComponent<Collider>());
            PointLight(root, "FireLight", pos + Vector3.up * 1.2f, new Color(1f, 0.6f, 0.3f), 4f, 10f);
        }

        static void Arch(Transform parent, Vector3 centre, float width, Material stone, Material keystone)
        {
            float postHeight = 4.3f;
            float postOffset = width * 0.5f - 0.45f;
            Box(parent, "ArchPillar", centre + new Vector3(-postOffset, postHeight * 0.5f, 0f),
                new Vector3(0.9f, postHeight, 1.1f), stone);
            Box(parent, "ArchPillar", centre + new Vector3(postOffset, postHeight * 0.5f, 0f),
                new Vector3(0.9f, postHeight, 1.1f), stone);

            float radius = Mathf.Max(1f, width * 0.5f - 0.35f);
            for (int i = 0; i < 7; i++)
            {
                float angle = Mathf.Lerp(-65f, 65f, i / 6f);
                float radians = angle * Mathf.Deg2Rad;
                var block = Box(parent, i == 3 ? "ArchKeystone" : "ArchStone",
                    centre + new Vector3(Mathf.Sin(radians) * radius, postHeight + Mathf.Cos(radians) * radius * 0.28f, 0f),
                    new Vector3(width / 7f + 0.15f, 0.8f, 1.1f), i == 3 ? keystone : stone);
                block.transform.rotation = Quaternion.Euler(0f, 0f, -angle * 0.55f);
            }
        }

        static void RuneMarker(Transform parent, Vector3 position, Material glow)
        {
            Box(parent, "RunePedestal", position + Vector3.up * 0.55f, new Vector3(0.9f, 1.1f, 0.9f),
                Mat("Stone_Wall", new Color(0.32f, 0.33f, 0.36f)));
            Box(parent, "RouteRune", position + Vector3.up * 1.25f, new Vector3(0.48f, 0.8f, 0.08f), glow);
            PointLight(parent, "RuneLight", position + Vector3.up * 1.8f, glow.GetColor("_EmissionColor"), 0.8f, 5f);
        }

        static void ScatterStones(Transform parent, Vector3 a, Vector3 b, Material stone)
        {
            Box(parent, "Rubble", a + Vector3.up * 0.3f, new Vector3(1.3f, 0.6f, 0.9f), stone);
            Box(parent, "Rubble", b + Vector3.up * 0.2f, new Vector3(0.8f, 0.4f, 1.1f), stone);
        }

        static void AddAudioDirector(string musicFile)
        {
            var go = new GameObject("SceneAudioDirector");
            var director = go.AddComponent<SceneAudioDirector>();
            var serialized = new SerializedObject(director);
            serialized.FindProperty("ambientLoop").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SourceFiles/SoundFX/SFX_AmbienceClose.ogg");
            serialized.FindProperty("musicLoop").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/SourceFiles/SoundFX/{musicFile}");
            serialized.FindProperty("uiClick").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SourceFiles/SoundFX/SFX_PositiveSound01.ogg");
            serialized.FindProperty("ambientVolume").floatValue = 0.16f;
            serialized.FindProperty("musicVolume").floatValue = 0.12f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Brazier(Transform parent, Vector3 pos)
        {
            var root = new GameObject("Brazier").transform;
            root.SetParent(parent);
            root.position = pos;
            Cylinder(root, "Stand", pos + Vector3.up * 0.6f, new Vector3(0.5f, 0.6f, 0.5f), Mat("Stone_Wall", Color.gray));
            var bowl = Cylinder(root, "Coals", pos + Vector3.up * 1.3f, new Vector3(1f, 0.1f, 1f), Mat("Campfire_Flame", new Color(1f, 0.55f, 0.2f), true));
            Object.DestroyImmediate(bowl.GetComponent<Collider>());
            PointLight(root, "BrazierLight", pos + Vector3.up * 2f, new Color(1f, 0.55f, 0.25f), 3f, 8f);
        }

        static void PointLight(Transform parent, string name, Vector3 pos, Color color, float intensity, float range)
        {
            var l = new GameObject(name, typeof(Light)).GetComponent<Light>();
            l.transform.SetParent(parent);
            l.transform.position = pos;
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
        }

        static Material Mat(string name, Color color, bool emissive = false)
        {
            if (Mats.TryGetValue(name, out var cached) && cached != null) return cached;
            string path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                mat = new Material(shader);
                mat.SetColor("_BaseColor", color);
                mat.SetFloat("_Smoothness", 0.15f);
                if (emissive)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", color * 2.5f);
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
                AssetDatabase.CreateAsset(mat, path);
            }
            Mats[name] = mat;
            return mat;
        }
    }
}
