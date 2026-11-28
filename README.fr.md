# DQM3 Randomizer

*par **wizzy***

Randomizer pour **Dragon Quest Monsters : The Dark Prince** (version PC Steam).
Monstres sauvages, recrues, starter, synthèses, compétences, objets, stats, tailles :
chaque seed donne une partie différente.

> 🇬🇧 *[English version](README.md)*

### ⬇️ [Télécharger la dernière version](../../releases/latest)
Prends **DQM3-Randomizer-v1.0.zip** sur la page de la release (pas « Source code ») : la DLL du mod est dedans, dans le dossier `Mods`.

### 💬 [Rejoindre la communauté Discord](https://discord.gg/RPmyrrx4re)
Partage tes seeds et tes équipes, fais des courses avec tes amis, trouve de l'aide pour l'installation et signale les bugs.

---

## Fonctionnalités

| Option | Ce qu'elle fait |
|---|---|
| **Monstres sauvages** | Chaque monstre de la carte devient une autre espèce, y compris celles obtenues normalement par synthèse. Niveau, stats et chance de scout restent ceux de la zone. Visible aussi sur la carte. |
| **Recrutement** | Le monstre recruté rejoint l'équipe sous une autre espèce. |
| **Starter** | Le tout premier monstre de la partie est tiré au hasard (nouvelle partie requise). |
| **Synthèse** | Chaque recette donne une espèce au hasard, de n'importe quel rang. Toutes les espèces restent obtenables. |
| **Compétences** | Chaque espèce reçoit des compétences tirées au hasard (recrues, synthèses, ennemis). |
| **Objets** | Coffres, objets au sol et butin des monstres contiennent n'importe quel objet. Les objets importants de l'histoire ne bougent pas. |
| **Stats full random** | Chaque stat de chaque monstre sauvage est tirée entre 1 et 999. Le monstre recruté les garde. |
| **Taille aléatoire** | Chaque monstre sauvage a une taille au hasard, visible sur la carte et identique en combat. |

Règles combinables : **conserver le rang**, **conserver la famille**, **inclure les boss**.

---

## Captures d'écran

<p align="center">
  <img src="screenshots/desert-giant-dragons.jpg" width="100%" alt="Dragons géants dans le désert">
  <br><i>Tailles aléatoires : des dragons géants dans le désert</i>
</p>

<table>
  <tr>
    <td width="50%"><img src="screenshots/meadow.jpg" alt="Monstres randomisés dans une prairie"></td>
    <td width="50%"><img src="screenshots/candy-land.jpg" alt="Monstres randomisés au pays des gâteaux"></td>
  </tr>
  <tr>
    <td width="50%"><img src="screenshots/volcano.jpg" alt="Monstre randomisé dans le volcan"></td>
    <td width="50%"><img src="screenshots/starry-night.jpg" alt="Monstre randomisé sous le ciel étoilé"></td>
  </tr>
  <tr>
    <td colspan="2" align="center"><img src="screenshots/factory.jpg" width="50%" alt="Monstres randomisés dans l'usine"></td>
  </tr>
</table>
<p align="center"><i>Tous les monstres de ces captures ont été randomisés : aucun ne vit là normalement.</i></p>

- **Seed** : même seed + mêmes options = exactement la même partie. Idéal pour faire la même run qu'un ami.
- **Panneau en français et en anglais** (bouton FR / EN en haut à droite).
- **Spoiler** : le mod écrit un spoiler complet (noms dans la langue du jeu), consultable dans le panneau avec une recherche.
- **Rien n'est modifié sur le disque** : tout se passe en mémoire, à chaque lancement du jeu. Désinstaller = supprimer la DLL.

---

## Installation (joueurs)

