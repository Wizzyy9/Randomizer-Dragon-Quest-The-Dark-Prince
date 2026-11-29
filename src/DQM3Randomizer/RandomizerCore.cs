using System;
using System.Collections.Generic;
using Il2Cpp;
using MelonLoader;

namespace DQM3Randomizer
{
    /// <summary>
    /// Moteur de randomisation déterministe (même seed = même résultat).
    ///
    /// PRINCIPE (v2 — changement d'espèce) :
    ///   Chaque ligne d'ennemi sauvage "normale" de la table du jeu (Parameter.Enemy) garde son
    ///   niveau, ses stats, sa chance de scout et ses récompenses, mais on remplace son ESPÈCE.
    ///   Toutes les espèces recrutables peuvent être tirées — y compris celles qui ne
    ///   s'obtiennent normalement que par synthèse ou qui n'existent qu'en boss.
    ///   La répartition est faite pour que chaque espèce apparaisse au moins une fois tant
    ///   qu'il y a assez de lignes d'ennemis (par groupe de rang/famille si les options sont cochées).
    ///
    ///   Les compétences et actions de combat sont reprises d'une variante existante de la
    ///   nouvelle espèce (niveau le plus proche) quand il y en a une ; sinon l'ennemi garde
    ///   celles de l'espèce d'origine.
    ///
    ///   Les modifications sont faites en mémoire uniquement (rien n'est écrit dans les
    ///   fichiers du jeu) et réappliquées à chaque lancement avec la même seed.
    ///
    /// Non modifiés : boss d'histoire, combats scénarisés, monstres forts, variantes à 0% de
    /// scout, variantes cosmétiques.
    /// </summary>
    public class RandomizerCore
    {
        private readonly int _seed;
        public int Seed       => _seed;
        public int ActualSeed => _seed;

        public bool Built { get; private set; }

        /// <summary>ligne d'ennemi (eEnemy) → nouvelle espèce</summary>
        public Dictionary<int, int> RowKind { get; private set; } = new();

        /// <summary>espèce → espèce (recrutement)</summary>
        public Dictionary<int, int> ScoutKindMap { get; private set; } = new();

        // espèce ACTUELLE → lignes sources qui la portent (pour le scout)
        private readonly Dictionary<int, List<EnemyEntry>> _rowsByCurrentKind = new();

        public RandomizerCore(int seed)
        {
            _seed = seed > 0 ? seed : (int)(DateTime.Now.Ticks % 999_999_999);
            MelonLogger.Msg($"[RandomizerCore] Initialisé avec seed: {_seed}");
        }

        // ── Pools ─────────────────────────────────────────────────────────────

        /// <summary>Lignes d'ennemis qu'on a le droit de modifier (monstres sauvages normaux).</summary>
        private static bool IsSourceRow(EnemyEntry e, bool allowBosses)
        {
            if (e.Level <= 0 || e.Cosmetic || !e.CanJoin) return false;
            if (!e.Scoutable || e.EventSize > 0) return false;   // boss/histoire : jamais touchés
            return allowBosses || !e.Strong;
        }

        /// <summary>Espèces qui peuvent être tirées.</summary>
        private static bool IsTargetSpecies(SpeciesEntry s, bool allowBosses)
        {
            if (s.Cosmetic) return false;
            return s.CanJoin || allowBosses;
        }

        // ── Build ─────────────────────────────────────────────────────────────

