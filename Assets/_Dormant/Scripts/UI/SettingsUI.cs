using System;
using System.Collections.Generic;
using Dormant.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Dormant.UI
{
    /// <summary>
    /// The full settings screen, the same from the title and from the pause menu:
    /// GAMEPLAY / AUDIO / DISPLAY / CONTROLS tabs on the left, rows of  name  [ - ]  value  [ + ]  on the right.
    /// Every change is saved at once (PlayerPrefs) and applies live.
    /// </summary>
    public class SettingsUI : MonoBehaviour
    {
        static readonly string[] Tabs = { "GAMEPLAY", "AUDIO", "DISPLAY", "CONTROLS" };

        Action _onClose;
        int _tab;
        RectTransform _content;
        readonly List<Image> _tabFills = new List<Image>();
        readonly List<Text> _tabTexts = new List<Text>();
        readonly List<Text> _accentTexts = new List<Text>();
        static SettingsUI _open;

        public static bool IsOpen => _open != null;
        static int _closedFrame = -1;
        /// <summary>True while the screen is open and on the frame it closed, so Esc does not also pause / go back.</summary>
        public static bool OwnsEsc => _open != null || Time.frameCount == _closedFrame;

        public static void Open(Action onClose)
        {
            if (_open != null) return;
            UIFactory.EnsureEventSystem();
            var canvas = UIFactory.CreateCanvas("SettingsCanvas", 80);
            var ui = canvas.gameObject.AddComponent<SettingsUI>();
            ui._onClose = onClose;
            ui.Build(canvas.transform);
            _open = ui;
            GameSettings.ThemeChanged += ui.OnThemeChanged;
        }

        void Build(Transform root)
        {
            var dim = UIFactory.Panel(root, "Dim", UIFactory.A(UIFactory.Void, 0.96f));
            UIFactory.Stretch(UIFactory.Rect(dim.gameObject));

            var card = UIFactory.Panel(root, "Card", UIFactory.A(UIFactory.Night, 0.98f));
            UIFactory.Place(UIFactory.Rect(card.gameObject), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1240f, 800f));
            var o = card.gameObject.AddComponent<Outline>();
            o.effectColor = UIStyle.GoldA(0.4f); o.effectDistance = new Vector2(1.5f, -1.5f);

            var title = UIFactory.DisplayLabel(card.transform, "SETTINGS", 54, TextAnchor.MiddleLeft, UIFactory.TextColor);
            UIFactory.Place(UIFactory.Rect(title.gameObject), new Vector2(0f, 1f), new Vector2(48f, -26f), new Vector2(600f, 80f));
            var rule = UIFactory.Panel(card.transform, "Rule", UIStyle.GoldA(0.35f));
            UIFactory.Place(UIFactory.Rect(rule.gameObject), new Vector2(0f, 1f), new Vector2(48f, -112f), new Vector2(1144f, 2f));

            // tabs: one column of equal buttons
            for (int i = 0; i < Tabs.Length; i++)
            {
                int idx = i;
                var tab = UIFactory.Panel(card.transform, "Tab_" + Tabs[i], UIFactory.Dusk);
                tab.sprite = UIFactory.SharpFill; tab.type = Image.Type.Sliced;
                UIFactory.Place(UIFactory.Rect(tab.gameObject), new Vector2(0f, 1f), new Vector2(48f, -140f - i * 76f), new Vector2(260f, 64f));
                var b = tab.gameObject.AddComponent<Button>();
                b.targetGraphic = tab;
                b.onClick.AddListener(() => { _tab = idx; Dormant.Audio.SceneAudioDirector.PlayUi(); Refresh(); });
                var t = UIFactory.DisplayLabel(tab.transform, Tabs[i], 24, TextAnchor.MiddleLeft, UIFactory.MutedText);
                var tr = UIFactory.Stretch(UIFactory.Rect(t.gameObject)); tr.offsetMin = new Vector2(24f, 0f);
                t.raycastTarget = false;
                _tabFills.Add(tab); _tabTexts.Add(t);
            }

            var content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(card.transform, false);
            _content = UIFactory.Rect(content);
            UIFactory.Place(_content, new Vector2(0f, 1f), new Vector2(350f, -140f), new Vector2(842f, 520f));

            // bottom row: one BACK button, right-aligned
            var back = UIFactory.GameButton(card.transform, "BACK", Close, new Vector2(260f, 70f), 28);
            UIFactory.Place(UIFactory.Rect(back.gameObject), new Vector2(1f, 0f), new Vector2(-48f, 40f), new Vector2(260f, 70f));
            // bottom-left: same size as BACK, so the row stays symmetric
            var reset = UIFactory.GameButton(card.transform, "RESET TO DEFAULT", () => { GameSettings.ResetToDefault(); Refresh(); }, new Vector2(260f, 70f), 22);
            UIFactory.Place(UIFactory.Rect(reset.gameObject), new Vector2(0f, 0f), new Vector2(48f, 40f), new Vector2(260f, 70f));
            var hint = UIFactory.Label(card.transform, "Changes are saved automatically.", 20, TextAnchor.MiddleCenter, UIFactory.MutedText);
            UIFactory.Place(UIFactory.Rect(hint.gameObject), new Vector2(0.5f, 0f), new Vector2(0f, 58f), new Vector2(500f, 34f));
            Refresh();
        }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Close();
        }

        void Close()
        {
            _open = null;
            _closedFrame = Time.frameCount;
            GameSettings.ThemeChanged -= OnThemeChanged;
            Destroy(gameObject);
            _onClose?.Invoke();
        }

        void OnDestroy() => GameSettings.ThemeChanged -= OnThemeChanged;

        void OnThemeChanged()
        {
            for (int i = 0; i < _tabTexts.Count; i++)
                _tabTexts[i].color = i == _tab ? UIFactory.RuneColor : UIFactory.MutedText;
            foreach (var text in _accentTexts)
                if (text != null) text.color = UIFactory.RuneColor;
        }

        void Refresh()
        {
            for (int i = 0; i < _tabFills.Count; i++)
            {
                bool on = i == _tab;
                _tabFills[i].color = on ? UIFactory.Violet : UIFactory.Dusk;
                _tabTexts[i].color = on ? UIFactory.RuneColor : UIFactory.MutedText;
            }
            foreach (Transform c in _content) Destroy(c.gameObject);
            _accentTexts.Clear();
            _row = 0;
            switch (_tab)
            {
                case 0:
                    Row("Mouse sensitivity", () => GameSettings.Look.ToString("0.0"), d => GameSettings.Look += d * 0.1f);
                    Row("Aim / scope sensitivity", () => GameSettings.Scope.ToString("0.0"), d => GameSettings.Scope += d * 0.1f);
                    Row("Invert Y", () => GameSettings.InvertY ? "On" : "Off", d => GameSettings.InvertY = !GameSettings.InvertY);
                    Row("Field of view", () => GameSettings.Fov.ToString("0"), d => GameSettings.Fov += d * 5f);
                    Row("Crosshair colour", () => GameSettings.CrosshairNames[GameSettings.Crosshair], d => GameSettings.Crosshair += d);
                    break;
                case 1:
                    Row("Master volume", () => Pct(GameSettings.Master), d => GameSettings.Master += d * 0.05f);
                    Row("Music", () => Pct(GameSettings.Music), d => GameSettings.Music += d * 0.05f);
                    Row("Effects (guns, hits, UI)", () => Pct(GameSettings.Sfx), d => GameSettings.Sfx += d * 0.05f);
                    break;
                case 2:
                    Row("Quality", () => QualitySettings.names.Length > 0 ? QualitySettings.names[GameSettings.Quality] : "-", d => GameSettings.Quality += d);
                    Row("Fullscreen", () => GameSettings.Fullscreen ? "On" : "Off", d => GameSettings.Fullscreen = !GameSettings.Fullscreen);
                    Row("Show FPS", () => GameSettings.ShowFps ? "On" : "Off", d => GameSettings.ShowFps = !GameSettings.ShowFps);
                    break;
                case 3:
                    Keys(new[]
                    {
                        ("Move", "W A S D"), ("Look", "Mouse"), ("Jump", "Space"), ("Sprint", "Hold Shift"), ("Dodge", "Tap Shift"),
                        ("Fire / attack", "Left mouse"), ("Aim / scope", "Right mouse"), ("Reload", "R (pistol out)"), ("Swap weapon", "1"),
                        ("Use item / next item", "2 / 3"), ("Aspect abilities", "Q / E / R"),
                        ("Interact / pick up", "F"), ("Team Battle weapons", "1 - 4"), ("Inventory", "I"), ("Pause", "Esc"),
                    });
                    break;
            }
        }

        static string Pct(float v) => Mathf.RoundToInt(v * 100f) + "%";

        int _row;
        const float RowH = 64f, RowGap = 14f;

        void Row(string name, Func<string> value, Action<int> change)
        {
            float y = -_row * (RowH + RowGap);
            _row++;
            var bg = UIFactory.Panel(_content, "Row_" + name, UIFactory.Dusk);
            UIFactory.Place(UIFactory.Rect(bg.gameObject), new Vector2(0f, 1f), new Vector2(0f, y), new Vector2(842f, RowH));
            bg.raycastTarget = false;
            var l = UIFactory.Label(bg.transform, name, 24, TextAnchor.MiddleLeft, UIFactory.TextColor);
            UIFactory.Place(UIFactory.Rect(l.gameObject), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(420f, RowH));
            Text val = null;
            var minus = UIFactory.Button(bg.transform, "<", () => { change(-1); val.text = value(); }, new Vector2(56f, 48f), 26);
            UIFactory.Place(UIFactory.Rect(minus.gameObject), new Vector2(1f, 0.5f), new Vector2(-296f, 0f), new Vector2(56f, 48f));
            val = UIFactory.DisplayLabel(bg.transform, value(), 26, TextAnchor.MiddleCenter, UIFactory.RuneColor);
            _accentTexts.Add(val);
            UIFactory.Place(UIFactory.Rect(val.gameObject), new Vector2(1f, 0.5f), new Vector2(-96f, 0f), new Vector2(180f, RowH));
            var plus = UIFactory.Button(bg.transform, ">", () => { change(1); val.text = value(); }, new Vector2(56f, 48f), 26);
            UIFactory.Place(UIFactory.Rect(plus.gameObject), new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(56f, 48f));
        }

        void Note(string text)
        {
            var n = UIFactory.Label(_content, text, 20, TextAnchor.MiddleLeft, UIFactory.MutedText);
            UIFactory.Place(UIFactory.Rect(n.gameObject), new Vector2(0f, 1f), new Vector2(4f, -_row * (RowH + RowGap) - 6f), new Vector2(842f, 34f));
        }

        void Keys((string, string)[] rows)
        {
            for (int i = 0; i < rows.Length; i++)
            {
                int col = i % 2, line = i / 2;
                var bg = UIFactory.Panel(_content, "Key_" + rows[i].Item1, UIFactory.Dusk);
                UIFactory.Place(UIFactory.Rect(bg.gameObject), new Vector2(0f, 1f), new Vector2(col * 431f, -line * 76f), new Vector2(411f, 64f));
                bg.raycastTarget = false;
                var a = UIFactory.Label(bg.transform, rows[i].Item1, 22, TextAnchor.MiddleLeft, UIFactory.MutedText);
                UIFactory.Place(UIFactory.Rect(a.gameObject), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(220f, 64f));
                var k = UIFactory.DisplayLabel(bg.transform, rows[i].Item2, 22, TextAnchor.MiddleRight, UIFactory.RuneColor);
                _accentTexts.Add(k);
                UIFactory.Place(UIFactory.Rect(k.gameObject), new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(180f, 64f));
            }
        }
    }
}
