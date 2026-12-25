using System;
using System.IO;
using UnityEngine;

namespace Dormant.Core
{
    /// <summary>
    /// One JSON file per slot in Application.persistentDataPath (slot0.json, slot1.json, slot2.json).
    /// </summary>
    public static class SaveSystem
    {
        public const int SlotCount = 3;

        static string PathFor(int slot) => Path.Combine(Application.persistentDataPath, $"slot{slot}.json");

        public static bool Exists(int slot) => slot >= 0 && File.Exists(PathFor(slot));

        public static SaveData Load(int slot)
        {
            if (!Exists(slot)) return null;
            try
            {
                var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(PathFor(slot)));
                if (data != null) data.slot = slot;
                return data;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SaveSystem] Could not read slot {slot}: {e.Message}");
                return null;
            }
        }

        public static void Save(SaveData data)
        {
            if (data == null || data.slot < 0) return; // temporary sessions are never written
            data.savedUtc = DateTime.UtcNow.ToString("o");
            try
            {
                File.WriteAllText(PathFor(data.slot), JsonUtility.ToJson(data, true));
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveSystem] Could not write slot {data.slot}: {e.Message}");
            }
        }

        public static void Delete(int slot)
        {
            if (Exists(slot)) File.Delete(PathFor(slot));
        }

        public static SaveData CreateNew(int slot, string playerName)
        {
            var now = DateTime.UtcNow.ToString("o");
            return new SaveData
            {
                slot = slot,
                playerName = playerName,
                createdUtc = now,
                savedUtc = now
            };
        }

        public static string FormatPlayTime(float seconds)
        {
            var t = TimeSpan.FromSeconds(seconds);
            return $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}";
        }
    }
}