        public bool EnsureBuilt()
        {
            if (Built) return true;
            if (!MonsterDatabase.TryLoad()) return false;
            Built = true; // même en cas d'erreur partielle, ne pas réappliquer en boucle
            SnapshotOriginals();

            bool keepRank   = RandomizerConfig.KeepRankConsistency.Value;
            bool keepFamily = RandomizerConfig.KeepFamilyConsistency.Value;
            bool bosses     = RandomizerConfig.EnableBossMonsters.Value;

            var sources = new List<EnemyEntry>();
            foreach (var e in MonsterDatabase.Enemies.Values)
                if (IsSourceRow(e, bosses)) sources.Add(e);
            sources.Sort((a, b) => a.Id.CompareTo(b.Id));

            var targets = new List<SpeciesEntry>();
            foreach (var s in MonsterDatabase.Species.Values)
                if (IsTargetSpecies(s, bosses)) targets.Add(s);
            targets.Sort((a, b) => a.Kind.CompareTo(b.Kind));

            string Key(int rank, int tribe) =>
                (keepRank ? "R" + rank + "|" : "") + (keepFamily ? "T" + tribe + "|" : "");

            // ── Monstres sauvages : espèce par ligne d'ennemi ────────────────
            RowKind = new Dictionary<int, int>();
            if (RandomizerConfig.RandomizeWildMonsters.Value)
            {
                var rng = new Random(_seed);
                var rowGroups = new SortedDictionary<string, List<EnemyEntry>>(StringComparer.Ordinal);
                foreach (var e in sources)
                {
                    string k = Key(e.Rank, e.Tribe);
                    if (!rowGroups.TryGetValue(k, out var g)) rowGroups[k] = g = new List<EnemyEntry>();
                    g.Add(e);
                }
                var spGroups = new Dictionary<string, List<int>>();
                foreach (var s in targets)
                {
                    string k = Key(s.Rank, s.Tribe);
                    if (!spGroups.TryGetValue(k, out var g)) spGroups[k] = g = new List<int>();
                    g.Add(s.Kind);
                }

                foreach (var kv in rowGroups)
                {
                    if (!spGroups.TryGetValue(kv.Key, out var species) || species.Count == 0) continue;
                    var rows = Shuffled(rng, kv.Value);
                    // On distribue les espèces "en boucle" sur un ordre mélangé : chaque espèce
                    // du groupe apparaît au moins une fois s'il y a assez de lignes.
                    var order = Shuffled(rng, species);
                    for (int i = 0; i < rows.Count; i++)
                    {
                        if (i > 0 && i % order.Count == 0) order = Shuffled(rng, species);
                        RowKind[rows[i].Id] = order[i % order.Count];
                    }
                }
                ApplyRowKinds();
            }

            // ── Synthèse : résultats des recettes ─────────────────────────────
            if (RandomizerConfig.RandomizeSynthesis.Value)
            {
                try { ApplySynthesis(targets, keepRank, keepFamily); }
                catch (Exception ex) { MelonLogger.Warning($"[Synthèse] {ex}"); }
            }

            // ── Compétences innées (après le changement d'espèce des sauvages) ──
            if (RandomizerConfig.RandomizeSkills.Value)
            {
                try { ApplySkills(); }
                catch (Exception ex) { MelonLogger.Warning($"[Compétences] {ex}"); }
            }

            // ── Objets : coffres + objets au sol ──────────────────────────────
            if (RandomizerConfig.RandomizeItems.Value)
            {
                try { ApplyItems(); }
                catch (Exception ex) { MelonLogger.Warning($"[Objets] {ex}"); }
            }

            // ── Stats aléatoires (indépendant du changement d'espèce) ────────
            if (RandomizerConfig.RandomizeStats.Value)
                ApplyRandomStats(sources);

            // index espèce actuelle → lignes (après application)
            _rowsByCurrentKind.Clear();
            foreach (var e in sources)
            {
                int kind = RowKind.TryGetValue(e.Id, out int nk) ? nk : e.Kind;
                if (!_rowsByCurrentKind.TryGetValue(kind, out var l)) _rowsByCurrentKind[kind] = l = new List<EnemyEntry>();
                l.Add(e);
            }

            // ── Recrutement : espèce → espèce (parmi celles présentes à l'état sauvage) ──
            ScoutKindMap = new Dictionary<int, int>();
            if (RandomizerConfig.RandomizeScouting.Value)
            {
                var rng = new Random(_seed + 2);
                var groups = new SortedDictionary<string, List<int>>(StringComparer.Ordinal);
                var kinds = new List<int>(_rowsByCurrentKind.Keys);
                kinds.Sort();
                foreach (int kind in kinds)
                {
                    var s = MonsterDatabase.GetSpecies(kind);
                    if (s == null) continue;
                    string k = Key(s.Rank, s.Tribe);
                    if (!groups.TryGetValue(k, out var g)) groups[k] = g = new List<int>();
                    g.Add(kind);
                }
                foreach (var g in groups.Values)
                {
                    var sh = Shuffled(rng, g);
                    for (int i = 0; i < g.Count; i++) ScoutKindMap[g[i]] = sh[i];
                }
            }

            int covered = new HashSet<int>(RowKind.Values).Count;
            MelonLogger.Msg($"[RandomizerCore] {RowKind.Count} monstres sauvages modifiés, " +
                            $"{covered}/{targets.Count} espèces présentes (rang:{keepRank}, famille:{keepFamily}, boss:{bosses}).");

            try { SpoilerLog.Write(this); }
            catch (Exception ex) { MelonLogger.Warning($"[SpoilerLog] {ex.Message}"); }
            return true;
        }

        /// <summary>Écrit les nouvelles espèces dans la table des ennemis du jeu (en mémoire).</summary>
        private void ApplyRowKinds()
        {
            int ok = 0, fail = 0, withDonor = 0;
            foreach (var kv in RowKind)
            {
                try
                {
                    if (ApplyKind(kv.Key, kv.Value)) withDonor++;
                    ok++;
                }
                catch (Exception ex)
                {
                    fail++;
                    if (fail <= 3) MelonLogger.Warning($"[RandomizerCore] Ligne #{kv.Key} : {ex.Message}");
                }
            }
            MelonLogger.Msg($"[RandomizerCore] Espèces appliquées : {ok} OK ({withDonor} avec compétences de la nouvelle espèce), {fail} échecs.");
        }

        // Actions/compétences d'ORIGINE de chaque ligne (copiées avant toute modification)
        private readonly Dictionary<int, Il2CppSystem.Collections.Generic.IReadOnlyList<eBattleAction>?> _origActions = new();
        private readonly Dictionary<int, Il2CppSystem.Collections.Generic.IReadOnlyList<eMonsterSkill>?> _origSkills = new();
        private readonly Dictionary<int, List<EnemyEntry>> _donorsByKind = new();

        private void SnapshotOriginals()
        {
            _origActions.Clear(); _origSkills.Clear(); _donorsByKind.Clear();
            foreach (var e in MonsterDatabase.Enemies.Values)
            {
                try
                {
                    var p = Parameter.get((eEnemy)e.Id);
                    if (p == null) continue;
                    _origActions[e.Id] = p._battleActions_k__BackingField;
                    _origSkills[e.Id]  = p._skills_k__BackingField;
                    if (e.Level > 0 && !e.Cosmetic)
                    {
                        if (!_donorsByKind.TryGetValue(e.Kind, out var l)) _donorsByKind[e.Kind] = l = new List<EnemyEntry>();
                        l.Add(e);
                    }
                }
                catch { }
            }
        }

