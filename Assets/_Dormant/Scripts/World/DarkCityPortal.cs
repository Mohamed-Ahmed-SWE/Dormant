using System.Collections;
using Dormant.UI;
using UnityEngine;

namespace Dormant.World
{
    /// <summary>
    /// The last gate of the Dark City. Hidden until The Bound Sovereign falls; then the swirl fades in over the cathedral door,
    /// the light rises and the Spell speaks for the first time.
    /// </summary>
    public class DarkCityPortal : MonoBehaviour
    {
        [SerializeField] Transform disc;
        [SerializeField] Light glow;
        bool _open;

        void Awake()
        {
            if (disc != null) disc.gameObject.SetActive(false);
            if (glow != null) glow.intensity = 0f;
            BossEncounter.BossDefeated += Open;
        }

        void OnDestroy() { BossEncounter.BossDefeated -= Open; }

        void Open() { if (!_open) StartCoroutine(Reveal()); }

        IEnumerator Reveal()
        {
            _open = true;
            yield return new WaitForSeconds(2.5f);
            if (disc != null) disc.gameObject.SetActive(true);
            for (float t = 0f; t < 1f; t += Time.deltaTime * 0.5f)
            {
                if (glow != null) glow.intensity = t * 7f;
                yield return null;
            }
            var hud = FindAnyObjectByType<PlayerHUD>();
            if (hud != null) hud.ShowRune("The Spell: \"You survived the Nightmare. But you were never meant to wake up.\"", 6f);
            Dormant.Audio.GameAudio.StopVoice();
            float first = Dormant.Audio.GameAudio.Speak("end1"); if (first > 0f) yield return new WaitForSeconds(first + 0.6f);
            Dormant.Audio.GameAudio.Speak("end2");
        }

        void Update()
        {
            if (_open && disc != null) disc.Rotate(0f, 0f, 22f * Time.deltaTime, Space.Self);
        }
    }
}
