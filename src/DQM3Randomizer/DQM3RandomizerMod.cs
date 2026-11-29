using MelonLoader;
using HarmonyLib;
using System;
using DQM3Randomizer.Patches;

[assembly: MelonInfo(typeof(DQM3Randomizer.DQM3RandomizerMod), "DQM3 Randomizer", "1.0.0", "wizzy")]
// MelonGame sans filtre strict pour compatibilité avec le nom japonais du jeu
[assembly: MelonGame()]

namespace DQM3Randomizer
{
    public class DQM3RandomizerMod : MelonMod
    {
        public static DQM3RandomizerMod Instance { get; private set; }
        public static RandomizerCore Core { get; private set; }

        private bool _initialized = false;
        private HarmonyLib.Harmony _harmony;

        public override void OnInitializeMelon()
        {
            Instance = this;
            MelonLogger.Msg("=== DQM3 Randomizer v1.0.0 ===");

            try
            {
                // Initialize configuration (MelonPreferences)
                RandomizerConfig.Initialize();
                MelonLogger.Msg($"[Config] Seed: {RandomizerConfig.Seed.Value}");
                MelonLogger.Msg($"[Config] RandomizeWildMonsters: {RandomizerConfig.RandomizeWildMonsters.Value}");
                MelonLogger.Msg($"[Config] RandomizeScouting: {RandomizerConfig.RandomizeScouting.Value}");
                MelonLogger.Msg($"[Config] RandomizeSynthesis: {RandomizerConfig.RandomizeSynthesis.Value}");

                // Lire la config Python (si elle existe) et l'appliquer
                var pythonCfg = ConfigBridge.TryLoad();
                int resolvedSeed = ConfigBridge.ApplyAndGetSeed(pythonCfg);

                // Le core lit les tables du jeu au premier combat (pas encore chargées ici)
                Core = new RandomizerCore(resolvedSeed);
                MelonLogger.Msg($"[Core] Seed: {Core.Seed} — mappings et spoiler générés au premier combat.");

                // Apply Harmony patches
                _harmony = new HarmonyLib.Harmony("com.dqm3randomizer");
                ApplyPatches();

                _initialized = true;
                MelonLogger.Msg("[Init] DQM3 Randomizer initialized successfully!");
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[Init] Failed to initialize DQM3 Randomizer: {ex}");
            }
        }

        private void ApplyPatches()
        {
            try
            {
                if (RandomizerConfig.RandomizeWildMonsters.Value || RandomizerConfig.RandomizeSize.Value)
                {
                    _harmony.PatchAll(typeof(WildInvolvePointMonstersPatch));
                    _harmony.PatchAll(typeof(WildInvolveMonstersPatch));
                    _harmony.PatchAll(typeof(WildTryFillSlotPatch));
                    _harmony.PatchAll(typeof(WildBattlePartyPatch));
                    MelonLogger.Msg("[Patches] WildMonsterPatch (détection MonsterEncount + PartyAndStandby) applied.");
                }

                if (RandomizerConfig.RandomizeSize.Value)
                {
                    _harmony.PatchAll(typeof(FieldSizePatch));
                    MelonLogger.Msg("[Patches] FieldSizePatch (taille aléatoire sur la carte) applied.");
                }

                if (RandomizerConfig.RandomizeScouting.Value)
                {
                    _harmony.PatchAll(typeof(ScoutJoinSignalPatch));
                    MelonLogger.Msg("[Patches] ScoutPatch (Battle.Main.joinMonster + Monsters.add) applied.");
                }

                // Monsters.add sert au starter ET au scout : une seule application du patch
                if (RandomizerConfig.RandomizeStarter.Value || RandomizerConfig.RandomizeScouting.Value)
                {
                    _harmony.PatchAll(typeof(MonsterAddPatch));
                    MelonLogger.Msg("[Patches] MonsterAddPatch (SaveData.Monsters.add) applied.");
                }

                if (RandomizerConfig.RandomizeSynthesis.Value)
                    MelonLogger.Msg("[Patches] Synthèse : recettes randomisées au chargement des tables du jeu.");

                if (RandomizerConfig.RandomizeItems.Value)
                    MelonLogger.Msg("[Patches] Objets : coffres et objets au sol randomisés au chargement des tables du jeu.");

                if (RandomizerConfig.RandomizeSkills.Value)
                    MelonLogger.Msg("[Patches] Compétences : compétences innées randomisées au chargement des tables du jeu.");
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[Patches] Error applying patches: {ex}");
            }
        }

        public override void OnSceneWasLoaded(int buildIndex, string sceneName)
        {
            if (!_initialized) return;

            MelonLogger.Msg($"[Scene] Scene loaded: {sceneName} (index {buildIndex})");

            try
            {
                // Randomiser la table des ennemis dès que le jeu l'a chargée (avant les combats)
                if (Core != null && !Core.Built && sceneName != "Root")
                    Core.EnsureBuilt();
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[Scene] Error in OnSceneWasLoaded: {ex}");
            }
        }

        public override void OnLateUpdate()
        {
            if (!_initialized) return;
            // Taille aléatoire visible sur la carte : échelle imposée à chaque frame
            FieldScaleUpdater.ApplyAll();
        }

        public override void OnApplicationQuit()
        {
            try
            {
                _harmony?.UnpatchSelf();
                MelonLogger.Msg("[Shutdown] DQM3 Randomizer unpatched cleanly.");
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[Shutdown] Error during shutdown: {ex}");
            }
        }
    }
}

