using System;
using System.Collections.Generic;
using System.Text;
using Dormant.Duel;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using PlayMode = Dormant.Duel.PlayMode;

namespace Dormant.UI
{
    /// <summary>
    /// The Team Battle menu (opened from the title screen's LAN badge): host a room, join a room found on the network (no IP typing),
    /// or practise alone against bots. The room screen has the map boxes (a thumbnail of each map), match time, kills to win and the
    /// size of each team (they may differ), and the players of each team.
    /// </summary>
    public sealed class LanLobbyUI : MonoBehaviour
    {
        enum Page { Menu, Browse, Room }

        static readonly int[] Times = { 120, 180, 300, 480, 600 };
        static readonly int[] Kills = { 10, 20, 30, 40, 60, 80, 100 };

        Page _page = Page.Menu;
        Transform _content;
        InputField _nameField, _roomField;
        string _notice = "";
        string _roomsKey = "";
        bool _joining;
        float _nextScan;
        Action _onClose;

        static Color Gold => UIFactory.RuneColor;   // theme accent
        static readonly Color WhiteCol = new Color(0.95f, 0.96f, 1f);
        static readonly Color BlackCol = new Color(0.62f, 0.72f, 0.92f);   // cold blue text for the Black team (readable on dark)
        static readonly Color Ember = new Color(0.647f, 0.502f, 0.792f, 1f);   // #A580CA (name kept)
        static readonly Color CardCol = new Color(0.035f, 0.05f, 0.078f, 0.94f);

        public static LanLobbyUI Open(Action onClose)
        {
            var go = new GameObject("LanLobby");
            var ui = go.AddComponent<LanLobbyUI>();
            ui._onClose = onClose;
            return ui;
        }

        void Awake()
        {
            UIFactory.EnsureEventSystem();
            var canvas = UIFactory.CreateCanvas("LanLobbyCanvas", 40);
            canvas.transform.SetParent(transform, false);
            var bg = UIFactory.Panel(canvas.transform, "Backdrop", new Color(0.012f, 0.018f, 0.03f, 1f));
            UIFactory.Stretch(UIFactory.Rect(bg.gameObject));
            var holder = new GameObject("Content", typeof(RectTransform));
            holder.transform.SetParent(canvas.transform, false);
            UIFactory.Stretch(UIFactory.Rect(holder));
            _content = holder.transform;

            LanNet.Ensure();
            LanSession.Changed += OnSessionChanged;
            LanSession.Notice += OnNotice;
            Rebuild();
        }

        void OnDestroy()
        {
            LanSession.Changed -= OnSessionChanged;
            LanSession.Notice -= OnNotice;
            if (LanNet.Instance != null) LanNet.Instance.StopScan();
        }

        void OnNotice(string text) { _notice = text; _joining = false; if (_page != Page.Menu && !LanSession.InRoom) _page = Page.Menu; Rebuild(); }

        void OnSessionChanged()
        {
            if (LanSession.InRoom && _page != Page.Room && LanSession.Mode == PlayMode.Lan && (LanSession.IsHost || LanSession.Roster.Count > 0))
            {
                _joining = false;
                _page = Page.Room;
                if (LanNet.Instance != null) LanNet.Instance.StopScan();
            }
            Rebuild();
        }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && !SettingsUI.OwnsEsc && !(_nameField != null && _nameField.isFocused) && !(_roomField != null && _roomField.isFocused)) Back();

