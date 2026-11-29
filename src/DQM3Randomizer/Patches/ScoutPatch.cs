using System;
using HarmonyLib;
using Il2Cpp;
using MelonLoader;

// ─────────────────────────────────────────────────────────────────────────────
// ScoutPatch.cs — Randomisation du recrutement (testé en jeu : fonctionne)
//
// ⚠ NE PAS patcher EndOfBattle.setScoutedMonster : c'est un setter trivial dont le code
//   natif est FUSIONNÉ avec des dizaines d'autres petites fonctions (CallerCount 92, plage
//   xref partagée). Le patcher détournait toutes ces fonctions → le jeu ne se lançait plus.
//
// Méthode actuelle (2 étapes, uniquement des fonctions au code natif unique) :
//   1. Scene.Battle.Main.joinMonster() — appelée quand un monstre recruté rejoint l'équipe
//      en fin de combat → on lève un signal "recrue en approche".
//   2. SaveData.Monsters.add(Body) — ajout du monstre à la réserve (déjà utilisée pour le
//      starter, prouvée sûre) → si le signal est levé, on change l'espèce du Body selon le
//      mapping "scout" (champ anti-triche _kind + updateHash). Niveau/stats conservés.
// ─────────────────────────────────────────────────────────────────────────────

namespace DQM3Randomizer.Patches
{
    internal static class ScoutLogic
    {
        private static long _pendingSince = -1;
        private const long PendingMs = 30_000;

        public static void MarkRecruitIncoming()
        {
            _pendingSince = Environment.TickCount64;
            MelonLogger.Msg("[Scout] Recrue en approche (Battle.Main.joinMonster).");
        }

        /// <summary>Appelé depuis Monsters.add. Renvoie true si le Body a été modifié.</summary>
        public static bool TryRandomizeRecruit(MonsterParam.Body body)
        {
            if (!RandomizerConfig.RandomizeScouting.Value) return false;
            if (_pendingSince < 0) return false;
            bool fresh = Environment.TickCount64 - _pendingSince <= PendingMs;
            _pendingSince = -1; // un seul monstre par recrutement
            if (!fresh || body == null) return false;

            try
            {
                var core = DQM3RandomizerMod.Core;
                if (core == null || !core.EnsureBuilt()) return false;

                int kind = (int)body.kind;
                if (!core.ScoutKindMap.TryGetValue(kind, out int target) || target == kind)
                {
                    MelonLogger.Msg($"[Scout] {MonsterDatabase.SpeciesName(kind)} : pas de remplacement (hors pool).");
                    return false;
                }

                body._kind.value = (eMonsterKind)target;
                body.updateHash();
                var s = MonsterDatabase.GetSpecies(target);
                MelonLogger.Msg($"[Scout] Recrutement : {MonsterDatabase.SpeciesName(kind)} → " +
                                $"{s?.Name} ({s?.RankName}/{s?.TribeName}) ✓");
                return true;
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[Scout] {ex}");
                return false;
            }
        }
    }

    [HarmonyPatch(typeof(Il2CppScene.Battle.Main), nameof(Il2CppScene.Battle.Main.joinMonster))]
    public static class ScoutJoinSignalPatch
    {
        public static void Prefix()
        {
            if (RandomizerConfig.RandomizeScouting.Value) ScoutLogic.MarkRecruitIncoming();
        }
    }
}
