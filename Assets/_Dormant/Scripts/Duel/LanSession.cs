using System;
using System.Collections.Generic;
using System.Text;
using Dormant.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Dormant.Duel
{
    public enum PlayMode { None, Solo, Lan }

    /// <summary>
    /// The room: who is in it, which team, which map, how long, how many players per team. The host owns the settings and the roster;
    /// everybody else mirrors them. Lobby messages: J(oin) T(eam) C(onfig) R(oster) GO X(refused) Q(uit).
    /// A fighter's team is decided here; <see cref="TeamArenaController"/> builds the match from this.
    /// </summary>
    public static class LanSession
    {
        public sealed class Player { public int id; public string name; public TeamSide team; }

        public static PlayMode Mode = PlayMode.None;      // None = the arena scene was opened directly (practice with the default bots)
        public static bool IsHost;
        public static bool InRoom;
        public static bool Started;
        public static string MyName = "Player";
        public static string RoomName = "Room";
        public static string MapId = "dusk_yard";
        public static int Seconds = 300;
        public static int KillLimit = 60;
        public static int WhiteSize = 4;
        public static int BlackSize = 4;
        public static readonly List<Player> Roster = new List<Player>();

        public static event Action Changed;
        public static event Action<string> Notice;
        public static event Action<int> MemberLeft;       // in a match: a player's connection dropped

        static bool _hooked;
        public static int MyId => LanNet.Instance != null ? LanNet.Instance.MyId : 0;
        public static int Capacity => WhiteSize + BlackSize;

        static void Hook()
        {
            var net = LanNet.Ensure();
            if (_hooked) return;
            _hooked = true;
            net.Received += OnMessage;
            net.PeerJoined += id => { if (IsHost) LanNet.Instance.SendTo(id, "W|" + id); };
            net.PeerLeft += OnPeerLeft;
            net.ConnectResult += ok =>
            {
                if (ok) { InRoom = true; LanNet.Instance.Send("J|" + Clean(MyName)); }
                else { Mode = PlayMode.None; Notice?.Invoke("Could not connect to the room."); }
            };
            net.HostLost += () => { if (Mode == PlayMode.Lan) { Notice?.Invoke("The host left the game."); LeaveToTitle(); } };
        }

        static string Clean(string s) => (s ?? "Player").Replace("|", "").Replace(":", "").Replace(";", "").Trim();

        /// <summary>No name typed (or "Player") becomes "Player N" by join order; a name already taken gets the number too.</summary>
        static string Numbered(string n)
        {
            n = Clean(n);
            int next = Roster.Count + 1;
            if (n.Length == 0 || n == "Player") return "Player " + next;
            foreach (var p in Roster) if (p.name == n) return n + " " + next;
            return n;
        }

        // ---------------------------------------------------------------------
        // Host / join / leave
        // ---------------------------------------------------------------------

        public static bool Host(string myName, string roomName = null)
        {
            Leave();
            Hook();
            Roster.Clear();
            MyName = Numbered(myName);
            string rn = Clean(roomName ?? "");
            if (rn.Length > 22) rn = rn.Substring(0, 22);
            RoomName = rn.Length > 0 ? rn : MyName + "'s Room";
            Mode = PlayMode.Lan; IsHost = true; Started = false;
            if (!LanNet.Ensure().StartHost(BeaconText))
            {
                Mode = PlayMode.None; IsHost = false;
                Notice?.Invoke("Could not open the room (the LAN port is busy or blocked).");
                return false;
            }
            Roster.Add(new Player { id = 0, name = MyName, team = TeamSide.White });
            InRoom = true;
            Changed?.Invoke();
            return true;
        }

        public static void Join(LanNet.Room room, string myName)
        {
            Leave();
            Hook();
            MyName = Clean(myName);
            Mode = PlayMode.Lan; IsHost = false; Started = false;
            Roster.Clear();
            LanNet.Ensure().Connect(room.address, room.port);
        }

        /// <summary>Leave the room (the host closing it tells everyone).</summary>
        public static void Leave()
        {
            if (LanNet.Instance != null)
            {
                if (IsHost && InRoom) LanNet.Instance.Send("Q");
                LanNet.Instance.Stop();
            }
            InRoom = false; IsHost = false; Started = false;
            Roster.Clear();
            Mode = PlayMode.None;
        }

        /// <summary>The practice lobby: you alone in the room, the rest of the teams are filled with bots when the match starts.</summary>
        public static void EnterSoloLobby(string myName)
        {
            Leave();
            Mode = PlayMode.Solo; MyName = Clean(myName); if (MyName.Length == 0) MyName = "Player 1";
            Roster.Add(new Player { id = 0, name = MyName, team = TeamSide.White });
            Changed?.Invoke();
        }

        public static void LeaveToTitle()
        {
            Leave();
            Mode = PlayMode.None;
            Time.timeScale = 1f;
            SceneManager.LoadScene("Title");
        }

        static string BeaconText() =>
            $"DORMANT1|{Clean(RoomName)}|{MapId}|{Roster.Count}|{Capacity}|{Seconds}|{KillLimit}|{LanNet.TcpPort}";

        // ---------------------------------------------------------------------
        // Settings (host)
        // ---------------------------------------------------------------------

        public static int CountOn(TeamSide side) { int n = 0; foreach (var p in Roster) if (p.team == side) n++; return n; }

        public static void SetConfig(string mapId, int seconds, int kills, int white, int black)
        {
            if (!IsHost && Mode == PlayMode.Lan) return;
            MapId = mapId; Seconds = seconds; KillLimit = kills;
            WhiteSize = Mathf.Clamp(white, Mathf.Max(1, CountOn(TeamSide.White)), 8);
            BlackSize = Mathf.Clamp(black, Mathf.Max(1, CountOn(TeamSide.Black)), 8);
            if (Mode == PlayMode.Lan && InRoom) Broadcast();
            Changed?.Invoke();
        }

        static void Broadcast()
        {
            var net = LanNet.Instance;
            if (net == null || !IsHost) return;
            net.Send($"C|{MapId}|{Seconds}|{KillLimit}|{WhiteSize}|{BlackSize}|{Clean(RoomName)}");
            var sb = new StringBuilder("R|");
            foreach (var p in Roster) sb.Append(p.id).Append(':').Append((int)p.team).Append(':').Append(p.name).Append(';');
            net.Send(sb.ToString());
        }

        /// <summary>Move yourself to a team if it has a free slot.</summary>
        public static void SetMyTeam(TeamSide side)
        {
            if (Mode == PlayMode.Solo) { ChangeTeam(0, side); return; }
            if (!InRoom) return;
            if (IsHost) { ChangeTeam(0, side); return; }
            LanNet.Instance.Send("T|" + (int)side);
        }

        static void ChangeTeam(int id, TeamSide side)
        {
            var p = Roster.Find(x => x.id == id);
            if (p == null || p.team == side) return;
            if (CountOn(side) >= (side == TeamSide.White ? WhiteSize : BlackSize)) return;
            p.team = side;
            Broadcast();
            Changed?.Invoke();
        }

        // ---------------------------------------------------------------------
        // Messages
        // ---------------------------------------------------------------------

        static void OnMessage(int from, string payload)
        {
            var f = payload.Split('|');
            if (IsHost)
            {
                switch (f[0])
                {
                    case "J":
                        if (Started) { LanNet.Instance.SendTo(from, "X|The match has already started."); LanNet.Instance.KickPeer(from); return; }
                        if (Roster.Count >= Capacity) { LanNet.Instance.SendTo(from, "X|The room is full."); LanNet.Instance.KickPeer(from); return; }
                        int white = CountOn(TeamSide.White), black = CountOn(TeamSide.Black);
                        bool whiteFree = white < WhiteSize, blackFree = black < BlackSize;
                        var team = whiteFree && (!blackFree || WhiteSize - white >= BlackSize - black) ? TeamSide.White : TeamSide.Black;
                        Roster.Add(new Player { id = from, name = Numbered(f.Length > 1 ? f[1] : ""), team = team });
                        Broadcast();
                        Changed?.Invoke();
                        break;
                    case "T":
                        if (f.Length > 1 && int.TryParse(f[1], out int t)) ChangeTeam(from, t == 0 ? TeamSide.White : TeamSide.Black);
                        break;
                }
                return;
            }

            switch (f[0])
            {
                case "C":
                    if (f.Length >= 7)
                    {
                        MapId = f[1]; Seconds = ToInt(f[2]); KillLimit = ToInt(f[3]); WhiteSize = ToInt(f[4]); BlackSize = ToInt(f[5]); RoomName = f[6];
                        Changed?.Invoke();
                    }
                    break;
                case "R":
                    Roster.Clear();
                    if (f.Length > 1)
                        foreach (var entry in f[1].Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                        {
                            var e = entry.Split(':');
                            if (e.Length >= 3) Roster.Add(new Player { id = ToInt(e[0]), team = ToInt(e[1]) == 0 ? TeamSide.White : TeamSide.Black, name = e[2] });
                        }
                    Changed?.Invoke();
                    break;
                case "GO": BeginMatch(); break;
                case "L": if (f.Length > 1) MemberLeft?.Invoke(ToInt(f[1])); break;
                case "X": Notice?.Invoke(f.Length > 1 ? f[1] : "Refused."); Leave(); Changed?.Invoke(); break;
                case "Q": Notice?.Invoke("The host closed the room."); Leave(); Changed?.Invoke(); break;
            }
        }

        static void OnPeerLeft(int id)
        {
            if (!IsHost) return;
            Roster.RemoveAll(p => p.id == id);
            if (!Started) Broadcast();
            else LanNet.Instance.Send("L|" + id);           // tell the other players in the match
            Changed?.Invoke();
            MemberLeft?.Invoke(id);
        }

        static int ToInt(string s) => int.TryParse(s, out int v) ? v : 0;

        // ---------------------------------------------------------------------
        // Start
        // ---------------------------------------------------------------------

        /// <summary>Host: everybody loads the map and the match begins.</summary>
        public static void StartMatch()
        {
            if (Mode == PlayMode.Lan)
            {
                if (!IsHost) return;
                LanNet.Instance.Send("GO");
            }
            BeginMatch();
        }

        public static void StartSolo(string mapId, int seconds, int kills, int white, int black, string myName)
        {
            Leave();
            Mode = PlayMode.Solo; MyName = Clean(myName); if (MyName.Length == 0) MyName = "Player 1";
            MapId = mapId; Seconds = seconds; KillLimit = kills; WhiteSize = white; BlackSize = black;
            Roster.Clear();
            Roster.Add(new Player { id = 0, name = MyName, team = TeamSide.White });
            BeginMatch();
        }

        static void BeginMatch()
        {
            Started = true;
            DuelMatch.MatchSeconds = Seconds;
            DuelMatch.KillLimit = KillLimit;
            var map = ArenaMaps.ById(MapId);
            GameSession.Begin(new SaveData { slot = -1, playerName = MyName, sceneName = map.scene });
            SceneManager.LoadScene(map.scene);
        }

        /// <summary>Place of a player in their team's list (spawn slot) and the size of that team.</summary>
        public static int SlotOf(Player p, out int teamCount)
        {
            int idx = 0; teamCount = 0;
            foreach (var q in Roster)
            {
                if (q.team != p.team) continue;
                if (q == p) idx = teamCount;
                teamCount++;
            }
            return idx;
        }
    }
}
