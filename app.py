"""
DQM3 Randomizer — Panneau de contrôle
NiceGUI (serveur local dans le navigateur, http://127.0.0.1:8282)

Le panneau ne randomise rien lui-même : il fixe la seed et les options, puis écrit
Mods/DQM3Randomizer_config.json. Le mod MelonLoader fait la randomisation dans le jeu,
à partir des vraies données du jeu, et écrit le spoiler dans Mods/.
"""

import os
import re
import json
import random
from dataclasses import dataclass
from pathlib import Path
from nicegui import ui, app

ROOT = Path(__file__).parent

# ─── Dossier du jeu ───────────────────────────────────────────────────────────

GAME_FOLDER_NAME = "DRAGON QUEST MONSTERS 3"


def find_game_dir() -> Path:
    """
    Trouve le dossier du jeu, dans cet ordre :
      1. variable d'environnement DQM3_GAME_DIR
      2. fichier game_path.txt à côté de ce script (une ligne : le chemin du jeu)
      3. bibliothèque Steam par défaut, puis toutes les bibliothèques Steam (libraryfolders.vdf)
    """
    candidates: list[Path] = []
    env = os.environ.get("DQM3_GAME_DIR")
    if env:
        candidates.append(Path(env))
    txt = ROOT / "game_path.txt"
    if txt.exists():
        line = txt.read_text(encoding="utf-8-sig").strip().strip('"')
        if line:
            candidates.append(Path(line))
    steam_roots = [Path(os.environ.get("ProgramFiles(x86)", r"C:\Program Files (x86)")) / "Steam",
                   Path(os.environ.get("ProgramFiles", r"C:\Program Files")) / "Steam"]
    for steam in steam_roots:
        candidates.append(steam / "steamapps" / "common" / GAME_FOLDER_NAME)
        vdf = steam / "steamapps" / "libraryfolders.vdf"
        try:
            for lib in re.findall(r'"path"\s+"([^"]+)"', vdf.read_text(encoding="utf-8", errors="ignore")):
                candidates.append(Path(lib.replace("\\\\", "\\")) / "steamapps" / "common" / GAME_FOLDER_NAME)
        except OSError:
            pass
    for c in candidates:
        if (c / "DQMonsters3.exe").exists() or (c / "Mods").exists():
            return c
    return candidates[0] if candidates else Path(GAME_FOLDER_NAME)


@dataclass
class RandomizerSettings:
    seed: int = 0
    randomize_wild: bool = True
    randomize_scouting: bool = False
    randomize_starter: bool = False
    randomize_synthesis: bool = False
    randomize_stats: bool = False
    randomize_size: bool = False
    randomize_skills: bool = False
    randomize_items: bool = False
    keep_rank: bool = True
    keep_family: bool = False
    allow_bosses: bool = False


# ─── Constantes ───────────────────────────────────────────────────────────────

VERSION    = "1.0"
GAME_DIR   = find_game_dir()
MODS_DIR   = GAME_DIR / "Mods"
CONFIG     = MODS_DIR / "DQM3Randomizer_config.json"
ASSETS_DIR = ROOT / "assets"

app.add_static_files("/assets", str(ASSETS_DIR))

# ─── État ─────────────────────────────────────────────────────────────────────

current_settings = RandomizerSettings()
spoiler_state = {"text": ""}


def load_existing_config() -> None:
    """Reprend la dernière config écrite (seed + options) pour ne pas tout recocher."""
    try:
        cfg = json.loads(CONFIG.read_text(encoding="utf-8"))
    except Exception:
        return
    mapping = {
        "seed": "seed", "randomize_wild": "randomize_wild", "randomize_scouting": "randomize_scouting",
        "randomize_synthesis": "randomize_synthesis", "randomize_starter": "randomize_starter",
        "randomize_skills": "randomize_skills", "randomize_stats": "randomize_stats",
        "randomize_size": "randomize_size", "randomize_items": "randomize_items",
        "keep_rank": "keep_rank", "keep_family": "keep_family",
        "allow_bosses": "allow_bosses",
    }
    for key, attr in mapping.items():
        if key in cfg and hasattr(current_settings, attr):
            setattr(current_settings, attr, cfg[key])


load_existing_config()

# ─── Langue (FR / EN) ─────────────────────────────────────────────────────────
# Choix mémorisé dans .nicegui/storage-general.json (app.storage.general["lang"]).

