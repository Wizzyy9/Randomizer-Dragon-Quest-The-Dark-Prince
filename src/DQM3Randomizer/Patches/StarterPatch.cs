using System;
using HarmonyLib;
using Il2Cpp;
using Il2CppScenarioScript;
using MelonLoader;

// ─────────────────────────────────────────────────────────────────────────────
// StarterPatch.cs — Monstre de départ
//
// On intercepte l'ajout de n'importe quel monstre à la réserve
// (SaveData.Monsters.add / tryAddInPartyOrStandby) : si le joueur n'a encore AUCUN
// monstre, c'est le starter → on change son espèce sur le "Body" (champ anti-triche
// _kind) puis on recalcule le hash anti-triche. Niveau et stats restent ceux du jeu.
// ─────────────────────────────────────────────────────────────────────────────

namespace DQM3Randomizer.Patches
{
    internal static class StarterLogic
    {
        // Un même Body peut passer par tryAddInPartyOrStandby PUIS add : ne le traiter qu'une fois.
        private static readonly System.Collections.Generic.HashSet<IntPtr> _done = new();

        public static void TryRandomizeFirstMonster(Il2CppSaveData.Monsters monsters, MonsterParam.Body body, string src)
        {
            if (!RandomizerConfig.RandomizeStarter.Value) return;
            try
            {
                if (monsters == null || body == null) return;
                if (monsters.totalNum() != 0) return; // pas le premier monstre
                if (!_done.Add(body.Pointer)) return;

                var core = DQM3RandomizerMod.Core;
                if (core == null) return;

                int orig = (int)body.kind;
                int? pick = core.PickStarterKind(orig);
                if (pick == null)
                {
                    MelonLogger.Msg($"[Starter] Premier monstre ({MonsterDatabase.SpeciesName(orig)}) non modifié : base pas prête.");
                    return;
                }
                if (pick.Value == orig) return; // même tirage que l'original

                body._kind.value = (eMonsterKind)pick.Value;
                body.updateHash();

                var s = MonsterDatabase.GetSpecies(pick.Value);
                MelonLogger.Msg($"[Starter] Premier monstre ({src}) : {MonsterDatabase.SpeciesName(orig)} → " +
                                $"{s?.Name} ({s?.RankName}/{s?.TribeName}) ✓");
            }
            catch (Exception ex) { MelonLogger.Warning($"[Starter] {src}: {ex}"); }
        }
    }

    /// <summary>
    /// Ajout d'un monstre à la réserve : starter (premier monstre) ou recrue de scout.
    /// Partagé par les deux options (une seule fonction patchée).
    /// </summary>
    [HarmonyPatch(typeof(Il2CppSaveData.Monsters), nameof(Il2CppSaveData.Monsters.add))]
    public static class MonsterAddPatch
    {
        public static void Prefix(Il2CppSaveData.Monsters __instance, MonsterParam.Body monster)
        {
            if (ScoutLogic.TryRandomizeRecruit(monster)) return;
            StarterLogic.TryRandomizeFirstMonster(__instance, monster, "add");
        }
    }

    // tryAddInPartyOrStandby n'est PAS patchée : elle a un paramètre Nullable<ePartyOrStandby>,
    // même type de signature que joinMonster qui faisait planter le trampoline.

    // NB : NE PAS patcher EventBase.joinMonster — elle renvoie un UniTask (struct) et le
    // trampoline Il2CppInterop plante (NullReferenceException dans Buffer.Memmove → crash
    // du jeu au moment de recevoir le starter). Même risque pour toute méthode qui renvoie
    // une struct non triviale (Monsters.joinMonster renvoie un Nullable → évitée aussi).
}
