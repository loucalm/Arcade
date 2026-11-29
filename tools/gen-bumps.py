#!/usr/bin/env python3
"""Tremplins « arcade » (bloc 3 du plan du 29/11, ADR-050) : le tambour-tremplin et le cuirassé, dessinés en pixel art.

Retour de Lucas : les « bump » (tambours) et les « bump ennemis » (cuirassés) étaient moches et ne disaient pas « on
rebondit ici ». On quitte l'instrument (tambour blanc) pour le langage des jeux d'arcade :
  - drum_0..2 (44 × 48, pivot 1/48 du bas) : un ressort d'arcade, plateau rouge à flèches jaunes ▲, gros ressort
    d'acier, boîtier à bandes jaune et noir enfoncé dans le sol (le jeu pose l'image 0,6 u sous le sol : au repos, le
    plateau dépasse de 16 px). Images : repos, écrasé, détendu (jouées au rebond : écrasé → détendu → repos).
  - stomper_0..1, stomper_stomped_0..1, stomper_recover (40 × 36, pivot en bas) : un ennemi casqué, boule violette à
    l'air renfrogné, avec un plateau-ressort jaune vif sur la tête : on lui saute dessus. Il ne ressemble à aucun
    ennemi qu'on frappe. Images : repos (il respire sur le temps), écrasé ×2, se relève.
Contour encre d'1 px, palette courte, ni rotation ni dégradé. Usage : python3 tools/gen-bumps.py
Ensuite, dans Unity : menu Kenta > Installer les sprites des héros et des ennemis.
"""
import os

from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "game", "Assets", "_Project", "Art", "Kenta", "Gen", "world")

INK = (24, 18, 36, 255)
# plateau rouge
RED, RED_HI, RED_LO = (230, 57, 70, 255), (255, 138, 128, 255), (164, 22, 26, 255)
YEL, YEL_HI, YEL_LO = (255, 210, 63, 255), (255, 241, 168, 255), (214, 150, 20, 255)
# acier du ressort
STEEL, STEEL_HI, STEEL_LO = (180, 190, 202, 255), (236, 242, 248, 255), (98, 110, 126, 255)
# boîtier
BOX, BOX_HI, BOX_LO = (52, 58, 72, 255), (86, 94, 112, 255), (30, 34, 44, 255)
# cuirassé
PURP, PURP_HI, PURP_LO = (112, 72, 168, 255), (156, 118, 212, 255), (70, 42, 112, 255)
EYE_W, EYE_R = (255, 250, 240, 255), (226, 38, 58, 255)
FOOT = (40, 30, 52, 255)


class Canvas:
    def __init__(self, w, h):
        self.im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        self.px = self.im.load()
        self.w, self.h = w, h

    def put(self, x, y, c):
        if 0 <= x < self.w and 0 <= y < self.h:
            self.px[x, y] = c

    def rect(self, x0, y0, x1, y1, c):
        """Rectangle plein, bornes incluses."""
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                self.put(x, y, c)

    def outline(self):
        """Contour encre d'1 px autour de tout ce qui est dessiné (les 4 voisins)."""
        solid = [[self.px[x, y][3] > 0 for y in range(self.h)] for x in range(self.w)]
        for x in range(self.w):
            for y in range(self.h):
                if solid[x][y]:
                    continue
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    nx, ny = x + dx, y + dy
                    if 0 <= nx < self.w and 0 <= ny < self.h and solid[nx][ny]:
                        self.px[x, y] = INK
                        break


def chevron(c, cx, top, color, shade):
    """Flèche ▲ pleine de 7 px de large, 4 de haut, pointe en (cx, top)."""
    for k in range(4):
        for x in range(cx - k, cx + k + 1):
            c.put(x, top + k, color if k < 3 else shade)


# ---------------------------------------------------------------- tremplin (tambour-tremplin du jeu)
DW, DH = 44, 48                 # pivot 1/48 du bas (KentaSpritePostprocessor, `drum_`) : changer les deux ensemble
GROUND = DH - 1 - 24          # le jeu enfonce l'image de 0,6 u = 24 px : le sol passe à cette rangée


def spring_coils(c, y0, y1, x0, x1):
    """Ressort vu de face entre les rangées y0 et y1 : des spires claires et ombrées, espacées selon la hauteur."""
    if y1 < y0:
        return
    span = y1 - y0 + 1
    turns = 3
    for i in range(span):
        y = y0 + i
        phase = (i * turns * 2) // max(1, span)      # alterne spire de face / spire de dos
        if phase % 2 == 0:
            c.rect(x0, y, x1, y, STEEL)
            c.put(x0, y, STEEL_LO)
            c.put(x1, y, STEEL_LO)
            if i % 2 == 0:
                c.rect(x0 + 2, y, x0 + 5, y, STEEL_HI)
        else:
            c.rect(x0 + 1, y, x1 - 1, y, STEEL_LO)


