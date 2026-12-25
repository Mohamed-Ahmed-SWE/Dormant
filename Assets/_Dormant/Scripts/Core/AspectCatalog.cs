using System.Collections.Generic;
using UnityEngine;

namespace Dormant.Core
{
    public enum AspectPower { None, ShadowStep, FrostLance, TitansMight }

    /// <summary>One Aspect: its passive, its active power (Q / RB) and its Flaw. Stat parts are applied in PlayerStats.Recalculate,
    /// the power and the Flaw's behaviour in Dormant.Player.AspectAbility.</summary>
    public class AspectInfo
    {
        public string name;
        public string rank;               // Aspect Rank, as the Spell names it: Common / Rare / Divine
        public string description;
        public string[] abilities;        // ability names, shown on the status runes (passive first, then the power)
        public string[] abilityText;      // one line per ability
        public string flaw;
        public string flawText;

        // passive stat effects (and stat Flaws)
        public int damage;                // + melee damage
        public float attackSpeed;         // + attack speed (0.1 = +10%)
        public int maxHealth;             // + / - health diamonds
        public float essenceGain;         // + essence gain (0.2 = +20%)
        public float crit;                // + crit chance (0.1 = +10%)
        public float maxStamina;          // + / - stamina

        // the active power on Q / RB
        public AspectPower power;
        public float essenceCost;
        public float staminaCost;
        public float cooldown;
        public Color color = Color.white; // HUD + effects tint
    }

    /// <summary>
    /// The three Aspects the First Nightmare can awaken. The appraisal grade picks one:
    /// D / C -> Titan (Common), B -> Glacier (Rare), A / S -> Shade (Divine; S also earns a True Name).
    /// </summary>
    public static class AspectCatalog
    {
        public static readonly AspectInfo Titan = new AspectInfo
        {
            name = "Titan",
            rank = "Common",
            description = "The Nightmare could not break your body, so your body grew to break it instead. You hit like a falling wall.",
            abilities = new[] { "Titan's Frame", "Titan's Might" },
            abilityText = new[] { "+1 melee damage, +25 max stamina.", "[Q] Your body surges with power for 30 seconds: +14 Strength and +8 Dexterity. Recharges in 60 seconds." },
            flaw = "Endless Hunger",
            flawText = "Go 45 seconds without landing a hit and the hunger takes 1 health (never the last one).",
            damage = 1, maxStamina = 25f,
            power = AspectPower.TitansMight, cooldown = 60f,
            color = new Color(0.96f, 0.62f, 0.30f, 1f),
        };

        public static readonly AspectInfo Glacier = new AspectInfo
        {
            name = "Glacier",
            rank = "Rare",
            description = "Something cold settled in your chest in the dark water and never left. Where you stand, the world slows down.",
            abilities = new[] { "Glacial Body", "Frost Lance" },
            abilityText = new[] { "+1 max health.", "[Q] Hurl a spear of ice: 65 damage, and the target is frozen to a crawl for 3 seconds. Costs 25 essence." },
            flaw = "Cold Blood",
            flawText = "Your body never warms up: -20 max stamina.",
            maxHealth = 1, maxStamina = -20f,
            power = AspectPower.FrostLance, essenceCost = 25f, cooldown = 3f,
            color = new Color(0.56f, 0.86f, 1f, 1f),
        };

        public static readonly AspectInfo Shade = new AspectInfo
        {
            name = "Shade",
            rank = "Divine",
            description = "You walked out of the Nightmare with a darkness that moves when you do. It answers you, and it waits for your command.",
            abilities = new[] { "Umbral Edge", "Shadow Step" },
            abilityText = new[] { "+2 melee damage, +10% critical chance.", "[Q] Melt into shadow and reappear behind your target (or ahead). Your next hit deals 45 more damage. Costs 20 essence." },
            flaw = "Light-Shy",
            flawText = "Near a campfire or with a lantern lit, you deal 3 less damage.",
            damage = 2, crit = 0.10f,
            power = AspectPower.ShadowStep, essenceCost = 20f, cooldown = 4f,
            color = new Color(0.62f, 0.46f, 0.96f, 1f),
        };

