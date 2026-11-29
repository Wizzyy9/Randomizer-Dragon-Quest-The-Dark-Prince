using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MelonLoader;
using Newtonsoft.Json;

namespace DQM3Randomizer
{
    /// <summary>
    /// Spoiler log, écrit dans Mods/ quand les tables du jeu sont chargées :
    ///   DQM3Randomizer_spoiler_{seed}.txt   — texte lisible
    ///   DQM3Randomizer_data_{seed}.json     — mêmes tableaux, structurés, lus par le panneau
    ///                                          (recherche, sections repliables)
    /// Tous les noms sont ceux affichés par le jeu, dans sa langue.
    /// </summary>
    public static class SpoilerLog
    {
        private sealed class Section
        {
            public string id = "";
            public string title = "";
            public string note = "";
            public List<string> columns = new();
            public List<List<string>> rows = new();
        }

        public static void Write(RandomizerCore core)
        {
            try
            {
                string modsDir = Path.GetDirectoryName(
                    System.Reflection.Assembly.GetExecutingAssembly().Location)!;
                string txtPath  = Path.Combine(modsDir, $"DQM3Randomizer_spoiler_{core.Seed}.txt");
                string jsonPath = Path.Combine(modsDir, $"DQM3Randomizer_data_{core.Seed}.json");

                var options = new Dictionary<string, bool>
                {
                    ["Monstres sauvages"]   = RandomizerConfig.RandomizeWildMonsters.Value,
                    ["Recrutement"]         = RandomizerConfig.RandomizeScouting.Value,
                    ["Starter"]             = RandomizerConfig.RandomizeStarter.Value,
                    ["Synthèse"]            = RandomizerConfig.RandomizeSynthesis.Value,
                    ["Stats full random"]   = RandomizerConfig.RandomizeStats.Value,
                    ["Taille aléatoire"]    = RandomizerConfig.RandomizeSize.Value,
                    ["Compétences"]         = RandomizerConfig.RandomizeSkills.Value,
                    ["Objets"]              = RandomizerConfig.RandomizeItems.Value,
                    ["Conserver le rang"]   = RandomizerConfig.KeepRankConsistency.Value,
                    ["Conserver la famille"] = RandomizerConfig.KeepFamilyConsistency.Value,
                    ["Inclure les boss"]    = RandomizerConfig.EnableBossMonsters.Value,
                };

                var sections = BuildSections(core);

                // ── JSON (panneau) ──
                var json = new
                {
                    seed = core.Seed,
                    generated = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                    options,
                    sections,
                };
                File.WriteAllText(jsonPath, JsonConvert.SerializeObject(json, Formatting.Indented), Encoding.UTF8);

                // ── Texte ──
                var sb = new StringBuilder();
                sb.AppendLine("══════════════════ DQM3 Randomizer — Spoiler ══════════════════");
                sb.AppendLine($"Généré : {json.generated}");
                sb.AppendLine($"Seed   : {core.Seed}");
                sb.AppendLine();
                sb.AppendLine("── Options ──");
                foreach (var kv in options) sb.AppendLine($"  {(kv.Value ? "[ON] " : "[off]")} {kv.Key}");
                sb.AppendLine();
                foreach (var s in sections) AppendTable(sb, s);
                File.WriteAllText(txtPath, sb.ToString(), Encoding.UTF8);

                MelonLogger.Msg($"[SpoilerLog] Écrit : {txtPath} ({sections.Count} sections)");
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[SpoilerLog] Échec d'écriture : {ex}");
            }
        }

