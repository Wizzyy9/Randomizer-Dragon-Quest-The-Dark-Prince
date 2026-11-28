using MelonLoader;

namespace DQM3Randomizer
{
    /// <summary>
    /// All configuration options for the DQM3 Randomizer, backed by MelonPreferences.
    /// The generated .cfg file lives in:
    ///   &lt;GameRoot&gt;\UserData\DQM3Randomizer.cfg
    /// Edit it before launching the game to change options.
    /// </summary>
    public static class RandomizerConfig
    {
        private const string CATEGORY = "DQM3Randomizer";

        // ── Core ─────────────────────────────────────────────────────────────────
        /// <summary>Seed string. "0" or empty string = auto-generate from DateTime ticks.</summary>
        public static MelonPreferences_Entry<string> Seed;

        // ── Feature toggles ───────────────────────────────────────────────────────
        /// <summary>Randomize which monsters appear in the wild.</summary>
        public static MelonPreferences_Entry<bool> RandomizeWildMonsters;

        /// <summary>Randomize which monsters can be scouted (and their scout chance).</summary>
        public static MelonPreferences_Entry<bool> RandomizeScouting;

        /// <summary>Randomize synthesis (formulation) result monsters.</summary>
        public static MelonPreferences_Entry<bool> RandomizeSynthesis;

        /// <summary>Randomize the starting monster given to the player.</summary>
        public static MelonPreferences_Entry<bool> RandomizeStarter;

        /// <summary>Randomize wild monster stats (×0.25 to ×4 per stat).</summary>
        public static MelonPreferences_Entry<bool> RandomizeStats;

        /// <summary>Random items in chests and on the ground (key items untouched).</summary>
        public static MelonPreferences_Entry<bool> RandomizeItems;

        /// <summary>Random size (0–99 % of the species range) for each wild monster.</summary>
        public static MelonPreferences_Entry<bool> RandomizeSize;

        /// <summary>Randomize skill sets learned by monsters.</summary>
        public static MelonPreferences_Entry<bool> RandomizeSkills;

        // ── Consistency options ───────────────────────────────────────────────────
        /// <summary>When randomizing, replace monsters only within the same rank tier.</summary>
        public static MelonPreferences_Entry<bool> KeepRankConsistency;

        /// <summary>When randomizing, replace monsters only within the same family.</summary>
        public static MelonPreferences_Entry<bool> KeepFamilyConsistency;

        // ── Challenge mode ────────────────────────────────────────────────────────
        /// <summary>All wild/enemy monsters have 150% base stats (harder encounters).</summary>
        public static MelonPreferences_Entry<bool> ChallengeStrongerMonsters;

        /// <summary>All monsters give 50% of normal XP.</summary>
        public static MelonPreferences_Entry<bool> ChallengeReducedXP;

        /// <summary>All monsters give 200% of normal XP (speed-run friendly).</summary>
        public static MelonPreferences_Entry<bool> ChallengeIncreasedXP;

        /// <summary>Wild monsters spawn at higher ranks than normal.</summary>
        public static MelonPreferences_Entry<bool> ChallengeHigherRanks;

        /// <summary>Allow boss monsters to appear in the wild monster pool.</summary>
        public static MelonPreferences_Entry<bool> EnableBossMonsters;

        // ─────────────────────────────────────────────────────────────────────────
        public static void Initialize()
        {
            var cat = MelonPreferences.CreateCategory(CATEGORY, "DQM3 Randomizer Settings");

            // Core
            Seed                      = cat.CreateEntry("Seed",                      "0",   "Seed (0 or empty = auto)");

            // Feature toggles
            RandomizeWildMonsters     = cat.CreateEntry("RandomizeWildMonsters",     true,  "Randomize wild monsters");
            RandomizeScouting         = cat.CreateEntry("RandomizeScouting",         true,  "Randomize scout chances/targets");
            RandomizeSynthesis        = cat.CreateEntry("RandomizeSynthesis",        false, "Randomize synthesis results");
            RandomizeStarter          = cat.CreateEntry("RandomizeStarter",          false, "Randomize starting monster");
            RandomizeSkills           = cat.CreateEntry("RandomizeSkills",           false, "Randomize monster skill sets");
            RandomizeItems            = cat.CreateEntry("RandomizeItems",            false, "Random items in chests and on the ground");
            RandomizeSize             = cat.CreateEntry("RandomizeSize",             false, "Random size for wild monsters");
            RandomizeStats            = cat.CreateEntry("RandomizeStats",            false, "Full random wild monster stats (1 to 999)");

            // Consistency
            KeepRankConsistency       = cat.CreateEntry("KeepRankConsistency",       true,  "Replace within same rank tier");
            KeepFamilyConsistency     = cat.CreateEntry("KeepFamilyConsistency",     false, "Replace within same family");

            // Challenge
            ChallengeStrongerMonsters = cat.CreateEntry("ChallengeStrongerMonsters", false, "Wild monsters have 150% stats");
            ChallengeReducedXP        = cat.CreateEntry("ChallengeReducedXP",        false, "50% XP from all battles");
            ChallengeIncreasedXP      = cat.CreateEntry("ChallengeIncreasedXP",      false, "200% XP from all battles");
            ChallengeHigherRanks      = cat.CreateEntry("ChallengeHigherRanks",      false, "Wild monsters spawn at higher ranks");
            EnableBossMonsters        = cat.CreateEntry("EnableBossMonsters",         false, "Include boss monsters in wild pool");

            MelonPreferences.Save();
            MelonLogger.Msg("[Config] MelonPreferences initialized.");
        }
    }
}
