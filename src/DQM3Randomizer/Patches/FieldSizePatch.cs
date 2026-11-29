using System;
using System.Collections.Generic;
using HarmonyLib;
using Il2CppScene.Field;
using MelonLoader;
using UnityEngine;

// ─────────────────────────────────────────────────────────────────────────────
// FieldSizePatch.cs — Taille aléatoire visible SUR LA CARTE (+ même taille au combat)
//
// Constats (logs) :
//   • Sur la carte, l'échelle du modèle NE dépend PAS de la taille (même échelle pour une
//     taille 1 ou 98) : setSize ne change rien visuellement.
//   • Le jeu place souvent un monstre 2 fois de suite (setPointData appelé 2×).
//   • La formule Parameter.MonsterModel.scale(taille) donnait des facteurs absurdes
//     (taille quasi nulle → division) → monstre "monumental". Abandonnée.
//
// Méthode actuelle :
//   1. Monster.setPointData : tirage d'une taille 0–99 pour ce monstre (+ setSize pour que
//      la valeur suive le monstre).
//   2. SingleMonsterManagerBase.lateUpdate : on mémorise UNE FOIS l'échelle naturelle du
//      modèle (par Transform, pour ne jamais cumuler), puis on impose
//      échelle = naturelle × facteur(taille), facteur allant de ×0.5 (taille 0) à ×2 (taille 99).
//   3. Combat : MonsterEncount.involvePointMonsters reçoit le gestionnaire du monstre TOUCHÉ
//      → on retient (ennemi, taille) et WildState.ProcessArray applique cette taille au
//      monstre correspondant du groupe.
// ─────────────────────────────────────────────────────────────────────────────

namespace DQM3Randomizer.Patches
{
    internal sealed class FieldSizeEntry
    {
        public Monster? Monster;
        public int New;
        public Vector3 LastRoot;
        public int StableFrames;
        public bool HasTarget;
        public Vector3 Target;
    }

    internal static class FieldSizeState
    {
        private static readonly System.Random Rng = new System.Random();
        public static readonly Dictionary<IntPtr, FieldSizeEntry> ByMonster = new();
        // échelle naturelle de chaque modèle (capturée une seule fois)
        public static readonly Dictionary<IntPtr, Vector3> NaturalScale = new();

        // Monstres de la carte entraînés dans la rencontre en cours (touché + voisins/groupe) :
        // (ennemi, taille sur la carte), consommés un par un par WildState.ProcessArray.
        public static readonly List<(int id, int size)> Pending = new();

        public const float MinFactor = 0.5f, MaxFactor = 2.0f;

        /// <summary>×0.5 à ×2 sur une échelle logarithmique (taille 50 ≈ ×1).</summary>
        public static float Factor(int size)
        {
            float t = Mathf.Clamp01(size / 99f);
            return MinFactor * Mathf.Pow(MaxFactor / MinFactor, t);
        }

        public static int Draw(int enemyId)
        {
            int min = 0, max = 99;
            var core = DQM3RandomizerMod.Core;
            var e = MonsterDatabase.Get(enemyId);
            var s = MonsterDatabase.GetSpecies(core?.CurrentKind(enemyId) ?? e?.Kind ?? -1);
            if (s != null && s.SizeMax > 0 && s.SizeMax >= s.SizeMin) { min = s.SizeMin; max = s.SizeMax; }
            return Rng.Next(min, max + 1);
        }

        /// <summary>Nouvelle rencontre : oublie les monstres de la rencontre précédente.</summary>
        public static void ClearPending() { Pending.Clear(); _pendingMonsters.Clear(); }
        private static readonly HashSet<IntPtr> _pendingMonsters = new();

        /// <summary>Ajoute un monstre de la carte entraîné dans le combat (touché ou voisin).</summary>
        public static void AddInvolved(SingleMonsterManagerBase? manager)
        {
            try
            {
                var m = manager?._currentMonster_k__BackingField;
                if (m == null || !ByMonster.TryGetValue(m.Pointer, out var st)) return;
                if (!_pendingMonsters.Add(m.Pointer)) return; // déjà compté (touché + liste)
                int id = -1;
                try { id = (int)m.enemyId; } catch { }
                if (id <= 0) return;
                Pending.Add((id, st.New));
            }
            catch { }
        }

