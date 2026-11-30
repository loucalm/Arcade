#!/usr/bin/env python3
"""Nœud du bandeau image par image (30/11) : d'où part la traînée du bandeau (FX/BandanaTrail).

Avant, la traînée partait d'un seul point mesuré sur l'image d'attente (`anchors.json`) : pendant la course, le saut,
le salto, la frappe ou la liane, la tête n'est plus là, et la traînée flottait à côté du héros.
- Images debout : on cherche l'arrière de la tête de l'attente (motif autour du nœud, sans rotation) autour de sa place
  dans l'attente (±10 px en largeur, ±24 px en hauteur : le coup en l'air est dessiné plus bas). Une recherche dans toute l'image, avec rotations, se trompait
  (jambes, corps sombres d'Aiko).
- Images du salto, où la tête tourne : le nœud de l'attente tourné autour du centre de la silhouette (`SPIN`).
Sortie : `game/Assets/_Project/Resources/hero_knots.json` (nom du sprite → x, y en unités depuis le pivot du sprite).
- Tête pas retrouvée (pose dessinée plus petite) : nœud estimé sur le cadre de la silhouette (`estimated`).
Lancé par `import.py` à la fin ;
seul : `python3 tools/heros-v2/knots.py [--preview planche.png]`.
"""
import argparse
import glob
import json
import os

import numpy as np
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
GEN = os.path.join(ROOT, "game", "Assets", "_Project", "Art", "Kenta", "Gen", "heroes")
OUT = os.path.join(ROOT, "game", "Assets", "_Project", "Resources", "hero_knots.json")
ANCHORS = os.path.join(HERE, "anchors.json")
PPU = 40
CW, CH = 96, 72              # toile commune des héros (la frappe : 160 de large, héros centré ; la liane : 96 de haut)
VINE_PIVOT_PX = 24          # = KentaSpritePostprocessor.HeroVinePivotPx (liane : pivot à 24 px du bas)
HEROES = ("kenta", "aiko", "ryo")
# familles où la traînée ne se voit pas (portraits) ou s'efface (touché, mort)
SKIP = ("portrait", "hurt", "death", "dead")
MAX_SCORE = 0.45            # au-delà, la tête n'est pas retrouvée (0 = identique, 1 = rien en commun)
HEAD_PART = 0.45            # le nœud trouvé doit être dans le haut de la silhouette (sinon : le corps, pas la tête)
# boîte du motif autour du nœud (px) : l'arrière de la tête et le bandeau, un peu du visage
BOX_L, BOX_R, BOX_T, BOX_B = 3, 15, 11, 7

# Salto : la tête tourne autour du corps. Angle (degrés, sens des aiguilles d'une montre à l'écran) de chaque image ;
# le nœud = centre de la silhouette + (nœud de l'attente − centre de l'attente) tourné et raccourci (corps groupé).
SPIN = {"jump_3": 135, "jump_4": 180, "jump_5": 225}
SPIN_HERO = {("aiko", "jump_3"): 30}      # Aiko : encore groupée, à peine penchée
SPIN_SHRINK = 0.6


def load(path):
    return np.asarray(Image.open(path).convert("RGBA")).astype(np.float32) / 255.0


def pivot_of(name, w, h):
    """Pivot du sprite en pixels (x depuis la gauche, y depuis le haut)."""
    if "_vine" in name:
        return w / 2.0, h - VINE_PIVOT_PX
    return w / 2.0, float(h)


def template(idle, kx, ky):
    h, w = idle.shape[:2]
    x0, x1 = max(0, kx - BOX_L), min(w, kx + BOX_R)
    y0, y1 = max(0, ky - BOX_T), min(h, ky + BOX_B)
    return idle[y0:y1, x0:x1], (kx - x0 + 0.5, ky - y0 + 0.5)