I18N: dict[str, dict[str, str]] = {
    "fr": {
        "kicker": "Dragon Quest Monsters · The Dark Prince",
        "subtitle": "Choisis tes règles, fixe une seed, et redécouvre le jeu : espèces, recrues, "
                    "synthèses, stats et tailles changent à chaque partie.",
        "chip_mod_ok": "Mod installé", "chip_mod_bad": "Mod introuvable",
        "chip_game_ok": "Dossier du jeu détecté", "chip_game_bad": "Dossier du jeu introuvable",
        "seed_hint": "Même seed et mêmes options = exactement la même partie. "
                     "Partage-la pour faire la même run qu'un ami.",
        "seed_label": "Seed personnalisée", "seed_placeholder": "vide = au hasard", "seed_random": "AU HASARD",
        "btn_new_seed": "Nouvelle seed", "btn_copy": "Copier", "btn_reload": "Recharger", "btn_mods": "Dossier Mods",
        "btn_go": "Randomiser",
        "no_seed_copy": "Pas encore de seed : clique sur « Nouvelle seed ».",
        "seed_copied": "Seed {seed} copiée", "spoiler_copied": "Spoiler copié", "mods_missing": "Dossier Mods introuvable",
        "g_monsters": "Monstres", "g_monsters_hint": "Qui tu croises, qui tu recrutes, ce que tu fabriques.",
        "g_chaos": "Chaos", "g_chaos_hint": "Pour les runs qui ne ressemblent à aucune autre.",
        "g_rules": "Règles", "g_rules_hint": "S'appliquent aux monstres sauvages, au recrutement et au starter.",
        "o_wild": "Monstres sauvages",
        "o_wild_d": "Chaque monstre de la carte devient une autre espèce, synthèses comprises. "
                    "Niveau et chance de scout restent ceux de la zone.",
        "o_scout": "Recrutement", "o_scout_d": "Le monstre recruté rejoint l'équipe sous une autre espèce.",
        "o_starter": "Starter", "o_starter_d": "Ton tout premier monstre est tiré au hasard. Nouvelle partie requise.",
        "o_synth": "Synthèse", "o_synth_d": "Chaque recette donne une espèce au hasard, de n'importe quel rang. "
                                            "Deux rangs G peuvent donner un rang X.",
        "o_stats": "Stats full random", "o_stats_d": "Chaque stat de chaque monstre sauvage est tirée entre 1 et 999. "
                                                     "Le monstre recruté garde ces stats.",
        "o_size": "Taille aléatoire",
        "o_size_d": "Chaque monstre sauvage a une taille tirée au hasard, du plus petit au plus grand.",
        "o_skills": "Compétences", "o_skills_d": "Chaque espèce reçoit des compétences tirées au hasard.",
        "o_items": "Objets", "o_items_d": "Coffres, objets au sol et butin des monstres : n'importe quel objet. "
                                          "Les objets importants de l'histoire ne bougent pas.",
        "o_rank": "Conserver le rang", "o_rank_d": "Un rang F reste un rang F. Garde l'équilibre des zones.",
        "o_family": "Conserver la famille", "o_family_d": "Un slime reste un slime, un dragon reste un dragon.",
        "o_bosses": "Inclure les boss", "o_bosses_d": "Ajoute les monstres forts et non recrutables au mélange.",
        "sp_hint": "Généré par le mod dans le jeu. Cherche un monstre, un objet ou une compétence pour voir "
                   "tout ce qui le concerne : ce qu'il devient, ses recettes, son butin…",
        "sp_search": "Rechercher : slime, herbe, dragon…",
        "sp_found": "<b>{n}</b> ligne(s) trouvée(s) pour « {q} »",
        "sp_meta": "Seed <b>{seed}</b> · généré le {gen} · {count} section(s) — clique pour déplier",
        "sp_more": "… et {n} autres lignes : affine la recherche.",
        "sp_none": "Aucun résultat pour « {q} ».",
        "sp_need_seed": "Choisis d'abord une seed, puis clique sur « Randomiser ».",
        "sp_missing": "Pas encore de spoiler pour cette seed.\n\nLe mod l'écrit lui-même dans le jeu, au chargement "
                      "de la première zone : c'est là qu'il lit les vrais rangs, familles, noms et niveaux.\n\n"
                      "Lance le jeu, entre dans une zone, puis clique sur « Recharger ».",
        "status_idle": "Règle tes options, puis lance la randomisation.",
        "status_no_game": "Jeu introuvable (ou MelonLoader pas installé). Écris le dossier du jeu dans "
                          "game_path.txt, à côté de app.py, puis relance le panneau.",
        "status_write_err": "Impossible d'écrire la config : {err}",
        "status_ok": "Seed {seed} enregistrée. Lance le jeu : tout est prêt.",
        "notify_ok": "Config écrite dans Mods/",
        "footer": "DQM3 Randomizer par wizzy · licence MIT.<br>Mod de fan non officiel, sans lien avec Square Enix. "
                  "Ne modifie aucun fichier du jeu : tout se passe en mémoire, à chaque lancement. Inspiré de "
                  '<a href="https://github.com/Wire0n-misc/dqmj2-randomizer" target="_blank">dqmj2-randomizer</a>.',
    },
    "en": {
        "kicker": "Dragon Quest Monsters · The Dark Prince",
        "subtitle": "Pick your rules, set a seed, and rediscover the game: species, recruits, synthesis, "
                    "stats and sizes change every run.",
        "chip_mod_ok": "Mod installed", "chip_mod_bad": "Mod not found",
        "chip_game_ok": "Game folder found", "chip_game_bad": "Game folder not found",
        "seed_hint": "Same seed and same options = exactly the same run. Share it to play the same run as a friend.",
        "seed_label": "Custom seed", "seed_placeholder": "empty = random", "seed_random": "RANDOM",
        "btn_new_seed": "New seed", "btn_copy": "Copy", "btn_reload": "Reload", "btn_mods": "Mods folder",
        "btn_go": "Randomize",
        "no_seed_copy": "No seed yet: click “New seed”.",
        "seed_copied": "Seed {seed} copied", "spoiler_copied": "Spoiler copied", "mods_missing": "Mods folder not found",
        "g_monsters": "Monsters", "g_monsters_hint": "Who you meet, who you recruit, what you create.",
        "g_chaos": "Chaos", "g_chaos_hint": "For runs unlike any other.",
        "g_rules": "Rules", "g_rules_hint": "Apply to wild monsters, recruits and the starter.",
        "o_wild": "Wild monsters",
        "o_wild_d": "Every monster on the map becomes another species, synthesis-only ones included. "
                    "Level and scout chance stay those of the area.",
        "o_scout": "Recruiting", "o_scout_d": "The recruited monster joins your party as another species.",
        "o_starter": "Starter", "o_starter_d": "Your very first monster is random. Requires a new game.",
        "o_synth": "Synthesis", "o_synth_d": "Every recipe gives a random species, of any rank. "
                                             "Two G-rank monsters can give an X-rank.",
        "o_stats": "Full random stats", "o_stats_d": "Every stat of every wild monster is rolled between 1 and 999. "
                                                     "Recruited monsters keep them.",
        "o_size": "Random size", "o_size_d": "Every wild monster gets a random size, from the smallest to the biggest.",
        "o_skills": "Skills", "o_skills_d": "Every species gets random skills.",
        "o_items": "Items", "o_items_d": "Chests, ground items and monster drops can be any item. "
                                         "Key story items are never changed.",
        "o_rank": "Keep rank", "o_rank_d": "An F-rank stays an F-rank. Keeps areas balanced.",
        "o_family": "Keep family", "o_family_d": "A slime stays a slime, a dragon stays a dragon.",
        "o_bosses": "Include bosses", "o_bosses_d": "Adds strong and non-recruitable monsters to the pool.",
        "sp_hint": "Generated by the mod in game. Search a monster, an item or a skill to see everything "
                   "about it: what it becomes, its recipes, its drops…",
        "sp_search": "Search: slime, herb, dragon…",
        "sp_found": "<b>{n}</b> row(s) found for “{q}”",
        "sp_meta": "Seed <b>{seed}</b> · generated {gen} · {count} section(s) — click to expand",
        "sp_more": "… and {n} more rows: refine your search.",
        "sp_none": "No results for “{q}”.",
        "sp_need_seed": "Pick a seed first, then click “Randomize”.",
        "sp_missing": "No spoiler for this seed yet.\n\nThe mod writes it in game, when the first area loads: "
                      "that's when it reads the real ranks, families, names and levels.\n\n"
                      "Start the game, enter an area, then click “Reload”.",
        "status_idle": "Set your options, then randomize.",
        "status_no_game": "Game not found (or MelonLoader not installed). Write the game folder in game_path.txt, "
                          "next to app.py, then restart the panel.",
        "status_write_err": "Could not write the config: {err}",
        "status_ok": "Seed {seed} saved. Start the game: everything is ready.",
        "notify_ok": "Config written to Mods/",
        "footer": "DQM3 Randomizer by wizzy · MIT license.<br>Unofficial fan mod, not affiliated with Square Enix. "
                  "No game file is modified: everything happens in memory, at every launch. Inspired by "
                  '<a href="https://github.com/Wire0n-misc/dqmj2-randomizer" target="_blank">dqmj2-randomizer</a>.',
    },
}

