using System.Collections.Generic;
using Dormant.Core;
using UnityEngine;

namespace Dormant.Audio
{
    /// <summary>
    /// One place for every sound file (Resources/Audio) and voice line (Resources/Voice). Clips that come in variants are called
    /// Name_0, Name_1 ...; Pick("Name") returns a random one and never the same twice in a row.
    /// </summary>
    public static class GameAudio
    {
        static readonly Dictionary<string, AudioClip> Clips = new Dictionary<string, AudioClip>();
        static readonly Dictionary<string, AudioClip[]> Sets = new Dictionary<string, AudioClip[]>();
        static readonly Dictionary<string, int> Last = new Dictionary<string, int>();
        static AudioSource _flat, _voice;

        /// <summary>While a voice line plays the music steps back (SceneAudioDirector reads this).</summary>
        public static bool Speaking => _voice != null && _voice.isPlaying;

        public static AudioClip Clip(string name)
        {
            if (!Clips.TryGetValue(name, out var c)) Clips[name] = c = Resources.Load<AudioClip>("Audio/" + name);
            return c;
        }

        public static AudioClip Pick(string name)
        {
            if (!Sets.TryGetValue(name, out var set))
            {
                var l = new List<AudioClip>();
                for (int i = 0; i < 8; i++) { var c = Resources.Load<AudioClip>("Audio/" + name + "_" + i); if (c == null) break; l.Add(c); }
                if (l.Count == 0) { var c = Clip(name); if (c != null) l.Add(c); }
                Sets[name] = set = l.ToArray();
            }
            if (set.Length == 0) return null;
            int k = Random.Range(0, set.Length);
            if (set.Length > 1 && Last.TryGetValue(name, out int p) && p == k) k = (k + 1) % set.Length;
            Last[name] = k;
            return set[k];
        }

        static AudioSource Source(ref AudioSource s, string name)
        {
            if (s != null) return s;
            var go = new GameObject(name); Object.DontDestroyOnLoad(go);
            s = go.AddComponent<AudioSource>(); s.playOnAwake = false; s.spatialBlend = 0f; s.priority = 32;
            return s;
        }

        /// <summary>A sound without a place in the world (the player's own swings, the UI).</summary>
        public static void Play(string name, float volume = 1f, float pitchSpread = 0.05f)
        {
            var c = Pick(name); if (c == null) return;
            var s = Source(ref _flat, "GameAudio"); s.pitch = 1f + Random.Range(-pitchSpread, pitchSpread);
            s.PlayOneShot(c, volume * GameSettings.Sfx);
        }

        public static void PlayAt(string name, Vector3 at, float volume = 1f, float range = 40f, float pitch = 1f)
        {
            var c = Pick(name); if (c == null) return;
            var go = new GameObject("Snd_" + name); go.transform.position = at;
            var s = go.AddComponent<AudioSource>(); s.clip = c; s.spatialBlend = 0.9f; s.minDistance = 3f; s.maxDistance = range; s.rolloffMode = AudioRolloffMode.Linear; s.dopplerLevel = 0f;
            s.volume = volume * GameSettings.Sfx; s.pitch = pitch * Random.Range(0.95f, 1.05f); s.Play();
            Object.Destroy(go, c.length / Mathf.Max(0.1f, s.pitch) + 0.1f);
        }

        /// <summary>Plays a voice file by its name (the narrator's lines). Returns its length, 0 when there is none.</summary>
        public static float Speak(string id, float volume = 1f)
        {
            var c = Resources.Load<AudioClip>("Voice/" + id); if (c == null) return 0f;
            var s = Source(ref _voice, "GameVoice"); s.Stop(); s.priority = 0; s.clip = c; s.volume = volume * GameSettings.Sfx; s.Play();
            return c.length;
        }
        public static void StopVoice() { if (_voice != null) _voice.Stop(); }

        /// <summary>The Spell reads its own rune lines aloud when a recording of that exact text exists.</summary>
        public static float SpeakText(string text) => Speak(Key(text), 0.8f);

        /// <summary>FNV-1a over the letters and digits only, so brackets and punctuation do not matter. Same as BlenderSource/Audio.</summary>
        public static string Key(string text)
        {
            uint h = 2166136261;
            foreach (char c in text.ToLowerInvariant()) if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9')) h = (h ^ c) * 16777619;
            return "v" + h.ToString("x8");
        }
    }
}
