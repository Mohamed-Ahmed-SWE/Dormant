using UnityEngine;

namespace Dormant.Audio
{
    public sealed class SceneAudioDirector : MonoBehaviour
    {
        [SerializeField] AudioClip ambientLoop;
        [SerializeField] AudioClip musicLoop;
        [SerializeField] AudioClip uiClick;
        [SerializeField, Range(0f, 1f)] float ambientVolume = 0.2f;
        [SerializeField, Range(0f, 1f)] float musicVolume = 0.16f;

        static SceneAudioDirector _current;
        static AudioClip _slashClip;
        static AudioClip _impactClip;
        static AudioClip _uiClip;
        AudioSource _effects;

        void Awake()
        {
            _current = this;
            // every map has its own music and air (Resources/Audio); the clips set in the scene are the fallback
            string scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name, music = null, air = null;
            switch (scene)
            {
                case "Title": music = "Mus_Title"; air = "Amb_Wind"; break;
                case "WinterMountain": music = "Mus_Winter"; air = "Amb_Wind"; break;
                case "ForgottenShore": music = "Mus_Shore"; air = "Amb_Wind"; break;
                case "DarkCity": music = "Mus_City"; air = "Amb_City"; break;
                case "DrownedChapel": music = "Mus_Shore"; air = "Amb_Cave"; break;
            }
            var m = music != null ? GameAudio.Clip(music) : null; var a = air != null ? GameAudio.Clip(air) : null;
            CreateLoop("Ambient", a != null ? a : ambientLoop, a != null ? 0.34f : ambientVolume, 1f);
            CreateLoop("Music", m != null ? m : musicLoop, m != null ? 0.42f : musicVolume, 1f);
            var b = m != null ? GameAudio.Clip("Mus_Boss") : null;
            if (b != null) { CreateLoop("BossMusic", b, 0.5f, 1f); _bossLoop = _loops.Count - 1; _loops[_bossLoop].Key.Stop(); }
            Dormant.World.BossEncounter.BossSpawned += OnBoss; Dormant.World.BossEncounter.BossDefeated += OnBossDown;

            _effects = gameObject.AddComponent<AudioSource>();
            _effects.playOnAwake = false;
            _effects.spatialBlend = 0f;
            _effects.volume = 0.6f;
            _effects.priority = 48;

            if (_slashClip == null) _slashClip = MakeNoiseClip("Sword_Swish", 0.18f, 0.38f, 0.12f);
            if (_impactClip == null) _impactClip = MakeImpactClip();
            _uiClip = uiClick != null ? uiClick : _slashClip;
        }

        readonly System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<AudioSource, float>> _loops =
            new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<AudioSource, float>>();

        int _bossLoop = -1; bool _bossUp; float _bossMix, _duck = 1f, _nextLook;

        void OnBoss(GameObject boss)
        {
            _bossUp = true; GameAudio.Play("BossSting", 0.9f, 0f);
            if (_bossLoop >= 0 && _loops[_bossLoop].Key != null) _loops[_bossLoop].Key.Play();
        }
        void OnBossDown() => _bossUp = false;

