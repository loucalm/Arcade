# Héros : toutes les animations sur la même base que la course

Retours du 29/11 (ADR-051) : « la base des sprites n'est pas la même d'une animation à l'autre », « des frames
manquantes ou bug, j'aimerais en terminer ». Chaque famille vient d'une planche dessinée à part (taille, cheveux,
bandeau, proportions qui changent ; montée, descente et mur ne sont que des poses debout répétées). La course a été
refaite depuis la référence de style du héros (`raw/gemini/<héros>_run.png`) ; ces 9 planches refont tout le reste
depuis la **même référence**, 27 en tout pour les trois héros.

Antigravity génère des images mais son quota est minuscule (4 images, puis 5 jours d'attente, 29/11) : à faire dans
Gemini (appli ou web), ou par l'outil `generate_image` du MCP Unity avec une clé fal.ai ou OpenRouter.

## Mode d'emploi
1. Une conversation Gemini par héros (Kenta, puis Aiko, puis Ryo).
2. Joindre `tools/heros-v2/refs/style_<héros>_v2_x4.png`, plus la référence de mouvement indiquée dans le tableau.
3. Coller le **prompt commun** puis le bloc de la planche (remplacer `<HERO>` par Kenta, Aiko ou Ryo, et `<hero>` par
   kenta, aiko ou ryo). Une planche par message.
4. Vérifier à l'œil : 5 colonnes × 2 rangées, le même héros à la même taille partout, rien qui se touche, fond gris uni.
   Sinon, demander de refaire toute la planche (« same size in every cell, redo the whole sheet »).
5. Enregistrer dans `tools/heros-v2/raw/gemini/<héros>_base_<lettre>.png` (ex. `kenta_base_M.png`).
6. `python3 tools/heros-v2/import.py`, puis dans Unity : menu **Kenta > Installer les sprites des héros et des ennemis**.
   L'import (`apply_base_sheets`) cale l'échelle de chaque planche sur la pose debout de référence (case jetée ensuite)
   ou, pour I, sur la première attente, à la taille actuelle du héros en jeu ; il retire les lignes de sol que le
   générateur ajoute parfois. Une planche qui ne sort pas avec le bon nombre de cases est ignorée (message dans la console).

| Planche | Cases | Familles |
|---|---|---|
| I | 9 | attente ×6, accroupi, atterrissage ×2 |
| J | 9 | salto ×8, + pose de référence ; joindre aussi `refs/modele_saut_salto_x4.png` |
| H | 10 | frappe ×6 (sans traînée : le jeu la dessine), chute ×3, + pose de référence |
| M | 9 | montée ×8, + pose de référence ; joindre aussi `refs/modele_pentes_x4.png` |
| D | 9 | descente ×8, + pose de référence ; joindre aussi `refs/modele_pentes_x4.png` |
| W | 7 | mur ×6, + pose de référence |
| V | 9 | liane ×4, tambour ×4, + pose de référence ; joindre aussi `refs/modele_liane_chute_x4.png` |
| T | 10 | victoire ×6, touché ×3, + pose de référence |
| A | 7 | coup en l'air ×6 (sans traînée), + pose de référence |

## Prompt commun

```text
You are drawing new animation frames for an existing pixel-art hero, <HERO>, of "Kenta", a 2D side-scrolling rhythm runner. The hero faces RIGHT in every cell.

THE HERO MUST BE EXACTLY THE SAME CHARACTER as the attached image style_<hero>_v2 (the hero as it already is in the game): same face, hair, headband, clothes, colours, katana and proportions, same crisp 16-bit pixel-art style, 1-pixel dark outline (#14101C), light from the top-left, 3 to 4 tones per material, no blur, no anti-aliasing, no gradient. This sheet must match the hero's run-cycle sheet drawn from the same image: same scale, same head size, same proportions.

SHEET LAYOUT (a script cuts it automatically):
- One 16:9 image, flat neutral grey background (#808080) everywhere. No text, labels, numbers, grid lines, ground line, shadow, effects, motion trails or scenery.
- 5 columns x 2 rows of equal cells, one frame per cell, read left to right, then the second row. Each frame centred in its cell with empty grey space all around; nothing touches a cell border or another frame. Leave unused cells completely empty (grey).
- Draw big: the standing hero is about 220 px tall in the image.

CONSISTENCY, the most important rule: draw the first frame first, then derive every other frame from it. Same character, same scale, same head size in every cell; never bigger or smaller. Grounded frames: soles of the feet on the same invisible baseline in every cell of a row.
```

## Planche I : attente, accroupi, atterrissage

```text
Frames for this sheet (9 cells used, the 10th cell stays empty):
1-6: IDLE loop, standing relaxed in a light fighting stance, facing right, katana at the hip exactly as in the style image. A subtle breathing loop: frames 1-6 differ only by tiny moves (chest rises 1-2 pixels on frames 2-3, falls on 5-6; headband tails and hair sway slightly). Frame 1 is exactly the pose of the style image.
7: CROUCH: knees bent low, ready to spring, same scale.
8-9: LANDING after a jump: 8 = touching down, knees deeply bent, arms out for balance; 9 = rising back toward the idle stance.
```

## Planche J : salto

```text
Frames for this sheet (9 cells used, the 10th cell stays empty). The hero jumps and does a forward somersault (front flip), like the attached modele_saut_salto (copy its movement, not its drawing):
1 takeoff: crouched, feet on the baseline, arms back;
2 launch: body stretched upward, arms up, feet leaving the ground;
3 tuck: knees pulled to the chest, still upright;
4 rotated 90 degrees forward: tucked ball, head to the right;
5 rotated 180 degrees: tucked ball upside down, head at the bottom;
6 rotated 270 degrees: head to the left;
7 untuck: upright again, legs extending down;
8 landing prep: legs slightly forward, arms out for balance.
Frames 3-7: the tucked hero keeps the same size and turns around the centre of the body. The katana stays attached to the body and turns with it.
9 (SCALE REFERENCE): the hero standing still, exactly the pose and size of the style image, feet on the baseline.
```

## Planche H : frappe et chute

```text
Frames for this sheet (all 10 cells used):
1-6: GROUND KATANA SLASH, one-shot, the hero stays in place, feet on the baseline:
1 ready stance, hand on the hilt; 2 draw: the katana comes out of the sheath; 3 wind-up: blade raised behind, weight back; 4 the slash: blade swept forward and down, arm fully extended to the right; 5 follow-through: blade low in front, body leaning forward; 6 recovery: back toward the ready stance, katana held in front.
Draw only the blade itself: NO motion trail, NO arc, NO effect (the game draws the slash arc).
7-9: FALLING off a ledge (not jumping): 7 = just starting to fall, arms going up; 8 and 9 = falling, legs dangling, arms raised, hair and headband tails blown upward (8 and 9 differ only by the arms and tails).
10 (SCALE REFERENCE): the hero standing still, exactly the pose and size of the style image, feet on the baseline.
```

## Planche M : montée

```text
Frames for this sheet (9 cells used, the 10th cell stays empty):
1-8: RUNNING UP A STEEP SLOPE, a loop, same 8 leg phases as a run cycle (contact, down, passing, flight, then the other leg in front): the torso leans further forward (about 25 degrees), steps are shorter, knees lift higher, arms pump harder. Keep the ground line flat in the drawing: only the posture changes.
9 (SCALE REFERENCE): the hero standing still, exactly the pose and size of the style image, feet on the baseline.
```

## Planche D : descente

```text
Frames for this sheet (9 cells used, the 10th cell stays empty):
1-8: RUNNING DOWN A STEEP SLOPE, a loop, same 8 leg phases as a run cycle (contact, down, passing, flight, then the other leg in front): the torso leans slightly back (about 10 degrees), arms a little out for balance, longer bouncing steps, the front heel reaching further forward. Keep the ground line flat in the drawing: only the posture changes.
9 (SCALE REFERENCE): the hero standing still, exactly the pose and size of the style image, feet on the baseline.
```

## Planche W : course sur le mur

```text
Frames for this sheet (7 cells used: the whole first row, then the first 2 cells of the second row; the rest stays empty):
1-6: RUNNING UP A VERTICAL WALL, a loop: the hero runs straight up a wall that is on the RIGHT side of the cell (the wall itself is NOT drawn), body almost horizontal and facing the wall, feet pushing against the (invisible) wall surface, alternating legs like a run cycle, hair and headband tails hanging down, arms pumping. Same scale as the hero standing.
7 (SCALE REFERENCE): the hero standing still, exactly the pose and size of the style image, feet on the baseline.
```

## Planche V : liane et tambour

```text
Frames for this sheet (9 cells used, the 10th cell stays empty):
1-4: HANGING FROM A VINE with ONE hand raised straight up holding the vine (the vine itself is NOT drawn), body hanging below the fist, swinging: 1 = legs back, 2 = legs under the body, 3 = legs forward, 4 = legs under the body again. The raised fist is always at the very top of the figure.
5-8: LAUNCHED BY A SPRING PAD (one-shot): 5 = crouched low, ready to spring; 6 = shooting upward, body stretched, arms up; 7 = star pose in the air (arms and legs spread); 8 = tucked spin, knees to the chest.
9 (SCALE REFERENCE): the hero standing still, exactly the pose and size of the style image, feet on the baseline.
```

## Planche T : victoire et touché

```text
Frames for this sheet (all 10 cells used):
1-6: VICTORY (one-shot, feet on the baseline): 1 = spinning the katana once; 2 = katana raised high above the head; 3 = sliding the katana back into its sheath; 4 = standing proud, fist on the hip; 5 = thumbs up or small cheer; 6 = relaxed confident stance.
7-9: HURT (one-shot): 7 = hit from the front, recoiling backward, eyes shut; 8 = staggering back, arms flung out; 9 = off balance, about to fall.
10 (SCALE REFERENCE): the hero standing still, exactly the pose and size of the style image, feet on the baseline.
```

## Planche A : coup en l'air

```text
Frames for this sheet (7 cells used: the whole first row, then the first 2 cells of the second row; the rest stays empty):
1-6: KATANA SLASH IN MID-AIR (one-shot, the hero is airborne, legs tucked, NO ground): 1 = in the air, hand on the hilt; 2 = blade drawn and raised; 3 = the slash: blade swept forward to the right, arm fully extended; 4 = follow-through, blade low in front; 5 = recovery, blade returning; 6 = blade held ready, legs extending for landing.
Draw only the blade itself: NO motion trail, NO arc, NO effect (the game draws the slash arc).
7 (SCALE REFERENCE): the hero standing still, exactly the pose and size of the style image, feet on the baseline.
```
