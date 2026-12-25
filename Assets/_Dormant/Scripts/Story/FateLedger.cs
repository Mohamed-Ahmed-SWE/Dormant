using System;
using System.Collections.Generic;
using Dormant.Core;
using UnityEngine;

namespace Dormant.Story
{
    public enum DeedStyle { Core, Treachery, Ruthless, Cunning, Mercy, Discovery }

    /// <summary>
    /// The Spell's ledger of how far the run bent fate. The fated history of the First Nightmare: the caravan dies on the
    /// platform, the temple slave dies with it, the young Awakened soldier walks away, the tyrant lives. Every deed that
    /// changes a line of that history earns Fate, cruel or kind alike. Stored in SaveData.nightmare (NightmareRecord).
    /// </summary>
    public static class FateLedger
    {
        /// <summary>Points for 100% Fate. Both a full treacherous and a full merciful run should pass it.</summary>
        public const float FateMax = 80f;

        public sealed class Deed
        {
            public string id;
            public int fate;
            public DeedStyle style;
            public string summary;      // one sentence for the appraisal's account of the run ("" = not mentioned)
        }

        static readonly Dictionary<string, Deed> Table = new Dictionary<string, Deed>();
        static void D(string id, int fate, DeedStyle style, string summary) =>
            Table[id] = new Deed { id = id, fate = fate, style = style, summary = summary };

        static FateLedger()
        {
            string king = StoryNames.MountainKing;
            D("survived-platform", 10, DeedStyle.Core, "A slave in chains lived through the night the caravan was meant to die.");
            D("first-larva", 3, DeedStyle.Cunning, "Unarmed, he strangled a larva with his own chain.");
            D("shield", 2, DeedStyle.Ruthless, "He hid behind another man's body when the claws came.");
            D("own-key", 2, DeedStyle.Cunning, "He found his own key before anyone thought to throw him one.");
            D("freed-shifty", 3, DeedStyle.Mercy, "");
            D("freed-scholar", 3, DeedStyle.Mercy, "He broke the chains of men who would never have broken his.");
            D("warned", 1, DeedStyle.Mercy, "");
            D("wagon-gambit", 10, DeedStyle.Cunning, "He dragged a tyrant off the mountain with a wagon and a length of chain.");
            D("poison-hero", 4, DeedStyle.Treachery, "He poisoned the water of the man who held his life.");
            D("poison-scholar", 4, DeedStyle.Treachery, "He poisoned the water of those who would have sold him.");
            D("poison-shifty", 4, DeedStyle.Treachery, "");
            D("veteran-killed", 3, DeedStyle.Ruthless, "He repaid the whip with the whip-holder's own blade.");
            D("veteran-mercy", 3, DeedStyle.Mercy, "He gave water to the man who had whipped him.");
            D("learned-blind", 5, DeedStyle.Cunning, $"He learned the {king} hunts blind, by sound alone.");
            D("shifty-survived", 6, DeedStyle.Mercy, "");
            D("scholar-survived", 6, DeedStyle.Mercy, "He brought the weak further up the mountain than fate allowed.");
            D("scholar-exposed", 3, DeedStyle.Treachery, "He sold a liar's secret before the liar could sell him.");
            D("scholar-bait-hero", 0, DeedStyle.Core, "");
            D("lure-saved-scholar", 6, DeedStyle.Cunning, "He led a tyrant away with a child's bell so that no one had to bleed.");
            D("scholar-killed", 3, DeedStyle.Ruthless, "He silenced the scholar himself.");
            D("hero-bell", 12, DeedStyle.Treachery, "He turned a tyrant's hunger on a knight.");
            D("hero-duel", 12, DeedStyle.Ruthless, "He killed an Awakened knight with a broken sword.");
            D("hero-bargain", 10, DeedStyle.Mercy, "He made a knight choose to stand and hold the path.");
            D("king-slain", 20, DeedStyle.Core, "He bled on a dead god's altar, and the dead god answered.");
            D("blessing", 5, DeedStyle.Core, "");
            D("side-frozen-pack", 2, DeedStyle.Discovery, "");
            D("side-pale-hollow", 2, DeedStyle.Discovery, "");
            D("side-pilgrims-way", 2, DeedStyle.Discovery, "");
            D("side-bones", 1, DeedStyle.Discovery, "");
            D("side-rings", 1, DeedStyle.Discovery, "");
        }

