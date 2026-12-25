using System.Collections;
using Dormant.Combat;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Dormant.World
{
    /// <summary>
    /// A straw practice dummy at the Caravan Camp in the Snowy Mountains. Hit it to gather essence for your
    /// Aspect abilities. It never attacks and never breaks: its health refills after every hit.
    /// Built at runtime next to the player spawn, so the map scene does not need editing.
    /// It is not a creature (no EnemyBrain), so it does not count toward "Creatures slain" in the appraisal.
    /// </summary>
    public class EssenceDummy : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded += (s, _) => Spawn(s);
            Spawn(SceneManager.GetActiveScene());
        }

        static void Spawn(Scene s)
        {
            if (s.name != NightmareTracker.NightmareScene) return;
            foreach (var d in FindObjectsByType<EssenceDummy>(FindObjectsSortMode.None))
                if (d.gameObject.scene == s) return;

            // a few steps in front of the spawn point, slightly to the right, facing the player
            Vector3 pos;
            Quaternion rot;
            var spawn = GameObject.Find("PlayerSpawn");
            if (spawn != null)
            {
                Vector3 fwd = spawn.transform.forward; fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
                fwd.Normalize();
                pos = spawn.transform.position + fwd * 5f + Vector3.Cross(Vector3.up, fwd) * 2.5f;
                rot = Quaternion.LookRotation(-fwd);
            }
            else
            {
                var inv = FindAnyObjectByType<Dormant.Player.PlayerInventory>();
                Transform t = inv != null ? inv.transform : null;
                pos = t != null ? t.position + t.forward * 5f : Vector3.zero;
                rot = t != null ? Quaternion.LookRotation(-t.forward) : Quaternion.identity;
            }
            if (Physics.Raycast(pos + Vector3.up * 10f, Vector3.down, out var hit, 40f, ~0, QueryTriggerInteraction.Ignore))
                pos = hit.point;

            var go = new GameObject("EssenceDummy");
            SceneManager.MoveGameObjectToScene(go, s);
            go.transform.SetPositionAndRotation(pos, rot);
            go.AddComponent<EssenceDummy>();
        }

        // ------------------------------------------------------------------

        Health _health;
        Transform _body;
        Renderer[] _renderers;
        MaterialPropertyBlock _mpb;
        Coroutine _react;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly Color Straw = new Color(0.78f, 0.66f, 0.42f);
        static readonly Color Wood = new Color(0.36f, 0.25f, 0.16f);
        static readonly Color HitFlash = new Color(0.55f, 0.85f, 1f);

        void Awake()
        {
            BuildBody();
            var col = gameObject.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 1.0f, 0f);
            col.radius = 0.38f;
            col.height = 2.0f;

            _health = gameObject.AddComponent<Health>();
            _health.SetMax(1000, true);
            _health.Damaged += OnDamaged;
            gameObject.AddComponent<LockOnTarget>();
        }

        void OnDamaged(int amount, GameObject source)
        {
            _health.ResetHealth();                               // never breaks
            if (_react != null) StopCoroutine(_react);
            _react = StartCoroutine(React(source));
        }

        /// <summary>Flash pale blue and rock back on its base, then settle.</summary>
        IEnumerator React(GameObject source)
        {
            Vector3 away = source != null ? transform.position - source.transform.position : -transform.forward;
            away.y = 0f;
            if (away.sqrMagnitude < 0.001f) away = -transform.forward;
            away.Normalize();
            Vector3 axis = Vector3.Cross(Vector3.up, away);

            SetTint(HitFlash);
            const float time = 0.45f;
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                float k = t / time;
                float angle = 16f * Mathf.Exp(-4f * k) * Mathf.Cos(k * 14f);      // a damped rock
                _body.rotation = Quaternion.AngleAxis(angle, axis) * transform.rotation;
                if (t > 0.1f) SetTint(null);
                yield return null;
            }
            _body.rotation = transform.rotation;
            SetTint(null);
            _react = null;
        }

        void SetTint(Color? c)
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            foreach (var r in _renderers)
            {
                r.GetPropertyBlock(_mpb);
                if (c.HasValue) _mpb.SetColor(BaseColorId, c.Value);
                else _mpb.Clear();
                r.SetPropertyBlock(_mpb);
            }
        }

        // ------------------------------------------------------------------
        // A simple straw dummy on a post, made from primitives
        // ------------------------------------------------------------------

        void BuildBody()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            Material Mat(Color c)
            {
                var m = new Material(shader);
                m.SetColor(BaseColorId, c);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.1f);
                return m;
            }
            var straw = Mat(Straw);
            var wood = Mat(Wood);

            _body = new GameObject("Body").transform;
            _body.SetParent(transform, false);

            Part(PrimitiveType.Cylinder, "Base", wood, new Vector3(0f, 0.05f, 0f), new Vector3(0.75f, 0.05f, 0.75f), Quaternion.identity, transform);
            Part(PrimitiveType.Cylinder, "Post", wood, new Vector3(0f, 0.75f, 0f), new Vector3(0.1f, 0.75f, 0.1f));
            Part(PrimitiveType.Capsule, "Torso", straw, new Vector3(0f, 1.2f, 0f), new Vector3(0.55f, 0.5f, 0.4f));
            Part(PrimitiveType.Cube, "Arms", wood, new Vector3(0f, 1.38f, 0f), new Vector3(1.3f, 0.08f, 0.08f));
            Part(PrimitiveType.Sphere, "LeftHand", straw, new Vector3(-0.68f, 1.38f, 0f), Vector3.one * 0.16f);
            Part(PrimitiveType.Sphere, "RightHand", straw, new Vector3(0.68f, 1.38f, 0f), Vector3.one * 0.16f);
            Part(PrimitiveType.Sphere, "Head", straw, new Vector3(0f, 1.82f, 0f), Vector3.one * 0.36f);
            Part(PrimitiveType.Cylinder, "Rope", wood, new Vector3(0f, 1.05f, 0f), new Vector3(0.58f, 0.02f, 0.43f));

            // a faint essence glow, so it reads as a place to gather essence
            var light = new GameObject("EssenceGlow").AddComponent<Light>();
            light.transform.SetParent(_body, false);
            light.transform.localPosition = new Vector3(0f, 1.3f, 0.5f);
            light.type = LightType.Point;
            light.color = new Color(0.45f, 0.75f, 1f);
            light.range = 3f;
            light.intensity = 1.2f;

            _renderers = GetComponentsInChildren<Renderer>();
        }

        void Part(PrimitiveType type, string name, Material mat, Vector3 pos, Vector3 scale, Quaternion? rot = null, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());                // one capsule collider on the root does the work
            go.transform.SetParent(parent != null ? parent : _body, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }
    }
}
