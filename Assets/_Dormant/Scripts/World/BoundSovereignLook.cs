using UnityEngine;

namespace Dormant.World
{
    /// <summary>
    /// Dresses the Pale Warden model as The Bound Sovereign, the guardian of the Dark City: darker armour, glowing purple
    /// chains across the chest and arms (the Slave's power, bound inside), a violet aura and a pulsing light.
    /// </summary>
    public static class BoundSovereignLook
    {
        public static void Apply(GameObject boss)
        {
            var purple = new Color(0.55f, 0.20f, 1.0f);
            foreach (var r in boss.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                foreach (var m in r.materials)
                {
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.Lerp(m.GetColor("_BaseColor"), new Color(0.12f, 0.09f, 0.16f), 0.6f));
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.35f);
                }
            }

            var chainMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            chainMat.SetColor("_BaseColor", new Color(0.12f, 0.05f, 0.22f));
            chainMat.EnableKeyword("_EMISSION");
            chainMat.SetColor("_EmissionColor", purple * 3.2f);

            var visual = boss.transform.Find("Visual");
            Transform parent = visual != null ? visual : boss.transform;
            // two chains crossing the chest, one around the waist, one on each arm
            Chain(parent, chainMat, new Vector3(0f, 1.55f, 0.28f), new Vector3(0f, 0f, 38f), 0.95f);
            Chain(parent, chainMat, new Vector3(0f, 1.55f, 0.28f), new Vector3(0f, 0f, -38f), 0.95f);
            Chain(parent, chainMat, new Vector3(0f, 1.0f, 0.2f), new Vector3(90f, 0f, 0f), 0.62f);
            Chain(parent, chainMat, new Vector3(-0.78f, 1.4f, 0.05f), new Vector3(0f, 0f, 76f), 0.55f);
            Chain(parent, chainMat, new Vector3(0.78f, 1.4f, 0.05f), new Vector3(0f, 0f, -76f), 0.55f);

            var gem = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(gem.GetComponent<Collider>());
            gem.name = "SovereignCore";
            gem.transform.SetParent(parent, false);
            gem.transform.localPosition = new Vector3(0f, 1.55f, 0.36f);
            gem.transform.localScale = new Vector3(0.28f, 0.4f, 0.18f);
            gem.GetComponent<Renderer>().sharedMaterial = chainMat;

            var light = new GameObject("SovereignLight").AddComponent<Light>();
            light.transform.SetParent(boss.transform, false);
            light.transform.localPosition = new Vector3(0f, 2.2f, 0.6f);
            light.type = LightType.Point; light.color = purple; light.range = 14f; light.intensity = 5f;
            light.gameObject.AddComponent<Pulse>();

            var aura = new GameObject("SovereignAura").AddComponent<ParticleSystem>();
            aura.transform.SetParent(boss.transform, false);
            aura.transform.localPosition = Vector3.up * 0.2f;
            var main = aura.main; main.loop = true; main.startLifetime = 2.4f; main.startSpeed = 0.5f; main.startSize = 0.18f;
            main.startColor = purple; main.gravityModifier = -0.12f; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = aura.emission; em.rateOverTime = 42f;
            var sh = aura.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 28f; sh.radius = 1.4f;
            var rend = aura.GetComponent<ParticleSystemRenderer>();
            rend.material = new Material(ParticleMaterials.Soft(true));
            rend.material.SetColor("_BaseColor", purple);
            aura.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        }

        static void Chain(Transform parent, Material mat, Vector3 pos, Vector3 euler, float length)
        {
            var link = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(link.GetComponent<Collider>());
            link.name = "BoundChain";
            link.transform.SetParent(parent, false);
            link.transform.localPosition = pos;
            link.transform.localRotation = Quaternion.Euler(euler);
            link.transform.localScale = new Vector3(0.07f, length, 0.07f);
            link.GetComponent<Renderer>().sharedMaterial = mat;
        }

        /// <summary>Slow violet pulse, a heartbeat of the bound power.</summary>
        sealed class Pulse : MonoBehaviour
        {
            Light _l; float _base;
            void Start() { _l = GetComponent<Light>(); _base = _l.intensity; }
            void Update() { if (_l != null) _l.intensity = _base * (0.75f + 0.25f * Mathf.Sin(Time.time * 2.4f)); }
        }
    }
}
