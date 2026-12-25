using System;
using System.Collections;
using System.Collections.Generic;
using Dormant.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Dormant.Story
{
    /// <summary>
    /// The story's on-screen voice, built in code: the objective (top centre), the Spell's rune lines (upper centre),
    /// subtitles with the speaker's name (bottom) and choice boxes (above the subtitles).
    /// Nothing here pauses the game: the player keeps walking while people talk and while a choice is open.
    /// Choices: keys 1-4, or gamepad d-pad + A.
    /// </summary>
    public sealed class StoryUI : MonoBehaviour
    {
        static StoryUI _i;
        public static StoryUI I
        {
            get
            {
                if (_i == null) _i = new GameObject("StoryUI").AddComponent<StoryUI>();
                return _i;
            }
        }

        Text _objHead, _obj, _spell, _speaker, _line, _choiceTitle;
        Image _subPanel, _choicePanel;
        readonly List<Text> _rows = new List<Text>();
        readonly List<Image> _rowBg = new List<Image>();
        Coroutine _barkCo, _spellCo;
        readonly Queue<string> _spellQueue = new Queue<string>();
        int _lineToken;

        public static bool ChoiceOpen { get; private set; }
        /// <summary>Testing: the next open choice picks this option (index into the options), then it resets to -1.</summary>
        public static int DebugPick = -1;
        /// <summary>Testing: the title of the choice that is open right now.</summary>
        public static string OpenChoiceTitle { get; private set; } = "";

        internal static void ResetStatics() { _i = null; ChoiceOpen = false; DebugPick = -1; OpenChoiceTitle = ""; }

        void Awake()
        {
            _i = this;
            Build();
        }

        void OnDestroy() { if (_i == this) _i = null; ChoiceOpen = false; }

        // ================================================================= objective
        public static void SetObjective(string text)
        {
            var u = I;
            bool changed = u._obj.text != text;
            u._obj.text = text ?? "";
            u._objHead.enabled = !string.IsNullOrEmpty(text);
            if (changed && !string.IsNullOrEmpty(text)) u.StartCoroutine(u.Flash(u._obj.transform));
        }

        IEnumerator Flash(Transform t)
        {
            for (float k = 0f; k < 1f; k += Time.unscaledDeltaTime / 1.2f) { t.localScale = Vector3.one * (1f + 0.18f * (1f - k)); yield return null; }
            t.localScale = Vector3.one;
        }

        // ================================================================= watched / unseen (stealth beats)
        Text _eye;
        /// <summary>0 = hidden, 1 = unseen, 2 = watched.</summary>
        public static void SetEye(int state)
        {
            var u = I;
            u._eye.gameObject.SetActive(state > 0);
            u._eye.text = state == 2 ? "<color=#D97A6C>◉  WATCHED</color>" : "<color=#8C78AA>◌  unseen</color>";
        }

        // ================================================================= a progress meter (push / pull / hold)
        Image _meterBg, _meterFill; Text _meterLabel;
        /// <summary>Shows a bar with a label; value &lt; 0 hides it.</summary>
        public static void Meter(string label, float value01)
        {
            var u = I;
            bool on = value01 >= 0f;
            u._meterBg.gameObject.SetActive(on);
            if (!on) return;
            u._meterLabel.text = label;
            u._meterFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(value01), 1f);
        }

        // ================================================================= the boss's health (bottom of the screen)
        Image _bossBg, _bossFill; Text _bossName;
        /// <summary>Shows the boss bar; value &lt; 0 hides it.</summary>
        public static void BossBar(string name, float value01)
        {
            var u = I;
            bool on = value01 >= 0f;
            u._bossBg.gameObject.SetActive(on);
            if (!on) return;
            u._bossName.text = name;
            u._bossFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(value01), 1f);
        }

        // ================================================================= flashes
        Image _flash;
        public static void Flash(Color c, float seconds = 1.2f) { var u = I; u.StartCoroutine(u.FlashRoutine(c, seconds)); }
        IEnumerator FlashRoutine(Color c, float seconds)
        {
            _flash.gameObject.SetActive(true);
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / seconds)
            {
                var k = c; k.a = c.a * (1f - t) * (1f - t); _flash.color = k; yield return null;
            }
            _flash.gameObject.SetActive(false);
        }

        // ================================================================= the Spell
        /// <summary>Queues rune lines from the Spell; each shows for a moment with a soft chime. Does not block.</summary>
        public static void Spell(params string[] lines)
        {
            var u = I;
            foreach (var l in lines) u._spellQueue.Enqueue(l);
            if (u._spellCo == null) u._spellCo = u.StartCoroutine(u.SpellRoutine());
        }

        /// <summary>Waits until every queued Spell line has been shown.</summary>
        public static IEnumerator SpellAndWait(params string[] lines)
        {
            Spell(lines);
            while (I._spellCo != null) yield return null;
        }

        IEnumerator SpellRoutine()
        {
            while (_spellQueue.Count > 0)
            {
                string line = _spellQueue.Dequeue();
                _spell.text = "[ " + line + " ]";
                Dormant.Audio.GameAudio.Play("SpellChime", 0.55f, 0f);
                float voice = Dormant.Audio.GameAudio.SpeakText(line);
                yield return Fade(_spell, 0f, 1f, 0.35f);
                yield return new WaitForSecondsRealtime(Mathf.Max(voice - 0.9f, Mathf.Clamp(1.3f + line.Length * 0.045f, 2f, 5.5f)));
                yield return Fade(_spell, 1f, 0f, 0.4f);
            }
            _spellCo = null;
        }

        // ================================================================= subtitles
        static float AutoTime(string text) => Mathf.Clamp(1.4f + text.Length * 0.055f, 2.2f, 7.5f);

        /// <summary>Shows a line and waits for it (the game keeps running). seconds &lt; 0 = by length.</summary>
        public static IEnumerator Say(string speaker, string text, float seconds = -1f)
        {
            var u = I;
            if (u._barkCo != null) { u.StopCoroutine(u._barkCo); u._barkCo = null; }
            int token = u.ShowLine(speaker, text);
            yield return new WaitForSeconds(seconds > 0f ? seconds : AutoTime(text));
            if (u != null && u._lineToken == token) u.HideLine();
        }

        /// <summary>Plays a short conversation: pairs of (speaker, line).</summary>
        public static IEnumerator Talk(params string[] speakerLinePairs)
        {
            for (int i = 0; i + 1 < speakerLinePairs.Length; i += 2)
                yield return Say(speakerLinePairs[i], speakerLinePairs[i + 1]);
        }

        /// <summary>A line that does not block (talk-while-walking). Replaces whatever bark is showing.</summary>
        public static void Bark(string speaker, string text, float seconds = -1f)
        {
            var u = I;
            if (u._barkCo != null) u.StopCoroutine(u._barkCo);
            u._barkCo = u.StartCoroutine(u.BarkRoutine(speaker, text, seconds > 0f ? seconds : AutoTime(text)));
        }

        IEnumerator BarkRoutine(string speaker, string text, float seconds)
        {
            int token = ShowLine(speaker, text);
            yield return new WaitForSeconds(seconds);
            if (_lineToken == token) HideLine();
            _barkCo = null;
        }

        int ShowLine(string speaker, string text)
        {
            _lineToken++;
            bool thought = speaker == StoryNames.Player && text.StartsWith("(");
            _speaker.text = string.IsNullOrEmpty(speaker) ? "" : speaker.ToUpperInvariant();
            _line.text = thought ? "<i>" + text + "</i>" : text;
            _subPanel.gameObject.SetActive(true);
            return _lineToken;
        }

        void HideLine() { _subPanel.gameObject.SetActive(false); }

        /// <summary>A beat restarted under an open choice: close it (its coroutine is gone).</summary>
        public static void CancelChoice()
        {
            ChoiceOpen = false; OpenChoiceTitle = ""; DebugPick = -1;
            if (_i != null && _i._choicePanel != null) _i._choicePanel.gameObject.SetActive(false);
        }

        public static void ClearLines() { if (_i != null) { if (_i._barkCo != null) _i.StopCoroutine(_i._barkCo); _i._barkCo = null; _i.HideLine(); } }

        // ================================================================= choices
        public sealed class Option
        {
            public string text;
            public bool enabled = true;
            public string lockedHint;      // shown instead of the text when disabled ("" = hide the option)
        }

        public static Option Opt(string text) => new Option { text = text };
        public static Option Opt(string text, bool enabled, string lockedHint) => new Option { text = text, enabled = enabled, lockedHint = lockedHint };

        /// <summary>
        /// Opens a choice and waits for it. result gets the index into options. timeout &gt; 0: picks timeoutPick when it runs out.
        /// </summary>
        public static IEnumerator Choose(string title, Option[] options, Action<int> result, float timeout = 0f, int timeoutPick = -1)
        {
            var u = I;
            while (ChoiceOpen) yield return null;          // one choice at a time: a second one waits its turn instead of hiding the first
            ChoiceOpen = true;
            var shown = new List<int>();
            for (int i = 0; i < options.Length; i++)
                if (options[i].enabled || !string.IsNullOrEmpty(options[i].lockedHint)) shown.Add(i);
            u._choiceTitle.text = title ?? "";
            for (int r = 0; r < u._rows.Count; r++)
            {
                bool on = r < shown.Count;
                u._rowBg[r].gameObject.SetActive(on);
                if (!on) continue;
                var o = options[shown[r]];
                u._rows[r].text = o.enabled ? $"<color=#A580CA>{r + 1}</color>   {o.text}" : $"<color=#5E4F78>{r + 1}   {o.lockedHint}</color>";
            }
            u._choicePanel.rectTransform.sizeDelta = new Vector2(900f, 70f + shown.Count * 54f);
            u._choicePanel.gameObject.SetActive(true);
            Dormant.Audio.SceneAudioDirector.PlayUi();

            int sel = 0, picked = -1;
            while (sel < shown.Count && !options[shown[sel]].enabled) sel++;
            float t0 = Time.time;
            yield return null;
            OpenChoiceTitle = title ?? "";
            while (picked < 0)
            {
                if (Time.timeScale == 0f) { yield return null; continue; }
                if (DebugPick >= 0 && DebugPick < options.Length && options[DebugPick].enabled) { picked = DebugPick; DebugPick = -1; break; }
                var k = Keyboard.current; var g = Gamepad.current;
                for (int r = 0; r < shown.Count && r < 4; r++)
                {
                    bool key = k != null && (r == 0 ? k.digit1Key.wasPressedThisFrame : r == 1 ? k.digit2Key.wasPressedThisFrame : r == 2 ? k.digit3Key.wasPressedThisFrame : k.digit4Key.wasPressedThisFrame);
                    if (key && options[shown[r]].enabled) picked = shown[r];
                }
                if (g != null)
                {
                    if (g.dpad.down.wasPressedThisFrame) sel = Mathf.Min(shown.Count - 1, sel + 1);
                    if (g.dpad.up.wasPressedThisFrame) sel = Mathf.Max(0, sel - 1);
                    if (g.buttonSouth.wasPressedThisFrame && sel < shown.Count && options[shown[sel]].enabled) picked = shown[sel];
                    for (int r = 0; r < shown.Count; r++) u._rowBg[r].color = r == sel ? UIFactory.A(UIFactory.Violet, 0.75f) : UIFactory.A(UIFactory.Dusk, 0.6f);
                }
                if (timeout > 0f)
                {
                    float left = timeout - (Time.time - t0);
                    u._choiceTitle.text = $"{title}   <color=#8C78AA>{Mathf.CeilToInt(Mathf.Max(0f, left))}</color>";
                    if (left <= 0f && timeoutPick >= 0) picked = timeoutPick;
                }
                if (picked < 0) yield return null;
            }
            u._choicePanel.gameObject.SetActive(false);
            ChoiceOpen = false;
            OpenChoiceTitle = "";
            Dormant.Audio.SceneAudioDirector.PlayUi();
            result?.Invoke(picked);
        }

        // ================================================================= building
        void Build()
        {
            var canvas = UIFactory.CreateCanvas("StoryCanvas", 45);
            canvas.transform.SetParent(transform, false);
            var root = canvas.transform;

            _objHead = MakeText(root, "ObjHead", "OBJECTIVE", 17, new Color(0.65f, 0.5f, 0.8f, 0.9f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(1100f, 30f), false);
            _obj = MakeText(root, "Objective", "", 25, new Color(0.93f, 0.91f, 0.97f, 0.96f), new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(1200f, 40f), false);
            _objHead.enabled = false;

            _spell = MakeText(root, "Spell", "", 32, UIFactory.Lilac, new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(1500f, 60f), true);
            var c = _spell.color; c.a = 0f; _spell.color = c;

            _subPanel = UIFactory.Panel(root, "Subtitles", UIFactory.A(UIFactory.Void, 0.78f));
            UIFactory.Place(_subPanel.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(1300f, 118f));
            _subPanel.raycastTarget = false;
            var edge = _subPanel.gameObject.AddComponent<Outline>(); edge.effectColor = UIFactory.A(UIFactory.Lilac, 0.35f);
            _speaker = MakeText(_subPanel.transform, "Speaker", "", 21, UIFactory.Lilac, new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(1240f, 28f), true);
            _line = MakeText(_subPanel.transform, "Line", "", 27, UIFactory.TextColor, new Vector2(0.5f, 1f), new Vector2(0f, -42f), new Vector2(1240f, 70f), false);
            _line.horizontalOverflow = HorizontalWrapMode.Wrap;
            _subPanel.gameObject.SetActive(false);

            _choicePanel = UIFactory.Panel(root, "Choice", UIFactory.A(UIFactory.Night, 0.92f));
            UIFactory.Place(_choicePanel.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 290f), new Vector2(900f, 280f));
            _choicePanel.rectTransform.pivot = new Vector2(0.5f, 0f);
            var cedge = _choicePanel.gameObject.AddComponent<Outline>(); cedge.effectColor = UIFactory.A(UIFactory.Lilac, 0.5f);
            _choiceTitle = MakeText(_choicePanel.transform, "Title", "", 22, UIFactory.MutedText, new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(860f, 30f), false);
            for (int i = 0; i < 4; i++)
            {
                var bg = UIFactory.Panel(_choicePanel.transform, "Row" + i, UIFactory.A(UIFactory.Dusk, 0.6f));
                UIFactory.Place(bg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -54f - i * 54f), new Vector2(860f, 46f));
                bg.rectTransform.pivot = new Vector2(0.5f, 1f);
                var t = MakeText(bg.transform, "Text", "", 24, UIFactory.TextColor, new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(820f, 40f), false);
                t.alignment = TextAnchor.MiddleLeft; t.rectTransform.pivot = new Vector2(0f, 0.5f);
                _rows.Add(t); _rowBg.Add(bg);
            }
            _choicePanel.gameObject.SetActive(false);

            _eye = MakeText(root, "Eye", "", 22, UIFactory.Lilac, new Vector2(0.5f, 1f), new Vector2(0f, -118f), new Vector2(400f, 30f), true);
            _eye.gameObject.SetActive(false);
            _meterBg = UIFactory.Panel(root, "Meter", UIFactory.A(UIFactory.Void, 0.85f));
            UIFactory.Place(_meterBg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -160f), new Vector2(520f, 22f));
            var mo = _meterBg.gameObject.AddComponent<Outline>(); mo.effectColor = UIFactory.A(UIFactory.Lilac, 0.6f);
            _meterFill = UIFactory.Panel(_meterBg.transform, "Fill", UIFactory.Lilac);
            var fr = UIFactory.Stretch(_meterFill.rectTransform); fr.anchorMax = new Vector2(0f, 1f); fr.offsetMin = new Vector2(2f, 2f); fr.offsetMax = new Vector2(-2f, -2f);
            _meterLabel = MakeText(_meterBg.transform, "Label", "", 22, UIFactory.TextColor, new Vector2(0.5f, 1f), new Vector2(0f, 30f), new Vector2(700f, 30f), true);
            _meterBg.gameObject.SetActive(false);

            _bossBg = UIFactory.Panel(root, "BossBar", UIFactory.A(UIFactory.Void, 0.85f));
            UIFactory.Place(_bossBg.rectTransform, new Vector2(1f, 1f), new Vector2(-24f, -88f), new Vector2(600f, 14f));      // top right, like every other guardian
            var bo = _bossBg.gameObject.AddComponent<Outline>(); bo.effectColor = UIFactory.A(UIFactory.Lilac, 0.5f);
            _bossFill = UIFactory.Panel(_bossBg.transform, "Fill", UIFactory.Violet);
            var bf = UIFactory.Stretch(_bossFill.rectTransform); bf.anchorMax = new Vector2(1f, 1f); bf.offsetMin = new Vector2(2f, 2f); bf.offsetMax = new Vector2(-2f, -2f);
            _bossName = MakeText(_bossBg.transform, "Name", "", 24, UIFactory.TextColor, new Vector2(0.5f, 1f), new Vector2(0f, 24f), new Vector2(600f, 30f), true);
            _bossBg.gameObject.SetActive(false);

            _flash = UIFactory.Panel(root, "Flash", new Color(1f, 1f, 1f, 0f));
            UIFactory.Stretch(_flash.rectTransform); _flash.raycastTarget = false;
            _flash.gameObject.SetActive(false);
        }

        static Text MakeText(Transform parent, string name, string txt, int size, Color col, Vector2 anchor, Vector2 pos, Vector2 sz, bool display)
        {
            var t = display ? UIFactory.DisplayLabel(parent, txt, size, TextAnchor.MiddleCenter, col) : UIFactory.Label(parent, txt, size, TextAnchor.MiddleCenter, col);
            t.gameObject.name = name;
            UIFactory.Place(t.rectTransform, anchor, pos, sz);
            var sh = t.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
            return t;
        }

        static IEnumerator Fade(Text t, float a, float b, float d)
        {
            for (float k = 0f; k < 1f; k += Time.unscaledDeltaTime / d) { var c = t.color; c.a = Mathf.Lerp(a, b, k); t.color = c; yield return null; }
            var e = t.color; e.a = b; t.color = e;
        }
    }
}