# Le mod écrit le spoiler en français : traduction des titres/colonnes/notes pour l'anglais.
SPOILER_EN = {
    "Monstres sauvages": "Wild monsters", "Espèces absentes à l'état sauvage": "Species missing from the wild",
    "Recrutement": "Recruiting", "Synthèse": "Synthesis", "Compétences innées": "Innate skills",
    "Coffres et objets au sol": "Chests and ground items", "Butin des monstres": "Monster drops",
    "Stats full random": "Full random stats",
    "N°": "#", "Monstre d'origine": "Original monster", "Nv": "Lv", "Devient": "Becomes", "Rang": "Rank",
    "Famille": "Family", "Note": "Note", "Espèce": "Species", "Espèce recrutée": "Recruited species",
    "Recette (parents)": "Recipe (parents)", "Résultat normal": "Normal result", "Nouveau résultat": "New result",
    "Compétence normale": "Normal skill", "Nouvelle compétence": "New skill", "Emplacement": "Location",
    "Contenu normal": "Normal content", "Nouveau contenu": "New content", "Monstre": "Monster",
    "Butin normal": "Normal drop", "Nouveau butin": "New drop", "PV": "HP", "PM": "MP", "Atq": "Atk",
    "Déf": "Def", "Vit": "Agi", "Sag": "Wis",
    "Chaque monstre garde son niveau, ses stats et sa chance de scout ; seule l'espèce change. "
    "« synthèse » = espèce normalement absente à l'état sauvage.":
        "Each monster keeps its level, stats and scout chance; only the species changes. "
        "“synthesis” = species normally not found in the wild.",
    "Pas assez de monstres sauvages dans leur groupe pour les placer avec cette seed.":
        "Not enough wild monsters in their group to place them with this seed.",
    "Le monstre recruté rejoint l'équipe sous l'espèce de droite.":
        "The recruited monster joins your party as the species on the right.",
    "Chaque recette donne une espèce tirée au hasard, de n'importe quel rang.":
        "Every recipe gives a random species, of any rank.",
    "Compétence avec laquelle chaque espèce arrive (recrues, synthèses, ennemis).":
        "Skill each species comes with (recruits, synthesis, enemies).",
    "Les objets importants de l'histoire, l'or et les monstres ne sont pas modifiés.":
        "Key story items, gold and monsters are not changed.",
    "Objet lâché en fin de combat. Le taux de butin ne change pas.":
        "Item dropped after battle. Drop rates are unchanged.",
    "synthèse": "synthesis", "famille": "family", "rang": "rank",
}

GROUPS = [
    ("g_monsters", [("pets", "o_wild", "randomize_wild"), ("catching_pokemon", "o_scout", "randomize_scouting"),
                    ("egg", "o_starter", "randomize_starter"), ("science", "o_synth", "randomize_synthesis")]),
    ("g_chaos", [("casino", "o_stats", "randomize_stats"), ("straighten", "o_size", "randomize_size"),
                 ("auto_awesome", "o_skills", "randomize_skills"), ("redeem", "o_items", "randomize_items")]),
    ("g_rules", [("military_tech", "o_rank", "keep_rank"), ("diversity_3", "o_family", "keep_family"),
                 ("local_fire_department", "o_bosses", "allow_bosses")]),
]


