using System;
using System.Collections.Generic;
using System.IO;
using Dormant.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Dormant.EditorTools
{
    /// <summary>
    /// Menu: Dormant > Winter Mountain > Build First Nightmare.
    /// Imports the Blender-authored Black Mountain (BlenderProject/ShadowSlave_FirstNightmare, exported by its 08_optimize.py)
    /// into the WinterMountain scene: a Unity Terrain from FN_Height/FN_Mask (.bytes), the FBX region groups (road dressing,
    /// architecture, caravan pre/post-attack, props, distant range), box/ramp colliders from FN_Collision, fires at FIRE_* anchors,
    /// rest points and area titles at the MK_* markers, and the player at MK_Spawn_Player.
    /// The Blender -> Unity axis mapping is measured from the spawn marker, not assumed.
    /// </summary>
    public static partial class WinterMountainBuilder
    {
        const string FNDir = "Assets/_Dormant/Environment/FirstNightmare";
        const string FNTerrainAsset = FNDir + "/FirstNightmare_Terrain.asset";
        static readonly string[] FNGroups = { "FN_Markers", "FN_Road", "FN_Architecture", "FN_Caravan_Pre", "FN_Caravan_Post", "FN_Props", "FN_Distant", "FN_Collision" };

        [Serializable] class FNTerrainMeta { public int resolution; public int mask_resolution; public float half_size; public float min_z; public float max_z; }
        [Serializable] class FNMarker { public string name; public string type; public float[] position; public float facing_yaw; }
        [Serializable] class FNMarkerFile { public FNMarker[] markers; }

        // Blender (bx, by, bz) -> Unity (ax * b[ix], bz, az * b[iz]); measured in FNDeriveMapping
        static int _fnIx = 0, _fnIz = 1;
        static float _fnAx = -1f, _fnAz = -1f;
        static Dictionary<string, Material> _fnMats;

        static Vector3 FNB2U(float bx, float by, float bz)
        {
            float[] b = { bx, by };
            return new Vector3(_fnAx * b[_fnIx], bz, _fnAz * b[_fnIz]);
        }

        static Vector2 FNU2B(float ux, float uz)
        {
            var b = new float[2];
            b[_fnIx] = ux / _fnAx;
            b[_fnIz] = uz / _fnAz;
            return new Vector2(b[0], b[1]);
        }

        [MenuItem("Dormant/Winter Mountain/Build First Nightmare")]
        public static void BuildFirstNightmare()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorApplication.isPlaying = false; Debug.LogWarning("[Dormant] Stopped Play mode. Build again."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            foreach (var g in FNGroups)
                if (AssetDatabase.LoadAssetAtPath<GameObject>($"{FNDir}/Models/{g}.fbx") == null)
                { Debug.LogError($"[Dormant] Missing {FNDir}/Models/{g}.fbx - run the Blender build_all.py with export first."); return; }

            _rnd = new System.Random(19);
            _frozen = false; _summitMap = false;
            EnsureFolders();
            FNConfigureImporters();
            _fnMats = new Dictionary<string, Material>();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            try
            {
                var level = new GameObject("Level_FirstNightmare").transform;
                EditorUtility.DisplayProgressBar("First Nightmare", "Markers and axis mapping", 0.05f);
                var markers = FNInstantiate("FN_Markers", level);
                if (!FNDeriveMapping(markers)) return;

                EditorUtility.DisplayProgressBar("First Nightmare", "Terrain", 0.15f);
                FNBuildTerrain();

                EditorUtility.DisplayProgressBar("First Nightmare", "Models", 0.45f);
                FNInstantiate("FN_Road", level);
                FNInstantiate("FN_Architecture", level);
                FNInstantiate("FN_Caravan_Pre", level);
                var post = FNInstantiate("FN_Caravan_Post", level);
                FNInstantiate("FN_Props", level);
                var distant = FNInstantiate("FN_Distant", level);
                var col = FNInstantiate("FN_Collision", level);
                FNColliders(col, post);
                foreach (var r in distant.GetComponentsInChildren<Renderer>(true))
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                EditorUtility.DisplayProgressBar("First Nightmare", "Materials", 0.6f);
                FNRemapMaterials(level);

                EditorUtility.DisplayProgressBar("First Nightmare", "Fires, rest points, titles", 0.7f);
                FNFires(level);
                FNRestAndTitles(level, markers);
                markers.gameObject.SetActive(false);   // marker empties stay in the scene as data
                post.gameObject.SetActive(false);      // aftermath state: enable FN_Caravan_Post and disable FN_Caravan_Pre
                post.name = "FN_Caravan_Post (aftermath state - enable to swap)";

                EditorUtility.DisplayProgressBar("First Nightmare", "Lighting, player, systems", 0.85f);
                SetupLighting();
                var moon = RenderSettings.sun;
                var toMoon = FNB2U(-0.78f, -0.32f, 0.55f).normalized;   // 06_lighting.MOON_DIR
                moon.transform.rotation = Quaternion.LookRotation(-toMoon);
                moon.intensity = 1.35f;
                RenderSettings.fogDensity = 0.0021f;
                RenderSettings.fogColor = new Color(0.07f, 0.085f, 0.14f);

                var sp = FNFind(markers, "MK_Spawn_Player");
                _spawnXZ = new Vector2(sp.position.x, sp.position.z);
                _areaName = "The Black Mountain";
                _areaSubtitle = "The First Nightmare";
                _h = new float[HeightRes, HeightRes];   // the shared player setup samples the old heightfield; FNPlacePlayer moves the player afterwards
                BuildPlayerAndSystems();
                FNPlacePlayer(sp);
                AddAudioDirector("Music_Ethereal.ogg");
                AddVolume();
                new GameObject("AmbientDirector").AddComponent<AmbientDirector>();
                new GameObject("SnowFall").AddComponent<SnowFall>();
                foreach (var c in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    c.clearFlags = CameraClearFlags.Skybox;
                    c.farClipPlane = Mathf.Max(c.farClipPlane, 3000f);
                }

                EditorSceneManager.SaveScene(scene, ScenePath);
                RegisterInBuildSettings();
                AssetDatabase.SaveAssets();
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
            Debug.Log("[Dormant] First Nightmare built: " + ScenePath + ". Spawn on the old road below the caravan's stone platform; the road is broken past it - climb the icy slope, follow the old stone path to the terrace, the stair and the Nameless Temple.");
        }

        // ----------------------------------------------------------------- import settings
        static void FNConfigureImporters()
        {
            foreach (var g in FNGroups)
            {
                var path = $"{FNDir}/Models/{g}.fbx";
                if (!(AssetImporter.GetAtPath(path) is ModelImporter imp)) continue;
                bool dirty = false;
                void Set<T>(T cur, T want, Action<T> apply) { if (!EqualityComparer<T>.Default.Equals(cur, want)) { apply(want); dirty = true; } }
                Set(imp.globalScale, 1f, v => imp.globalScale = v);
                Set(imp.useFileScale, true, v => imp.useFileScale = v);
                Set(imp.bakeAxisConversion, true, v => imp.bakeAxisConversion = v);
                Set(imp.importCameras, false, v => imp.importCameras = v);
                Set(imp.importLights, false, v => imp.importLights = v);
                Set(imp.importAnimation, false, v => imp.importAnimation = v);
                Set(imp.addCollider, false, v => imp.addCollider = v);
                Set(imp.materialImportMode, ModelImporterMaterialImportMode.ImportViaMaterialDescription, v => imp.materialImportMode = v);
                Set(imp.importBlendShapes, false, v => imp.importBlendShapes = v);
                if (dirty) imp.SaveAndReimport();
            }
        }

        static Transform FNInstantiate(string group, Transform parent)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{FNDir}/Models/{group}.fbx");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = group;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
            return go.transform;
        }

        static Transform FNFind(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        static FNMarker[] FNLoadMarkers()
        {
            var json = File.ReadAllText(Path.GetFullPath($"{FNDir}/gameplay_markers.json"));
            return JsonUtility.FromJson<FNMarkerFile>(json).markers;
        }

        static bool FNDeriveMapping(Transform markers)
        {
            var ms = FNLoadMarkers();
            FNMarker spawn = Array.Find(ms, m => m.name == "MK_Spawn_Player");
            FNMarker kill = Array.Find(ms, m => m.name == "MK_Event_Altar");
            var ts = FNFind(markers, "MK_Spawn_Player");
            var tk = FNFind(markers, "MK_Event_Altar");
            if (spawn == null || ts == null || kill == null || tk == null) { Debug.LogError("[Dormant] FN markers missing; cannot measure the axis mapping."); return false; }
            float best = float.MaxValue; int bi = 0; float bax = 1, baz = 1;
            for (int ix = 0; ix < 2; ix++)
                for (int sa = -1; sa <= 1; sa += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        _fnIx = ix; _fnIz = 1 - ix; _fnAx = sa; _fnAz = sz;
                        float e = (FNB2U(spawn.position[0], spawn.position[1], spawn.position[2]) - ts.position).sqrMagnitude
                                + (FNB2U(kill.position[0], kill.position[1], kill.position[2]) - tk.position).sqrMagnitude;
                        if (e < best) { best = e; bi = ix; bax = sa; baz = sz; }
                    }
            _fnIx = bi; _fnIz = 1 - bi; _fnAx = bax; _fnAz = baz;
            Debug.Log($"[Dormant] FN axis mapping: unity.x = {_fnAx} * b[{_fnIx}], unity.z = {_fnAz} * b[{_fnIz}], unity.y = b.z; residual {Mathf.Sqrt(best):0.###} m");
            if (Mathf.Sqrt(best) > 1f) Debug.LogWarning("[Dormant] FN marker positions do not match the JSON within 1 m - check the FBX scale.");
            return true;
        }

        // ----------------------------------------------------------------- terrain
        static void FNBuildTerrain()
        {
            var meta = JsonUtility.FromJson<FNTerrainMeta>(File.ReadAllText(Path.GetFullPath($"{FNDir}/Terrain/FN_Terrain.json")));
            var raw = File.ReadAllBytes(Path.GetFullPath($"{FNDir}/Terrain/FN_Height.bytes"));
            var mask = File.ReadAllBytes(Path.GetFullPath($"{FNDir}/Terrain/FN_Mask.bytes"));
            int res = meta.resolution, mres = meta.mask_resolution;
            float half = meta.half_size, size = half * 2f, range = meta.max_z - meta.min_z;

            var data = new TerrainData { heightmapResolution = res, size = new Vector3(size, range, size) };
            var hm = new float[res, res];
            for (int zi = 0; zi < res; zi++)
                for (int xi = 0; xi < res; xi++)
                {
                    float ux = -half + xi * size / (res - 1), uz = -half + zi * size / (res - 1);
                    var b = FNU2B(ux, uz);
                    int col = Mathf.Clamp(Mathf.RoundToInt((b.x + half) / size * (res - 1)), 0, res - 1);
                    int row = Mathf.Clamp(Mathf.RoundToInt((b.y + half) / size * (res - 1)), 0, res - 1);
                    int k = (row * res + col) * 2;
                    hm[zi, xi] = (raw[k] | (raw[k + 1] << 8)) / 65535f;
                }
            data.SetHeights(0, 0, hm);
            AssetDatabase.DeleteAsset(FNTerrainAsset);
            AssetDatabase.CreateAsset(data, FNTerrainAsset);

            var snow = Layer("FN_Snow", PHTex(TexSet("snow_02", "diff")), PHTex(TexSet("snow_02", "nor_gl"), normal: true), 6f, 0.3f, new Color(0.80f, 0.82f, 0.88f));
            var rock = Layer("FN_RockBlack", PHTex(TexSet("dark_rock", "diff")), PHTex(TexSet("dark_rock", "nor_gl"), normal: true), 10f, 0.2f, new Color(0.24f, 0.24f, 0.28f));
            var trod = Layer("FN_Trampled", PHTex(TexSet("rocky_trail", "diff")), PHTex(TexSet("rocky_trail", "nor_gl"), normal: true), 5f, 0.1f, new Color(0.46f, 0.45f, 0.48f));
            var pave = Layer("FN_OldPaving", PHTex(TexSet("cobblestone_large_01", "diff")), PHTex(TexSet("cobblestone_large_01", "nor_gl"), normal: true), 3f, 0.15f, new Color(0.45f, 0.45f, 0.5f));
            data.terrainLayers = new[] { snow, rock, trod, pave };
            const int SR = 1024;
            data.alphamapResolution = SR;
            var maps = new float[SR, SR, 4];
            for (int zi = 0; zi < SR; zi++)
                for (int xi = 0; xi < SR; xi++)
                {
                    float nx = (xi + 0.5f) / SR, nz = (zi + 0.5f) / SR;
                    float ux = -half + nx * size, uz = -half + nz * size;
                    float slope = data.GetSteepness(nx, nz);
                    var b = FNU2B(ux, uz);
                    int mc = Mathf.Clamp((int)((b.x + half) / size * mres), 0, mres - 1);
                    int mr = Mathf.Clamp((int)((b.y + half) / size * mres), 0, mres - 1);
                    float mR = mask[(mr * mres + mc) * 2] / 255f, mG = mask[(mr * mres + mc) * 2 + 1] / 255f;
                    float breakup = Noise(ux, uz, 0.045f, 71f);
                    float rockW = Smooth(30f, 44f, slope + breakup * 8f);
                    float wR = mR * (1f - 0.6f * rockW);
                    float wG = mG * (1f - 0.6f * rockW);
                    float wRock = rockW * (1f - Mathf.Max(wR, wG));
                    float wSnow = Mathf.Max(0f, 1f - wRock - wR - wG);
                    float sum = wSnow + wRock + wR + wG + 1e-5f;
                    maps[zi, xi, 0] = wSnow / sum; maps[zi, xi, 1] = wRock / sum;
                    maps[zi, xi, 2] = wR / sum; maps[zi, xi, 3] = wG / sum;
                }
            data.SetAlphamaps(0, 0, maps);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            var go = Terrain.CreateTerrainGameObject(data);
            go.name = "Terrain_BlackMountain";
            go.transform.position = new Vector3(-half, meta.min_z, -half);
            go.isStatic = true;
            var t = go.GetComponent<Terrain>();
            t.heightmapPixelError = 3f;
            t.basemapDistance = 500f;
            t.drawInstanced = true;
        }

        // ----------------------------------------------------------------- colliders
        static void FNColliders(Transform col, Transform post)
        {
            foreach (var mf in col.GetComponentsInChildren<MeshFilter>(true))
            {
                var go = mf.gameObject;
                if (go.name.Contains("Terrain")) { UnityEngine.Object.DestroyImmediate(go); continue; }   // the Unity Terrain collides
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                var mr = go.GetComponent<MeshRenderer>();
                if (mr) UnityEngine.Object.DestroyImmediate(mr);
                UnityEngine.Object.DestroyImmediate(mf);
                go.isStatic = true;
                if (go.name.Contains("Caravan_Post")) go.transform.SetParent(post, true);   // toggles with the aftermath state
            }
        }

        // ----------------------------------------------------------------- materials (Blender contract -> SnowSurface)
        static Material FNMat(string key)
        {
            if (_fnMats.TryGetValue(key, out var m)) return m;
            switch (key)
            {
                case "M_Rock_Black": m = TexSetSurface("FN_Rock_Black", "dark_rock", new Color(0.30f, 0.30f, 0.34f), true, 5f, 0.5f); break;
                case "M_Snow_Dirty": m = TexSetSurface("FN_Snow_Dirty", "snow_02", new Color(0.82f, 0.84f, 0.9f), true, 4f, 0f); break;
                case "M_Ice": m = Mat("FN_Ice", new Color(0.55f, 0.66f, 0.76f), null, 1f, 0.92f, null); break;
                case "M_Marble_Black": m = TexSetSurface("FN_Marble_Black", "stone_block_wall", new Color(0.13f, 0.13f, 0.155f), true, 3f, 0.35f, 1.7f); break;
                case "M_Marble_Black_Smooth": m = TexSetSurface("FN_Marble_Black_Smooth", "stone_block_wall", new Color(0.09f, 0.09f, 0.11f), true, 3f, 0f, 2.2f); break;
                case "M_Stone_Paving": m = TexSetSurface("FN_Stone_Paving", "cobblestone_large_01", new Color(0.40f, 0.40f, 0.44f), true, 3f, 0.12f); break;
                case "M_Stone_Weathered": m = TexSetSurface("FN_Stone_Weathered", "castle_wall_slates", new Color(0.40f, 0.40f, 0.44f), true, 3f, 0.25f); break;
                case "M_Wood_Aged": m = WoodMat; break;
                case "M_Iron_Rusted": m = Mat("FN_Iron_Rusted", new Color(0.17f, 0.13f, 0.11f), null, 1f, 0.35f, null); break;
                case "M_Cloth_Coarse": m = Mat("FN_Cloth_Coarse", new Color(0.34f, 0.30f, 0.26f), null, 1f, 0.05f, null); break;
                case "M_Leather": m = Mat("FN_Leather", new Color(0.22f, 0.14f, 0.09f), null, 1f, 0.25f, null); break;
                case "M_Bone": m = Mat("FN_Bone", new Color(0.60f, 0.56f, 0.48f), null, 1f, 0.2f, null); break;
                case "M_Ember": m = Mat("FN_Ember", new Color(0.06f, 0.035f, 0.02f), null, 1f, 0.1f, new Color(2.2f, 0.75f, 0.18f)); break;
                case "M_Stain_Dark": m = Mat("FN_Stain_Dark", new Color(0.09f, 0.03f, 0.03f), null, 1f, 0.45f, null); break;
                case "M_Distant_Rock": m = TexSetSurface("FN_Distant_Rock", "rock_face_03", new Color(0.30f, 0.31f, 0.36f), true, 40f, 0.8f); break;
                default: m = null; break;
            }
            _fnMats[key] = m;
            return m;
        }

        static void FNRemapMaterials(Transform root)
        {
            int n = 0, miss = 0;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    var key = mats[i].name;
                    int dot = key.IndexOf('.');
                    if (dot > 0) key = key.Substring(0, dot);
                    var m = FNMat(key);
                    if (m != null) { mats[i] = m; n++; } else miss++;
                }
                r.sharedMaterials = mats;
            }
            Debug.Log($"[Dormant] FN materials remapped: {n} slots ({miss} left as imported)");
        }

        // ----------------------------------------------------------------- fires, rest points, area titles
        static void FNFires(Transform root)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("FIRE_")) continue;
                bool brazier = t.name.Contains("Brazier"), smoulder = t.name.Contains("Smoulder");
                float s = brazier ? 0.55f : smoulder ? 0.4f : t.name.Contains("Bonfire") ? 1.25f : 0.8f;
                var fx = new GameObject("Fire");
                fx.transform.SetParent(t, false);
                fx.transform.position = t.position + Vector3.down * (brazier ? 0.05f : 0.35f);
                fx.AddComponent<CampfireFX>().Configure(s, !brazier);
                var lg = new GameObject("FireLight");
                lg.transform.SetParent(t, false);
                lg.transform.position = t.position + Vector3.up * 0.9f * s;
                var light = lg.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, 0.55f, 0.24f);
                light.intensity = 7f * s;
                light.range = 18f * s;
                light.shadows = s > 1f ? LightShadows.Soft : LightShadows.None;
                AddFlicker(lg, light.intensity);
            }
        }

        static void FNRestAndTitles(Transform level, Transform markers)
        {
            void Rest(string mk, string id, string title)
            {
                var t = FNFind(markers, mk);
                if (t == null) return;
                var go = new GameObject("Rest_" + id);
                go.transform.SetParent(level);
                go.transform.position = t.position;
                go.AddComponent<Campfire>().Configure(id, title);
            }
            Rest("MK_Rest_Camp", "FN_Camp", "The Stone Platform");
            Rest("MK_Rest_Alcove", "FN_Alcove", "The Hidden Alcove");
            Rest("MK_Rest_HiddenCave", "FN_Cave", "The Small Cave");

            void Title(string mk, string title, string sub, float radius)
            {
                var t = FNFind(markers, mk);
                if (t == null) return;
                var go = new GameObject("Zone_" + title);
                go.transform.SetParent(level);
                go.transform.position = t.position;
                var z = go.AddComponent<AreaTitleTrigger>();
                z.title = title; z.subtitle = sub; z.radius = radius;
            }
            Title("MK_Spawn_Player", "The Mountain Road", "Old and crumbling, above a sea of nothing", 30f);
            Title("MK_Encounter_Caravan", "The Stone Platform", "Where the caravan rests", 24f);
            Title("MK_Event_Rockfall", "The Fallen Road", "There is no way but up", 28f);
            Title("MK_Checkpoint_natural_ascent", "The Frozen Slope", "Ice on black stone", 22f);
            Title("MK_Checkpoint_pilgrim_path", "The Old Stone Path", "Someone walked here, long ago", 22f);
            Title("MK_Checkpoint_intermediate_terrace", "The Pilgrims' Terrace", "", 18f);
            Title("MK_Checkpoint_staircase_top", "The Nameless Temple", "Forgotten, but not empty", 34f);
        }

        static void FNPlacePlayer(Transform sp)
        {
            var ms = FNLoadMarkers();
            var m = Array.Find(ms, x => x.name == "MK_Spawn_Player");
            var dirB = new Vector2(Mathf.Cos(m.facing_yaw), Mathf.Sin(m.facing_yaw));
            var dir = FNB2U(dirB.x, dirB.y, 0f);
            dir.y = 0f;
            var rot = Quaternion.LookRotation(dir.normalized, Vector3.up);
            var pos = sp.position + Vector3.up * 0.15f;
            var spawn = GameObject.Find("PlayerSpawn");
            if (spawn) spawn.transform.SetPositionAndRotation(pos, rot);
            var tpc = UnityEngine.Object.FindFirstObjectByType<StarterAssets.ThirdPersonController>(FindObjectsInactive.Include);
            if (tpc) tpc.transform.SetPositionAndRotation(pos, rot);
        }
    }
}
