using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Dormant.UI
{
    /// <summary>
    /// What you see when you die.
    ///   1. The world slows for a moment and the screen sinks into #080121.
    ///   2. "[ You have died. ]" in Lilac, the cause underneath, where you will rise, and (during the
    ///      First Nightmare) how many times you have fallen in it, since deaths lower the Spell's grade.
    ///   3. "Rise again" (Space / Enter / click / A). It also rises by itself after a while.
    ///   4. While the screen is fully dark the player is moved and healed; then it fades back in.
    /// Played by GameplayManager; runs on unscaled time.
    /// </summary>
    public static class DeathScreen
    {
        const float SlowMoTime = 0.7f;
        const float FadeIn = 0.9f;
        const float AutoRise = 9f;

        public static IEnumerator Play(string cause, string riseAt, int nightmareDeaths, Action respawn)
        {
            // 1. a moment of slow motion as you fall
            Time.timeScale = 0.3f;
            yield return new WaitForSecondsRealtime(SlowMoTime);
            Time.timeScale = 1f;

            var canvas = UIFactory.CreateCanvas("DeathScreen", 60);
            var root = canvas.transform;
            var group = canvas.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = true;

            var bg = UIFactory.Panel(root, "Backdrop", UIFactory.Void);
            UIFactory.Stretch(bg.rectTransform);
            bg.raycastTarget = true;

            // a soft violet bloom behind the words
            var glow = UIFactory.Panel(root, "Glow", UIFactory.A(UIFactory.Violet, 0.55f));
            glow.sprite = SoftGlow;                                            // a round glow that fades out on every side
            UIFactory.Place(glow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(1500f, 620f));

            var title = UIFactory.DisplayLabel(root, "[ You have died. ]", 76, TextAnchor.MiddleCenter, UIFactory.Lilac);
            UIFactory.Place(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 90f), new Vector2(1600f, 110f));
            var shadow = title.gameObject.AddComponent<Outline>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            shadow.effectDistance = new Vector2(3f, -3f);

            var div = UIFactory.Divider(root, 520f);
            UIFactory.Place(div, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(520f, 20f));

            var why = UIFactory.Label(root, cause, 30, TextAnchor.MiddleCenter, UIFactory.TextColor);
            UIFactory.Place(why.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -30f), new Vector2(1400f, 44f));

            string info = string.IsNullOrEmpty(riseAt) ? "You will rise where your journey began." : $"You will rise at {riseAt}.";
            if (nightmareDeaths > 0)
                info += (info.Length > 0 ? "     " : "") + $"Deaths in this Nightmare: {nightmareDeaths}";
            var details = UIFactory.Label(root, info, 24, TextAnchor.MiddleCenter, UIFactory.MutedText);
            UIFactory.Place(details.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -80f), new Vector2(1400f, 36f));

            bool rise = false;
            var button = UIFactory.GameButton(root, "Rise again", () => rise = true, new Vector2(340f, 72f), 30);
            UIFactory.Place((RectTransform)button.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -190f), new Vector2(340f, 72f));
            var buttonGroup = button.gameObject.AddComponent<CanvasGroup>();
            buttonGroup.alpha = 0f;
            buttonGroup.interactable = false;
            var hint = UIFactory.Label(root, "Space / Enter / A", 18, TextAnchor.MiddleCenter, UIFactory.MutedText);
            UIFactory.Place(hint.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -248f), new Vector2(600f, 26f));
            hint.color = UIFactory.A(UIFactory.MutedText, 0f);

            // 2. sink into the dark; the title drifts down a little as it appears
            Vector2 titleEnd = title.rectTransform.anchoredPosition;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / FadeIn)
            {
                float k = Mathf.SmoothStep(0f, 1f, t);
                group.alpha = k;
                title.rectTransform.anchoredPosition = titleEnd + Vector2.up * (24f * (1f - k));
                yield return null;
            }
            group.alpha = 1f;
            title.rectTransform.anchoredPosition = titleEnd;

            // 3. offer to rise
            yield return new WaitForSecondsRealtime(0.6f);
            UIFactory.EnsureEventSystem();
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.4f)
            {
                buttonGroup.alpha = t;
                hint.color = UIFactory.A(UIFactory.MutedText, t * 0.8f);
                yield return null;
            }
            buttonGroup.alpha = 1f;
            buttonGroup.interactable = true;

            float waited = 0f;
            while (!rise && waited < AutoRise)
            {
                if (ConfirmPressed()) rise = true;
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Dormant.Audio.SceneAudioDirector.PlayUi();

            // 4. move + heal behind the dark, then fade back to the world
            buttonGroup.interactable = false;
            respawn?.Invoke();
            yield return new WaitForSecondsRealtime(0.35f);
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.7f)
            {
                group.alpha = 1f - Mathf.SmoothStep(0f, 1f, t);
                yield return null;
            }
            UnityEngine.Object.Destroy(canvas.gameObject);
        }

        static Sprite _softGlow;
        static Sprite SoftGlow
        {
            get
            {
                if (_softGlow != null) return _softGlow;
                const int S = 128;
                var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[S * S];
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float dx = (x + 0.5f) / S * 2f - 1f, dy = (y + 0.5f) / S * 2f - 1f;
                        float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                        a = a * a;
                        px[y * S + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                    }
                tex.SetPixels32(px);
                tex.Apply();
                _softGlow = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
                return _softGlow;
            }
        }

        static bool ConfirmPressed()
        {
            var k = Keyboard.current;
            var g = Gamepad.current;
            return (k != null && (k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame)) ||
                   (g != null && g.buttonSouth.wasPressedThisFrame);
        }
    }
}
