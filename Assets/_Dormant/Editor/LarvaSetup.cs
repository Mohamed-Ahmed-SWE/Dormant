using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Dormant.EditorTools
{
    /// <summary>
    /// Mountain King's Larva (v2) - Phase 1 import check.
    /// Dormant > Larva > Setup Import + Dev Scene: imports the FBX as a Generic rig (root bone "Root"), gives it a
    /// placeholder material, and builds Assets/_Dormant/Scenes/Dev/LarvaDev.unity (flat ground, the player model beside
    /// the larva, a 5 m road strip) with review shots in BlenderProject/MountainKingLarva/review/unity.
    /// Touches nothing outside the larva's own folders.
    /// </summary>
    public static class LarvaSetup
    {
        public const string Dir = "Assets/_Dormant/Models/MountainKingLarva";
        public const string Fbx = Dir + "/MountainKingLarva.fbx";
        const string TexDir = Dir + "/Textures";
        public const string MatPath = Dir + "/M_Larva.mat";
        const string ScenePath = "Assets/_Dormant/Scenes/Dev/LarvaDev.unity";
        const string PlayerFbx = "Assets/_Dormant/Characters/NaelNew/NaelNew.fbx";
        const string ShotDir = "BlenderProject/MountainKingLarva/review/unity";

        [MenuItem("Dormant/Larva/Setup Import + Dev Scene")]
        public static void Run()
        {
            ConfigureImport();
            var mat = PlaceholderMaterial();
            BuildScene(mat);
        }

        public static void ConfigureImport()
        {
            var mi = (ModelImporter)AssetImporter.GetAtPath(Fbx);
            mi.animationType = ModelImporterAnimationType.Generic;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.motionNodeName = "";
            mi.importAnimation = true;                  // clips: names, loops and events are set by LarvaPrefabBuilder
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importBlendShapes = false;
            mi.optimizeGameObjects = false;
            mi.skinWeights = ModelImporterSkinWeights.Standard; // 4 bones, matches the Blender limit
            mi.SaveAndReimport();

            Tex("Larva_BaseColor.png", TextureImporterType.Default, true);
            Tex("Larva_Normal.png", TextureImporterType.NormalMap, false);
            Tex("Larva_Mask.png", TextureImporterType.Default, false);      // R metallic, G occlusion, A smoothness
        }

        static void Tex(string file, TextureImporterType type, bool srgb)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(TexDir + "/" + file);
            if (ti == null) { Debug.LogError("[Larva] missing " + file); return; }
            ti.textureType = type; ti.sRGBTexture = srgb; ti.maxTextureSize = 2048; ti.mipmapEnabled = true;
            ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.anisoLevel = 4;
            if (type == TextureImporterType.Default && !srgb) ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.SaveAndReimport();
        }

        public static Material PlaceholderMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, MatPath); }
            var baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/Larva_BaseColor.png");
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/Larva_Normal.png");
            var mask = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/Larva_Mask.png");
            mat.SetTexture("_BaseMap", baseMap); mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BumpMap", normal); mat.SetFloat("_BumpScale", 1f); mat.EnableKeyword("_NORMALMAP");
            // URP Lit: metallic in R, smoothness in A (_MetallicGlossMap); occlusion in G (_OcclusionMap) - one packed texture
            mat.SetTexture("_MetallicGlossMap", mask); mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_Smoothness", 1f); mat.SetFloat("_SmoothnessTextureChannel", 0f);
            mat.SetTexture("_OcclusionMap", mask); mat.SetFloat("_OcclusionStrength", 0.85f); mat.EnableKeyword("_OCCLUSIONMAP");
            mat.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(mat); AssetDatabase.SaveAssets();
            return mat;
        }

        static void BuildScene(Material mat)
        {
            Directory.CreateDirectory("Assets/_Dormant/Scenes/Dev");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.3f; sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(45f, -35f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.42f, 0.43f, 0.46f);

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane); ground.name = "Ground";
            ground.transform.localScale = new Vector3(6f, 1f, 6f);
            var road = GameObject.CreatePrimitive(PrimitiveType.Cube); road.name = "Road_5m";
            road.transform.position = new Vector3(0f, 0.005f, 0f); road.transform.localScale = new Vector3(5f, 0.01f, 12f);
            var roadMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.36f, 0.34f, 0.32f) };
            road.GetComponent<Renderer>().sharedMaterial = roadMat;

            var larva = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Fbx));
            larva.name = "MountainKingLarva";
            foreach (var r in larva.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;
            SetupLods(larva);

            var player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerFbx);
            if (player != null)
            {
                var p = (GameObject)PrefabUtility.InstantiatePrefab(player);
                p.name = "PlayerModel_ForScale";
                p.transform.position = new Vector3(-1.6f, 0f, 0.6f);
            }

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        /// <summary>LOD screen heights for a 2.5 m creature: LOD0 close combat, LOD3 across the arena / down the road.</summary>
        public static void SetupLods(GameObject root)
        {
            var lg = root.GetComponent<LODGroup>() ?? root.AddComponent<LODGroup>();
            var lods = new LOD[4]; float[] h = { 0.45f, 0.2f, 0.07f, 0.015f };
            for (int i = 0; i < 4; i++)
            {
                var rs = new System.Collections.Generic.List<Renderer>();
                foreach (var r in root.GetComponentsInChildren<Renderer>(true)) if (r.name.EndsWith("_LOD" + i)) rs.Add(r);
                lods[i] = new LOD(h[i], rs.ToArray());
            }
            lg.SetLODs(lods); lg.RecalculateBounds();
        }

        /// <summary>Renders a review image from the given camera pose into BlenderProject/MountainKingLarva/review/unity.</summary>
        public static void Shot(string file, Vector3 pos, Vector3 look, int w = 1280, int h = 800, float ortho = 0f)
        {
            Directory.CreateDirectory(ShotDir);
            var go = new GameObject("ShotCam"); var cam = go.AddComponent<Camera>();
            cam.transform.position = pos; cam.transform.LookAt(look);
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.2f, 0.21f, 0.23f);
            cam.fieldOfView = 40f; cam.nearClipPlane = 0.05f;
            if (ortho > 0f) { cam.orthographic = true; cam.orthographicSize = ortho; }
            var rt = new RenderTexture(w, h, 24); cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt; var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(); RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(ShotDir, file), tex.EncodeToPNG());
            Object.DestroyImmediate(tex); cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
        }
    }
}
