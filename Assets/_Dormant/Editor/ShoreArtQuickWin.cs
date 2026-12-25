using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Dormant.EditorTools
{
    public static class ShoreArtQuickWin
    {
        const string ScenePath = "Assets/_Dormant/Scenes/ForgottenShore.unity";
        const string SpireMaterialPath = "Assets/_Dormant/Environment/Materials/CrimsonSpire.mat";
        const string HorizonMaterialPath = "Assets/_Dormant/Environment/Materials/CrimsonHorizon.mat";

        [MenuItem("Dormant/Apply Shore Art Quick Wins")]
        public static void Apply()
        {
            if (SceneManager.GetActiveScene().path != ScenePath)
            {
                Debug.LogWarning("[Dormant] Open ForgottenShore before applying its art quick wins.");
                return;
            }

            var level = GameObject.Find("Level_ForgottenShore");
            if (level == null)
            {
                Debug.LogError("[Dormant] Level_ForgottenShore root was not found.");
                return;
            }

            Remove(level.transform, "CrimsonSpire");
            Remove(level.transform, "CrimsonHorizonBand");
            BuildSpire(level.transform);
            BuildHorizon(level.transform);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        }

        static void BuildSpire(Transform parent)
        {
            var root = new GameObject("CrimsonSpire");
            root.transform.SetParent(parent, false);
            float ground = ForgottenShoreBuilder.Height(45f, 205f);
            root.transform.position = new Vector3(45f, ground, 205f);
            var material = MaterialAt(SpireMaterialPath, "CrimsonSpire", new Color(0.12f, 0.025f, 0.035f), 0.65f);

            Part(root.transform, PrimitiveType.Cylinder, "LowerKeep", new Vector3(0f, 39f, 0f), new Vector3(14f, 39f, 14f), material);
            Part(root.transform, PrimitiveType.Cylinder, "Needle", new Vector3(0f, 76f, 0f), new Vector3(2.2f, 14f, 2.2f), material);
            Part(root.transform, PrimitiveType.Cylinder, "EastPinnacle", new Vector3(10f, 53f, 0f), new Vector3(1.1f, 13f, 1.1f), material);
            Part(root.transform, PrimitiveType.Cylinder, "WestPinnacle", new Vector3(-10f, 48f, 1f), new Vector3(1.1f, 11f, 1.1f), material);
            Part(root.transform, PrimitiveType.Cylinder, "RearPinnacle", new Vector3(0f, 55f, -7f), new Vector3(0.9f, 14f, 0.9f), material);
        }

        static void BuildHorizon(Transform parent)
        {
            var root = new GameObject("CrimsonHorizonBand");
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(0f, 48f, 190f);
            root.transform.localScale = new Vector3(400f, 8f, 0.5f);
            var mesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mesh.name = "Band";
            mesh.transform.SetParent(root.transform, false);
            mesh.transform.localPosition = Vector3.zero;
            mesh.transform.localScale = Vector3.one;
            Object.DestroyImmediate(mesh.GetComponent<Collider>());
            var material = MaterialAt(HorizonMaterialPath, "CrimsonHorizon", new Color(0.85f, 0.005f, 0.015f, 1f), 0f);
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", new Color(2f, 0.005f, 0.015f, 1f));
            EditorUtility.SetDirty(material);
            var renderer = mesh.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        static void Part(Transform parent, PrimitiveType type, string name, Vector3 position, Vector3 scale, Material material)
        {
            var part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.GetComponent<Renderer>().sharedMaterial = material;
        }

        static Material MaterialAt(string path, string name, Color color, float smoothness, bool transparent = false)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find(transparent ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (material == null)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            else if (shader != null && material.shader != shader)
            {
                material.shader = shader;
            }
            material.SetColor("_BaseColor", color);
            material.SetColor("_Color", color);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (transparent)
            {
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_SrcBlend", 5f);
                material.SetFloat("_DstBlend", 10f);
                material.SetFloat("_ZWrite", 0f);
                material.SetFloat("_Cull", 0f);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = 3000;
            }
            else
            {
                material.SetFloat("_Surface", 0f);
                material.SetFloat("_SrcBlend", 1f);
                material.SetFloat("_DstBlend", 0f);
                material.SetFloat("_ZWrite", 1f);
                material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = 2000;
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        static void Remove(Transform parent, string name)
        {
            var existing = parent.Find(name);
            if (existing != null) Object.DestroyImmediate(existing.gameObject);
        }
    }
}