def current_lang() -> str:
    try:
        lang = app.storage.general.get("lang", "fr")
    except Exception:
        lang = "fr"
    return lang if lang in I18N else "fr"


def t(key: str, **kw) -> str:
    text = I18N[current_lang()].get(key) or I18N["fr"].get(key, key)
    return text.format(**kw) if kw else text


def sp_tr(text: str) -> str:
    """Traduit un titre/colonne/note du spoiler si l'interface est en anglais."""
    if current_lang() != "en":
        return text
    return SPOILER_EN.get(text.strip(), text)

# ─── Style ────────────────────────────────────────────────────────────────────

HEAD = """
<link rel="preconnect" href="https://fonts.googleapis.com">
<link href="https://fonts.googleapis.com/css2?family=DotGothic16&family=Nunito:wght@400;600;700;800&display=swap" rel="stylesheet">
<style>
  :root {
    --navy: #0a0f2c;
    --navy-2: #121a46;
    --line: #f4f1ea;
    --gold: #f6c544;
    --gold-deep: #c9871b;
    --red: #b3202a;
    --text: #f4f1ea;
    --muted: #aab3d6;
    --ok: #7ee0a1;
  }
  html, body { margin: 0; min-height: 100%; }
  body {
    color: var(--text);
    font-family: 'Nunito', 'Segoe UI', system-ui, sans-serif;
    /* Fond par défaut (aucune image) : lueur rouge et dorée + fine trame diagonale.
       Une image perso dans assets/ le remplace (voir custom_background_css). */
    background-color: var(--navy);
    background-image:
      radial-gradient(ellipse 60% 70% at 88% 28%, rgba(179,32,42,.55), transparent 70%),
      radial-gradient(ellipse 50% 45% at 100% 100%, rgba(246,197,68,.14), transparent 70%),
      radial-gradient(ellipse 40% 50% at 0% 0%, rgba(60,80,200,.18), transparent 70%),
      repeating-linear-gradient(45deg, rgba(255,255,255,.028) 0 2px, transparent 2px 16px);
    background-attachment: fixed;
  }
  .q-page, .q-layout, .q-page-container, .nicegui-content { background: transparent !important; }
  .nicegui-content { padding: 0 !important; display: block !important; }

  .shell {
    width: min(760px, 100%);
    margin-left: clamp(0px, 6vw, 96px);
    padding: 48px 24px 140px;
    box-sizing: border-box;
  }

  /* ── En-tête ── */
  .kicker {
    font-family: 'DotGothic16', monospace;
    color: var(--gold);
    letter-spacing: .18em;
    font-size: .85rem;
    text-transform: uppercase;
  }
  .title {
    font-family: 'DotGothic16', monospace;
    font-size: clamp(2.6rem, 6vw, 4.2rem);
    line-height: 1;
    margin: 10px 0 8px;
    color: #fff;
    text-shadow: 4px 4px 0 var(--red), 8px 8px 0 rgba(0,0,0,.35);
  }
  .subtitle { color: var(--muted); max-width: 520px; line-height: 1.5; margin: 0 0 18px; }
  .chips { display: flex; gap: 8px; flex-wrap: wrap; }
  .chip {
    font-size: .78rem; font-weight: 700; padding: 4px 10px;
    border: 1px solid rgba(244,241,234,.25); border-radius: 999px; color: var(--muted);
    background: rgba(10,15,44,.6);
  }
  .chip.ok { color: var(--ok); border-color: rgba(126,224,161,.45); }
  .chip.bad { color: #ff8a8a; border-color: rgba(255,138,138,.45); }

  /* ── Sélecteur de langue ── */
  .lang-switch { display: flex; justify-content: flex-end; gap: 6px; margin-bottom: -26px; position: relative; z-index: 2; }
  .lang-btn {
    min-width: 0 !important; padding: 2px 10px !important; min-height: 0 !important;
    background: transparent !important; color: var(--muted) !important; box-shadow: none !important;
    border: 2px solid rgba(244,241,234,.25) !important; border-radius: 7px !important;
    font-family: 'DotGothic16', monospace !important; letter-spacing: .08em !important;
  }
  .lang-btn:hover { color: #fff !important; border-color: rgba(244,241,234,.6) !important; }
  .lang-btn.active { color: var(--navy) !important; background: var(--gold) !important; border-color: var(--gold) !important; }

  /* ── Fenêtres façon menu Dragon Quest ── */
  .dq-window {
    position: relative;
    margin-top: 34px;
    background: linear-gradient(180deg, rgba(18,26,70,.94), rgba(10,15,44,.94));
    border: 3px solid var(--line);
    border-radius: 12px;
    box-shadow: inset 0 0 0 3px var(--navy), inset 0 0 0 5px rgba(244,241,234,.35), 0 18px 40px rgba(0,0,0,.45);
    padding: 26px 20px 20px;
  }
  .dq-legend {
    position: absolute; top: -15px; left: 18px;
    background: var(--navy); border: 3px solid var(--line); border-radius: 8px;
    padding: 2px 12px;
    font-family: 'DotGothic16', monospace; font-size: 1rem; letter-spacing: .08em; color: #fff;
  }
  .dq-hint { color: var(--muted); font-size: .9rem; margin: 0 0 14px; }

  /* ── Seed ── */
  .seed-row { display: flex; gap: 16px; align-items: stretch; flex-wrap: wrap; }
  .seed-value {
    flex: 1 1 240px;
    font-family: 'DotGothic16', monospace;
    font-size: clamp(1.8rem, 4vw, 2.5rem);
    letter-spacing: .12em;
    color: var(--gold);
    background: rgba(0,0,0,.35);
    border: 2px dashed rgba(246,197,68,.45);
    border-radius: 10px;
    display: flex; align-items: center; justify-content: center;
    min-height: 76px;
  }
  .seed-side { flex: 1 1 220px; display: flex; flex-direction: column; gap: 10px; }
  .seed-side .q-field__control { background: rgba(0,0,0,.35) !important; }
  .btn-row { display: flex; gap: 8px; flex-wrap: wrap; }

  .ghost-btn {
    background: transparent !important; color: var(--text) !important;
    border: 2px solid rgba(244,241,234,.45) !important; border-radius: 8px !important;
    font-weight: 700 !important; text-transform: none !important; box-shadow: none !important;
  }
  .ghost-btn:hover { border-color: var(--gold) !important; color: var(--gold) !important; }

  /* ── Tuiles d'option ── */
  .tiles { display: grid; grid-template-columns: repeat(auto-fill, minmax(300px, 1fr)); gap: 10px; }
  .tile {
    position: relative;
    display: flex; gap: 12px; align-items: flex-start;
    padding: 14px 14px 14px 30px;
    border: 2px solid rgba(244,241,234,.14);
    border-radius: 10px;
    background: rgba(0,0,0,.22);
    cursor: pointer; user-select: none;
    transition: border-color .15s, background .15s, transform .15s;
  }
  .tile::before {               /* le curseur ▶ des menus DQ */
    content: '▶'; position: absolute; left: 10px; top: 16px;
    color: #fff; font-size: .75rem; opacity: 0; transform: translateX(-4px);
    transition: opacity .15s, transform .15s;
  }
  .tile:hover { border-color: rgba(244,241,234,.5); background: rgba(255,255,255,.04); }
  .tile:hover::before { opacity: 1; transform: none; animation: blink 1s steps(2) infinite; }
  @keyframes blink { 50% { opacity: .25; } }
  .tile.on { border-color: var(--gold); background: rgba(246,197,68,.09); }
  .tile .q-icon { font-size: 26px; color: var(--muted); margin-top: 1px; }
  .tile.on .q-icon { color: var(--gold); }
  .tile-title { font-weight: 800; font-size: 1rem; color: #fff; }
  .tile-desc { color: var(--muted); font-size: .85rem; line-height: 1.4; margin-top: 2px; }
  .tile-state {
    margin-left: auto; flex: none;
    font-family: 'DotGothic16', monospace; font-size: .8rem; letter-spacing: .06em;
    padding: 2px 8px; border-radius: 6px;
    color: var(--muted); border: 1px solid rgba(244,241,234,.2);
  }
  .tile.on .tile-state { color: var(--navy); background: var(--gold); border-color: var(--gold); }

  /* ── Spoiler ── */
  .spoiler {
    font-family: Consolas, 'DotGothic16', monospace; font-size: .78rem; line-height: 1.45;
    color: #cfe3ff; background: rgba(0,0,0,.45);
    border-radius: 8px; padding: 14px; white-space: pre; overflow: auto;
    max-height: 420px; min-height: 120px;
  }
  .sp-search .q-field__control { background: rgba(0,0,0,.35) !important; }
  .sp-meta { color: var(--muted); font-size: .82rem; margin: 10px 0 4px; }
  .sp-meta b { color: var(--gold); font-weight: 800; }
  .sp-section {
    margin-top: 10px; border: 2px solid rgba(244,241,234,.14); border-radius: 10px;
    background: rgba(0,0,0,.22); overflow: hidden;
  }
  .sp-section[open] { border-color: rgba(244,241,234,.4); }
  .sp-section > summary {
    list-style: none; cursor: pointer; user-select: none;
    display: flex; align-items: center; gap: 10px; padding: 11px 14px;
    font-weight: 800; color: #fff;
  }
  .sp-section > summary::-webkit-details-marker { display: none; }
  .sp-section > summary::before {
    content: '▶'; font-size: .7rem; color: var(--gold); transition: transform .15s;
  }
  .sp-section[open] > summary::before { transform: rotate(90deg); }
  .sp-count {
    margin-left: auto; font-family: 'DotGothic16', monospace; font-size: .8rem;
    color: var(--navy); background: var(--gold); border-radius: 6px; padding: 1px 8px;
  }
  .sp-count.zero { background: transparent; color: var(--muted); border: 1px solid rgba(244,241,234,.2); }
  .sp-note { color: var(--muted); font-size: .82rem; padding: 0 14px 8px; }
  .sp-scroll { max-height: 420px; overflow: auto; border-top: 1px solid rgba(244,241,234,.12); }
  .sp-table { width: 100%; border-collapse: collapse; font-size: .84rem; }
  .sp-table th {
    position: sticky; top: 0; z-index: 1; text-align: left; white-space: nowrap;
    background: #141c4c; color: var(--muted); font-weight: 700; font-size: .75rem;
    text-transform: uppercase; letter-spacing: .05em; padding: 8px 10px;
  }
  .sp-table td { padding: 6px 10px; border-top: 1px solid rgba(244,241,234,.07); color: var(--text); }
  .sp-table tr:hover td { background: rgba(255,255,255,.04); }
  .sp-table td.arrow { color: var(--gold); font-weight: 800; }
  .sp-table mark { background: rgba(246,197,68,.35); color: #fff; border-radius: 3px; padding: 0 2px; }
  .sp-more { color: var(--muted); font-size: .8rem; padding: 8px 14px; }
  .rank {
    display: inline-block; min-width: 22px; text-align: center; border-radius: 5px;
    font-family: 'DotGothic16', monospace; font-size: .78rem; padding: 0 5px; color: #0a0f2c;
  }
  .rank-G { background: #b9c0cf; } .rank-F { background: #9fd4a3; } .rank-E { background: #8fd0e6; }
  .rank-D { background: #9db4ff; } .rank-C { background: #c9a6ff; } .rank-B { background: #ffb3d9; }
  .rank-A { background: #ffc078; } .rank-S { background: #ff8a8a; } .rank-X { background: #f6c544; }
  .tag-synth { color: var(--gold); font-size: .75rem; font-weight: 700; }

  /* ── Barre d'action ── */
  .action-bar {
    position: fixed; left: 0; right: 0; bottom: 0; z-index: 10;
    background: linear-gradient(0deg, rgba(10,15,44,.98) 60%, rgba(10,15,44,0));
    padding: 26px 0 18px;
  }
  .action-inner {
    width: min(760px, 100%); margin-left: clamp(0px, 6vw, 96px);
    padding: 0 24px; box-sizing: border-box;
    display: flex; align-items: center; gap: 16px;
  }
  .status { flex: 1; color: var(--muted); font-weight: 600; min-height: 1.4em; }
  .status.ok { color: var(--ok); }
  .status.err { color: #ff8a8a; }
  .go-btn {
    background: var(--gold) !important; color: var(--navy) !important;
    font-family: 'DotGothic16', monospace !important; font-size: 1.25rem !important;
    letter-spacing: .12em !important; text-transform: uppercase !important;
    padding: 10px 30px !important; border-radius: 10px !important;
    border: 3px solid #fff !important;
    box-shadow: 0 5px 0 var(--gold-deep), 0 10px 24px rgba(0,0,0,.45) !important;
    transition: transform .08s, box-shadow .08s !important;
  }
  .go-btn:hover { transform: translateY(-1px); }
  .go-btn:active { transform: translateY(4px); box-shadow: 0 1px 0 var(--gold-deep) !important; }

  .footer { color: rgba(170,179,214,.6); font-size: .75rem; margin-top: 28px; line-height: 1.5; }
  .footer a { color: inherit; }

  @media (max-width: 900px) {
    .shell, .action-inner { margin-left: 0; }
  }
</style>
"""


