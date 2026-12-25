using System.Collections;
using UnityEngine;

namespace Dormant.World
{
    /// <summary>The iron grate in the castle gate of the Forgotten Shore. Shut until the wolf that guards it is dead, then it grinds up into the arch.</summary>
    public sealed class CastlePortcullis : MonoBehaviour
    {
        const float Width = 11.4f, Height = 9.6f;
        static Material _iron;

        public static CastlePortcullis Build(Vector3 foot)
        {
            var root = new GameObject("CastlePortcullis"); root.transform.position = foot;
            if (_iron == null)
            {
                _iron = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                _iron.SetColor("_BaseColor", new Color(0.10f, 0.10f, 0.12f)); _iron.SetFloat("_Metallic", 0.75f); _iron.SetFloat("_Smoothness", 0.35f);
            }
            for (int i = 0; i <= 12; i++) Bar(root.transform, new Vector3(-Width / 2f + Width * i / 12f, Height / 2f, 0f), new Vector3(0.13f, Height, 0.13f), 0f);
            for (int i = 0; i < 7; i++) Bar(root.transform, new Vector3(0f, 0.8f + i * 1.4f, 0.02f), new Vector3(Width, 0.12f, 0.1f), 0f);
            for (int i = 0; i <= 12; i++) Bar(root.transform, new Vector3(-Width / 2f + Width * i / 12f, 0f, 0f), new Vector3(0.17f, 0.17f, 0.17f), 45f);
            var box = root.AddComponent<BoxCollider>(); box.center = new Vector3(0f, Height / 2f, 0f); box.size = new Vector3(Width, Height, 0.5f);
            // while the wolf lives nobody flies or blinks over the wall either
            var ward = new GameObject("GateWard"); ward.transform.SetParent(root.transform, false); ward.layer = 1;
            var w = ward.AddComponent<BoxCollider>(); w.center = new Vector3(0f, 26f, 0f); w.size = new Vector3(140f, 40f, 0.6f);
            return root.AddComponent<CastlePortcullis>();
        }

        static void Bar(Transform root, Vector3 at, Vector3 size, float roll)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(b.GetComponent<Collider>());
            b.transform.SetParent(root, false); b.transform.localPosition = at; b.transform.localScale = size; b.transform.localRotation = Quaternion.Euler(0f, 0f, roll);
            b.GetComponent<Renderer>().sharedMaterial = _iron;
        }

        public void Open(bool instantly) { if (instantly) gameObject.SetActive(false); else StartCoroutine(Rise()); }

        IEnumerator Rise()
        {
            var ward = transform.Find("GateWard"); if (ward != null) Destroy(ward.gameObject);
            yield return new WaitForSeconds(1.2f);
            Dormant.Audio.SceneAudioDirector.PlayImpact(transform.position); CameraShake.Shake(0.08f, 2.4f);
            Vector3 from = transform.position; float up = Height - 1.2f;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 3.2f) { transform.position = from + Vector3.up * (up * t * t * (3f - 2f * t)); yield return null; }
        }

        /// <summary>A fire to rest at before the gate, so a death there does not mean walking the whole shore again.</summary>
        public static void CampBeforeTheGate(Vector3 above)
        {
            var src = Resources.Load<GameObject>("Story/CaravanFire");
            if (src == null || !Physics.Raycast(above, Vector3.down, out var hit, 80f, ~0, QueryTriggerInteraction.Ignore)) return;
            var go = Instantiate(src, hit.point, Quaternion.identity); go.name = "ShoreGateFire";
            var fire = go.GetComponent<Campfire>(); if (fire != null) fire.Configure("ShoreGate", "Fire Before the Gate");
        }
    }
}
