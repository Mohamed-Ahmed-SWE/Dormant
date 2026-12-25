using System.Collections;
using UnityEngine;

namespace Dormant.Player
{
    /// <summary>
    /// Team Battle: you start with bare hands. Nothing is granted here any more: the sword and the shield are items lying in the arena.
    /// This only switches the shield mechanics on (right mouse button) once the shield has been picked up and puts it on.
    /// A sword that is picked up equips itself (PlayerInventory does that when the weapon slot is empty).
    /// </summary>
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    public sealed class DuelLoadout : MonoBehaviour
    {
        IEnumerator Start()
        {
            var inventory = FindAnyObjectByType<PlayerInventory>();
            while (inventory != null && (inventory.Data == null || !inventory.Data.inventoryInitialized))
                yield return null;
            if (inventory == null) yield break;

            while (true)
            {
                if (inventory.Data.memories.Contains("shield"))
                {
                    if (!inventory.IsEquipped("shield")) inventory.Equip("shield");
                    PlayerShield.DevEnable();
                    yield break;
                }
                yield return new WaitForSeconds(0.4f);
            }
        }
    }
}
