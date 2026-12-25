using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Dormant.UI
{
    /// <summary>In-game (HUD / hotbar / inventory / pause) widgets. The title screen keeps its own flat style in UIFactory.cs.</summary>
    public static partial class UIFactory
    {
        public static readonly Color SlotFill = new Color(0.071f, 0.008f, 0.224f, 0.94f);   // Night

        /// <summary>A rounded panel with a thin border. The returned Image is the fill; the border is the child "Border".</summary>
        public static Image Framed(Transform parent, string name, Color fill, Color border)
        {
            var img = Panel(parent, name, fill);
            img.sprite = UIStyle.Fill;
            img.type = Image.Type.Sliced;

            var ring = Panel(img.transform, "Border", border);
            ring.sprite = UIStyle.Ring;
            ring.type = Image.Type.Sliced;
            ring.raycastTarget = false;
            Stretch(Rect(ring.gameObject));
            return img;
        }

        // ---- Sharp frames: cut corners, crisp 1.5 px border. Used by every button and list row. ----
        static Sprite _sharpFill, _sharpRing;
        public static Sprite SharpFill { get { if (_sharpFill == null) BuildSharp(); return _sharpFill; } }
        public static Sprite SharpRing { get { if (_sharpRing == null) BuildSharp(); return _sharpRing; } }

        static void BuildSharp()
        {
            const int S = 64;
            const float chamfer = 11f, border = 2.2f;
            var fill = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var ring = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var fp = new Color32[S * S];
            var rp = new Color32[S * S];
            float h = S * 0.5f - 0.5f;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float px = Mathf.Abs(x + 0.5f - S * 0.5f), py = Mathf.Abs(y + 0.5f - S * 0.5f);
                    // signed distance to a box with its four corners cut at 45 degrees
                    float d = Mathf.Max(Mathf.Max(px - h, py - h), (px + py - (2f * h - chamfer)) * 0.70710678f);
                    float a = Mathf.Clamp01(0.5f - d);
                    float r = a * Mathf.Clamp01(0.5f + d + border);
                    fp[y * S + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                    rp[y * S + x] = new Color32(255, 255, 255, (byte)(r * 255f));
                }
            fill.SetPixels32(fp); fill.Apply();
            ring.SetPixels32(rp); ring.Apply();
            var b = new Vector4(16f, 16f, 16f, 16f);
            _sharpFill = Sprite.Create(fill, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, b);
            _sharpRing = Sprite.Create(ring, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, b);
        }

        /// <summary>Like Framed, but with cut corners and a crisp border (the game's button / row look).</summary>
        public static Image SharpFramed(Transform parent, string name, Color fill, Color border)
        {
            var img = Framed(parent, name, fill, border);
            img.sprite = SharpFill;
            var ring = BorderOf(img);
            if (ring != null) ring.sprite = SharpRing;
            return img;
        }

        /// <summary>Two small diamonds that appear at a button's ends while it is hovered / selected.</summary>
        static RectTransform[] AddMarkers(Image host)
        {
            var list = new RectTransform[2];
            for (int i = 0; i < 2; i++)
            {
                var m = Panel(host.transform, i == 0 ? "MarkerL" : "MarkerR", Lilac);
                m.sprite = UIStyle.DiamondFill;
                m.raycastTarget = false;
                var rt = Rect(m.gameObject);
                rt.anchorMin = rt.anchorMax = new Vector2(i == 0 ? 0f : 1f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(i == 0 ? 16f : -16f, 0f);
                rt.sizeDelta = new Vector2(9f, 9f);
                m.gameObject.SetActive(false);
                list[i] = rt;
            }
            return list;
        }

        public static Image BorderOf(Image framed)
        {
            var t = framed != null ? framed.transform.Find("Border") : null;
            return t != null ? t.GetComponent<Image>() : null;
        }

        public static void SetBorder(Image framed, Color c)
        {
            var b = BorderOf(framed);
            if (b != null) b.color = c;
        }

        public static Image IconImage(Transform parent, IconKind kind, Color tint, float size)
        {
            var img = Panel(parent, "Icon", tint);
            img.sprite = UIStyle.Icon(kind);
            img.preserveAspect = true;
            img.raycastTarget = false;
            Rect(img.gameObject).sizeDelta = new Vector2(size, size);
            return img;
        }

        /// <summary>A framed bar whose fill is resized from outside (set the fill rect's anchorMax.x from 0 to 1).</summary>
        public static Image Bar(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color fillColor, out Image bg)
        {
            bg = Framed(parent, name, A(Void, 0.92f), UIStyle.GoldA(0.55f));
            Place(Rect(bg.gameObject), anchor, pos, size);
            bg.raycastTarget = false;

            var fill = Panel(bg.transform, "Fill", fillColor);
            fill.sprite = UIStyle.Fill;
            fill.type = Image.Type.Sliced;
            fill.raycastTarget = false;
            var rt = Rect(fill.gameObject);
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.offsetMin = new Vector2(3f, 3f);
            rt.offsetMax = new Vector2(-3f, -3f);

            var gloss = Panel(fill.transform, "Gloss", new Color(1f, 1f, 1f, 0.20f));
            gloss.sprite = UIStyle.Fill;
            gloss.type = Image.Type.Sliced;
            gloss.raycastTarget = false;
            var gr = Rect(gloss.gameObject);
            gr.anchorMin = new Vector2(0f, 0.5f);
            gr.anchorMax = new Vector2(1f, 1f);
            gr.offsetMin = new Vector2(2f, 0f);
            gr.offsetMax = new Vector2(-2f, -1f);
            return fill;
        }

        /// <summary>Gold heading with a hairline under it, for list sections.</summary>
        public static Text SectionHeader(Transform parent, string text, float width)
        {
            var t = DisplayLabel(parent, text, 22, TextAnchor.LowerLeft, UIStyle.GoldA(1f));
            Rect(t.gameObject).sizeDelta = new Vector2(width, 40);
            var line = Panel(t.transform, "Line", UIStyle.GoldA(0.28f));
            line.raycastTarget = false;
            var lr = Rect(line.gameObject);
            lr.anchorMin = new Vector2(0f, 0f);
            lr.anchorMax = new Vector2(1f, 0f);
            lr.pivot = new Vector2(0.5f, 0f);
            lr.offsetMin = new Vector2(0, -2);
            lr.offsetMax = new Vector2(0, -1);
            return t;
        }

        /// <summary>Rounded gold-edged button for in-game menus (pause, runes, inventory actions).</summary>
        public static Button GameButton(Transform parent, string label, UnityAction onClick, Vector2 size, int fontSize = 30)
        {
            var img = SharpFramed(parent, "Button_" + label, A(Night, 0.96f), A(Lilac, 0.55f));
            Rect(img.gameObject).sizeDelta = size;
            var le = img.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = size.x;
            le.preferredHeight = size.y;

            var btn = img.gameObject.AddComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(1f, 1f, 1f, 1f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.58f, 0.75f);
            colors.fadeDuration = 0.06f;
            btn.colors = colors;
            if (onClick != null) btn.onClick.AddListener(onClick);
            btn.onClick.AddListener(Dormant.Audio.SceneAudioDirector.PlayUi);

            var text = DisplayLabel(img.transform, label, fontSize, TextAnchor.MiddleCenter, TextColor);
            Stretch(Rect(text.gameObject)).offsetMin = new Vector2(12, 0);
            Rect(text.gameObject).offsetMax = new Vector2(-12, 0);

            var fx = img.gameObject.AddComponent<FramedButtonFx>();
            fx.fill = img;
            fx.border = BorderOf(img);
            fx.label = text;
            fx.restBorder = A(Lilac, 0.55f);
            fx.hoverBorder = Lilac;
            fx.hoverFill = Dusk;
            fx.pressFill = Violet;
            fx.markers = AddMarkers(img);
            return btn;
        }

        /// <summary>A list row with an item emblem on the left and rich text on the right.</summary>
        public static Button ItemRow(Transform parent, Vector2 size, string itemId, string richText, bool selected, UnityAction onClick)
        {
            var fillCol = selected ? A(Dusk, 0.98f) : A(Night, 0.95f);
            var rest = selected ? UIStyle.GoldA(0.95f) : A(Lilac, 0.18f);
            var img = SharpFramed(parent, "Row", fillCol, rest);
            Rect(img.gameObject).sizeDelta = size;
            var le = img.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = size.x;
            le.preferredHeight = size.y;

            float iconSize = size.y - 14f;
            var icon = IconImage(img.transform, UIStyle.IconOf(itemId), UIStyle.TintOf(itemId), iconSize);
            var irt = Rect(icon.gameObject);
            irt.anchorMin = irt.anchorMax = new Vector2(0f, 0.5f);
            irt.pivot = new Vector2(0f, 0.5f);
            irt.anchoredPosition = new Vector2(12f, 0f);

            var label = Label(img.transform, richText, 26, TextAnchor.MiddleLeft, TextColor);
            var lrt = Stretch(Rect(label.gameObject));
            lrt.offsetMin = new Vector2(size.y + 12f, 0f);
            lrt.offsetMax = new Vector2(-14f, 0f);

            var btn = img.gameObject.AddComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.8f, 0.72f, 0.88f, 1f);
            colors.fadeDuration = 0.06f;
            btn.colors = colors;
            if (onClick != null) btn.onClick.AddListener(onClick);
            btn.onClick.AddListener(Dormant.Audio.SceneAudioDirector.PlayUi);

            var fx = img.gameObject.AddComponent<FramedButtonFx>();
            fx.fill = img;
            fx.border = BorderOf(img);
            fx.label = null;
            fx.restBorder = rest;
            fx.hoverBorder = UIStyle.GoldA(0.8f);
            fx.hoverFill = Dusk;
            return btn;
        }
    }

    /// <summary>Hover / press feedback for sharp buttons: fill lifts to Dusk, border to full Lilac, end diamonds appear; press flashes Violet.</summary>
    public class FramedButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        public Image fill, border;
        public Text label;
        public Color restBorder, hoverBorder;
        public Color? hoverFill, pressFill;
        public RectTransform[] markers;

        Button _btn;
        Color _restFill, _restLabel;
        bool _hover, _pressed, _lastInteractable = true, _haveLabel, _haveRest;

        void Awake()
        {
            _btn = GetComponent<Button>();
            if (label != null) { _restLabel = label.color; _haveLabel = true; }
        }

        void Update()
        {
            if (_btn == null || _btn.interactable == _lastInteractable) return;
            _lastInteractable = _btn.interactable;
            if (_haveLabel)
            {
                var c = _restLabel;
                c.a = _lastInteractable ? _restLabel.a : 0.4f;
                label.color = c;
            }
        }

        void OnDisable() { _pressed = false; Leave(); }

        public void OnPointerEnter(PointerEventData e) => Enter();
        public void OnSelect(BaseEventData e) => Enter();
        public void OnPointerExit(PointerEventData e) { _pressed = false; Leave(); }
        public void OnDeselect(BaseEventData e) => Leave();

        public void OnPointerDown(PointerEventData e)
        {
            if (_btn != null && !_btn.interactable) return;
            _pressed = true;
            if (pressFill.HasValue && fill != null) fill.color = WithAlpha(pressFill.Value);
        }

        public void OnPointerUp(PointerEventData e)
        {
            _pressed = false;
            if (_hover && fill != null) fill.color = HoverColor();
        }

        void Enter()
        {
            if (_hover || (_btn != null && !_btn.interactable)) return;
            _hover = true;
            if (!_haveRest && fill != null) { _restFill = fill.color; _haveRest = true; }
            else if (fill != null) _restFill = fill.color;
            if (fill != null) fill.color = HoverColor();
            if (border != null) border.color = hoverBorder;
            if (markers != null) foreach (var m in markers) if (m != null) m.gameObject.SetActive(true);
        }

        void Leave()
        {
            if (!_hover) return;
            _hover = false;
            if (fill != null) fill.color = _restFill;
            if (border != null) border.color = restBorder;
            if (markers != null) foreach (var m in markers) if (m != null) m.gameObject.SetActive(false);
        }

        Color HoverColor()
        {
            if (hoverFill.HasValue) return WithAlpha(hoverFill.Value);
            return new Color(Mathf.Min(1f, _restFill.r * 1.35f + 0.03f), Mathf.Min(1f, _restFill.g * 1.35f + 0.03f), Mathf.Min(1f, _restFill.b * 1.35f + 0.03f), _restFill.a);
        }

        Color WithAlpha(Color c) => new Color(c.r, c.g, c.b, _haveRest ? _restFill.a : (fill != null ? fill.color.a : 1f));
    }
}
