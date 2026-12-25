using System.Collections.Generic;
using Dormant.Audio;
using Dormant.Combat;
using Dormant.Player;
using Dormant.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Dormant.Duel
{
    public enum CrateKind { Weapon, Medic, Ammo }

    /// <summary>
    /// A loot crate of the Team Arena (the same weathered crate as the Forgotten Shore, with a coloured lid).
    /// Walk up, press E: Weapon crates hand out a random gun, Medic crates restore HP, Ammo crates refill every gun you carry.
    /// It reappears at the same spot some seconds later, so the map keeps being worth running across.
    /// </summary>
    public sealed class ArenaCrate : MonoBehaviour
    {
        public CrateKind kind = CrateKind.Weapon;
        public float useRadius = 2.6f;
        public float respawnSeconds = 25f;

        static readonly string[] Primaries =
        {
            "ember_smg", "grave_ar", "ashfang_burst", "scoped_rifle", "tidebreaker_lmg",
            "shotgun", "gravemaw_auto", "hollowpoint_marksman", "sniper", "tidecaller_heavy",
        };
        static readonly string[] Sidearms = { "revolver", "machine_pistol", "ashen_pistol" };

        PlayerInventory _inv;
        PlayerGun _gun;
        Health _health;
        PlayerHUD _hud;
        Transform _visual;
        Light _glow;
        bool _open, _inRange;
        float _reopenAt;

        void Awake() => Build();

        void Start()
        {
            _inv = FindAnyObjectByType<PlayerInventory>();
            if (_inv != null) { _gun = _inv.GetComponent<PlayerGun>(); _health = _inv.GetComponent<Health>(); }
            _hud = FindAnyObjectByType<PlayerHUD>();
        }

        void Update()
        {
            if (_open)
            {
                if (Time.time >= _reopenAt) SetOpen(false);
                return;
            }
            if (_inv == null) return;
            if (_gun == null) _gun = _inv.GetComponent<PlayerGun>();
            bool inRange = !GameplayManager.IsPaused && (_inv.transform.position - transform.position).sqrMagnitude <= useRadius * useRadius &&
                           (_health == null || !_health.IsDead);
            if (inRange != _inRange)
            {
                _inRange = inRange;
                if (_hud != null) { if (inRange) _hud.ShowPrompt("[E]  Open the " + Label() + " crate"); else _hud.HidePrompt(); }
            }
            if (!inRange) return;
            bool pressed = (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) ||
                           (Gamepad.current != null && Gamepad.current.buttonNorth.wasPressedThisFrame);
            if (pressed) Open();
        }

        string Label() => kind == CrateKind.Weapon ? "weapon" : kind == CrateKind.Medic ? "medic" : "ammo";

        void Open()
        {
            if (_hud != null) _hud.HidePrompt();
            _inRange = false;
            string msg = "";
            switch (kind)
            {
                case CrateKind.Weapon: msg = GiveGun(); break;
                case CrateKind.Medic:
                    if (DuelMatch.Instance != null) DuelMatch.Instance.HealPlayer(70f);
                    msg = "[ Bandages and a vial: +70 HP. ]";
                    break;
                case CrateKind.Ammo:
                    if (_gun != null) _gun.AddAmmoAll(0.7f);
                    msg = "[ Ammunition for every gun you carry. ]";
                    break;
            }
            if (DuelMatch.Instance != null) DuelMatch.Instance.AddPlayerXp(DuelMatch.XpCrate);
            SceneAudioDirector.PlayImpact(transform.position);
            if (_hud != null) _hud.ShowRune(msg, 3f);
            SetOpen(true);
            _reopenAt = Time.time + respawnSeconds;
        }

        /// <summary>A random gun. Long guns take hotbar slot 1, sidearms slot 2 (first and second box; the sword and shield are never on the bar). A gun you already carry just gets more ammo.</summary>
        string GiveGun()
        {
            if (_inv == null || _inv.Db == null) return "[ The crate is empty. ]";
            bool side = Random.value < 0.22f;
            var pool = side ? Sidearms : Primaries;
            string id = pool[Random.Range(0, pool.Length)];
            var def = Resources.Load<GunDefinition>("Guns/" + id);
            if (def == null || _inv.Db.GetMemory(id) == null) return "[ The crate is empty. ]";

            if (_inv.Owns(id) && _inv.HotbarSlotOf(id) >= 0)
            {
                if (_gun != null) _gun.AddAmmo(id, def.magazineSize * 2);
                return $"[ {def.displayName}: more ammunition. ]";
            }
            _inv.AddMemory(id, false);
            if (_inv.HotbarSlotOf(id) < 0) _inv.AssignHotbar(_inv.FreeHotbarSlotOrCurrent(), id);
            return $"[ Among the splinters: {def.displayName}. ]";
        }

        void SetOpen(bool open)
        {
            _open = open;
            if (_visual != null) _visual.gameObject.SetActive(!open);
            if (_glow != null) _glow.enabled = !open;
        }

        // ---------------------------------------------------------------------

        Color KindColor() => kind == CrateKind.Weapon ? new Color(1f, 0.72f, 0.25f) : kind == CrateKind.Medic ? new Color(0.35f, 1f, 0.5f) : new Color(0.4f, 0.75f, 1f);

        void Build()
        {
            _visual = new GameObject("Crate").transform;
            _visual.SetParent(transform, false);
            var wood = Lit(new Color(0.30f, 0.19f, 0.11f), 0f, 0.15f, null);
            var dark = Lit(new Color(0.18f, 0.11f, 0.07f), 0f, 0.1f, null);
            var iron = Lit(new Color(0.16f, 0.17f, 0.19f), 0.8f, 0.4f, null);
            var mark = Lit(KindColor() * 0.4f, 0f, 0.3f, KindColor() * 2.2f);
            for (int i = 0; i < 3; i++)
            {
                float y = 0.12f + i * 0.2f;
                Plank("F" + i, new Vector3(0f, y, 0.32f), new Vector3(1.0f, 0.18f, 0.05f), i % 2 == 0 ? wood : dark);
                Plank("B" + i, new Vector3(0f, y, -0.32f), new Vector3(1.0f, 0.18f, 0.05f), i % 2 == 0 ? dark : wood);
            }
            Plank("EndL", new Vector3(-0.475f, 0.32f, 0f), new Vector3(0.05f, 0.6f, 0.64f), wood);
            Plank("EndR", new Vector3(0.475f, 0.32f, 0f), new Vector3(0.05f, 0.6f, 0.64f), wood);
            Plank("Lid", new Vector3(0f, 0.63f, 0f), new Vector3(1.04f, 0.06f, 0.7f), dark);
            Plank("BandA", new Vector3(-0.3f, 0.32f, 0f), new Vector3(0.07f, 0.66f, 0.72f), iron);
            Plank("BandB", new Vector3(0.3f, 0.32f, 0f), new Vector3(0.07f, 0.66f, 0.72f), iron);
            Plank("Mark", new Vector3(0f, 0.665f, 0f), new Vector3(0.42f, 0.02f, 0.42f), mark);       // the coloured lid plate says what is inside

            var lo = new GameObject("Glow");
            lo.transform.SetParent(transform, false);
            lo.transform.localPosition = new Vector3(0f, 1.0f, 0f);
            _glow = lo.AddComponent<Light>();
            _glow.type = LightType.Point;
            _glow.color = KindColor();
            _glow.intensity = 1.6f;
            _glow.range = 5f;
            _glow.shadows = LightShadows.None;
        }

        void Plank(string n, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = n;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(_visual, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        static Material Lit(Color c, float metallic, float smoothness, Color? emission)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emission.Value); }
            return m;
        }
    }
}
