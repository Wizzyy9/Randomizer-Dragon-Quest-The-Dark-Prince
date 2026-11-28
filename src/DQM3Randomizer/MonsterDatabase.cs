using System;
using System.Collections.Generic;
using Il2Cpp;
using MelonLoader;

namespace DQM3Randomizer
{
    /// <summary>Une entrée de la table des ennemis du jeu (eEnemy).</summary>
    public sealed class EnemyEntry
    {
        public int    Id;          // eEnemy
        public string Identifier = "";
        public int    Kind;        // eMonsterKind (espèce)
        public string KindName = "";
        public int    Rank;        // eMonsterRank : G=0 F E D C B A S X=8
        public int    Tribe;       // eMonsterTribe : Slime Dragon Nature Object Beast Demon Zombie Unknown
        public int    Level;
        public bool   Strong;      // isStrongEnemy (monstres "forts" / boss du terrain)
        public bool   CanJoin;     // l'espèce peut rejoindre l'équipe
        public bool   Cosmetic;    // variante cosmétique
        public int    ScoutFactor; // min de _scoutFactor sur toutes les tailles (0 = impossible à recruter)
        public int    EventSize;   // eventBattleSize (variantes de combats scénarisés)

        public bool   Scoutable => ScoutFactor > 0;

        public string RankName  => MonsterDatabase.RankName(Rank);
        public string TribeName => MonsterDatabase.TribeName(Tribe);
    }

    /// <summary>Une espèce (eMonsterKind), y compris celles obtenues uniquement par synthèse.</summary>
    public sealed class SpeciesEntry
    {
        public int    Kind;
        public string Name = "";   // nom affiché dans la langue du jeu (sinon identifiant)
        public string Ident = "";  // identifiant interne (japonais)
        public int    Rank;
        public int    Tribe;
        public bool   CanJoin;
        public bool   Cosmetic;
        public bool   HasWildVariant; // le jeu possède une variante "normale" (scoutable) de cette espèce
        public int    SizeMin, SizeMax, BaseSize; // fourchette de taille de l'espèce
        public int    Skill = -1;  // compétence innée d'ORIGINE (eMonsterSkill)

        public string RankName  => MonsterDatabase.RankName(Rank);
        public string TribeName => MonsterDatabase.TribeName(Tribe);
    }

    /// <summary>
    /// Base de données des monstres lue DIRECTEMENT dans les tables du jeu, au runtime :
    ///   Parameter.get(eEnemy)       → espèce, niveau, "monstre fort"
    ///   Parameter.get(eMonsterKind) → rang, famille (tribe), recrutable, cosmétique
    ///
    /// (L'ancienne version associait des noms d'icônes triés par ordre alphabétique aux IDs
    ///  du jeu : les rangs/familles étaient donc faux.)
    ///
    /// Les tables ne sont chargées par le jeu qu'après le démarrage : TryLoad() est appelé
    /// au premier combat et réessaie tant qu'elles ne sont pas prêtes.
    /// </summary>
    public static class MonsterDatabase
    {
        public const int MaxEnemyId = 963;  // valeur max de eEnemy (dump de Assembly-CSharp)
        public const int MaxKindId  = 652;  // valeur max de eMonsterKind

        public static readonly Dictionary<int, SpeciesEntry> Species = new Dictionary<int, SpeciesEntry>();

        public static SpeciesEntry? GetSpecies(int kind)
            => Species.TryGetValue(kind, out var s) ? s : null;

        public static string SpeciesName(int kind)
            => Species.TryGetValue(kind, out var s) ? s.Name : $"kind_{kind}";

        // ── Noms affichés (langue du jeu) ─────────────────────────────────────

        /// <summary>Texte d'un MultiLanguageString dans la langue actuelle du jeu, sinon fallback.</summary>
        public static string L(MultiLanguageString? m, string fallback)
        {
            try
            {
                string? s = m?.get();
                return string.IsNullOrWhiteSpace(s) ? fallback : s.Trim();
            }
            catch { return fallback; }
        }

        private static readonly Dictionary<string, string> _itemNames  = new(StringComparer.Ordinal); // identifiant → nom
        private static readonly Dictionary<int, string>    _itemById   = new();
        private static readonly Dictionary<string, string> _equipNames = new(StringComparer.Ordinal);
        private static readonly Dictionary<int, string>    _skillNames = new();