        /// <summary>
        /// Change l'espèce d'une ligne d'ennemi (en mémoire) et reprend les actions/compétences
        /// d'une variante existante de la nouvelle espèce si possible. Renvoie true si un
        /// "donneur" de compétences a été trouvé.
        /// </summary>
        private bool ApplyKind(int enemyId, int kind)
        {
            var p = Parameter.get((eEnemy)enemyId);
            if (p == null) throw new Exception("ligne introuvable");
            var src = MonsterDatabase.Get(enemyId);
            p._kind_k__BackingField = (eMonsterKind)kind;

            if (!_donorsByKind.TryGetValue(kind, out var donors)) return false;
            var d = ClosestDonor(donors, src?.Level ?? 1);
            if (_origActions.TryGetValue(d.Id, out var acts) && acts != null)
                p._battleActions_k__BackingField = acts;
            if (_origSkills.TryGetValue(d.Id, out var sk) && sk != null)
                p._skills_k__BackingField = sk;
            return true;
        }

        // ── Starter (tout premier monstre de la partie) ───────────────────────

        /// <summary>
        /// Espèce aléatoire pour le starter : recrutable, même rang/famille que l'espèce
        /// d'origine selon les options. Déterministe (seed + espèce d'origine).
        /// </summary>
        public int? PickStarterKind(int originalKind)
        {
            if (!MonsterDatabase.TryLoad()) return null;
            var orig = MonsterDatabase.GetSpecies(originalKind);
            bool keepRank   = RandomizerConfig.KeepRankConsistency.Value;
            bool keepFamily = RandomizerConfig.KeepFamilyConsistency.Value;
            var pool = new List<int>();
            foreach (var s in MonsterDatabase.Species.Values)
            {
                if (!s.CanJoin || s.Cosmetic) continue;
                if (orig != null && keepRank && s.Rank != orig.Rank) continue;
                if (orig != null && keepFamily && s.Tribe != orig.Tribe) continue;
                pool.Add(s.Kind);
            }
            if (pool.Count == 0) return null;
            pool.Sort();
            var rng = new Random(unchecked(_seed * 31 + originalKind * 104729 + 13));
            return pool[rng.Next(pool.Count)];
        }

        // ── Monstres donnés par les PNJ (starter inclus) ──────────────────────

        /// <summary>ligne "cadeau" → espèce tirée (pour le log/spoiler)</summary>
        public Dictionary<int, int> GiftKind { get; } = new();

        /// <summary>
        /// Appelé juste avant qu'un événement donne un monstre (EventBase.joinMonster).
        /// Tire une espèce recrutable (même rang/famille selon les options) de façon
        /// déterministe à partir de la seed et de l'id du cadeau, puis l'applique à la ligne.
        /// Le niveau et les stats de départ prévus par le jeu sont conservés.
        /// </summary>
        public string? RandomizeGift(int enemyId)
        {
            if (!EnsureBuilt()) return null;
            if (GiftKind.ContainsKey(enemyId)) return "déjà randomisé";
            var e = MonsterDatabase.Get(enemyId);
            if (e == null) return "ligne inconnue";

            bool keepRank   = RandomizerConfig.KeepRankConsistency.Value;
            bool keepFamily = RandomizerConfig.KeepFamilyConsistency.Value;
            var pool = new List<int>();
            foreach (var s in MonsterDatabase.Species.Values)
            {
                if (!s.CanJoin || s.Cosmetic) continue;
                if (keepRank && s.Rank != e.Rank) continue;
                if (keepFamily && s.Tribe != e.Tribe) continue;
                pool.Add(s.Kind);
            }
            if (pool.Count == 0) return "aucune espèce compatible";
            pool.Sort();

            var rng = new Random(unchecked(_seed * 31 + enemyId * 7919 + 7));
            int kind = pool[rng.Next(pool.Count)];
            ApplyKind(enemyId, kind);
            GiftKind[enemyId] = kind;
            return null;
        }

        // ── Synthèse ──────────────────────────────────────────────────────────

        /// <summary>Chaque résultat de recette modifié : (recette, ancienne espèce, nouvelle espèce)</summary>
        public List<(string recipe, int from, int to)> SynthChanges { get; } = new();
        public int SynthRecipesChanged => SynthChanges.Count;

