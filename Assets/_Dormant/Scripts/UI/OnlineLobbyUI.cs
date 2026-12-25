using System;
using System.Collections.Generic;
using Dormant.Multiplayer;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Dormant.UI
{
    public sealed class OnlineLobbyUI : MonoBehaviour
    {
        enum Page { Menu, Room }

        Page _page = Page.Menu;
        Transform _content;
        InputField _nameField, _codeField;
        Action _onClose;
        bool _busy;

        public static OnlineLobbyUI Open(Action onClose)
        {
            var go = new GameObject("OnlineLobby");
            var ui = go.AddComponent<OnlineLobbyUI>();
            ui._onClose = onClose;
            return ui;
        }

        void Awake()
        {
            UIFactory.EnsureEventSystem();
            var canvas = UIFactory.CreateCanvas("OnlineLobbyCanvas", 45);
            canvas.transform.SetParent(transform, false);
            var bg = UIFactory.Panel(canvas.transform, "Backdrop", new Color(0.008f, 0.012f, 0.022f, 1f));
            UIFactory.Stretch(UIFactory.Rect(bg.gameObject));
            var holder = new GameObject("Content", typeof(RectTransform));
            holder.transform.SetParent(canvas.transform, false);
            UIFactory.Stretch(UIFactory.Rect(holder));
            _content = holder.transform;

            OnlineSessionManager.Ensure().StateChanged += Rebuild;
            Rebuild();
        }

        void OnDestroy()
        {
            if (OnlineSessionManager.Instance != null)
                OnlineSessionManager.Instance.StateChanged -= Rebuild;
        }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame &&
                !SettingsUI.OwnsEsc &&
                (_nameField == null || !_nameField.isFocused) &&
                (_codeField == null || !_codeField.isFocused))
                Back();
        }

        async void CreateRoom()
        {
            if (_busy) return;
            _busy = true;
            var mgr = OnlineSessionManager.Instance;
            bool ok = await mgr.CreateRoomAsync(_nameField != null ? _nameField.text : "", 2);
            _busy = false;
            if (ok) _page = Page.Room;
            Rebuild();
        }

        async void JoinRoom()
        {
            if (_busy) return;
            _busy = true;
            var mgr = OnlineSessionManager.Instance;
            bool ok = await mgr.JoinRoomAsync(_codeField != null ? _codeField.text : "", _nameField != null ? _nameField.text : "");
            _busy = false;
            if (ok) _page = Page.Room;
            Rebuild();
        }

        async void LeaveRoom()
        {
            if (_busy) return;
            _busy = true;
            await OnlineSessionManager.Instance.LeaveSessionAsync();
            _busy = false;
            _page = Page.Menu;
            Rebuild();
        }

        void Back()
        {
            if (_page == Page.Room)
            {
                LeaveRoom();
                return;
            }
            Close();
        }

        void Close()
        {
            _onClose?.Invoke();
            Destroy(gameObject);
        }

        void Rebuild()
        {
            if (_content == null) return;
            foreach (Transform child in _content)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            _nameField = null;
            _codeField = null;

            var mgr = OnlineSessionManager.Instance;
            var title = UIFactory.DisplayLabel(_content, "MULTIPLAYER", 72, TextAnchor.MiddleCenter, UIFactory.RuneColor);
            UIFactory.Place(UIFactory.Rect(title.gameObject), new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(1400f, 100f));

            if (mgr != null && !string.IsNullOrEmpty(mgr.Status))
            {
                var status = UIFactory.Label(_content, mgr.Status, 22, TextAnchor.MiddleCenter,
                    mgr.IsInSession ? new Color(0.68f, 0.86f, 1f) : UIFactory.MutedText);
                UIFactory.Place(UIFactory.Rect(status.gameObject), new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(1400f, 36f));
            }

            if (mgr != null && mgr.IsInSession)
            {
                _page = Page.Room;
                BuildRoom();
            }
            else
            {
                _page = Page.Menu;
                BuildMenu();
            }
        }

        void BuildMenu()
        {
            var card = UIFactory.Panel(_content, "Card", new Color(0.035f, 0.05f, 0.078f, 1f));
            UIFactory.Place(UIFactory.Rect(card.gameObject), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820f, 650f));
            card.raycastTarget = false;
            var frame = card.gameObject.AddComponent<Outline>();
            frame.effectColor = new Color(UIFactory.RuneColor.r, UIFactory.RuneColor.g, UIFactory.RuneColor.b, 0.5f);
            frame.effectDistance = new Vector2(2f, -2f);

            Label("PLAYER NAME", new Vector2(0.5f, 0.5f), new Vector2(0f, 230f), new Vector2(600f, 30f));
            _nameField = UIFactory.InputField(card.transform, "Sleeper", new Vector2(520f, 62f), 16);
            UIFactory.Place(UIFactory.Rect(_nameField.gameObject), new Vector2(0.5f, 0.5f), new Vector2(0f, 175f), new Vector2(520f, 62f));
            _nameField.text = PlayerPrefs.GetString("online_name", "");

            Button("CREATE ROOM", new Vector2(0.5f, 0.5f), new Vector2(0f, 55f), new Vector2(620f, 90f), 34, CreateRoom);

            Label("ROOM CODE", new Vector2(0.5f, 0.5f), new Vector2(0f, -70f), new Vector2(600f, 30f));
            _codeField = UIFactory.InputField(card.transform, "ABC123", new Vector2(520f, 62f), 16);
            UIFactory.Place(UIFactory.Rect(_codeField.gameObject), new Vector2(0.5f, 0.5f), new Vector2(0f, -125f), new Vector2(520f, 62f));

            Button("JOIN ROOM", new Vector2(0.5f, 0.5f), new Vector2(0f, -225f), new Vector2(620f, 90f), 34, JoinRoom);
            Button("BACK", new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(300f, 70f), 28, Close);
        }

        void BuildRoom()
        {
            var mgr = OnlineSessionManager.Instance;
            var card = UIFactory.Panel(_content, "RoomCard", new Color(0.035f, 0.05f, 0.078f, 1f));
            UIFactory.Place(UIFactory.Rect(card.gameObject), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1100f, 650f));
            card.raycastTarget = false;

            Label("ROOM CODE", new Vector2(0.5f, 0.5f), new Vector2(-180f, 240f), new Vector2(300f, 30f));
            var code = UIFactory.DisplayLabel(card.transform, mgr.JoinCode, 54, TextAnchor.MiddleCenter, UIFactory.RuneColor);
            UIFactory.Place(UIFactory.Rect(code.gameObject), new Vector2(0.5f, 0.5f), new Vector2(-180f, 165f), new Vector2(420f, 80f));
            Button("COPY CODE", new Vector2(0.5f, 0.5f), new Vector2(-180f, 85f), new Vector2(300f, 70f), 24, () =>
            {
                GUIUtility.systemCopyBuffer = mgr.JoinCode;
                mgr.SetStatus("Room code copied.");
            });

            Label(mgr.IsHost ? "HOST - YOU" : "CONNECTED - WAITING FOR HOST", new Vector2(0.5f, 0.5f),
                new Vector2(-180f, 0f), new Vector2(420f, 30f));

            var playerCard = UIFactory.Panel(card.transform, "Players", new Color(0.025f, 0.038f, 0.062f, 1f));
            UIFactory.Place(UIFactory.Rect(playerCard.gameObject), new Vector2(0.5f, 0.5f), new Vector2(260f, 45f), new Vector2(430f, 360f));
            Label("PLAYERS", new Vector2(0.5f, 0.5f), new Vector2(260f, 205f), new Vector2(380f, 34f));
            BuildPlayerList(playerCard.transform);

            if (mgr.IsHost)
                Button("START GAME", new Vector2(0.5f, 0f), new Vector2(-180f, 70f), new Vector2(360f, 80f), 30, mgr.StartGame);
            else
                Label("Waiting for host...", new Vector2(0.5f, 0f), new Vector2(-180f, 70f), new Vector2(360f, 50f));

            Button("LEAVE ROOM", new Vector2(0.5f, 0f), new Vector2(260f, 70f), new Vector2(360f, 80f), 28, LeaveRoom);
        }

        void BuildPlayerList(Transform parent)
        {
            var nm = NetworkManager.Singleton;
            int count = 0;
            if (nm != null)
            {
                foreach (var clientId in nm.ConnectedClientsIds)
                {
                    if (count >= 8) break;
                    var name = clientId == nm.LocalClientId ? (string.IsNullOrEmpty(OnlineSessionManager.Instance.PlayerName) ? "Sleeper" : OnlineSessionManager.Instance.PlayerName) : "Player " + (count + 1);
                    var label = UIFactory.Label(parent, name + (clientId == nm.LocalClientId ? " - YOU" : "") +
                        (nm.IsHost && clientId == nm.LocalClientId ? " - HOST" : ""), 24, TextAnchor.MiddleLeft, UIFactory.TextColor);
                    UIFactory.Place(UIFactory.Rect(label.gameObject), new Vector2(0f, 1f), new Vector2(20f, -70f - count * 54f), new Vector2(390f, 44f));
                    count++;
                }
            }
            if (count == 0)
            {
                var label = UIFactory.Label(parent, "Connecting...", 24, TextAnchor.MiddleCenter, UIFactory.MutedText);
                UIFactory.Place(UIFactory.Rect(label.gameObject), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(380f, 44f));
            }
        }

        Button Button(string text, Vector2 anchor, Vector2 position, Vector2 size, int fontSize, Action action)
        {
            var button = UIFactory.Button(_content, text, () =>
            {
                if (_nameField != null) PlayerPrefs.SetString("online_name", _nameField.text.Trim());
                action();
            }, size, fontSize);
            UIFactory.Place(UIFactory.Rect(button.gameObject), anchor, position, size);
            return button;
        }

        Text Label(string text, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var label = UIFactory.Label(_content, text, 20, TextAnchor.MiddleCenter, UIFactory.MutedText);
            UIFactory.Place(UIFactory.Rect(label.gameObject), anchor, position, size);
            return label;
        }
    }
}