        public static string ItemName(string ident)
            => ident != null && _itemNames.TryGetValue(ident, out var n) ? n
             : ident != null && _equipNames.TryGetValue(ident, out var e) ? e
             : ident ?? "?";

        public static string ItemNameById(int id)
            => _itemById.TryGetValue(id, out var n) ? n : $"objet {id}";

        public static string SkillName(int skill)
        {
            if (skill < 0) return "?";
            if (_skillNames.TryGetValue(skill, out var n)) return n;
            string name = $"compétence {skill}";
            try
            {
                var p = Parameter.get((eMonsterSkill)skill);
                if (p != null) name = L(p._displayName, p.identifier ?? name);
            }
            catch { }
            _skillNames[skill] = name;
            return name;
        }

        private static void LoadItemNames()
        {
            try
            {
                var arr = Parameter.Items.get()?._dataArray;
                if (arr != null)
                    for (int i = 0; i < arr.Length; i++)
                    {
                        var it = arr[i];
                        if (it == null) continue;
                        string ident = "";
                        try { ident = it.identifier ?? ""; } catch { }
                        string name = L(it._displayName, ident);
                        if (ident.Length > 0) _itemNames[ident] = name;
                        try { _itemById[(int)it._id] = name; } catch { }
                    }
            }
            catch (Exception ex) { MelonLogger.Warning($"[MonsterDatabase] Noms d'objets : {ex.Message}"); }
            try
            {
                var arr = Parameter.Equipments.get()?._dataArray;
                if (arr != null)
                    for (int i = 0; i < arr.Length; i++)
                    {
                        var eq = arr[i];
                        if (eq == null) continue;
                        string ident = "";
                        try { ident = eq._identifier_k__BackingField ?? ""; } catch { }
                        if (ident.Length > 0) _equipNames[ident] = L(eq._displayName, ident);
                    }
            }
            catch (Exception ex) { MelonLogger.Warning($"[MonsterDatabase] Noms d'accessoires : {ex.Message}"); }
        }

        private static readonly string[] Ranks  = { "G", "F", "E", "D", "C", "B", "A", "S", "X" };
        private static readonly string[] Tribes = { "Slime", "Dragon", "Nature", "Objet", "Bête", "Démon", "Zombie", "Inconnu" };

        public static string RankName(int r)  => r >= 0 && r < Ranks.Length  ? Ranks[r]  : $"?{r}";
        public static string TribeName(int t) => t >= 0 && t < Tribes.Length ? Tribes[t] : $"?{t}";

        public static bool Loaded { get; private set; }
        public static readonly Dictionary<int, EnemyEntry> Enemies = new Dictionary<int, EnemyEntry>();

        public static EnemyEntry? Get(int enemyId)
            => Enemies.TryGetValue(enemyId, out var e) ? e : null;