def local_match(frame, tpl, knot, kx, ky, rx=10, ry=24):
    """Le motif cherché autour de (kx, ky) : rend (score, x, y du nœud en px)."""
    th, tw = tpl.shape[:2]
    ta = tpl[:, :, 3] >= 0.5
    n = max(1, int(ta.sum()))
    fa = frame[:, :, 3] >= 0.5
    h, w = frame.shape[:2]
    best = (9.0, None, None)
    x0 = kx + 0.5 - knot[0]        # coin du motif quand le nœud est à sa place d'attente
    y0 = ky + 0.5 - knot[1]
    for dy in range(-ry, ry + 1):
        for dx in range(-rx, rx + 1):
            X, Y = int(round(x0 + dx)), int(round(y0 + dy))
            if X < 0 or Y < 0 or X + tw > w or Y + th > h:
                continue
            win = frame[Y:Y + th, X:X + tw]
            wa = fa[Y:Y + th, X:X + tw]
            diff = ((win[:, :, :3] - tpl[:, :, :3]) ** 2).mean(axis=2)
            cost = np.where(wa, np.minimum(diff * 4.0, 1.0), 1.0)
            score = float((cost * ta).sum() / n) + 0.004 * (abs(dx) + abs(dy)) ** 0.5   # préfère les petits déplacements
            if score < best[0]:
                best = (score, X + knot[0], Y + knot[1])
    return best


def bbox(frame):
    """Cadre de la silhouette, sans la traînée crème des coups (claire, jaunâtre) ni la lame (grise, fine)."""
    a = frame[:, :, 3] >= 0.5
    r, g, b = frame[:, :, 0], frame[:, :, 1], frame[:, :, 2]
    cream = (r > 0.85) & (g > 0.8) & (r - b > 0.12)
    body = a & ~cream
    if body.sum() > 50:
        a = body
    ys, xs = np.nonzero(a)
    return xs.min(), ys.min(), xs.max() + 1, ys.max() + 1


def estimated(frame, idle_box, kx, ky):
    """Tête pas retrouvée (pose dessinée plus petite, coup en l'air) : le nœud de l'attente, ramené à la taille et à
    la place de la silhouette (même hauteur relative, même écart au bord arrière)."""
    ix0, iy0, ix1, iy1 = idle_box
    fx0, fy0, fx1, fy1 = bbox(frame)
    k = (fy1 - fy0) / float(iy1 - iy0)
    return fx0 + (kx + 0.5 - ix0) * k, fy0 + (ky + 0.5 - iy0) * k


def spun(frame, idle_box, kx, ky, angle):
    """Nœud d'une image du salto : celui de l'attente, tourné de `angle` autour du centre de la silhouette."""
    x0, y0, x1, y1 = idle_box
    dx, dy = (kx + 0.5 - (x0 + x1) / 2) * SPIN_SHRINK, (ky + 0.5 - (y0 + y1) / 2) * SPIN_SHRINK
    a = np.deg2rad(angle)
    rx, ry = dx * np.cos(a) - dy * np.sin(a), dx * np.sin(a) + dy * np.cos(a)
    fx0, fy0, fx1, fy1 = bbox(frame)
    return (fx0 + fx1) / 2 + rx, (fy0 + fy1) / 2 + ry


