using System;
using System.Collections.Generic;
using UnityEngine;

namespace Dormant.Items
{
    /// <summary>Something used up from the hotbar (e.g. a healing draught). Assets > Create > Dormant > Consumable.</summary>
    [CreateAssetMenu(menuName = "Dormant/Consumable", fileName = "Consumable_")]
    public class ConsumableDefinition : ScriptableObject
    {
        public string id;
        public string displayName;
        [TextArea(2, 4)] public string description;
        public int maxStack = 5;
        public ConsumableEffect effect = ConsumableEffect.Heal;
        public int amount = 2;
    }
}
