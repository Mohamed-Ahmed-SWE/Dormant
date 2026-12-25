using System.Collections;
using System.Linq;
using UnityEngine;

namespace Dormant.Player
{
    /// <summary>
    /// Makes the Mixamo Paladin readable and correct in the dark Nightmare scenes:
    /// - hides the sword baked into the FBX (SwordRig builds the blade that does the hit detection),
    /// - forces every skinned mesh to update its bounds (Mixamo bounds are tiny, parts can get culled),
    /// - makes the armour material opaque and a bit less metallic (black metal vanishes with no reflections),
    /// - adds a cool fill light and a rim light so the silhouette reads against the fog.
    /// It attaches itself to any player that has a SwordRig and a skinned mesh ending in "Sword", so no prefab edit is needed.
    /// </summary>
    [DisallowMultipleComponent]
    public class PaladinVisualFix : MonoBehaviour
    {
        [SerializeField] bool hideBakedSword = true;
        [SerializeField] bool hideBakedShield = true;
        [SerializeField, Range(0f, 1f)] float metallic = 0.15f;
        [SerializeField, Range(0f, 1f)] float smoothness = 0.35f;
        [SerializeField] Color tint = new Color(1.35f, 1.35f, 1.35f, 1f);
        [SerializeField] Color emission = new Color(0.05f, 0.055f, 0.065f, 1f);
        [SerializeField] bool lights = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            // AfterSceneLoad only fires for the first scene, so also hook every later scene (Title -> game)
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += (_, __) => AutoAttach();
            AutoAttach();
        }

        static void AutoAttach()
        {
            foreach (var rig in FindObjectsByType<SwordRig>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (rig.GetComponent<PaladinVisualFix>() != null) continue;
                bool isPaladin = rig.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(r => r.name.StartsWith("Paladin_J_Nordstrom"));
                if (isPaladin) rig.gameObject.AddComponent<PaladinVisualFix>();
            }
        }

        void Awake()
        {
            bool hasRig = GetComponent<SwordRig>() != null;
            var renderers = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var r in renderers)
            {
                if (hideBakedSword && hasRig && IsBakedSword(r))
                {
                    r.enabled = false;
                    continue;
                }
                // The FBX names are shifted: the part called "..._Helmet" is the shield plate on the left arm.
                // The hero starts without a shield; the duel shield (PlayerShield) draws its own.
                if (hideBakedShield && r.name == "Paladin_J_Nordstrom_Helmet")
                {
                    r.enabled = false;
                    continue;
                }
                r.enabled = true;                     // an old prefab override may have switched a part off
                r.updateWhenOffscreen = true;
                var mats = r.materials;               // per-renderer instances
                foreach (var m in mats) Tweak(m);
                r.materials = mats;
            }

            if (lights) AddLights();
            StartCoroutine(Report(renderers));
        }

        /// <summary>
        /// The FBX renderer names are shifted (the one called "..._Sword" is the body), so find the sword by shape:
        /// it is the only part that is long, thin and flat. Scale-free: only ratios of the mesh extents are used.
        /// </summary>
        static bool IsBakedSword(SkinnedMeshRenderer r)
        {
            if (r.name == "Paladin_J_Nordstrom") return true;       // known name of the sword mesh in this FBX
            var mesh = r.sharedMesh;
            if (mesh == null) return false;
            var s = mesh.bounds.size;
            float[] e = { s.x, s.y, s.z };
            System.Array.Sort(e);
            return e[2] > 0.0001f && e[0] / e[2] < 0.14f && e[2] / Mathf.Max(e[1], 0.0001f) > 2.2f;
        }

        void Tweak(Material m)
        {
            if (m == null) return;
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 0f);
            if (m.HasProperty("_AlphaClip")) m.SetFloat("_AlphaClip", 0f);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 1f);
            m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHATEST_ON");
            m.renderQueue = 2000;
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_SpecColor")) m.SetColor("_SpecColor", new Color(0.08f, 0.08f, 0.08f, 1f));
            bool textured = m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null;
            // with the real texture just lift it a little; without one use a dark steel colour instead of white
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", textured ? tint : new Color(0.42f, 0.44f, 0.50f, 1f));
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission);
            }
        }

        void AddLights()
        {
            MakeLight("PlayerFill", new Vector3(0.3f, 1.9f, 1.5f), new Color(0.62f, 0.72f, 1f), 2.2f, 6.5f);
            MakeLight("PlayerRim", new Vector3(-0.5f, 2.3f, -1.7f), new Color(0.45f, 0.85f, 0.9f), 2.6f, 5.5f);
        }

        void MakeLight(string lightName, Vector3 localPos, Color color, float intensity, float range)
        {
            var go = new GameObject(lightName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        IEnumerator Report(SkinnedMeshRenderer[] renderers)
        {
            yield return null;
            yield return null;
            foreach (var r in renderers)
            {
                if (r == null) continue;
                var m = r.sharedMaterial;
                string mat = m == null ? "none" :
                    $"{m.shader.name} surface={(m.HasProperty("_Surface") ? m.GetFloat("_Surface") : -1f)} metallic={(m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : -1f)} " +
                    $"smooth={(m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : -1f)} baseMap={(m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null ? m.GetTexture("_BaseMap").name : "none")}";
                Debug.Log($"[Dormant] PaladinVisualFix '{r.name}' enabled={r.enabled} visible={r.isVisible} bounds={r.bounds.size} centre={r.bounds.center - transform.position} mat=[{mat}]");
            }
        }
    }
}
