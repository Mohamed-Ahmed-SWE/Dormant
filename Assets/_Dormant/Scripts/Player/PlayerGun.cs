using System;
using System.Collections.Generic;
using Dormant.Audio;
using Dormant.Combat;
using Dormant.UI;
using StarterAssets;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Dormant.Player
{
    /// <summary>
    /// The Ashen Pistol. It is a Tool Memory: press its hotbar key to draw or holster it.
    /// While drawn: Left Mouse / Right Trigger fires at the crosshair, R / X (gamepad) reloads,
    /// and holding Right Mouse / Left Trigger looks through the scope (zoomed view with a scope overlay).
    /// The sword is put away and the sword arm holds the pistol.
    /// Attaches itself to the player, so no scene or prefab edit is needed.
    /// </summary>
    [DefaultExecutionOrder(50)]
    [DisallowMultipleComponent]
    public class PlayerGun : MonoBehaviour
    {
        [Header("Weapon Defaults")]
        [Tooltip("Base damage per bullet. Strength / gear damage bonus and Perception crits are added like a sword hit (the sword's combo hits for 10 / 10 / 20).")]
        [SerializeField] int damage = 14;
        [SerializeField] float scopedDamageBonus = 1.25f;
        [SerializeField] int magazineSize = 8;
        [SerializeField] float fireInterval = 0.32f;
        [SerializeField] float reloadSeconds = 1.4f;
        [SerializeField] float range = 150f;
        [SerializeField] float gunScale = 1.4f;
        [SerializeField] GunDefinition definition;
        [SerializeField] LayerMask hitMask = ~0;

        [Header("Scope")]
        [SerializeField] float scopeFov = 14f;
        [SerializeField] float scopeLookScale = 0.3f;

        [Header("Grip (hand-bone space, same as the sword)")]
        [SerializeField] Vector3 gripOffset = new Vector3(0.0153f, 0.004f, -0.0013f);
        [SerializeField] Vector3 barrelAxisLocal = new Vector3(0f, 0f, -1f);
        [SerializeField] Vector3 edgeAxisLocal = new Vector3(1f, 0f, 0f);

        /// <summary>Every gun keeps its own magazine and reserve - switching guns never refills or shares ammo.</summary>
        sealed class GunState { public int ammo, reserve; }
        readonly Dictionary<string, GunState> _states = new Dictionary<string, GunState>();
        GunState _state = new GunState();

        public int Ammo => _state.ammo;
        public int Reserve => _state.reserve;
        public int MagazineSize => magazineSize;
        public bool Reloading => _reloading;
        public bool Scoped => _scope > 0.5f;
        public bool Drawn => _inv != null && _inv.GunDrawn;
        /// <summary>In the Team Arena the reserve is limited (crates restock it); in the story world it never runs out.</summary>
        static bool FiniteReserve => Dormant.Duel.DuelMatch.Instance != null;
        public string AmmoText => _reloading ? "..." : _state.ammo + (FiniteReserve ? "/" + _state.reserve : "/" + magazineSize);
        public string ActiveGunId => _activeGunId;

        /// <summary>The magazine / reserve text of any carried gun (the hotbar shows one per slot).</summary>
        public string AmmoTextOf(string gunId)
        {
            if (gunId == _activeGunId) return AmmoText;
            var def = Resources.Load<GunDefinition>("Guns/" + gunId);
            if (def == null) return "";
            var s = StateFor(def);
            return s.ammo + (FiniteReserve ? "/" + s.reserve : "/" + Mathf.Max(1, def.magazineSize));
        }
        public event Action<float> ReloadStarted;
        public event Action<bool> HitConfirmed;      // true = the shot killed

        GunState StateFor(GunDefinition def)
        {
            string id = def != null ? def.id : "ashen_pistol";
            if (!_states.TryGetValue(id, out var s))
            {
                s = new GunState { ammo = def != null ? Mathf.Max(1, def.magazineSize) : 8, reserve = def != null ? def.reserveAmmo : 48 };
                _states[id] = s;
            }
            return s;
        }

        /// <summary>Full magazines and reserve for every gun (a new life in the Team Arena).</summary>
        public void RefillAll()
        {
            foreach (var pair in _states)
            {
                var def = Resources.Load<GunDefinition>("Guns/" + pair.Key);
                if (def == null) continue;
                pair.Value.ammo = Mathf.Max(1, def.magazineSize);
                pair.Value.reserve = def.reserveAmmo;
            }
            _reloading = false;
            _burstLeft = 0;
            _inv?.RefreshUI();
        }

        /// <summary>Ammo crate: adds <paramref name="rounds"/> to a gun's reserve (a gun not carried yet gets a fresh state).</summary>
        public void AddAmmo(string gunId, int rounds)
        {
            var def = Resources.Load<GunDefinition>("Guns/" + gunId);
            if (def == null) return;
            var s = StateFor(def);
            s.reserve = Mathf.Min(s.reserve + rounds, def.reserveAmmo * 2);
            _inv?.RefreshUI();
        }

        public void AddAmmoAll(float fractionOfReserve)
        {
            foreach (var pair in new List<string>(_states.Keys))
            {
                var def = Resources.Load<GunDefinition>("Guns/" + pair);
                if (def != null) AddAmmo(pair, Mathf.Max(1, Mathf.RoundToInt(def.reserveAmmo * fractionOfReserve)));
            }
        }

        PlayerInventory _inv;
        PlayerCombat _combat;
        ThirdPersonController _tpc;
        CharacterController _cc;
        Animator _anim;
        Transform _upperArm, _lowerArm, _hand, _swordObject;
        Transform _gun, _muzzle;
        GameObject _burst;
        LineRenderer _tracer;
        Light _flash;
        AudioSource _audio;
        AudioClip _shotClip, _clickClip, _reloadClip;
        readonly List<Material> _gunMaterials = new List<Material>();
        string _activeGunId;
        readonly RaycastHit[] _hits = new RaycastHit[24];
        readonly RaycastHit[] _bulletHits = new RaycastHit[24];
        Vector3 _tracerStart;
        Vector3 _tracerEndPoint;
        float _tracerStartTime;

        // scope
        CinemachineCamera _vcam;
        CinemachineThirdPersonFollow _follow;
        Vector3 _baseShoulder;
        Vector2 _baseLook;
        bool _devScope, _bodyHidden;
        Renderer[] _bodyRenderers;
        ShadowCastingMode[] _bodyModes;
        Canvas _scopeCanvas;
        RawImage _scopeImage;
        Texture2D _scopeTex;
        float _scopeAspect;
        float _scope;

        float _weight, _nextShot, _reloadEnd, _flashEnd, _tracerEnd, _recoil, _lastShot = -10f, _bloom;
        Vector3 _armDir;
        bool _reloading, _wasDrawn;
        int _burstLeft;

        // crosshair + hit marker
        Canvas _crossCanvas;
        RectTransform[] _ticks;
        Image _hitMark;
        float _hitMarkEnd;
        bool _hitKill;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded += (_, __) => AttachAll();
            AttachAll();
        }

        static void AttachAll()
        {
            foreach (var inv in FindObjectsByType<PlayerInventory>(FindObjectsInactive.Include))
                if (inv.GetComponent<PlayerGun>() == null) inv.gameObject.AddComponent<PlayerGun>();
        }

        void Awake()
        {
            _inv = GetComponent<PlayerInventory>();
            _combat = GetComponent<PlayerCombat>();
            _tpc = GetComponent<ThirdPersonController>();
            _cc = GetComponent<CharacterController>();
            _anim = GetComponent<Animator>();
            if (_tpc != null) _baseLook = _tpc.LookSensitivity;
            if (definition == null) definition = Resources.Load<GunDefinition>("Guns/ashen_pistol");
            ApplyDefinitionValues();
            _activeGunId = definition != null ? definition.id : "ashen_pistol";
            _state = StateFor(definition);
            if (_anim != null && _anim.isHuman)
            {
                _upperArm = _anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
                _lowerArm = _anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
                _hand = _anim.GetBoneTransform(HumanBodyBones.RightHand);
            }
            _swordObject = transform.Find("Sword");
            BuildGun();
            _shotClip = MakeShot(definition != null ? definition.shotSoundVariant : "pistol");
            _clickClip = MakeClicks("PistolClick", 0.12f, 0.02f, -1f);
            _reloadClip = MakeClicks("PistolReload", reloadSeconds, 0.30f, reloadSeconds - 0.28f);
        }

        void OnDestroy()
        {
            if (_scopeTex != null) Destroy(_scopeTex);
        }

        // ---------------------------------------------------------------------

        void Update()
        {
            if (_inv == null) return;
            bool drawn = _inv.GunDrawn;
            if (drawn != _wasDrawn) { _wasDrawn = drawn; OnDrawChanged(drawn); }
            if (drawn && !string.IsNullOrEmpty(_inv.CurrentGunId) && _inv.CurrentGunId != _activeGunId)
                SwitchGun(_inv.CurrentGunId);

            var kb = Keyboard.current; var mouse = Mouse.current; var gp = Gamepad.current;
            bool blocked = GameplayManager.IsPaused || (GameplayManager.Instance != null && GameplayManager.Instance.OverlayOpen);
            bool wantScope = drawn && definition != null && definition.hasScope && !blocked && !_reloading &&
                             ((mouse != null && mouse.rightButton.isPressed) || (gp != null && gp.leftTrigger.ReadValue() > 0.4f) || _devScope);
            _scope = Mathf.MoveTowards(_scope, wantScope ? 1f : 0f, 7f * Time.unscaledDeltaTime);
            ApplyScope();
            UpdateHint(drawn && !blocked && _scope < 0.3f);

            _weight = Mathf.MoveTowards(_weight, drawn ? 1f : 0f, 5f * Time.deltaTime);
            _recoil = Mathf.MoveTowards(_recoil, 0f, 6f * Time.deltaTime);
            _bloom = Mathf.MoveTowards(_bloom, 0f, (1.2f + _bloom) * Time.deltaTime);
            UpdateCrosshair(drawn && !blocked);
            if (_reloading && Time.time >= _reloadEnd) FinishReload();
            if (_flash != null && _flash.enabled && Time.time >= _flashEnd) { _flash.enabled = false; _burst.SetActive(false); }
            if (_tracer != null && _tracer.enabled)
            {
                float progress = Mathf.Clamp01((Time.time - _tracerStartTime) / 0.05f);
                float tail = Mathf.Clamp01(progress - 0.20f);
                Vector3 streakStart = Vector3.Lerp(_tracerStart, _tracerEndPoint, tail);
                Vector3 streakEnd = Vector3.Lerp(_tracerStart, _tracerEndPoint, progress);
                _tracer.SetPosition(0, streakStart);
                _tracer.SetPosition(1, streakEnd);
                _tracer.widthMultiplier = 1f - progress;
                if (progress >= 1f) _tracer.enabled = false;
            }

            if (!drawn || blocked) return;
            if (_combat != null && _combat.CurrentState != PlayerCombat.State.Idle) return;
            if (_hp == null) _hp = GetComponentInParent<Dormant.Combat.Health>();
            if (_hp != null && _hp.IsDead) { _burstLeft = 0; return; }          // the dead do not shoot

            bool pressed = (mouse != null && mouse.leftButton.wasPressedThisFrame) ||
                           (gp != null && gp.rightTrigger.wasPressedThisFrame);
            bool held = (mouse != null && mouse.leftButton.isPressed) || (gp != null && gp.rightTrigger.isPressed);
            bool reload = (kb != null && kb.rKey.wasPressedThisFrame) ||
                          (gp != null && gp.buttonWest.wasPressedThisFrame);   // X: the pistol owns it while drawn (no sword swings)

            var mode = definition != null ? definition.fireMode : GunFireMode.Semi;
            if (reload) { _burstLeft = 0; StartReload(); }
            else if (_burstLeft > 0)
            {
                if (Time.time >= _nextShot && _state.ammo > 0) { _burstLeft--; Fire(); } else if (_state.ammo <= 0) _burstLeft = 0;
            }
            else if (mode == GunFireMode.Auto ? held : pressed)
            {
                bool had = _state.ammo > 0 && !_reloading && Time.time >= _nextShot;
                TryFire();
                if (had && mode == GunFireMode.Burst) _burstLeft = Mathf.Max(0, definition.burstCount - 1);
            }
        }

        void OnDrawChanged(bool drawn)
        {
            if (_swordObject == null) _swordObject = transform.Find("Sword");
            if (_swordObject != null) _swordObject.gameObject.SetActive(!drawn);
            if (drawn)
            {
                if (_gun != null) _gun.gameObject.SetActive(true);
                _armDir = Vector3.zero;
                SceneAudioDirector.PlayUi();
            }
            _inv.RefreshUI();
        }

        void ApplyDefinitionValues()
        {
            if (definition == null) return;
            damage = definition.damage;
            scopedDamageBonus = definition.scopedDamageBonus;
            magazineSize = Mathf.Max(1, definition.magazineSize);
            fireInterval = Mathf.Max(0.05f, definition.fireInterval);
            reloadSeconds = Mathf.Max(0.1f, definition.reloadSeconds);
            range = Mathf.Max(1f, definition.range);
            // softer zoom: normal sights ~45 FOV, sniper scopes no tighter than ~16 (the old 5-10 was far too strong)
            scopeFov = definition.sniperScope ? Mathf.Max(definition.scopeFov, 16f) : Mathf.Max(definition.scopeFov, 44f);
            scopeLookScale = definition.scopeLookScale;
        }

        void SwitchGun(string gunId)
        {
            var next = Resources.Load<GunDefinition>("Guns/" + gunId);
            if (next == null)
            {
                Debug.LogError($"[Dormant] Missing GunDefinition at Resources/Guns/{gunId}.");
                return;
            }
            if (next.isMelee)
            {
                Debug.LogWarning($"[Dormant] {next.displayName} is a melee item and cannot be fired as a gun.");
                return;
            }

            if (_gun != null) Destroy(_gun.gameObject);
            if (_flash != null) Destroy(_flash.gameObject);
            if (_burst != null) Destroy(_burst);
            if (_tracer != null) Destroy(_tracer.gameObject);
            foreach (var material in _gunMaterials) if (material != null) Destroy(material);
            _gunMaterials.Clear();
            if (_shotClip != null) Destroy(_shotClip);
            if (_clickClip != null) Destroy(_clickClip);
            if (_reloadClip != null) Destroy(_reloadClip);

            definition = next;
            _activeGunId = gunId;
            ApplyDefinitionValues();
            _state = StateFor(definition);               // this gun's own magazine and reserve
            _reloading = false;
            _burstLeft = 0;
            _bloom = 0f;
            CancelInvoke(nameof(StartReload));
            _scope = 0f;
            BuildGun();
            _shotClip = MakeShot(definition.shotSoundVariant);
            _clickClip = MakeClicks(definition.id + "Click", 0.12f, 0.02f, -1f);
            _reloadClip = MakeClicks(definition.id + "Reload", reloadSeconds, 0.30f, reloadSeconds - 0.28f);
            UpdateHint(_inv.GunDrawn);
            _inv.RefreshUI();
        }

        void FinishReload()
        {
            _reloading = false;
            int take = FiniteReserve ? Mathf.Min(magazineSize - _state.ammo, _state.reserve) : magazineSize - _state.ammo;
            _state.ammo += take;
            if (FiniteReserve) _state.reserve -= take;
            _inv.RefreshUI();
        }

        void StartReload()
        {
            if (_reloading || _state.ammo >= magazineSize || (FiniteReserve && _state.reserve <= 0)) return;
            _reloading = true;
            _reloadEnd = Time.time + reloadSeconds;
            ReloadStarted?.Invoke(reloadSeconds);
            _audio.pitch = 1f;
            _audio.PlayOneShot(_reloadClip, 0.6f * Dormant.Core.GameSettings.Sfx);
            _inv.RefreshUI();
        }

        void TryFire()
        {
            if (_reloading || Time.time < _nextShot) return;
            if (_state.ammo <= 0)
            {
                _audio.pitch = 1f;
                _audio.PlayOneShot(_clickClip, 0.7f);
                _nextShot = Time.time + 0.3f;
                StartReload();
                return;
            }
            Fire();
        }

        void Fire()
        {
            _nextShot = Time.time + fireInterval + (definition.fireMode == GunFireMode.Burst && _burstLeft == 0 ? 0.24f : 0f);
            _state.ammo--;
            _lastShot = Time.time;
            _recoil = 1f;
            _audio.pitch = UnityEngine.Random.Range(0.94f, 1.06f) * (definition != null ? definition.soundPitch : 1f);
            _audio.PlayOneShot(_shotClip, 0.9f * Dormant.Core.GameSettings.Sfx);

            Vector3 muzzle = _muzzle != null ? _muzzle.position : transform.position + Vector3.up * 1.4f;
            Vector3 lastPoint = muzzle + AimDirection() * range;
            bool scoped = _scope > 0.8f;
            float spread = CurrentSpread();
            int pellets = definition != null ? Mathf.Max(1, definition.pellets) : 1;
            bool anyHit = false, anyKill = false;
            for (int p = 0; p < pellets; p++)
            {
                lastPoint = ShootRay(spread, scoped, muzzle, out bool hit, out bool kill);
                anyHit |= hit; anyKill |= kill;
                if (p == 0 || p == pellets - 1) ShowShot(muzzle, lastPoint);
            }
            if (anyHit) ShowHitMarker(anyKill);

            // recoil: the view kicks up (a little sideways), and the crosshair blooms with sustained fire
            if (_tpc != null && definition != null)
            {
                float k = scoped ? 0.55f : 1f;
                _tpc.AddLookKick(definition.recoilPitch * k * UnityEngine.Random.Range(0.8f, 1.2f), UnityEngine.Random.Range(-definition.recoilYaw, definition.recoilYaw) * k);
            }
            _bloom = Mathf.Min(_bloom + (definition != null ? definition.bloomPerShot : 0.3f), 4f);

            _inv.RefreshUI();
            if (_state.ammo <= 0) Invoke(nameof(StartReload), 0.35f);
        }

        /// <summary>Cone half-angle in degrees: hip or aimed base + movement + the bloom built up by recent shots.</summary>
        float CurrentSpread()
        {
            if (definition == null) return 1f;
            float baseSpread = Mathf.Lerp(definition.spreadHip, definition.spreadAds, _scope);
            float speed = _cc != null ? new Vector2(_cc.velocity.x, _cc.velocity.z).magnitude : 0f;
            float move = Mathf.Clamp01(speed / 5f) * definition.spreadMove * Mathf.Lerp(1f, 0.35f, _scope);
            float air = _cc != null && !_cc.isGrounded ? definition.spreadMove * 1.5f : 0f;
            return baseSpread + move + air + _bloom * Mathf.Lerp(1f, 0.5f, _scope);
        }

        /// <summary>One bullet (or pellet): a ray from the camera inside the spread cone. Damage falls off with distance, a head hit multiplies it.</summary>
        Vector3 ShootRay(float spreadDeg, bool scoped, Vector3 muzzle, out bool hitSomething, out bool killed)
        {
            hitSomething = killed = false;
            var cam = Camera.main;
            if (cam == null) return transform.position + transform.forward * range;

            Vector3 fwd = cam.transform.forward;
            Vector2 r = UnityEngine.Random.insideUnitCircle * Mathf.Tan(spreadDeg * Mathf.Deg2Rad);
            Vector3 dir = (fwd + cam.transform.right * r.x + cam.transform.up * r.y).normalized;

            // start the ray beyond the player so rocks behind the knight never block the shot
            Vector3 head = transform.position + Vector3.up * 1.5f;
            float skip = Mathf.Max(0f, Vector3.Dot(head - cam.transform.position, fwd));
            var ray = new Ray(cam.transform.position + fwd * skip, dir);
            int n = Physics.RaycastNonAlloc(ray, _hits, range, hitMask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue; int bestIndex = -1;
            for (int i = 0; i < n; i++)
            {
                var h = _hits[i];
                if (h.collider.transform.IsChildOf(transform)) continue;       // never shoot yourself
                if (h.distance < best) { best = h.distance; bestIndex = i; }
            }
            Vector3 aimPoint = bestIndex >= 0 ? _hits[bestIndex].point : ray.origin + ray.direction * range;

            // The bullet really leaves the muzzle: anything solid between the gun and the aim point
            // (a wall next to you, a corner, another body) stops it there. Nothing passes through walls.
            Vector3 toAim = aimPoint - muzzle;
            float aimDist = toAim.magnitude;
            RaycastHit hit = default;
            bool hasHit = false;
            if (aimDist > 0.01f)
            {
                var bullet = new Ray(muzzle, toAim / aimDist);
                int m = Physics.RaycastNonAlloc(bullet, _bulletHits, aimDist + 0.05f, hitMask, QueryTriggerInteraction.Ignore);
                float first = float.MaxValue; int firstIndex = -1;
                for (int i = 0; i < m; i++)
                {
                    var h = _bulletHits[i];
                    if (h.collider.transform.IsChildOf(transform)) continue;
                    if (h.distance < first) { first = h.distance; firstIndex = i; }
                }
                if (firstIndex >= 0)
                {
                    hit = _bulletHits[firstIndex];
                    hasHit = true;
                }
            }
            if (!hasHit) return aimPoint;

            var health = hit.collider.GetComponentInParent<Health>();
            if (health != null && health.gameObject != gameObject && !health.IsDead)
            {
                bool headshot = hit.point.y > health.transform.position.y + 1.45f;
                float dmg = RollDamage(hit.distance, headshot, scoped);
                var match = Dormant.Duel.DuelMatch.Instance;
                bool landed = match != null
                    ? match.HitFromPlayer(health, dmg, gameObject, headshot)
                    : health.TakeDamage(Mathf.Max(1, Mathf.RoundToInt(dmg)), gameObject);
                hitSomething = landed;
                killed = landed && health.IsDead;
            }
            SpawnImpact(hit.point, hit.normal, health != null);
            SceneAudioDirector.PlayImpact(hit.point);
            return hit.point;
        }

        /// <summary>Base damage, distance falloff, head multiplier. In the story world strength gear and Perception crits still count.</summary>
        float RollDamage(float distance, bool headshot, bool scoped)
        {
            float dmg = definition != null ? definition.DamageAt(distance) : damage;
            if (Dormant.Duel.DuelMatch.Instance == null)
            {
                dmg += _combat != null ? _combat.DamageBonus : 0;
                if (_combat != null && UnityEngine.Random.value < _combat.CritChance) dmg *= 1.5f;
                if (scoped) dmg *= scopedDamageBonus;
            }
            if (headshot) dmg *= definition != null ? definition.headshotMultiplier : 2f;
            return Mathf.Max(1f, dmg);
        }

        // ---------------------------------------------------------------------
        // Crosshair (grows with spread) and hit marker
        // ---------------------------------------------------------------------

        void ShowHitMarker(bool kill)
        {
            _hitMarkEnd = Time.time + 0.14f;
            _hitKill = kill;
            HitConfirmed?.Invoke(kill);
            if (_audio != null && _clickClip != null) { _audio.pitch = kill ? 1.5f : 2.2f; _audio.PlayOneShot(_clickClip, 0.35f); }
        }

        void UpdateCrosshair(bool show)
        {
            bool sniperZoom = definition != null && definition.sniperScope && _scope > 0.3f;
            show = show && !sniperZoom && _weight > 0.5f;
            if (_crossCanvas == null)
            {
                if (!show) return;
                _crossCanvas = UIFactory.CreateCanvas("CrosshairCanvas", 21);
                _crossCanvas.transform.SetParent(transform, false);
                _ticks = new RectTransform[4];
                for (int i = 0; i < 4; i++)
                {
                    var go = new GameObject("Tick" + i, typeof(RectTransform), typeof(Image));
                    go.transform.SetParent(_crossCanvas.transform, false);
                    var img = go.GetComponent<Image>();
                    img.color = new Color(1f, 1f, 1f, 0.9f);
                    img.raycastTarget = false;
                    _ticks[i] = go.GetComponent<RectTransform>();
                    _ticks[i].anchorMin = _ticks[i].anchorMax = new Vector2(0.5f, 0.5f);
                    _ticks[i].sizeDelta = i % 2 == 0 ? new Vector2(3f, 13f) : new Vector2(13f, 3f);
                }
                var dot = new GameObject("Dot", typeof(RectTransform), typeof(Image));
                dot.transform.SetParent(_crossCanvas.transform, false);
                var dimg = dot.GetComponent<Image>(); dimg.color = new Color(1f, 1f, 1f, 0.85f); dimg.raycastTarget = false;
                var drt = dot.GetComponent<RectTransform>(); drt.anchorMin = drt.anchorMax = new Vector2(0.5f, 0.5f); drt.sizeDelta = new Vector2(3f, 3f);
                var hm = new GameObject("HitMark", typeof(RectTransform), typeof(Image));
                hm.transform.SetParent(_crossCanvas.transform, false);
                _hitMark = hm.GetComponent<Image>(); _hitMark.raycastTarget = false;
                _hitMark.sprite = UIStyle.DiamondRing;
                var hrt = hm.GetComponent<RectTransform>(); hrt.anchorMin = hrt.anchorMax = new Vector2(0.5f, 0.5f); hrt.sizeDelta = new Vector2(46f, 46f);
            }
            if (_crossCanvas.enabled != show) _crossCanvas.enabled = show;
            if (!show) return;

            var cam = Camera.main;
            float pxPerRad = cam != null ? Screen.height / (2f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad)) : 900f;
            float gap = 5f + Mathf.Tan(CurrentSpread() * Mathf.Deg2Rad) * pxPerRad * 0.5f;
            gap = Mathf.Min(gap, 150f);
            _ticks[0].anchoredPosition = new Vector2(0f, gap + 6f);
            _ticks[1].anchoredPosition = new Vector2(gap + 6f, 0f);
            _ticks[2].anchoredPosition = new Vector2(0f, -gap - 6f);
            _ticks[3].anchoredPosition = new Vector2(-gap - 6f, 0f);
            var cc = Dormant.Core.GameSettings.CrosshairColor;
            for (int i = 0; i < 4; i++) { var ti = _ticks[i].GetComponent<Image>(); if (ti != null) ti.color = cc; }
            float a = Mathf.Clamp01((_hitMarkEnd - Time.time) / 0.14f);
            _hitMark.color = _hitKill ? new Color(1f, 0.25f, 0.2f, a) : new Color(1f, 1f, 1f, a * 0.9f);
        }

        Vector3 AimDirection()
        {
            var cam = Camera.main;
            return cam != null ? cam.transform.forward : transform.forward;
        }

        static Material _impactMat;

        public static void SpawnImpact(Vector3 point, Vector3 normal, bool creature)
        {
            var effect = new GameObject(creature ? "CreatureImpact" : "WallImpact");
            effect.transform.SetPositionAndRotation(point, Quaternion.LookRotation(normal.sqrMagnitude > 0.01f ? normal : Vector3.up));

            var particles = effect.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.duration = 0.25f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.38f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(creature ? 1f : 1.4f, creature ? 2.6f : 3.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.055f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                creature ? new Color32(70, 18, 12, 255) : new Color32(205, 198, 176, 255));
            main.gravityModifier = creature ? 0.55f : 0.35f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = particles.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, creature ? 7 : 10) });

            var shape = particles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = creature ? 32f : 18f;
            shape.radius = 0.025f;

            var renderer = effect.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            if (_impactMat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
                if (shader != null) _impactMat = new Material(shader);
            }
            if (_impactMat != null) renderer.sharedMaterial = _impactMat;

            particles.Play();
            Destroy(effect, 1f);
        }

        void ShowShot(Vector3 from, Vector3 to)
        {
            if (Dormant.Duel.LanMatch.Instance != null) Dormant.Duel.LanMatch.Instance.SendShot(to);
            _tracerStart = from;
            _tracerEndPoint = to;
            _tracerStartTime = Time.time;
            _tracer.SetPosition(0, from);
            _tracer.SetPosition(1, from);
            _tracer.widthMultiplier = 1f;
            _tracer.enabled = true;
            _tracerEnd = Time.time + 0.05f;
            _flash.transform.position = from;
            _flash.enabled = true;
            _burst.transform.position = from;
            _burst.SetActive(true);
            _flashEnd = Time.time + 0.05f;
        }

        // ---------------------------------------------------------------------
        // Scope: zoom the camera, slow the look speed, hide the body, show the overlay
        // ---------------------------------------------------------------------

        void ApplyScope()
        {
            if (_vcam == null)
            {
                _vcam = transform.root.GetComponentInChildren<CinemachineCamera>(true);
                if (_vcam != null)
                {
                    _follow = _vcam.GetComponent<CinemachineThirdPersonFollow>();
                    if (_follow != null) _baseShoulder = _follow.ShoulderOffset;
                }
            }
            float ease = _scope * _scope * (3f - 2f * _scope);

            // over-the-shoulder while a gun is drawn, so the crosshair sits beside the body, not on it
            _aimSide = Mathf.MoveTowards(_aimSide, Drawn ? 1f : 0f, Time.deltaTime * 4f);
            float side = _aimSide * _aimSide * (3f - 2f * _aimSide);
            // PlayerRunFeel has set this frame's normal shoulder; a drawn gun goes further over and closer, so the mark is well clear of his body
            Vector3 shoulder = _follow != null ? Vector3.Lerp(_follow.ShoulderOffset, new Vector3(1.05f, _baseShoulder.y + 0.3f, _baseShoulder.z), side) : _baseShoulder;
            if (_follow != null) _follow.CameraDistance = Mathf.Lerp(_follow.CameraDistance, 3.6f, side);

            if (_scope > 0f && _vcam != null)
            {
                // PlayerRunFeel has already set this frame's normal FOV / distance (it runs first); blend from there
                var lens = _vcam.Lens;
                lens.FieldOfView = Mathf.Lerp(lens.FieldOfView, scopeFov, ease);
                _vcam.Lens = lens;
                if (_follow != null && SniperZoom)
                {
                    _follow.CameraDistance = Mathf.Lerp(_follow.CameraDistance, 0.2f, ease);
                    shoulder = Vector3.Lerp(shoulder, new Vector3(0.15f, _baseShoulder.y, 0f), ease);
                }
            }
            if (_follow != null && (side > 0f || _scope > 0f)) _follow.ShoulderOffset = shoulder;
            if (_tpc != null)
            {
                // player settings: look sensitivity, scope sensitivity, invert Y
                Vector2 look = _baseLook * Dormant.Core.GameSettings.Look * Mathf.Lerp(1f, scopeLookScale * Dormant.Core.GameSettings.Scope, ease);
                if (Dormant.Core.GameSettings.InvertY) look.y = -look.y;
                _tpc.LookSensitivity = look;
            }
            SetBodyHidden(SniperZoom && _scope > 0.6f);
            UpdateOverlay(SniperZoom ? ease : 0f);       // the black lens screen is for sniper-type guns only; other guns zoom with a plain crosshair
        }

        float _aimSide;
        Dormant.Combat.Health _hp;

        bool SniperZoom => definition != null && definition.hasScope && definition.sniperScope;

        Canvas _hintCanvas;
        Text _hintLabel;

        /// <summary>A one-line reminder of the pistol controls above the hotbar while the pistol is drawn.</summary>
        void UpdateHint(bool show)
        {
            if (_hintCanvas == null)
            {
                if (!show) return;
                _hintCanvas = UIFactory.CreateCanvas("GunHintCanvas", 22);
                _hintCanvas.transform.SetParent(transform, false);
                _hintLabel = UIFactory.Label(_hintCanvas.transform, "", 20, TextAnchor.MiddleCenter, UIFactory.MutedText);
                UIFactory.Place(UIFactory.Rect(_hintLabel.gameObject), new Vector2(0.5f, 0f), new Vector2(0, 196), new Vector2(900, 36));
            }
            if (_hintLabel != null)
            {
                string fireWord = definition != null && definition.fireMode == GunFireMode.Auto ? "hold LEFT MOUSE: fire" : "LEFT MOUSE: fire";
                _hintLabel.text = definition != null && definition.hasScope
                    ? "Hold RIGHT MOUSE: " + (definition.sniperScope ? "scope" : "aim") + "        " + fireWord + "        R: reload"
                    : fireWord + "        R: reload";
            }
            if (_hintCanvas.enabled != show) _hintCanvas.enabled = show;
        }

        void SetBodyHidden(bool hide)
        {
            if (hide == _bodyHidden) return;
            _bodyHidden = hide;
            if (_bodyRenderers == null)
            {
                var all = GetComponentsInChildren<Renderer>(true);
                var list = new System.Collections.Generic.List<Renderer>();
                foreach (var r in all) if (r is SkinnedMeshRenderer || r is MeshRenderer) list.Add(r);
                _bodyRenderers = list.ToArray();
                _bodyModes = new ShadowCastingMode[_bodyRenderers.Length];
                for (int i = 0; i < _bodyRenderers.Length; i++) _bodyModes[i] = _bodyRenderers[i].shadowCastingMode;
            }
            for (int i = 0; i < _bodyRenderers.Length; i++)
                if (_bodyRenderers[i] != null) _bodyRenderers[i].shadowCastingMode = hide ? ShadowCastingMode.ShadowsOnly : _bodyModes[i];
        }

        void UpdateOverlay(float ease)
        {
            if (_scopeCanvas == null)
            {
                if (ease <= 0.001f) return;
                _scopeCanvas = UIFactory.CreateCanvas("ScopeCanvas", 30);
                _scopeCanvas.transform.SetParent(transform, false);
                var go = new GameObject("Scope", typeof(RectTransform), typeof(RawImage));
                go.transform.SetParent(_scopeCanvas.transform, false);
                UIFactory.Stretch(UIFactory.Rect(go));
                _scopeImage = go.GetComponent<RawImage>();
                _scopeImage.raycastTarget = false;
            }
            bool show = ease > 0.001f;
            if (_scopeCanvas.enabled != show) _scopeCanvas.enabled = show;
            if (!show) return;
            float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            if (_scopeTex == null || Mathf.Abs(aspect - _scopeAspect) > 0.01f) RebuildScopeTexture(aspect);
            _scopeImage.color = new Color(1f, 1f, 1f, Mathf.Clamp01(ease * 1.4f));
        }

        /// <summary>A black screen with a round lens window, a soft dark rim, a duplex crosshair, mil-dots and a red centre dot.</summary>
        void RebuildScopeTexture(float aspect)
        {
            _scopeAspect = aspect;
            int h = 540, w = Mathf.Clamp(Mathf.RoundToInt(h * aspect), 540, 1400);
            if (_scopeTex != null) Destroy(_scopeTex);
            _scopeTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[w * h];
            const float R = 0.47f;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float nx = (x + 0.5f - w * 0.5f) / h, ny = (y + 0.5f - h * 0.5f) / h;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    float a; float r = 0f, g = 0f, b = 0f;
                    if (d >= R) a = 1f;
                    else
                    {
                        a = Mathf.SmoothStep(0.30f, R, d) * 0.55f;                         // lens falls dark toward the rim
                        a = Mathf.Max(a, Mathf.InverseLerp(R - 0.010f, R, d));              // crisp rim
                        float ax = Mathf.Abs(nx), ay = Mathf.Abs(ny);
                        float thick = Mathf.Lerp(0.0016f, 0.0042f, Mathf.InverseLerp(0.05f, 0.16f, Mathf.Max(ax, ay)));
                        bool lineH = ay < thick && ax > 0.014f && ax < R - 0.012f;
                        bool lineV = ax < thick && ay > 0.014f && ay < R - 0.012f;
                        float stepX = Mathf.Round(ax / 0.06f), stepY = Mathf.Round(ay / 0.06f);
                        bool dotH = ay < 0.006f && stepX >= 1f && Mathf.Abs(ax - stepX * 0.06f) < 0.0045f && ax < R - 0.02f;
                        bool dotV = ax < 0.006f && stepY >= 1f && Mathf.Abs(ay - stepY * 0.06f) < 0.0045f && ay < R - 0.02f;
                        if (lineH || lineV || dotH || dotV) a = Mathf.Max(a, 0.92f);
                        if (d < 0.0035f) { a = 1f; r = 1f; g = 0.12f; b = 0.1f; }          // red centre dot
                    }
                    px[y * w + x] = new Color(r, g, b, a);
                }
            }
            _scopeTex.SetPixels32(px);
            _scopeTex.Apply(false);
            _scopeImage.texture = _scopeTex;
        }

        // ---------------------------------------------------------------------
        // Pose: runs after SwordRig, so the pistol arm wins
        // ---------------------------------------------------------------------

        void LateUpdate()
        {
            bool visible = _weight > 0.01f;
            if (_gun != null && _gun.gameObject.activeSelf != visible) _gun.gameObject.SetActive(visible);
            if (!visible || _hand == null || _upperArm == null || _lowerArm == null) return;

            Vector3 aim = AimDirection();

            // face where you shoot: when scoped, standing still, or for a moment after each shot
            Vector3 flat = Vector3.ProjectOnPlane(aim, Vector3.up);
            float speed = _cc != null ? new Vector2(_cc.velocity.x, _cc.velocity.z).magnitude : 0f;
            if (flat.sqrMagnitude > 0.01f && !(_hp != null && _hp.IsDead) && (_scope > 0.3f || Time.time - _lastShot < 0.7f || speed < 0.4f))
            {
                var want = Quaternion.LookRotation(flat.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, want, 1f - Mathf.Exp(-18f * Time.deltaTime));
            }

            // the arm follows the camera only within a front cone; running toward the camera it simply points ahead
            // (aiming "through" the body was what made the arm and pistol vanish)
            Vector3 bodyFlat = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            bool facing = flat.sqrMagnitude < 1e-4f || Vector3.Angle(bodyFlat, flat) < 55f;
            Vector3 wantArm = facing ? aim : (bodyFlat + Vector3.up * aim.y).normalized;
            _armDir = _armDir.sqrMagnitude < 0.01f ? wantArm : Vector3.Slerp(_armDir, wantArm, 1f - Mathf.Exp(-16f * Time.deltaTime));

            // a reload lowers the gun; a shot kicks it up
            float pitchOffset = (_reloading ? 38f : 0f) - 7f * _recoil;
            Vector3 dir = Quaternion.AngleAxis(pitchOffset, transform.right) * _armDir;
            Vector3 shoulder = _upperArm.position;
            float reach = (_lowerArm.position - shoulder).magnitude + (_hand.position - _lowerArm.position).magnitude;
            Vector3 target = shoulder + (dir - transform.right * 0.18f).normalized * reach * 0.94f;

            SolveArm(target, _weight);
            AimHand(dir, _weight);
            PlaceGun();
        }

        void PlaceGun()
        {
            Vector3 fwd = _hand.TransformDirection(barrelAxisLocal).normalized;
            Vector3 edge = _hand.TransformDirection(edgeAxisLocal).normalized;
            Vector3 up = Vector3.Cross(fwd, edge);
            if (up.sqrMagnitude < 1e-4f) up = transform.up;
            _gun.SetPositionAndRotation(_hand.TransformPoint(gripOffset), Quaternion.LookRotation(fwd, up));
        }

        void AimHand(Vector3 barrelDir, float weight)
        {
            Quaternion start = _hand.rotation;
            Vector3 current = _hand.TransformDirection(barrelAxisLocal);
            Quaternion aimed = Quaternion.FromToRotation(current, barrelDir) * _hand.rotation;
            _hand.rotation = Quaternion.Slerp(start, aimed, weight);
        }

        /// <summary>Analytic two-bone IK (shoulder, elbow, wrist) with an elbow pole.</summary>
        void SolveArm(Vector3 target, float weight)
        {
            if (weight <= 0f) return;
            Quaternion upperStart = _upperArm.rotation, lowerStart = _lowerArm.rotation;
            Vector3 a = _upperArm.position, b = _lowerArm.position, c = _hand.position;
            float lab = (b - a).magnitude, lcb = (c - b).magnitude;
            float lat = Mathf.Clamp((target - a).magnitude, 0.05f, lab + lcb - 0.002f);

            float acAb0 = Ang(c - a, b - a);
            float baBc0 = Ang(a - b, c - b);
            float acAb1 = Mathf.Acos(Mathf.Clamp((lcb * lcb - lab * lab - lat * lat) / (-2f * lab * lat), -1f, 1f));
            float baBc1 = Mathf.Acos(Mathf.Clamp((lat * lat - lab * lab - lcb * lcb) / (-2f * lab * lcb), -1f, 1f));

            Vector3 pole = transform.TransformDirection(new Vector3(1f, -0.6f, -0.4f));
            Vector3 axis0 = Vector3.Cross(c - a, b - a);
            if (axis0.sqrMagnitude < 1e-6f) axis0 = Vector3.Cross(target - a, pole);
            axis0.Normalize();

            _lowerArm.rotation = Quaternion.AngleAxis((baBc1 - baBc0) * Mathf.Rad2Deg, axis0) * _lowerArm.rotation;
            _upperArm.rotation = Quaternion.AngleAxis((acAb1 - acAb0) * Mathf.Rad2Deg, axis0) * _upperArm.rotation;

            c = _hand.position;
            _upperArm.rotation = Quaternion.FromToRotation(c - a, target - a) * _upperArm.rotation;

            Vector3 axis = (target - a).normalized;
            Vector3 elbowDir = Vector3.ProjectOnPlane(_lowerArm.position - a, axis);
            Vector3 poleDir = Vector3.ProjectOnPlane(pole, axis);
            if (elbowDir.sqrMagnitude > 1e-6f && poleDir.sqrMagnitude > 1e-6f)
                _upperArm.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(elbowDir, poleDir, axis), axis) * _upperArm.rotation;

            if (weight < 1f)
            {
                _upperArm.rotation = Quaternion.Slerp(upperStart, _upperArm.rotation, weight);
                _lowerArm.rotation = Quaternion.Slerp(lowerStart, _lowerArm.rotation, weight);
            }
        }

        static float Ang(Vector3 u, Vector3 v) => Mathf.Acos(Mathf.Clamp(Vector3.Dot(u.normalized, v.normalized), -1f, 1f));

        // ---------------------------------------------------------------------
        // Model + effects
        // ---------------------------------------------------------------------

        void BuildGun()
        {
            _gun = new GameObject(definition != null && !string.IsNullOrEmpty(definition.displayName)
                ? definition.displayName.Replace(" ", "")
                : "AshenPistol").transform;
            _gun.SetParent(transform, false);
            GunBodyStyle style = definition != null ? definition.bodyStyle : GunBodyStyle.Pistol;
            // long guns were drawn at pistol scale and looked huge in the hand: scale them down per type
            float styleScale = style == GunBodyStyle.Sniper || style == GunBodyStyle.HeavySniper ? 0.72f
                             : style == GunBodyStyle.Lmg || style == GunBodyStyle.ScopedRifle ? 0.8f
                             : style == GunBodyStyle.AssaultRifle || style == GunBodyStyle.Shotgun || style == GunBodyStyle.AutoShotgun ? 0.85f
                             : style == GunBodyStyle.Smg ? 0.92f : 1f;
            _gun.localScale = Vector3.one * gunScale * styleScale;
            // a scope tube is drawn only on guns that really have an optic (pistols and shotguns never do)
            bool hasScope = definition != null && definition.hasScope &&
                            (definition.sniperScope || style == GunBodyStyle.ScopedRifle || style == GunBodyStyle.AssaultRifle || style == GunBodyStyle.Sniper || style == GunBodyStyle.HeavySniper);
            float extension = style == GunBodyStyle.Revolver ? 0.015f :
                              style == GunBodyStyle.MachinePistol ? 0.07f :
                              style == GunBodyStyle.Smg ? 0.10f :
                              style == GunBodyStyle.Shotgun ? 0.18f :
                              style == GunBodyStyle.AutoShotgun ? 0.2f :
                              style == GunBodyStyle.ScopedRifle ? 0.22f :
                              style == GunBodyStyle.AssaultRifle ? 0.26f :
                              style == GunBodyStyle.Lmg ? 0.30f :
                              style == GunBodyStyle.Sniper ? 0.35f :
                              style == GunBodyStyle.HeavySniper ? 0.45f : 0f;
            Color metalColor = definition != null ? definition.metalColor : new Color(0.20f, 0.21f, 0.25f);
            Color primaryColor = definition != null ? definition.primaryColor : new Color(0.62f, 0.64f, 0.70f);
            Color gripColor = definition != null ? definition.gripColor : new Color(0.28f, 0.16f, 0.09f);
            Color accentColor = definition != null ? definition.accentColor : new Color(1f, 0.42f, 0.12f);
            var iron = Lit(metalColor, 0.85f, 0.6f);
            var ash = Lit(primaryColor, 0.7f, 0.5f);
            var wood = Lit(gripColor, 0f, 0.35f);
            var ember = Glow(accentColor, 2.2f);
            var glass = Glow(Color.Lerp(accentColor, new Color(0.45f, 0.75f, 1f), 0.55f), 1.6f);

            // body
            Part(PrimitiveType.Cube, "Slide", new Vector3(0f, 0.047f, 0.13f + extension * 0.25f), new Vector3(0.040f, 0.052f, 0.27f + extension * 0.5f), iron);
            Part(PrimitiveType.Cube, "EmberStrip", new Vector3(0f, 0.047f, 0.13f + extension * 0.25f), new Vector3(0.0425f, 0.010f, 0.20f + extension * 0.35f), ember);
            Part(PrimitiveType.Cube, "Frame", new Vector3(0f, 0.012f, 0.10f + extension * 0.2f), new Vector3(0.036f, 0.030f, 0.22f + extension * 0.4f), ash);
            Part(PrimitiveType.Cylinder, "Barrel", new Vector3(0f, 0.047f, 0.285f + extension * 0.5f), new Vector3(0.024f, 0.03f + extension, 0.024f), ash, Quaternion.Euler(90f, 0f, 0f));
            Part(PrimitiveType.Cube, "FrontSight", new Vector3(0f, 0.080f, 0.255f + extension), new Vector3(0.008f, 0.018f, 0.012f), ash);
            Part(PrimitiveType.Cube, "Hammer", new Vector3(0f, 0.080f, -0.01f), new Vector3(0.012f, 0.03f, 0.02f), ash);
            Part(PrimitiveType.Cube, "Grip", new Vector3(0f, -0.050f, 0.0f), new Vector3(0.040f, 0.115f, 0.055f), wood, Quaternion.Euler(-14f, 0f, 0f));
            Part(PrimitiveType.Cube, "GuardBottom", new Vector3(0f, -0.016f, 0.065f), new Vector3(0.012f, 0.008f, 0.07f), ash);
            Part(PrimitiveType.Cube, "GuardFront", new Vector3(0f, 0.0f, 0.10f), new Vector3(0.012f, 0.032f, 0.008f), ash);
            Part(PrimitiveType.Cube, "Trigger", new Vector3(0f, -0.002f, 0.062f), new Vector3(0.008f, 0.024f, 0.008f), iron, Quaternion.Euler(-15f, 0f, 0f));

            if (style == GunBodyStyle.Revolver)
            {
                Part(PrimitiveType.Cylinder, "Cylinder", new Vector3(0f, 0.028f, 0.035f), new Vector3(0.07f, 0.06f, 0.07f), iron, Quaternion.Euler(90f, 0f, 0f));
                Part(PrimitiveType.Cube, "CylinderPin", new Vector3(0f, 0.065f, 0.035f), new Vector3(0.074f, 0.01f, 0.074f), ash);
            }
            else if (style == GunBodyStyle.MachinePistol)
            {
                Part(PrimitiveType.Cube, "ExtendedMagazine", new Vector3(0f, -0.115f, 0.09f), new Vector3(0.035f, 0.16f, 0.06f), iron);
                Part(PrimitiveType.Cube, "ForwardGrip", new Vector3(0f, -0.055f, 0.20f), new Vector3(0.03f, 0.08f, 0.035f), wood);
            }
            else if (style == GunBodyStyle.Shotgun)
            {
                Part(PrimitiveType.Cylinder, "Pump", new Vector3(0f, -0.012f, 0.22f), new Vector3(0.045f, 0.12f, 0.045f), wood, Quaternion.Euler(90f, 0f, 0f));
                Part(PrimitiveType.Cube, "Stock", new Vector3(0f, -0.005f, -0.14f), new Vector3(0.05f, 0.07f, 0.2f), wood);
            }
            else if (style == GunBodyStyle.ScopedRifle || style == GunBodyStyle.Sniper || style == GunBodyStyle.HeavySniper)
            {
                Part(PrimitiveType.Cube, "Stock", new Vector3(0f, -0.006f, -0.16f), new Vector3(0.05f, 0.07f, 0.25f + extension * 0.2f), wood);
                if (style == GunBodyStyle.HeavySniper)
                {
                    Part(PrimitiveType.Cube, "MuzzleBrake", new Vector3(0f, 0.047f, 0.33f + extension), new Vector3(0.05f, 0.05f, 0.07f), iron);
                    Part(PrimitiveType.Cube, "Bipod", new Vector3(0f, -0.04f, 0.38f), new Vector3(0.09f, 0.012f, 0.012f), iron);
                }
            }
            else if (style == GunBodyStyle.AssaultRifle)
            {
                Part(PrimitiveType.Cube, "Stock", new Vector3(0f, -0.004f, -0.17f), new Vector3(0.045f, 0.075f, 0.22f), wood);
                Part(PrimitiveType.Cube, "CurvedMagazine", new Vector3(0f, -0.085f, 0.10f), new Vector3(0.034f, 0.14f, 0.055f), iron, Quaternion.Euler(14f, 0f, 0f));
                Part(PrimitiveType.Cube, "Handguard", new Vector3(0f, 0.03f, 0.27f + extension * 0.4f), new Vector3(0.05f, 0.05f, 0.2f), wood);
                Part(PrimitiveType.Cube, "CarryHandle", new Vector3(0f, 0.095f, 0.08f), new Vector3(0.012f, 0.03f, 0.1f), iron);
            }
            else if (style == GunBodyStyle.Smg)
            {
                Part(PrimitiveType.Cube, "StraightMagazine", new Vector3(0f, -0.10f, 0.085f), new Vector3(0.028f, 0.15f, 0.045f), iron);
                Part(PrimitiveType.Cube, "FoldStock", new Vector3(0f, 0.02f, -0.12f), new Vector3(0.012f, 0.012f, 0.15f), iron);
                Part(PrimitiveType.Cube, "Suppressor", new Vector3(0f, 0.047f, 0.38f + extension), new Vector3(0.038f, 0.038f, 0.13f), iron);
            }
            else if (style == GunBodyStyle.Lmg)
            {
                Part(PrimitiveType.Cube, "Stock", new Vector3(0f, -0.004f, -0.17f), new Vector3(0.05f, 0.08f, 0.22f), wood);
                Part(PrimitiveType.Cube, "AmmoBox", new Vector3(0f, -0.085f, 0.07f), new Vector3(0.06f, 0.09f, 0.11f), iron);
                Part(PrimitiveType.Cube, "Bipod", new Vector3(0f, -0.03f, 0.40f), new Vector3(0.10f, 0.012f, 0.012f), iron);
                Part(PrimitiveType.Cube, "HeatShield", new Vector3(0f, 0.07f, 0.30f + extension * 0.4f), new Vector3(0.05f, 0.012f, 0.22f), ash);
            }
            else if (style == GunBodyStyle.AutoShotgun)
            {
                Part(PrimitiveType.Cylinder, "TubeMag", new Vector3(0f, -0.012f, 0.22f), new Vector3(0.03f, 0.13f, 0.03f), iron, Quaternion.Euler(90f, 0f, 0f));
                Part(PrimitiveType.Cube, "Stock", new Vector3(0f, -0.005f, -0.14f), new Vector3(0.05f, 0.07f, 0.2f), wood);
                Part(PrimitiveType.Cube, "DrumMag", new Vector3(0f, -0.075f, 0.09f), new Vector3(0.05f, 0.09f, 0.09f), iron);
            }
            else if (style == GunBodyStyle.Knife)
            {
                Part(PrimitiveType.Cube, "KnifeBlade", new Vector3(0f, 0.045f, 0.19f), new Vector3(0.018f, 0.028f, 0.34f), ash);
                Part(PrimitiveType.Cube, "KnifeGuard", new Vector3(0f, 0.035f, 0.01f), new Vector3(0.095f, 0.018f, 0.035f), iron);
            }

            if (hasScope)
            {
                Part(PrimitiveType.Cube, "MountA", new Vector3(0f, 0.087f, 0.09f + extension * 0.2f), new Vector3(0.012f, 0.026f, 0.016f), iron);
                Part(PrimitiveType.Cube, "MountB", new Vector3(0f, 0.087f, 0.17f + extension * 0.4f), new Vector3(0.012f, 0.026f, 0.016f), iron);
                Part(PrimitiveType.Cylinder, "ScopeTube", new Vector3(0f, 0.112f, 0.13f + extension * 0.3f), new Vector3(0.030f, 0.085f + extension * 0.12f, 0.030f), iron, Quaternion.Euler(90f, 0f, 0f));
                Part(PrimitiveType.Cylinder, "ScopeFront", new Vector3(0f, 0.112f, 0.205f + extension * 0.5f), new Vector3(0.044f, 0.016f, 0.044f), iron, Quaternion.Euler(90f, 0f, 0f));
                Part(PrimitiveType.Cylinder, "ScopeRear", new Vector3(0f, 0.112f, 0.055f), new Vector3(0.036f, 0.014f, 0.036f), iron, Quaternion.Euler(90f, 0f, 0f));
                Part(PrimitiveType.Cylinder, "ScopeLens", new Vector3(0f, 0.112f, 0.222f + extension), new Vector3(0.038f, 0.002f, 0.038f), glass, Quaternion.Euler(90f, 0f, 0f));
            }

            _muzzle = new GameObject("Muzzle").transform;
            _muzzle.SetParent(_gun, false);
            _muzzle.localPosition = new Vector3(0f, 0.047f, 0.33f + extension);

            var lightObject = new GameObject("MuzzleFlash");
            lightObject.transform.SetParent(transform, false);
            _flash = lightObject.AddComponent<Light>();
            _flash.type = LightType.Point;
            _flash.color = accentColor;
            _flash.intensity = 6f;
            _flash.range = 7f;
            _flash.shadows = LightShadows.None;
            _flash.enabled = false;

            // a short bright blob at the muzzle so each shot is seen, not only heard
            _burst = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _burst.name = "MuzzleBurst";
            _burst.transform.SetParent(transform, false);
            Destroy(_burst.GetComponent<Collider>());
            _burst.transform.localScale = Vector3.one * 0.16f;
            _burst.GetComponent<Renderer>().sharedMaterial = Glow(accentColor, 5f);
            _burst.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            _burst.SetActive(false);

            var tracerObject = new GameObject("Tracer");
            tracerObject.transform.SetParent(transform, false);
            _tracer = tracerObject.AddComponent<LineRenderer>();
            _tracer.positionCount = 2;
            _tracer.useWorldSpace = true;
            _tracer.startWidth = 0.05f;
            _tracer.endWidth = 0.02f;
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var mat = new Material(shader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", accentColor);
            mat.color = accentColor;
            _tracer.sharedMaterial = mat;
            _tracer.shadowCastingMode = ShadowCastingMode.Off;
            _tracer.enabled = false;

            _audio = _gun.gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0f;
            _audio.priority = 40;

            _gun.gameObject.SetActive(false);
        }

        void Part(PrimitiveType type, string partName, Vector3 pos, Vector3 scale, Material mat, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = partName;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(_gun, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        Material Lit(Color c, float metallic, float smoothness)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            _gunMaterials.Add(m);
            return m;
        }

        Material Glow(Color c, float intensity)
        {
            var m = Lit(c * 0.35f, 0f, 0.3f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * intensity);
            return m;
        }

        // ---------------------------------------------------------------------
        // Procedural audio. A real shot is a sharp crack (bright, ~10 ms), a mid "body" pop,
        // a low thump that drops in pitch, then a room slap-back echo.
        // ---------------------------------------------------------------------

        /// <summary>
        /// A recorded shot from Resources/GunSounds/&lt;variant&gt; (wav/ogg, e.g. pistol, rifle, shotgun, sniper, machine, burst, revolver)
        /// if the team has added one; otherwise a synthesized shot with its own character per weapon type.
        /// </summary>
        public static AudioClip MakeShot(string variant)
        {
            var real = Resources.Load<AudioClip>("GunSounds/" + variant);
            if (real != null) return real;

            // per-type character: crack (bright snap), body (mid punch), boom (low thump), tail (room / outdoor echo)
            float crackK = 1.4f, bodyK = 3f, bodyDecay = 34f, boomK = 1f, boomHz = 55f, boomDecay = 9f, tail = 1.2f, tailDecay = 5f, len = 0.9f, mech = 0.25f;
            switch (variant)
            {
                case "pistol":   crackK = 1.6f; bodyK = 3.0f; bodyDecay = 40f; boomK = 0.8f; boomHz = 70f; tail = 1.0f; len = 0.7f; mech = 0.35f; break;
                case "revolver": crackK = 1.5f; bodyK = 3.6f; bodyDecay = 28f; boomK = 1.3f; boomHz = 52f; tail = 1.5f; len = 1.0f; mech = 0.2f; break;
                case "machine":  crackK = 1.3f; bodyK = 2.2f; bodyDecay = 55f; boomK = 0.7f; boomHz = 75f; tail = 0.6f; tailDecay = 9f; len = 0.45f; mech = 0.5f; break;
                case "burst":    crackK = 1.5f; bodyK = 2.5f; bodyDecay = 48f; boomK = 0.8f; boomHz = 65f; tail = 0.8f; tailDecay = 7f; len = 0.55f; mech = 0.45f; break;
                case "rifle":    crackK = 2.0f; bodyK = 3.0f; bodyDecay = 36f; boomK = 1.1f; boomHz = 58f; tail = 1.4f; len = 1.0f; mech = 0.3f; break;
                case "shotgun":  crackK = 1.0f; bodyK = 4.6f; bodyDecay = 22f; boomK = 1.7f; boomHz = 46f; boomDecay = 7f; tail = 1.8f; len = 1.2f; mech = 0.15f; break;
                case "sniper":   crackK = 2.6f; bodyK = 4.2f; bodyDecay = 26f; boomK = 1.6f; boomHz = 44f; boomDecay = 6f; tail = 2.2f; tailDecay = 3.2f; len = 1.7f; mech = 0.1f; break;
                case "knife":    crackK = 0.6f; bodyK = 0.8f; bodyDecay = 60f; boomK = 0f; tail = 0.2f; len = 0.25f; mech = 0f; break;
            }
            const int rate = 44100;
            int count = (int)(rate * len);
            var dry = new float[count];
            uint seed = (uint)(variant ?? "x").GetHashCode() ^ 0x9E3779B9u;
            float lpA = 0f, lpB = 0f, lpRoom = 0f, lpRoom2 = 0f, phase = 0f, phase2 = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)rate;
                seed = 1664525u * seed + 1013904223u;
                float noise = ((seed >> 8) / 8388607.5f) - 1f;
                lpA += (noise - lpA) * 0.18f;
                lpB += (lpA - lpB) * 0.035f;
                float attack = Mathf.Clamp01(t / 0.0008f);                           // no click at sample 0
                float crack = (noise - lpA) * Mathf.Exp(-t * 220f) * crackK * attack;
                float body = (lpA - lpB) * Mathf.Exp(-t * bodyDecay) * bodyK * attack;
                float f = boomHz + 140f * Mathf.Exp(-t * 26f);                        // pitch drop = weight
                phase += 2f * Mathf.PI * f / rate;
                phase2 += 2f * Mathf.PI * f * 1.52f / rate;
                float boom = (Mathf.Sin(phase) + 0.35f * Mathf.Sin(phase2)) * Mathf.Exp(-t * boomDecay) * boomK * attack;
                lpRoom += (noise - lpRoom) * 0.03f;
                lpRoom2 += (lpRoom - lpRoom2) * 0.2f;
                float room = lpRoom2 * Mathf.Exp(-t * tailDecay) * tail * Mathf.Clamp01(t / 0.01f);
                float clack = 0f;                                                     // the action cycling, a few ms after the shot
                if (mech > 0f && t > 0.045f) clack = (noise - lpA) * Mathf.Exp(-(t - 0.045f) * 300f) * mech;
                dry[i] = crack + body + boom + room + clack;
            }
            // two early reflections + a sparse late echo (outdoor slap-back)
            var wet = new float[count];
            int d1 = (int)(rate * 0.031f), d2 = (int)(rate * 0.077f), d3 = (int)(rate * (0.16f + tail * 0.05f));
            for (int i = 0; i < count; i++)
            {
                float s = dry[i];
                if (i >= d1) s += dry[i - d1] * 0.28f;
                if (i >= d2) s += dry[i - d2] * 0.15f;
                if (i >= d3) s += dry[i - d3] * 0.10f * Mathf.Min(1f, tail);
                wet[i] = (float)System.Math.Tanh(s * 1.8f);
            }
            float peak = 0.0001f;
            for (int i = 0; i < count; i++) peak = Mathf.Max(peak, Mathf.Abs(wet[i]));
            for (int i = 0; i < count; i++)
            {
                float fade = Mathf.Clamp01((count - i) / (rate * 0.08f));
                wet[i] = wet[i] / peak * 0.95f * fade;
            }
            var clip = AudioClip.Create("Shot_" + variant, count, 1, rate, false);
            clip.SetData(wet, 0);
            return clip;
        }

        /// <summary>Small mechanical ticks. The second tick is skipped when <paramref name="secondAt"/> is negative.</summary>
        static AudioClip MakeClicks(string clipName, float length, float firstAt, float secondAt)
        {
            const int rate = 22050;
            int count = Mathf.Max(64, (int)(rate * length));
            var data = new float[count];
            uint seed = 0x51ED270Bu;
            float lp = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)rate;
                seed = 1664525u * seed + 1013904223u;
                float noise = ((seed >> 8) / 8388607.5f) - 1f;
                lp += (noise - lp) * 0.4f;
                float hp = noise - lp;
                float s = 0f;
                if (t >= firstAt) s += hp * Mathf.Exp(-(t - firstAt) * 120f);
                if (secondAt >= 0f && t >= secondAt) s += hp * Mathf.Exp(-(t - secondAt) * 90f) * 1.2f;
                data[i] = Mathf.Clamp(s * 0.8f, -1f, 1f);
            }
            var clip = AudioClip.Create(clipName, count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ---------------------------------------------------------------------
        // Test hooks for the dev bridge
        // ---------------------------------------------------------------------

        public void DevGrantAndDraw()
        {
            if (_inv == null) return;
            if (!_inv.Owns("ashen_pistol")) _inv.FindPistol();
            if (!_inv.GunDrawn) { int s = _inv.HotbarSlotOf("ashen_pistol"); if (s >= 0) _inv.UseHotbar(s); }
        }

        public void DevFire() { if (Drawn) { _nextShot = 0f; TryFire(); } }
        public void DevScope() => _devScope = !_devScope;
    }
}