        /// <summary>
        /// FULL RANDOM : chaque résultat de recette de synthèse du jeu (en mémoire) est tiré
        /// indépendamment parmi TOUTES les espèces recrutables, sans tenir compte du rang ni de
        /// la famille (deux rangs G peuvent donner un rang X). Les options "Conserver le rang /
        /// la famille" ne s'appliquent PAS à la synthèse.
        /// Les espèces sont distribuées "en boucle" sur un ordre mélangé : chaque espèce est le
        /// résultat d'au moins une recette (il y a plus de recettes que d'espèces).
        /// Tables : FormulationKind (espèce+espèce), FormulationKindAndTribe (espèce+famille),
        /// FormulationTribe (famille+famille, un résultat par rang), FormulationFour (4 parents).
        /// Les synthèses "par défaut" (l'enfant prend l'espèce d'un parent) ne sont pas des
        /// recettes et restent inchangées.
        /// </summary>
        private void ApplySynthesis(List<SpeciesEntry> species, bool keepRank, bool keepFamily)
        {
            var pool = new List<int>();
            foreach (var s in species)
                if (s.CanJoin && !s.Cosmetic) pool.Add(s.Kind);
            pool.Sort();
            if (pool.Count == 0) return;

            var rng = new Random(_seed + 1);
            var order = Shuffled(rng, pool);
            int next = 0;
            SynthChanges.Clear();

            eMonsterKind Draw(string recipe, eMonsterKind old)
            {
                if (next > 0 && next % order.Count == 0) order = Shuffled(rng, pool);
                int k = order[next % order.Count];
                next++;
                SynthChanges.Add((recipe, (int)old, k));
                return (eMonsterKind)k;
            }

            int fail = 0;

            // Espèce + espèce
            try
            {
                var arr = Parameter.FormulationKinds.get()?._dataArray;
                if (arr != null)
                    for (int i = 0; i < arr.Length; i++)
                    {
                        var list = arr[i]?.childrens;
                        if (list == null) continue;
                        string lbl = Parents(arr[i]?._selectKindList_k__BackingField, $"recette espèces #{i}");
                    }
            }
            catch (Exception ex) { fail++; MelonLogger.Warning($"[Synthèse] FormulationKind : {ex.Message}"); }

            // Espèce + famille
            try
            {
                var arr = Parameter.FormulationKindAndTribes.get()?._dataArray;
                if (arr != null)
                    for (int i = 0; i < arr.Length; i++)
                    {
                        var r = arr[i];
                        if (r == null) continue;
                        string lbl;
                    }
            }
            catch (Exception ex) { fail++; MelonLogger.Warning($"[Synthèse] FormulationKindAndTribe : {ex.Message}"); }

            // Famille + famille (un résultat par rang)
            try
            {
                var arr = Parameter.FormulationTribes.get()?._dataArray;
                if (arr != null)
                    for (int i = 0; i < arr.Length; i++)
                    {
                        var dict = arr[i]?.childrens;
                        if (dict == null) continue;
                        for (int rank = 0; rank <= 8; rank++)
                        {
                            var key = (eMonsterRank)rank;
                            if (!dict.ContainsKey(key)) continue;
                            dict[key] = Draw($"{TribesLabel(arr[i]?._selectTribeList_k__BackingField, i)} (rang {MonsterDatabase.RankName(rank)})", dict[key]);
                        }
                    }
            }
            catch (Exception ex) { fail++; MelonLogger.Warning($"[Synthèse] FormulationTribe : {ex.Message}"); }

            // Synthèses spéciales à 4 parents
            try
            {
                var arr = Parameter.FormulationFours.get()?._dataArray;
                if (arr != null)
                    for (int i = 0; i < arr.Length; i++)
                    {
                        var r = arr[i];
                        if (r == null) continue;
                        r._children_k__BackingField = Draw(ParentsRO(r._selectKindList_k__BackingField, $"recette 4 parents #{i}"), r._children_k__BackingField);
                    }
            }
            catch (Exception ex) { fail++; MelonLogger.Warning($"[Synthèse] FormulationFour : {ex.Message}"); }

            int covered = 0;
            var seen = new HashSet<int>();
            foreach (var ch in SynthChanges) if (seen.Add(ch.to)) covered++;
            MelonLogger.Msg($"[Synthèse] FULL RANDOM : {SynthChanges.Count} résultats de recettes tirés, " +
                            $"{covered}/{pool.Count} espèces obtenables par recette, {fail} tables en échec.");
        }
        // Libellés de recettes (noms des parents, langue du jeu)
        private static string Parents(Il2CppSystem.Collections.Generic.List<eMonsterKind>? kinds, string fallback)
        {
            try
            {
                if (kinds == null || kinds.Count == 0) return fallback;
                var parts = new List<string>();
                for (int i = 0; i < kinds.Count; i++) parts.Add(MonsterDatabase.SpeciesName((int)kinds[i]));
                return string.Join(" + ", parts);
            }
            catch { return fallback; }
        }

        private static string ParentsRO(Il2CppSystem.Collections.Generic.IReadOnlyList<eMonsterKind>? kinds, string fallback)
        {
            try
            {
                if (kinds == null) return fallback;
                var asList = kinds.TryCast<Il2CppSystem.Collections.Generic.List<eMonsterKind>>();
                if (asList != null) return Parents(asList, fallback);
                var values = ReadIntArray(kinds.Pointer);
                if (values == null || values.Count == 0) return fallback;
                return string.Join(" + ", values.ConvertAll(MonsterDatabase.SpeciesName));
            }
            catch { return fallback; }
        }

        private static string TribesLabel(Il2CppSystem.Collections.Generic.List<eMonsterTribe>? tribes, int i)
        {
            try
            {
                if (tribes == null || tribes.Count == 0) return $"recette familles #{i}";
                var parts = new List<string>();
                for (int j = 0; j < tribes.Count; j++) parts.Add("famille " + MonsterDatabase.TribeName((int)tribes[j]));
                return string.Join(" + ", parts);
            }
            catch { return $"recette familles #{i}"; }
        }

        /// <summary>Lit un tableau natif d'enum (int, 4 octets) ; null si l'objet n'est pas un tableau.</summary>
        private static unsafe List<int>? ReadIntArray(IntPtr ptr)
        {
            IntPtr klass = Il2CppInterop.Runtime.IL2CPP.il2cpp_object_get_class(ptr);
            if (Il2CppInterop.Runtime.IL2CPP.il2cpp_class_get_rank(klass) != 1) return null;
            int len = (int)Il2CppInterop.Runtime.IL2CPP.il2cpp_array_length(ptr);
            int es = Il2CppInterop.Runtime.IL2CPP.il2cpp_array_element_size(klass);
            byte* data = (byte*)ptr + 4 * IntPtr.Size;
            var result = new List<int>(len);
            for (int i = 0; i < len; i++) result.Add(*(int*)(data + (long)i * es));
            return result;
        }

        // ── Compétences ───────────────────────────────────────────────────────

        /// <summary>espèce → nouvelle compétence innée (eMonsterSkill)</summary>
        public Dictionary<int, int> SkillMap { get; } = new();

