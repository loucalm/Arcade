"""Flou de mouvement de la course (retour du 29/11 : « intègre comme la découpe du katana un flou de mouvement pour
avoir l'impression de vitesse et de fluidité dans la course »). Deux effets ajoutés aux 8 images de course, derrière
le héros, sans toucher à son dessin :
  - traînée des jambes : les pixels que les jambes occupaient à l'image précédente (et plus maintenant), une rangée
    sur deux, en traits clairs comme la traînée du katana en plus léger : on voit le chemin du pied entre deux poses ;
  - traits de vitesse : 2 ou 3 lignes d'1 px derrière le héros (cheveux, buste, genoux), dont la longueur change d'une
    image à l'autre.
Tout en pixels entiers ; voile et traits en blanc translucide (crème comme la traînée du katana pour les traits)."""
import numpy as np
from PIL import Image

SMEAR = (255, 246, 200)          # crème de la traînée du katana (ARC_CREAM)
SMEAR_A, LINE_A = 110, 110        # opacités (sur 255)
LEG_FROM = 0.55                  # la traînée ne prend que le bas du corps (jambes), à partir de 55 % de la hauteur
# (hauteur relative, longueurs par image) ; le trait du haut passe dans les cheveux, au-dessus du visage (la bande
# 6-14 px sous le haut sert à mesurer le centre de la tête : stabilize.py, tests)
LINES = [(0.08, (7, 10, 5, 8)), (0.48, (11, 7, 9, 13)), (0.78, (5, 8, 10, 6))]


def _alpha(im):
    return np.asarray(im)[:, :, 3] > 0


def add_run_motion(frames, n=8):
    """Ajoute la traînée et les traits de vitesse à run_0..n-1 (sur place)."""
    ks = [f"run_{k}" for k in range(n) if f"run_{k}" in frames]
    if len(ks) < 3:
        return frames
    masks = [_alpha(frames[k]) for k in ks]
    out = []
    for i, k in enumerate(ks):
        cur, prev = masks[i], masks[i - 1]
        rows = np.where(cur.any(axis=1))[0]
        top, bot = int(rows[0]), int(rows[-1])
        leg_y = int(top + (bot - top) * LEG_FROM)
        a = np.array(frames[k].convert("RGBA"))
        under = np.zeros(a.shape, np.uint8)                           # dessiné sous le héros
        smear = prev & ~cur
        smear[:leg_y] = False
        smear[(np.arange(smear.shape[0]) + i) % 2 == 1] = False          # une rangée sur deux : des traits, pas une ombre
        under[smear] = (*SMEAR, SMEAR_A)
        for rel, lengths in LINES:
            y = int(round(top + (bot - top) * rel))
            xs = np.where(cur[y])[0]
            if len(xs) == 0:
                continue
            x1 = int(xs[0]) - 2                                       # 2 px d'écart derrière la silhouette
            length = lengths[i % len(lengths)]
            x0 = max(0, x1 - length)
            under[y, x0:x1] = (*SMEAR, LINE_A)
            under[y, x0:x0 + 2] = (*SMEAR, LINE_A // 2)              # bout qui s'efface
        base = Image.fromarray(under, "RGBA")
        base.alpha_composite(Image.fromarray(a, "RGBA"))
        out.append(base)
    for k, im in zip(ks, out):
        frames[k] = im
    return frames
