using System.Collections.Generic;
using Dormant.Combat;
using Dormant.Core;
using Dormant.Player;
using Dormant.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Dormant.World
{
    /// <summary>
    /// Walk up and press E (gamepad Y) to rest: refills health, saves, becomes your respawn point,
    /// and opens the Stats page of the runes where soul shards can be spent.
    /// </summary>
    public class Campfire : MonoBehaviour
    {
        public static readonly List<Campfire> All = new List<Campfire>();

        [SerializeField] string campfireId = "Start";
        [SerializeField] string displayName = "Campfire";
        [SerializeField] float useRadius = 3f;
        [Tooltip("Where the player stands when respawning here. Defaults to 2 m south of the fire.")]
        [SerializeField] Transform respawnPoint;

        public string Id => campfireId;
        public string DisplayName => displayName;

        Transform _player;
        Health _playerHealth;
        PlayerHUD _hud;
        bool _inRange;

        public void Configure(string id, string name)
        {
            campfireId = id;
            displayName = name;
        }

        void OnEnable() => All.Add(this);
        void OnDisable()
        {
            All.Remove(this);
            if (_inRange && _hud != null) _hud.HidePrompt();          // the fire is gone, and its invitation with it
            _inRange = false;
        }

        public static Campfire Find(string id) => All.Find(c => c != null && c.campfireId == id);

        public Vector3 RespawnPosition => respawnPoint != null ? respawnPoint.position : transform.position + new Vector3(0f, 0.1f, -2f);
        public Quaternion RespawnRotation => respawnPoint != null ? respawnPoint.rotation : Quaternion.identity;

        void Start()
        {
            var tag = GameObject.FindGameObjectWithTag("Player");
            var inv = FindAnyObjectByType<PlayerInventory>();
            _player = inv != null ? inv.transform : tag != null ? tag.transform : null;
            if (_player != null) _playerHealth = _player.GetComponent<Health>();
            _hud = FindAnyObjectByType<PlayerHUD>();
        }

        void Update()
        {
            if (_player == null) return;
            bool inRange = !GameplayManager.IsPaused &&
                           (_player.position - transform.position).sqrMagnitude <= useRadius * useRadius &&
                           (_playerHealth == null || !_playerHealth.IsDead);

            if (inRange != _inRange)
            {
                _inRange = inRange;
                if (_hud != null)
                {
                    if (inRange) _hud.ShowPrompt($"[F]  Rest at the {displayName}");
                    else _hud.HidePrompt();
                }
            }
            if (!inRange) return;

            bool pressed = (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame) ||
                           (Gamepad.current != null && Gamepad.current.buttonNorth.wasPressedThisFrame);
            if (pressed) Rest();
        }

        void Rest()
        {
            if (_playerHealth != null) _playerHealth.ResetHealth();
            var data = GameSession.Current;
            if (data != null) data.lastCampfire = campfireId;
            GameSession.SaveNow();

            _inRange = false;
            if (_hud != null)
            {
                _hud.HidePrompt();
                _hud.ShowRune("[ You rest. The Nightmare is patient. ]", 2f);
            }
            var runes = FindAnyObjectByType<StatusRunesUI>();
            if (runes != null) runes.OpenAtCampfire();
        }
    }
}