        /// <summary>
        /// FULL RANDOM : chaque espèce recrutable reçoit une compétence innée tirée au hasard
        /// parmi les compétences servant déjà de compétence innée à une espèce (évite les
        /// compétences spéciales/de boss). Distribution "en boucle" : chaque compétence est
        /// attribuée au moins une fois. Ignore "Conserver le rang / la famille".
        /// Les listes de compétences des ennemis (utilisées pour les recrues) sont mises à jour
        /// pour correspondre à la nouvelle compétence de leur espèce actuelle.
        /// </summary>
        private void ApplySkills()
        {
            var species = new List<SpeciesEntry>();
            var poolSet = new SortedSet<int>();
            foreach (var s in MonsterDatabase.Species.Values)
            {
                if (!s.CanJoin || s.Cosmetic || s.Skill < 0) continue;
                species.Add(s);
                poolSet.Add(s.Skill);
            }
            if (species.Count == 0 || poolSet.Count == 0) return;
            species.Sort((a, b) => a.Kind.CompareTo(b.Kind));
            var pool = new List<int>(poolSet);

            // 1. Tirage par espèce
            var rng = new Random(_seed + 9);
            var order = Shuffled(rng, pool);
            SkillMap.Clear();
            int okKinds = 0, failKinds = 0;
            for (int i = 0; i < species.Count; i++)
            {
                if (i > 0 && i % order.Count == 0) order = Shuffled(rng, pool);
                int skill = order[i % order.Count];
                SkillMap[species[i].Kind] = skill;
                try
                {
                    var mk = Parameter.get((eMonsterKind)species[i].Kind);
                    if (mk == null) { failKinds++; continue; }
                    mk._skill_k__BackingField = (eMonsterSkill)skill;
                    okKinds++;
                }
                catch (Exception ex)
                {
                    if (failKinds++ < 3) MelonLogger.Warning($"[Compétences] Espèce {species[i].Name} : {ex.Message}");
                }
            }

            // 2. Listes de compétences des ennemis (ce qu'une recrue reçoit) : TOUTES les
            //    compétences sont retirées au hasard. (Avant : seule l'ancienne compétence innée
            //    de l'espèce était remplacée, or elle n'est presque jamais dans ces listes →
            //    seulement 12 listes touchées, la 2e compétence des recrues restait d'origine.)
            //    L'ancienne innée de l'espèce, si présente, devient sa nouvelle innée ; les autres
            //    sont tirées dans le pool, sans doublon dans la liste.
            int rows = 0, rowFail = 0;
            foreach (var e in MonsterDatabase.Enemies.Values)
            {
                try
                {
                    int kind = CurrentKind(e.Id);
                    var sp = MonsterDatabase.GetSpecies(kind);
                    if (sp == null || !sp.CanJoin || sp.Cosmetic) continue;   // ennemis recrutables seulement
                    SkillMap.TryGetValue(kind, out int innate);
                    var p = Parameter.get((eEnemy)e.Id);
                    var cur = p?._skills_k__BackingField;
                    if (cur == null) continue;

                    var values = ReadSkillList(cur);
                    if (values == null || values.Count == 0) continue;

                    var rowRng = new Random(unchecked(_seed * 397 + e.Id * 7919 + 11));
                    var used = new HashSet<int>();
                    var list = new Il2CppSystem.Collections.Generic.List<eMonsterSkill>();
                    foreach (int v in values)
                    {
                        int nv;
                        if (v == sp.Skill && innate > 0 && used.Add(innate))
                            nv = innate;
                        else
                        {
                            int tries = 0;
                            do { nv = pool[rowRng.Next(pool.Count)]; }
                            while ((nv == innate || used.Contains(nv)) && ++tries < 50);
                            used.Add(nv);
                        }
                        list.Add((eMonsterSkill)nv);
                    }
                    p!._skills_k__BackingField = list.Cast<Il2CppSystem.Collections.Generic.IReadOnlyList<eMonsterSkill>>();
                    rows++;
                }
                catch (Exception ex)
                {
                    if (rowFail++ < 3) MelonLogger.Warning($"[Compétences] Ennemi #{e.Id} : {ex.Message}");
                }
            }

            MelonLogger.Msg($"[Compétences] FULL RANDOM : {okKinds} espèces ({pool.Count} compétences possibles), " +
                            $"{rows} listes d'ennemis mises à jour, {failKinds + rowFail} échecs.");
        }

        /// <summary>Lit une IReadOnlyList&lt;eMonsterSkill&gt; native (List ou tableau).</summary>
        private static unsafe List<int>? ReadSkillList(Il2CppSystem.Collections.Generic.IReadOnlyList<eMonsterSkill> ro)
        {
            var asList = ro.TryCast<Il2CppSystem.Collections.Generic.List<eMonsterSkill>>();
            var result = new List<int>();
            if (asList != null)
            {
                for (int i = 0; i < asList.Count; i++) result.Add((int)asList[i]);
                return result;
            }
            // Tableau natif eMonsterSkill[] (enum = int, 4 octets)
            IntPtr ptr = ro.Pointer;
            IntPtr klass = Il2CppInterop.Runtime.IL2CPP.il2cpp_object_get_class(ptr);
            if (Il2CppInterop.Runtime.IL2CPP.il2cpp_class_get_rank(klass) != 1) return null;
            int len = (int)Il2CppInterop.Runtime.IL2CPP.il2cpp_array_length(ptr);
            int es = Il2CppInterop.Runtime.IL2CPP.il2cpp_array_element_size(klass);
            byte* data = (byte*)ptr + 4 * IntPtr.Size;
            for (int i = 0; i < len; i++) result.Add(*(int*)(data + (long)i * es));
            return result;
        }

        // ── Objets (coffres + objets au sol) ──────────────────────────────────

        /// <summary>(lieu, ancien contenu, nouveau contenu) pour le spoiler</summary>
        public List<(string place, string from, string to)> ItemChanges { get; } = new();

        // Catégories jamais touchées : objets importants / histoire.
        private static readonly HashSet<eItemCategory> ProtectedCategories = new()
        {
            eItemCategory.Important, eItemCategory.Letter, eItemCategory.RightOfControl,
            eItemCategory.SeasonChanger, eItemCategory.Isyou,
        };