        public static void AddInvolved(Il2CppSystem.Collections.Generic.List<SingleMonsterManagerBase>? managers)
        {
            if (managers == null) return;
            try
            {
                for (int i = 0; i < managers.Count; i++) AddInvolved(managers[i]);
            }
            catch { }
        }

        /// <summary>Taille sur la carte d'un monstre de ce type entraîné dans le combat (consommée).</summary>
        public static int? TakePending(int enemyId)
        {
            for (int i = 0; i < Pending.Count; i++)
            {
                if (Pending[i].id != enemyId) continue;
                int size = Pending[i].size;
                Pending.RemoveAt(i);
                return size;
            }
            return null;
        }
    }

    /// <summary>Placement d'un monstre sur son point : tirage de la taille.</summary>
    [HarmonyPatch(typeof(Monster), nameof(Monster.setPointData))]
    public static class FieldSizePatch
    {
        private static int _logged, _errors;

        public static void Postfix(Monster __instance)
        {
            if (!RandomizerConfig.RandomizeSize.Value) return;
            try
            {
                if (__instance == null) return;
                int enemyId = -1;
                try { enemyId = (int)__instance.enemyId; } catch { }

                int size = FieldSizeState.Draw(enemyId);
                try { __instance.setSize(size); } catch { }

                if (FieldSizeState.ByMonster.Count > 500) FieldSizeState.ByMonster.Clear();
                FieldSizeState.ByMonster[__instance.Pointer] = new FieldSizeEntry { Monster = __instance, New = size };

                if (_logged++ < 6)
                    MelonLogger.Msg($"[Size] Placement : {WildState.Describe(enemyId)} → taille {size} (×{FieldSizeState.Factor(size):0.00})");
            }
            catch (Exception ex)
            {
                if (_errors++ < 3) MelonLogger.Warning($"[Size] Placement : {ex.Message}");
            }
        }
    }

    /// <summary>
    /// Chaque frame (appelé depuis DQM3RandomizerMod.OnLateUpdate) : impose
    /// échelle naturelle × facteur(taille) à TOUS les monstres de carte enregistrés.
    /// (Avant : postfix de SingleMonsterManagerBase.lateUpdate, qui n'est pas appelé pour
    ///  tous les monstres — ex. membres de groupe → certains gardaient leur taille normale.)
    /// </summary>
    public static class FieldScaleUpdater
    {
        private static int _errors;
        private static readonly List<IntPtr> _dead = new();

        public static void ApplyAll()
        {
            if (!RandomizerConfig.RandomizeSize.Value || FieldSizeState.ByMonster.Count == 0) return;
            _dead.Clear();
            foreach (var kv in FieldSizeState.ByMonster)
            {
                if (!Apply(kv.Value)) _dead.Add(kv.Key);
            }
            foreach (var p in _dead) FieldSizeState.ByMonster.Remove(p);
        }

        /// <summary>Renvoie false si le monstre n'existe plus (à oublier).</summary>
        private static bool Apply(FieldSizeEntry st)
        {
            try
            {
                var m = st.Monster;
                if (m == null) return false;
                var tr = m._transform_k__BackingField;
                if (tr == null) return true; // pas encore instancié

                if (!st.HasTarget)
                {
                    IntPtr key = tr.Pointer;
                    if (!FieldSizeState.NaturalScale.TryGetValue(key, out var natural))
                    {
                        // Attendre que l'échelle soit stable (fin de l'animation d'apparition)
                        Vector3 cur = tr.localScale;
                        if (cur.sqrMagnitude < 1e-4f) return true;
                        if ((cur - st.LastRoot).sqrMagnitude < 1e-8f) st.StableFrames++;
                        else { st.StableFrames = 0; st.LastRoot = cur; }
                        if (st.StableFrames < 3) return true;
                        natural = cur;
                        FieldSizeState.NaturalScale[key] = natural;
                    }
                    st.Target = natural * FieldSizeState.Factor(st.New);
                    st.HasTarget = true;
                }

                if ((tr.localScale - st.Target).sqrMagnitude > 1e-8f)
                    tr.localScale = st.Target;
                return true;
            }
            catch (Exception ex)
            {
                // objet détruit (changement de zone…) → on l'oublie
                if (_errors++ < 3) MelonLogger.Msg($"[Size] Monstre retiré du suivi : {ex.Message}");
                return false;
            }
        }
    }
}
