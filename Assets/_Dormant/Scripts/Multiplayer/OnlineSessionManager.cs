using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Dormant.Multiplayer
{
    public sealed class OnlineSessionManager : MonoBehaviour
    {
        public const int DefaultMaxPlayers = 2;

        public static OnlineSessionManager Instance { get; private set; }

        public bool IsBusy { get; private set; }
        public bool IsInSession { get; private set; }
        public bool IsHost => NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost;
        public string JoinCode { get; private set; } = "";
        public string Status { get; private set; } = "Disconnected";
        public string PlayerName { get; private set; } = "Sleeper";
        public ISession Session { get; private set; }

        public event Action StateChanged;

        public void SetStatus(string status)
        {
            Status = status ?? "";
            RaiseChanged();
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            EnsureNetworkManager();
        }

        void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        void Start()
        {
            var nm = NetworkManager.Singleton;
            if (nm != null)
            {
                nm.OnClientConnectedCallback += OnClientConnected;
                nm.OnClientDisconnectCallback += OnClientDisconnected;
            }
        }

        void OnDestroy()
        {
            var nm = NetworkManager.Singleton;
            if (nm != null)
            {
                nm.OnClientConnectedCallback -= OnClientConnected;
                nm.OnClientDisconnectCallback -= OnClientDisconnected;
            }
            if (Instance == this) Instance = null;
        }

        void EnsureNetworkManager()
        {
            var nm = NetworkManager.Singleton;
            if (nm != null)
            {
                if (nm.NetworkConfig == null)
                    nm.NetworkConfig = new NetworkConfig();

                var transport = nm.GetComponent<UnityTransport>();
                if (transport == null)
                    transport = nm.gameObject.AddComponent<UnityTransport>();
                nm.NetworkConfig.NetworkTransport = transport;
                return;
            }

            var go = new GameObject("NetworkManager");
            nm = go.AddComponent<NetworkManager>();
            nm.NetworkConfig = new NetworkConfig();
            var newTransport = nm.gameObject.AddComponent<UnityTransport>();
            nm.NetworkConfig.NetworkTransport = newTransport;
            nm.SetSingleton();
        }

        public static OnlineSessionManager Ensure()
        {
            if (Instance != null) return Instance;
            return new GameObject("OnlineSessionManager").AddComponent<OnlineSessionManager>();
        }

        public async Task<bool> CreateRoomAsync(string playerName, int maxPlayers = DefaultMaxPlayers)
        {
            if (IsBusy || IsInSession) return false;

            PlayerName = CleanName(playerName);
            IsBusy = true;
            Status = "Creating room...";
            RaiseChanged();

            try
            {
                await InitializeServicesAsync();
                var options = new SessionOptions
                {
                    Name = PlayerName + "'s Room",
                    MaxPlayers = Mathf.Clamp(maxPlayers, 2, 8),
                    IsPrivate = false
                }.WithRelayNetwork();

                Session = await MultiplayerService.Instance.CreateSessionAsync(options);
                JoinCode = Session.Code ?? "";
                IsInSession = true;
                Status = "Room created";
                RaiseChanged();
                return true;
            }
            catch (Exception e)
            {
                await LeaveSessionAsync();
                Status = FriendlyError(e);
                RaiseChanged();
                Debug.LogError("[Multiplayer] Create room failed: " + e);
                return false;
            }
            finally
            {
                IsBusy = false;
                RaiseChanged();
            }
        }

        public async Task<bool> JoinRoomAsync(string code, string playerName)
        {
            if (IsBusy || IsInSession) return false;

            code = (code ?? "").Trim().Replace(" ", "").ToUpperInvariant();
            if (code.Length < 4)
            {
                Status = "Enter a valid room code.";
                RaiseChanged();
                return false;
            }

            PlayerName = CleanName(playerName);
            IsBusy = true;
            Status = "Joining room...";
            RaiseChanged();

            try
            {
                await InitializeServicesAsync();
                Session = await MultiplayerService.Instance.JoinSessionByCodeAsync(code);
                JoinCode = code;
                IsInSession = true;
                Status = "Connected";
                RaiseChanged();
                return true;
            }
            catch (Exception e)
            {
                await LeaveSessionAsync();
                Status = FriendlyError(e);
                RaiseChanged();
                Debug.LogError("[Multiplayer] Join room failed: " + e);
                return false;
            }
            finally
            {
                IsBusy = false;
                RaiseChanged();
            }
        }

        async Task InitializeServicesAsync()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
                await UnityServices.InitializeAsync();

            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        public async Task LeaveSessionAsync()
        {
            try
            {
                if (Session != null)
                {
                    await Session.LeaveAsync();
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Multiplayer] Leave session warning: " + e.Message);
            }

            Session = null;
            JoinCode = "";
            IsInSession = false;
            IsBusy = false;
            Status = "Disconnected";

            var nm = NetworkManager.Singleton;
            if (nm != null && nm.IsListening)
                nm.Shutdown();

            RaiseChanged();
        }

        public void StartGame()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsHost || nm.ConnectedClients.Count < 1) return;
            if (nm.SceneManager != null)
                nm.SceneManager.LoadScene("DrownedChapel", LoadSceneMode.Single);
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsListening) return;
            if (scene.name == "Title" || scene.name.StartsWith("TeamArena")) return;

            if (IsHost) SpawnHostPlayer();
        }

        void SpawnHostPlayer()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null) return;

            var inventory = FindAnyObjectByType<Dormant.Player.PlayerInventory>();
            if (inventory == null) return;

            var networkObject = inventory.GetComponent<NetworkObject>();
            if (networkObject == null)
                networkObject = inventory.gameObject.AddComponent<NetworkObject>();
            if (inventory.GetComponent<NetworkedStoryPlayer>() == null)
                inventory.gameObject.AddComponent<NetworkedStoryPlayer>();

            if (!networkObject.IsSpawned)
            {
                networkObject.SpawnAsPlayerObject(nm.LocalClientId);
            }
        }

        void OnClientConnected(ulong clientId)
        {
            Status = "Player connected";
            RaiseChanged();
        }

        void OnClientDisconnected(ulong clientId)
        {
            Status = "Player disconnected";
            RaiseChanged();
        }

        static string CleanName(string name)
        {
            name = (name ?? "").Trim().Replace("|", "").Replace(":", "").Replace(";", "");
            if (name.Length > 16) name = name.Substring(0, 16);
            return name.Length > 0 ? name : "Sleeper";
        }

        static string FriendlyError(Exception e)
        {
            string message = e.Message;
            if (message.IndexOf("internet", StringComparison.OrdinalIgnoreCase) >= 0 ||
                message.IndexOf("network", StringComparison.OrdinalIgnoreCase) >= 0)
                return "No internet connection or services unavailable.";
            if (message.IndexOf("code", StringComparison.OrdinalIgnoreCase) >= 0 ||
                message.IndexOf("session", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Room code is invalid or the room has closed.";
            return "Could not connect. Check the room code and internet connection.";
        }

        void RaiseChanged() => StateChanged?.Invoke();
    }
}