        /// <summary>
        /// FULL RANDOM des objets posés sur la carte (en mémoire) :
        ///   • FieldItemFixedPlaces  : emplacements fixes (coffres, objets visibles…)
        ///   • FieldItemRandomPlaces / FieldItemSeasonPlaces : emplacements aléatoires
        ///     (scintillements au sol, objets saisonniers) — chaque contenu possible est changé.
        /// Type "Item" : remplacé par un objet tiré au hasard parmi les catégories normales.
        /// Type "Accessory" : mélangé entre les accessoires déjà présents sur la carte.
        /// Jamais touchés : objets importants/lettres/histoire, or, monstres.
        /// Quantité conservée.
        /// </summary>
        private void ApplyItems()
        {
            // 1. Pool d'objets normaux (identifiant → catégorie)
            var itemPool = new List<string>();
            var protectedNames = new HashSet<string>(StringComparer.Ordinal);
            var itemsArr = Parameter.Items.get()?._dataArray;
            if (itemsArr == null) { MelonLogger.Warning("[Objets] Table des objets introuvable."); return; }
            for (int i = 0; i < itemsArr.Length; i++)
            {
                var it = itemsArr[i];
                if (it == null) continue;
                string id;
                try { id = it.identifier; } catch { continue; }
                if (string.IsNullOrEmpty(id)) continue;
                eItemCategory cat;
                try { cat = it.category; } catch { protectedNames.Add(id); continue; }
                bool equip = false;
                try { equip = it.isEquipment; } catch { }
                if (ProtectedCategories.Contains(cat) || equip) protectedNames.Add(id);
                else itemPool.Add(id);
            }
            itemPool.Sort(StringComparer.Ordinal);
            if (itemPool.Count == 0) { MelonLogger.Warning("[Objets] Aucun objet normal trouvé."); return; }

            // 2. Collecte de tous les contenus des emplacements de la carte (ordre déterministe)
            var slots = new List<(string place, Il2CppScene.Field.Item.ContentDataBase content)>();
            try
            {
                var arr = Parameter.FieldItemFixedPlaces.get()?._dataArray;
                if (arr != null)
                    for (int i = 0; i < arr.Length; i++)
                    {
                        var p = arr[i];
                        var c = p?.content;
                        if (c != null) slots.Add(($"{SafePlace(p!)} (fixe)", c));
                    }
            }
            catch (Exception ex) { MelonLogger.Warning($"[Objets] Emplacements fixes : {ex.Message}"); }
            try
            {
                var arr = Parameter.FieldItemRandomPlaces.get()?._dataArray;
                if (arr != null)
                    for (int i = 0; i < arr.Length; i++)
                    {
                        var p = arr[i];
                        var cs = p?.contents;
                        if (cs == null) continue;
                        for (int j = 0; j < cs.Length; j++)
                            if (cs[j] != null) slots.Add(($"{SafePlace(p!)} (sol #{j + 1})", cs[j]));
                    }
            }
            catch (Exception ex) { MelonLogger.Warning($"[Objets] Emplacements aléatoires : {ex.Message}"); }
            try
            {
                var arr = Parameter.FieldItemSeasonPlaces.get()?._dataArray;
                if (arr != null)
                    for (int i = 0; i < arr.Length; i++)
                    {
                        var p = arr[i];
                        var cs = p?.contents;
                        if (cs == null) continue;
                        for (int j = 0; j < cs.Length; j++)
                            if (cs[j] != null) slots.Add(($"{SafePlace(p!)} (saison #{j + 1})", cs[j]));
                    }
            }
            catch (Exception ex) { MelonLogger.Warning($"[Objets] Emplacements saisonniers : {ex.Message}"); }

            // 3. Accessoires présents sur la carte (pour les mélanger entre eux)
            var accessoryPool = new List<string>();
            foreach (var s in slots)
            {
                try
                {
                    if (s.content._type == eFieldItemType.Accessory && !string.IsNullOrEmpty(s.content._contentName))
                        accessoryPool.Add(s.content._contentName);
                }
                catch { }
            }

            // 4. Tirage
            var rng = new Random(_seed + 13);
            var accShuffled = Shuffled(rng, accessoryPool);
            int accIndex = 0, items = 0, accessories = 0, kept = 0, fail = 0;
            ItemChanges.Clear();
            foreach (var s in slots)
            {
                try
                {
                    var c = s.content;
                    string old = c._contentName ?? "";
                    switch (c._type)
                    {
                        case eFieldItemType.Item:
                            if (string.IsNullOrEmpty(old) || protectedNames.Contains(old)) { kept++; break; }
                            string ni = itemPool[rng.Next(itemPool.Count)];
                            c._contentName = ni;
                            ItemChanges.Add((s.place, MonsterDatabase.ItemName(old), MonsterDatabase.ItemName(ni)));
                            items++;
                            break;
                        case eFieldItemType.Accessory:
                            if (accIndex >= accShuffled.Count) { kept++; break; }
                            string na = accShuffled[accIndex++];
                            c._contentName = na;
                            ItemChanges.Add((s.place, MonsterDatabase.ItemName(old), MonsterDatabase.ItemName(na)));
                            accessories++;
                            break;
                        default:
                            kept++; // or, monstres, vide
                            break;
                    }
                }
                catch (Exception ex)
                {
                    if (fail++ < 3) MelonLogger.Warning($"[Objets] {s.place} : {ex.Message}");
                }
            }
            MelonLogger.Msg($"[Objets] FULL RANDOM : {items} objets et {accessories} accessoires changés " +
                            $"({slots.Count} contenus, {kept} conservés : importants/or/monstres), " +
                            $"pool de {itemPool.Count} objets, {fail} échecs.");

            // 5. Butin des monstres (objets lâchés en fin de combat)
            try { ApplyDrops(itemsArr, protectedNames); }
            catch (Exception ex) { MelonLogger.Warning($"[Objets] Butins : {ex}"); }
        }

