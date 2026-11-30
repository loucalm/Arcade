# Héros : en finir avec les animations, et une course qui donne la vitesse (plan du 30/11)

But : des animations **propres et fluides, avec du juice**, pour Kenta, Aiko et Ryo, et une **traînée de course qui
accentue la vitesse**. Ce plan part de l'état de la branche `feat/sons-lasers-course` du 30/11, avec les 27 planches
« même base » (`tools/heros-v2/forge/BASE.md`) déjà importées mais pas encore commitées.

## 1. Constat (mesuré sur les images installées, 30/11)

La base est maintenant homogène : même dessin et même taille d'une animation à l'autre. Ce qui reste :

| Animation | État | Défaut |
|---|---|---|
| Attente, salto, frappe (avec la traînée du code), coup en l'air, chute, liane, tambour, victoire, touché, mort | bonne | — |
| **Course** (3 héros) | **à refaire** | Les pieds ne décollent que de 0 à 2 px, sur 2 images sur 8 : pas de vraie phase en l'air, ça se lit comme un trot. Les jambes se ressemblent d'une image à l'autre. Des **traits de vitesse sont dessinés dans le sprite** : ils bougent avec le héros au lieu de rester derrière lui, et doublent l'effet du code. |
| **Mur** (3 héros) | **contenu faux** | Ce sont des poses d'escalade, poing levé, alors que le jeu joue `wallCycle` quand le héros **court sur une pente raide** (`IsClimbing`, plus de 0,7 de pente). La faute vient du prompt W de `BASE.md`, qui demandait un mur vertical et un corps à l'horizontale. |
| Atterrissage | 2 images | Juste. Une 3e image d'impact (écrasé) donnerait du poids. |
| Montée, descente | correctes | L'inclinaison est faible, mais elle reste lisible. |

Côté code :
- **Cadence de course** : la foulée animée est fixe (`HeroAnimator.strideUnits` = 2,4 u par cycle de 8 images). À
  6,4 u/s (niveau 1), le cycle tourne à 21 images par seconde : c'est bien. À 15 u/s (niveau 9), il tourne à
  **50 images par seconde** : les jambes tremblent au lieu de courir.
- **Aucun effet de vitesse en course normale** : la traînée du bandeau (`FX/BandanaTrail`) n'apparaît qu'à partir de
  ×4 de combo. En dessous, il n'y a rien, à part les traits peints dans le sprite.

## 2. Ce qu'il faut obtenir (critères de fin)

- Course : une phase en l'air nette, avec les deux pieds à au moins 3 px du sol sur 2 images par cycle. La tête stable à
  ±3 px à l'horizontale. Aucun trait de vitesse dans le sprite.
- Mur : un sprint en pente raide, corps penché de 30 à 45° vers l'avant, pieds sur une ligne de sol inclinée.
- Toutes les familles debout : hauteur du corps à ±3 px de l'attente (vérifié par `tools/tests/test_heroes_v2.py`).
- Cadence de course : au plus 24 images par seconde à toutes les vitesses. Les pieds ne glissent pas à 120 BPM.
- Effet de vitesse visible **dès ×1**, plus fort avec la vitesse du niveau et avec le combo. Jamais devant le héros,
  jamais de flash, moins de 300 particules (borne : GPU intégré), et tout sur la grille de pixels (ni rotation, ni
  échelle fractionnaire).
- Vérifié en jeu, en autoplay et son coupé, au niveau 1 (120 BPM) et au niveau 9 (280 BPM), sur captures.

## 3. L'effet de vitesse (code, Claude)

Tout se fait sans nouvelle image. Je propose quatre couches, dosées selon la vitesse du niveau (u/s) et le multiplicateur :
1. **Bandeau toujours là** : la traînée existe dès ×1, courte (8 à 12 px), puis s'allonge avec le combo jusqu'à la
   longueur actuelle. Ruban plus épais au cœur (3 px), bout plus clair, ondulation calée sur la foulée.
