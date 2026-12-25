using System.Collections.Generic;
using UnityEngine;

namespace Dormant.Story
{
    /// <summary>
    /// Editor-only test pilot for the story: answers choices from a queue, walks to and uses whatever the story offers,
    /// fights larvae for you and mashes the push meter. Keeps the player alive if <see cref="God"/> is on.
    /// Start it from code: StoryAutoPilot.Begin("0,1,2", true). Stop with StoryAutoPilot.End().
    /// Never present in a build.
    /// </summary>
    public sealed class StoryAutoPilot : MonoBehaviour
    {
        public static bool Active => _i != null && _i.enabled;
        public static bool God;
        public static int DefaultPick;
        public static readonly List<string> Log = new List<string>();

        static StoryAutoPilot _i;
        readonly Queue<int> _picks = new Queue<int>();
        float _next, _pickedAt;
        string _lastTitle; int _lastPick;
        public string skipPrefix = "Talk to";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _i = null; God = false; DefaultPick = 0; Log.Clear(); Path.Clear(); }

        public static void Begin(string picks, bool god)
        {
            if (!Application.isEditor) return;
            if (_i == null) _i = new GameObject("StoryAutoPilot").AddComponent<StoryAutoPilot>();
            _i.enabled = true;
            _i._picks.Clear();
            if (!string.IsNullOrEmpty(picks))
                foreach (var p in picks.Split(',')) if (int.TryParse(p.Trim(), out int n)) _i._picks.Enqueue(n);
            God = god;
            Log.Clear();
            StoryDirector.BeatStarted -= OnBeat; StoryDirector.BeatStarted += OnBeat;
        }

        public static void End() { if (_i != null) Destroy(_i.gameObject); _i = null; God = false; StoryDirector.BeatStarted -= OnBeat; }

        static void OnBeat(string id) => Log.Add("beat " + id + " t=" + Time.time.ToString("F0"));

        /// <summary>Test walking: the pilot really walks the player through these points (controller, slopes, steps) before anything else.</summary>
        public static readonly List<Vector3> Path = new List<Vector3>();
        bool _walking;

        /// <summary>The ground at (or just under) a point that has a sensible height - works under overhangs, never inside the terrain.</summary>
        static Vector3 Land(Vector3 p)
        {
            Vector3 top = StoryPoints.Ground(p);
            Vector3 below = StoryPoints.GroundBelow(p + Vector3.up * 2.5f);
            bool hit = below != p + Vector3.up * 2.5f;
            return hit && below.y < top.y - 0.5f && below.y > p.y - 6f ? below : top;
        }