        static NightmareRecord Rec
        {
            get
            {
                var data = GameSession.Current;
                if (data == null) return null;
                if (data.nightmare == null) data.nightmare = new NightmareRecord();
                if (data.nightmare.deeds == null) data.nightmare.deeds = new List<string>();
                if (data.nightmare.awakenedHumansSlain == null) data.nightmare.awakenedHumansSlain = new List<string>();
                return data.nightmare;
            }
        }

        public static event Action<string> DeedRecorded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => DeedRecorded = null;

        /// <summary>Records a deed once. Returns false if unknown or already recorded.</summary>
        public static bool Add(string id)
        {
            var r = Rec;
            if (r == null || string.IsNullOrEmpty(id) || r.deeds.Contains(id)) return false;
            if (!Table.TryGetValue(id, out var d)) { Debug.LogWarning("[FateLedger] Unknown deed " + id); return false; }
            r.deeds.Add(id);
            r.fate += d.fate;
            switch (d.style)
            {
                case DeedStyle.Treachery: r.treachery += d.fate; break;
                case DeedStyle.Ruthless: r.ruthless += d.fate; break;
                case DeedStyle.Cunning: r.cunning += d.fate; break;
                case DeedStyle.Mercy: r.mercy += d.fate; break;
            }
            DeedRecorded?.Invoke(id);
            return true;
        }

        public static bool Has(string id) { var r = Rec; return r != null && r.deeds.Contains(id); }

        /// <summary>Fate lost (the Spell's mercy on repeated deaths at the boss).</summary>
        public static void Penalty(int points) { var r = Rec; if (r != null) r.fate = Mathf.Max(0, r.fate - points); }

        public static int Points => Rec != null ? Rec.fate : 0;
        public static float Score01 => Mathf.Clamp01(Points / FateMax);

        /// <summary>treachery / ruthless / cunning / mercy, or "none" when nothing stands out.</summary>
        public static string DominantStyle()
        {
            var r = Rec; if (r == null) return "none";
            int best = Mathf.Max(Mathf.Max(r.treachery, r.ruthless), Mathf.Max(r.cunning, r.mercy));
            if (best < 8) return "none";
            if (r.treachery == best) return "treachery";
            if (r.ruthless == best) return "ruthless";
            if (r.mercy == best) return "mercy";
            return "cunning";
        }

        /// <summary>The Spell's one-line verdict on how the run was played.</summary>
        public static string Remark()
        {
            if (Score01 < 0.5f) return "The mountain expected little of you. You did not disappoint it.";
            switch (DominantStyle())
            {
                case "treachery": return "Not one hand you shook reached the summit.";
                case "ruthless": return "You paid for every step in someone else's blood.";
                case "mercy": return "You dragged the doomed further than fate allowed.";
                case "cunning": return "You taught a tyrant to fear a slave.";
                default: return "Fate bent around you. It has not decided whether to forgive it.";
            }
        }

        /// <summary>The account of the run, in the order the deeds happened (at most 5 lines).</summary>
        public static List<string> Account()
        {
            var lines = new List<string> { $"A nameless slave climbed {StoryNames.Mountain}." };
            var r = Rec;
            if (r != null)
                foreach (var id in r.deeds)
                    if (Table.TryGetValue(id, out var d) && !string.IsNullOrEmpty(d.summary) && lines.Count < 6 && !lines.Contains(d.summary))
                        lines.Add(d.summary);
            return lines;
        }

        // ---- the Spell's kill list -------------------------------------------------------------------

        public static void KilledLarva() { var r = Rec; if (r != null) r.larvaeSlain++; }
        public static void KilledDormantHuman() { var r = Rec; if (r != null) r.dormantHumansSlain++; }
        public static void KilledAwakenedHuman(string name) { var r = Rec; if (r != null && !r.awakenedHumansSlain.Contains(name)) r.awakenedHumansSlain.Add(name); }
        public static void KilledTyrant() { var r = Rec; if (r != null) r.tyrantSlain = true; }

        public static List<string> KillList()
        {
            var list = new List<string>();
            var r = Rec; if (r == null) return list;
            if (r.larvaeSlain > 0) list.Add(r.larvaeSlain == 1 ? $"A dormant beast, {StoryNames.Larva}." : $"Dormant beasts, {StoryNames.Larva} ×{r.larvaeSlain}.");
            if (r.dormantHumansSlain > 0) list.Add(r.dormantHumansSlain == 1 ? "A dormant human, name unknown." : $"Dormant humans, names unknown ×{r.dormantHumansSlain}.");
            foreach (var n in r.awakenedHumansSlain) list.Add($"An awakened human, {n}.");
            if (r.tyrantSlain) list.Add($"An awakened tyrant, {StoryNames.MountainKing}.");
            return list;
        }

