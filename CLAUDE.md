# Kenta — CLAUDE.md (racine)

Jeu d'arcade **Kenta** : runner/plateformeur rythmique en **pixel art** (façon « music levels » de Rayman Legends × Geometry Dash) pour la borne MMI **Anatidae**, plus un **site one-page** sur VPS qui communique avec le jeu. DA : [docs/da-kenta.md](docs/da-kenta.md) (le PDF fait foi) ; mise en œuvre : [docs/art-direction.md](docs/art-direction.md).
Équipe : **Lou Calmes, Lucas Corrieras, Jeremy Hordé** (rôles : voir [docs/decisions.md](docs/decisions.md)), tous sous Claude Code. Langue du projet : **français** (docs, commits, UI). Code : identifiants en anglais.

Livrables : 1) le jeu Unity WebGL déposé sur la borne, 2) le site (présentation, lore, mini-blog, lien live avec la borne).

## Contraintes borne — NON NÉGOCIABLES
Toute PR qui casse un de ces points est refusée. Détails : [docs/anatidae.md](docs/anatidae.md).
- [ ] Résolution **1920×1080**, WebGL, **Firefox ESR**, i5-7200U + **GPU intégré** → sobriété graphique.
- [ ] **Bouton blanc** (`Coin`) → retour menu en ≤ 1,5 s. **60 s sans input** → retour menu. `MenuManager` du toolkit : ne pas le retirer des scènes ; en build, `Core/ArcadeMenu` le désactive au lancement et applique les mêmes règles en lisant aussi les manettes du navigateur (ADR-029).
- [ ] **Dead zone** sur les joysticks (repos ≈ `-0.00392`) : passer par `ArcadeInput`, jamais `Input.GetAxis` directement. `ArcadeInput` lit aussi les manettes dans le navigateur (`ArcadePads`) : Unity 6.3 ne voit en Web que la manette à l'index 0 (ADR-029).
- [ ] Dossier de build = `index.html` + `thumbnail.png` (carré) + `info.json`. Nom du dossier = `HighscoreManager.GameName` = **`Kenta`**.
- [ ] Score + saisie de nom (3 caractères) en fin de partie via `Anatidae.HighscoreManager`.
- [ ] 1 ou 2 joueurs, **3 boutons max** (on en utilise deux : B1 = saut, B2 = frappe ; plus de glissade, ADR-030 ; le joystick ne sert qu'aux menus).
- [ ] Jeu compréhensible en 10 s, difficulté croissante, partie de quelques minutes max.
- [ ] **Flow d'écrans imposé** : Attract+HighScore → Explain → Config (facultatif) → Game → Game Over + scores → enregistrement si top 10 → Attract. Voir [docs/game-design.md](docs/game-design.md#écrans-flow-imposé-par-lenseignant).

## Invariants du système rythmique
Détails : [docs/game-design.md](docs/game-design.md), [docs/chart-format.md](docs/chart-format.md).
1. **L'horloge maître est l'audio** (`Conductor.SongTime`). Aucune logique de rythme ne doit se baser uniquement sur `Time.deltaTime`.
2. **Vitesse de course calée sur le rythme** : `x = BeatToSeconds(beat) * runSpeed` (par morceaux si la chart contient un événement `speed_change`, ex. intro calme à `0.5×` puis drop à `1.0×` au niveau 8 ; `LevelBuilder.BeatToX`). Le joueur ne ralentit jamais de lui-même.
3. Le niveau est **généré à partir d'une chart JSON**. On ne place rien à la main en dur dans les scènes de niveau.
4. Les sons d'action sont **quantifiés à la double-croche** la plus proche. La tolérance est celle d'un plateformeur, pas d'un jeu de rythme (la note d'une pièce : sur le temps de la pièce, ADR-038).
5. Tout ce qui réagit au tempo s'abonne à `Conductor.OnBeat(int beat)`. Pas de minuteries locales.
6. Checkpoint = `{beat, x}`. Respawn = seek audio sur `BeatToSeconds(beat)`, puis reprise.
7. Sur WebGL, l'AudioMixer ne gère que le volume : **aucun effet DSP**. Le remix 8-bit est un clip séparé.
8. **Pixel art agrandi d'un facteur entier** : interface en 320×180 ×6 ; monde vu en 320, 384, 480 (défaut) ou 640 px de large selon le plan de caméra (×6, ×5, ×4, ×3 ; ADR-018), bandes noires sinon. Monde à 40 px/unité, tout sur la grille de pixels, pas de rotation ni d'échelle fractionnaire. Défilement au sous-pixel par le décalage de l'image agrandie (`PixelScreen`, `CameraRig`). Si le rendu n'est pas en 1920×1080 (Game view de l'éditeur ; en build, le gabarit Web rend toujours en 1920×1080, ADR-031), tout le cadre est agrandi pour remplir l'écran, interface comprise, calculée sur le cadre (`PixelScreen.FitScale`, ADR-033) ; en 1920×1080, facteurs entiers exacts.

## Carte du repo
| Chemin | Contenu | Règles |
|---|---|---|
| `game/` | Projet Unity **6000.3.23f1** (base = anatidae-toolkit) | [game/CLAUDE.md](game/CLAUDE.md) |
| `web/` | Serveur Node (Express + ws) + site one-page + blog | [web/CLAUDE.md](web/CLAUDE.md) |
| `docs/` | Références : borne, game design, charts, API, décisions, **[roadmap](docs/roadmap.md)**, **DA « Kenta » : [da-kenta.md](docs/da-kenta.md)** (version texte du PDF), [mise en œuvre de la DA](docs/art-direction.md) | à lire avant de coder une feature ; la DA avant tout travail visuel, UI ou niveau |
| `dist/Kenta/` | Build prêt pour la borne (gitignoré) | généré, jamais édité à la main |
| `tools/anatidae-arcade/` | Clone local du serveur de la borne (gitignoré) | pour tester |

## Commandes clés
```bash
# Borne en local (une fois) : clone du serveur Anatidae
git clone https://github.com/XariusExcl/anatidae-arcade tools/anatidae-arcade && (cd tools/anatidae-arcade && npm install)
# Après chaque build Unity (sortie game/Build) : package → dist/Kenta + borne locale
tools/package-build.sh
# Après un changement de sprites : python3 tools/gen-kenta-assets.py puis, dans Unity, menu Kenta > Reconstruire thèmes, prefabs et scène
# Héros v2 (planches dans tools/heros-v2/raw/, ADR-045) : import → Gen/heroes/, puis menu Kenta > Installer les sprites des héros et des ennemis
python3 tools/heros-v2/import.py   # stabilise aussi les cycles (stabilize.py ; mesure seule : stabilize.py --report)
# Tremplin (drum_*) et cuirassé (stomper_*) « arcade » dessinés par code (ADR-050), puis menu Kenta > Installer les sprites…
python3 tools/gen-bumps.py
# Portail de gravité dessiné (émetteurs, tube d'énergie qui défile, ADR-051), puis menu Kenta > Installer les sprites…
python3 tools/gen-portal.py
# Notes des pièces et ennemis : l'accord qui sonne, par double-croche (librosa ; puis gen-level.py) — ADR-051
python3 tools/chroma-song.py <audio> tools/data/<niveau>_chroma.json --bpm 125 --offset 0.052 --beats 236
# Danse des ennemis du PDF à une image (versions écrasée et étirée, ADR-039)
python3 tools/gen-enemies.py
# Après un changement de décor : vignettes des niveaux (écran de sélection)
python3 tools/gen-kenta-assets.py --only thumbs
# Obstacles (planches Gemini dans tools/gemini-obstacles/raw/sheets/) : découpe, nettoyage, installation dans le jeu
(cd tools/gemini-obstacles && python3 cut_sheets.py && python3 clean.py --install)
# Gardiens (images Gemini dans tools/gemini-gardiens/raw/sheets/) : nettoyage et installation dans le jeu
python3 tools/gemini-gardiens/clean.py --install
# Niveau 9 (La Sourdine) : planches du monde décoloré, dessinées par code (11 planches, ou seulement celles nommées : a1 b1 d2…) ;
# --install les pose dans le jeu (biome « sourd », gardien Sourdine, vignette, djembé en négatif), puis menu Kenta > Reconstruire
python3 tools/gemini-niveau9/gen_sheets.py --install
# Chart d'un niveau (fiche + scènes dans tools/levels/, moteur dans tools/levelgen/, ADR-035) ; --liste pour les niveaux
python3 tools/gen-level.py n1_sylve
# Morceau d'un niveau : mesures gardées et recollées, en .ogg (la commande exacte est en tête de tools/levels/<niveau>.py)
python3 tools/cut-song.py source.mp3 game/Assets/_Project/Audio/Music/<niveau>.ogg --bpm 117 --offset 0.054 --bars 0-31,64-end
# Lancer la borne locale → http://localhost:3000 (ou preview "borne-locale" de .claude/launch.json)
cd tools/anatidae-arcade && node server.js
# Site + API en local → http://localhost:8080 (VPS plus tard, ADR-006)
cd web && npm run dev
```
Build Unity : File > Build Profiles > Web > Build, dans le dossier `game/Build` (gitignoré). Ensuite, `tools/package-build.sh` ajoute `game/BuildExtras/{info.json,thumbnail.png}`.

## Travail à 3
- Une branche par feature (`feat/conductor`, `feat/landing`, `fix/…`). PR courtes, merge dans `main` fréquent. Commits en français, à l'impératif.
- Une **scène unique `Main`** (ADR-007), avec **un seul propriétaire** à la fois (noté dans [docs/decisions.md](docs/decisions.md)). Chaque écran ou système est un **prefab** ou un ScriptableObject : c'est là qu'on travaille en parallèle, pour limiter les conflits YAML.
- Ne jamais modifier `game/Assets/Anatidae/**`, sauf `GameName` et le style visuel des UI Highscore. On l'étend depuis `Assets/_Project/`.
- Avant de coder : relire le doc concerné dans `docs/`. En cas de doute sur une règle de la borne, c'est [docs/anatidae.md](docs/anatidae.md) qui fait foi.

## Unity & MCP
- Si le **MCP Unity** est connecté : l'utiliser pour inspecter et modifier scènes, prefabs, composants et Build Settings, et pour lire la console.
- Sans MCP : **ne jamais éditer `.unity`, `.prefab`, `.asset` ou `.meta` à la main**. Écrire le C#, puis donner à l'humain les étapes éditeur, numérotées.
- Toujours créer les `.meta` via Unity (ne pas créer d'asset hors éditeur, sauf `.cs`, `.json` ou `.md`).

## Tenir ce fichier à jour (obligatoire)
Mettre à jour le CLAUDE.md concerné **dans le même commit** que le changement, dès qu'on a :
- une décision d'architecture ou de lib → ajouter aussi une entrée datée dans [docs/decisions.md](docs/decisions.md) ;
- une nouvelle convention, une commande ou un chemin → le CLAUDE.md du dossier ;
- un piège découvert (bug WebGL, borne, audio…) → la section concernée, en une ligne ;
- une feature finie → la cocher dans [docs/roadmap.md](docs/roadmap.md) ; une feature ou un bug repéré mais pas traité → l'y ajouter avec sa priorité. **Ne jamais laisser un « pas encore fait » seulement dans une réponse de chat.**
Garder ce fichier **court (< 150 lignes)** : le détail va dans `docs/`. Supprimer ce qui devient faux.
Préférences perso non partagées : `CLAUDE.local.md` (gitignoré).

## Prochaines étapes
Voir **[docs/roadmap.md](docs/roadmap.md)** (P0 d'abord). Encore à fournir par l'équipe : rôles des 3 membres ; VPS **plus tard** (tout en local, ADR-006).
