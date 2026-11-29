// WildMonsterPatch.cs — Version 12
//
// Depuis la v2 du moteur, la randomisation se fait en changeant l'ESPÈCE directement dans
// la table des ennemis du jeu (voir RandomizerCore.ApplyRowKinds). Les IDs des ennemis ne
// sont plus échangés, donc ce fichier ne modifie plus les groupes : il
//   1. s'assure que la table est randomisée AVANT la création du premier combat
//      (détection de la rencontre dans MonsterEncount → EnsureBuilt),
//   2. journalise le groupe final (espèce d'origine → nouvelle espèce, niveau) pour le debug.
//
// Historique utile : les constructeurs IL2CPP ne sont pas patchables avec MelonLoader, d'où
// le patch sur la méthode statique appelée par le constructeur PartyAndStandby. Le tableau
// EnemyInfo[] natif a des éléments de 12 octets (9 côté managé) : on le lit à la main.

using System;
using HarmonyLib;
using Il2Cpp;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppScene.Battle;
using Il2CppScene.Battle.Param;
using Il2CppScene.Field;
using MelonLoader;

namespace DQM3Randomizer.Patches
{
    internal static class WildState
    {
        private static long _lastEncounter = -1;

        /// <summary>Patchs de combat utiles si l'espèce OU la taille des sauvages est randomisée.</summary>
        public static bool Active => RandomizerConfig.RandomizeWildMonsters.Value || RandomizerConfig.RandomizeSize.Value;

        /// <summary>Renvoie true si c'est une NOUVELLE rencontre.</summary>
        public static bool MarkWildEncounter()
        {
            long now = Environment.TickCount64;
            if (_lastEncounter >= 0 && now - _lastEncounter < 3000) return false; // même rencontre
            _lastEncounter = now;
            MelonLogger.Msg("[Wild] ═══ Rencontre sauvage ═══");
            try { DQM3RandomizerMod.Core?.EnsureBuilt(); }
            catch (Exception ex) { MelonLogger.Warning($"[Wild] EnsureBuilt: {ex}"); }
            return true;
        }

        public static bool RecentEncounter()
            => _lastEncounter >= 0 && Environment.TickCount64 - _lastEncounter < 10_000;

        public static string Describe(int enemyId)
        {
            var e = MonsterDatabase.Get(enemyId);
            if (e == null) return $"#{enemyId}";
            var core = DQM3RandomizerMod.Core;
            int kind = core?.CurrentKind(enemyId) ?? e.Kind;
            var s = MonsterDatabase.GetSpecies(kind);
            string now = s == null ? $"kind_{kind}" : $"{s.Name} {s.RankName}/{s.TribeName}";
            string scout = e.Scoutable ? "" : ", SCOUT 0%";
            return kind == e.Kind
                ? $"{now} (#{enemyId} Nv{e.Level}{scout}, non modifié)"
                : $"{e.KindName} → {now} (#{enemyId} Nv{e.Level}{scout})";
        }

        // Tableaux déjà traités pendant la rencontre en cours (le jeu passe 2 fois le même)
        private static readonly System.Collections.Generic.HashSet<IntPtr> _processed = new();
        private static long _processedEncounter = -1;


