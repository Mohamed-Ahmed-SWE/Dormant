using System.Collections;
using Dormant.Items;
using Dormant.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Dormant.UI
{
    /// <summary>
    /// 4 quick-use slots at the bottom centre of the screen (keys 1-4 / D-pad).
    /// Shows the item name, stack count, and whether a Tool Memory is active.
    /// </summary>
    public class HotbarUI : MonoBehaviour
    {
        Canvas _canvas;

        void OnEnable() => GameplayManager.OverlayChanged += OnOverlayChanged;
        void OnDisable() => GameplayManager.OverlayChanged -= OnOverlayChanged;
        // hide while the Memories screen or the runes are open
        void OnOverlayChanged(bool open) { if (_canvas != null) _canvas.enabled = !open; }

        PlayerInventory _inv;
        readonly Image[] _frames = new Image[PlayerInventory.HotbarSize];
        readonly Text[] _names = new Text[PlayerInventory.HotbarSize];
        readonly Text[] _counts = new Text[PlayerInventory.HotbarSize];
        readonly Image[] _icons = new Image[PlayerInventory.HotbarSize];

        static readonly Color Empty = new Color(0.05f, 0.06f, 0.09f, 0.72f);
        static readonly Color Filled = new Color(0.085f, 0.105f, 0.15f, 0.94f);
        static readonly Color Active = new Color(0.20f, 0.22f, 0.26f, 0.98f);
        static Color EmptyBorder => UIStyle.GoldA(0.22f);
        static Color FilledBorder => UIStyle.GoldA(0.6f);
        static Color ActiveBorder => new Color(1f, 0.88f, 0.55f, 1f);
        static readonly string[] Keys = { "1", "2", "3", "4" };

        void Awake() => Build();

        void Start()
        {
            _inv = FindAnyObjectByType<PlayerInventory>();
            if (_inv == null) return;
            _inv.Changed += Refresh;
            _inv.HotbarUsed += OnUsed;
            Refresh();
        }

        void OnDestroy()
        {
            if (_inv == null) return;
            _inv.Changed -= Refresh;
            _inv.HotbarUsed -= OnUsed;
        }

        void Build()
        {
            var canvas = UIFactory.CreateCanvas("HotbarCanvas", 21);
            _canvas = canvas;
            canvas.transform.SetParent(transform, false);

            var row = new GameObject("Hotbar", typeof(RectTransform));
            row.transform.SetParent(canvas.transform, false);
            UIFactory.Place(UIFactory.Rect(row), new Vector2(0.5f, 0f), new Vector2(0, 60), new Vector2(4 * 150 + 3 * 24, 120));
            var h = row.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 24; h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = h.childControlHeight = false;
            h.childForceExpandWidth = h.childForceExpandHeight = false;

            for (int i = 0; i < PlayerInventory.HotbarSize; i++)
            {
                var frame = UIFactory.Framed(row.transform, "Slot" + (i + 1), Empty, EmptyBorder);
                UIFactory.Rect(frame.gameObject).sizeDelta = new Vector2(150, 110);
                frame.raycastTarget = false;
                _frames[i] = frame;

                // emblem in the middle, name under it
                var icon = UIFactory.IconImage(frame.transform, IconKind.Rune, new Color(1f, 1f, 1f, 0.18f), 56);
                UIFactory.Place(UIFactory.Rect(icon.gameObject), new Vector2(0.5f, 1f), new Vector2(0, -8), new Vector2(56, 56));
                _icons[i] = icon;

                // long names shrink to fit and wrap onto two lines inside the slot instead of spilling out
                var name = UIFactory.Label(frame.transform, "", 18, TextAnchor.MiddleCenter, UIFactory.TextColor);
                name.horizontalOverflow = HorizontalWrapMode.Wrap;
                name.verticalOverflow = VerticalWrapMode.Truncate;
                name.resizeTextForBestFit = true;
                name.resizeTextMinSize = 11;
                name.resizeTextMaxSize = 18;
                name.lineSpacing = 0.9f;
                UIFactory.Stretch(UIFactory.Rect(name.gameObject)).offsetMin = new Vector2(8, 4);
                UIFactory.Rect(name.gameObject).offsetMax = new Vector2(-8, -68);
                _names[i] = name;

                // key badge (top-left): a small gold diamond with the number
                var badge = UIFactory.Panel(frame.transform, "KeyBadge", new Color(0.03f, 0.035f, 0.05f, 0.95f));
                badge.sprite = UIStyle.DiamondFill;
                badge.raycastTarget = false;
                UIFactory.Place(UIFactory.Rect(badge.gameObject), new Vector2(0f, 1f), new Vector2(5, -5), new Vector2(34, 34));
                var badgeRing = UIFactory.Panel(badge.transform, "Ring", UIStyle.GoldA(0.8f));
                badgeRing.sprite = UIStyle.DiamondRing;
                badgeRing.raycastTarget = false;
                UIFactory.Stretch(UIFactory.Rect(badgeRing.gameObject));
                var key = UIFactory.DisplayLabel(badge.transform, Keys[i], 18, TextAnchor.MiddleCenter, UIFactory.RuneColor);
                UIFactory.Stretch(UIFactory.Rect(key.gameObject));

                var count = UIFactory.DisplayLabel(frame.transform, "", 22, TextAnchor.UpperRight, UIFactory.TextColor);
                UIFactory.Stretch(UIFactory.Rect(count.gameObject)).offsetMax = new Vector2(-10, -8);
                UIFactory.Rect(count.gameObject).offsetMin = new Vector2(0, 0);
                _counts[i] = count;
            }
        }

        void Refresh()
        {
            if (_inv == null || _inv.Data == null) return;
            var db = ItemDatabase.Instance;
            for (int i = 0; i < PlayerInventory.HotbarSize; i++)
            {
                string id = _inv.Data.hotbar[i];
                if (string.IsNullOrEmpty(id) || db == null)
                {
                    _frames[i].color = Empty;
                    UIFactory.SetBorder(_frames[i], EmptyBorder);
                    _names[i].text = "";
                    _counts[i].text = "";
                    _icons[i].sprite = UIStyle.Icon(IconKind.Rune);
                    _icons[i].color = new Color(1f, 1f, 1f, 0.14f);
                    continue;
                }
                var consumable = db.GetConsumable(id);
                _names[i].text = db.NameOf(id);
                _icons[i].sprite = UIStyle.Icon(UIStyle.IconOf(id));
                var tint = UIStyle.TintOf(id);
                if (consumable != null)
                {
                    int c = _inv.CountOf(id);
                    _counts[i].text = "×" + c;
                    _names[i].color = c > 0 ? UIFactory.TextColor : UIFactory.MutedText;
                    tint.a = c > 0 ? 1f : 0.3f;
                    _frames[i].color = Filled;
                    UIFactory.SetBorder(_frames[i], c > 0 ? FilledBorder : EmptyBorder);
                }
                else
                {
                    var memory = db.GetMemory(id);
                    bool lantern = memory != null && memory.toolEffect == ToolEffect.Lantern && _inv.LanternOn;
                    bool isGun = memory != null && memory.toolEffect == ToolEffect.Gun;
                    bool gun = isGun && _inv.GunDrawn && _inv.CurrentGunId == id;       // only the gun in your hand is "on"
                    bool active = lantern || gun;
                    var pistol = isGun ? _inv.GetComponent<PlayerGun>() : null;
                    // every gun shows its OWN magazine (and reserve), drawn or not
                    _counts[i].text = isGun ? (pistol != null ? pistol.AmmoTextOf(id) : "") : lantern ? "ON" : "";
                    _names[i].color = UIFactory.TextColor;
                    _frames[i].color = active ? Active : Filled;
                    UIFactory.SetBorder(_frames[i], active ? ActiveBorder : FilledBorder);
                    if (active) tint = Color.Lerp(tint, new Color(1f, 0.9f, 0.55f), 0.7f);
                }
                _icons[i].color = tint;
            }
        }

        void OnUsed(int slot, bool ok)
        {
            Refresh();
            StartCoroutine(Flash(slot, ok));
        }

        IEnumerator Flash(int slot, bool ok)
        {
            var img = _frames[slot];
            img.color = ok ? new Color(0.42f, 0.36f, 0.2f, 0.98f) : new Color(0.45f, 0.12f, 0.12f, 0.95f);
            UIFactory.SetBorder(img, ok ? ActiveBorder : new Color(0.9f, 0.3f, 0.3f, 1f));
            yield return new WaitForSecondsRealtime(0.15f);
            Refresh();
        }
    }
}
