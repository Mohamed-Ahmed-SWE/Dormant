using System;
using System.Collections;
using System.Collections.Generic;
using Dormant.Combat;
using Dormant.Enemies;
using Dormant.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Dormant.World
{
    /// <summary>
    /// The story spine of the game: a short chain of objectives per chapter (shown top-centre) plus Nael's inner voice at the
    /// key moments. It is created automatically when a story scene loads, so no scene needs editing.
    /// Chapter 1 = WinterMountain, Chapter 2 = ForgottenShore, Chapter 3 = DarkCity.
    /// </summary>
    public sealed class ObjectiveTracker : MonoBehaviour
    {
        sealed class Step
        {
            public string objective;            // text shown under "OBJECTIVE" ("{n}" = enemies still alive)
            public Func<bool> done;             // when true, the step is complete and the next begins
            public string[] lines;              // spoken/thought lines shown when the step BEGINS
        }

        readonly List<Step> _steps = new List<Step>();
        int _i = -1;
        Text _text, _head;
        float _sceneTime, _nextPoll;
        bool _bossUp, _bossDown;
        int _ups, _downs;
        Transform _player;
        int _alive;
        Coroutine _speech;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded -= OnLoaded; SceneManager.sceneLoaded += OnLoaded;
            OnLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        static void OnLoaded(Scene s, LoadSceneMode m)
        {
            if (s.name != "WinterMountain" && s.name != "ForgottenShore" && s.name != "DarkCity") return;
            if (Dormant.Story.StoryDirector.WantsStory(s)) return;      // the First Nightmare's story has its own objectives
            if (FindAnyObjectByType<ObjectiveTracker>() != null) return;
            new GameObject("ObjectiveTracker").AddComponent<ObjectiveTracker>();
        }

        void OnEnable() { BossEncounter.BossSpawned += OnBossSpawned; BossEncounter.BossDefeated += OnBossDefeated; }
        void OnDisable() { BossEncounter.BossSpawned -= OnBossSpawned; BossEncounter.BossDefeated -= OnBossDefeated; }
        void OnBossSpawned(GameObject g) { _bossUp = true; _ups++; }
        void OnBossDefeated() { _bossDown = true; _downs++; }

        void Start()
        {
            BuildUi();
            StartCoroutine(ChapterVoice());
            switch (SceneManager.GetActiveScene().name)
            {
                case "WinterMountain": ChapterOne(); break;
                case "ForgottenShore": ChapterTwo(); break;
                default: ChapterThree(); break;
            }
            Advance();
        }

        // ------------------------------------------------------------------ chapters

        void ChapterOne()
        {
            _steps.Add(new Step { objective = "Find out where you are", done = () => _sceneTime > 9f,
                lines = new[] { "Nael: \"...Where am I? I can't remember anything.\"", "Nael: \"Cold... and silent. Only a pale light, calling me.\"" } });
            _steps.Add(new Step { objective = "Follow the cold light", done = () => EnemyWithin(28f),
                lines = new string[0] });
            _steps.Add(new Step { objective = "Defeat the creatures in your path  ({n} left)", done = () => _bossUp,
                lines = new[] { "Nael: \"Something is moving out there. I have to fight it.\"" } });
            _steps.Add(new Step { objective = "Defeat the Mountain King", done = () => _bossDown,
                lines = new[] { "Nael: \"This thing guards the way forward.\"" } });
            _steps.Add(new Step { objective = "Step through the gate", done = () => false,
                lines = new[] { "Nael: \"A gate... Why was I the one chosen?\"" } });
        }

        void ChapterTwo()
        {
            _steps.Add(new Step { objective = "Follow the cold light along the shore", done = () => EnemyWithin(28f),
                lines = new[] { "Nael: \"Another place. A black sea, and the same cold light.\"", "Nael: \"So this is how it works. One nightmare after another.\"" } });
            _steps.Add(new Step { objective = "Climb to the broken castle  ({n} left)", done = () => _bossUp || BossEncounter.GateOpen,
                lines = new[] { "Nael: \"Bells... the hounds hunt by sound. And those shells are armour.\"" } });
            _steps.Add(new Step { objective = "Defeat the Tide-Bound Hound", done = () => BossEncounter.GateOpen,
                lines = new[] { "Nael: \"A pack. And the big one hasn't moved from that gate in a hundred years.\"" } });
            _steps.Add(new Step { objective = "Enter the broken castle", done = () => BossIsUp(),
                lines = new[] { "Nael: \"So what was it keeping inside?\"" } });
            _steps.Add(new Step { objective = "Defeat the Drowned Carapace", done = () => _bossDown && _ups == _downs,
                lines = new[] { "Nael: \"It wasn't guarding the castle. It was keeping THAT locked in.\"" } });
            _steps.Add(new Step { objective = "Enter the gate in the fog", done = () => false,
                lines = new[] { "Nael: \"The sea is calm now. The gate...\"", "Voice: \"...help... me...\"", "Nael: \"Did someone just speak?\"" } });
        }

        /// <summary>A second boss is up, or the first one this session when the wolf already fell in an earlier one.</summary>
        bool BossIsUp() => _ups > _downs;

        void ChapterThree()
        {
            _steps.Add(new Step { objective = "Follow the cold light down the main street", done = () => PlayerZ() > -78f,
                lines = new[] { "Nael: \"A city. Huge... and nobody left in it.\"", "Nael: \"Under that red moon, even the silence feels watched.\"" } });
            _steps.Add(new Step { objective = "Survive the silent streets  ({n} left)", done = () => PlayerZ() > -34f,
                lines = new[] { "Nael: \"The same creatures... but stronger. And these marks on the walls — I saw them in the chapel.\"" } });
            _steps.Add(new Step { objective = "Search the old house for traces", done = () => GlimpsePlayed("Slave_OldHouse"),
                lines = new[] { "Nael: \"Someone lived here. Someone who knew about the marks.\"" } });
            _steps.Add(new Step { objective = "Reach the central square", done = () => PlayerZ() > 96f,
                lines = new[] { "Nael: \"A prisoner... just like me? Then he's held somewhere close.\"", "Nael: \"The marks point toward the heart of the city.\"" } });
            _steps.Add(new Step { objective = "Break through the last pack  ({n} left)", done = () => _bossUp,
                lines = new[] { "Nael: \"The square. Everything here is guarding what's in the middle.\"" } });
            _steps.Add(new Step { objective = "Defeat The Bound Sovereign", done = () => _bossDown,
                lines = new[] { "Nael: \"Whatever is chained inside that creature... it's screaming.\"" } });
            _steps.Add(new Step { objective = "Enter the Cathedral gate", done = () => false,
                lines = new[] { "Nael: \"It's free... and gone. And a gate opened.\"", "Nael: \"Whatever waits beyond it, I won't stop now.\"" } });
        }

        // ------------------------------------------------------------------ conditions

        float PlayerZ() { var p = Player(); return p != null ? p.position.z : 0f; }
        Transform Player()
        {
            if (_player == null)
            {
                var c = FindAnyObjectByType<StarterAssets.ThirdPersonController>();
                if (c != null) _player = c.transform;
                else { var g = GameObject.FindWithTag("Player"); if (g != null) _player = g.transform; }
            }
            return _player;
        }

        bool EnemyWithin(float r)
        {
            var p = Player(); if (p == null) return false;
            foreach (var e in FindObjectsByType<EnemyBrain>(FindObjectsSortMode.None))
            {
                var h = e.GetComponent<Health>();
                if (h != null && !h.IsDead && (e.transform.position - p.position).sqrMagnitude < r * r) return true;
            }
            return false;
        }

        static bool GlimpsePlayed(string name)
        {
            var g = GameObject.Find(name);
            if (g == null) return true;                       // nothing to wait for
            var gl = g.GetComponent<SlaveGlimpse>();
            return gl == null || !gl.enabled;
        }

        void CountAlive()
        {
            _alive = 0;
            foreach (var e in FindObjectsByType<EnemyBrain>(FindObjectsSortMode.None))
            {
                var h = e.GetComponent<Health>();
                if (h != null && !h.IsDead && !e.name.Contains("SOVEREIGN") && !e.name.StartsWith("The ") ) _alive++;
            }
        }

        // ------------------------------------------------------------------ flow

        void Update()
        {
            _sceneTime += Time.deltaTime;
            if (Time.time < _nextPoll) return;
            _nextPoll = Time.time + 0.4f;
            if (_i < 0 || _i >= _steps.Count) return;
            CountAlive();
            RefreshText();
            if (_steps[_i].done()) Advance();
        }

        void Advance()
        {
            _i++;
            if (_i >= _steps.Count) { _i = _steps.Count - 1; return; }
            var s = _steps[_i];
            RefreshText();
            if (s.lines != null && s.lines.Length > 0)
            {
                if (_speech != null) StopCoroutine(_speech);
                _speech = StartCoroutine(Speak(s.lines));
            }
            if (_head != null) StartCoroutine(Flash());
        }

        void RefreshText()
        {
            if (_text == null || _i < 0 || _i >= _steps.Count) return;
            _text.text = _steps[_i].objective.Replace("{n}", _alive.ToString());
        }

        IEnumerator Speak(string[] lines)
        {
            yield return new WaitForSecondsRealtime(1.2f);
            var hud = FindAnyObjectByType<PlayerHUD>();
            foreach (var l in lines)
            {
                if (hud != null) hud.ShowRune(l, 3.4f);
                yield return new WaitForSecondsRealtime(4.6f);
            }
        }

        /// <summary>The narrator opens the chapter and speaks again when its boss appears.</summary>
        IEnumerator ChapterVoice()
        {
            string scene = SceneManager.GetActiveScene().name, a = null, b = null;
            if (scene == "ForgottenShore") { a = "shore1"; b = "shore2"; }
            else if (scene == "DarkCity") { a = "city1"; b = "city2"; }
            if (a == null) yield break;
            yield return new WaitForSeconds(2f);
            Dormant.Audio.GameAudio.Speak(a);
            while (!_bossUp) yield return null;
            yield return new WaitForSeconds(2.5f);
            Dormant.Audio.GameAudio.Speak(b);
        }

        IEnumerator Flash()
        {
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 1.4f)
            {
                float k = 1f - t;
                _text.transform.localScale = Vector3.one * (1f + 0.18f * k);
                yield return null;
            }
            _text.transform.localScale = Vector3.one;
        }

        void BuildUi()
        {
            var canvas = UIFactory.CreateCanvas("ObjectiveCanvas", 40);
            canvas.transform.SetParent(transform, false);
            _head = MakeText(canvas.transform, "Head", "OBJECTIVE", 17, new Color(0.65f, 0.5f, 0.8f, 0.9f), new Vector2(0f, -22f));
            _text = MakeText(canvas.transform, "Text", "", 25, new Color(0.93f, 0.91f, 0.97f, 0.96f), new Vector2(0f, -50f));
        }

        static Text MakeText(Transform parent, string name, string txt, int size, Color col, Vector2 pos)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Shadow));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f); rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(1100f, 36f);
            var t = go.GetComponent<Text>();
            t.font = UIFactory.BodyFont; t.fontSize = size; t.color = col; t.alignment = TextAnchor.UpperCenter; t.text = txt;
            t.raycastTarget = false;
            go.GetComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.8f);
            return t;
        }
    }
}
