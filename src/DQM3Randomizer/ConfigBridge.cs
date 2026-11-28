using System;
using System.IO;
using MelonLoader;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

// ─────────────────────────────────────────────────────────────────────────────
// ConfigBridge.cs
// Lit le fichier de configuration JSON généré par l'interface Python (app.py).
// Ce fichier est écrit dans le dossier Mods du jeu quand l'utilisateur clique
// sur "Randomiser" dans l'UI Python.
//
// Communication Python → C# :
//   Python écrit  : <GameRoot>/Mods/DQM3Randomizer_config.json
//   C# lit        : même fichier au démarrage du mod
//
// Si le fichier n'existe pas, le mod utilise les MelonPreferences (.cfg).
// ─────────────────────────────────────────────────────────────────────────────

namespace DQM3Randomizer
{
    /// <summary>
    /// Structure de configuration exportée par l'interface Python.
    /// </summary>
    public class PythonConfig
    {
        public int    seed                 { get; set; } = 0;
        public bool   randomize_wild       { get; set; } = true;
        public bool   randomize_scouting   { get; set; } = false;
        public bool   randomize_synthesis  { get; set; } = false;
        public bool   randomize_starter    { get; set; } = false;
        public bool   randomize_skills     { get; set; } = false;
        public bool   randomize_stats      { get; set; } = false;
        public bool   randomize_size       { get; set; } = false;
        public bool   randomize_items      { get; set; } = false;
        public bool   keep_rank            { get; set; } = true;
        public bool   keep_family          { get; set; } = false;
        public bool   allow_bosses         { get; set; } = false;
        public bool   challenge_stronger   { get; set; } = false;
        public bool   challenge_reduced_xp { get; set; } = false;
        public bool   challenge_increased_xp { get; set; } = false;
    }

    /// <summary>
    /// Lit et applique la config Python si disponible.
    /// </summary>
    public static class ConfigBridge
    {
        private const string CONFIG_FILENAME = "DQM3Randomizer_config.json";

        /// <summary>
        /// Tente de lire le fichier JSON généré par Python.
        /// Retourne null si le fichier n'existe pas ou est invalide.
        /// </summary>
        public static PythonConfig? TryLoad()
        {
            try
            {
                string gameDir = AppDomain.CurrentDomain.BaseDirectory;
                string modsDir = Path.Combine(gameDir, "Mods");
                string cfgPath = Path.Combine(modsDir, CONFIG_FILENAME);

                if (!File.Exists(cfgPath))
                {
                    MelonLogger.Msg($"[ConfigBridge] Pas de config Python trouvée ({cfgPath}).");
                    MelonLogger.Msg("[ConfigBridge] Utilisation des MelonPreferences (.cfg) à la place.");
                    return null;
                }

                string json = File.ReadAllText(cfgPath);

                // Parse simple sans JsonConvert pour compatibilité IL2CPP
                var jobj = JObject.Parse(json);

                var cfg = new PythonConfig
                {
                    seed                  = jobj["seed"]?.Value<int>()   ?? 0,
                    randomize_wild        = jobj["randomize_wild"]?.Value<bool>()       ?? true,
                    randomize_scouting    = jobj["randomize_scouting"]?.Value<bool>()   ?? false,
                    randomize_synthesis   = jobj["randomize_synthesis"]?.Value<bool>()  ?? false,
                    randomize_starter     = jobj["randomize_starter"]?.Value<bool>()    ?? false,
                    randomize_skills      = jobj["randomize_skills"]?.Value<bool>()     ?? false,
                    randomize_stats       = jobj["randomize_stats"]?.Value<bool>()      ?? false,
                    randomize_size        = jobj["randomize_size"]?.Value<bool>()       ?? false,
                    randomize_items       = jobj["randomize_items"]?.Value<bool>()      ?? false,
                    keep_rank             = jobj["keep_rank"]?.Value<bool>()             ?? true,
                    keep_family           = jobj["keep_family"]?.Value<bool>()           ?? false,
                    allow_bosses          = jobj["allow_bosses"]?.Value<bool>()          ?? false,
                    challenge_stronger    = jobj["challenge_stronger"]?.Value<bool>()    ?? false,
                    challenge_reduced_xp  = jobj["challenge_reduced_xp"]?.Value<bool>() ?? false,
                    challenge_increased_xp = jobj["challenge_increased_xp"]?.Value<bool>() ?? false,
                };

                MelonLogger.Msg($"[ConfigBridge] Config Python chargée — Seed: {cfg.seed}");
                return cfg;
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[ConfigBridge] Erreur lecture config Python: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Applique la config Python aux MelonPreferences et retourne la seed.
        /// Si cfg est null, retourne la seed des MelonPreferences.
        /// </summary>
        public static int ApplyAndGetSeed(PythonConfig? cfg)
        {
            if (cfg == null)
            {
                // Utiliser les prefs existantes
                string seedStr = RandomizerConfig.Seed.Value;
                if (int.TryParse(seedStr, out int s) && s > 0)
                    return s;
                return (int)(DateTime.Now.Ticks % 999_999_999);
            }

            // Override les prefs avec la config Python
            RandomizerConfig.RandomizeWildMonsters.Value   = cfg.randomize_wild;
            RandomizerConfig.RandomizeScouting.Value       = cfg.randomize_scouting;
            RandomizerConfig.RandomizeSynthesis.Value      = cfg.randomize_synthesis;
            RandomizerConfig.RandomizeStarter.Value        = cfg.randomize_starter;
            RandomizerConfig.RandomizeSkills.Value         = cfg.randomize_skills;
            RandomizerConfig.RandomizeStats.Value          = cfg.randomize_stats;
            RandomizerConfig.RandomizeSize.Value           = cfg.randomize_size;
            RandomizerConfig.RandomizeItems.Value          = cfg.randomize_items;
            RandomizerConfig.KeepRankConsistency.Value     = cfg.keep_rank;
            RandomizerConfig.KeepFamilyConsistency.Value   = cfg.keep_family;
            RandomizerConfig.EnableBossMonsters.Value      = cfg.allow_bosses;
            RandomizerConfig.ChallengeStrongerMonsters.Value = cfg.challenge_stronger;
            RandomizerConfig.ChallengeReducedXP.Value      = cfg.challenge_reduced_xp;
            RandomizerConfig.ChallengeIncreasedXP.Value   = cfg.challenge_increased_xp;

            int seed = cfg.seed > 0 ? cfg.seed
                                    : (int)(DateTime.Now.Ticks % 999_999_999);

            MelonLogger.Msg($"[ConfigBridge] Config appliquée — Seed finale: {seed}");
            return seed;
        }
    }
}