        // ---- checkpoint snapshot -------------------------------------------------------------------

        [Serializable]
        class Snap
        {
            public int fate, treachery, ruthless, cunning, mercy, larvae, humans;
            public List<string> deeds = new List<string>();
            public List<string> awakened = new List<string>();
            public bool tyrant;
        }

        public static string Snapshot()
        {
            var r = Rec; if (r == null) return "";
            return JsonUtility.ToJson(new Snap
            {
                fate = r.fate, treachery = r.treachery, ruthless = r.ruthless, cunning = r.cunning, mercy = r.mercy,
                larvae = r.larvaeSlain, humans = r.dormantHumansSlain, tyrant = r.tyrantSlain,
                deeds = new List<string>(r.deeds), awakened = new List<string>(r.awakenedHumansSlain),
            });
        }

        public static void Restore(string json)
        {
            var r = Rec; if (r == null || string.IsNullOrEmpty(json)) return;
            var s = JsonUtility.FromJson<Snap>(json); if (s == null) return;
            r.fate = s.fate; r.treachery = s.treachery; r.ruthless = s.ruthless; r.cunning = s.cunning; r.mercy = s.mercy;
            r.larvaeSlain = s.larvae; r.dormantHumansSlain = s.humans; r.tyrantSlain = s.tyrant;
            r.deeds = s.deeds ?? new List<string>(); r.awakenedHumansSlain = s.awakened ?? new List<string>();
        }
    }

    /// <summary>Story flags and counters for the current save (SaveData.story).</summary>
    public static class StoryFlags
    {
        static StoryState St
        {
            get
            {
                var data = GameSession.Current;
                if (data == null) return null;
                if (data.story == null) data.story = new StoryState();
                return data.story;
            }
        }

        public static bool Has(string flag) { var s = St; return s != null && s.flags.Contains(flag); }
        public static void Set(string flag) { var s = St; if (s != null && !s.flags.Contains(flag)) s.flags.Add(flag); }
        public static void Clear(string flag) { var s = St; if (s != null) s.flags.Remove(flag); }

        public static int Get(string key, int fallback = 0)
        {
            var s = St; if (s == null) return fallback;
            int i = s.keys.IndexOf(key);
            return i >= 0 && i < s.values.Count ? s.values[i] : fallback;
        }

        public static void SetInt(string key, int value)
        {
            var s = St; if (s == null) return;
            int i = s.keys.IndexOf(key);
            if (i >= 0 && i < s.values.Count) s.values[i] = value;
            else { s.keys.Add(key); s.values.Add(value); }
        }

        public static int Add(string key, int delta) { int v = Get(key) + delta; SetInt(key, v); return v; }

        public static string Checkpoint { get { var s = St; return s != null ? s.checkpoint : ""; } }

        /// <summary>Remembers this beat as the checkpoint, with the flags, counters and Fate as they are now.</summary>
        public static void TakeCheckpoint(string beatId)
        {
            var s = St; if (s == null) return;
            s.checkpoint = beatId;
            var copy = new StoryState { checkpoint = beatId, flags = new List<string>(s.flags), keys = new List<string>(s.keys), values = new List<int>(s.values) };
            s.snapStory = JsonUtility.ToJson(copy);
            s.snapFate = FateLedger.Snapshot();
            GameSession.SaveNow();
        }

        /// <summary>Rolls flags, counters and Fate back to the last checkpoint.</summary>
        public static void RestoreCheckpoint()
        {
            var s = St; if (s == null) return;
            if (!string.IsNullOrEmpty(s.snapStory))
            {
                var copy = JsonUtility.FromJson<StoryState>(s.snapStory);
                if (copy != null) { s.flags = copy.flags ?? new List<string>(); s.keys = copy.keys ?? new List<string>(); s.values = copy.values ?? new List<int>(); }
            }
            FateLedger.Restore(s.snapFate);
        }

        public static void ResetAll()
        {
            var data = GameSession.Current; if (data == null) return;
            data.story = new StoryState();
        }
    }
}