        /// <summary>(qui, ancien objet, nouvel objet) pour le spoiler</summary>
        public List<(string who, string from, string to)> DropChanges { get; } = new();

        /// <summary>
        /// Butin des monstres : chaque objet de chaque liste de butin (par ennemi et par espèce)
        /// est remplacé par un objet normal tiré au hasard. Le TAUX de butin est conservé (un
        /// butin rare reste rare). Objets importants et équipements inchangés.
        /// NB : le setter Il2CppInterop de DropItem.itemId (Nullable&lt;eItem&gt;) est cassé
        /// (class_value_size avec un pointeur nul) → on écrit directement en mémoire :
        /// Nullable&lt;enum&gt; = { bool hasValue @0 ; int value @4 }.
        /// </summary>
        private unsafe void ApplyDrops(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppArrayBase<Parameter.Item> itemsArr,
                                       HashSet<string> protectedNames)
        {
            // Pool par id (eItem) + noms pour le spoiler
            var pool = new List<int>();
            var names = new Dictionary<int, string>();
            var protectedIds = new HashSet<int>();
            for (int i = 0; i < itemsArr.Length; i++)
            {
                var it = itemsArr[i];
                if (it == null) continue;
                try
                {
                    int id = (int)it._id; // le getter "id" n'est jamais appelé par le jeu (retiré) → champ direct
                    string name = it.identifier ?? $"item_{id}";
                    names[id] = name;
                    if (protectedNames.Contains(name)) protectedIds.Add(id);
                    else pool.Add(id);
                }
                catch { }
            }
            pool.Sort();
            if (pool.Count == 0) return;

            IntPtr klass = Il2CppInterop.Runtime.Il2CppClassPointerStore<Parameter.DropItem>.NativeClassPtr;
            IntPtr field = Il2CppInterop.Runtime.IL2CPP.GetIl2CppField(klass, "itemId");
            if (field == IntPtr.Zero) { MelonLogger.Warning("[Objets] Champ DropItem.itemId introuvable."); return; }
            int offset = (int)Il2CppInterop.Runtime.IL2CPP.il2cpp_field_get_offset(field);

            var rng = new Random(_seed + 17);
            var done = new HashSet<IntPtr>(); // objets DropItem partagés : une seule fois
            DropChanges.Clear();
            int changed = 0, lists = 0, fail = 0;

            void Process(Parameter.DropItems? drops, string who)
            {
                if (drops == null) return;
                var items = ReadDropList(drops._items);
                if (items == null) return;
                lists++;
                foreach (var d in items)
                {
                    if (d == null || !done.Add(d.Pointer)) continue;
                    byte* p = (byte*)d.Pointer + offset;
                    if (*p == 0) continue;                 // pas d'objet (équipement ou rien)
                    int old = *(int*)(p + 4);
                    if (protectedIds.Contains(old)) continue;
                    int nv = pool[rng.Next(pool.Count)];
                    *(int*)(p + 4) = nv;
                    changed++;
                    if (DropChanges.Count < 3000)
                        DropChanges.Add((who, MonsterDatabase.ItemNameById(old), MonsterDatabase.ItemNameById(nv)));
                }
            }

            var ids = new List<int>(MonsterDatabase.Enemies.Keys);
            ids.Sort();
            foreach (int id in ids)
            {
                try
                {
                    var e = Parameter.get((eEnemy)id);
                    var me = MonsterDatabase.Get(id);
                    Process(e?._dropItems, $"#{id} {MonsterDatabase.SpeciesName(CurrentKind(id))} Nv{me?.Level}");
                }
                catch (Exception ex) { if (fail++ < 3) MelonLogger.Warning($"[Objets] Butin ennemi #{id} : {ex.Message}"); }
            }
            var kinds = new List<int>(MonsterDatabase.Species.Keys);
            kinds.Sort();
            foreach (int k in kinds)
            {
                try
                {
                    var mk = Parameter.get((eMonsterKind)k);
                    Process(mk?._dropItems_k__BackingField, $"espèce {MonsterDatabase.SpeciesName(k)}");
                }
                catch (Exception ex) { if (fail++ < 3) MelonLogger.Warning($"[Objets] Butin espèce {k} : {ex.Message}"); }
            }

            MelonLogger.Msg($"[Objets] Butins FULL RANDOM : {changed} objets changés dans {lists} listes de butin, {fail} échecs.");
        }

        private static List<Parameter.DropItem>? ReadDropList(Il2CppSystem.Collections.Generic.IReadOnlyList<Parameter.DropItem>? ro)
        {
            if (ro == null) return null;
            var result = new List<Parameter.DropItem>();
            var asList = ro.TryCast<Il2CppSystem.Collections.Generic.List<Parameter.DropItem>>();
            if (asList != null)
            {
                for (int i = 0; i < asList.Count; i++) result.Add(asList[i]);
                return result;
            }
            IntPtr klass = Il2CppInterop.Runtime.IL2CPP.il2cpp_object_get_class(ro.Pointer);
            if (Il2CppInterop.Runtime.IL2CPP.il2cpp_class_get_rank(klass) != 1) return null;
            var arr = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<Parameter.DropItem>(ro.Pointer);
            for (int i = 0; i < arr.Length; i++) result.Add(arr[i]);
            return result;
        }

        private static readonly Dictionary<int, string> _mapNames = new();

