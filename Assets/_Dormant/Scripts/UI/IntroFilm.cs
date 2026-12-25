using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

namespace Dormant.UI
{
    /// <summary>
    /// The opening film (Resources/Film/DormantIntro). It plays once each time the game is started, before the title screen, and again from
    /// the "WATCH INTRO" line of the menu. Any key shows how to skip; Esc, Space, Enter or a gamepad's A / Start skips it.
    /// </summary>
    public sealed class IntroFilm : MonoBehaviour
    {
        static bool _shown;
        public static bool Playing { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _shown = false; Playing = false; }

        /// <summary>First visit of the title screen since the game was started: play the film. False when it was already shown.</summary>
        public static bool PlayOnce(Transform canvas)
        {
            if (_shown) return false;
            _shown = true; return Play(canvas);
        }

        public static bool Play(Transform canvas)
        {
            var clip = Resources.Load<VideoClip>("Film/DormantIntro");
            if (clip == null || Playing) return false;
            var root = new GameObject("IntroFilm", typeof(RectTransform), typeof(Image));
            root.transform.SetParent(canvas, false); root.transform.SetAsLastSibling();
            UIFactory.Stretch(UIFactory.Rect(root)); root.GetComponent<Image>().color = Color.black;
            root.AddComponent<IntroFilm>().StartCoroutine(root.GetComponent<IntroFilm>().Run(clip));
            return true;
        }

        IEnumerator Run(VideoClip clip)
        {
            Playing = true;
            var rt = new RenderTexture(1920, 1080, 0);
            var pic = new GameObject("Picture", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            pic.transform.SetParent(transform, false); UIFactory.Stretch(UIFactory.Rect(pic));
            var fit = pic.GetComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent; fit.aspectRatio = 16f / 9f;
            var raw = pic.GetComponent<RawImage>(); raw.texture = rt; raw.color = Color.black; raw.raycastTarget = false;
            var hint = UIFactory.Label(transform, "Space  -  skip", 22, TextAnchor.MiddleRight, UIFactory.MutedText);
            UIFactory.Place(UIFactory.Rect(hint.gameObject), new Vector2(1f, 0f), new Vector2(-40f, 26f), new Vector2(400f, 30f)); hint.raycastTarget = false;

            var sound = gameObject.AddComponent<AudioSource>(); sound.playOnAwake = false; sound.spatialBlend = 0f; sound.priority = 0;
            var v = gameObject.AddComponent<VideoPlayer>();
            v.playOnAwake = false; v.source = VideoSource.VideoClip; v.clip = clip; v.isLooping = false; v.renderMode = VideoRenderMode.RenderTexture; v.targetTexture = rt;
            v.audioOutputMode = VideoAudioOutputMode.AudioSource; v.controlledAudioTrackCount = 1; v.EnableAudioTrack(0, true); v.SetTargetAudioSource(0, sound); v.skipOnDrop = true;
            bool failed = false, ended = false; v.errorReceived += (p, m) => { failed = true; Debug.LogWarning("[IntroFilm] " + m); }; v.loopPointReached += p => ended = true;
            v.Prepare();
            for (float t = 0f; !v.isPrepared && !failed && t < 8f; t += Time.unscaledDeltaTime) yield return null;
            if (v.isPrepared && !failed)
            {
                v.Play(); raw.color = Color.white; float hintLeft = 4f, run = 0f; float limit = (float)clip.length + 3f;
                while (!ended && !failed && run < limit)
                {
                    run += Time.unscaledDeltaTime; hintLeft -= Time.unscaledDeltaTime;
                    var kb = Keyboard.current; var gp = Gamepad.current; var ms = Mouse.current;
                    if (run > 0.4f && ((kb != null && (kb.escapeKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) || (gp != null && (gp.buttonSouth.wasPressedThisFrame || gp.startButton.wasPressedThisFrame)))) break;
                    if ((kb != null && kb.anyKey.wasPressedThisFrame) || (ms != null && ms.leftButton.wasPressedThisFrame)) hintLeft = 3f;
                    hint.color = UIFactory.A(UIFactory.MutedText, Mathf.Clamp01(hintLeft));
                    yield return null;
                }
                for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.6f) { raw.color = Color.Lerp(Color.white, Color.black, t); sound.volume = 1f - t; yield return null; }
                v.Stop();
            }
            Playing = false;
            GetComponent<Image>().raycastTarget = false; raw.enabled = false; hint.enabled = false; var bg = GetComponent<Image>();
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.8f) { bg.color = new Color(0f, 0f, 0f, 1f - t); yield return null; }
            rt.Release(); Destroy(rt); Destroy(gameObject);
        }

        void OnDestroy() => Playing = false;
    }
}