def find_custom_background() -> str | None:
    """Image de fond perso : assets/background.(webp|jpg|jpeg|png), si présente."""
    for ext in ("webp", "jpg", "jpeg", "png"):
        if (ASSETS_DIR / f"background.{ext}").exists():
            return f"background.{ext}"
    return None


def custom_background_css(filename: str) -> str:
    """Fond avec image perso : image à droite, dégradé sombre à gauche pour la lisibilité."""
    url = f"/assets/{filename}"
    return f"""
<style>
  body {{
    background-image:
      linear-gradient(90deg, rgba(10,15,44,.97) 0%, rgba(10,15,44,.93) 38%, rgba(10,15,44,.55) 62%, rgba(10,15,44,.10) 100%),
      url('{url}');
    background-size: cover, cover;
    background-position: center, 72% center;
    background-attachment: fixed, fixed;
  }}
  @media (max-width: 900px) {{
    body {{
      background-image:
        linear-gradient(180deg, rgba(10,15,44,.80), rgba(10,15,44,.96) 45%),
        url('{url}');
      background-position: center, 70% top;
    }}
  }}
</style>
"""

# ─── Logique ──────────────────────────────────────────────────────────────────


def write_config(seed: int) -> None:
    s = current_settings
    cfg = {
        "seed": seed,
        "randomize_wild": s.randomize_wild,
        "randomize_scouting": s.randomize_scouting,
        "randomize_synthesis": s.randomize_synthesis,
        "randomize_starter": s.randomize_starter,
        "randomize_skills": s.randomize_skills,
        "randomize_stats": s.randomize_stats,
        "randomize_size": s.randomize_size,
        "randomize_items": s.randomize_items,
        "keep_rank": s.keep_rank,
        "keep_family": s.keep_family,
        "allow_bosses": s.allow_bosses,
        # options pas encore implémentées dans le mod : toujours désactivées
        "challenge_stronger": False,
        "challenge_reduced_xp": False,
        "challenge_increased_xp": False,
    }
    CONFIG.write_text(json.dumps(cfg, indent=2), encoding="utf-8")


