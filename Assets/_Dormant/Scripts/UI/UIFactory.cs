using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Dormant.UI
{
    /// <summary>
    /// Small helpers that build uGUI elements from code, so menus and the HUD
    /// need no hand-made prefabs during grey-box.
    /// </summary>
    public static partial class UIFactory
    {
        // ---- The game's palette (blackish purple + black) ----
        public static readonly Color Void = new Color(0.031f, 0.004f, 0.129f, 1f);      // #080121  backgrounds
        public static readonly Color Night = new Color(0.071f, 0.008f, 0.224f, 1f);     // #120239  panels
        public static readonly Color Dusk = new Color(0.149f, 0.024f, 0.337f, 1f);      // #260656  buttons, rows, selected tabs
        public static readonly Color Violet = new Color(0.290f, 0.098f, 0.522f, 1f);    // #4A1985  strong accent, highlights
        public static readonly Color Lilac = new Color(0.647f, 0.502f, 0.792f, 1f);     // #A580CA  labels, frames, titles
        public static Color A(Color c, float a) => new Color(c.r, c.g, c.b, a);

        public static readonly Color Background = Void;
        public static readonly Color PanelColor = new Color(0.071f, 0.008f, 0.224f, 0.96f);   // Night
        public static readonly Color ButtonColor = Dusk;
        public static readonly Color TextColor = new Color(0.93f, 0.91f, 0.97f, 1f);
        public static readonly Color MutedText = new Color(0.60f, 0.52f, 0.72f, 1f);      // Lilac, dimmed
        public static Color RuneColor => Dormant.Core.GameSettings.Accent;   // follows the theme chosen in Settings
        public static readonly Color AccentColor = Violet;
        public static readonly Color DangerColor = new Color(0.50f, 0.13f, 0.24f, 1f);

        static Font _display, _body;

        /// <summary>Cinzel: engraved capitals for titles and headings (Assets/_Dormant/Resources/Fonts).</summary>
        public static Font DisplayFont
        {
            get
            {
                if (_display == null) _display = LoadFont("Fonts/Cinzel");
                return _display;
            }
        }

        /// <summary>EB Garamond: the readable body face for everything else.</summary>
        public static Font BodyFont
        {
            get
            {
                if (_body == null) _body = LoadFont("Fonts/EBGaramond");
                return _body;
            }
        }

        public static Font Font => BodyFont;

        static Font LoadFont(string path)
        {
            var f = Resources.Load<Font>(path);
            return f != null ? f : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        public static Canvas CreateCanvas(string name, int sortingOrder)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        public static void EnsureEventSystem()
        {
            if (Object.FindAnyObjectByType<EventSystem>() != null) return;
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }

        public static RectTransform Rect(GameObject go)
        {
            var rt = go.GetComponent<RectTransform>();
            return rt != null ? rt : go.AddComponent<RectTransform>();
        }

        /// <summary>Anchor + pivot at the same normalized point, then position/size in reference pixels.</summary>
        public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 anchoredPos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static Image Panel(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            return img;
        }

        public static Text Label(Transform parent, string text, int size, TextAnchor anchor, Color color)
        {
            var go = new GameObject("Label", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.alignment = anchor;
            t.color = color;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>Every button in the game shares one sharp look (cut corners, crisp Lilac border); see GameButton.</summary>
        public static Button Button(Transform parent, string label, UnityAction onClick, Vector2 size, int fontSize = 30)
            => GameButton(parent, label, onClick, size, fontSize);

        public static InputField InputField(Transform parent, string placeholder, Vector2 size, int maxChars)
        {
            var img = Panel(parent, "InputField", Void);
            var frame = img.gameObject.AddComponent<Outline>();
            frame.effectColor = new Color(RuneColor.r, RuneColor.g, RuneColor.b, 0.4f);
            frame.effectDistance = new Vector2(1.5f, -1.5f);
            Rect(img.gameObject).sizeDelta = size;
            var le = img.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = size.x;
            le.preferredHeight = size.y;

            var ph = Label(img.transform, placeholder, 34, TextAnchor.MiddleCenter, MutedText);
            ph.fontStyle = FontStyle.Italic;
            Stretch(Rect(ph.gameObject));

            var txt = Label(img.transform, "", 38, TextAnchor.MiddleCenter, TextColor);
            txt.supportRichText = false;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            Stretch(Rect(txt.gameObject));

            var field = img.gameObject.AddComponent<InputField>();
            field.textComponent = txt;
            field.placeholder = ph;
            field.characterLimit = maxChars;
            field.lineType = UnityEngine.UI.InputField.LineType.SingleLine;
            field.caretColor = RuneColor;
            return field;
        }

        public static VerticalLayoutGroup VerticalGroup(GameObject go, float spacing, TextAnchor align)
        {
            var g = go.AddComponent<VerticalLayoutGroup>();
            g.spacing = spacing;
            g.childAlignment = align;
            g.childControlWidth = false;
            g.childControlHeight = false;
            g.childForceExpandWidth = false;
            g.childForceExpandHeight = false;
            return g;
        }

        // ---------- menu styling helpers (Souls-like text menus) ----------

        /// <summary>"DORMANT" becomes "D O R M A N T" with a narrow space of the given font size between letters.</summary>
        public static string Spaced(string s, int gapSize)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (i > 0) sb.Append("<size=").Append(gapSize).Append("> </size>");
                sb.Append(s[i]);
            }
            return sb.ToString();
        }

        public static Text DisplayLabel(Transform parent, string text, int size, TextAnchor anchor, Color color)
        {
            var t = Label(parent, text, size, anchor, color);
            t.font = DisplayFont;
            return t;
        }

        /// <summary>A thin gold rule with a diamond in the middle.</summary>
        public static RectTransform Divider(Transform parent, float width)
        {
            var go = new GameObject("Divider", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(width, 20);
            var gold = new Color(RuneColor.r, RuneColor.g, RuneColor.b, 0.7f);

            var l = Panel(rt, "LineL", gold);
            l.raycastTarget = false;
            var lr = Rect(l.gameObject);
            lr.anchorMin = new Vector2(0f, 0.5f); lr.anchorMax = new Vector2(0.5f, 0.5f);
            lr.offsetMin = new Vector2(0, -1); lr.offsetMax = new Vector2(-20, 1);

            var r = Panel(rt, "LineR", gold);
            r.raycastTarget = false;
            var rr = Rect(r.gameObject);
            rr.anchorMin = new Vector2(0.5f, 0.5f); rr.anchorMax = new Vector2(1f, 0.5f);
            rr.offsetMin = new Vector2(20, -1); rr.offsetMax = new Vector2(0, 1);

            var d = Panel(rt, "Diamond", RuneColor);
            d.raycastTarget = false;
            Place(Rect(d.gameObject), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(13, 13));
            d.rectTransform.localRotation = Quaternion.Euler(0, 0, 45f);
            return rt;
        }

        /// <summary>
        /// A borderless menu entry: roman numeral on the left, label, a gold underline and a diamond that light up on hover.
        /// The main label is the first Text child; the numeral is the child called "Numeral".
        /// </summary>
        public static Button MenuRow(Transform parent, UnityAction onClick, Vector2 size, int fontSize)
        {
            var hit = Panel(parent, "Row", new Color(1f, 1f, 1f, 0f));
            Rect(hit.gameObject).sizeDelta = size;
            var le = hit.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = size.x;
            le.preferredHeight = size.y;

            var btn = hit.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            if (onClick != null) btn.onClick.AddListener(onClick);
            btn.onClick.AddListener(Dormant.Audio.SceneAudioDirector.PlayUi);

            var label = Label(hit.transform, "", fontSize, TextAnchor.MiddleLeft, TextColor);
            var lrt = Stretch(Rect(label.gameObject));
            lrt.offsetMin = new Vector2(150, 0);
            lrt.offsetMax = new Vector2(-190, 0);

            var numeral = DisplayLabel(hit.transform, "", Mathf.RoundToInt(fontSize * 1.1f), TextAnchor.MiddleCenter,
                new Color(RuneColor.r, RuneColor.g, RuneColor.b, 0.75f));
            numeral.name = "Numeral";
            Place(Rect(numeral.gameObject), new Vector2(0f, 0.5f), new Vector2(0, 0), new Vector2(110, size.y));
            Rect(numeral.gameObject).pivot = new Vector2(0f, 0.5f);
            Rect(numeral.gameObject).anchoredPosition = new Vector2(46, 0);

            var line = Panel(hit.transform, "Line", new Color(RuneColor.r, RuneColor.g, RuneColor.b, 0.16f));
            line.raycastTarget = false;
            var ln = Rect(line.gameObject);
            ln.anchorMin = new Vector2(0f, 0f); ln.anchorMax = new Vector2(1f, 0f);
            ln.pivot = new Vector2(0.5f, 0f);
            ln.offsetMin = Vector2.zero; ln.offsetMax = new Vector2(0, 2);

            var marker = Panel(hit.transform, "Marker", new Color(RuneColor.r, RuneColor.g, RuneColor.b, 0f));
            marker.raycastTarget = false;
            Place(Rect(marker.gameObject), new Vector2(0f, 0.5f), new Vector2(18, 0), new Vector2(14, 14));
            marker.rectTransform.localRotation = Quaternion.Euler(0, 0, 45f);

            var fx = hit.gameObject.AddComponent<MenuButtonFx>();
            fx.label = label;
            fx.line = line;
            fx.marker = marker;
            fx.slide = 10f;
            return btn;
        }

        /// <summary>Plain text that turns gold on hover (Quit, Delete, ...).</summary>
        public static Button LinkButton(Transform parent, string text, UnityAction onClick, Vector2 size, int fontSize, Color normal, Color hover)
        {
            var hit = Panel(parent, "Link_" + text, new Color(1f, 1f, 1f, 0f));
            Rect(hit.gameObject).sizeDelta = size;
            var le = hit.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = size.x;
            le.preferredHeight = size.y;

            var btn = hit.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            if (onClick != null) btn.onClick.AddListener(onClick);
            btn.onClick.AddListener(Dormant.Audio.SceneAudioDirector.PlayUi);

            var label = Label(hit.transform, text, fontSize, TextAnchor.MiddleCenter, normal);
            label.font = DisplayFont;
            Stretch(Rect(label.gameObject));

            var fx = hit.gameObject.AddComponent<MenuButtonFx>();
            fx.label = label;
            fx.hoverText = hover;
            return btn;
        }
    }
}
