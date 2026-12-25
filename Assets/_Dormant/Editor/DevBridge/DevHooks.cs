using Dormant.Duel;
using UnityEditor;
using UnityEngine;

namespace Dormant.EditorTools
{
    /// <summary>Static entry points for the dev bridge (`invoke DevHooks.Name`): start a practice match without clicking through the menu.</summary>
    public static class DevHooks
    {
        public static void SoloDusk() => LanSession.StartSolo("dusk_yard", 180, 30, 3, 3, "Tester");
        public static void SoloHollow() => LanSession.StartSolo("hollow_court", 180, 30, 3, 3, "Tester");
        public static void SoloBig() => LanSession.StartSolo("dusk_yard", 120, 30, 6, 7, "Tester");

        public static void HostHollow()
        {
            if (LanSession.Host("EditorHost")) LanSession.SetConfig("hollow_court", 120, 20, 2, 2);
        }

        public static void JoinFirstRoom()
        {
            var net = LanNet.Ensure();
            net.StartScan();
            EditorApplication.delayCall += () => { };
            var rooms = net.Rooms();
            if (rooms.Count > 0) LanSession.Join(rooms[0], "EditorJoiner");
            else Debug.Log("[Dormant] No LAN room found yet.");
        }

        public static void LanStart() => LanSession.StartMatch();

        /// <summary>Logs every fighter's position so the bridge can see whether the bots move.</summary>
        public static void Fighters()
        {
            var m = DuelMatch.Instance;
            var sb = new System.Text.StringBuilder($"[Dormant] FIGHTERS scale={Time.timeScale} paused={EditorApplication.isPaused} frame={Time.frameCount} t={Time.time:F1} dt={Time.deltaTime:F3}phase={(m != null ? m.CurrentPhase.ToString() : "none")} score={(m != null ? m.Score[0] + "-" + m.Score[1] : "-")} ");
            foreach (var a in Object.FindObjectsByType<TeamActor>(FindObjectsSortMode.None))
            {
                var p = a.transform.position;
                sb.Append($"{a.name}({(a.side == TeamSide.White ? 'W' : 'B')}:{p.x:F0},{p.z:F0}{(a.Alive ? "" : " dead")}) ");
            }
            var player = Object.FindAnyObjectByType<Dormant.Player.PlayerCombat>();
            if (player != null) sb.Append($"| player({player.transform.position.x:F1},{player.transform.position.z:F1})");
            Debug.Log(sb.ToString());
        }

        public static void LanReport()
        {
            Debug.Log($"[Dormant] LAN mode={LanSession.Mode} host={LanSession.IsHost} inRoom={LanSession.InRoom} roster={LanSession.Roster.Count} rooms={(LanNet.Instance != null ? LanNet.Instance.Rooms().Count : -1)} myId={LanSession.MyId}");
        }
    }
}
