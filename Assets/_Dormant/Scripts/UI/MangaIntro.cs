using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Dormant.UI
{
    /// <summary>
    /// The storyboard after a new name is chosen: how it all began, told in inked pages (Resources/Film/Story) with a narrator.
    /// Every page is a framed picture with a caption box and a slow camera move. Space / click = next page, Esc = skip all.
    /// </summary>
    public static class MangaIntro
    {
        struct Beat
        {
            public string picture, voice, text;
            public Vector2 from, to;            // the slow move across the picture, in pixels
            public float zoomFrom, zoomTo;
            public Beat(string picture, string text, float zoomFrom, float zoomTo, float x0 = 0f, float y0 = 0f, float x1 = 0f, float y1 = 0f)
            { this.picture = voice = picture; this.text = text; this.zoomFrom = zoomFrom; this.zoomTo = zoomTo; from = new Vector2(x0, y0); to = new Vector2(x1, y1); }
        }

        static readonly Color Bone = new Color(0.91f, 0.89f, 0.84f);

        public static IEnumerator Play(Transform canvas, string playerName)
        {
            var beats = new[]
            {
                new Beat("story1", "One night, people fell asleep... and did not wake.", 1.06f, 1.20f, 0f, -20f, 0f, 10f),
                new Beat("story2", "Those who died in that sleep came back as something else.", 1.24f, 1.08f, 60f, 20f, -30f, 0f),
                new Beat("story3", "The cities burned. No one knew what the curse was. No one was left to ask.", 1.08f, 1.20f, -30f, 0f, 20f, -20f),
                new Beat("story4", "Then a few sleepers opened their eyes... carrying powers that were born in the dark.", 1.05f, 1.22f),
                new Beat("story5", "The world called it the Spell. It gives. It takes. And it is always watching.", 1.30f, 1.06f, 0f, -60f, 0f, 0f),
                new Beat("story6", "Tonight... it has chosen you, " + playerName + ".", 1.06f, 1.16f),
                new Beat("story7", "You will wake in chains, on a mountain that eats men. Walk with the others. Watch the snow.\nAnd when the bells stop... run.", 1.20f, 1.07f, -70f, 10f, 30f, 0f),
            };

            var root = new GameObject("MangaIntro", typeof(RectTransform), typeof(Image));
            root.transform.SetParent(canvas, false);
            root.transform.SetAsLastSibling();
            UIFactory.Stretch(UIFactory.Rect(root));
            root.GetComponent<Image>().color = Color.black;

            var hint = UIFactory.Label(root.transform, "Space  -  next          Esc  -  skip", 20, TextAnchor.MiddleRight, UIFactory.MutedText);
            UIFactory.Place(UIFactory.Rect(hint.gameObject), new Vector2(1f, 0f), new Vector2(-40f, 24f), new Vector2(600f, 30f));
            hint.raycastTarget = false;

            bool skipAll = false;
            for (int i = 0; i < beats.Length && !skipAll; i++)
            {
                var b = beats[i];
                var tex = Resources.Load<Texture2D>("Film/Story/" + b.picture);
                // the page: a bone-white frame, a little tilted, the picture moving slowly behind it
                var frame = UIFactory.Panel(root.transform, "Page" + i, Bone);
                UIFactory.Place(UIFactory.Rect(frame.gameObject), new Vector2(0.5f, 0.5f), new Vector2(0f, 62f), new Vector2(1500f, 830f));
                frame.rectTransform.localRotation = Quaternion.Euler(0f, 0f, i % 2 == 0 ? -0.7f : 0.7f);
                var window = UIFactory.Panel(frame.transform, "Window", Color.black);
                var wr = UIFactory.Stretch(UIFactory.Rect(window.gameObject)); wr.offsetMin = new Vector2(9f, 9f); wr.offsetMax = new Vector2(-9f, -9f);
                window.gameObject.AddComponent<Mask>();                        // a stencil mask: it follows the tilt
                var go = new GameObject("Picture", typeof(RectTransform), typeof(RawImage)); go.transform.SetParent(window.transform, false);
                var pic = go.GetComponent<RawImage>(); pic.texture = tex; pic.raycastTarget = false; if (tex == null) pic.color = Color.black;
                pic.uvRect = new Rect(0.012f, 0.012f, 0.976f, 0.976f);
                UIFactory.Place(UIFactory.Rect(go), new Vector2(0.5f, 0.5f), b.from, new Vector2(1482f, 834f));

                var box = UIFactory.Panel(root.transform, "Caption", new Color(0.02f, 0.02f, 0.03f, 0.97f));
                UIFactory.Place(UIFactory.Rect(box.gameObject), new Vector2(0.5f, 0f), new Vector2(0f, 112f), new Vector2(1340f, 118f));
                var o = box.gameObject.AddComponent<Outline>();
                o.effectColor = UIFactory.A(Bone, 0.85f); o.effectDistance = new Vector2(2f, -2f);
                var cap = UIFactory.Label(box.transform, b.text, 34, TextAnchor.MiddleCenter, Bone);
                UIFactory.Stretch(UIFactory.Rect(cap.gameObject));
                cap.fontStyle = FontStyle.Italic;

                float voice = Dormant.Audio.GameAudio.Speak(b.voice);
                float hold = Mathf.Max(4.2f, voice + 0.5f), t = 0f;
                bool next = false;
                while (t < hold && !next)
                {
                    t += Time.unscaledDeltaTime;
                    float a = Mathf.Clamp01(t / 0.5f) * Mathf.Clamp01((hold - t) / 0.4f);
                    SetAlpha(frame.transform, a);
                    SetAlpha(box.transform, Mathf.Clamp01((t - 0.35f) / 0.4f) * a);
                    float k = Mathf.SmoothStep(0f, 1f, t / hold);
                    go.transform.localScale = Vector3.one * Mathf.Lerp(b.zoomFrom, b.zoomTo, k);
                    ((RectTransform)go.transform).anchoredPosition = Vector2.Lerp(b.from, b.to, k);
                    var kb = Keyboard.current; var mouse = Mouse.current; var pad = Gamepad.current;
                    if ((kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.startButton.wasPressedThisFrame)) { skipAll = true; next = true; }
                    else if (t > 0.3f && ((kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) ||
                             (mouse != null && mouse.leftButton.wasPressedThisFrame) || (pad != null && pad.buttonSouth.wasPressedThisFrame))) next = true;
                    yield return null;
                }
                Object.Destroy(frame.gameObject);
                Object.Destroy(box.gameObject);
            }
            Dormant.Audio.GameAudio.StopVoice();
            Object.Destroy(root);
        }

        static void SetAlpha(Transform t, float a)
        {
            var g = t.GetComponent<Graphic>();
            if (g != null) g.canvasRenderer.SetAlpha(a);
            foreach (Transform child in t) SetAlpha(child, a);
        }
    }
}
