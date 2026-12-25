using System;
using System.Collections.Generic;

namespace Dormant.Core
{
    [Serializable]
    public class ItemStack
    {
        public string id;
        public int count;
    }

    /// <summary>Running record of the First Nightmare, kept in the save so quitting mid-run keeps it.</summary>
    [Serializable]
    public class NightmareRecord
    {
        public float seconds;            // time spent in the Nightmare (not counting pauses / menus)
        public int deaths;
        public int damageTaken;
        public int kills;                // regular creatures slain (the guardian not included)
        public int enemiesTotal;         // regular creatures met in the Nightmare
        public bool bossStarted;
        public bool bossDefeated;
        public float bossSeconds;        // from the guardian's appearance to its death
        public int bossHitsTaken;
        public int bossDamageTaken;
        public int deathsDuringBoss;

        // ---- The story (StoryDirector / FateLedger): how far the run bent fate ----
        public int fate;                 // Fate points (see Dormant.Story.FateLedger)
        public List<string> deeds = new List<string>();
        public int treachery, ruthless, cunning, mercy;
        // the Spell's kill list
        public int larvaeSlain;
        public int dormantHumansSlain;
        public List<string> awakenedHumansSlain = new List<string>();
        public bool tyrantSlain;
    }

    /// <summary>
    /// Story progress inside a Nightmare: the last checkpoint beat, flags and counters, plus a snapshot of both taken at
    /// that checkpoint (dying or quitting rolls the story back to the snapshot so choices made after it are undone).
    /// </summary>
    [Serializable]
    public class StoryState
    {
        public string checkpoint = "";
        public List<string> flags = new List<string>();
        public List<string> keys = new List<string>();
        public List<int> values = new List<int>();

        // snapshot at the checkpoint (JSON of a StoryState without snapshots, and of the record's fate part)
        public string snapStory = "";
        public string snapFate = "";
    }

    /// <summary>
    /// Everything stored in one save slot. Serialized to JSON by SaveSystem.
    /// New fields get their default values when an older save is loaded.
    /// </summary>
    [Serializable]
    public class SaveData
    {
        public int slot = -1;                       // -1 = temporary (playing a scene directly from the editor)
        public string playerName = "Sleeper";

        // Where the player is
        public string sceneName = "WinterMountain";        // the First Nightmare: The Snowy Mountains
        public string areaName = "The Snowy Mountains";
        public string lastCampfire = "Start";

        // The Spell's record of the player (shown on the status runes)
        public string rank = "Aspirant";            // Aspirant -> Sleeper after the First Nightmare
        public string soulCore = "Dormant";
        public string aspect = "None";              // awakened at the end of the First Nightmare (AspectCatalog)
        public string aspectRank = "Dormant";
        public List<string> aspectAbilities = new List<string>();
        public string flaw = "";
        public string appraisalGrade = "";
        public string trueName = "";
        public List<string> attributes = new List<string>();

        // Memories, items, Echoes
        public bool inventoryInitialized;
        public List<string> memories = new List<string>();
        public string equippedWeapon = "";
        public string equippedArmor = "";
        public List<string> equippedCharms = new List<string>();
        public List<ItemStack> consumables = new List<ItemStack>();
        public List<string> echoes = new List<string>();
        public string[] hotbar = new string[4];          // legacy quick slots (kept for old saves / dev tools)

        // Bottom bar: the one quick item shown by the health (keys 2 = use, 3 = next)
        public string selectedItem = "";

        // Aspect abilities on E and R (Q is the First Nightmare's Aspect, see `aspect`).
        // Empty until the 2nd Nightmare (E) and the 3rd Nightmare's transformation (R) exist.
        public string aspect2 = "";
        public string aspect3 = "";
        public List<string> collectedPickups = new List<string>();

        // Stats: Strength, Dexterity, Vitality, Spirit, Perception (see Dormant.Items.StatType)
        public int[] stats = { 5, 5, 5, 5, 5 };

        // Progress
        public int soulShards;
        public float playTimeSeconds;
        public bool chapter1Completed;
        public bool chapter2Unlocked;
        public bool chapter2Entered;
        public bool chapter1RewardGranted;

        // The First Nightmare trial (NightmareTracker): how the run went, and whether it has been appraised
        public bool firstNightmareCleared;
        public NightmareRecord nightmare = new NightmareRecord();
        public StoryState story = new StoryState();

        // Bookkeeping
        public string createdUtc;
        public string savedUtc;
    }
}
