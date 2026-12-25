using Dormant.Combat;
using Dormant.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Dormant.Player
{
    [RequireComponent(typeof(Health))]
    [DisallowMultipleComponent]
    public sealed class PlayerShield : MonoBehaviour
    {
        [SerializeField, Min(1)] int maxDurability = 6;
        [SerializeField, Range(30f, 180f)] float frontArc = 120f;
        [SerializeField, Min(1)] int heavyHitThreshold = 10;

        Health _health;
        PlayerInventory _inventory;
        Transform _shieldRoot;
        GameObject _shieldVisual;
        Text _durabilityLabel;
        int _durability;
        bool _raised;

        public int Durability => _durability;
        public int MaxDurability => maxDurability;
        public bool IsRaised => _raised;
        public bool IsBroken => _durability <= 0;

        void Awake()
        {
            _health = GetComponent<Health>();
            _inventory = GetComponent<PlayerInventory>();
        }

        void OnEnable()
        {
            if (_health == null) _health = GetComponent<Health>();
            if (_inventory == null) _inventory = GetComponent<PlayerInventory>();
            _durability = maxDurability;
            _health.DamageFilter += FilterDamage;
            BuildVisual();
            BuildHud();
            RefreshVisuals();
        }

        void OnDisable()
        {
            if (_health != null)
            {
                _health.DamageFilter -= FilterDamage;
            }
            if (_shieldRoot != null) Destroy(_shieldRoot.gameObject);
            if (_durabilityLabel != null && _durabilityLabel.canvas != null) Destroy(_durabilityLabel.canvas.gameObject);
            _shieldRoot = null;
            _shieldVisual = null;
            _durabilityLabel = null;
            _raised = false;
        }

        void Update()
        {
            bool wantsBlock = Mouse.current != null &&
                              Mouse.current.rightButton.isPressed &&
                              (_inventory == null || !_inventory.GunDrawn);
            _raised = wantsBlock && !IsBroken;
            RefreshVisuals();
        }

        public static PlayerShield DevEnable()
        {
            var player = FindAnyObjectByType<PlayerCombat>();
            if (player == null) return null;
            var shield = player.GetComponent<PlayerShield>();
            if (shield == null) shield = player.gameObject.AddComponent<PlayerShield>();
            shield.enabled = true;
            return shield;
        }

        public void ResetForRound()
        {
            _durability = maxDurability;
            _raised = false;
            if (_shieldVisual != null) _shieldVisual.SetActive(true);
            RefreshVisuals();
        }

        int FilterDamage(int amount, GameObject source)
        {
            if (!_raised || IsBroken || source == null) return amount;
            Vector3 toSource = source.transform.position - transform.position;
            toSource.y = 0f;
            if (toSource.sqrMagnitude < 0.0001f) return amount;
            float minimumDot = Mathf.Cos(frontArc * 0.5f * Mathf.Deg2Rad);
            if (Vector3.Dot(transform.forward, toSource.normalized) < minimumDot) return amount;

            _durability = Mathf.Max(0, _durability - (amount >= heavyHitThreshold ? 2 : 1));
            if (_durability == 0 && _shieldVisual != null) _shieldVisual.SetActive(false);
            RefreshVisuals();
            return 0;
        }

        void BuildVisual()
        {
            if (_shieldRoot != null) return;
            var animator = GetComponentInChildren<Animator>(true);
            var forearm = animator != null ? animator.GetBoneTransform(HumanBodyBones.LeftLowerArm) : null;
            _shieldRoot = new GameObject("DuelShield").transform;
            _shieldRoot.SetParent(forearm != null ? forearm : transform, false);
            _shieldRoot.localPosition = forearm != null ? new Vector3(0f, 0f, -0.08f) : new Vector3(-0.45f, 1.1f, 0.25f);
            _shieldRoot.localRotation = Quaternion.Euler(0f, 0f, 90f);
            _shieldVisual = new GameObject("ShieldPlate");
            _shieldVisual.transform.SetParent(_shieldRoot, false);
            AddPlate("Plate", new Vector3(0f, 0f, 0f), new Vector3(0.34f, 0.46f, 0.08f), new Color(0.13f, 0.17f, 0.21f));
            AddPlate("Rim", new Vector3(0f, 0f, -0.05f), new Vector3(0.26f, 0.38f, 0.04f), new Color(0.56f, 0.39f, 0.2f));
        }

        void AddPlate(string name, Vector3 position, Vector3 scale, Color color)
        {
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.name = name;
            plate.transform.SetParent(_shieldVisual.transform, false);
            plate.transform.localPosition = position;
            plate.transform.localScale = scale;
            var collider = plate.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            var renderer = plate.GetComponent<Renderer>();
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            block.SetColor("_BaseColor", color);
            renderer.SetPropertyBlock(block);
        }

        void BuildHud()
        {
            if (_durabilityLabel != null) return;
            var canvas = UIFactory.CreateCanvas("DuelShieldHUD", 95);
            canvas.transform.SetParent(transform, false);
            _durabilityLabel = UIFactory.DisplayLabel(canvas.transform, "", 22, TextAnchor.MiddleRight, UIFactory.RuneColor);
            UIFactory.Place(UIFactory.Rect(_durabilityLabel.gameObject), new Vector2(1f, 0f), new Vector2(-180f, 132f), new Vector2(340f, 52f));
        }

        void RefreshVisuals()
        {
            if (_shieldRoot != null)
            {
                _shieldRoot.gameObject.SetActive(_raised && !IsBroken);
                _shieldRoot.localRotation = Quaternion.Euler(0f, _raised ? -18f : 90f, 90f);
            }
            if (_durabilityLabel != null)
            {
                _durabilityLabel.text = IsBroken ? "SHIELD BROKEN" : $"SHIELD  {_durability}/{maxDurability}";
                _durabilityLabel.color = IsBroken ? new Color(0.75f, 0.34f, 0.28f) : UIFactory.RuneColor;
            }
        }
    }
}
