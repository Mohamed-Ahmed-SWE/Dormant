using UnityEngine;
using UnityEngine.SceneManagement;

namespace Dormant.World
{
    /// <summary>The builders mark a brazier with a plain glowing ball. In the game it becomes an iron bowl on a foot with a real fire in it.</summary>
    static class BrazierFire
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { SceneManager.sceneLoaded += (s, _) => Light(); Light(); }

        static void Light()
        {
            Material iron = null;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || r.name != "Brazier" || r.sharedMaterial == null || !r.sharedMaterial.name.StartsWith("BrazierGlow")) continue;
                r.enabled = false;
                if (iron == null)
                {
                    iron = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.06f, 0.055f, 0.05f) };
                    iron.SetFloat("_Metallic", 0.7f); iron.SetFloat("_Smoothness", 0.3f);
                }
                var root = new GameObject("BrazierFire").transform;
                root.SetParent(r.transform.parent, true);
                Vector3 p = r.transform.position; root.position = p;
                float ground = Physics.Raycast(p, Vector3.down, out var hit, 4f) ? hit.point.y : p.y - 0.9f;
                Part(root, new Vector3(p.x, p.y - 0.08f, p.z), new Vector3(0.72f, 0.09f, 0.72f), iron);
                Part(root, new Vector3(p.x, p.y - 0.22f, p.z), new Vector3(0.46f, 0.07f, 0.46f), iron);
                float h = Mathf.Max(0.05f, p.y - 0.28f - ground);
                Part(root, new Vector3(p.x, ground + h * 0.5f, p.z), new Vector3(0.12f, h * 0.5f, 0.12f), iron);
                Part(root, new Vector3(p.x, ground + 0.03f, p.z), new Vector3(0.5f, 0.03f, 0.5f), iron);
                var fire = new GameObject("Fire"); fire.SetActive(false);
                fire.transform.SetParent(root, false);
                fire.AddComponent<CampfireFX>().Configure(0.6f, true);
                fire.SetActive(true);
            }
        }

        static void Part(Transform root, Vector3 at, Vector3 size, Material m)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(root, true); g.transform.position = at; g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = m;
        }
    }
}
