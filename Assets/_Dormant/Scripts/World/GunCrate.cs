using Dormant.Audio;
using Dormant.Combat;
using Dormant.Items;
using Dormant.Player;
using Dormant.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Dormant.World
{
    /// <summary>
    /// A weathered crate half-buried beside a rock. Walk up and press E (gamepad Y) to break it open.
    /// It builds its own look from primitives, so it needs no art assets.
    /// </summary>
    public class GunCrate : MonoBehaviour
    {
        [SerializeField] float useRadius = 2.6f;
        [SerializeField] string memoryId = "ashen_pistol";

        Transform _player;
        PlayerInventory _inv;
        Health _playerHealth;
        PlayerHUD _hud;
        Transform _visual;
        Light _glow;
        bool _inRange, _opened;

        void Awake() => BuildVisual();

        void Start()
        {
            _inv = FindAnyObjectByType<PlayerInventory>();
            _player = _inv != null ? _inv.transform : null;
            if (_player != null) _playerHealth = _player.GetComponent<Health>();
            _hud = FindAnyObjectByType<PlayerHUD>();
            if (_inv != null && _inv.Data != null && _inv.Owns(memoryId)) Splinter(silent: true);
        }

        void Update()
        {
            if (_opened || _player == null) return;
            bool inRange = !GameplayManager.IsPaused &&
                           (_player.position - transform.position).sqrMagnitude <= useRadius * useRadius &&
                           (_playerHealth == null || !_playerHealth.IsDead);
            if (inRange != _inRange)
            {
                _inRange = inRange;
                if (_hud != null) { if (inRange) _hud.ShowPrompt("[F]  Break open the crate"); else _hud.HidePrompt(); }
            }
            if (!inRange) return;
            bool pressed = (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame) ||
                           (Gamepad.current != null && Gamepad.current.buttonNorth.wasPressedThisFrame);
            if (pressed) Open();
        }

        void Open()
        {
            if (_opened) return;
            if (_hud != null) _hud.HidePrompt();
            bool gotIt = false;
            if (_inv != null && !_inv.Owns(memoryId))
                gotIt = memoryId == "ashen_pistol" ? _inv.FindPistol() : _inv.AddMemory(memoryId) != null;
            Splinter(silent: false);
            if (_hud != null)
            {
                string itemName = ItemDatabase.Instance != null ? ItemDatabase.Instance.NameOf(memoryId) : memoryId;
                _hud.ShowRune(gotIt ? $"[ Among the splinters lies the {itemName}. ]" : "[ The crate is empty. ]", 3.5f);
            }
        }

        public void ConfigureItem(string id) => memoryId = id;

        /// <summary>Breaks the crate into flying planks (or just removes it when loading an old save).</summary>
        void Splinter(bool silent)
        {
            _opened = true;
            if (_glow != null) _glow.enabled = false;
            if (_visual == null) return;
            if (silent) { _visual.gameObject.SetActive(false); return; }

            SceneAudioDirector.PlayImpact(transform.position);
            var planks = _visual.GetComponentsInChildren<MeshRenderer>();
            foreach (var r in planks)
            {
                r.transform.SetParent(null, true);
                var body = r.gameObject.AddComponent<Rigidbody>();
                body.mass = 0.4f;
                var dir = (r.transform.position - transform.position + Vector3.up * 0.4f).normalized;
                body.AddForce((dir + Random.insideUnitSphere * 0.3f) * Random.Range(1.5f, 3.5f), ForceMode.VelocityChange);
                body.AddTorque(Random.insideUnitSphere * 6f, ForceMode.VelocityChange);
                Destroy(r.gameObject, 6f);
            }
            _visual.gameObject.SetActive(false);
        }

        public void DevOpen() => Open();

        // ---------------------------------------------------------------------

        void BuildVisual()
        {
            if (_visual != null) return;
            _visual = new GameObject("Crate").transform;
            _visual.SetParent(transform, false);
            _visual.localRotation = Quaternion.Euler(6f, 0f, -7f);          // half sunk, a little crooked
            _visual.localPosition = new Vector3(0f, -0.08f, 0f);

            var wood = Lit(new Color(0.30f, 0.19f, 0.11f), 0f, 0.15f);
            var darkWood = Lit(new Color(0.18f, 0.11f, 0.07f), 0f, 0.1f);
            var iron = Lit(new Color(0.16f, 0.17f, 0.19f), 0.8f, 0.4f);

            // four wall planks per side would be heavy: three long boards front/back, a board each for the ends
            for (int i = 0; i < 3; i++)
            {
                float y = 0.12f + i * 0.2f;
                Plank("PlankFront" + i, new Vector3(0f, y, 0.32f), new Vector3(1.0f, 0.18f, 0.05f), i % 2 == 0 ? wood : darkWood);
                Plank("PlankBack" + i, new Vector3(0f, y, -0.32f), new Vector3(1.0f, 0.18f, 0.05f), i % 2 == 0 ? darkWood : wood);
            }
            Plank("EndLeft", new Vector3(-0.475f, 0.32f, 0f), new Vector3(0.05f, 0.6f, 0.64f), wood);
            Plank("EndRight", new Vector3(0.475f, 0.32f, 0f), new Vector3(0.05f, 0.6f, 0.64f), wood);
            Plank("Lid", new Vector3(0f, 0.63f, 0f), new Vector3(1.04f, 0.06f, 0.7f), darkWood);
            Plank("BandA", new Vector3(-0.3f, 0.32f, 0f), new Vector3(0.07f, 0.66f, 0.72f), iron);
            Plank("BandB", new Vector3(0.3f, 0.32f, 0f), new Vector3(0.07f, 0.66f, 0.72f), iron);

            // a very faint cold glow so the crate catches the eye from a distance without a marker
            var lightObject = new GameObject("Glow");
            lightObject.transform.SetParent(transform, false);
            lightObject.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            _glow = lightObject.AddComponent<Light>();
            _glow.type = LightType.Point;
            _glow.color = new Color(0.6f, 0.78f, 1f);
            _glow.intensity = 0.9f;
            _glow.range = 4.5f;
            _glow.shadows = LightShadows.None;
        }

        void Plank(string plankName, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = plankName;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(_visual, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        static Material Lit(Color c, float metallic, float smoothness)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            return m;
        }
    }
}