def find_knots(gen, anchors_path):
    """Nœud de chaque image : {nom: (x, y, score, source)} en px de l'image (source : auto, salto ou estimé)."""
    with open(anchors_path, encoding="utf-8") as f:
        anchors = {it["id"]: (it["x"], it["y"]) for it in json.load(f)["items"]}
    found = {}
    for hid in HEROES:
        idle = load(os.path.join(gen, f"hero_{hid}_idle_0.png"))
        ax, ay = anchors[hid]
        kx, ky = int(round(CW / 2 + ax * PPU - 1)), int(round(CH - ay * PPU - 0.5))
        tpl, knot = template(idle, kx, ky)
        idle_box = bbox(idle)
        for path in sorted(glob.glob(os.path.join(gen, f"hero_{hid}_*.png"))):
            name = os.path.splitext(os.path.basename(path))[0]
            if any(s in name for s in SKIP):
                continue
            frame = load(path)
            h, w = frame.shape[:2]
            family = name[len(f"hero_{hid}_"):]
            if family in SPIN:
                x, y = spun(frame, idle_box, kx, ky, SPIN_HERO.get((hid, family), SPIN[family]))
                found[name] = (x, y, 0.0, "salto")
                continue
            s, x, y = local_match(frame, tpl, knot, kx + (w - CW) // 2, ky)
            ok = x is not None and s <= MAX_SCORE
            if ok:
                _, by0, _, by1 = bbox(frame)
                ok = y <= by0 + HEAD_PART * (by1 - by0)
            if ok:
                found[name] = (x, y, s, "auto")
            else:
                x, y = estimated(frame, idle_box, kx, ky)   # repères de l'attente : le cadre de l'image suffit
                found[name] = (x, y, s, "estimé")
    return found


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--gen", default=GEN)
    ap.add_argument("--out", default=OUT)
    ap.add_argument("--anchors", default=ANCHORS)
    ap.add_argument("--preview", default=None, help="planche de contrôle (trouvé en vert, salto en bleu, estimé en orange)")
    ap.add_argument("--only", default=None, help="planche : seulement les images dont le nom contient ce texte")
    args = ap.parse_args()

    found = find_knots(args.gen, args.anchors)
    out = []
    for name, (x, y, s, src) in sorted(found.items()):
        im_w, im_h = Image.open(os.path.join(args.gen, name + ".png")).size
        px, py = pivot_of(name, im_w, im_h)
        out.append({"sprite": name, "x": round((x - px) / PPU, 3), "y": round((py - y) / PPU, 3)})
    os.makedirs(os.path.dirname(args.out), exist_ok=True)
    with open(args.out, "w", encoding="utf-8") as f:
        json.dump({"knots": out}, f, indent=1)
        f.write("\n")
    for hid in HEROES:
        srcs = [v[3] for k, v in found.items() if k.startswith(f"hero_{hid}_")]
        print(f"{hid} : {srcs.count('auto')} trouvés, {srcs.count('salto')} salto, {srcs.count('estimé')} estimés")
    print(f"ok : {len(out)} nœuds dans {args.out}")

    if args.preview:
        cell, cols = 4, 8
        tiles = []
        for name, (x, y, s, src) in sorted(found.items()):
            if args.only and args.only not in name:
                continue
            im = Image.open(os.path.join(args.gen, name + ".png")).convert("RGBA")
            off = (im.width - CW) // 2
            im = im.crop((off, 0, off + CW, im.height))
            bg = Image.new("RGBA", im.size, (225, 235, 240, 255))
            bg.alpha_composite(im)
            bg = bg.resize((im.width * cell, im.height * cell), Image.NEAREST)
            d = ImageDraw.Draw(bg)
            for gx in range(0, im.width, 8):                       # quadrillage tous les 8 px, pour pointer à la main
                d.line((gx * cell, 0, gx * cell, bg.height), fill=(180, 190, 200, 255))
            for gy in range(0, im.height, 8):
                d.line((0, gy * cell, bg.width, gy * cell), fill=(180, 190, 200, 255))
            if x is not None:
                c = {"auto": (0, 170, 0, 255), "salto": (0, 90, 230, 255), "estimé": (240, 120, 0, 255)}[src]
                X, Y = (x - off) * cell, y * cell
                d.ellipse((X - 6, Y - 6, X + 6, Y + 6), outline=c, width=3)
            d.text((3, 3), f"{name[5:]} {s:.2f}", fill=(0, 0, 0, 255))
            tiles.append(bg)
        tw, th = CW * cell, max(t.height for t in tiles)
        nrows = (len(tiles) + cols - 1) // cols
        sheet = Image.new("RGBA", (tw * cols, th * nrows), (255, 255, 255, 255))
        for i, t in enumerate(tiles):
            sheet.alpha_composite(t, ((i % cols) * tw, (i // cols) * th))
        sheet.save(args.preview)
        print("planche :", args.preview)


if __name__ == "__main__":
    main()
