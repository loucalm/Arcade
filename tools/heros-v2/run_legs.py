#!/usr/bin/env python3
"""Course des héros v2 : jambes dessinées par code sur une vraie foulée (retour du 29/11 : « les sprites de course sont
toujours nuls »).

Les 8 images de course venaient de planches où chaque pose est un dessin à part : taille qui change, pas de phase en
l'air, jambes qui ne suivent pas une foulée. Ici, on garde le **haut du corps** (tête, veste, bras, katana) d'une
bonne image de course de chaque héros, et on redessine les **deux jambes** en pixel art sur les 8 phases du guide de
poses (`forge/guide_course.png`) : appui, flexion, passage, en l'air, puis la même chose avec l'autre jambe devant.
La jambe côté spectateur (« près ») est aux couleurs du pantalon ; celle de l'autre côté (« loin »), une teinte plus
sombre, passe derrière. Le corps descend sur la flexion et monte en l'air (2 px). Contour encre d'1 px, lumière en
haut à gauche, ni rotation ni dégradé : des segments épais tracés pixel par pixel (cinématique inverse à 2 os, genou
vers l'avant).

Usage : appelé par `import.py` (remplace `run_0..7`) ; seul : `python3 run_legs.py --preview sortie.png`.
"""
import math

import numpy as np
from PIL import Image

INK = (20, 16, 28)
GROUND = 70            # dernière rangée de la semelle (le contour est en 71, pivot aux pieds)

# Les 8 phases (guide de poses, ADR-045 « animations ») : décalage vertical du corps (px, + = plus bas) et cheville
# de chaque jambe par rapport à la hanche, en px : (x vers l'avant, hauteur au-dessus du sol). Phases 4 à 7 = 0 à 3,
# jambes échangées.
PHASES = [
    # bob, jambe qui mène (près en 0-3),            l'autre
    (0, ((11, 0), "flat"),  ((-11, 7), "toe")),    # appui : talon loin devant au sol, l'autre traîne, pied levé
    (2, ((2, 0), "flat"),   ((-8, 10), "toe")),    # flexion : sous le corps, genou plié ; l'autre se replie haut derrière
    (1, ((-9, 0), "toe"),   ((5, 7), "flat")),     # passage : pousse derrière ; le genou de l'autre passe devant
    (-2, ((-12, 6), "toe"), ((11, 4), "flat")),    # en l'air : les deux pieds levés, l'autre va chercher l'appui
]


def lerp(a, b, t):
    return a + (b - a) * t


def two_bone(hip, ankle, l1, l2):
    """Genou d'une jambe de cuisse l1 et tibia l2 entre la hanche et la cheville (genou vers l'avant, +x)."""
    hx, hy = hip
    ax, ay = ankle
    dx, dy = ax - hx, ay - hy
    d = max(1e-6, min(math.hypot(dx, dy), l1 + l2 - 1e-3))
    a = math.acos(max(-1.0, min(1.0, (l1 * l1 + d * d - l2 * l2) / (2 * l1 * d))))
    base = math.atan2(dy, dx)
    best = None
    for s in (1, -1):
        ang = base + s * a
        k = (hx + l1 * math.cos(ang), hy + l1 * math.sin(ang))
        if best is None or k[0] > best[0]:
            best = k
    # la cheville réellement atteinte (si la cible est trop loin, la jambe est tendue vers elle)
    ux, uy = dx / max(1e-6, math.hypot(dx, dy)), dy / max(1e-6, math.hypot(dx, dy))
    reach = (hx + ux * d, hy + uy * d)
    return best, reach


def seg_mask(h, w, p0, p1, r0, r1):
    """Masque d'un segment épais (rayon r0 au début, r1 à la fin), bouts arrondis."""
    ys, xs = np.mgrid[0:h, 0:w]
    x0, y0 = p0
    x1, y1 = p1
    vx, vy = x1 - x0, y1 - y0
    L2 = vx * vx + vy * vy or 1e-6
    t = np.clip(((xs + 0.5 - x0) * vx + (ys + 0.5 - y0) * vy) / L2, 0, 1)
    cx, cy = x0 + vx * t, y0 + vy * t
    r = r0 + (r1 - r0) * t
    return (xs + 0.5 - cx) ** 2 + (ys + 0.5 - cy) ** 2 <= r * r


