using System.Collections.Generic;
using UnityEngine;

namespace Dormant.Items
{
    /// <summary>
    /// Lists every Memory, consumable and Echo in the game so save files can store plain ids.
    /// Lives at Assets/_Dormant/Data/Resources/ItemDatabase.asset and is loaded with Resources.Load.
    /// Add new item assets to its lists (or re-run Dormant > Add Inventory + Status Content).
    /// </summary>
    [CreateAssetMenu(menuName = "Dormant/Item Database", fileName = "ItemDatabase")]
    public class ItemDatabase : ScriptableObject
    {
        public List<MemoryDefinition> memories = new List<MemoryDefinition>();
        public List<ConsumableDefinition> consumables = new List<ConsumableDefinition>();
        public List<EchoDefinition> echoes = new List<EchoDefinition>();

        static ItemDatabase _instance;
        public static ItemDatabase Instance
        {
            get
            {
                if (_instance == null) _instance = Resources.Load<ItemDatabase>("ItemDatabase");
                if (_instance == null) Debug.LogError("[ItemDatabase] Missing Resources/ItemDatabase.asset — run Dormant > Add Inventory + Status Content.");
                return _instance;
            }
        }

        public MemoryDefinition GetMemory(string id) => memories.Find(m => m != null && m.id == id);
        public ConsumableDefinition GetConsumable(string id) => consumables.Find(c => c != null && c.id == id);
        public EchoDefinition GetEcho(string id) => echoes.Find(e => e != null && e.id == id);

        /// <summary>Display name for any id (memory, consumable or echo).</summary>
        public string NameOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return "";
            var m = GetMemory(id); if (m != null) return m.displayName;
            var c = GetConsumable(id); if (c != null) return c.displayName;
            var e = GetEcho(id); if (e != null) return e.displayName;
            return id;
        }
    }
}