        public static bool TryLoad()
        {
            if (Loaded) return true;

            Enemies.Clear();
            int errors = 0;
            for (int id = 1; id <= MaxEnemyId; id++)
            {
                try
                {
                    var enemy = Parameter.get((eEnemy)id);
                    if (enemy == null) continue;

                    eMonsterKind kind = enemy.kind;
                    var mk = Parameter.get(kind);
                    if (mk == null) continue;

                    // Facteur de scout par taille : on garde le MINIMUM, pour qu'une variante ne
                    // soit "recrutable" que si elle l'est quelle que soit sa taille en combat.
                    int scout = 1;
                    try
                    {
                        var arr = enemy._scoutFactor;
                        if (arr != null && arr.Length > 0)
                        {
                            scout = int.MaxValue;
                            for (int i = 0; i < arr.Length; i++) scout = Math.Min(scout, arr[i]);
                        }
                    }
                    catch { scout = 1; } // lecture impossible → ne pas exclure

                    Enemies[id] = new EnemyEntry
                    {
                        Id         = id,
                        Identifier = enemy.identifier ?? "",
                        Kind       = (int)kind,
                        KindName   = mk.identifier ?? $"kind_{(int)kind}",
                        Rank       = (int)mk.rank,
                        Tribe      = (int)mk.tribe,
                        Level      = enemy.lv,
                        Strong     = enemy.isStrongEnemy,
                        CanJoin    = mk.canJoinParty,
                        Cosmetic   = mk.isCosmetic,
                        ScoutFactor = scout,
                        EventSize  = enemy.eventBattleSize,
                    };
                }
                catch
                {
                    errors++;
                }
            }

            if (Enemies.Count < 50)
            {
                MelonLogger.Msg($"[MonsterDatabase] Tables du jeu pas encore prêtes ({Enemies.Count} ennemis lus) — nouvel essai plus tard.");
                Enemies.Clear();
                return false;
            }

            // Toutes les espèces, y compris celles sans aucune variante d'ennemi (synthèse)
            Species.Clear();
            int sizeErrors = 0;
            for (int k = 0; k <= MaxKindId; k++)
            {
                try
                {
                    var mk = Parameter.get((eMonsterKind)k);
                    if (mk == null) continue;
                    string ident = mk.identifier ?? $"kind_{k}";
                    Species[k] = new SpeciesEntry
                    {
                        Kind     = k,
                        Ident    = ident,
                        Name     = L(mk._displayName, ident),
                        Rank     = (int)mk.rank,
                        Tribe    = (int)mk.tribe,
                        CanJoin  = mk.canJoinParty,
                        Cosmetic = mk.isCosmetic,
                    };
                    // On lit les CHAMPS directement : les getters sizeMin/sizeMax/baseSize ne
                    // sont jamais appelés par le jeu (CallerCount 0, probablement retirés à la
                    // compilation) et l'appel échouait → fourchettes à 0 → aucune conversion.
                    try { Species[k].Skill = (int)mk._skill_k__BackingField; } catch { }
                    try
                    {
                        Species[k].SizeMin  = mk._sizeMin_k__BackingField;
                        Species[k].SizeMax  = mk._sizeMax_k__BackingField;
                        Species[k].BaseSize = mk._baseSize;
                    }
                    catch (Exception ex)
                    {
                        if (sizeErrors++ < 3) MelonLogger.Warning($"[MonsterDatabase] Taille espèce {k} : {ex.Message}");
                    }
                }
                catch { }
            }
            foreach (var e in Enemies.Values)
            {
                if (!Species.TryGetValue(e.Kind, out var sp)) continue;
                e.KindName = sp.Name; // nom affiché de l'espèce d'origine
                if (e.Scoutable && e.EventSize == 0 && !e.Strong) sp.HasWildVariant = true;
            }
            LoadItemNames();
            int sample = 0;
            var names = new System.Text.StringBuilder();
            foreach (var s in Species.Values)
                if (s.CanJoin && sample++ < 4) names.Append($" {s.Name} ({s.Ident})");
            MelonLogger.Msg($"[MonsterDatabase] Noms affichés (langue du jeu) :{names}");

            int recruitable = 0, synthOnly = 0;
            foreach (var s in Species.Values)
            {
                if (!s.CanJoin || s.Cosmetic) continue;
                recruitable++;
                if (!s.HasWildVariant) synthOnly++;
            }
            MelonLogger.Msg($"[MonsterDatabase] {Species.Count} espèces lues : {recruitable} recrutables, " +
                            $"dont {synthOnly} sans version sauvage dans le jeu de base (synthèse/boss uniquement).");

            // Diagnostic tailles : quelques espèces + nombre d'espèces sans fourchette exploitable
            int noRange = 0, shown = 0;
            var sb = new System.Text.StringBuilder();
            foreach (var s in Species.Values)
            {
                if (s.SizeMax <= 0 || s.SizeMax < s.SizeMin) noRange++;
                else if (shown < 6 && s.CanJoin) { sb.Append($" {s.Name}[{s.SizeMin}-{s.SizeMax}, base {s.BaseSize}]"); shown++; }
            }
            MelonLogger.Msg($"[MonsterDatabase] Tailles : {Species.Count - noRange} espèces avec fourchette, {noRange} sans. Exemples :{sb}");

            Loaded = true;
            int strong = 0, noJoin = 0, noScout = 0, ev = 0;
            foreach (var e in Enemies.Values)
            {
                if (e.Strong) strong++;
                if (!e.CanJoin) noJoin++;
                if (!e.Scoutable) noScout++;
                if (e.EventSize > 0) ev++;
            }
            MelonLogger.Msg($"[MonsterDatabase] {Enemies.Count} ennemis lus depuis le jeu " +
                            $"({strong} forts/boss, {noJoin} espèces non recrutables, {noScout} variantes à scout 0%, " +
                            $"{ev} variantes de combat scénarisé, {errors} IDs invalides).");
            return true;
        }
    }
}
