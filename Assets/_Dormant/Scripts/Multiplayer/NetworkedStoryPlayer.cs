using Dormant.Combat;
using Dormant.Player;
using StarterAssets;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace Dormant.Multiplayer
{
    [RequireComponent(typeof(NetworkObject))]
    public sealed class NetworkedStoryPlayer : NetworkBehaviour
    {
        ThirdPersonController _controller;
        StarterAssetsInputs _inputs;
        PlayerCombat _combat;
        PlayerGun _gun;
        PlayerLockOn _lockOn;
        PlayerInventory _inventory;

        void Awake()
        {
            _controller = GetComponent<ThirdPersonController>();
            _inputs = GetComponent<StarterAssetsInputs>();
            _combat = GetComponent<PlayerCombat>();
            _gun = GetComponent<PlayerGun>();
            _lockOn = GetComponent<PlayerLockOn>();
            _inventory = GetComponent<PlayerInventory>();

            if (GetComponent<NetworkTransform>() == null)
                gameObject.AddComponent<NetworkTransform>();
        }

        public override void OnNetworkSpawn()
        {
            ApplyOwnership();
        }

        public override void OnNetworkDespawn()
        {
            ApplyOwnership(true);
        }

        void ApplyOwnership(bool forceSolo = false)
        {
            bool local = forceSolo || IsOwner;

            if (_controller != null) _controller.enabled = local;
            if (_inputs != null) _inputs.enabled = local;
            if (_combat != null) _combat.enabled = local;
            if (_gun != null) _gun.enabled = local;
            if (_lockOn != null) _lockOn.enabled = local;
            if (_inventory != null) _inventory.enabled = local;

            foreach (var listener in GetComponentsInChildren<AudioListener>(true))
                listener.enabled = local;

            foreach (var camera in GetComponentsInChildren<Camera>(true))
                camera.enabled = local;

            var cinemachineBrains = GetComponentsInChildren<Unity.Cinemachine.CinemachineBrain>(true);
            foreach (var brain in cinemachineBrains)
                brain.enabled = local;
        }
    }
}