def read_spoiler(seed: int) -> str:
    """Texte brut du spoiler (pour le bouton Copier)."""
    path = MODS_DIR / f"DQM3Randomizer_spoiler_{seed}.txt"
    return path.read_text(encoding="utf-8") if path.exists() else t("sp_missing")


def read_spoiler_data(seed: int) -> dict | None:
    """Spoiler structuré écrit par le mod (sections → colonnes + lignes)."""
    path = MODS_DIR / f"DQM3Randomizer_data_{seed}.json"
    try:
        data = json.loads(path.read_text(encoding="utf-8-sig"))
    except Exception:
        return None
    return data if isinstance(data.get("sections"), list) else None


MAX_ROWS = 400  # lignes affichées par section (au-delà : affiner la recherche)


def _cell_html(col: str, value: str, query: str) -> str:
    import html as _h
    text = _h.escape(value)
    if col.strip().lower() == "rang" and value:
        return f'<span class="rank rank-{_h.escape(value)}">{text}</span>'
    if col == "Note" and value:
        return f'<span class="tag-synth">{_h.escape(sp_tr(value))}</span>'
    if query:
        low = value.lower()
        i = low.find(query)
        if i >= 0:
            j = i + len(query)
            text = _h.escape(value[:i]) + "<mark>" + _h.escape(value[i:j]) + "</mark>" + _h.escape(value[j:])
    return text