            if (_page == Page.Browse && LanNet.Instance != null && Time.unscaledTime >= _nextScan)
            {
                _nextScan = Time.unscaledTime + 0.7f;
                var sb = new StringBuilder();
                foreach (var r in LanNet.Instance.Rooms()) sb.Append(r.Key).Append(r.players).Append(r.mapId).Append(r.seconds).Append(';');
                if (sb.ToString() != _roomsKey) { _roomsKey = sb.ToString(); Rebuild(); }
            }
        }

        // ---------------------------------------------------------------------
        // Navigation
        // ---------------------------------------------------------------------

        void Back()
        {
            _notice = "";
            if (_page == Page.Menu) { Close(); return; }
            if (_page == Page.Room) LanSession.Leave();
            if (LanNet.Instance != null) LanNet.Instance.StopScan();
            _joining = false;
            _page = Page.Menu;
            Rebuild();
        }

        void Close()
        {
            LanSession.Leave();
            _onClose?.Invoke();
            Destroy(gameObject);
        }

        string _typedName = "";

        /// <summary>The name the player typed (never a default). Empty until they write one.</summary>
        string MyName()
        {
            if (_nameField != null) _typedName = _nameField.text;
            string n = (_typedName ?? "").Replace("|", "").Replace(":", "").Replace(";", "").Trim();
            if (n.Length > 14) n = n.Substring(0, 14);
            _typedName = n;
            if (n.Length > 0) PlayerPrefs.SetString("lan_name", n);
            else n = PlayerPrefs.GetString("lan_name", "");
            return n;   // empty = the room gives you "Player 1", "Player 2" ... by join order
        }

        bool NeedName()
        {
            return false;   // a name is optional in LAN: no prompt every time
        }

        void Host()
        {
            if (NeedName()) return;
            _notice = "";
            string room = _roomField != null ? _roomField.text : PlayerPrefs.GetString("lan_room", "");
            PlayerPrefs.SetString("lan_room", room ?? "");
            if (LanSession.Host(MyName(), room)) { _page = Page.Room; Rebuild(); }
        }

        void Browse()
        {
            if (NeedName()) return;
            _notice = "";
            _page = Page.Browse;
            _roomsKey = "";
            LanNet.Ensure().StartScan();
            Rebuild();
        }

        void Solo()
        {
            if (NeedName()) return;
            _notice = "";
            LanSession.EnterSoloLobby(MyName());
            _page = Page.Room;
            Rebuild();
        }

        void JoinRoom(LanNet.Room room)
        {
            _joining = true;
            _notice = "Connecting...";
            LanSession.Join(room, MyName());
            Rebuild();
        }

        // ---------------------------------------------------------------------
        // Building the screen (rebuilt whenever something changes)
        // ---------------------------------------------------------------------

        void Rebuild()
        {
            if (_content == null) return;
            string keepName = _nameField != null ? _nameField.text : _typedName;
            foreach (Transform child in _content) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
            _nameField = null; _roomField = null;

            var title = UIFactory.DisplayLabel(_content, "TEAM BATTLE", 72, TextAnchor.MiddleCenter, Gold);
            UIFactory.Place(UIFactory.Rect(title.gameObject), new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(1400f, 100f));
            var sub = UIFactory.Label(_content, "White team  against  Black team", 26, TextAnchor.MiddleCenter, UIFactory.MutedText);
            UIFactory.Place(UIFactory.Rect(sub.gameObject), new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(1400f, 36f));

            if (!string.IsNullOrEmpty(_notice))
            {
                var n = UIFactory.Label(_content, _notice, 26, TextAnchor.MiddleCenter, new Color(1f, 0.55f, 0.5f));
                UIFactory.Place(UIFactory.Rect(n.gameObject), new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(1400f, 40f));
            }

            switch (_page)
            {
                case Page.Menu: BuildMenu(keepName); break;
                case Page.Browse: BuildBrowse(); break;
                default: BuildRoom(); break;
            }
        }

        Button Btn(string text, Vector2 anchor, Vector2 pos, Vector2 size, int font, UnityAction onClick, Transform parent = null)
        {
            var b = UIFactory.Button(parent != null ? parent : _content, text, onClick, size, font);
            UIFactory.Place(UIFactory.Rect(b.gameObject), anchor, pos, size);
            return b;
        }

        Text Lbl(string text, int size, TextAnchor align, Color color, Vector2 anchor, Vector2 pos, Vector2 sz, Transform parent = null)
        {
            var l = UIFactory.Label(parent != null ? parent : _content, text, size, align, color);
            UIFactory.Place(UIFactory.Rect(l.gameObject), anchor, pos, sz);
            return l;
        }

        // ----- menu -----

        void BuildMenu(string keepName)
        {
            var card = UIFactory.Panel(_content, "Card", new Color(0.035f, 0.05f, 0.078f, 1f));
            UIFactory.Place(UIFactory.Rect(card.gameObject), new Vector2(0.5f, 0.5f), new Vector2(0f, -22f), new Vector2(800f, 700f));
            card.raycastTarget = false;
            var frame = card.gameObject.AddComponent<Outline>();
            frame.effectColor = new Color(Gold.r, Gold.g, Gold.b, 0.5f);
            frame.effectDistance = new Vector2(2f, -2f);

            Lbl("YOUR NAME  (optional)", 20, TextAnchor.MiddleCenter, UIFactory.MutedText, new Vector2(0.5f, 0.5f), new Vector2(0f, 282f), new Vector2(600f, 30f));
            _nameField = UIFactory.InputField(_content, "Player 1", new Vector2(520f, 62f), 14);
            UIFactory.Place(UIFactory.Rect(_nameField.gameObject), new Vector2(0.5f, 0.5f), new Vector2(0f, 235f), new Vector2(520f, 62f));
            _nameField.text = string.IsNullOrEmpty(keepName) ? PlayerPrefs.GetString("lan_name", "") : keepName;

            Lbl("ROOM NAME  (when you host)", 20, TextAnchor.MiddleCenter, UIFactory.MutedText, new Vector2(0.5f, 0.5f), new Vector2(0f, 178f), new Vector2(600f, 30f));
            _roomField = UIFactory.InputField(_content, "Player 1's Room", new Vector2(520f, 62f), 22);
            UIFactory.Place(UIFactory.Rect(_roomField.gameObject), new Vector2(0.5f, 0.5f), new Vector2(0f, 131f), new Vector2(520f, 62f));
            _roomField.text = PlayerPrefs.GetString("lan_room", "");

            Btn("HOST A ROOM", new Vector2(0.5f, 0.5f), new Vector2(0f, 35f), new Vector2(620f, 90f), 36, Host);
            Btn("JOIN A ROOM", new Vector2(0.5f, 0.5f), new Vector2(0f, -70f), new Vector2(620f, 90f), 36, Browse);
            Btn("PRACTICE WITH BOTS", new Vector2(0.5f, 0.5f), new Vector2(0f, -175f), new Vector2(620f, 90f), 36, Solo);
            Btn("BACK", new Vector2(0.5f, 0.5f), new Vector2(0f, -300f), new Vector2(300f, 70f), 30, Back);
            Lbl("Host and players must be on the same Wi-Fi / network. Joining needs no IP address.", 20, TextAnchor.MiddleCenter, UIFactory.MutedText,
                new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(1400f, 34f));
        }

        // ----- browse -----

        void BuildBrowse()
        {
            Lbl("ROOMS ON YOUR NETWORK", 30, TextAnchor.MiddleCenter, Gold, new Vector2(0.5f, 1f), new Vector2(0f, -220f), new Vector2(1000f, 44f));
            var rooms = LanNet.Instance != null ? LanNet.Instance.Rooms() : new List<LanNet.Room>();
            if (rooms.Count == 0)
            {
                Lbl(_joining ? "Connecting..." : "Searching...  (ask your friend to open a room: HOST A ROOM)", 26, TextAnchor.MiddleCenter, UIFactory.MutedText,
                    new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(1200f, 40f));
            }
            for (int i = 0; i < Mathf.Min(rooms.Count, 6); i++)
            {
                var r = rooms[i];
                var map = ArenaMaps.ById(r.mapId);
                string text = $"{r.name}   \u00b7   {map.title}   \u00b7   {r.players}/{r.capacity}";
                var room = r;
                var b = Btn(text, new Vector2(0.5f, 0.5f), new Vector2(0f, 150f - i * 90f), new Vector2(1300f, 76f), 26, () => JoinRoom(room));
                b.interactable = !_joining && r.players < r.capacity;
            }
            Btn("BACK", new Vector2(0.5f, 0f), new Vector2(0f, 90f), new Vector2(300f, 70f), 30, Back);
        }

        // ----- room -----

        /// <summary>A framed dark card with a small heading, like the panels of a real lobby.</summary>
        RectTransform Card(string heading, Vector2 pos, Vector2 size)
        {
            var card = UIFactory.Panel(_content, "Card_" + heading, CardCol);
            card.raycastTarget = false;
            var rt = UIFactory.Rect(card.gameObject);
            UIFactory.Place(rt, new Vector2(0f, 1f), pos, size);
            var o = card.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(Gold.r, Gold.g, Gold.b, 0.35f);
            o.effectDistance = new Vector2(1.5f, -1.5f);
            if (!string.IsNullOrEmpty(heading))
                Lbl(heading, 20, TextAnchor.MiddleLeft, UIFactory.MutedText, new Vector2(0f, 1f), pos + new Vector2(24f, -14f), new Vector2(400f, 30f));
            return rt;
        }

        // Layout (1920 x 1080 reference):  left = MATCH card (map + rules),  right = the two team cards,
        // bottom-right = one row of three equal buttons  LEAVE | SWITCH TEAM | START.
        void BuildRoom()
        {
            bool lan = LanSession.Mode == PlayMode.Lan;
            bool edit = LanSession.Mode == PlayMode.Solo || LanSession.IsHost;
            string head = lan ? $"{LanSession.RoomName}   \u00b7   {LanSession.Roster.Count} player{(LanSession.Roster.Count == 1 ? "" : "s")}" + (LanSession.IsHost ? "   \u00b7   you are the host" : "")
                              : "PRACTICE   \u00b7   you and bots";
            Lbl(head, 28, TextAnchor.MiddleCenter, Gold, new Vector2(0.5f, 1f), new Vector2(0f, -186f), new Vector2(1400f, 40f));

            // MATCH card
            Card("MATCH", new Vector2(80f, -240f), new Vector2(780f, 690f));
            for (int i = 0; i < ArenaMaps.All.Length; i++)
            {
                var map = ArenaMaps.All[i];
                MapBox(map, new Vector2(110f + i * 370f, -284f), LanSession.MapId == map.id, edit);
            }
            float y = -690f;
            Stepper("MATCH TIME", FormatTime(LanSession.Seconds), new Vector2(110f, y), edit, d => Step(Times, LanSession.Seconds, d, (v) => LanSession.SetConfig(LanSession.MapId, v, LanSession.KillLimit, LanSession.WhiteSize, LanSession.BlackSize)));
            Stepper("KILLS TO WIN", LanSession.KillLimit.ToString(), new Vector2(110f, y - 58f), edit, d => Step(Kills, LanSession.KillLimit, d, (v) => LanSession.SetConfig(LanSession.MapId, LanSession.Seconds, v, LanSession.WhiteSize, LanSession.BlackSize)));
            Stepper("WHITE TEAM SIZE", LanSession.WhiteSize.ToString(), new Vector2(110f, y - 116f), edit, d => LanSession.SetConfig(LanSession.MapId, LanSession.Seconds, LanSession.KillLimit, LanSession.WhiteSize + d, LanSession.BlackSize));
            Stepper("BLACK TEAM SIZE", LanSession.BlackSize.ToString(), new Vector2(110f, y - 174f), edit, d => LanSession.SetConfig(LanSession.MapId, LanSession.Seconds, LanSession.KillLimit, LanSession.WhiteSize, LanSession.BlackSize + d));

            // team cards
            TeamColumn(TeamSide.White, new Vector2(920f, -240f));
            TeamColumn(TeamSide.Black, new Vector2(1390f, -240f));

            // one row of equal buttons under the teams
            var bsize = new Vector2(290f, 80f);
            float by = -850f;
            Btn("LEAVE", new Vector2(0f, 1f), new Vector2(920f, by), bsize, 28, Back);
            Btn("SWITCH TEAM", new Vector2(0f, 1f), new Vector2(1235f, by), bsize, 28, () =>
            {
                int myId = lan ? LanSession.MyId : 0;
                var me = LanSession.Roster.Find(p => p.id == myId);
                if (me != null) LanSession.SetMyTeam(me.team == TeamSide.White ? TeamSide.Black : TeamSide.White);
            });
            if (edit)
            {
                var start = Btn(lan ? "START MATCH" : "START", new Vector2(0f, 1f), new Vector2(1550f, by), bsize, 30, () => LanSession.StartMatch());
                start.GetComponent<Image>().color = Ember;                               // the one action that matters stands out
                var t = start.GetComponentInChildren<Text>();
                if (t != null) t.color = new Color(0.06f, 0.04f, 0.03f, 1f);
            }
            else
            {
                var wait = Card("", new Vector2(1550f, by), bsize);
                Lbl("Waiting for host...", 22, TextAnchor.MiddleCenter, UIFactory.MutedText, new Vector2(0f, 1f), new Vector2(1550f, by), bsize);
            }
        }

        static string FormatTime(int s) => $"{s / 60}:{s % 60:00}";

        static void Step(int[] values, int current, int dir, Action<int> apply)
        {
            int idx = 0;
            for (int i = 0; i < values.Length; i++) if (values[i] <= current) idx = i;
            apply(values[Mathf.Clamp(idx + dir, 0, values.Length - 1)]);
        }

        void Stepper(string label, string value, Vector2 pos, bool edit, Action<int> change)
        {
            Lbl(label, 22, TextAnchor.MiddleLeft, UIFactory.MutedText, new Vector2(0f, 1f), pos, new Vector2(300f, 48f));
            var v = Lbl(value, 30, TextAnchor.MiddleCenter, Color.white, new Vector2(0f, 1f), pos + new Vector2(470f, 0f), new Vector2(120f, 48f));
            v.font = UIFactory.DisplayFont;
            if (!edit) return;
            Btn("<", new Vector2(0f, 1f), pos + new Vector2(370f, 0f), new Vector2(60f, 48f), 28, () => change(-1));
            Btn(">", new Vector2(0f, 1f), pos + new Vector2(580f, 0f), new Vector2(60f, 48f), 28, () => change(+1));
        }

        void MapBox(ArenaMapInfo map, Vector2 pos, bool selected, bool edit)
        {
            var frame = UIFactory.Panel(_content, "Map_" + map.id, selected ? Gold : new Color(0.2f, 0.25f, 0.32f, 1f));
            UIFactory.Place(UIFactory.Rect(frame.gameObject), new Vector2(0f, 1f), pos, new Vector2(316f, 372f));
            var button = frame.gameObject.AddComponent<Button>();
            button.targetGraphic = frame;
            button.interactable = edit;
            button.onClick.AddListener(() => LanSession.SetConfig(map.id, LanSession.Seconds, LanSession.KillLimit, LanSession.WhiteSize, LanSession.BlackSize));

            var inner = UIFactory.Panel(frame.transform, "Inner", new Color(0.03f, 0.05f, 0.08f, 1f));
            UIFactory.Stretch(UIFactory.Rect(inner.gameObject)).offsetMin = new Vector2(4f, 4f);
            UIFactory.Rect(inner.gameObject).offsetMax = new Vector2(-4f, -4f);
            inner.raycastTarget = false;

            var thumb = new GameObject("Thumb", typeof(RectTransform), typeof(RawImage));
            thumb.transform.SetParent(frame.transform, false);
            UIFactory.Place(UIFactory.Rect(thumb), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(292f, 292f));
            var raw = thumb.GetComponent<RawImage>();
            raw.texture = ArenaMaps.Thumbnail(map);
            raw.raycastTarget = false;

            var t = UIFactory.DisplayLabel(frame.transform, map.title, 26, TextAnchor.MiddleCenter, selected ? Gold : WhiteCol);
            UIFactory.Place(UIFactory.Rect(t.gameObject), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(300f, 44f));
            t.raycastTarget = false;
        }

        /// <summary>A team card: a coloured header with the count, then one row per slot (you, players, bots, open).</summary>
        void TeamColumn(TeamSide side, Vector2 pos)
        {
            int size = side == TeamSide.White ? LanSession.WhiteSize : LanSession.BlackSize;
            int count = LanSession.CountOn(side);
            bool white = side == TeamSide.White;
            var cardSize = new Vector2(440f, 580f);
            Card("", pos, cardSize);

            var header = UIFactory.Panel(_content, "Header_" + side, white ? new Color(0.91f, 0.89f, 0.84f, 1f) : new Color(0.13f, 0.15f, 0.20f, 1f));
            header.raycastTarget = false;
            UIFactory.Place(UIFactory.Rect(header.gameObject), new Vector2(0f, 1f), pos, new Vector2(cardSize.x, 60f));
            var ht = Lbl($"{(white ? "WHITE" : "BLACK")} TEAM", 26, TextAnchor.MiddleLeft, white ? new Color(0.08f, 0.08f, 0.1f) : BlackCol, new Vector2(0f, 1f), pos + new Vector2(22f, 0f), new Vector2(300f, 60f));
            ht.font = UIFactory.DisplayFont;
            Lbl($"{count} / {size}", 24, TextAnchor.MiddleRight, white ? new Color(0.2f, 0.2f, 0.24f) : UIFactory.MutedText, new Vector2(0f, 1f), pos + new Vector2(cardSize.x - 142f, 0f), new Vector2(120f, 60f));

            var players = new List<LanSession.Player>();
            foreach (var p in LanSession.Roster) if (p.team == side) players.Add(p);
            int rows = Mathf.Clamp(size, 1, 8);
            float rowH = 54f, gap = 8f, top = -76f;
            for (int i = 0; i < rows; i++)
            {
                Vector2 rp = pos + new Vector2(16f, top - i * (rowH + gap));
                var row = UIFactory.Panel(_content, "Slot", new Color(0.06f, 0.08f, 0.11f, 1f));
                row.raycastTarget = false;
                UIFactory.Place(UIFactory.Rect(row.gameObject), new Vector2(0f, 1f), rp, new Vector2(cardSize.x - 32f, rowH));
                if (i < players.Count)
                {
                    var p = players[i];
                    bool me = LanSession.Mode == PlayMode.Lan ? p.id == LanSession.MyId : p.id == 0;
                    if (me)
                    {
                        var bar = UIFactory.Panel(_content, "You", Ember);
                        bar.raycastTarget = false;
                        UIFactory.Place(UIFactory.Rect(bar.gameObject), new Vector2(0f, 1f), rp, new Vector2(5f, rowH));
                    }
                    Lbl(p.name, 24, TextAnchor.MiddleLeft, me ? Color.white : (white ? WhiteCol : BlackCol), new Vector2(0f, 1f), rp + new Vector2(20f, 0f), new Vector2(280f, rowH));
                    if (me) Lbl("YOU", 18, TextAnchor.MiddleRight, Ember, new Vector2(0f, 1f), rp + new Vector2(cardSize.x - 32f - 96f, 0f), new Vector2(80f, rowH));
                }
                else if (LanSession.Mode == PlayMode.Solo)
                    Lbl("Bot", 22, TextAnchor.MiddleLeft, UIFactory.MutedText, new Vector2(0f, 1f), rp + new Vector2(20f, 0f), new Vector2(280f, rowH));
                else
                    Lbl("Open slot", 20, TextAnchor.MiddleLeft, new Color(0.35f, 0.4f, 0.48f), new Vector2(0f, 1f), rp + new Vector2(20f, 0f), new Vector2(280f, rowH));
            }
        }
    }
}

// 