2. **Images rémanentes** : 2 à 3 copies du sprite courant, en retard de quelques pixels, teintées de la couleur du
   héros, alpha de 0,45 à 0,15. Toujours actives à haute vitesse (à partir du niveau 6), et à partir de ×4 ailleurs.
3. **Lignes de vitesse** : des traits horizontaux de 1 px, dans le calque des acteurs, qui naissent derrière le héros
   et restent sur place pendant qu'il avance. Leur densité suit la vitesse.
4. **Poussière d'appui** : un petit nuage de 3 à 4 px à chaque pose de pied (images 1 et 5 de la course), à la couleur
   du biome. Plus gros à l'atterrissage.

Plus deux réglages :
- **Cadence de course plafonnée** : la foulée s'allonge avec la vitesse, `stride = max(2,4 ; vitesse / 3)`, pour
  rester sous 3 cycles par seconde.
- **Traits peints retirés** : en attendant les nouvelles planches, `import.py` efface les stries claires détachées
  derrière le corps des images de course.

## 4. Les images à refaire (Gemini, puis import par Antigravity)

Antigravity n'a plus de quota d'images jusqu'au 4/12 : c'est toi qui les génères dans Gemini, une conversation par
héros, en joignant la référence de style et la planche de course actuelle comme référence de taille.
- **R3, course** (3 planches) : on repart du prompt `R2` de `tools/heros-v2/PROMPT.md`, avec deux exigences ajoutées :
  **aucun trait de vitesse ni effet**, et la phase en l'air bien marquée (pieds à 1/8 de la hauteur du héros).
- **W2, sprint en pente raide** (3 planches) : prompt W de `BASE.md` corrigé. Corps penché de 35°, pieds sur un sol
  invisible incliné de 35°, foulées courtes et puissantes. Ni mur, ni escalade, ni bras levé.
- En option, **I2, atterrissage en 3 images** : contact, écrasé, relevé.

Ensuite, **Antigravity** :
- importe les planches avec `apply_base_sheets` étendu à R3 et W2, en gardant l'échelle de la pose de référence ;
- écrit les tests des critères de fin dans `test_heroes_v2.py`.

Claude relit le tout, lance les tests et vérifie en jeu.

## 5. Ordre

1. **Commiter ton état actuel** (planches « même base », images, `import.py`) sur ta branche et la fusionner : on part
   d'une base propre et partagée.
2. **Claude** : l'effet de vitesse et la cadence de course (section 3), sans attendre les images. PR à part.
3. **Toi** : générer R3 et W2 (et I2) dans Gemini, avec les prompts que Claude met à jour.
4. **Antigravity** : import et tests ; **Claude** : revue, vérification en jeu aux niveaux 1 et 9, puis PR.

## 6. Avancement

**Étape 2 faite (30/11, Claude, branche `feat/effet-vitesse-course`, ADR-052)** : `FX/SpeedFx` (images rémanentes, lignes de vitesse, poussière),
shader `Resources/SpriteSilhouette`, bandeau dès ×1 et sans pointillés à grande vitesse (`BandanaTrail.TrailLength`,
`SegmentSpacing`), cadence de course plafonnée (`HeroAnimator.CadenceScale`, `maxRunCycles` = 3, événement `FootDown`).
Tests `SpeedFxTests` (269/269 EditMode). Vu en jeu, son coupé, à l'accueil (niveau 1, ×2) et au niveau 9 (15 u/s, ×3 à ×8).
Reste à faire :
- à juger à 60 i/s dans un build Web (les captures de l'éditeur hors focus sautent des images) ;
- `import.py` : effacer les traits peints dans les images de course (après le commit des planches « même base »).

**Retours du 30/11 au soir (ADR-053)** : traînée du bandeau refaite (nœud de chaque image mesuré par
`tools/heros-v2/knots.py`, ruban dessiné au pixel), saut de Ryo sans le « X » (`fix_ryo_jump_x`), images rémanentes
seulement dès ×6. Reste la suite ci-dessus (traits peints de la course, planches R3, W2, I2).