def drum_frame(pad_top):
    c = Canvas(DW, DH)
    # boîtier enfoncé dans le sol, bande de danger jaune et noir en haut
    bx0, bx1, by0 = 5, DW - 6, GROUND + 1           # le boîtier commence juste sous le sol : on voit le ressort
    c.rect(bx0, by0, bx1, DH - 2, BOX)
    c.rect(bx0, by0 + 4, bx0 + 1, DH - 2, BOX_HI)
    c.rect(bx1 - 1, by0 + 4, bx1, DH - 2, BOX_LO)
    for x in range(bx0, bx1 + 1):
        for y in range(by0, by0 + 4):
            c.put(x, y, YEL if ((x + y) // 3) % 2 == 0 else BOX_LO)
    for rx in (bx0 + 3, bx1 - 3):                       # rivets
        c.put(rx, by0 + 8, BOX_HI)
        c.put(rx, DH - 5, BOX_HI)
    # ressort entre le plateau et le boîtier
    pad_h = 7
    spring_coils(c, pad_top + pad_h, by0 - 1, 12, DW - 13)
    # plateau rouge, coins cassés, reflet, ombre, deux flèches jaunes ▲
    x0, x1 = 3, DW - 4
    c.rect(x0 + 1, pad_top, x1 - 1, pad_top, RED)
    c.rect(x0, pad_top + 1, x1, pad_top + pad_h - 2, RED)
    c.rect(x0 + 1, pad_top + pad_h - 1, x1 - 1, pad_top + pad_h - 1, RED_LO)
    c.rect(x0 + 2, pad_top + 1, x1 - 2, pad_top + 1, RED_HI)
    c.rect(x0, pad_top + pad_h - 2, x1, pad_top + pad_h - 2, RED_LO)
    for cx in (DW // 2 - 7, DW // 2 + 6):
        chevron(c, cx, pad_top + 1, YEL, YEL_LO)
    c.outline()
    return c.im


# ---------------------------------------------------------------- cuirassé (on lui saute dessus)
SW, SH = 40, 36


def stomper_frame(squash=0, blink=False, dazed=False, pad_up=0):
    """squash : rangées écrasées (0 = debout) ; pad_up : le plateau remonte de N px (il se relève)."""
    c = Canvas(SW, SH)
    base = SH - 2                                     # pieds sur l'avant-dernière rangée (contour dessous)
    body_h = 20 - squash
    top = base - 3 - body_h
    cx = SW / 2 - 0.5
    rx = 15 + min(squash, 6) * 0.5                    # s'élargit quand il s'écrase
    # pieds
    for fx in (int(cx - 9), int(cx + 4)):
        c.rect(fx, base - 2, fx + 5, base, FOOT)
    # corps : demi-ellipse violette, reflet en haut à gauche, ventre plus sombre
    for y in range(top, base - 1):
        for x in range(SW):
            dy = (y - (base - 2)) / max(1, body_h)
            if ((x - cx) / rx) ** 2 + dy ** 2 <= 1.0:
                c.put(x, y, PURP_LO if y >= base - 5 else PURP)
    for y in range(top + 2, top + 6):
        for x in range(int(cx - 10), int(cx - 4)):
            if c.px[x, y][3] and ((x - (cx - 7)) / 3.2) ** 2 + ((y - (top + 3.5)) / 1.6) ** 2 <= 1:
                c.put(x, y, PURP_HI)
    # yeux : blancs, pupille rouge, sourcils froncés ; « X » quand il est sonné
    ey = top + max(5, body_h // 2)
    for ex in (int(cx - 6), int(cx + 3)):
        if dazed:
            for k in range(4):
                c.put(ex + k, ey - 1 + k, INK)
                c.put(ex + 3 - k, ey - 1 + k, INK)
        elif blink:
            c.rect(ex, ey + 1, ex + 3, ey + 1, INK)
        else:
            c.rect(ex, ey - 1, ex + 3, ey + 2, EYE_W)
            c.rect(ex + 1, ey, ex + 2, ey + 1, EYE_R)
            for k in range(4):                           # sourcil en colère
                c.put(ex + (k if ex < cx else 3 - k), ey - 3 + (k // 2), INK)
    # ressort et plateau jaune sur la tête
    pad_w, pad_h = 22, 4
    px0 = int(cx - pad_w / 2 + 0.5)
    stem = max(1, 4 - squash // 2) + pad_up
    pad_top = top - stem - pad_h
    for i in range(stem):                                 # ressort court en zigzag
        y = top - 1 - i
        off = 1 if i % 2 == 0 else -1
        c.rect(int(cx) - 3 + off, y, int(cx) + 3 + off, y, STEEL if i % 2 == 0 else STEEL_LO)
    c.rect(px0, pad_top, px0 + pad_w - 1, pad_top + pad_h - 1, YEL)
    c.rect(px0 + 1, pad_top, px0 + pad_w - 2, pad_top, YEL_HI)
    c.rect(px0, pad_top + pad_h - 1, px0 + pad_w - 1, pad_top + pad_h - 1, YEL_LO)
    for k in range(3):                                    # stries du plateau
        sx = px0 + 5 + k * 6
        c.put(sx, pad_top + 1, YEL_LO)
        c.put(sx, pad_top + 2, YEL_LO)
    c.outline()
    return c.im


def main():
    os.makedirs(OUT, exist_ok=True)
    pads = {"drum_0": GROUND - 16, "drum_1": GROUND - 8, "drum_2": GROUND - 22}   # repos, écrasé, détendu
    for name, top in pads.items():
        drum_frame(top).save(os.path.join(OUT, name + ".png"))
    stomper = {
        "stomper_0": stomper_frame(),
        "stomper_1": stomper_frame(squash=1, blink=True),
        "stomper_stomped_0": stomper_frame(squash=6, dazed=True),
        "stomper_stomped_1": stomper_frame(squash=9, dazed=True),
        "stomper_recover": stomper_frame(squash=0, pad_up=2),
    }
    for name, im in stomper.items():
        im.save(os.path.join(OUT, name + ".png"))
    print(f"tremplin {DW}×{DH} ×3, cuirassé {SW}×{SH} ×5 dans {OUT}")


if __name__ == "__main__":
    main()