def shoe_mask(h, w, ankle, kind):
    """Chaussure : à plat (au sol ou qui va se poser) ou pointe en bas (pied qui traîne derrière)."""
    m = np.zeros((h, w), bool)
    ax, ay = int(round(ankle[0])), int(round(ankle[1]))
    if kind == "flat":
        for y, (x0, x1) in zip(range(ay, ay + 3), ((-1, 3), (-2, 4), (-2, 4))):
            m[max(0, y):y + 1, max(0, ax + x0):ax + x1 + 1] = True
    else:
        for y, (x0, x1) in zip(range(ay, ay + 4), ((-1, 2), (-2, 2), (-2, 1), (-1, 1))):
            m[max(0, y):y + 1, max(0, ax + x0):ax + x1 + 1] = True
    m[GROUND + 1:] = False
    return m


def shade(arr, mask, base, hi, lo):
    """Remplit `mask` : clair sur le bord haut-gauche, sombre sur le bord bas-droit (lumière en haut à gauche)."""
    up = np.zeros_like(mask)
    up[1:] = mask[:-1]
    left = np.zeros_like(mask)
    left[:, 1:] = mask[:, :-1]
    down = np.zeros_like(mask)
    down[:-1] = mask[1:]
    right = np.zeros_like(mask)
    right[:, :-1] = mask[:, 1:]
    arr[mask] = (*base, 255)
    arr[mask & ~right] = (*lo, 255)
    arr[mask & ~down] = (*lo, 255)
    arr[mask & ~left & up] = (*hi, 255)


def outline(arr, mask):
    ring = np.zeros_like(mask)
    ring[1:] |= mask[:-1]
    ring[:-1] |= mask[1:]
    ring[:, 1:] |= mask[:, :-1]
    ring[:, :-1] |= mask[:, 1:]
    ring &= ~mask
    arr[ring & (arr[:, :, 3] == 0)] = (*INK, 255)


def darker(c, k=0.72):
    return tuple(int(v * k) for v in c)


def draw_leg(arr, hip, ankle_target, shoe_kind, cfg, far):
    h, w = arr.shape[:2]
    knee, ankle = two_bone(hip, ankle_target, cfg["thigh"], cfg["shin"])
    pants = cfg["pants"] if not far else tuple(darker(c) for c in cfg["pants"])
    shoe = cfg["shoe"] if not far else tuple(darker(c) for c in cfg["shoe"])
    leg = seg_mask(h, w, hip, knee, cfg["w_hip"], cfg["w_knee"]) | seg_mask(h, w, knee, ankle, cfg["w_knee"], cfg["w_ankle"])
    foot = shoe_mask(h, w, ankle, shoe_kind)
    leg &= ~foot
    both = leg | foot
    outline(arr, both)
    base, hi, lo = pants
    shade(arr, leg, base, hi, lo)
    sb, shi, slo = shoe
    shade(arr, foot, sb, shi, slo)
    # semelle claire sur la rangée du bas de la chaussure
    sole = foot & ~np.vstack([foot[1:], np.zeros((1, w), bool)])
    arr[sole] = (*cfg["sole"], 255) if not far else (*darker(cfg["sole"]), 255)
    return both


def upper_body(src, cfg):
    """Le haut du corps de l'image de base : tout au-dessus de la coupe, plus les zones gardées (fourreau…)."""
    a = np.array(src.convert("RGBA"))
    keep = np.zeros(a.shape[:2], bool)
    keep[:cfg["cut"]] = True
    for x0, y0, x1, y1 in cfg.get("keep", ()):
        keep[y0:y1, x0:x1] = True
    a[~keep] = 0
    return a