        /// <summary>"Nom de la zone (langue du jeu) · point" pour le spoiler.</summary>
        private static string SafePlace(Parameter.FieldItemPlace p)
        {
            int map = -1;
            try { map = (int)p.mapId; } catch { }
            string place = "";
            try { place = p.placeId ?? ""; } catch { }
            if (!_mapNames.TryGetValue(map, out var name))
            {
                name = $"Zone {map}";
                try
                {
                    var m = Parameter.get((eMap)map);
                    if (m != null)
                    {
                        string? dn = null;
                        try { dn = m.displayName; } catch { }
                        if (string.IsNullOrWhiteSpace(dn)) { try { dn = m.identifier; } catch { } }
                        if (!string.IsNullOrWhiteSpace(dn)) name = dn!.Trim();
                    }
                }
                catch { }
                _mapNames[map] = name;
            }
            return place.Length > 0 ? $"{name} · {place}" : name;
        }

        // ── Stats aléatoires ──────────────────────────────────────────────────

        public const int StatCap = 999;
        private static readonly eMBP[] AllStats =
            { eMBP.MaxHp, eMBP.MaxMp, eMBP.Attack, eMBP.Defense, eMBP.Speed, eMBP.Wise };

        /// <summary>ligne d'ennemi → stats tirées [PV, PM, Atq, Déf, Vit, Sag] (pour le spoiler)</summary>
        public Dictionary<int, int[]> RandomStats { get; } = new();

        /// <summary>
        /// FULL RANDOM : pour chaque monstre sauvage, chaque stat est tirée uniformément entre
        /// 1 et 999, sans aucun lien avec son niveau, son espèce ou ses stats d'origine.
        /// Les valeurs ne s'appliquent QU'À l'arrivée dans l'équipe (_basicParamAtJoining) :
        /// en combat le monstre garde ses stats normales (_basicParam), car la chance de scout
        /// dépend des dégâts infligés contre sa défense et ses PV — avec 999 de Déf le scout tombait à 0 %.
        /// </summary>
        private void ApplyRandomStats(List<EnemyEntry> rows)
        {
            var rng = new Random(_seed + 5);
            int cap = StatCap;
            try
            {
                int gameMax = MonsterParam.Basic.max;
                if (gameMax > 0) cap = Math.Min(cap, gameMax);
                MelonLogger.Msg($"[Stats] Maximum de stat du jeu : {gameMax} → tirage entre 1 et {cap}.");
            }
            catch { }

            int ok = 0, fail = 0;
            foreach (var e in rows) // trié par id → déterministe
            {
                var v = new int[AllStats.Length];
                for (int i = 0; i < v.Length; i++) v[i] = rng.Next(1, cap + 1);
                try
                {
                    var p = Parameter.get((eEnemy)e.Id);
                    if (p == null) { fail++; continue; }
                    // _basicParam (combat) volontairement inchangé : scout normal.
                    SetAll(p._basicParamAtJoining, v);
                    RandomStats[e.Id] = v;
                    ok++;
                }
                catch (Exception ex)
                {
                    fail++;
                    if (fail <= 3) MelonLogger.Warning($"[Stats] Ligne #{e.Id} : {ex.Message}");
                }
            }
            MelonLogger.Msg($"[Stats] Stats full random (1–{cap}) à l'arrivée dans l'équipe, stats normales en combat : {ok} monstres, {fail} échecs.");
        }

        private static void SetAll(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<MonsterParam.IBasic>? arr,
                                   int[] values)
        {
            if (arr == null) return;
            var seen = new HashSet<IntPtr>(); // un même objet peut être partagé entre tailles
            for (int i = 0; i < arr.Length; i++)
            {
                var ib = arr[i];
                if (ib == null || !seen.Add(ib.Pointer)) continue;
                var basic = ib.TryCast<MonsterParam.Basic>();
                if (basic == null) continue;
                for (int s = 0; s < AllStats.Length; s++)
                    basic.set(AllStats[s], values[s]);
            }
        }

        private static EnemyEntry ClosestDonor(List<EnemyEntry> donors, int level)
        {
            // préférence : variante normale (scoutable, hors scénario), puis n'importe laquelle
            EnemyEntry? best = null; int bestScore = int.MaxValue;
            foreach (var d in donors)
            {
                int score = Math.Abs(d.Level - level) + ((d.Scoutable && d.EventSize == 0 && !d.Strong) ? 0 : 1000);
                if (score < bestScore) { best = d; bestScore = score; }
            }
            return best!;
        }

        private static List<T> Shuffled<T>(Random rng, List<T> list)
        {
            var c = new List<T>(list);
            for (int i = c.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (c[i], c[j]) = (c[j], c[i]);
            }
            return c;
        }

        // ── Résolution ────────────────────────────────────────────────────────

        /// <summary>Espèce actuelle d'une ligne d'ennemi (après randomisation).</summary>
        public int CurrentKind(int enemyId)
        {
            if (RowKind.TryGetValue(enemyId, out int k)) return k;
            var e = MonsterDatabase.Get(enemyId);
            return e?.Kind ?? -1;
        }

        /// <summary>
        /// Recrutement : renvoie une ligne d'ennemi portant l'espèce tirée pour l'espèce
        /// recrutée (niveau le plus proche), ou l'id d'origine si rien ne change.
        /// </summary>
        public int ResolveScout(int enemyId)
        {
            if (!EnsureBuilt()) return enemyId;
            var e = MonsterDatabase.Get(enemyId);
            if (e == null) return enemyId;
            int kind = CurrentKind(enemyId);
            if (!ScoutKindMap.TryGetValue(kind, out int target) || target == kind) return enemyId;
            if (!_rowsByCurrentKind.TryGetValue(target, out var rows) || rows.Count == 0) return enemyId;

            EnemyEntry best = rows[0];
            foreach (var r in rows)
                if (Math.Abs(r.Level - e.Level) < Math.Abs(best.Level - e.Level)) best = r;
            return best.Id;
        }
    }
}