### Prérequis
1. **Dragon Quest Monsters : The Dark Prince** sur Steam (PC).
2. **[MelonLoader](https://github.com/LavaGang/MelonLoader/releases) 0.7.x** installé sur le jeu, puis **lancer le jeu une fois** (MelonLoader prépare ses fichiers au premier lancement).
3. **[Python 3.10+](https://www.python.org/downloads/)** pour le panneau de contrôle (cocher *Add Python to PATH* à l'installation).

### Étapes
1. Télécharge la dernière version dans l'onglet **Releases** de ce dépôt.
2. Copie `DQM3Randomizer.dll` dans le dossier `Mods` du jeu
   (par défaut : `C:\Program Files (x86)\Steam\steamapps\common\DRAGON QUEST MONSTERS 3\Mods`).
3. Extrais le reste du zip où tu veux, puis double-clique sur **`run_randomizer.bat`**.
   Le panneau s'ouvre dans ton navigateur : `http://127.0.0.1:8282`.
4. Choisis tes options et ta seed, clique sur **Randomiser**, puis lance le jeu.

> Le panneau trouve le jeu tout seul (bibliothèques Steam). S'il ne le trouve pas, crée un fichier
> `game_path.txt` à côté de `app.py` contenant le dossier du jeu, sur une seule ligne.

### Quand la randomisation a-t-elle lieu ?
Dès que tu charges ta sauvegarde et que tu entres dans **n'importe quelle zone** (même une ville, pas
besoin d'être dans une zone avec des monstres), le mod randomise tout et écrit le spoiler.

### Voir le spoiler
Une fois en jeu, clique sur le bouton **Recharger** **du panneau** pour afficher le spoiler (ce que
chaque monstre est devenu, les recettes, les butins…). Ce bouton rafraîchit seulement le panneau : il
n'y a rien à recharger dans le jeu, et le randomizer marche même si tu n'ouvres jamais le spoiler.

### Changer d'options
Clique sur **Randomiser** dans le panneau, puis **relance le jeu** : le mod ne lit les options qu'au démarrage.

---

## Bon à savoir

- Le starter et les monstres déjà dans ta sauvegarde gardent leurs compétences ; les coffres déjà ouverts restent vides.
- Les monstres du tutoriel, les boss et les combats scénarisés ne sont pas modifiés (sauf l'option *Inclure les boss* pour les monstres forts du terrain).
- Une espèce n'apparaît à l'état sauvage qu'à un niveau où le jeu la fait apparaître normalement : un rang X en première zone sera faible… ou très fort, selon les options.
- Mod testé avec MelonLoader 0.7.3. Une mise à jour du jeu peut le casser.

---

## Compiler depuis les sources

Prérequis : **.NET SDK 8**, MelonLoader installé sur le jeu et le jeu lancé une fois.

```
build_mod.bat
```

Le script compile `src/DQM3Randomizer` et copie la DLL dans le dossier `Mods` du jeu.
Si le jeu n'est pas dans le dossier Steam par défaut, mets son chemin dans `game_path.txt`
ou compile à la main :

```
dotnet build src\DQM3Randomizer\DQM3Randomizer.csproj -c Release -p:GameDir="D:\SteamLibrary\steamapps\common\DRAGON QUEST MONSTERS 3"
```

### Structure
```
app.py                    Panneau de contrôle (NiceGUI) : options, seed, spoiler
run_randomizer.bat        Lance le panneau
build_mod.bat             Compile le mod
src/DQM3Randomizer/       Mod MelonLoader (C#)
  RandomizerCore.cs       Toute la logique de randomisation
  MonsterDatabase.cs      Lecture des tables du jeu (espèces, rangs, familles, noms)
  SpoilerLog.cs           Spoiler texte + JSON
  ConfigBridge.cs         Lecture de la config écrite par le panneau
  Patches/                Hooks Harmony (rencontres, tailles, recrutement, starter)
```

### Fonctionnement
Le panneau écrit `Mods/DQM3Randomizer_config.json`. Au démarrage du jeu, le mod lit cette config,
puis, quand le jeu a chargé ses tables, modifie en mémoire les tables du jeu (ennemis, espèces,
recettes, objets…) à partir de la seed. Quelques hooks Harmony gèrent ce qui ne passe pas par
les tables (taille sur la carte, recrue, starter). Toutes les données viennent du jeu lui-même au
lancement : aucun fichier du jeu n'est distribué ni modifié.

---

## Signaler un bug & contact

Un bug ou une idée ? Poste-le sur le **[serveur Discord de la communauté](https://discord.gg/RPmyrrx4re)**
(#bug-reports), contacte-moi directement sur **Discord : `wizzyyy9`**, ou ouvre une [issue](../../issues) sur ce dépôt.

Pour que je puisse corriger vite, envoie :
- ton fichier de log : `MelonLoader\Latest.log` dans le dossier du jeu,
- ta **seed** et les options cochées,
- ce qui s'est passé, et à quel moment (sur la carte, en combat, au recrutement…).

---

## Avertissement

Mod de fan **non officiel**, sans lien avec Square Enix. *Dragon Quest* et tous les noms, personnages
et contenus associés appartiennent à leurs propriétaires. Ce dépôt ne contient aucune donnée ni
aucun fichier du jeu. Fais une copie de ta sauvegarde avant de jouer avec un mod.

Inspiré de [dqmj2-randomizer](https://github.com/Wire0n-misc/dqmj2-randomizer).

## Licence

Code sous licence [MIT](LICENSE) © 2026 wizzy — tu peux le réutiliser et le modifier librement,
en gardant la mention de copyright. La licence ne couvre que le code du projet, pas le jeu.
