using System;
using System.Collections.Generic;
using System.IO;
using Dormant.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Dormant.EditorTools
{
    /// <summary>
    /// Menu: Dormant > Winter Mountain > Build Frozen Citadel (v3 "Black Mountain boss level" of the Blender pipeline).
    /// Imports BlenderProject/FrozenMountainCitadel (exported by its 08_optimize.py) into WinterMountain.unity:
    ///  - Unity Terrain from FN_Height / FN_Mask (snow, frozen rock on steep ground, the 4 m trail, the camp)
    ///  - architecture, props, frozen waterfalls and the outer ring of ground / ranges, materials remapped onto Dormant/SnowSurface
    ///  - cliffs, rocks and dead trees placed from dressing.json using the project's own Poly Haven models (real textures + LODs),
    ///    each cliff face turned to face outward from its measured mesh normals; pines from the project's pine meshes
    ///  - BoxColliders from walk_surfaces.json / props_solids.json (stairs = one solid ramp per flight), MeshCollider on the outer ring
    ///  - fires/torches at FIRE_/TORCH_ anchors, area titles and the spawn in the caravan camp from gameplay_markers.json
    /// Axis mapping: Unity (x, y, z) = Blender (x, z, y)  (FBX with bakeAxisConversion; checked against the spawn marker).
    /// </summary>
    public static partial class WinterMountainBuilder
    {
        const string FCDir = "Assets/_Dormant/Environment/FrozenCitadel";
        const string FCTerrainAsset = FCDir + "/FrozenCitadel_Terrain.asset";
        static readonly string[] FCGroups = { "FN2_Markers", "FN2_Architecture", "FN2_Props", "FN2_CaveIce", "FN2_Distant", "FN2_Cliffs" };
        static readonly string[] FCAssetOnly = { "FN2_ArenaVariants" };     // imported as assets (destructible variants), not placed
        // floors whose round edge must collide exactly (the box colliders are inscribed squares)
        static readonly string[] FCMeshColliderNames = { "ARC_Arena_Floor", "ARC_Arena_Platform", "ARC_Terrace_Floor", "ARC_StairTurn" };

        [Serializable] class FCTerrainMeta { public int resolution; public int mask_resolution; public int mask_channels; public float half_size; public float min_z; public float max_z; }
        [Serializable] class FCMarker { public string name; public string type; public float[] position; public float facing_yaw; public string title; public string subtitle; public float radius; }
        [Serializable] class FCMarkerFile { public FCMarker[] markers; }
        [Serializable] class FCBox { public string name; public float[] c; public float[] size; public float yaw; public float pitch; }
        [Serializable] class FCBoxFile { public FCBox[] walk; public FCBox[] solid; }
        [Serializable] class FCDress { public string model; public string kind; public float[] pos; public float[] @out; public float yaw; public float[] scale; public float target_h; public float target_size; public float widen; public int variant; public float[] m16; public bool collider; }
        [Serializable] class FCVeg { public string model; public string kind; public float[] pos; public float yaw; public float scale; public float target_size; public int variant; }
        [Serializable] class FCDressFile { public FCDress[] rocks; public FCVeg[] vegetation; }

        static Vector3 B(float x, float y, float z) => new Vector3(x, z, y);
        static Vector3 B(float[] p) => new Vector3(p[0], p[2], p[1]);
        static Dictionary<string, Material> _fcMats;
        static readonly Dictionary<string, Vector3> _fcFacing = new Dictionary<string, Vector3>();

        static T FCJson<T>(string file) => JsonUtility.FromJson<T>(File.ReadAllText(Path.GetFullPath($"{FCDir}/Data/{file}")));

        [MenuItem("Dormant/Winter Mountain/Build Frozen Citadel")]
        public static void BuildFrozenCitadel()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorApplication.isPlaying = false; Debug.LogWarning("[Dormant] Stopped Play mode. Build again."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            foreach (var g in FCGroups)
                if (AssetDatabase.LoadAssetAtPath<GameObject>($"{FCDir}/Models/{g}.fbx") == null)
                { Debug.LogError($"[Dormant] Missing {FCDir}/Models/{g}.fbx - run the Blender build_all.py with export first."); return; }
            _rnd = new System.Random(23);
            _frozen = false; _summitMap = false;
            _fcMats = new Dictionary<string, Material>();
            _fcFacing.Clear();
            EnsureFolders();
            FCConfigureImporters();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            try
            {
                var level = new GameObject("Level_FrozenCitadel").transform;
                EditorUtility.DisplayProgressBar("Frozen Citadel", "Terrain", 0.1f);
                FCBuildTerrain();
                EditorUtility.DisplayProgressBar("Frozen Citadel", "Models", 0.35f);
                var markers = FCInstantiate("FN2_Markers", level);
                FCCheckMapping(markers);
                FCInstantiate("FN2_Architecture", level);
                FCInstantiate("FN2_Props", level);
                var ice = FCInstantiate("FN2_CaveIce", level);
                ice.name = "FN2_Ice";
                foreach (var mf in level.GetComponentsInChildren<MeshFilter>(true))
                    foreach (var n in FCMeshColliderNames)
                        if (mf.name.StartsWith(n)) { mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh; break; }
                var distant = FCInstantiate("FN2_Distant", level);
                foreach (var r in distant.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                foreach (var mf in distant.GetComponentsInChildren<MeshFilter>(true))     // the outer ring continues the ground past the map edge
                    mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;   // (a single-mesh FBX puts DIS_Outer on the root)
                FCRemapMaterials(level);
                EditorUtility.DisplayProgressBar("Frozen Citadel", "Cliffs, rocks, trees", 0.55f);
                FCDressing(level);
                EditorUtility.DisplayProgressBar("Frozen Citadel", "Colliders", 0.75f);
                FCColliders(level);
                FCFires(level);
                FCAreas(level);
                markers.gameObject.SetActive(false);
                EditorUtility.DisplayProgressBar("Frozen Citadel", "Lighting, player", 0.88f);
                SetupLighting();
                FCAtmosphere(level);
                var sp = Array.Find(FCJson<FCMarkerFile>("gameplay_markers.json").markers, m => m.name == "MK_Spawn_Player");
                var spPos = B(sp.position);
                _spawnXZ = new Vector2(spPos.x, spPos.z);
                _areaName = "The Frozen Mountain";
                _areaSubtitle = "Slave Caravan Camp";
                _h = new float[HeightRes, HeightRes];
                BuildPlayerAndSystems();
                var dirB = new Vector2(Mathf.Cos(sp.facing_yaw), Mathf.Sin(sp.facing_yaw));
                var rot = Quaternion.LookRotation(new Vector3(dirB.x, 0f, dirB.y), Vector3.up);
                var pos = spPos + Vector3.up * 0.2f;
                var spawn = GameObject.Find("PlayerSpawn");
                if (spawn) spawn.transform.SetPositionAndRotation(pos, rot);
                var tpc = UnityEngine.Object.FindFirstObjectByType<StarterAssets.ThirdPersonController>(FindObjectsInactive.Include);
                if (tpc) tpc.transform.SetPositionAndRotation(pos, rot);
                AddAudioDirector("Music_Ethereal.ogg");
                AddVolume();
                FCGrade();
                new GameObject("AmbientDirector").AddComponent<AmbientDirector>();
                var snow = new GameObject("SnowFall").AddComponent<SnowFall>();
                var so = new SerializedObject(snow);                 // lighter, wind-driven snow
                so.FindProperty("rate").intValue = 300;
                so.FindProperty("wind").vector2Value = new Vector2(2.2f, 0.7f);
                so.FindProperty("colour").colorValue = new Color(0.86f, 0.88f, 0.92f, 0.7f);
                so.ApplyModifiedPropertiesWithoutUndo();
                foreach (var c in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                { c.clearFlags = CameraClearFlags.Skybox; c.farClipPlane = Mathf.Max(c.farClipPlane, 2500f); }
                EditorSceneManager.SaveScene(scene, ScenePath);
                RegisterInBuildSettings();
                AssetDatabase.SaveAssets();
            }
            finally { EditorUtility.ClearProgressBar(); }
            Debug.Log("[Dormant] Black Mountain built: " + ScenePath + ". Caravan -> the ancient road -> the broken terrace -> the stair -> the summit arena (the Mountain King's encounter).");
        }

        static void FCConfigureImporters()
        {
            var all = new List<string>(FCGroups); all.AddRange(FCAssetOnly);
            foreach (var g in all)
            {
                if (!(AssetImporter.GetAtPath($"{FCDir}/Models/{g}.fbx") is ModelImporter imp)) continue;
                bool dirty = !imp.bakeAxisConversion || imp.materialImportMode != ModelImporterMaterialImportMode.ImportViaMaterialDescription || imp.importCameras || imp.importLights || imp.addCollider;
                imp.globalScale = 1f; imp.useFileScale = true; imp.bakeAxisConversion = true;
                imp.importCameras = false; imp.importLights = false; imp.importAnimation = false; imp.addCollider = false;
                imp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                if (dirty) imp.SaveAndReimport();
            }
        }

        static Transform FCInstantiate(string group, Transform parent)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{FCDir}/Models/{group}.fbx");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = group;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true)) r.gameObject.isStatic = true;
            return go.transform;
        }

        static void FCCheckMapping(Transform markers)
        {
            var sp = Array.Find(FCJson<FCMarkerFile>("gameplay_markers.json").markers, m => m.name == "MK_Spawn_Player");
            foreach (var t in markers.GetComponentsInChildren<Transform>(true))
                if (t.name == "MK_Spawn_Player")
                {
                    float err = Vector3.Distance(t.position, B(sp.position));
                    if (err > 0.5f) Debug.LogWarning($"[Dormant] Frozen Citadel axis check: spawn marker off by {err:0.00} m - FBX axis settings changed?");
                    else Debug.Log($"[Dormant] Frozen Citadel axis check OK ({err:0.000} m)");
                }
        }

        // ----------------------------------------------------------------- terrain
        static void FCBuildTerrain()
        {
            var meta = JsonUtility.FromJson<FCTerrainMeta>(File.ReadAllText(Path.GetFullPath($"{FCDir}/Terrain/FN_Terrain.json")));
            var raw = File.ReadAllBytes(Path.GetFullPath($"{FCDir}/Terrain/FN_Height.bytes"));
            var mask = File.ReadAllBytes(Path.GetFullPath($"{FCDir}/Terrain/FN_Mask.bytes"));
            int res = meta.resolution, mres = meta.mask_resolution, ch = Mathf.Max(1, meta.mask_channels);
            float half = meta.half_size, size = half * 2f, range = meta.max_z - meta.min_z;
            var data = new TerrainData { heightmapResolution = res, size = new Vector3(size, range, size) };
            var hm = new float[res, res];
            for (int zi = 0; zi < res; zi++)
                for (int xi = 0; xi < res; xi++)
                {
                    int k = (zi * res + xi) * 2;          // Unity x = Blender x, Unity z = Blender y: same row/col layout
                    hm[zi, xi] = (raw[k] | (raw[k + 1] << 8)) / 65535f;
                }
            data.SetHeights(0, 0, hm);
            AssetDatabase.DeleteAsset(FCTerrainAsset);
            AssetDatabase.CreateAsset(data, FCTerrainAsset);
            var snow = Layer("FC_Snow", PHTex(TexSet("snow_02", "diff")), PHTex(TexSet("snow_02", "nor_gl"), normal: true), 5f, 0.3f, new Color(0.8f, 0.82f, 0.86f));
            var rock = Layer("FC_FrozenRock", PHTex(TexSet("dark_rock", "diff")), PHTex(TexSet("dark_rock", "nor_gl"), normal: true), 8f, 0.12f, new Color(0.85f, 0.85f, 0.88f));
            var trail = Layer("FC_Trail", PHTex(TexSet("cobblestone_large_01", "diff")), PHTex(TexSet("cobblestone_large_01", "nor_gl"), normal: true), 3.5f, 0.1f, new Color(0.6f, 0.62f, 0.65f));
            var camp = Layer("FC_CampGround", PHTex(TexSet("rocky_trail", "diff")), PHTex(TexSet("rocky_trail", "nor_gl"), normal: true), 6f, 0.1f, new Color(0.62f, 0.62f, 0.64f));
            var grey = Layer("FC_SlateRock", PHTex(TexSet("rock_face_03", "diff")), PHTex(TexSet("rock_face_03", "nor_gl"), normal: true), 14f, 0.12f, new Color(0.46f, 0.47f, 0.5f));
            data.terrainLayers = new[] { snow, rock, trail, camp, grey };
            const int SR = 1024;
            data.alphamapResolution = SR;
            var maps = new float[SR, SR, 5];
            for (int zi = 0; zi < SR; zi++)
                for (int xi = 0; xi < SR; xi++)
                {
                    float nx = (xi + 0.5f) / SR, nz = (zi + 0.5f) / SR;
                    float ux = -half + nx * size, uz = -half + nz * size;
                    float slope = data.GetSteepness(nx, nz);
                    int mc = Mathf.Clamp((int)(nx * mres), 0, mres - 1), mr = Mathf.Clamp((int)(nz * mres), 0, mres - 1);
                    int b = (mr * mres + mc) * ch;
                    float mT = mask[b] / 255f, mC = ch > 1 ? mask[b + 1] / 255f : 0f;
                    float brk = Noise(ux, uz, 0.06f, 91f);
                    // charcoal rock on cliffs, slate-grey rock on the steeper slopes between them, snow only where it can lie
                    float rockW = Smooth(36f, 50f, slope + brk * 5f);
                    float greyW = Smooth(22f, 36f, slope + Noise(ux, uz, 0.03f, 17f) * 8f) * (1f - rockW) * 0.85f;
                    float wT = mT * (1f - rockW) * (0.62f + 0.38f * Noise(ux, uz, 0.18f, 33f));         // paving with compacted snow patches
                    float wC = mC * 0.55f * (1f - wT) * (1f - rockW) * (0.6f + 0.4f * Noise(ux, uz, 0.25f, 5f));
                    float wG = greyW * (1f - mT);
                    float wS = Mathf.Max(0f, 1f - rockW - wT - wC - wG);
                    float sum = wS + rockW + wT + wC + wG + 1e-5f;
                    maps[zi, xi, 0] = wS / sum; maps[zi, xi, 1] = rockW / sum; maps[zi, xi, 2] = wT / sum; maps[zi, xi, 3] = wC / sum; maps[zi, xi, 4] = wG / sum;
                }
            data.SetAlphamaps(0, 0, maps);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            var go = Terrain.CreateTerrainGameObject(data);
            go.name = "Terrain_FrozenMountain";
            go.transform.position = new Vector3(-half, meta.min_z, -half);
            go.isStatic = true;
            var t = go.GetComponent<Terrain>();
            t.heightmapPixelError = 2f; t.basemapDistance = 400f; t.drawInstanced = true;
        }

        // ----------------------------------------------------------------- materials
        static Material FCMat(string key)
        {
            if (_fcMats.TryGetValue(key, out var m)) return m;
            if (key.StartsWith("MM_"))
            {
                var id = key.Substring(3);
                bool tint = id.EndsWith("_tint");
                if (tint) id = id.Substring(0, id.Length - 5);
                m = ModelSurface(id, 0.5f, tint ? new Color(0.78f, 0.82f, 0.95f) : (Color?)null);
                _fcMats[key] = m; return m;
            }
            switch (key)
            {
                case "M_Snow": m = TexSetSurface("FC_Snow", "snow_02", new Color(0.8f, 0.82f, 0.86f), true, 4f, 0f); break;
                case "M_FrozenRock": m = TexSetSurface("FC_FrozenRock", "dark_rock", new Color(0.86f, 0.86f, 0.9f), true, 6f, 0.5f); break;
                case "M_RoughStone": m = TexSetSurface("FC_RoughStone", "castle_wall_slates", new Color(0.62f, 0.63f, 0.66f), true, 3f, 0.32f); break;
                case "M_CarvedStone": m = TexSetSurface("FC_CarvedStone", "rock_face_03", new Color(0.52f, 0.53f, 0.56f), true, 2.5f, 0.28f); break;
                case "M_Paving": m = TexSetSurface("FC_Paving", "cobblestone_large_01", new Color(0.62f, 0.63f, 0.66f), true, 3f, 0.22f); break;
                case "M_AgedWood": m = TexSetSurface("FC_AgedWood", "weathered_planks", new Color(0.82f, 0.72f, 0.62f), true, 1.6f, 0.35f); break;
                case "M_RustyIron": m = Mat("FC_RustyIron", new Color(0.26f, 0.15f, 0.1f), null, 1f, 0.4f, null); break;
                case "M_TornFabric": m = Mat("FC_TornFabric", new Color(0.42f, 0.06f, 0.06f), null, 1f, 0.05f, null); break;
                case "M_Canvas": m = Mat("FC_Canvas", new Color(0.6f, 0.54f, 0.44f), null, 1f, 0.05f, null); break;
                case "M_Rope": m = Mat("FC_Rope", new Color(0.45f, 0.36f, 0.25f), null, 1f, 0.05f, null); break;
                case "M_Ice": m = FCIceMat(); break;
                case "M_Ember": m = Mat("FC_Ember", new Color(0.06f, 0.035f, 0.02f), null, 1f, 0.1f, new Color(2.2f, 0.75f, 0.18f)); break;
                case "M_Stain": m = Mat("FC_Stain", new Color(0.2f, 0.03f, 0.03f), null, 1f, 0.45f, null); break;
                case "M_PineNeedles": m = PineNeedleMat; break;
                case "M_Distant": m = TexSetSurface("FC_Distant", "dark_rock", new Color(0.78f, 0.79f, 0.82f), true, 24f, 0.85f); break;
                default: m = null; break;
            }
            _fcMats[key] = m;
            return m;
        }

        /// <summary>Glossy blue-white ice with streaky relief (URP Lit; the frozen waterfalls are solid 3D masses with UVs down the fall line).</summary>
        static Material FCIceMat()
        {
            string path = $"{MatDir}/FC_IceFall.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, path); }
            mat.shader = Shader.Find("Universal Render Pipeline/Lit");
            mat.SetColor("_BaseColor", new Color(0.74f, 0.84f, 0.93f));
            mat.SetTexture("_BaseMap", PHTex(TexSet("snow_02", "diff")));
            mat.SetTextureScale("_BaseMap", new Vector2(1f, 1f));
            mat.SetTexture("_BumpMap", PHTex(TexSet("rock_face_03", "nor_gl"), normal: true));
            mat.SetTextureScale("_BumpMap", new Vector2(1f, 1f));
            mat.SetFloat("_BumpScale", 0.7f);
            mat.EnableKeyword("_NORMALMAP");
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", 0.78f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(0.02f, 0.04f, 0.07f));
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void FCRemapMaterials(Transform root)
        {
            int n = 0, miss = 0;
            var missing = new HashSet<string>();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    var key = mats[i].name;
                    int dot = key.IndexOf('.');
                    if (dot > 0) key = key.Substring(0, dot);
                    var m = FCMat(key);
                    if (m != null) { mats[i] = m; n++; } else { miss++; missing.Add(key); }
                }
                r.sharedMaterials = mats;
            }
            Debug.Log($"[Dormant] Frozen Citadel materials: {n} slots remapped, {miss} left ({string.Join(", ", missing)})");
        }

        // ----------------------------------------------------------------- dressing (Poly Haven models + pines)
        static Vector3 FCFacing(GameObject go)
        {
            // area-weighted mean horizontal normal of the highest LOD, in world space (object at identity rotation)
            Vector3 acc = Vector3.zero;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.name.ToUpperInvariant().EndsWith("_LOD1") || mf.name.ToUpperInvariant().EndsWith("_LOD2")) continue;
                var mesh = mf.sharedMesh;
                if (mesh == null) continue;
                var v = mesh.vertices; var tr = mesh.triangles; var M = mf.transform.localToWorldMatrix;
                for (int i = 0; i < tr.Length; i += 3)
                {
                    var a = M.MultiplyPoint3x4(v[tr[i]]); var b = M.MultiplyPoint3x4(v[tr[i + 1]]); var c = M.MultiplyPoint3x4(v[tr[i + 2]]);
                    var nrm = Vector3.Cross(b - a, c - a);   // length = 2 * area
                    acc += new Vector3(nrm.x, 0f, nrm.z);
                }
            }
            if (acc.sqrMagnitude < 1e-6f) acc = Vector3.forward;
            return acc.normalized;
        }

        static Bounds FCBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static GameObject FCPlace(Transform parent, string id, Vector3 target, Vector3? outDir, float yawDeg, float targetH, float targetSize, float widen, float snow, bool collider)
        {
            var mat = FCMat("MM_" + id + "_tint");
            var go = PlaceModel(id, parent, Vector3.zero, Quaternion.identity, 1f, mat, collider);
            if (go == null) return null;
            var b0 = FCBounds(go);
            float s = targetH > 0f ? targetH / Mathf.Max(0.05f, b0.size.y) : targetSize / Mathf.Max(0.05f, Mathf.Max(b0.size.x, Mathf.Max(b0.size.y, b0.size.z)));
            Quaternion rot;
            if (outDir.HasValue)
            {
                if (!_fcFacing.TryGetValue(id, out var f)) { f = FCFacing(go); _fcFacing[id] = f; }
                rot = Quaternion.FromToRotation(f, outDir.Value);
            }
            else rot = Quaternion.Euler(0f, yawDeg, 0f);
            go.transform.rotation = rot;
            go.transform.localScale = new Vector3(s * (widen > 0 ? widen : 1f), s, s * (widen > 0 ? widen : 1f));
            var b = FCBounds(go);
            go.transform.position += new Vector3(target.x - b.center.x, target.y - b.min.y, target.z - b.center.z);
            return go;
        }

        /// <summary>The cliff prototypes (LOD0 and LOD1 meshes by object name) from FN2_Cliffs.fbx.</summary>
        static readonly Dictionary<string, Matrix4x4> _fcNode = new Dictionary<string, Matrix4x4>();

        static Dictionary<string, Mesh> FCCliffMeshes()
        {
            var map = new Dictionary<string, Mesh>();
            _fcNode.Clear();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{FCDir}/Models/FN2_Cliffs.fbx");
            if (prefab == null) { Debug.LogWarning("[Dormant] FN2_Cliffs.fbx missing"); return map; }
            foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                map[mf.name] = mf.sharedMesh;
                // the FBX axis conversion leaves a rotation on each node: mesh space -> Blender object space needs it
                _fcNode[mf.name] = Matrix4x4.TRS(Vector3.zero, mf.transform.rotation, mf.transform.lossyScale);
            }
            return map;
        }

        /// <summary>One instanced cliff body: Blender world matrix -> Unity (swap Y/Z on both sides), LOD0 + LOD1, collider on LOD1.</summary>
        static bool FCPlaceCliff(Transform parent, FCDress r, Dictionary<string, Mesh> meshes)
        {
            if (r.m16 == null || r.m16.Length != 16 || !meshes.TryGetValue(r.model, out var lod0)) return false;
            meshes.TryGetValue(r.model + "_LOD1", out var lod1);
            var mb = new Matrix4x4();
            for (int i = 0; i < 4; i++) for (int j = 0; j < 4; j++) mb[i, j] = r.m16[i * 4 + j];
            var P = Matrix4x4.identity; P.m11 = 0; P.m22 = 0; P.m12 = 1; P.m21 = 1;
            var mu = P * mb * P * (_fcNode.TryGetValue(r.model, out var node) ? node : Matrix4x4.identity);
            Vector3 c0 = mu.GetColumn(0), c1 = mu.GetColumn(1), c2 = mu.GetColumn(2);
            var go = new GameObject(r.kind == "rubble" ? "Rubble" : "Cliff", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.position = mu.GetColumn(3);
            go.transform.rotation = Quaternion.LookRotation(c2, c1);
            go.transform.localScale = new Vector3(c0.magnitude, c1.magnitude, c2.magnitude);
            go.GetComponent<MeshFilter>().sharedMesh = lod0;
            var mat = FCMat("M_FrozenRock");
            var mr0 = go.GetComponent<MeshRenderer>(); mr0.sharedMaterial = mat;
            go.isStatic = true;
            if (lod1 != null && r.kind != "rubble")
            {
                var l1 = new GameObject("LOD1", typeof(MeshFilter), typeof(MeshRenderer));
                l1.transform.SetParent(go.transform, false);
                l1.GetComponent<MeshFilter>().sharedMesh = lod1;
                var mr1 = l1.GetComponent<MeshRenderer>(); mr1.sharedMaterial = mat;
                l1.isStatic = true;
                var lg = go.AddComponent<LODGroup>();
                lg.SetLODs(new[] { new LOD(0.18f, new Renderer[] { mr0 }), new LOD(0.012f, new Renderer[] { mr1 }) });
                lg.RecalculateBounds();
            }
            if (r.collider) go.AddComponent<MeshCollider>().sharedMesh = lod1 != null ? lod1 : lod0;
            return true;
        }

        static void FCDressing(Transform level)
        {
            var d = FCJson<FCDressFile>("dressing.json");
            var rocks = new GameObject("Rocks_Cliffs").transform; rocks.SetParent(level);
            int n = 0;
            var cliffMeshes = FCCliffMeshes();
            int nc = 0;
            foreach (var r in d.rocks)
            {
                if (r.kind == "cliff_proc" || r.kind == "rubble") { if (FCPlaceCliff(rocks, r, cliffMeshes)) nc++; continue; }
                var target = B(r.pos);
                if (r.kind == "cliff")
                {
                    var od = new Vector3(r.@out[0], 0f, r.@out[1]).normalized;
                    FCPlace(rocks, r.model, target, od, 0f, r.target_h, 0f, r.widen, 0.55f, true);
                }
                else FCPlace(rocks, r.model, target, null, -r.yaw * Mathf.Rad2Deg, 0f, r.target_size, 0f, 0.55f, true);
                n++;
            }
            var veg = new GameObject("Vegetation").transform; veg.SetParent(level);
            var meshes = new Mesh[8];
            for (int i = 0; i < meshes.Length; i++) meshes[i] = PineMesh(i);
            var pmats = new[] { PineBarkMat, PineNeedleMat };
            int p = 0;
            foreach (var v in d.vegetation)
            {
                var pos = B(v.pos);
                if (v.kind == "pine")
                {
                    var go = new GameObject("Pine", typeof(MeshFilter), typeof(MeshRenderer));
                    go.transform.SetParent(veg);
                    go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, -v.yaw * Mathf.Rad2Deg, 0f));
                    float s = v.scale;   // pine scale from Blender; Unity pines are ~the same height at 1
                    go.transform.localScale = new Vector3(s, s, s);
                    go.GetComponent<MeshFilter>().sharedMesh = meshes[(v.variant * 2 + p) % meshes.Length];
                    go.GetComponent<MeshRenderer>().sharedMaterials = pmats;
                    var cap = go.AddComponent<CapsuleCollider>();
                    cap.center = new Vector3(0f, 2f, 0f); cap.height = 4f; cap.radius = 0.35f;
                    go.isStatic = true;
                    p++;
                }
                else FCPlace(veg, v.model, pos, null, -v.yaw * Mathf.Rad2Deg, 0f, v.target_size, 0f, 0.5f, true);
            }
            Debug.Log($"[Dormant] Black Mountain dressing: {nc} cliff bodies / rubble (instanced, LOD), {n - nc} scanned boulders, {p} pines");
        }

        // ----------------------------------------------------------------- colliders, fires, areas
        static void FCMakeBox(Transform parent, FCBox b, bool walk)
        {
            float cy = Mathf.Cos(b.yaw), sy = Mathf.Sin(b.yaw), cp = Mathf.Cos(b.pitch), spt = Mathf.Sin(b.pitch);
            var ax = B(cy * cp, sy * cp, spt);          // Blender local X (along, rising by pitch)
            var az = B(-cy * spt, -sy * spt, cp);       // Blender local Z (box up)
            var go = new GameObject((walk ? "Walk_" : "Block_") + b.name);
            go.transform.SetParent(parent);
            go.transform.SetPositionAndRotation(B(b.c), Quaternion.LookRotation(ax, az));
            var bc = go.AddComponent<BoxCollider>();
            bc.size = new Vector3(b.size[1], b.size[2], b.size[0]);
            go.isStatic = true;
        }

        static void FCColliders(Transform level)
        {
            var root = new GameObject("Colliders").transform; root.SetParent(level);
            var a = FCJson<FCBoxFile>("walk_surfaces.json");
            foreach (var b in a.walk) FCMakeBox(root, b, true);
            foreach (var b in a.solid) FCMakeBox(root, b, false);
            var p = FCJson<FCBoxFile>("props_solids.json");
            foreach (var b in p.solid) FCMakeBox(root, b, false);
        }

        static void FCFires(Transform level)
        {
            foreach (var t in level.GetComponentsInChildren<Transform>(true))
            {
                bool torch = t.name.StartsWith("TORCH_");
                if (!torch && !t.name.StartsWith("FIRE_")) continue;
                bool brazier = t.name.Contains("Brazier");
                float s = torch ? 0.3f : brazier ? 0.55f : t.name.Contains("Bonfire") ? 1.3f : 0.8f;
                var fx = new GameObject("Fire");
                fx.transform.SetParent(t, false);
                fx.transform.position = t.position + Vector3.down * (torch ? 0.0f : brazier ? 0.05f : 0.35f);
                fx.AddComponent<CampfireFX>().Configure(s, !torch && !brazier);
                var lg = new GameObject("FireLight");
                lg.transform.SetParent(t, false);
                lg.transform.position = t.position + Vector3.up * (torch ? 0.3f : 0.9f * s);
                var light = lg.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, 0.6f, 0.3f);                  // restrained amber
                light.intensity = torch ? 2.0f : 5.2f * s;
                light.range = torch ? 8f : 15f * s;
                light.shadows = s > 1f ? LightShadows.Soft : LightShadows.None;
                AddFlicker(lg, light.intensity);
            }
        }

        // ----------------------------------------------------------------- lighting, sky, atmosphere (agent 06)
        static void FCAtmosphere(Transform level)
        {
            var moon = RenderSettings.sun;
            var toMoon = B(-0.55f, -0.45f, 0.70f).normalized;
            moon.transform.rotation = Quaternion.LookRotation(-toMoon);
            moon.color = new Color(0.78f, 0.83f, 0.95f);                 // pale blue-white, not saturated
            moon.intensity = 1.25f;
            moon.shadows = LightShadows.Soft; moon.shadowStrength = 0.9f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.16f, 0.18f, 0.24f);
            RenderSettings.ambientEquatorColor = new Color(0.10f, 0.11f, 0.14f);
            RenderSettings.ambientGroundColor = new Color(0.05f, 0.05f, 0.065f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0021f;
            RenderSettings.fogColor = new Color(0.085f, 0.095f, 0.13f);
            RenderSettings.skybox = FCSky(toMoon);          // the full moon is painted into the sky where the light comes from
            // mist lying in the valleys around the mountain (not over the playable paths)
            var mist = new GameObject("ValleyMist").transform; mist.SetParent(level);
            var rnd = new System.Random(7);
            for (int i = 0; i < 14; i++)
            {
                float a = i / 14f * Mathf.PI * 2f + (float)rnd.NextDouble() * 0.3f;
                float rr = i % 2 == 0 ? 260f + (float)rnd.NextDouble() * 120f : 520f + (float)rnd.NextDouble() * 300f;
                FCMist(mist, new Vector3(Mathf.Cos(a) * rr, 8f + (float)rnd.NextDouble() * 18f, Mathf.Sin(a) * rr), i % 2 == 0 ? 90f : 160f, 0.07f);
            }
            FCMist(mist, B(-110f, -150f, 3f), 60f, 0.05f);
            FCMist(mist, B(120f, -160f, 3f), 60f, 0.05f);
        }

        static void FCMist(Transform parent, Vector3 pos, float size, float alpha)
        {
            var go = new GameObject("Mist");
            go.transform.SetParent(parent);
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.prewarm = true; main.playOnAwake = true;
            main.startLifetime = 40f; main.startSpeed = 0.4f;
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size * 1.2f);
            main.startColor = new Color(0.55f, 0.58f, 0.66f, alpha);
            main.maxParticles = 24;
            var em = ps.emission; em.rateOverTime = 0.5f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(size * 1.6f, 4f, size * 1.6f);
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = ParticleMaterials.Soft(false);
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.maxParticleSize = 4f;
        }

        /// <summary>Dark navy night sky: a few hundred faint stars, thin high cloud near the horizon, no glow ring.</summary>
        static Material FCSky(Vector3 toMoon)
        {
            string texPath = $"{FCDir}/FC_NightSky.png";
            const int W = 2048, H = 1024;
            var rnd = new System.Random(11);
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float v = (y + 0.5f) / H, elev = (v - 0.5f) * 2f, u = (x + 0.5f) / W;
                    Color c = elev < 0f ? Color.Lerp(new Color(0.06f, 0.07f, 0.10f), new Color(0.02f, 0.022f, 0.03f), Mathf.Clamp01(-elev * 4f))
                                        : Color.Lerp(new Color(0.075f, 0.09f, 0.14f), new Color(0.012f, 0.018f, 0.04f), Mathf.Pow(Mathf.Clamp01(elev * 1.4f), 0.6f));
                    float cloud = Mathf.PerlinNoise(u * 22f, v * 60f) * Mathf.PerlinNoise(u * 7f + 3f, v * 14f);
                    c += new Color(0.05f, 0.055f, 0.07f) * cloud * Mathf.Clamp01(1f - Mathf.Abs(elev - 0.12f) * 6f);
                    px[y * W + x] = c;
                }
            // the moon: Skybox/Panoramic lat-long mapping (u = 0.5 - atan2(z, x) / 2pi, v = 1 - acos(y) / pi)
            const float moonR = 2.1f * Mathf.Deg2Rad;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W, v = (y + 0.5f) / H;
                    float lat = (1f - v) * Mathf.PI, lon = (0.5f - u) * 2f * Mathf.PI;
                    var dir = new Vector3(Mathf.Sin(lat) * Mathf.Cos(lon), Mathf.Cos(lat), Mathf.Sin(lat) * Mathf.Sin(lon));
                    float ang = Mathf.Acos(Mathf.Clamp(Vector3.Dot(dir, toMoon), -1f, 1f));
                    if (ang > moonR * 6f) continue;
                    float disc = Mathf.Clamp01((moonR - ang) / (moonR * 0.06f));
                    float glow = Mathf.Exp(-Mathf.Pow(ang / (moonR * 2.4f), 2f)) * 0.22f;
                    var local = Vector3.ProjectOnPlane(dir - toMoon, toMoon) / moonR;
                    float maria = 1f - 0.24f * Mathf.PerlinNoise(local.x * 2.2f + 5f, local.z * 2.2f + local.y * 2.2f + 2f);
                    Color c = px[y * W + x];
                    c = Color.Lerp(c, new Color(0.9f, 0.91f, 0.94f) * maria, disc) + new Color(0.42f, 0.46f, 0.55f) * glow * (1f - disc);
                    px[y * W + x] = c;
                }
            for (int i = 0; i < 900; i++)
            {
                int x = rnd.Next(W), y = H / 2 + 30 + rnd.Next(H / 2 - 30);
                float b = Mathf.Pow((float)rnd.NextDouble(), 4f);
                var idx = y * W + x;
                px[idx] = (Color)px[idx] + new Color(0.8f, 0.83f, 0.9f) * (0.15f + 0.6f * b);
            }
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.SetPixels32(px); tex.Apply();
            File.WriteAllBytes(Path.GetFullPath(texPath), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath);
            if (AssetImporter.GetAtPath(texPath) is TextureImporter ti) { ti.wrapModeU = TextureWrapMode.Repeat; ti.wrapModeV = TextureWrapMode.Clamp; ti.mipmapEnabled = false; ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.SaveAndReimport(); }
            string matPath = $"{FCDir}/FC_NightSky.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(Shader.Find("Skybox/Panoramic")); AssetDatabase.CreateAsset(mat, matPath); }
            mat.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            mat.SetFloat("_Mapping", 1f); mat.SetFloat("_ImageType", 0f); mat.SetFloat("_Exposure", 1f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Neutral night grade on top of the shared post profile: less blue, deeper but readable shadows.</summary>
        static void FCGrade()
        {
            var vol = UnityEngine.Object.FindFirstObjectByType<Volume>();
            if (vol == null || vol.sharedProfile == null) return;
            var profile = vol.sharedProfile;
            if (profile.TryGet(out ColorAdjustments grade))
            {
                grade.saturation.Override(-18f);
                grade.contrast.Override(16f);
                grade.postExposure.Override(0.45f);
                grade.colorFilter.Override(new Color(0.97f, 0.97f, 1f));
            }
            if (!profile.TryGet(out WhiteBalance wb)) { wb = profile.Add<WhiteBalance>(true); AssetDatabase.AddObjectToAsset(wb, profile); }
            wb.active = true; wb.temperature.Override(10f); wb.tint.Override(0f);
            if (!profile.TryGet(out Vignette vig)) { vig = profile.Add<Vignette>(true); AssetDatabase.AddObjectToAsset(vig, profile); }
            vig.active = true; vig.intensity.Override(0.28f); vig.smoothness.Override(0.45f);
            EditorUtility.SetDirty(profile);
        }

        static void FCAreas(Transform level)
        {
            foreach (var m in FCJson<FCMarkerFile>("gameplay_markers.json").markers)
            {
                if (m.type == "area")
                {
                    var go = new GameObject("Zone_" + m.title);
                    go.transform.SetParent(level);
                    go.transform.position = B(m.position);
                    var z = go.AddComponent<AreaTitleTrigger>();
                    z.title = m.title; z.subtitle = m.subtitle; z.radius = m.radius;
                }
                else if (m.type == "rest")
                {
                    string t = string.IsNullOrEmpty(m.title) ? "Camp" : m.title;
                    var go = new GameObject("Rest_" + t.Replace(" ", ""));
                    go.transform.SetParent(level);
                    go.transform.position = B(m.position);
                    go.AddComponent<Campfire>().Configure("FC_" + t.Replace(" ", ""), t);
                }
            }
        }
    }
}
