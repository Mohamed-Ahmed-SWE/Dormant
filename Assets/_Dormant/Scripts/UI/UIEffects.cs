using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Dormant.UI
{
    /// <summary>Procedural sprites so the UI needs no art files: soft dots, gradients, a vignette.</summary>
    public static class UISprites
    {
        static Sprite _soft, _vignette;

        public static Sprite SoftCircle
        {
            get
            {
                if (_soft == null)
                    _soft = Make(32, 32, (u, v) =>
                    {
                        float d = Mathf.Clamp01(Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * 2f);
                        float a = 1f - d;
                        return new Color(1f, 1f, 1f, a * a);
                    });
                return _soft;
            }
        }

        /// <summary>Black with a transparent middle and dark edges. Tint it with Image.color alpha.</summary>
        public static Sprite Vignette
        {
            get
            {
                if (_vignette == null)
                    _vignette = Make(128, 128, (u, v) =>
                    {
                        float d = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) / 0.7071f;
                        float a = Mathf.SmoothStep(0.30f, 1.0f, d);
                        return new Color(0f, 0f, 0f, a);
                    });
                return _vignette;
            }
        }

        public static Sprite VerticalGradient(Color top, Color bottom)
        {
            return Make(4, 64, (u, v) => Color.Lerp(bottom, top, v));
        }

        static Sprite Make(int w, int h, Func<float, float, Color> f)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = f((x + 0.5f) / w, (y + 0.5f) / h);
            tex.SetPixels(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }
    }

    /// <summary>
    /// Hover / keyboard-focus feedback for menu buttons: the label turns the Spell's gold, the outline lights up,
    /// an optional diamond marker and underline fade in, and the label can slide a few pixels.
    /// Whatever colours the button had before hovering are restored afterwards.
    /// </summary>
    public class MenuButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        public Text label;
        public Outline outline;
        public Graphic marker;
        public Graphic line;
        public Color hoverText = UIFactory.RuneColor;
        public float hoverOutlineAlpha = 0.9f;
        public float hoverLineAlpha = 0.9f;
        public float slide = 0f;

        float _t;
        bool _hot, _cached;
        Color _baseLabel, _baseOutline, _baseLine, _baseMarker;
        RectTransform _labelRt;
        Vector2 _offMin, _offMax;

        public void OnPointerEnter(PointerEventData e) { _hot = true; }
        public void OnPointerExit(PointerEventData e) { _hot = false; }
        public void OnSelect(BaseEventData e) { _hot = true; }
        public void OnDeselect(BaseEventData e) { _hot = false; }

        void OnDisable()
        {
            _hot = false;
            if (_cached && _t > 0f) { _t = 0f; Apply(); }
            _t = 0f;
        }

        void Update()
        {
            float target = _hot ? 1f : 0f;
            if (_t == target) return;
            if (_t <= 0.0001f && _hot) Cache();
            _t = Mathf.MoveTowards(_t, target, Time.unscaledDeltaTime * 9f);
            Apply();
        }

        void Cache()
        {
            _cached = true;
            if (label != null) _baseLabel = label.color;
            if (outline != null) _baseOutline = outline.effectColor;
            if (line != null) _baseLine = line.color;
            if (marker != null) _baseMarker = marker.color;
            if (label != null && slide != 0f)
            {
                _labelRt = label.rectTransform;
                _offMin = _labelRt.offsetMin;
                _offMax = _labelRt.offsetMax;
            }
        }

        void Apply()
        {
            if (!_cached) return;
            if (label != null) label.color = Color.Lerp(_baseLabel, new Color(hoverText.r, hoverText.g, hoverText.b, _baseLabel.a), _t);
            if (outline != null)
                outline.effectColor = Color.Lerp(_baseOutline, new Color(hoverText.r, hoverText.g, hoverText.b, hoverOutlineAlpha), _t);
            if (line != null)
                line.color = Color.Lerp(_baseLine, new Color(hoverText.r, hoverText.g, hoverText.b, hoverLineAlpha), _t);
            if (marker != null)
                marker.color = new Color(_baseMarker.r, _baseMarker.g, _baseMarker.b, _t);
            if (_labelRt != null)
            {
                float s = slide * _t;
                _labelRt.offsetMin = new Vector2(_offMin.x + s, _offMin.y);
                _labelRt.offsetMax = new Vector2(_offMax.x + s, _offMax.y);
            }
        }
    }

    /// <summary>Slow sideways drift (and optional breathing) for fog layers.</summary>
    public class UIDrift : MonoBehaviour
    {
        public float amplitude = 120f;
        public float speed = 0.06f;
        public float phase;
        public float breathe = 0f;       // 0 = none, otherwise alpha swing as a fraction of the base alpha

        RectTransform _rt;
        Image _img;
        Vector2 _base;
        float _alpha;

        void Start()
        {
            _rt = (RectTransform)transform;
            _img = GetComponent<Image>();
            _base = _rt.anchoredPosition;
            if (_img != null) _alpha = _img.color.a;
        }

        void Update()
        {
            if (_rt == null) return;
            float t = Time.unscaledTime * speed * Mathf.PI * 2f + phase;
            _rt.anchoredPosition = _base + new Vector2(Mathf.Sin(t) * amplitude, 0f);
            if (_img != null && breathe > 0f)
            {
                var c = _img.color;
                c.a = _alpha * (1f + Mathf.Sin(t * 1.7f + 1.3f) * breathe);
                _img.color = c;
            }
        }
    }

    /// <summary>Embers drifting up through a full-screen RectTransform. Pure UI, no particle system.</summary>
    public class UIEmbers : MonoBehaviour
    {
        public int count = 42;
        public Color color = new Color(0.647f, 0.502f, 0.792f, 1f);   // #A580CA motes

        struct Ember
        {
            public RectTransform rt;
            public Image img;
            public float x, y, speed, wobble, wobbleSpeed, phase, baseAlpha;
        }

        Ember[] _e;
        RectTransform _self;

        void Start()
        {
            _self = (RectTransform)transform;
            _e = new Ember[count];
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("Ember", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(transform, false);
                var img = go.GetComponent<Image>();
                img.sprite = UISprites.SoftCircle;
                img.raycastTarget = false;
                var rt = (RectTransform)go.transform;
                rt.anchorMin = rt.anchorMax = Vector2.zero;
                rt.pivot = new Vector2(0.5f, 0.5f);
                float size = UnityEngine.Random.Range(5f, 16f);
                rt.sizeDelta = new Vector2(size, size);
                _e[i] = new Ember
                {
                    rt = rt, img = img,
                    x = UnityEngine.Random.value,
                    y = UnityEngine.Random.value,
                    speed = UnityEngine.Random.Range(22f, 70f),
                    wobble = UnityEngine.Random.Range(14f, 46f),
                    wobbleSpeed = UnityEngine.Random.Range(0.4f, 1.1f),
                    phase = UnityEngine.Random.value * 6.28f,
                    baseAlpha = UnityEngine.Random.Range(0.25f, 0.85f)
                };
            }
        }

        void Update()
        {
            if (_e == null) return;
            var r = _self.rect;
            float w = r.width > 1f ? r.width : 1920f;
            float h = r.height > 1f ? r.height : 1080f;
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < _e.Length; i++)
            {
                ref var e = ref _e[i];
                e.y += e.speed * dt / h;
                if (e.y > 1.05f) { e.y = -0.05f; e.x = UnityEngine.Random.value; }
                float px = e.x * w + Mathf.Sin(Time.unscaledTime * e.wobbleSpeed + e.phase) * e.wobble;
                e.rt.anchoredPosition = new Vector2(px, e.y * h);
                float fadeIn = Mathf.Clamp01((e.y + 0.05f) * 8f);
                float fadeOut = Mathf.Clamp01((1.05f - e.y) * 3f);
                float flicker = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 3f + e.phase * 2f);
                var c = color;
                c.a = e.baseAlpha * fadeIn * fadeOut * flicker;
                e.img.color = c;
            }
        }
    }
}
