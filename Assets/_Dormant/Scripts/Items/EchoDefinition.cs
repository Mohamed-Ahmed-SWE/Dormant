using System;
using System.Collections.Generic;
using UnityEngine;

namespace Dormant.Items
{
    /// <summary>A slain creature bound to the player's soul. Assets > Create > Dormant > Echo.</summary>
    [CreateAssetMenu(menuName = "Dormant/Echo", fileName = "Echo_")]
    public class EchoDefinition : ScriptableObject
    {
        public string id;
        public string displayName;
        public Rank rank = Rank.Dormant;
        public string creatureClass = "Beast";
        [TextArea(2, 4)] public string description;
    }
}
