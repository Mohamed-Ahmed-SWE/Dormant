using System.Collections.Generic;
using System.IO;
using System.Linq;
using Dormant.Audio;
using Dormant.Duel;
using Dormant.Player;
using Dormant.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Dormant.EditorTools
{
    /// <summary>
    /// Menu: Dormant > Build Team Arena.
    /// Builds Assets/_Dormant/Scenes/TeamArena.unity: the square map of the Team Battle (shooter) mode. The White team holds the
    /// south base, the Black team the north base, a gem floats in the middle, and the player spawns at the White base.
    /// The map is mirrored north/south so neither team has the better cover.
    /// </summary>
    public static class TeamArenaBuilder
    {
        static string ScenePathOf(ArenaMapInfo map) => $"Assets/_Dormant/Scenes/{map.scene}.unity";
        const string MatDir = "Assets/_Dormant/Environment/Materials";
        const string RockTex = "Assets/_Dormant/Environment/Textures/rock_dark.png";
        const string PostPath = "Assets/_Dormant/Environment/ForgottenShore_Post.asset";
        const string Model = "Assets/_Dormant/Characters/Nael/Nael.fbx";
        const float Half = 30f;

        [MenuItem("Dormant/Build Team Arena")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.isPlaying = false;
                Debug.LogWarning("[Dormant] The game was running, so it was stopped. Choose Dormant > Build Team Arena again.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            foreach (var map in ArenaMaps.All) BuildOne(map);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        static void BuildOne(ArenaMapInfo map)
        {
            bool night = map.id == "hollow_court";
            string suffix = night ? "2" : "";
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var rock = AssetDatabase.LoadAssetAtPath<Texture2D>(RockTex);

            var floorMat = night ? Mat("Floor2", new Color(1.1f, 1.35f, 1.9f), rock, 14f, 0.35f) : Mat("Floor", new Color(1.9f, 1.85f, 2.0f), rock, 14f, 0.15f);
            var wallMat = night ? Mat("Wall2", new Color(1.2f, 1.4f, 1.9f), rock, 6f, 0.1f) : Mat("Wall", new Color(1.5f, 1.5f, 1.7f), rock, 6f, 0.1f);
            var coverMat = night ? Mat("Cover2", new Color(1.5f, 1.8f, 2.4f), rock, 2f, 0.2f) : Mat("Cover", new Color(2.1f, 1.95f, 1.8f), rock, 2f, 0.12f);
            var whiteMat = Mat("TeamWhite", new Color(0.78f, 0.78f, 0.82f), null, 1f, 0.3f, new Color(0.06f, 0.06f, 0.07f));
            var blackMat = Mat("TeamBlack", new Color(0.035f, 0.035f, 0.04f), null, 1f, 0.3f, new Color(0.035f, 0.0f, 0.0f));
            var gemMat = Mat("Gem", new Color(0.3f, 0.9f, 1f), null, 1f, 0.9f, new Color(0.5f, 2.2f, 2.8f));
            var gunMat = Mat("Gun", new Color(0.10f, 0.10f, 0.12f), null, 1f, 0.5f);
            var tracerMat = UnlitMat("Tracer", new Color(1f, 0.85f, 0.45f));

            var level = new GameObject("Level_" + map.scene).transform;
            BuildMap(level, map, floorMat, wallMat, coverMat, whiteMat, blackMat, gemMat, out Transform gem);
            SetupLighting(night);

            var systems = BuildPlayerAndSystems();
            var ctrl = systems.GetComponentInChildren<TeamArenaController>();
            if (ctrl != null) ctrl.gem = gem;

            BuildTeams(level, gunMat, tracerMat);
            BuildCrates();
            BuildKitPickups();
            AddAudioDirector(night ? "Music_Ethereal.ogg" : "Music_Suspenseful.ogg");
            // no post-processing volume: the shore's grade tints every dark surface crimson, which made the Black team look red
            foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                c.clearFlags = night ? CameraClearFlags.SolidColor : CameraClearFlags.Skybox;
                if (night) c.backgroundColor = new Color(0.015f, 0.025f, 0.05f);
            }

            string path = ScenePathOf(map);
            EditorSceneManager.SaveScene(scene, path);
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!list.Exists(s => s.path == path)) list.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
            Debug.Log($"[Dormant] Team Arena map {map.title} built: {path}  (suffix '{suffix}')");
        }

        // ---------------------------------------------------------------------
        // Map
        // ---------------------------------------------------------------------

        static void BuildMap(Transform level, ArenaMapInfo map, Material floor, Material wall, Material cover, Material white, Material black, Material gemMat, out Transform gem)
        {
            gem = null;
            Box(level, "Floor", new Vector3(0f, -0.5f, 0f), new Vector3(Half * 2f, 1f, Half * 2f), floor);

            // perimeter walls (the square map)
            float wy = 2.5f, t = 1.5f, len = Half * 2f + t * 2f;
            Box(level, "Wall_N", new Vector3(0f, wy, Half + t * 0.5f), new Vector3(len, 5f, t), wall);
            Box(level, "Wall_S", new Vector3(0f, wy, -Half - t * 0.5f), new Vector3(len, 5f, t), wall);
            Box(level, "Wall_E", new Vector3(Half + t * 0.5f, wy, 0f), new Vector3(t, 5f, len), wall);
            Box(level, "Wall_W", new Vector3(-Half - t * 0.5f, wy, 0f), new Vector3(t, 5f, len), wall);

            // team bases: a coloured pad, two banner poles with cloth, a tinted light
            foreach (int s in new[] { -1, 1 })
            {
                var mat = s < 0 ? white : black;
                string team = s < 0 ? "White" : "Black";
                Box(level, team + "_Pad", new Vector3(0f, 0.03f, s * 24f), new Vector3(16f, 0.06f, 7f), mat, false);
                foreach (int x in new[] { -7, 7 })
                {
                    Box(level, team + "_Pole", new Vector3(x, 3.5f, s * 27.5f), new Vector3(0.25f, 7f, 0.25f), wall);
                    Box(level, team + "_Banner", new Vector3(x, 5.2f, s * 27.5f), new Vector3(2.6f, 3.4f, 0.06f), mat, false);
                }
                var light = new GameObject(team + "_BaseLight", typeof(Light)).GetComponent<Light>();
                light.transform.SetParent(level, false);
                light.transform.position = new Vector3(0f, 6f, s * 24f);
                light.type = LightType.Point;
                light.range = 22f;
                light.intensity = 3.5f;
                light.color = s < 0 ? new Color(0.85f, 0.92f, 1f) : new Color(0.6f, 0.55f, 0.95f);
                light.shadows = LightShadows.None;
            }

            // cover from the map's data (the lobby thumbnail is drawn from the same list)
            int n = 0;
            foreach (var c in map.covers)
                Box(level, "Cover_" + n++, new Vector3(c.x, c.h * 0.5f, c.z), new Vector3(c.w, c.h, c.d), cover);

            if (map.centerGem)
            {
                // centre: floating gem above the plinth (the plinth is part of the cover list)
                var g = Box(level, "CenterGem", new Vector3(0f, 2.2f, 0f), new Vector3(0.9f, 1.4f, 0.9f), gemMat, false);
                g.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
                gem = g.transform;
                var gl = new GameObject("GemLight", typeof(Light)).GetComponent<Light>();
                gl.transform.SetParent(level, false);
                gl.transform.position = new Vector3(0f, 3f, 0f);
                gl.type = LightType.Point;
                gl.color = new Color(0.4f, 0.9f, 1f);
                gl.intensity = 5f;
                gl.range = 14f;
            }
            else
            {
                // glowing caps on the pillars, a few cold lights between them
                foreach (var c in map.covers)
                {
                    if (c.h < 3f) continue;
                    Box(level, "PillarCap", new Vector3(c.x, c.h + 0.12f, c.z), new Vector3(c.w + 0.25f, 0.25f, c.d + 0.25f), gemMat, false);
                }
                foreach (var p in new[] { new Vector3(-18f, 5f, 0f), new Vector3(18f, 5f, 0f), new Vector3(0f, 5f, -6f), new Vector3(0f, 5f, 6f) })
                {
                    var pl = new GameObject("CourtLight", typeof(Light)).GetComponent<Light>();
                    pl.transform.SetParent(level, false);
                    pl.transform.position = p;
                    pl.type = LightType.Point;
                    pl.color = new Color(0.45f, 0.85f, 1f);
                    pl.intensity = 4f;
                    pl.range = 16f;
                    pl.shadows = LightShadows.None;
                }
            }
        }

        /// <summary>Loot crates in open ground, mirrored north/south: six weapon crates, four medic, four ammo.</summary>
        static void BuildCrates()
        {
            var root = new GameObject("LootCrates").transform;
            void Crate(CrateKind kind, float x, float z)
            {
                var go = new GameObject(kind + "Crate");
                go.transform.SetParent(root, false);
                go.transform.position = new Vector3(x, 0f, z);
                go.transform.rotation = Quaternion.Euler(0f, (x * 13f + z * 7f) % 40f - 20f, 0f);
                go.AddComponent<ArenaCrate>().kind = kind;
            }
            foreach (int s in new[] { -1, 1 })
            {
                Crate(CrateKind.Weapon, 17f, 6f * s);
                Crate(CrateKind.Weapon, -17f, 6f * s);
                Crate(CrateKind.Weapon, 0f, 17f * s);
                Crate(CrateKind.Medic, 9f * s, 14f * s);
                Crate(CrateKind.Medic, -9f * s, 14f * s);
                Crate(CrateKind.Ammo, 24f * s, 0f);
                Crate(CrateKind.Ammo, 0f, 6.5f * s);
            }
        }

        /// <summary>You start with bare hands. One sword lies right in front of each base; one shield is hidden in a far corner of each half.</summary>
        static void BuildKitPickups()
        {
            var root = new GameObject("KitPickups").transform;
            void Pickup(string id, string item, Vector3 pos, bool sword)
            {
                var go = new GameObject(id);
                go.transform.SetParent(root, false);
                go.transform.position = pos;
                var col = go.AddComponent<SphereCollider>();
                col.isTrigger = true;
                col.radius = 1.4f;
                var p = go.AddComponent<Dormant.World.ItemPickup>();
                p.Configure(id, Dormant.World.ItemPickup.Kind.Memory, item, 1);
                if (sword) p.UseSwordLook();
            }
            foreach (int s in new[] { -1, 1 })
            {
                string team = s < 0 ? "white" : "black";
                Pickup("arena_sword_" + team, "ashen_sword", new Vector3(0f, 1.0f, 19f * s), true);
                Pickup("arena_shield_" + team, "shield", new Vector3(27.5f * s, 1.0f, 12f * s), false);
            }
        }

        static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, bool collide = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collide) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        // ---------------------------------------------------------------------
        // Teams
        // ---------------------------------------------------------------------

        static void BuildTeams(Transform level, Material gunMat, Material tracerMat)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            var clipsGuid = AssetDatabase.FindAssets("t:MovesetClips").FirstOrDefault();
            var clips = clipsGuid != null ? AssetDatabase.LoadAssetAtPath<MovesetClips>(AssetDatabase.GUIDToAssetPath(clipsGuid)) : null;
            if (model == null || clips == null) { Debug.LogWarning("[Dormant] Paladin model or MovesetClips missing: the teams were not placed."); return; }
            var avatar = AssetDatabase.LoadAllAssetsAtPath(Model).OfType<Avatar>().FirstOrDefault();

            var slots = new[] { new Vector2(-9f, 15f), new Vector2(-3f, 12f), new Vector2(4f, 16f), new Vector2(10f, 12f) };
            var white = new List<TeamActor>();
            var black = new List<TeamActor>();
            var roots = new Dictionary<TeamSide, Transform>
            {
                { TeamSide.White, new GameObject("Team_White").transform },
                { TeamSide.Black, new GameObject("Team_Black").transform },
            };
            for (int i = 0; i < slots.Length; i++)
            {
                foreach (var side in new[] { TeamSide.White, TeamSide.Black })
                {
                    if (side == TeamSide.White && i == 3) continue;     // the fourth White slot is the player
                    float z = side == TeamSide.White ? -slots[i].y : slots[i].y;
                    float x = side == TeamSide.White ? slots[i].x : -slots[i].x;
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(model, roots[side]);
                    go.name = $"{side}_Soldier{i + 1}";
                    go.transform.position = new Vector3(x, 0f, z);
                    var anim = go.GetComponent<Animator>();
                    if (anim == null) anim = go.AddComponent<Animator>();
                    if (avatar != null && anim.avatar == null) anim.avatar = avatar;
                    anim.applyRootMotion = false;
                    var col = go.AddComponent<CapsuleCollider>();
                    col.center = new Vector3(0f, 0.9f, 0f);
                    col.height = 1.8f;
                    col.radius = 0.35f;

                    var a = go.AddComponent<TeamActor>();
                    a.side = side;
                    a.clip = clips.firingRifle;
                    a.moveClip = clips.strafing;
                    a.backClip = clips.runBackwards;
                    a.shoot = true;
                    a.animOffset = i * 0.43f + (side == TeamSide.Black ? 0.2f : 0f);
                    a.fireInterval = 0.45f + 0.08f * i;
                    a.gunMaterial = gunMat;
                    a.tracerMaterial = tracerMat;
                    (side == TeamSide.White ? white : black).Add(a);
                }
            }
            for (int i = 0; i < black.Count; i++)
            {
                black[i].target = white[Mathf.Min(i, white.Count - 1)].transform;
                if (i < white.Count) white[i].target = black[i].transform;
            }
        }

        // ---------------------------------------------------------------------
        // Player, systems, lighting
        // ---------------------------------------------------------------------

        static GameObject BuildPlayerAndSystems()
        {
            var spawn = new GameObject("PlayerSpawn").transform;
            spawn.position = new Vector3(0f, 0.15f, -24f);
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
            else Debug.LogWarning("[Dormant] No player prefab found.");

            var systems = new GameObject("_Systems");
            var hudGo = new GameObject("HUD", typeof(PlayerHUD));
            hudGo.transform.SetParent(systems.transform);
            var mgrGo = new GameObject("GameplayManager", typeof(GameplayManager));
            mgrGo.transform.SetParent(systems.transform);
            var so = new SerializedObject(mgrGo.GetComponent<GameplayManager>());
            SetString(so, "areaName", "Team Battle Arena");
            SetString(so, "areaSubtitle", "White against Black");
            SetRef(so, "playerSpawn", spawn);
            SetRef(so, "player", body);
            SetRef(so, "hud", hudGo.GetComponent<PlayerHUD>());
            so.ApplyModifiedPropertiesWithoutUndo();

            new GameObject("HotbarUI", typeof(HotbarUI)).transform.SetParent(systems.transform);
            new GameObject("InventoryUI", typeof(InventoryUI)).transform.SetParent(systems.transform);
            new GameObject("StatusRunesUI", typeof(StatusRunesUI)).transform.SetParent(systems.transform);
            new GameObject("TeamArenaController", typeof(TeamArenaController)).transform.SetParent(systems.transform);
            return systems;
        }

        static void SetupLighting(bool night)
        {
            if (night)
            {
                var moon = new GameObject("Moonlight", typeof(Light)).GetComponent<Light>();
                moon.type = LightType.Directional;
                moon.color = new Color(0.55f, 0.7f, 1f);
                moon.intensity = 0.9f;
                moon.shadows = LightShadows.Soft;
                moon.transform.rotation = Quaternion.Euler(58f, 35f, 0f);
                RenderSettings.sun = moon;
                RenderSettings.skybox = null;
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(0.20f, 0.26f, 0.42f);
                RenderSettings.ambientEquatorColor = new Color(0.14f, 0.18f, 0.30f);
                RenderSettings.ambientGroundColor = new Color(0.06f, 0.07f, 0.12f);
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogDensity = 0.012f;
                RenderSettings.fogColor = new Color(0.04f, 0.06f, 0.11f);
                return;
            }
            var sun = new GameObject("Dusklight", typeof(Light)).GetComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(0.95f, 0.88f, 0.82f);
            sun.intensity = 1.7f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(52f, -28f, 0f);
            RenderSettings.sun = sun;

            var sky = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/ForgottenShore_Sky.mat");
            if (sky != null) RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.50f, 0.55f, 0.66f);
            RenderSettings.ambientEquatorColor = new Color(0.36f, 0.38f, 0.44f);
            RenderSettings.ambientGroundColor = new Color(0.16f, 0.16f, 0.19f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.006f;
            RenderSettings.fogColor = new Color(0.22f, 0.24f, 0.30f);
        }

        static void AddVolume()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostPath);
            if (profile == null) return;
            var vol = new GameObject("Global Volume", typeof(Volume)).GetComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
        }

        static void AddAudioDirector(string musicFile)
        {
            var go = new GameObject("SceneAudioDirector");
            var director = go.AddComponent<SceneAudioDirector>();
            var so = new SerializedObject(director);
            SetRef(so, "musicLoop", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SourceFiles/SoundFX/" + musicFile));
            SetRef(so, "uiClick", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SourceFiles/SoundFX/SFX_PositiveSound01.ogg"));
            var mus = so.FindProperty("musicVolume"); if (mus != null) mus.floatValue = 0.14f;
            so.ApplyModifiedPropertiesWithoutUndo();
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

        // ---------------------------------------------------------------------
        // Materials
        // ---------------------------------------------------------------------

        static Material Mat(string name, Color color, Texture tex, float tiling, float smooth, Color? emission = null)
        {
            if (!AssetDatabase.IsValidFolder(MatDir)) Directory.CreateDirectory(MatDir);
            string path = $"{MatDir}/Arena_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            if (tex != null)
            {
                m.SetTexture("_BaseMap", tex);
                m.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
            }
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", 0.05f);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material UnlitMat(string name, Color color)
        {
            string path = $"{MatDir}/Arena_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
