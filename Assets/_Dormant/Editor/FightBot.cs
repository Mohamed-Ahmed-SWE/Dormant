using System.Collections.Generic;
using Dormant.Combat;
using Dormant.Player;
using UnityEditor;
using UnityEngine;

namespace Dormant.EditorTools
{
    /// <summary>Test helper: plays a map by itself with the real controls (walk, lock on, swing), logs every fight and takes pictures. Editor only.</summary>
    public static class FightBot
    {
        public static string Run(string folder, Vector3 above, float seconds, Vector3[] way, string weapon = "novice_blade")
        {
            var c = Object.FindAnyObjectByType<PlayerCombat>(); var P = c.transform; var inv = c.GetComponent<PlayerInventory>();
            if (!inv.HasWeapon) { inv.AddMemory(weapon, false); inv.Equip(weapon); }
            var cc = c.GetComponent<CharacterController>(); cc.enabled = false; Physics.Raycast(above, Vector3.down, out var hit, 400f); P.position = hit.point + Vector3.up * 0.2f; cc.enabled = true;
            var lk = c.GetComponent<PlayerLockOn>(); var inp = c.GetComponent<StarterAssets.StarterAssetsInputs>(); var H = c.GetComponent<Health>(); int own = H.Max, hurt = 0; H.Damaged += (a, s) => hurt += a; H.SetMax(400);
            var attack = typeof(PlayerCombat).GetMethod("StartAttack", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            string log = "own hp " + own + "\n"; var met = new Dictionary<Health, float>(); float t0 = Time.time, shot = 0f, moved = Time.time; int swings = 0, n = 0, step = 0; Vector3 last = P.position; EditorApplication.CallbackFunction f = null;
            f = () =>
            {
                if (!Application.isPlaying || P == null || Time.time - t0 > seconds) { EditorApplication.update -= f; System.IO.File.WriteAllText(folder + "bot.txt", log + "END hurt " + hurt + " swings " + swings + " step " + step); if (inp != null) inp.move = Vector2.zero; return; }
                string T() => (Time.time - t0).ToString("0.0");
                if (H.Current < 200) H.Heal(200);
                foreach (var k in new List<Health>(met.Keys)) if (k == null || k.IsDead) { log += T() + " DEAD " + (k ? k.name + " max " + k.Max : "?") + " in " + (Time.time - met[k]).ToString("0.0") + "s hurt " + hurt + "\n"; met.Remove(k); }
                LockOnTarget best = null; float bd = 11f;
                foreach (var l in LockOnTarget.All) if (l && l.IsValid && l.transform != P) { float d = Vector3.Distance(l.transform.position, P.position); if (d >= bd) continue; bool wall = Physics.Linecast(P.position + Vector3.up * 1.6f, l.transform.position + Vector3.up * 1.6f, out var w) && w.collider.GetComponentInParent<Health>() == null; if (!wall) { bd = d; best = l; } }
                Vector3 goal = best ? best.transform.position : way[Mathf.Min(step, way.Length - 1)];
                if (best) { var h = best.GetComponentInParent<Health>(); if (h && bd < 7f && !met.ContainsKey(h)) { met[h] = Time.time; log += T() + " meets " + h.name + " max " + h.Max + "\n"; } if (lk.Current == null && bd < 9f) lk.Acquire(); }
                var to = goal - P.position; to.y = 0f; if (!best && to.magnitude < 2f && step < way.Length - 1) step++;
                var loc = Quaternion.Inverse(Quaternion.Euler(0f, Camera.main.transform.eulerAngles.y, 0f)) * to.normalized; var body = best ? best.GetComponentInParent<CharacterController>() : null;
                bool close = best && to.magnitude < 1.8f + (body ? body.radius * body.transform.lossyScale.x : 0.4f);
                if ((P.position - last).magnitude > 0.7f || close) { last = P.position; moved = Time.time; }
                if (Time.time - moved > 2f) { loc = Quaternion.Euler(0f, 80f, 0f) * loc; if (Time.time - moved > 3f) moved = Time.time; }
                inp.move = close || to.magnitude < 1f ? Vector2.zero : new Vector2(loc.x, loc.z); inp.sprint = !best;
                if (close && c.CurrentState == PlayerCombat.State.Idle) attack.Invoke(c, new object[] { swings++ % 3 });
                if (Time.time > shot && n < 40) { shot = Time.time + (best ? 2.4f : 4f); GaitCheck.Shots(folder + "fb" + (n++).ToString("00"), 1, 0.1f, null); }
                System.IO.File.WriteAllText(folder + "bot.txt", log + "NOW " + T() + " hurt " + hurt + " swings " + swings + " pos " + P.position + " step " + step + " best " + (best ? best.name + " " + bd.ToString("0.0") : "-"));
            };
            EditorApplication.update += f; return "started at " + P.position;
        }

        /// <summary>One creature (or a pack) against a player who mostly walks and swings only now and then: shows and counts what the creature does by itself.</summary>
        public static string Arena(string folder, string tag, Dormant.Enemies.EnemyType type, int count, bool giant, float seconds)
        {
            var c = Object.FindAnyObjectByType<PlayerCombat>(); var P = c.transform; var H = c.GetComponent<Health>(); H.SetMax(400); var inp = c.GetComponent<StarterAssets.StarterAssetsInputs>(); var lk = c.GetComponent<PlayerLockOn>();
            var inv = c.GetComponent<PlayerInventory>(); if (!inv.HasWeapon) { inv.AddMemory("novice_blade", false); inv.Equip("novice_blade"); }
            foreach (var e in Object.FindObjectsByType<Dormant.Enemies.EnemyBrain>(FindObjectsSortMode.None)) if (Vector3.Distance(e.transform.position, P.position) < 60f) Object.Destroy(e.gameObject);
            var foes = new List<GameObject>();
            for (int i = 0; i < count; i++)
            {
                Vector3 at = P.position + P.forward * 8f + P.right * ((i - (count - 1) * 0.5f) * 2.5f); if (Physics.Raycast(at + Vector3.up * 30f, Vector3.down, out var g, 80f)) at = g.point;
                var f = Dormant.Enemies.CreatureVisuals.CreateEnemy(type, giant ? Dormant.Enemies.EnemyRank.Awakened : Dormant.Enemies.EnemyRank.Normal, at + Vector3.up * 0.1f, P.eulerAngles.y + 180f, 0f, null); foes.Add(f);
            }
            var moves = new Dictionary<string, int>(); string log = ""; H.Damaged += (a, s) => log += (Time.time).ToString("0.0") + " hit " + a + " by " + (s ? s.name + ":" + (s.GetComponent<Dormant.Enemies.BeastMoves>() ? s.GetComponent<Dormant.Enemies.BeastMoves>().MoveName : "") : "?") + "\n";
            var attack = typeof(PlayerCombat).GetMethod("StartAttack", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            float t0 = Time.time, swing = Time.time + 3f; bool started = false; var busy = new HashSet<GameObject>(); float circling = 0f, frames = 0f; EditorApplication.CallbackFunction fn = null;
            fn = () =>
            {
                if (!Application.isPlaying || P == null || Time.time - t0 > seconds)
                {
                    EditorApplication.update -= fn; string m = ""; foreach (var k in moves) m += k.Key + " x" + k.Value + ", "; System.IO.File.WriteAllText(folder + tag + ".txt", type + " x" + count + (giant ? " GIANT" : "") + ": " + m + " moving " + (100f * circling / Mathf.Max(1f, frames)).ToString("0") + "%\n" + log);
                    if (inp != null) inp.move = Vector2.zero; foreach (var f in foes) if (f) Object.Destroy(f); return;
                }
                if (!started)
                {
                    started = true; foreach (var f in foes) { var b = f.GetComponent<Dormant.Enemies.EnemyBrain>(); if (giant) b.ConfigureForBoss(6, 1.5f, 1.55f, 0.9f); b.Provoke(P.gameObject); }
                    GaitCheck.Shots(folder + tag, Mathf.RoundToInt(seconds / 0.42f), 0.42f, null, () => { var f = foes.Find(x => x); Vector3 b = f ? f.transform.position : P.position + P.forward, mid = (P.position + b) * 0.5f, side = Vector3.Cross(Vector3.up, (b - P.position).normalized); float away = Mathf.Max(6f, Vector3.Distance(P.position, b) * 1.2f + 3f) * (giant ? 1.4f : 1f); var at = mid + side * away + Vector3.up * 2f; return new Pose(at, Quaternion.LookRotation(mid + Vector3.up * 0.9f - at)); }, 480, 270, 50f);
                }
                foreach (var f in foes)
                {
                    if (!f) continue; var b = f.GetComponent<Dormant.Enemies.BeastMoves>(); frames++; var v = f.GetComponent<CharacterController>().velocity; v.y = 0f; if (v.magnitude > 0.4f) circling++;
                    if (b && b.Busy) { if (busy.Add(f)) { moves.TryGetValue(b.MoveName, out int n); moves[b.MoveName] = n + 1; } } else busy.Remove(f);
                }
                if (H.Current < 200) H.Heal(200);
                inp.move = Mathf.Sin(Time.time * 0.9f) > 0.3f ? new Vector2(Mathf.Sin(Time.time * 0.5f) > 0f ? 1f : -1f, 0.2f) : Vector2.zero;
                if (Time.time > swing && c.CurrentState == PlayerCombat.State.Idle) { swing = Time.time + 2.2f; attack.Invoke(c, new object[] { 0 }); }
            };
            EditorApplication.update += fn; return "arena " + type;
        }
    }
}
