using System.Collections.Generic;
using System.Globalization;
using Dormant.Combat;
using UnityEngine;

namespace Dormant.Duel
{
    /// <summary>
    /// The network side of a LAN match, living in the arena scene. Everybody simulates their own body and tells the others about it:
    ///   S|x|y|z|yaw|vx|vz|alive   my position (15 times a second)
    ///   F|x|y|z                   I fired a shot that ended here (their puppet of me shows the tracer)
    ///   H|target|damage           my bullet hit this player (their own game applies the damage)
    ///   K|killer|victim           I died (everybody scores it)
    ///   L|id                      the host: that player's connection dropped
    /// </summary>
    public sealed class LanMatch : MonoBehaviour
    {
        public static LanMatch Instance { get; private set; }

        readonly Dictionary<int, TeamActor> _puppets = new Dictionary<int, TeamActor>();
        Transform _local;
        CharacterController _cc;
        Health _health;
        float _next;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public void Init(Dictionary<int, TeamActor> puppets, Transform local)
        {
            _puppets.Clear();
            foreach (var pair in puppets) _puppets[pair.Key] = pair.Value;
            _local = local;
            if (local != null) { _cc = local.GetComponent<CharacterController>(); _health = local.GetComponent<Health>(); }
        }

        void OnEnable()
        {
            Instance = this;
            if (LanNet.Instance != null) LanNet.Instance.Received += OnMessage;
            LanSession.MemberLeft += OnLeft;
        }

        void OnDisable()
        {
            if (Instance == this) Instance = null;
            if (LanNet.Instance != null) LanNet.Instance.Received -= OnMessage;
            LanSession.MemberLeft -= OnLeft;
        }

        void Update()
        {
            if (_local == null || LanNet.Instance == null || !LanNet.Instance.Online || Time.time < _next) return;
            _next = Time.time + 0.066f;
            Vector3 p = _local.position;
            Vector3 v = _cc != null ? _cc.velocity : Vector3.zero;
            bool alive = _health == null || !_health.IsDead;
            LanNet.Instance.Send(string.Format(Inv, "S|{0:F2}|{1:F2}|{2:F2}|{3:F1}|{4:F2}|{5:F2}|{6}",
                p.x, p.y, p.z, _local.eulerAngles.y, v.x, v.z, alive ? 1 : 0));
        }

        /// <summary>Called by the player's gun for every shot, so the other machines can draw the tracer.</summary>
        public void SendShot(Vector3 end)
        {
            if (LanNet.Instance == null || !LanNet.Instance.Online) return;
            LanNet.Instance.Send(string.Format(Inv, "F|{0:F2}|{1:F2}|{2:F2}", end.x, end.y, end.z));
        }

        void OnMessage(int from, string payload)
        {
            var f = payload.Split('|');
            switch (f[0])
            {
                case "S":
                    if (f.Length >= 8 && _puppets.TryGetValue(from, out var puppet))
                        puppet.NetState(new Vector3(P(f[1]), P(f[2]), P(f[3])), P(f[4]), new Vector3(P(f[5]), 0f, P(f[6])), f[7] == "1");
                    break;
                case "F":
                    if (f.Length >= 4 && _puppets.TryGetValue(from, out var shooter)) shooter.NetShot(new Vector3(P(f[1]), P(f[2]), P(f[3])));
                    break;
                case "H":
                    if (f.Length >= 3 && int.TryParse(f[1], out int target) && target == LanSession.MyId && DuelMatch.Instance != null)
                        DuelMatch.Instance.NetHurtLocal(from, P(f[2]));
                    break;
                case "K":
                    if (f.Length >= 3 && DuelMatch.Instance != null && int.TryParse(f[1], out int killer) && int.TryParse(f[2], out int victim))
                        DuelMatch.Instance.NetKill(killer, victim);
                    break;
                case "L":
                    if (f.Length >= 2 && int.TryParse(f[1], out int gone)) OnLeft(gone);
                    break;
            }
        }

        void OnLeft(int id)
        {
            if (_puppets.TryGetValue(id, out var puppet) && puppet != null)
            {
                puppet.NetDie();
                puppet.gameObject.SetActive(false);
            }
            _puppets.Remove(id);
        }

        static float P(string s) => float.TryParse(s, NumberStyles.Float, Inv, out float v) ? v : 0f;
    }
}