def render_spoiler(data: dict, query: str) -> tuple[str, int]:
    """HTML des sections filtrées par la recherche + nombre total de lignes trouvées."""
    import html as _h
    q = (query or "").strip().lower()
    parts, total = [], 0
    for sec in data.get("sections", []):
        cols = sec.get("columns", [])
        rows = sec.get("rows", [])
        if q:
            rows = [r for r in rows if any(q in str(c).lower() for c in r)]
        total += len(rows)
        if q and not rows:
            continue
        arrow_cols = {i for i, c in enumerate(cols) if c.startswith("Devient") or c.startswith("Nouve")}
        head = "".join(f"<th>{_h.escape(sp_tr(c))}</th>" for c in cols)
        body = []
        for r in rows[:MAX_ROWS]:
            cells = []
            for i, c in enumerate(cols):
                v = str(r[i]) if i < len(r) else ""
                cls = ' class="arrow"' if i in arrow_cols else ""
                cells.append(f"<td{cls}>{_cell_html(c, v, q)}</td>")
            body.append("<tr>" + "".join(cells) + "</tr>")
        more = (f'<div class="sp-more">{t("sp_more", n=len(rows) - MAX_ROWS)}</div>'
                if len(rows) > MAX_ROWS else "")
        is_open = " open" if q else ""
        count_cls = "sp-count" + ("" if rows else " zero")
        parts.append(
            f'<details class="sp-section"{is_open}>'
            f'<summary>{_h.escape(sp_tr(sec.get("title", "")))}<span class="{count_cls}">{len(rows)}</span></summary>'
            f'<div class="sp-note">{_h.escape(sp_tr(sec.get("note", "")))}</div>'
            f'<div class="sp-scroll"><table class="sp-table"><thead><tr>{head}</tr></thead>'
            f'<tbody>{"".join(body)}</tbody></table>{more}</div></details>'
        )
    if q and not parts:
        parts.append(f'<div class="sp-meta">{t("sp_none", q=_h.escape(query))}</div>')
    return "".join(parts), total


# ─── Page ─────────────────────────────────────────────────────────────────────


def option_tile(icon: str, title: str, desc: str, attr: str) -> None:
    tile = ui.element("div").classes("tile")
    with tile:
        ui.icon(icon)
        with ui.element("div"):
            ui.html(f'<div class="tile-title">{title}</div><div class="tile-desc">{desc}</div>')
        state = ui.html("").classes("tile-state")

    def refresh() -> None:
        on = bool(getattr(current_settings, attr))
        if on:
            tile.classes(add="on")
        else:
            tile.classes(remove="on")
        state.set_content("ON" if on else "OFF")

    def toggle() -> None:
        setattr(current_settings, attr, not getattr(current_settings, attr))
        refresh()

    tile.on("click", toggle)
    refresh()