def run_frames(src, cfg):
    """Les 8 images de course d'un héros, à partir de son image de base `src` (96 × 72)."""
    body = upper_body(src, cfg)
    h, w = body.shape[:2]
    hx, hy = cfg["hip"]
    out = []
    for k in range(8):
        bob, lead, other = PHASES[k % 4]
        near, far = (lead, other) if k < 4 else (other, lead)
        arr = np.zeros_like(body)
        hip_y = hy + bob
        legs = []
        sc = (cfg["thigh"] + cfg["shin"]) / 18.5            # foulée à l'échelle de la jambe (Aiko est plus grande)
        reach = cfg["thigh"] + cfg["shin"] - 0.4
        for (ax, up), kind in (far, near):
            tx, ty = hx + round(ax * sc), GROUND - 2 - round(up * sc)     # cheville 3 px au-dessus de la semelle
            if up == 0:                                     # pied d'appui hors de portée : on le rapproche (il doit toucher le sol)
                while abs(tx - hx) > 0 and math.hypot(tx - hx, ty - hip_y) > reach:
                    tx += -1 if tx > hx else 1
            legs.append(((tx, ty), kind))
        # jambe du fond, puis haut du corps décalé, puis jambe de devant (la veste couvre le haut de la cuisse)
        draw_leg(arr, (hx - 1, hip_y), legs[0][0], legs[0][1], cfg, far=True)
        shifted = np.zeros_like(body)
        if bob >= 0:
            shifted[bob:] = body[:h - bob]
        else:
            shifted[:h + bob] = body[-bob:]
        m = shifted[:, :, 3] > 0
        arr[m] = shifted[m]
        near_arr = np.zeros_like(body)
        draw_leg(near_arr, (hx + 1, hip_y), legs[1][0], legs[1][1], cfg, far=False)
        nm = near_arr[:, :, 3] > 0
        # la jambe de devant passe devant le bas de la veste, pas devant le buste
        nm &= np.arange(h)[:, None] >= hip_y - cfg.get("near_over", 1)
        arr[nm] = near_arr[nm]
        out.append(Image.fromarray(arr, "RGBA"))
    return out


# Réglages par héros : image de base (haut du corps), coupe, hanche, longueurs, couleurs.
HEROES = {
    "kenta": dict(base="run_3", cut=53, keep=[(14, 53, 41, 59)], hip=(52, 54),
                  thigh=9.5, shin=9.0, w_hip=3.4, w_knee=2.6, w_ankle=2.1,
                  pants=((40, 39, 46), (66, 64, 74), (26, 25, 31)),
                  shoe=((34, 40, 66), (64, 76, 112), (22, 24, 40)), sole=(214, 214, 222)),
    # hakama : jambes larges qui s'évasent un peu vers le bas
    "aiko": dict(base="run_4", cut=47, keep=[(20, 47, 43, 53)], hip=(47, 48),
                 thigh=12.0, shin=11.0, w_hip=4.4, w_knee=3.9, w_ankle=3.8,
                 pants=((40, 39, 56), (66, 68, 84), (24, 24, 38)),
                 shoe=((44, 38, 58), (100, 90, 104), (26, 22, 32)), sole=(150, 140, 150)),
    "ryo": dict(base="run_4", cut=53, keep=[(20, 52, 46, 57)], hip=(52, 54),
                thigh=9.5, shin=9.0, w_hip=3.4, w_knee=2.7, w_ankle=2.3,
                pants=((32, 38, 40), (60, 70, 70), (20, 24, 28)),
                shoe=((40, 40, 52), (90, 92, 104), (22, 22, 30)), sole=(80, 80, 92)),
}


def preview(path, heroes_dir):
    import os
    rows = []
    for hid, cfg in HEROES.items():
        src = Image.open(os.path.join(heroes_dir, f"hero_{hid}_{cfg['base']}.png"))
        rows.append(run_frames(src, cfg))
    cell = 98
    o = Image.new("RGBA", (cell * 8, 74 * len(rows)), (60, 120, 90, 255))
    for r, frames in enumerate(rows):
        for k, im in enumerate(frames):
            o.paste(im, (k * cell, r * 74), im)
    o.resize((o.width * 3, o.height * 3), Image.NEAREST).save(path)


if __name__ == "__main__":
    import argparse
    import os
    ap = argparse.ArgumentParser()
    ap.add_argument("--preview", required=True)
    ap.add_argument("--heroes", default=os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "game",
                                                       "Assets", "_Project", "Art", "Kenta", "Gen", "heroes"))
    a = ap.parse_args()
    preview(a.preview, a.heroes)
