using System.Collections;
using Dormant.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Dormant.UI
{
    /// <summary>
    /// The Spell's appraisal at the end of the First Nightmare, built in code like the rest of the UI.
    ///   1. The Spell speaks: the guardian is slain, the Nightmare ends.
    ///   2. Left panel: each category of the run fills in, then the grade letter stamps down.
    ///   3. Right panel: the awakened Aspect, its abilities and its Flaw (and a True Name on an S).
    ///   4. "Wake up": the player becomes a Sleeper and the screen goes black.
    /// Runs on unscaled time (the game is paused behind it). Space / Enter / click / A skips ahead.
    /// </summary>
    public static class AppraisalScreen
    {
        static Color Gold => UIFactory.Lilac;                                  // #A580CA (name kept)
        static readonly Color FlawRed = new Color(0.86f, 0.38f, 0.36f, 1f);

        public static IEnumerator Play(AppraisalResult result, string playerName)
        {
            UIFactory.EnsureEventSystem();
            var canvas = UIFactory.CreateCanvas("SpellAppraisal", 200);
            var root = canvas.transform;

            var black = UIFactory.Panel(root, "Backdrop", new Color(0f, 0f, 0f, 0f));
            UIFactory.Stretch(black.rectTransform);
            black.raycastTarget = true;
            yield return Fade(black, 0f, 1f, 1.2f);   // fully opaque: bright HDR pixels bleed through any transparency

            // ---- 1. The Spell speaks --------------------------------------------------------
            var voice = UIFactory.DisplayLabel(root, "", 40, TextAnchor.MiddleCenter, Gold);
            UIFactory.Place(voice.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600f, 300f));
            string[] intro =
            {
                "[ The Mountain King has fallen. ]",
                "[ Your First Nightmare is over. ]",
                "[ The Spell will now judge you... ]",
            };
            foreach (var line in intro)
            {
                voice.text = line;
                yield return FadeText(voice, 0f, 1f, 0.45f);
                yield return WaitOrSkip(1.6f);
                yield return FadeText(voice, 1f, 0f, 0.3f);
            }
            Object.Destroy(voice.gameObject);

            // ---- 2. Appraisal panel ------------------------------------------------------------
            var left = UIFactory.Framed(root, "AppraisalPanel", UIFactory.A(UIFactory.Night, 0.97f), UIStyle.GoldA(0.55f));
            UIFactory.Place(left.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-470f, 20f), new Vector2(700f, 760f));
            Header(left.transform, "APPRAISAL", -36f);
            var who = UIFactory.Label(left.transform, $"Aspirant {playerName}", 24, TextAnchor.MiddleCenter, UIFactory.MutedText);
            UIFactory.Place(who.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(620f, 34f));

            float y = -156f, step = Mathf.Min(78f, 520f / Mathf.Max(1, result.lines.Count));      // room for the verdict under the last row
            foreach (var line in result.lines)
            {
                yield return Row(left.transform, line, y);
                y -= step;
                yield return WaitOrSkip(0.25f);
            }

            var score = UIFactory.Label(left.transform, $"Judgement  <color=#A580CA>{result.percent}%</color>", 30, TextAnchor.MiddleCenter, UIFactory.TextColor);
            UIFactory.Place(score.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 46f), new Vector2(620f, 44f));
            yield return FadeText(score, 0f, 1f, 0.4f);

            // grade stamp, between the two panels' tops
            var gradeLabel = UIFactory.DisplayLabel(root, "GRADE", 24, TextAnchor.MiddleCenter, UIStyle.GoldA(0.9f));
            UIFactory.Place(gradeLabel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 150f), new Vector2(200f, 30f));
            var grade = UIFactory.DisplayLabel(root, result.grade, 170, TextAnchor.MiddleCenter, GradeColor(result.grade));
            UIFactory.Place(grade.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(220f, 200f));
            var glow = grade.gameObject.AddComponent<Outline>();
            glow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            glow.effectDistance = new Vector2(3f, -3f);
            yield return Stamp(grade.rectTransform, grade);
            Dormant.Audio.SceneAudioDirector.PlayUi();
            yield return WaitOrSkip(1.0f);

            // ---- 3. The Aspect -------------------------------------------------------------------
            var a = result.aspect;
            var right = UIFactory.Framed(root, "AspectPanel", UIFactory.A(UIFactory.Night, 0.97f), UIStyle.GoldA(0.55f));
            UIFactory.Place(right.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(470f, 20f), new Vector2(700f, 760f));
            var group = right.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            Header(right.transform, "ASPECT AWAKENED", -36f);

            var name = UIFactory.DisplayLabel(right.transform, $"[{a.name}]", 48, TextAnchor.MiddleCenter, Gold);
            UIFactory.Place(name.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -120f), new Vector2(640f, 64f));
            var rarity = UIFactory.Label(right.transform, $"Aspect Rank: {a.rank}", 24, TextAnchor.MiddleCenter, UIFactory.MutedText);
            UIFactory.Place(rarity.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(640f, 32f));
            var desc = UIFactory.Label(right.transform, $"<i>{a.description}</i>", 23, TextAnchor.UpperCenter, UIFactory.TextColor);
            UIFactory.Place(desc.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -212f), new Vector2(620f, 90f));

            var abilHeader = UIFactory.SectionHeader(right.transform, "Abilities", 620f);
            UIFactory.Place(abilHeader.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -320f), new Vector2(620f, 40f));
            float ay = -372f;
            for (int i = 0; i < a.abilities.Length; i++)
            {
                var ab = UIFactory.Label(right.transform, $"<color=#A580CA>[{a.abilities[i]}]</color>  {a.abilityText[i]}", 23, TextAnchor.UpperLeft, UIFactory.TextColor);
                UIFactory.Place(ab.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, ay), new Vector2(620f, 62f));
                ay -= 66f;
            }

            var flawHeader = UIFactory.SectionHeader(right.transform, "Flaw", 620f);
            flawHeader.color = FlawRed;
            UIFactory.Place(flawHeader.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, ay - 22f), new Vector2(620f, 40f));
            var flaw = UIFactory.Label(right.transform, $"<color=#DB615C>[{a.flaw}]</color>  {a.flawText}", 23, TextAnchor.UpperLeft, UIFactory.TextColor);
            UIFactory.Place(flaw.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, ay - 74f), new Vector2(620f, 62f));

            string extra = $"+{result.shardBonus} Soul Shards";
            if (!string.IsNullOrEmpty(result.trueName)) extra = $"True Name received: <color=#A580CA>[{result.trueName}]</color>     " + extra;
            var reward = UIFactory.Label(right.transform, extra, 24, TextAnchor.MiddleCenter, UIFactory.TextColor);
            UIFactory.Place(reward.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 46f), new Vector2(640f, 40f));

            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.7f) { group.alpha = t; yield return null; }
            group.alpha = 1f;

            // ---- 4. Wake up ------------------------------------------------------------------------
            bool woke = false;
            var wake = UIFactory.GameButton(root, "Wake up", () => woke = true, new Vector2(320f, 72f), 32);
            UIFactory.Place((RectTransform)wake.transform, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(320f, 72f));
            var hint = UIFactory.Label(root, "[Space]", 20, TextAnchor.MiddleCenter, UIFactory.MutedText);
            UIFactory.Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(200f, 26f));
            yield return null;
            while (!woke && !ConfirmPressed()) yield return null;
            Dormant.Audio.SceneAudioDirector.PlayUi();

            var cover = UIFactory.Panel(root, "Cover", new Color(0f, 0f, 0f, 0f));
            UIFactory.Stretch(cover.rectTransform);
            cover.raycastTarget = true;
            yield return Fade(cover, 0f, 1f, 0.9f);

            var final = UIFactory.DisplayLabel(root, "", 40, TextAnchor.MiddleCenter, Gold);
            UIFactory.Place(final.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600f, 300f));
            string[] outro =
            {
                $"[ Aspirant {playerName}... you have survived. ]",
                "[ You are now a Sleeper. ]",
                "[ Wake up. ]",
            };
            foreach (var line in outro)
            {
                final.text = line;
                yield return FadeText(final, 0f, 1f, 0.45f);
                yield return WaitOrSkip(1.4f);
                yield return FadeText(final, 1f, 0f, 0.3f);
            }
            // the canvas stays black until the scene changes
        }

        // ------------------------------------------------------------------

        static void Header(Transform parent, string text, float y)
        {
            var h = UIFactory.DisplayLabel(parent, UIFactory.Spaced(text, 8), 30, TextAnchor.MiddleCenter, Gold);
            UIFactory.Place(h.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(640f, 44f));
            var div = UIFactory.Divider(parent, 480f);
            UIFactory.Place(div, new Vector2(0.5f, 1f), new Vector2(0f, y - 34f), new Vector2(480f, 20f));
        }

        /// <summary>A category: label, value, and a bar that fills to its score.</summary>
        static IEnumerator Row(Transform parent, AppraisalResult.Line line, float y)
        {
            var label = UIFactory.Label(parent, line.label, 26, TextAnchor.MiddleLeft, UIFactory.TextColor);
            UIFactory.Place(label.rectTransform, new Vector2(0.5f, 1f), new Vector2(-10f, y), new Vector2(600f, 36f));
            var value = UIFactory.Label(parent, line.value, 26, TextAnchor.MiddleRight, line.counted ? Gold : UIFactory.MutedText);
            UIFactory.Place(value.rectTransform, new Vector2(0.5f, 1f), new Vector2(10f, y), new Vector2(600f, 36f));

            var fill = UIFactory.Bar(parent, "Score_" + line.label, new Vector2(0.5f, 1f), new Vector2(0f, y - 40f), new Vector2(620f, 14f),
                                     line.counted ? Color.Lerp(FlawRed, Gold, line.score) : UIFactory.Dusk, out _);
            var rt = fill.rectTransform;
            rt.anchorMax = new Vector2(0f, 1f);
            float target = line.counted ? Mathf.Max(0.02f, line.score) : 0f;
            yield return FadeText(label, 0f, 1f, 0.2f);
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.45f)
            {
                rt.anchorMax = new Vector2(Mathf.Lerp(0f, target, Mathf.SmoothStep(0f, 1f, t)), 1f);
                yield return null;
            }
            rt.anchorMax = new Vector2(target, 1f);
        }

        static Color GradeColor(string grade)
        {
            switch (grade)
            {
                case "S": return new Color(0.95f, 0.90f, 1f, 1f);             // almost white lilac
                case "A": return new Color(0.82f, 0.70f, 0.96f, 1f);
                case "B": return UIFactory.Lilac;
                case "C": return new Color(0.58f, 0.46f, 0.72f, 1f);
                default: return new Color(0.78f, 0.45f, 0.42f, 1f);
            }
        }

        static IEnumerator Stamp(RectTransform rt, Text text)
        {
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.35f)
            {
                float k = Mathf.SmoothStep(0f, 1f, t);
                rt.localScale = Vector3.one * Mathf.Lerp(2.4f, 1f, k);
                var c = text.color; c.a = k; text.color = c;
                yield return null;
            }
            rt.localScale = Vector3.one;
            var cc = text.color; cc.a = 1f; text.color = cc;
        }

        static bool ConfirmPressed()
        {
            var k = Keyboard.current;
            var g = Gamepad.current;
            return (k != null && (k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame)) ||
                   (g != null && g.buttonSouth.wasPressedThisFrame);
        }

        static bool SkipPressed() =>
            ConfirmPressed() || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);

        static IEnumerator WaitOrSkip(float seconds)
        {
            yield return null; // a press that ended the previous step must not also skip this one
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                if (SkipPressed()) yield break;
                yield return null;
            }
        }

        static IEnumerator Fade(Image img, float from, float to, float duration)
        {
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / duration)
            {
                var c = img.color; c.a = Mathf.Lerp(from, to, t); img.color = c;
                yield return null;
            }
            var e = img.color; e.a = to; img.color = e;
        }

        static IEnumerator FadeText(Text text, float from, float to, float duration)
        {
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / duration)
            {
                var c = text.color; c.a = Mathf.Lerp(from, to, t); text.color = c;
                yield return null;
            }
            var e = text.color; e.a = to; text.color = e;
        }
    }
}