        void Update()
        {
            var d = StoryDirector.Instance;
            if (d == null || d.Player == null) return;
            if (God && d.PlayerHealth != null) d.PlayerHealth.SetInvulnerable(1f);

            if (Path.Count > 0 && d.Tpc != null && !StoryUI.ChoiceOpen)
            {
                Vector3 to = Path[0] - d.Player.position; to.y = 0f;
                if (to.magnitude < 1.8f) { Log.Add("reached " + Path[0].ToString("F0") + " y=" + d.Player.position.y.ToString("F1")); Path.RemoveAt(0); }
                else
                {
                    _walking = true;
                    d.Tpc.ControlLocked = true;
                    d.Tpc.ForcedHorizontalVelocity = to.normalized * d.Tpc.MoveSpeed;
                    return;
                }
            }
            if (_walking && Path.Count == 0 && d.Tpc != null) { _walking = false; d.Tpc.ControlLocked = false; d.Tpc.ForcedHorizontalVelocity = Vector3.zero; }

            if (StoryUI.ChoiceOpen)
            {
                if (StoryUI.DebugPick >= 0 && Time.unscaledTime - _pickedAt > 1.5f) { StoryUI.DebugPick = (StoryUI.DebugPick + 1) % 4; Log.Add("pick refused, trying " + StoryUI.DebugPick); _pickedAt = Time.unscaledTime; }
                if (StoryUI.DebugPick < 0 && !string.IsNullOrEmpty(StoryUI.OpenChoiceTitle))
                {
                    _pickedAt = Time.unscaledTime;
                    StoryUI.DebugPick = _picks.Count > 0 ? _picks.Dequeue() : DefaultPick;
                    if (StoryUI.OpenChoiceTitle == _lastTitle) StoryUI.DebugPick = (_lastPick + 1) % 4;     // a looping choice: try the next answer
                    _lastTitle = StoryUI.OpenChoiceTitle; _lastPick = StoryUI.DebugPick;
                    Log.Add("choice '" + StoryUI.OpenChoiceTitle + "' -> " + StoryUI.DebugPick);
                }
                return;
            }
            if (Time.time < _next) return;
            _next = Time.time + 0.6f;

            // fight: chip at the nearest free larva
            LarvaBrain near = null; float best = 9f;
            foreach (var l in FindObjectsByType<LarvaBrain>(FindObjectsSortMode.None))
            {
                if (l.Dead || l.Held) continue;
                float dist = (l.transform.position - d.Player.position).magnitude;
                if (dist < best) { best = dist; near = l; }
            }
            if (near != null && !near.CanBeStrangled) { near.Health.TakeDamage(6, d.Player.gameObject); return; }
            foreach (var w in FindObjectsByType<Dormant.Enemies.EnemyBrain>(FindObjectsSortMode.None))
            {
                var wh = w.GetComponent<Dormant.Combat.Health>();
                if (wh != null && !wh.IsDead && (w.transform.position - d.Player.position).magnitude < 12f) { wh.TakeDamage(8, d.Player.gameObject); return; }
            }
            foreach (var kb in FindObjectsByType<KingBrain>(FindObjectsSortMode.None))
                if (kb.boss && !kb.Broken && kb.Health != null && (kb.transform.position - d.Player.position).magnitude < 16f) { kb.Health.TakeDamage(18, d.Player.gameObject); return; }
            foreach (var duel in FindObjectsByType<DuelBrain>(FindObjectsSortMode.None))
                if (!duel.Dead && !duel.Held && (duel.transform.position - d.Player.position).magnitude < 12f) { duel.Health.TakeDamage(10, d.Player.gameObject); return; }

            // use whatever the story offers (closest first), walking over if needed
            if (StoryInteractor.Blocked || d.ControlHeld) return;
            StoryInteractable pick = null; float pd = float.MaxValue;
            foreach (var i in StoryInteractable.All)
            {
                if (i == null || !i.isActiveAndEnabled) continue;
                if (!string.IsNullOrEmpty(skipPrefix) && i.prompt.StartsWith(skipPrefix)) continue;
                if (i.available != null && !i.available()) continue;
                if ((i.Point - d.Player.position).magnitude > 60f) continue;
                float dist = (i.Point - d.Player.position).magnitude - i.priority * 5f;
                if (dist < pd) { pd = dist; pick = i; }
            }
            if (pick == null)
            {
                // nothing to use: walk (teleport) toward where the story is waiting
                var goal = StoryDirector.Goal;
                if (goal.HasValue && d.FlatDistance(goal.Value) > 2f)
                {
                    Vector3 to = d.Player.position + Vector3.ClampMagnitude(goal.Value - d.Player.position, 12f);
                    d.Teleport(Land(to), Mathf.Atan2(goal.Value.x - to.x, goal.Value.z - to.z) * Mathf.Rad2Deg);
                    Log.Add("goto " + goal.Value.ToString("F0"));
                }
                return;
            }
            if ((pick.Point - d.Player.position).magnitude > pick.radius && pick.gameObject != d.Player.gameObject)
            {
                Vector3 to = pick.Point + (d.Player.position - pick.Point).normalized * Mathf.Min(1.2f, pick.radius * 0.5f);
                to.y = pick.Point.y;
                d.Teleport(Land(to), d.Player.eulerAngles.y);
                return;
            }
            Log.Add("use '" + pick.prompt + "' t=" + Time.time.ToString("F0"));
            pick.onUse?.Invoke();
        }
    }
}