        private static List<Section> BuildSections(RandomizerCore core)
        {
            var list = new List<Section>();

            // Monstres sauvages
            if (core.RowKind.Count > 0)
            {
                var s = new Section
                {
                    id = "wild", title = "Monstres sauvages",
                    note = "Chaque monstre garde son niveau, ses stats et sa chance de scout ; seule l'espèce change. " +
                           "« synthèse » = espèce normalement absente à l'état sauvage.",
                    columns = { "N°", "Monstre d'origine", "Nv", "Devient", "Rang", "Famille", "Note" },
                };
                foreach (int id in core.RowKind.Keys.OrderBy(x => x))
                {
                    var e = MonsterDatabase.Get(id);
                    var sp = MonsterDatabase.GetSpecies(core.RowKind[id]);
                    if (e == null || sp == null) continue;
                    s.rows.Add(new List<string> { $"#{id}", e.KindName, e.Level.ToString(), sp.Name, sp.RankName, sp.TribeName,
                                                  sp.HasWildVariant ? "" : "synthèse" });
                }
                list.Add(s);

                var present = new HashSet<int>(core.RowKind.Values);
                var missing = new Section
                {
                    id = "missing", title = "Espèces absentes à l'état sauvage",
                    note = "Pas assez de monstres sauvages dans leur groupe pour les placer avec cette seed.",
                    columns = { "Espèce", "Rang", "Famille" },
                };
                foreach (var sp in MonsterDatabase.Species.Values.Where(x => x.CanJoin && !x.Cosmetic && !present.Contains(x.Kind))
                                                                 .OrderBy(x => x.Name, StringComparer.CurrentCulture))
                    missing.rows.Add(new List<string> { sp.Name, sp.RankName, sp.TribeName });
                if (missing.rows.Count > 0) list.Add(missing);
            }

            // Recrutement
            if (core.ScoutKindMap.Count > 0)
            {
                var s = new Section
                {
                    id = "scout", title = "Recrutement",
                    note = "Le monstre recruté rejoint l'équipe sous l'espèce de droite.",
                    columns = { "Espèce recrutée", "Devient", "Rang", "Famille" },
                };
                foreach (var kv in core.ScoutKindMap.OrderBy(k => MonsterDatabase.SpeciesName(k.Key), StringComparer.CurrentCulture))
                {
                    var b = MonsterDatabase.GetSpecies(kv.Value);
                    s.rows.Add(new List<string> { MonsterDatabase.SpeciesName(kv.Key), b?.Name ?? "?", b?.RankName ?? "", b?.TribeName ?? "" });
                }
                list.Add(s);
            }

            // Synthèse
            if (core.SynthChanges.Count > 0)
            {
                var s = new Section
                {
                    id = "synthesis", title = "Synthèse",
                    note = "Chaque recette donne une espèce tirée au hasard, de n'importe quel rang.",
                    columns = { "Recette (parents)", "Résultat normal", "Rang", "Nouveau résultat", "Rang ", "Famille" },
                };
                foreach (var ch in core.SynthChanges)
                {
                    var a = MonsterDatabase.GetSpecies(ch.from);
                    var b = MonsterDatabase.GetSpecies(ch.to);
                    s.rows.Add(new List<string> { ch.recipe, a?.Name ?? "?", a?.RankName ?? "", b?.Name ?? "?", b?.RankName ?? "", b?.TribeName ?? "" });
                }
                list.Add(s);
            }

            // Compétences
            if (core.SkillMap.Count > 0)
            {
                var s = new Section
                {
                    id = "skills", title = "Compétences innées",
                    note = "Compétence avec laquelle chaque espèce arrive (recrues, synthèses, ennemis).",
                    columns = { "Espèce", "Compétence normale", "Nouvelle compétence" },
                };
                foreach (var kv in core.SkillMap.OrderBy(k => MonsterDatabase.SpeciesName(k.Key), StringComparer.CurrentCulture))
                {
                    var sp = MonsterDatabase.GetSpecies(kv.Key);
                    s.rows.Add(new List<string> { sp?.Name ?? "?", MonsterDatabase.SkillName(sp?.Skill ?? -1), MonsterDatabase.SkillName(kv.Value) });
                }
                list.Add(s);
            }

            // Objets
            if (core.ItemChanges.Count > 0)
            {
                var s = new Section
                {
                    id = "items", title = "Coffres et objets au sol",
                    note = "Les objets importants de l'histoire, l'or et les monstres ne sont pas modifiés.",
                    columns = { "Emplacement", "Contenu normal", "Nouveau contenu" },
                };
                foreach (var ch in core.ItemChanges) s.rows.Add(new List<string> { ch.place, ch.from, ch.to });
                list.Add(s);
            }

            // Butins
            if (core.DropChanges.Count > 0)
            {
                var s = new Section
                {
                    id = "drops", title = "Butin des monstres",
                    note = "Objet lâché en fin de combat. Le taux de butin ne change pas.",
                    columns = { "Monstre", "Butin normal", "Nouveau butin" },
                };
                foreach (var ch in core.DropChanges) s.rows.Add(new List<string> { ch.who, ch.from, ch.to });
                list.Add(s);
            }

            // Stats
            if (core.RandomStats.Count > 0)
            {
                var s = new Section
                {
                    id = "stats", title = "Stats full random",
                    note = $"Stats du monstre quand il rejoint l'équipe (1 à {RandomizerCore.StatCap}). En combat, il garde ses stats normales.",
                    columns = { "N°", "Espèce", "Nv", "PV", "PM", "Atq", "Déf", "Vit", "Sag" },
                };
                foreach (int id in core.RandomStats.Keys.OrderBy(x => x))
                {
                    var e = MonsterDatabase.Get(id);
                    var v = core.RandomStats[id];
                    var row = new List<string> { $"#{id}", MonsterDatabase.SpeciesName(core.CurrentKind(id)), e?.Level.ToString() ?? "" };
                    row.AddRange(v.Select(x => x.ToString()));
                    s.rows.Add(row);
                }
                list.Add(s);
            }

            return list;
        }

        private static void AppendTable(StringBuilder sb, Section s)
        {
            sb.AppendLine($"── {s.title} ({s.rows.Count}) ──");
            if (s.note.Length > 0) sb.AppendLine(s.note);
            int n = s.columns.Count;
            var w = new int[n];
            for (int i = 0; i < n; i++) w[i] = s.columns[i].Length;
            foreach (var r in s.rows)
                for (int i = 0; i < n && i < r.Count; i++) w[i] = Math.Min(Math.Max(w[i], r[i].Length), 40);
            string Line(IList<string> cells) =>
                string.Join("  ", Enumerable.Range(0, n).Select(i => (i < cells.Count ? cells[i] : "").PadRight(w[i])));
            sb.AppendLine(Line(s.columns));
            sb.AppendLine(new string('─', Math.Min(w.Sum() + 2 * n, 140)));
            foreach (var r in s.rows) sb.AppendLine(Line(r));
            sb.AppendLine();
        }
    }
}