        /// <summary>Scenes without a director of their own (the title, the arenas) get one, so nothing is silent.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnLoaded; UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnLoaded;
            OnLoaded(default, default);
        }
        static void OnLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m)
        {
            if (FindAnyObjectByType<SceneAudioDirector>() == null) new GameObject("SceneAudioDirector").AddComponent<SceneAudioDirector>();
        }

        void Update()
        {
            float music = Dormant.Core.GameSettings.Music, dt = Time.unscaledDeltaTime;
            _bossMix = Mathf.MoveTowards(_bossMix, _bossUp ? 1f : 0f, dt / 2.5f);
            _duck = Mathf.MoveTowards(_duck, Dormant.UI.IntroFilm.Playing ? 0f : GameAudio.Speaking ? 0.45f : 1f, dt * 1.6f);       // the music steps back for a voice
            for (int i = 0; i < _loops.Count; i++)
            {
                var l = _loops[i]; if (l.Key == null) continue;
                float mix = i == _bossLoop ? _bossMix : i == 1 && _bossLoop >= 0 ? 1f - _bossMix : 1f;
                l.Key.volume = l.Value * music * mix * _duck;
            }
            if (Time.unscaledTime > _nextLook)
            {
                _nextLook = Time.unscaledTime + 1.5f;
                var p = FindAnyObjectByType<Dormant.Player.PlayerCombat>();
                if (p != null && p.GetComponent<PlayerFootsteps>() == null) p.gameObject.AddComponent<PlayerFootsteps>();
            }
            if (_effects != null) _effects.volume = 0.6f * Dormant.Core.GameSettings.Sfx;
        }

        void OnDestroy()
        {
            if (_current == this) _current = null;
            Dormant.World.BossEncounter.BossSpawned -= OnBoss; Dormant.World.BossEncounter.BossDefeated -= OnBossDown;
        }

        void CreateLoop(string objectName, AudioClip clip, float volume, float pitch)
        {
            if (clip == null) return;
            var source = new GameObject(objectName).AddComponent<AudioSource>();
            source.transform.SetParent(transform, false);
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = volume;
            _loops.Add(new System.Collections.Generic.KeyValuePair<AudioSource, float>(source, volume));
            source.pitch = pitch;
            source.priority = 64;
            source.Play();
        }

        public static void PlayUi()
        {
            if (GameAudio.Clip("UiClick") != null) GameAudio.Play("UiClick", 0.6f, 0.02f);
            else if (_current != null && _uiClip != null) _current._effects.PlayOneShot(_uiClip, 0.45f);
        }

        public static void PlaySlash()
        {
            if (GameAudio.Pick("Swish") != null) GameAudio.Play("Swish", 0.7f, 0.08f);
            else if (_current != null) _current._effects.PlayOneShot(_slashClip, 0.72f);
        }

        public static void PlayImpact(Vector3 position)
        {
            if (GameAudio.Pick("Flesh") != null) GameAudio.PlayAt("Flesh", position, 0.85f, 35f);
            else if (_impactClip != null) AudioSource.PlayClipAtPoint(_impactClip, position, 0.48f);
        }

        static AudioClip MakeNoiseClip(string name, float duration, float volume, float lowPass)
        {
            const int sampleRate = 22050;
            int count = Mathf.CeilToInt(sampleRate * duration);
            var samples = new float[count];
            float filtered = 0f;
            uint seed = 0xA341316Cu;
            for (int i = 0; i < count; i++)
            {
                seed = 1664525u * seed + 1013904223u;
                float noise = ((seed >> 8) / 8388607.5f) - 1f;
                filtered = Mathf.Lerp(filtered, noise, lowPass);
                float t = i / (float)(count - 1);
                float envelope = Mathf.Sin(Mathf.PI * t);
                samples[i] = filtered * envelope * volume;
            }
            return CreateClip(name, samples, sampleRate);
        }

        static AudioClip MakeImpactClip()
        {
            const int sampleRate = 22050;
            const float duration = 0.22f;
            int count = Mathf.CeilToInt(sampleRate * duration);
            var samples = new float[count];
            uint seed = 0xC8013EA4u;
            for (int i = 0; i < count; i++)
            {
                seed = 1664525u * seed + 1013904223u;
                float noise = ((seed >> 8) / 8388607.5f) - 1f;
                float t = i / (float)sampleRate;
                float envelope = Mathf.Exp(-t * 22f);
                float thump = Mathf.Sin(2f * Mathf.PI * 92f * t) * 0.72f;
                samples[i] = (thump + noise * 0.28f) * envelope * 0.7f;
            }
            return CreateClip("Sword_Impact", samples, sampleRate);
        }

        static AudioClip CreateClip(string name, float[] samples, int sampleRate)
        {
            var clip = AudioClip.Create(name, samples.Length, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
