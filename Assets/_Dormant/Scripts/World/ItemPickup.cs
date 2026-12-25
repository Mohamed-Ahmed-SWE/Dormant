using Dormant.Core;
using Dormant.Player;
using UnityEngine;

namespace Dormant.World
{
    /// <summary>
    /// A glowing shard of light in the world. Touch it to receive a Memory, a consumable or an Echo.
    /// Each pickup has a unique id so it stays collected in that save slot.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class ItemPickup : MonoBehaviour
    {
        public enum Kind { Memory, Consumable, Echo }

        [Tooltip("Unique per pickup in the whole game, e.g. chapel_shadow_shroud")]
        [SerializeField] string pickupId;
        [SerializeField] Kind kind = Kind.Memory;
        [SerializeField] string itemId;
        [SerializeField] int count = 1;

        [Header("Look")]
        [SerializeField] float spinSpeed = 60f;
        [SerializeField] float bobHeight = 0.15f;
        [Tooltip("Builds a small glowing sword out of primitives (used by the Novice's Blade the player now has to find).")]
        [SerializeField] bool swordLook;

        Vector3 _basePos;

        public void Configure(string pickup, Kind k, string item, int amount)
        {
            pickupId = pickup; kind = k; itemId = item; count = amount;
        }

        public void UseSwordLook() => swordLook = true;

        bool _waitForExit;
        float _armAt;
        /// <summary>Used for dropped items: not picked up again until the player walks away and comes back.</summary>
        public void WaitForPlayerToLeave() { _waitForExit = true; _armAt = Time.time + 1.0f; bobHeight = 0.05f; }

        void Start()
        {
            GetComponent<Collider>().isTrigger = true;
            _basePos = transform.position;
            var data = GameSession.Current;
            if (data != null && data.collectedPickups.Contains(pickupId)) gameObject.SetActive(false);
            if (!_waitForExit && data != null && kind == Kind.Memory && data.memories.Contains(itemId)) { gameObject.SetActive(false); return; }   // already owned (e.g. found in the other level)
            if (swordLook && GetComponentInChildren<Renderer>() == null) BuildSwordLook();
        }

        void BuildSwordLook()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            Material Lit(Color c, float metal, float glow)
            {
                var m = new Material(shader) { color = c };
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
                if (glow > 0f && m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * glow); }
                return m;
            }
            void Part(string n, Vector3 pos, Vector3 scale, Material mat)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                g.name = n;
                Destroy(g.GetComponent<Collider>());
                g.transform.SetParent(transform, false);
                g.transform.localPosition = pos;
                g.transform.localScale = scale;
                g.GetComponent<Renderer>().sharedMaterial = mat;
            }
            var steel = Lit(new Color(0.72f, 0.80f, 0.92f), 0.9f, 0.35f);
            var brass = Lit(new Color(0.75f, 0.60f, 0.28f), 0.8f, 0.15f);
            var leather = Lit(new Color(0.20f, 0.13f, 0.09f), 0f, 0f);
            Part("Blade", new Vector3(0f, 0.38f, 0f), new Vector3(0.09f, 0.78f, 0.025f), steel);
            Part("Guard", new Vector3(0f, -0.02f, 0f), new Vector3(0.34f, 0.05f, 0.06f), brass);
            Part("Grip", new Vector3(0f, -0.16f, 0f), new Vector3(0.05f, 0.24f, 0.05f), leather);
            Part("Pommel", new Vector3(0f, -0.31f, 0f), new Vector3(0.09f, 0.07f, 0.09f), brass);
            var glow = new GameObject("Glow").AddComponent<Light>();
            glow.transform.SetParent(transform, false);
            glow.transform.localPosition = new Vector3(0f, 0.3f, 0f);
            glow.type = LightType.Point;
            glow.color = new Color(0.62f, 0.78f, 1f);
            glow.intensity = 2.5f;
            glow.range = 5f;
        }

        void Update()
        {
            transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
            transform.position = _basePos + Vector3.up * (Mathf.Sin(Time.time * 2f) * bobHeight);
        }

        void OnTriggerExit(Collider other)
        {
            if (other.GetComponentInParent<PlayerInventory>() != null) _waitForExit = false;
        }

        void OnTriggerEnter(Collider other)
        {
            var inv = other.GetComponentInParent<PlayerInventory>();
            if (inv == null || GameSession.Current == null) return;
            if (_waitForExit || Time.time < _armAt) return;

            switch (kind)
            {
                case Kind.Memory: inv.AddMemory(itemId); break;
                case Kind.Consumable: inv.AddConsumable(itemId, count); break;
                case Kind.Echo: inv.AddEcho(itemId); break;
            }
            if (!string.IsNullOrEmpty(pickupId)) GameSession.Current.collectedPickups.Add(pickupId);
            GameSession.SaveNow();
            gameObject.SetActive(false);
        }
    }
}