@ui.page("/")
def main_page() -> None:
    ui.add_head_html(HEAD)
    bg = find_custom_background()
    if bg:
        ui.add_head_html(custom_background_css(bg))
    mods_ok = MODS_DIR.exists()
    mod_ok = (MODS_DIR / "DQM3Randomizer.dll").exists()
    lang = current_lang()

    def set_lang(new_lang: str) -> None:
        app.storage.general["lang"] = new_lang
        ui.navigate.reload()

    with ui.element("div").classes("shell"):

        # ── En-tête ──
        with ui.element("div").classes("lang-switch"):
            for code in ("fr", "en"):
                ui.button(code.upper(), on_click=lambda c=code: set_lang(c), color=None) \
                    .classes("lang-btn" + (" active" if code == lang else ""))
        ui.html(f"""
          <div class="kicker">{t("kicker")}</div>
          <h1 class="title">Randomizer</h1>
          <p class="subtitle">{t("subtitle")}</p>
          <div class="chips">
            <span class="chip">v{VERSION}</span>
            <span class="chip {'ok' if mod_ok else 'bad'}">{t("chip_mod_ok") if mod_ok else t("chip_mod_bad")}</span>
            <span class="chip {'ok' if mods_ok else 'bad'}">{t("chip_game_ok") if mods_ok else t("chip_game_bad")}</span>
          </div>
        """)

        # ── Seed ──
        with ui.element("div").classes("dq-window"):
            ui.html('<div class="dq-legend">SEED</div>')
            ui.html(f'<p class="dq-hint">{t("seed_hint")}</p>')
            with ui.element("div").classes("seed-row"):
                seed_value = ui.label().classes("seed-value")
                with ui.element("div").classes("seed-side"):
                    seed_input = ui.input(t("seed_label"), placeholder=t("seed_placeholder")).props("dark outlined dense")

                    def show_seed() -> None:
                        seed_value.text = str(current_settings.seed) if current_settings.seed else t("seed_random")

                    def on_seed_input(e) -> None:
                        v = (e.value or "").strip()
                        current_settings.seed = int(v) if v.isdigit() and int(v) > 0 else 0
                        show_seed()

                    seed_input.on_value_change(on_seed_input)

                    def new_seed() -> None:
                        current_settings.seed = random.randint(1, 999_999_999)
                        seed_input.value = str(current_settings.seed)
                        show_seed()

                    def copy_seed() -> None:
                        if not current_settings.seed:
                            ui.notify(t("no_seed_copy"), type="warning")
                            return
                        ui.clipboard.write(str(current_settings.seed))
                        ui.notify(t("seed_copied", seed=current_settings.seed), type="positive")

                    with ui.element("div").classes("btn-row"):
                        ui.button(t("btn_new_seed"), icon="casino", on_click=new_seed, color=None).classes("ghost-btn")
                        ui.button(t("btn_copy"), icon="content_copy", on_click=copy_seed, color=None).classes("ghost-btn")
            if current_settings.seed:
                seed_input.value = str(current_settings.seed)
            show_seed()

        # ── Groupes d'options ──
        for group_key, options in GROUPS:
            with ui.element("div").classes("dq-window"):
                ui.html(f'<div class="dq-legend">{t(group_key).upper()}</div>')
                ui.html(f'<p class="dq-hint">{t(group_key + "_hint")}</p>')
                with ui.element("div").classes("tiles"):
                    for icon, key, attr in options:
                        option_tile(icon, t(key), t(key + "_d"), attr)

        # ── Spoiler ──
        with ui.element("div").classes("dq-window"):
            ui.html('<div class="dq-legend">SPOILER</div>')
            ui.html(f'<p class="dq-hint">{t("sp_hint")}</p>')
            search = ui.input(placeholder=t("sp_search")).props(
                "dark outlined dense clearable debounce=250").classes("sp-search w-full")
            with search.add_slot("prepend"):
                ui.icon("search")
            meta = ui.html("").classes("sp-meta")
            sections_box = ui.html("")
            raw_box = ui.label().classes("spoiler")

            def render() -> None:
                data = spoiler_state.get("data")
                if data is None:
                    meta.set_content("")
                    sections_box.set_content("")
                    raw_box.set_visibility(True)
                    raw_box.text = spoiler_state["text"]
                    return
                raw_box.set_visibility(False)
                html_sections, found = render_spoiler(data, search.value or "")
                q = (search.value or "").strip()
                if q:
                    import html as _h
                    meta.set_content(t("sp_found", n=found, q=_h.escape(q)))
                else:
                    meta.set_content(t("sp_meta", seed=data.get("seed", ""), gen=data.get("generated", ""),
                                       count=len(data.get("sections", []))))
                sections_box.set_content(html_sections)

            def reload_spoiler() -> None:
                if not current_settings.seed:
                    spoiler_state["text"] = t("sp_need_seed")
                    spoiler_state["data"] = None
                else:
                    spoiler_state["text"] = read_spoiler(current_settings.seed)
                    spoiler_state["data"] = read_spoiler_data(current_settings.seed)
                render()

            search.on_value_change(lambda _: render())

            def copy_spoiler() -> None:
                ui.clipboard.write(spoiler_state["text"])
                ui.notify(t("spoiler_copied"), type="positive")

            def open_mods() -> None:
                if MODS_DIR.exists():
                    os.startfile(str(MODS_DIR))
                else:
                    ui.notify(t("mods_missing"), type="negative")

            with ui.element("div").classes("btn-row").style("margin-top:12px"):
                ui.button(t("btn_reload"), icon="refresh", on_click=reload_spoiler, color=None).classes("ghost-btn")
                ui.button(t("btn_copy"), icon="content_copy", on_click=copy_spoiler, color=None).classes("ghost-btn")
                ui.button(t("btn_mods"), icon="folder_open", on_click=open_mods, color=None).classes("ghost-btn")
            reload_spoiler()

        ui.html(f'<div class="footer">{t("footer")}</div>')

    # ── Barre d'action ──
    with ui.element("div").classes("action-bar"):
        with ui.element("div").classes("action-inner"):
            status = ui.label(t("status_idle")).classes("status")

            def go() -> None:
                if not current_settings.seed:
                    current_settings.seed = random.randint(1, 999_999_999)
                    seed_input.value = str(current_settings.seed)
                show_seed()
                status.classes(remove="ok err")
                if not MODS_DIR.exists():
                    status.text = t("status_no_game")
                    status.classes(add="err")
                    return
                try:
                    write_config(current_settings.seed)
                except Exception as ex:
                    status.text = t("status_write_err", err=ex)
                    status.classes(add="err")
                    return
                status.text = t("status_ok", seed=current_settings.seed)
                status.classes(add="ok")
                reload_spoiler()
                ui.notify(t("notify_ok"), type="positive")

            ui.button(t("btn_go"), on_click=go, color=None).classes("go-btn")

# ─── Lancement ────────────────────────────────────────────────────────────────

def _free_port(port: int) -> None:
    """Termine tout processus qui occupe le port donné."""
    import socket, subprocess, re
    with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as s:
        if s.connect_ex(("127.0.0.1", port)) != 0:
            return  # port libre
    try:
        # netstat sort dans la page de code de la console (cp850 sur Windows FR) : on
        # décode en ignorant les caractères non reconnus, seuls les chiffres comptent.
        out = subprocess.check_output(["netstat", "-ano"], creationflags=0x08000000)
        out = out.decode("cp850", errors="ignore")
        for line in out.splitlines():
            if f":{port}" in line and "LISTENING" in line:
                m = re.search(r"\s(\d+)$", line.strip())
                if m:
                    pid = int(m.group(1))
                    subprocess.call(["taskkill", "/F", "/PID", str(pid)], creationflags=0x08000000)
                    print(f"[INFO] Port {port} libéré (PID {pid})")
    except Exception as e:
        print(f"[AVERTISSEMENT] Impossible de libérer le port {port}: {e}")


if __name__ in {"__main__", "__mp_main__"}:
    _free_port(8282)
    ui.run(
        title="DQM3 Randomizer",
        port=8282,
        host="127.0.0.1",
        reload=False,
        favicon="🎲",
        dark=True,
    )