        public static readonly AspectInfo[] All = { Titan, Glacier, Shade };

        public static AspectInfo Find(string aspectName)
        {
            if (string.IsNullOrEmpty(aspectName)) return null;
            foreach (var a in All) if (a.name == aspectName) return a;
            return null;
        }

        public static AspectInfo ForGrade(string grade)
        {
            switch (grade)
            {
                case "S":
                case "A": return Shade;
                case "B": return Glacier;
                default: return Titan;
            }
        }

        /// <summary>Soul shards granted on top of the chapter reward.</summary>
        public static int ShardBonus(string grade)
        {
            switch (grade)
            {
                case "S": return 150;
                case "A": return 100;
                case "B": return 60;
                case "C": return 30;
                default: return 10;
            }
        }

        public const string TrueNameForS = "Warden's Bane";
    }

    /// <summary>The Spell's verdict on the First Nightmare: per-category scores, the total, and the grade.</summary>
    public class AppraisalResult
    {
        public class Line
        {
            public string label;
            public string value;
            public float score;          // 0..1
            public bool counted = true;  // false: nothing to judge (e.g. no creatures in this Nightmare)
        }

        public readonly List<Line> lines = new List<Line>();
        public string bossVerdict;
        public int percent;
        public string grade;
        public AspectInfo aspect;
        public string trueName = "";
        public int shardBonus;

        // the story (First Nightmare as a story chapter): empty / null when the run had no story
        public string ratingWord = "";            // Meagre / Adequate / Commendable / Excellent / Glorious
        public string remark = "";                // the Spell's one-line verdict
        public List<string> account = new List<string>();   // what the run did, in sentences
        public List<string> kills = new List<string>();     // the Spell's kill list
        public bool story;
    }

    public static class NightmareAppraisal
    {
        // Weights of each category (they are scaled so the counted ones add up to 100)
        const float WSurvival = 25f, WSwiftness = 15f, WResilience = 15f, WSlaughter = 15f, WDiscovery = 10f, WGuardian = 20f;
        // ... and when the Nightmare was played as a story, Fate (how far the run bent fate) weighs the most
        const float SFate = 40f, SSurvival = 15f, SSwiftness = 5f, SResilience = 10f, SSlaughter = 10f, SDiscovery = 10f, SGuardian = 10f;

        public static string RatingWord(string grade)
        {
            switch (grade)
            {
                case "S": return "Glorious";
                case "A": return "Excellent";
                case "B": return "Commendable";
                case "C": return "Adequate";
                default: return "Meagre";
            }
        }

