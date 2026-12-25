using System.Collections.Generic;
using Dormant.Items;
using Dormant.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Dormant.UI
{
    /// <summary>
    /// The inventory (I / View): a short list of what you carry, nothing more.
    ///   Weapons — swords you own (Equip the one you want) and the pistol (swap to it in game with 1).
    ///   Items   — draughts and the lantern, with their count (Use).
    /// Click a row (or move with W/S, arrows, D-pad) and press Equip / Use (Enter / A).
    /// Old Memory Archive features (tabs, armor, charms, ranks, tiers, hotbar buttons) are gone.
    /// </summary>
    public sealed class InventoryUI : MonoBehaviour
    {
        // ---- look (blackish purple and black) ----
        static Color RowIdle => UIFactory.Night;
        static Color RowSelected => UIFactory.Dusk;
        static Color Violet => UIFactory.RuneColor;
        const float PanelW = 860f, PanelH = 720f, RowH = 64f, RowGap = 8f;

        enum Kind { Sword, Gun, Item }

        class Entry
        {
            public string id, name;
            public Kind kind;
            public int count;
            public bool equipped;
        }

        PlayerInventory _inventory;
        GameObject _root;
        RectTransform _list;
        Text _empty;
        Button _action;
        Text _actionLabel, _hint;
        readonly List<Entry> _entries = new List<Entry>();
        readonly List<Image> _rows = new List<Image>();
        readonly List<GameObject> _headers = new List<GameObject>();
        int _selected;

        public bool IsOpen => _root != null && _root.activeSelf;

        void Awake() => Build();

        void Start()
        {
            _inventory = FindAnyObjectByType<PlayerInventory>();
            if (_inventory != null) _inventory.Changed += OnInventoryChanged;
        }

        void OnDestroy()
        {
            if (_inventory != null) _inventory.Changed -= OnInventoryChanged;
        }

        void Update()
        {
            var kb = Keyboard.current;
            var gp = Gamepad.current;
            bool toggle = (kb != null && kb.iKey.wasPressedThisFrame) || (gp != null && gp.selectButton.wasPressedThisFrame);
            bool escape = (kb != null && kb.escapeKey.wasPressedThisFrame) || (gp != null && gp.buttonEast.wasPressedThisFrame && IsOpen);

            if (IsOpen && (toggle || escape)) { Close(); return; }
            if (!IsOpen && toggle)
            {
                var status = FindAnyObjectByType<StatusRunesUI>();
                if (status != null && status.IsOpen) status.Close();
                Open();
                return;
            }
            if (!IsOpen || _entries.Count == 0) return;

            bool up = (kb != null && (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame)) || (gp != null && gp.dpad.up.wasPressedThisFrame);
            bool down = (kb != null && (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame)) || (gp != null && gp.dpad.down.wasPressedThisFrame);
            bool act = (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) || (gp != null && gp.buttonSouth.wasPressedThisFrame);
            if (up) Select(_selected - 1);
            else if (down) Select(_selected + 1);
            else if (act) DoAction();
        }

        public void Open()
        {
            if (_inventory == null || GameplayManager.Instance == null) return;
            if (!GameplayManager.Instance.TryOpenOverlay(this)) return;
            _root.SetActive(true);
            Refresh();
        }

        public void Close()
        {
            _root.SetActive(false);
            GameplayManager.Instance?.CloseOverlay(this);
        }

        void OnInventoryChanged()
        {
            if (IsOpen) Refresh();
        }

        // =====================================================================
        // Build
        // =====================================================================

        void Build()
        {
            UIFactory.EnsureEventSystem();
            var canvas = UIFactory.CreateCanvas("InventoryCanvas", 40);
            canvas.transform.SetParent(transform, false);

            _root = new GameObject("Inventory", typeof(RectTransform));
            _root.transform.SetParent(canvas.transform, false);
            UIFactory.Stretch((RectTransform)_root.transform);

            // full-screen black, so the world does not bleed through
            var dim = UIFactory.Panel(_root.transform, "Backdrop", UIFactory.Void);   // fully opaque: HDR light bleeds through any transparency
            UIFactory.Stretch(dim.rectTransform);
            dim.raycastTarget = true;

            var panel = UIFactory.Framed(_root.transform, "Panel", UIFactory.PanelColor, UIStyle.GoldA(0.45f));
            UIFactory.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(PanelW, PanelH));

            var title = UIFactory.DisplayLabel(panel.transform, UIFactory.Spaced("INVENTORY", 8), 34, TextAnchor.MiddleCenter, Violet);
            UIFactory.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(PanelW - 80f, 48f));
            var div = UIFactory.Divider(panel.transform, 420f);
            UIFactory.Place(div, new Vector2(0.5f, 1f), new Vector2(0f, -78f), new Vector2(420f, 20f));

            var listGo = new GameObject("List", typeof(RectTransform));
            _list = (RectTransform)listGo.transform;
            _list.SetParent(panel.transform, false);
            _list.anchorMin = new Vector2(0f, 0f);
            _list.anchorMax = new Vector2(1f, 1f);
            _list.offsetMin = new Vector2(50f, 130f);
            _list.offsetMax = new Vector2(-50f, -112f);

            _empty = UIFactory.Label(_list, "You carry nothing.", 24, TextAnchor.MiddleCenter, UIFactory.MutedText);
            UIFactory.Stretch(_empty.rectTransform);

            _action = UIFactory.GameButton(panel.transform, "Use", DoAction, new Vector2(280f, 64f), 28);
            UIFactory.Place((RectTransform)_action.transform, new Vector2(0.5f, 0f), new Vector2(0f, 50f), new Vector2(280f, 64f));
            _actionLabel = _action.GetComponentInChildren<Text>();

            _hint = UIFactory.Label(_root.transform, "I / Esc  close      W S  choose      Enter  equip / use", 20, TextAnchor.MiddleCenter, UIFactory.MutedText);
            UIFactory.Place(_hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1200f, 30f));

            _root.SetActive(false);
        }

        // =====================================================================
        // Contents
        // =====================================================================

        void Refresh()
        {
            if (_inventory == null || _inventory.Data == null) return;
            string keep = _selected >= 0 && _selected < _entries.Count ? _entries[_selected].id : null;
            Collect();
            BuildRows();
            int idx = _entries.FindIndex(e => e.id == keep);
            Select(idx >= 0 ? idx : 0);
        }

        void Collect()
        {
            _entries.Clear();
            var db = ItemDatabase.Instance;
            var data = _inventory.Data;
            if (db == null) return;

            foreach (var id in data.memories)
            {
                var m = db.GetMemory(id);
                if (m == null) continue;
                if (m.type == MemoryType.Weapon)
                    _entries.Add(new Entry { id = id, name = m.displayName, kind = Kind.Sword, equipped = data.equippedWeapon == id });
                else if (m.type == MemoryType.Tool && m.toolEffect == ToolEffect.Gun)
                    _entries.Add(new Entry { id = id, name = m.displayName, kind = Kind.Gun, equipped = _inventory.GunDrawn && _inventory.CurrentGunId == id });
            }
            foreach (var id in _inventory.QuickItems())
            {
                var c = db.GetConsumable(id);
                var m = db.GetMemory(id);
                _entries.Add(new Entry
                {
                    id = id,
                    name = c != null ? c.displayName : m != null ? m.displayName : id,
                    kind = Kind.Item,
                    count = c != null ? _inventory.CountOf(id) : 0,
                    equipped = m != null && _inventory.LanternOn,
                });
            }
        }

        void BuildRows()
        {
            foreach (var r in _rows) if (r != null) Destroy(r.gameObject);
            foreach (var h in _headers) if (h != null) Destroy(h);
            _rows.Clear();
            _headers.Clear();
            _empty.gameObject.SetActive(_entries.Count == 0);

            float y = 0f;
            Kind? section = null;
            for (int i = 0; i < _entries.Count; i++)
            {
                var e = _entries[i];
                bool weaponSection = e.kind != Kind.Item;
                Kind sectionKind = weaponSection ? Kind.Sword : Kind.Item;
                if (section != sectionKind)
                {
                    section = sectionKind;
                    var header = UIFactory.Label(_list, weaponSection ? "WEAPONS" : "ITEMS", 18, TextAnchor.LowerLeft, UIFactory.MutedText);
                    Top(header.rectTransform, y, 26f);
                    _headers.Add(header.gameObject);
                    y -= 32f;
                }

                var row = UIFactory.SharpFramed(_list, "Row_" + e.id, RowIdle, UIStyle.GoldA(0.18f));
                Top(row.rectTransform, y, RowH);
                int index = i;
                var button = row.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(() => { if (_selected == index) DoAction(); else Select(index); });

                var icon = UIFactory.IconImage(row.transform, UIStyle.IconOf(e.id), Color.Lerp(UIStyle.TintOf(e.id), Color.white, 0.25f), 42f);
                var irt = icon.rectTransform;
                irt.anchorMin = irt.anchorMax = new Vector2(0f, 0.5f);
                irt.pivot = new Vector2(0f, 0.5f);
                irt.anchoredPosition = new Vector2(16f, 0f);

                var name = UIFactory.Label(row.transform, e.name, 26, TextAnchor.MiddleLeft, UIFactory.TextColor);
                name.rectTransform.anchorMin = new Vector2(0f, 0f);
                name.rectTransform.anchorMax = new Vector2(1f, 1f);
                name.rectTransform.offsetMin = new Vector2(76f, 0f);
                name.rectTransform.offsetMax = new Vector2(-180f, 0f);

                var right = UIFactory.Label(row.transform, RightText(e), 22, TextAnchor.MiddleRight, e.equipped ? Violet : UIFactory.MutedText);
                right.rectTransform.anchorMin = new Vector2(0f, 0f);
                right.rectTransform.anchorMax = new Vector2(1f, 1f);
                right.rectTransform.offsetMin = new Vector2(0f, 0f);
                right.rectTransform.offsetMax = new Vector2(-20f, 0f);

                _rows.Add(row);
                y -= RowH + RowGap;
            }
        }

        static string RightText(Entry e)
        {
            switch (e.kind)
            {
                case Kind.Sword: return e.equipped ? "Equipped" : "";
                case Kind.Gun: return e.equipped ? "In hand" : "Swap with 1";
                default: return e.count > 0 ? "x" + e.count : (e.equipped ? "Lit" : "");
            }
        }

        static void Top(RectTransform rt, float y, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, y);
            rt.sizeDelta = new Vector2(0f, h);
        }

        // =====================================================================
        // Selection + the one action button
        // =====================================================================

        void Select(int index)
        {
            if (_entries.Count == 0) { _selected = -1; UpdateAction(); return; }
            _selected = Mathf.Clamp(index, 0, _entries.Count - 1);
            foreach (var r in _rows)
            {
                if (r == null) continue;
                bool on = r.name == "Row_" + _entries[_selected].id;
                r.color = on ? RowSelected : RowIdle;
                UIFactory.SetBorder(r, on ? UIStyle.GoldA(0.85f) : UIStyle.GoldA(0.18f));
            }
            UpdateAction();
        }

        void UpdateAction()
        {
            var e = _selected >= 0 && _selected < _entries.Count ? _entries[_selected] : null;
            string label = null;
            if (e != null)
            {
                if (e.kind == Kind.Sword && !e.equipped) label = "Equip";
                else if (e.kind == Kind.Item) label = e.count > 0 ? "Use" : (e.equipped ? "Put out" : "Light");
            }
            _action.gameObject.SetActive(label != null);
            if (label != null && _actionLabel != null) _actionLabel.text = label;
        }

        void DoAction()
        {
            var e = _selected >= 0 && _selected < _entries.Count ? _entries[_selected] : null;
            if (e == null) return;
            if (e.kind == Kind.Sword && !e.equipped) _inventory.Equip(e.id);
            else if (e.kind == Kind.Item) _inventory.UseItem(e.id);
            Refresh();
        }
    }
}
