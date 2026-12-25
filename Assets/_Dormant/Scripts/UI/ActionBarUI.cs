using System.Collections.Generic;
using Dormant.Core;
using Dormant.Items;
using Dormant.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Dormant.UI
{
    /// <summary>
    /// The bottom bar. One weapon slot on the left (1 / D-pad up swaps sword and pistol), then the Aspect
    /// abilities: Q (First Nightmare), E (Second Nightmare), R (Third Nightmare's transformation). An ability
    /// button only appears once the save has that ability. Each slot is a white line icon over a flat angled
    /// bar: teal = ready, white filling up = recharging, grey = not enough essence / stamina, red flash = denied.
    /// Plus one small item slot under the health bars (2 = use, 3 = next item).
    /// Added to the player by PlayerStats; replaces the old 4-slot HotbarUI outside Team Battle.
    /// </summary>
    public class ActionBarUI : MonoBehaviour
    {
        // ---- look ----
        static readonly Color Teal = new Color(0.16f, 0.93f, 0.78f, 1f);
        static readonly Color IdleWhite = new Color(0.95f, 0.97f, 1f, 1f);
        static readonly Color Dim = new Color(0.42f, 0.45f, 0.5f, 1f);
        static readonly Color DeniedRed = new Color(0.95f, 0.3f, 0.28f, 1f);
        const float SlotW = 104f, SlotGap = 16f, WeaponGap = 36f, BottomY = 18f;

        PlayerInventory _inv;
        AspectAbility _ability;
        PlayerGun _gun;
        Canvas _canvas;
        RectTransform _row;

        class SlotView
        {
            public RectTransform root;
            public Image icon, iconGlow, barFill, barFrame, diamond;
            public Text key, number, note;
            public float deniedUntil, usedAt = -10f;
        }

        SlotView _weapon;
        readonly SlotView[] _abilities = new SlotView[AspectAbility.SlotCount];
        readonly SlotView[] _artViews = new SlotView[ShadowArts.All.Length]; ShadowArts _arts;
        bool[] _shown = new bool[AspectAbility.SlotCount];

        // item slot (top left, under the soul shards)
        RectTransform _itemRoot;
        Image _itemIcon, _itemBar;
        Text _itemName, _itemCount;
        float _itemFlashUntil;
        bool _itemFlashOk;

        // =====================================================================

        void Start()
        {
            _inv = GetComponent<PlayerInventory>();
            _ability = GetComponent<AspectAbility>();
            if (_inv == null || PlayerInventory.IsDuelScene) { enabled = false; return; }

            HideOldHotbar();
            Build();

            _inv.Changed += RefreshItem;
            _inv.ItemUsed += OnItemUsed;
            _inv.WeaponSwapped += OnWeaponSwapped;
            if (_ability != null)
            {
                _ability.SlotsChanged += Layout;
                _ability.SlotDenied += OnDenied;
                _ability.SlotUsed += OnUsed;
            }
            _arts = GetComponent<ShadowArts>();
            if (_arts != null) { _arts.UnlockedChanged += Layout; _arts.Denied += ArtDenied; _arts.Used += ArtUsed; }
            GameplayManager.OverlayChanged += OnOverlay;
            Layout();
            RefreshItem();
        }

        void OnDestroy()
        {
            if (_inv != null)
            {
                _inv.Changed -= RefreshItem;
                _inv.ItemUsed -= OnItemUsed;
                _inv.WeaponSwapped -= OnWeaponSwapped;
            }
            if (_ability != null)
            {
                _ability.SlotsChanged -= Layout;
                _ability.SlotDenied -= OnDenied;
                _ability.SlotUsed -= OnUsed;
            }
            if (_arts != null) { _arts.UnlockedChanged -= Layout; _arts.Denied -= ArtDenied; _arts.Used -= ArtUsed; }
            GameplayManager.OverlayChanged -= OnOverlay;
            if (_canvas != null) Destroy(_canvas.gameObject);
        }

        void OnOverlay(bool open) { if (_canvas != null) _canvas.enabled = !open; }

        static void HideOldHotbar()
        {
            foreach (var hb in FindObjectsByType<HotbarUI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                foreach (var c in hb.GetComponentsInChildren<Canvas>(true)) c.gameObject.SetActive(false);
                hb.enabled = false;
            }
        }

        // =====================================================================
        // Build
        // =====================================================================

        void Build()
        {
            _canvas = UIFactory.CreateCanvas("ActionBarCanvas", 21);

            var rowGo = new GameObject("ActionBar", typeof(RectTransform));
            _row = (RectTransform)rowGo.transform;
            _row.SetParent(_canvas.transform, false);
            UIFactory.Place(_row, new Vector2(0.5f, 0f), new Vector2(0f, BottomY), new Vector2(10f, 120f));

            _weapon = MakeSlot("Weapon", "1");
            for (int i = 0; i < _abilities.Length; i++) _abilities[i] = MakeSlot("Ability_" + AspectAbility.SlotKeys[i], AspectAbility.SlotKeys[i]);
            for (int i = 0; i < _artViews.Length; i++)
            {
                _artViews[i] = MakeSlot("Art_" + ShadowArts.All[i].name, ShadowArts.All[i].key);
                _artViews[i].icon.sprite = _artViews[i].iconGlow.sprite = Icon(IconId.Blink + i);
            }

            BuildItemSlot();
        }

        SlotView MakeSlot(string name, string key)
        {
            var v = new SlotView();
            var go = new GameObject(name, typeof(RectTransform));
            v.root = (RectTransform)go.transform;
            v.root.SetParent(_row, false);
            v.root.anchorMin = v.root.anchorMax = new Vector2(0f, 0f);
            v.root.pivot = new Vector2(0.5f, 0f);
            v.root.sizeDelta = new Vector2(SlotW, 120f);

            // a soft dark glow behind the whole slot, so white icons stay readable on snow and bright armour
            var shade = UIFactory.Panel(v.root, "Shade", new Color(0f, 0f, 0f, 0.5f));
            shade.sprite = SoftBlobSprite;
            Pin(shade.rectTransform, 0f, -10f, SlotW + 44f, 134f);

            // key letter under everything
            v.key = UIFactory.DisplayLabel(v.root, key, 17, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.9f));
            AddOutline(v.key);
            Pin(v.key.rectTransform, 0f, 0f, SlotW, 18f);

            // baseline with a small diamond in the middle
            var line = UIFactory.Panel(v.root, "Baseline", new Color(1f, 1f, 1f, 0.35f));
            Pin(line.rectTransform, 0f, 23f, SlotW + 8f, 2f);
            v.diamond = UIFactory.Panel(v.root, "Diamond", IdleWhite);
            v.diamond.sprite = UIStyle.DiamondFill;
            Pin(v.diamond.rectTransform, 0f, 19f, 9f, 9f);

            // the angled bar: a filled body (fills left -> right while recharging) inside a thin frame
            v.barFill = UIFactory.Panel(v.root, "BarFill", IdleWhite);
            v.barFill.sprite = BarFillSprite;
            v.barFill.type = Image.Type.Filled;
            v.barFill.fillMethod = Image.FillMethod.Horizontal;
            v.barFill.fillOrigin = 0;
            Pin(v.barFill.rectTransform, 0f, 29f, SlotW, 11f);
            v.barFrame = UIFactory.Panel(v.root, "BarFrame", IdleWhite);
            v.barFrame.sprite = BarFrameSprite;
            Pin(v.barFrame.rectTransform, 0f, 29f, SlotW, 11f);

            // icon above the bar (with a soft lighter copy behind it so dark Aspect colours still read), countdown on top
            v.iconGlow = UIFactory.Panel(v.root, "IconGlow", new Color(1f, 1f, 1f, 0f));
            v.iconGlow.preserveAspect = true;
            Pin(v.iconGlow.rectTransform, 0f, 43f, 62f, 62f);
            v.icon = UIFactory.Panel(v.root, "Icon", IdleWhite);
            v.icon.preserveAspect = true;
            Pin(v.icon.rectTransform, 0f, 46f, 56f, 56f);
            v.number = UIFactory.DisplayLabel(v.root, "", 24, TextAnchor.MiddleCenter, IdleWhite);
            Pin(v.number.rectTransform, 0f, 56f, SlotW, 36f);
            AddOutline(v.number);

            // small note above the icon (ammo, Flaw warnings)
            v.note = UIFactory.Label(v.root, "", 15, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.95f));
            Pin(v.note.rectTransform, 0f, 104f, SlotW + 90f, 20f);
            AddOutline(v.note);
            foreach (var img in v.root.GetComponentsInChildren<Image>()) img.raycastTarget = false;
            return v;
        }

        static void AddOutline(Text t)
        {
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.85f);
            o.effectDistance = new Vector2(1.6f, -1.6f);
        }

        /// <summary>Bottom-centre anchoring inside a slot.</summary>
        static void Pin(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        void BuildItemSlot()
        {
            const float X = 56f, Y = -300f;
            var go = new GameObject("ItemSlot", typeof(RectTransform));
            _itemRoot = (RectTransform)go.transform;
            _itemRoot.SetParent(_canvas.transform, false);
            UIFactory.Place(_itemRoot, new Vector2(0f, 1f), new Vector2(X, Y), new Vector2(360f, 74f));

            var shade = UIFactory.Panel(_itemRoot, "Shade", new Color(0f, 0f, 0f, 0.45f));
            shade.sprite = SoftBlobSprite;
            shade.rectTransform.anchorMin = shade.rectTransform.anchorMax = new Vector2(0f, 1f);
            shade.rectTransform.pivot = new Vector2(0f, 1f);
            shade.rectTransform.anchoredPosition = new Vector2(-40f, 26f);
            shade.rectTransform.sizeDelta = new Vector2(400f, 130f);

            _itemIcon = UIFactory.Panel(_itemRoot, "Icon", IdleWhite);
            _itemIcon.preserveAspect = true;
            _itemIcon.rectTransform.anchorMin = _itemIcon.rectTransform.anchorMax = new Vector2(0f, 1f);
            _itemIcon.rectTransform.pivot = new Vector2(0f, 1f);
            _itemIcon.rectTransform.anchoredPosition = new Vector2(0f, 0f);
            _itemIcon.rectTransform.sizeDelta = new Vector2(52f, 52f);

            _itemBar = UIFactory.Panel(_itemRoot, "Bar", IdleWhite);
            _itemBar.sprite = BarFillSprite;
            _itemBar.rectTransform.anchorMin = _itemBar.rectTransform.anchorMax = new Vector2(0f, 1f);
            _itemBar.rectTransform.pivot = new Vector2(0f, 1f);
            _itemBar.rectTransform.anchoredPosition = new Vector2(-2f, -58f);
            _itemBar.rectTransform.sizeDelta = new Vector2(56f, 9f);

            _itemName = UIFactory.Label(_itemRoot, "", 23, TextAnchor.UpperLeft, IdleWhite);
            AddOutline(_itemName);
            _itemName.rectTransform.anchorMin = _itemName.rectTransform.anchorMax = new Vector2(0f, 1f);
            _itemName.rectTransform.pivot = new Vector2(0f, 1f);
            _itemName.rectTransform.anchoredPosition = new Vector2(68f, -2f);
            _itemName.rectTransform.sizeDelta = new Vector2(290f, 28f);

            _itemCount = UIFactory.Label(_itemRoot, "", 19, TextAnchor.UpperLeft, new Color(1f, 1f, 1f, 0.85f));
            AddOutline(_itemCount);
            _itemCount.rectTransform.anchorMin = _itemCount.rectTransform.anchorMax = new Vector2(0f, 1f);
            _itemCount.rectTransform.pivot = new Vector2(0f, 1f);
            _itemCount.rectTransform.anchoredPosition = new Vector2(68f, -32f);
            _itemCount.rectTransform.sizeDelta = new Vector2(290f, 24f);
            foreach (var img in _itemRoot.GetComponentsInChildren<Image>()) img.raycastTarget = false;
        }

        // =====================================================================
        // Layout: weapon on the left, then only the abilities the player has, centred as a group
        // =====================================================================

        void Layout()
        {
            if (_row == null) return;
            var visible = new List<SlotView> { _weapon };
            for (int i = 0; i < _abilities.Length; i++)
            {
                _shown[i] = _ability != null && _ability.HasSlot(i);
                _abilities[i].root.gameObject.SetActive(_shown[i]);
                if (_shown[i])
                {
                    visible.Add(_abilities[i]);
                    _abilities[i].icon.sprite = AbilityIcon(_ability.Slot(i).power);
                    _abilities[i].iconGlow.sprite = _abilities[i].icon.sprite;
                }
            }
            bool arts = _arts != null && _arts.Unlocked;
            foreach (var v in _artViews) { v.root.gameObject.SetActive(arts); if (arts) visible.Add(v); }
            int abilities = visible.Count - 1;
            float width = SlotW + (abilities > 0 ? WeaponGap + abilities * SlotW + (abilities - 1) * SlotGap : 0f);
            float x = -width * 0.5f + SlotW * 0.5f;
            for (int i = 0; i < visible.Count; i++)
            {
                visible[i].root.anchorMin = visible[i].root.anchorMax = new Vector2(0.5f, 0f);
                visible[i].root.anchoredPosition = new Vector2(x, 0f);
                x += SlotW + (i == 0 ? WeaponGap : SlotGap);
            }
        }

        // =====================================================================
        // Per frame
        // =====================================================================

        void Update()
        {
            if (_canvas == null || !_canvas.enabled) return;
            UpdateWeapon();
            for (int i = 0; i < _abilities.Length; i++) if (_shown[i]) UpdateAbility(i);
            if (_arts != null && _arts.Unlocked) for (int i = 0; i < _artViews.Length; i++) UpdateArt(i);
            UpdateItemFlash();
        }

        void UpdateWeapon()
        {
            var v = _weapon;
            bool gunOut = _inv.GunDrawn;
            v.icon.sprite = Icon(gunOut ? IconId.Pistol : IconId.Sword);
            bool hasSword = _inv.HasWeapon, hasGun = _inv.OwnedGun != null;
            v.icon.color = (gunOut || hasSword) ? IdleWhite : Dim;

            if (_gun == null) _gun = GetComponent<PlayerGun>();
            v.note.text = gunOut && _gun != null ? _gun.AmmoText : "";
            v.key.text = hasGun ? "1" : "";                                        // nothing to swap to yet

            // swap pulse: the bar flashes teal and settles back to white
            float k = Mathf.Clamp01((Time.time - v.usedAt) / 0.35f);
            Color bar = Color.Lerp(Teal, IdleWhite, k);
            SetBar(v, 1f, bar, 0.95f);
        }

        void ArtDenied(int i) => _artViews[i].deniedUntil = Time.time + 0.35f;
        void ArtUsed(int i) => _artViews[i].usedAt = Time.time;

        void UpdateArt(int i)
        {
            var v = _artViews[i]; float left = _arts.CooldownLeft(i), run = _arts.ActiveLeft(i); bool ready = left <= 0f, paid = _arts.CanAfford(i);
            Color tint = new Color(0.62f, 0.46f, 0.96f, 1f), bar = run > 0f || ready && paid ? Teal : ready ? Dim : IdleWhite;
            if (Time.time < v.deniedUntil) bar = DeniedRed;
            v.number.text = run > 0f ? Mathf.CeilToInt(run).ToString() : ready ? "" : Mathf.CeilToInt(left).ToString(); v.number.color = run > 0f ? Teal : IdleWhite;
            float a = run > 0f || ready && paid ? 1f : 0.35f;
            v.icon.color = new Color(tint.r, tint.g, tint.b, a); v.iconGlow.color = new Color(1f, 1f, 1f, 0.35f * a);
            SetBar(v, run > 0f ? run / _arts.ActiveTime(i) : 1f - left / ShadowArts.All[i].cooldown, bar, ready ? 1f : 0.55f);
        }

        void UpdateAbility(int i)
        {
            var v = _abilities[i];
            var a = _ability.Slot(i);
            if (a == null) return;

            bool active = _ability.IsActive(i);
            float cdFrac = _ability.CooldownFraction(i);
            bool ready = cdFrac <= 0f;
            bool affordable = _ability.CanAfford(i);

            Color bar; float fill; float alpha; string num = ""; Color numColor = IdleWhite;
            if (active)
            {
                float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 6f);
                bar = Teal * pulse; bar.a = 1f;
                fill = _ability.ActiveLeft / Mathf.Max(0.01f, _ability.ActiveDuration);         // the buff drains
                alpha = 1f;
                num = Mathf.CeilToInt(_ability.ActiveLeft).ToString();
                numColor = Teal;
            }
            else if (!ready)
            {
                bar = IdleWhite;
                fill = 1f - cdFrac;                                                           // recharges left -> right
                alpha = 0.35f;
                num = Mathf.CeilToInt(_ability.CooldownLeft(i)).ToString();
            }
            else if (!affordable)
            {
                bar = Dim; fill = 1f; alpha = 0.45f;
            }
            else
            {
                bar = Teal; fill = 1f; alpha = 1f;
            }

            if (Time.time < v.deniedUntil) { bar = DeniedRed; alpha = Mathf.Max(alpha, 0.8f); }
            float usedK = Mathf.Clamp01((Time.time - v.usedAt) / 0.3f);                       // a pop when it fires
            v.icon.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.18f, 1f, usedK);

            Color tint = IconTint(a);
            v.icon.color = new Color(tint.r, tint.g, tint.b, alpha);
            Color glow = Color.Lerp(tint, Color.white, 0.55f);
            v.iconGlow.color = new Color(glow.r, glow.g, glow.b, alpha * 0.55f);
            v.iconGlow.rectTransform.localScale = v.icon.rectTransform.localScale;
            v.number.text = num;
            v.number.color = numColor;
            SetBar(v, fill, bar, ready || active ? 1f : 0.55f);

            // Shade: show when the light is weakening you, and when the doubled hit is primed
            if (a.power == AspectPower.ShadowStep && _ability.InLight)
            {
                v.note.text = $"In light: -{_ability.LightPenaltyAmount} damage";
                v.note.color = DeniedRed;
            }
            else if (a.power == AspectPower.ShadowStep && _ability.Empowered)
            {
                v.note.text = "Next hit +45";
                v.note.color = a.color;
            }
            else v.note.text = "";
        }

        /// <summary>Each Aspect's icon colour: Shade a blackish purple, Glacier icy blue, Titan ember orange.</summary>
        static Color IconTint(AspectInfo a)
        {
            switch (a.power)
            {
                case AspectPower.ShadowStep: return new Color(0.42f, 0.24f, 0.70f, 1f);
                case AspectPower.FrostLance: return new Color(0.55f, 0.86f, 1f, 1f);
                case AspectPower.TitansMight: return new Color(1f, 0.58f, 0.22f, 1f);
                default: return a.color;
            }
        }

        static void SetBar(SlotView v, float fill, Color color, float frameAlpha)
        {
            v.barFill.fillAmount = Mathf.Clamp01(fill);
            v.barFill.color = color;
            v.barFrame.color = new Color(color.r, color.g, color.b, frameAlpha);
            v.diamond.color = color;
        }

        void OnDenied(int slot)
        {
            if (slot >= 0 && slot < _abilities.Length) _abilities[slot].deniedUntil = Time.time + 0.35f;
        }

        void OnUsed(int slot)
        {
            if (slot >= 0 && slot < _abilities.Length) _abilities[slot].usedAt = Time.time;
        }

        void OnWeaponSwapped() => _weapon.usedAt = Time.time;

        // =====================================================================
        // Item slot
        // =====================================================================

        void RefreshItem()
        {
            if (_itemRoot == null) return;
            string id = _inv.SelectedItem;
            _itemRoot.gameObject.SetActive(!string.IsNullOrEmpty(id));
            if (string.IsNullOrEmpty(id)) return;

            var db = ItemDatabase.Instance;
            var consumable = db != null ? db.GetConsumable(id) : null;
            var memory = db != null ? db.GetMemory(id) : null;
            _itemName.text = consumable != null ? consumable.displayName : memory != null ? memory.displayName : id;
            _itemIcon.sprite = Icon(consumable != null ? IconId.Flask : IconId.Lantern);

            int items = _inv.QuickItems().Count;
            string count = consumable != null ? $"x{_inv.CountOf(id)}" : (_inv.LanternOn ? "lit" : "");
            string keys = items > 1 ? "2 use   3 next" : "2 use";
            _itemCount.text = string.IsNullOrEmpty(count) ? keys : $"{count}     {keys}";
            UpdateItemFlash();
        }

        void OnItemUsed(string id, bool ok)
        {
            _itemFlashUntil = Time.time + 0.35f;
            _itemFlashOk = ok;
        }

        void UpdateItemFlash()
        {
            if (_itemBar == null || !_itemRoot.gameObject.activeSelf) return;
            bool lit = memoryLit();
            Color c = lit ? Teal : IdleWhite;
            if (Time.time < _itemFlashUntil) c = _itemFlashOk ? Teal : DeniedRed;
            _itemBar.color = c;
        }

        bool memoryLit()
        {
            string id = _inv.SelectedItem;
            var db = ItemDatabase.Instance;
            return db != null && db.GetMemory(id) != null && _inv.LanternOn;
        }

        // =====================================================================
        // Sprites: the angled bar and white line icons, drawn once in code
        // =====================================================================

        enum IconId { Sword, Pistol, ShadowStep, FrostLance, TitansMight, Unknown, Flask, Lantern, Blink, Vanish, Flight, Blades, Nightfall }

        static readonly Dictionary<IconId, Sprite> IconCache = new Dictionary<IconId, Sprite>();
        static Sprite _barFill, _barFrame;

        static Sprite AbilityIcon(AspectPower power)
        {
            switch (power)
            {
                case AspectPower.ShadowStep: return Icon(IconId.ShadowStep);
                case AspectPower.FrostLance: return Icon(IconId.FrostLance);
                case AspectPower.TitansMight: return Icon(IconId.TitansMight);
                default: return Icon(IconId.Unknown);
            }
        }

        static Sprite Icon(IconId id)
        {
            if (IconCache.TryGetValue(id, out var s) && s != null) return s;
            s = Raster(96, 96, p => IconDistance(id, p));
            IconCache[id] = s;
            return s;
        }

        /// <summary>Flat bar, top edge full width, ends cut at an angle (like a blade's edge).</summary>
        static Sprite _softBlob;

        /// <summary>A very soft dark ellipse (alpha fades smoothly to zero at the edge).</summary>
        static Sprite SoftBlobSprite
        {
            get
            {
                if (_softBlob != null) return _softBlob;
                const int S = 128;
                var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[S * S];
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float dx = (x + 0.5f) / S * 2f - 1f, dy = (y + 0.5f) / S * 2f - 1f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp01(1f - r);
                        a = a * a * (3f - 2f * a);                                   // smooth falloff
                        px[y * S + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                    }
                tex.SetPixels32(px);
                tex.Apply();
                _softBlob = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
                return _softBlob;
            }
        }

        static Sprite BarFillSprite => _barFill != null ? _barFill : (_barFill = BarSprite(false));
        static Sprite BarFrameSprite => _barFrame != null ? _barFrame : (_barFrame = BarSprite(true));

        static Sprite BarSprite(bool frame)
        {
            const int W = 300, H = 32;
            const float slant = 18f, inset = 3f;
            System.Func<Vector2, float> outer = p => Trapezoid(p, W, H, slant);
            if (!frame) return Raster(W, H, p => Trapezoid(p, W, H, slant) + inset);               // body sits inside the frame
            return Raster(W, H, p => Mathf.Abs(outer(p)) - 1.2f);
        }

        /// <summary>Signed distance (pixels) to a trapezoid: top edge = full width, bottom edge inset by `slant` each side.</summary>
        static float Trapezoid(Vector2 p, float w, float h, float slant)
        {
            float top = p.y - (h - 1f);
            float bottom = 1f - p.y;
            // left edge: from (0, h) down to (slant, 0); right edge mirrored
            Vector2 n = new Vector2(-h, -slant).normalized;                                         // outward normal of the left edge
            float left = Vector2.Dot(p - new Vector2(1f, h), n);
            Vector2 nr = new Vector2(h, -slant).normalized;
            float right = Vector2.Dot(p - new Vector2(w - 1f, h), nr);
            return Mathf.Max(Mathf.Max(top, bottom), Mathf.Max(left, right));
        }

        static Sprite Raster(int w, int h, System.Func<Vector2, float> sdf)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float d = sdf(new Vector2(x + 0.5f, y + 0.5f));
                    float a = Mathf.Clamp01(0.5f - d);
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        // ---- line icons on a 96 x 96 grid; strokes are about 3.5 px wide ----

        const float Stroke = 1.9f;

        static float Line(Vector2 p, Vector2 a, Vector2 b) => Seg(p, a, b) - Stroke;
        static float Seg(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 pa = p - a, ba = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
            return (pa - ba * t).magnitude;
        }
        static float RingD(Vector2 p, Vector2 c, float r) => Mathf.Abs((p - c).magnitude - r) - Stroke;
        static float Disc(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;
        static float Box(Vector2 p, Vector2 c, Vector2 half)
        {
            var q = new Vector2(Mathf.Abs(p.x - c.x) - half.x, Mathf.Abs(p.y - c.y) - half.y);
            return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f);
        }
        static float Outline(float d) => Mathf.Abs(d) - Stroke;
        static Vector2 Rot(Vector2 p, Vector2 c, float deg)
        {
            float r = deg * Mathf.Deg2Rad, cs = Mathf.Cos(r), sn = Mathf.Sin(r);
            Vector2 d = p - c;
            return c + new Vector2(d.x * cs - d.y * sn, d.x * sn + d.y * cs);
        }
        static float Min(params float[] v) { float m = float.MaxValue; foreach (var x in v) m = Mathf.Min(m, x); return m; }

        static float IconDistance(IconId id, Vector2 p)
        {
            var c = new Vector2(48f, 48f);
            switch (id)
            {
                case IconId.Sword:
                {
                    // blade drawn as an outlined capsule pointing up-right, a cross guard, grip and a ring pommel
                    float blade = Outline(Seg(p, new Vector2(40f, 40f), new Vector2(76f, 76f)) - 4.5f);
                    float tip = Line(p, new Vector2(76f, 76f), new Vector2(82f, 82f));
                    float guard = Line(p, new Vector2(26f, 46f), new Vector2(46f, 26f));
                    float grip = Line(p, new Vector2(35f, 35f), new Vector2(22f, 22f));
                    float pommel = RingD(p, new Vector2(18f, 18f), 4.2f);
                    return Min(blade, tip, guard, grip, pommel);
                }
                case IconId.Pistol:
                {
                    float barrel = Box(p, new Vector2(52f, 58f), new Vector2(28f, 8f));
                    Vector2 q = Rot(p, new Vector2(34f, 40f), 14f);
                    float grip = Box(q, new Vector2(34f, 40f), new Vector2(8f, 15f));
                    float body = Outline(Mathf.Min(barrel, grip));
                    float guard = RingD(p, new Vector2(48f, 44f), 7f);
                    float guardCut = Box(p, new Vector2(48f, 53f), new Vector2(9f, 4f));                // open at the top
                    return Mathf.Min(body, Mathf.Max(guard, -guardCut));
                }
                case IconId.ShadowStep:
                {
                    // a shadow pool (flat ellipse) with two chevrons rising out of it
                    Vector2 e = new Vector2((p.x - 48f) / 30f, (p.y - 24f) / 9f);
                    float pool = Mathf.Abs((e.magnitude - 1f) * 9f) - Stroke;
                    float c1 = Mathf.Min(Line(p, new Vector2(32f, 42f), new Vector2(48f, 56f)), Line(p, new Vector2(48f, 56f), new Vector2(64f, 42f)));
                    float c2 = Mathf.Min(Line(p, new Vector2(32f, 58f), new Vector2(48f, 72f)), Line(p, new Vector2(48f, 72f), new Vector2(64f, 58f)));
                    float dot = Disc(p, new Vector2(48f, 24f), 3f);
                    return Min(pool, c1, c2, dot);
                }
                case IconId.FrostLance:
                {
                    // a long crystal diagonal (outlined diamond) and a small snowflake at its tail
                    Vector2 q = Rot(p, c, -45f);
                    float crystal = (Mathf.Abs(q.x - 52f) / 34f + Mathf.Abs(q.y - 48f) / 8f - 1f) * 7f;
                    float body = Outline(crystal);
                    float spine = Line(p, Rot(new Vector2(26f, 48f), c, 45f), Rot(new Vector2(78f, 48f), c, 45f));
                    Vector2 f = new Vector2(22f, 22f);
                    float flake = Min(Line(p, f + new Vector2(-8f, 0f), f + new Vector2(8f, 0f)),
                                      Line(p, f + new Vector2(-4f, -7f), f + new Vector2(4f, 7f)),
                                      Line(p, f + new Vector2(-4f, 7f), f + new Vector2(4f, -7f)));
                    return Min(body, spine * 1.6f + 1.2f, flake);
                }
                case IconId.TitansMight:
                {
                    // a ring with a rising arrow, and four short rays bursting outward
                    float ring = RingD(p, c, 26f);
                    float shaft = Line(p, new Vector2(48f, 32f), new Vector2(48f, 64f));
                    float head = Mathf.Min(Line(p, new Vector2(36f, 52f), new Vector2(48f, 64f)), Line(p, new Vector2(48f, 64f), new Vector2(60f, 52f)));
                    float rays = float.MaxValue;
                    for (int i = 0; i < 4; i++)
                    {
                        float ang = (45f + 90f * i) * Mathf.Deg2Rad;
                        var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                        rays = Mathf.Min(rays, Line(p, c + dir * 33f, c + dir * 42f));
                    }
                    return Min(ring, shaft, head, rays);
                }
                case IconId.Blink:
                {   // a ghost of where he was, an arrow, the point where he is
                    float a = RingD(p, new Vector2(24f, 48f), 11f), b = Disc(p, new Vector2(74f, 48f), 10f);
                    return Min(a, b, Line(p, new Vector2(40f, 48f), new Vector2(58f, 48f)), Line(p, new Vector2(50f, 57f), new Vector2(58f, 48f)), Line(p, new Vector2(50f, 39f), new Vector2(58f, 48f)));
                }
                case IconId.Vanish:
                {   // an eye, struck through
                    float eye = Mathf.Abs(Mathf.Max(Disc(p, new Vector2(48f, 28f), 36f), Disc(p, new Vector2(48f, 68f), 36f))) - Stroke;
                    return Min(eye, Disc(p, c, 7f), Line(p, new Vector2(24f, 22f), new Vector2(72f, 74f)));
                }
                case IconId.Flight:
                {   // two wings
                    float m = Mathf.Abs(p.x - 48f); var q = new Vector2(m, p.y);
                    return Min(Line(q, new Vector2(3f, 34f), new Vector2(18f, 62f)), Line(q, new Vector2(18f, 62f), new Vector2(40f, 72f)), Line(q, new Vector2(40f, 72f), new Vector2(31f, 52f)),
                               Line(q, new Vector2(31f, 52f), new Vector2(20f, 42f)), Line(q, new Vector2(20f, 42f), new Vector2(3f, 34f)));
                }
                case IconId.Blades:
                {   // three blades in a fan
                    float d = float.MaxValue;
                    for (int i = -1; i <= 1; i++) { var q = Rot(p, new Vector2(48f, 18f), i * 32f); d = Mathf.Min(d, Outline((Mathf.Abs(q.x - 48f) / 5.5f + Mathf.Abs(q.y - 54f) / 26f - 1f) * 5f)); }
                    return d;
                }
                case IconId.Nightfall:
                {   // spikes out of the ground
                    float d = Line(p, new Vector2(12f, 22f), new Vector2(84f, 22f)); float[] x = { 26f, 48f, 70f }, h = { 54f, 80f, 60f };
                    for (int i = 0; i < 3; i++) d = Min(d, Line(p, new Vector2(x[i] - 8f, 24f), new Vector2(x[i], h[i])), Line(p, new Vector2(x[i] + 8f, 24f), new Vector2(x[i], h[i])));
                    return d;
                }
                case IconId.Flask:
                {
                    float bulb = Disc(p, new Vector2(48f, 38f), 19f);
                    float neck = Box(p, new Vector2(48f, 64f), new Vector2(6.5f, 10f));
                    float body = Outline(Mathf.Min(bulb, neck));
                    float liquid = Mathf.Max(Disc(p, new Vector2(48f, 38f), 13f), p.y - 38f);              // half full
                    float cork = Line(p, new Vector2(41f, 76f), new Vector2(55f, 76f));
                    return Min(body, liquid, cork);
                }
                case IconId.Lantern:
                {
                    float cage = Outline(Box(p, new Vector2(48f, 42f), new Vector2(15f, 19f)) - 3f);
                    float handle = RingD(p, new Vector2(48f, 70f), 7f);
                    float cap = Line(p, new Vector2(36f, 63f), new Vector2(60f, 63f));
                    float flame = (Mathf.Abs(p.x - 48f) / 5f + Mathf.Abs(p.y - 42f) / 9f - 1f) * 4f;
                    return Min(cage, Mathf.Max(handle, 66f - p.y), cap, flame);
                }
                default:
                {
                    float diamond = (Mathf.Abs(p.x - 48f) + Mathf.Abs(p.y - 48f) - 26f) * 0.7f;
                    return Mathf.Min(Outline(diamond), Disc(p, c, 4f));
                }
            }
        }
    }
}