        public static AppraisalResult Evaluate(NightmareRecord r, int secretsFound, int secretsTotal)
        {
            var res = new AppraisalResult();
            float earned = 0f, possible = 0f;
            bool story = r.deeds != null && r.deeds.Count > 0;
            res.story = story;
            float wSurv = story ? SSurvival : WSurvival, wSwift = story ? SSwiftness : WSwiftness, wRes = story ? SResilience : WResilience;
            float wSlay = story ? SSlaughter : WSlaughter, wDisc = story ? SDiscovery : WDiscovery, wGuard = story ? SGuardian : WGuardian;

            void Add(string label, string value, float score, float weight, bool counted)
            {
                res.lines.Add(new AppraisalResult.Line { label = label, value = value, score = Mathf.Clamp01(score), counted = counted });
                if (!counted) return;
                earned += Mathf.Clamp01(score) * weight;
                possible += weight;
            }

            if (story)
            {
                float fate = Mathf.Clamp01(r.fate / Dormant.Story.FateLedger.FateMax);
                Add("Fate", Mathf.RoundToInt(fate * 100f) + "%", fate, SFate, true);
            }
            Add("Deaths", r.deaths.ToString(), Steps(r.deaths, new[] { 0f, 1f, 2f, 3f }, new[] { 1f, 0.7f, 0.45f, 0.25f }, 0f), wSurv, true);
            float[] timeSteps = story ? new[] { 30f, 40f, 50f, 70f } : new[] { 5f, 8f, 12f, 20f };   // a story run is longer
            Add("Time in the Nightmare", Clock(r.seconds), Steps(r.seconds / 60f, timeSteps, new[] { 1f, 0.75f, 0.5f, 0.25f }, 0.1f), wSwift, true);
            float[] dmgSteps = story ? new[] { 4f, 8f, 14f, 22f } : new[] { 2f, 4f, 8f, 14f };
            Add("Damage taken", r.damageTaken.ToString(), Steps(r.damageTaken, dmgSteps, new[] { 1f, 0.7f, 0.45f, 0.2f }, 0.05f), wRes, true);

            bool anyEnemies = r.enemiesTotal > 0;
            Add("Creatures slain", anyEnemies ? $"{r.kills} / {r.enemiesTotal}" : "—",
                anyEnemies ? r.kills / (float)r.enemiesTotal : 0f, wSlay, anyEnemies);

            bool anySecrets = secretsTotal > 0;
            Add("Relics discovered", anySecrets ? $"{secretsFound} / {secretsTotal}" : "—",
                anySecrets ? secretsFound / (float)secretsTotal : 0f, wDisc, anySecrets);

            // The guardian: how cleanly, how fast, and without falling to it
            float hits = r.bossHitsTaken == 0 ? 0.6f : r.bossHitsTaken <= 2 ? 0.4f : r.bossHitsTaken <= 4 ? 0.2f : 0.05f;
            float speed = r.bossSeconds <= 45f ? 0.25f : r.bossSeconds <= 90f ? 0.15f : r.bossSeconds <= 150f ? 0.05f : 0f;
            float unbroken = r.deathsDuringBoss == 0 ? 0.15f : 0f;
            res.bossVerdict = BossVerdict(r);
            Add(story ? Dormant.Story.StoryNames.MountainKing : "The Guardian", res.bossVerdict, hits + speed + unbroken, wGuard, r.bossDefeated);

            res.percent = possible > 0f ? Mathf.RoundToInt(earned / possible * 100f) : 0;
            res.grade = res.percent >= 90 ? "S" : res.percent >= 75 ? "A" : res.percent >= 55 ? "B" : res.percent >= 35 ? "C" : "D";
            res.aspect = AspectCatalog.ForGrade(res.grade);
            res.shardBonus = AspectCatalog.ShardBonus(res.grade);
            if (res.grade == "S") res.trueName = story ? Dormant.Story.StoryNames.TrueNameForS : AspectCatalog.TrueNameForS;
            res.ratingWord = RatingWord(res.grade);
            if (story)
            {
                res.remark = Dormant.Story.FateLedger.Remark();
                res.account = Dormant.Story.FateLedger.Account();
                res.kills = Dormant.Story.FateLedger.KillList();
            }
            return res;
        }

        static string BossVerdict(NightmareRecord r)
        {
            string how;
            if (r.bossHitsTaken == 0) how = "Untouched";
            else if (r.deathsDuringBoss == 0 && r.bossHitsTaken <= 2) how = "Unbroken";
            else if (r.deathsDuringBoss == 0) how = "Hard-fought";
            else how = "Fell, rose again";
            return $"{how} · {Clock(r.bossSeconds)}";
        }

        /// <summary>First threshold the value is at or under wins; above all of them -> fallback.</summary>
        static float Steps(float value, float[] limits, float[] scores, float fallback)
        {
            for (int i = 0; i < limits.Length; i++) if (value <= limits[i]) return scores[i];
            return fallback;
        }

        public static string Clock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.RoundToInt(seconds));
            return $"{s / 60}:{s % 60:00}";
        }
    }
}