        /// <summary>
        /// Pour chaque monstre du groupe final : journalise, et (option "Taille aléatoire")
        /// tire une nouvelle taille.
        ///
        /// La "taille" d'un EnemyInfo est un POURCENTAGE dans la fourchette de l'espèce
        /// (0–99 pour toutes les espèces d'après les données du jeu) ; la taille réelle à l'écran
        /// dépend ensuite de la taille de base de l'espèce. Après changement d'espèce, garder la
        /// valeur d'origine conserve donc déjà la taille relative : aucune conversion n'est utile.
        /// EnemyInfo natif : id à l'offset 0, size à l'offset 4.
        /// </summary>
        public static unsafe void ProcessArray(Il2CppStructArray<EnemyInfo>? arr, string src)
        {
            if (arr == null) return;
            IntPtr ptr = arr.Pointer;
            if (_processedEncounter != _lastEncounter) { _processed.Clear(); _processedEncounter = _lastEncounter; }
            if (!_processed.Add(ptr)) return; // le jeu passe 2 fois le même tableau

            int length = (int)IL2CPP.il2cpp_array_length(ptr);
            int elemSize = IL2CPP.il2cpp_array_element_size(IL2CPP.il2cpp_object_get_class(ptr));
            if (elemSize < 8) return;
            byte* data = (byte*)ptr + 4 * IntPtr.Size; // en-tête Il2CppArray
            var core = DQM3RandomizerMod.Core;
            bool randomSize = RandomizerConfig.RandomizeSize.Value;

            for (int i = 0; i < length; i++)
            {
                byte* elem = data + (long)i * elemSize;
                int id = *(int*)elem;
                if (id <= 0 || id > MonsterDatabase.MaxEnemyId) continue;

                int size = *(int*)(elem + 4);
                string sizeInfo = $" taille {size}";
                if (randomSize)
                {
                    int? mapSize = FieldSizeState.TakePending(id);
                    if (mapSize != null)
                    {
                        // Monstre visible sur la carte (touché ou voisin) : même taille qu'à l'écran
                        *(int*)(elem + 4) = mapSize.Value;
                        sizeInfo = $" taille {size}→{mapSize.Value} (celle de la carte)";
                    }
                    else
                    {
                        // Monstre ajouté au combat sans être visible sur la carte → nouveau tirage
                        int newSize = FieldSizeState.Draw(id);
                        *(int*)(elem + 4) = newSize;
                        sizeInfo = $" taille {size}→{newSize} (aléatoire)";
                    }
                }
                MelonLogger.Msg($"[Wild] {src}[{i}] {Describe(id)}{sizeInfo}");
            }
        }
    }

    // ── Détection d'une rencontre sauvage ────────────────────────────────────

    [HarmonyPatch(typeof(MonsterEncount), "involvePointMonsters")]
    public static class WildInvolvePointMonstersPatch
    {
        // __result = gestionnaires des monstres de la carte entraînés dans le combat
        public static void Postfix(Il2CppSystem.Collections.Generic.List<SingleMonsterManagerBase> __result,
                                   SingleMonsterManagerBase manager_of_encounted_monster)
        {
            if (!WildState.Active) return;
            bool isNew = WildState.MarkWildEncounter();
            if (!RandomizerConfig.RandomizeSize.Value) return;
            if (isNew)
            {
                FieldSizeState.ClearPending();
                FieldSizeState.AddInvolved(manager_of_encounted_monster); // le monstre touché
            }
            FieldSizeState.AddInvolved(__result);                        // ses voisins visibles
        }
    }

    [HarmonyPatch(typeof(MonsterEncount), "involveMonsters")]
    public static class WildInvolveMonstersPatch
    {
        public static void Postfix(Il2CppSystem.Collections.Generic.List<SingleMonsterManagerBase> __result)
        {
            if (!WildState.Active) return;
            WildState.MarkWildEncounter();
            if (RandomizerConfig.RandomizeSize.Value) FieldSizeState.AddInvolved(__result);
        }
    }

    [HarmonyPatch(typeof(MonsterEncount), "tryFillEnemySlot")]
    public static class WildTryFillSlotPatch
    {
        public static void Postfix()
        {
            if (WildState.Active) WildState.MarkWildEncounter();
        }
    }

    // ── Groupe final : journal + conversion de la taille vers la nouvelle espèce ──

    [HarmonyPatch(typeof(PartyAndStandby),
        "Method_Internal_Static_Void_eTeam_Il2CppReferenceArray_1_Monster_Il2CppStructArray_1_EnemyInfo_0")]
    public static class WildBattlePartyPatch
    {
        public static void Prefix(eTeam team, Il2CppStructArray<EnemyInfo> enemy_infos)
        {
            if (!WildState.Active) return;
            try
            {
                if (enemy_infos == null || enemy_infos.Length == 0 || !WildState.RecentEncounter()) return;
                WildState.ProcessArray(enemy_infos, team.ToString());
            }
            catch (Exception ex) { MelonLogger.Warning($"[Wild] PartyAndStandby: {ex.Message}"); }
        }
    }
}
