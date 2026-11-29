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

Par biome (retour du 29/11 : « mieux, plus qu'à adapter le design pour chaque biome ») : drum_<biome>_0..2 et
stomper_<biome>_* (mêmes noms de suffixe). Le plateau rouge à ▲ du tremplin et le plateau jaune du cuirassé ne changent
jamais (c'est la lecture « on rebondit ici ») ; le boîtier, le ressort, le corps et un détail prennent la matière du
monde (STYLES). Les images sans biome (drum_0…, stomper_0…) restent celles par défaut.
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


# ---------------------------------------------------------------- matières par biome
# box / spring / body : (base, clair, sombre) ; band : (motif, couleur 1, couleur 2) ; deco : détail sur le boîtier ;
# ink : contour ; foot : pieds du cuirassé ; eye : blanc des yeux
def C(*rgb):
    return (*rgb, 255)


DEFAULT = dict(box=(BOX, BOX_HI, BOX_LO), band=("hazard", YEL, BOX_LO), spring=(STEEL, STEEL_HI, STEEL_LO),
               body=(PURP, PURP_HI, PURP_LO), foot=FOOT, ink=INK, deco=None, eye=EYE_W)
STYLES = {
    "sylve": dict(box=(C(122, 78, 44), C(164, 110, 64), C(78, 48, 28)), band=("moss", C(104, 168, 64), C(62, 116, 44)),
                  body=(C(92, 146, 72), C(136, 190, 100), C(54, 96, 50)), foot=C(64, 40, 26), deco="grain"),
    "bayou": dict(box=(C(104, 76, 56), C(142, 106, 78), C(66, 46, 34)), band=("moss", C(110, 140, 70), C(70, 96, 52)),
                  body=(PURP, PURP_HI, PURP_LO), deco="hoops"),
    "echos": dict(box=(C(56, 50, 100), C(86, 76, 142), C(32, 28, 62)), band=("solid", C(176, 156, 244), C(112, 92, 204)),
                  spring=(C(150, 170, 240), C(224, 230, 255), C(92, 100, 172)),
                  body=(C(96, 84, 176), C(140, 128, 220), C(58, 50, 120)), deco="crystals"),
    "forge": dict(box=(C(60, 42, 42), C(94, 64, 58), C(34, 22, 24)), band=("hazard", C(255, 128, 40), C(120, 30, 16)),
                  spring=(C(212, 146, 116), C(255, 206, 164), C(140, 72, 52)),
                  body=(C(76, 60, 64), C(112, 92, 96), C(44, 34, 38)), foot=C(30, 20, 22), deco="lava"),
    "echine": dict(box=(C(112, 112, 122), C(152, 152, 160), C(72, 72, 84)), band=("moss", C(110, 162, 76), C(68, 112, 54)),
                   body=(C(124, 120, 132), C(164, 160, 172), C(80, 76, 90)), deco="stones"),
    "givre": dict(box=(C(150, 202, 238), C(216, 242, 255), C(96, 150, 204)), band=("snow", C(250, 252, 255), C(206, 226, 246)),
                  spring=(C(196, 222, 244), C(250, 252, 255), C(120, 150, 190)),
                  body=(C(112, 172, 222), C(170, 214, 246), C(68, 118, 176)), deco="shine"),
    "cite": dict(box=(C(198, 142, 98), C(228, 180, 132), C(150, 100, 66)), band=("solid", C(178, 88, 58), C(130, 60, 40)),
                 spring=(C(222, 182, 92), C(255, 232, 152), C(160, 120, 52)),
                 body=(C(178, 112, 82), C(214, 152, 116), C(124, 72, 52)), deco="bricks"),
    "orage": dict(box=(C(72, 84, 142), C(106, 120, 182), C(42, 50, 94)), band=("hazard", YEL, C(42, 50, 94)),
                  body=(C(82, 98, 172), C(124, 140, 214), C(48, 58, 118)), deco="bolt"),
    # le monde sourd est en négatif (traits blancs sur noir) : seul le plateau garde sa couleur, on le voit de loin
    "sourd": dict(box=(C(14, 14, 16), C(232, 232, 236), C(40, 40, 44)), band=("hazard", C(236, 236, 240), C(14, 14, 16)),
                  spring=(C(200, 200, 206), C(250, 250, 252), C(90, 90, 96)),
                  body=(C(18, 18, 22), C(236, 236, 240), C(48, 48, 54)), foot=C(232, 232, 236), ink=C(244, 244, 248),
                  deco=None, eye=C(244, 244, 248)),
}


def style_of(biome):
    st = dict(DEFAULT)
    st.update(STYLES.get(biome, {}))
    return st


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

    def outline(self, ink=INK):
        """Contour encre d'1 px autour de tout ce qui est dessiné (les 4 voisins)."""
        solid = [[self.px[x, y][3] > 0 for y in range(self.h)] for x in range(self.w)]
        for x in range(self.w):
            for y in range(self.h):
                if solid[x][y]:
                    continue
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    nx, ny = x + dx, y + dy
                    if 0 <= nx < self.w and 0 <= ny < self.h and solid[nx][ny]:
                        self.px[x, y] = ink
                        break


def chevron(c, cx, top, color, shade):
    """Flèche ▲ pleine de 7 px de large, 4 de haut, pointe en (cx, top)."""
    for k in range(4):
        for x in range(cx - k, cx + k + 1):
            c.put(x, top + k, color if k < 3 else shade)


# ---------------------------------------------------------------- tremplin (tambour-tremplin du jeu)
DW, DH = 44, 48                 # pivot 1/48 du bas (KentaSpritePostprocessor, `drum_`) : changer les deux ensemble
GROUND = DH - 1 - 24          # le jeu enfonce l'image de 0,6 u = 24 px : le sol passe à cette rangée


def spring_coils(c, y0, y1, x0, x1, steel=(STEEL, STEEL_HI, STEEL_LO)):
    """Ressort vu de face entre les rangées y0 et y1 : des spires claires et ombrées, espacées selon la hauteur."""
    if y1 < y0:
        return
    STEEL, STEEL_HI, STEEL_LO = steel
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


def band(c, st, x0, x1, y0, rows=4):
    """Bande du haut du boîtier : danger (rayures), mousse ou neige qui coule, ou liseré plein."""
    kind, c1, c2 = st["band"]
    for x in range(x0, x1 + 1):
        for y in range(y0, y0 + rows):
            if kind == "hazard":
                col = c1 if ((x + y) // 3) % 2 == 0 else c2
            else:
                col = c1 if y < y0 + rows - 1 else c2
            c.put(x, y, col)
        if kind in ("moss", "snow"):                      # coulures régulières (pas de hasard : images stables)
            drip = (x * 7) % 5
            for k in range(drip // 2):
                c.put(x, y0 + rows + k, c2)


def box_deco(c, st, x0, x1, y0, y1):
    """Le détail du monde sur la face du boîtier (rangées y0..y1)."""
    base, hi, lo = st["box"]
    d = st["deco"]
    if d == "grain":                                      # bois : veines verticales, un nœud
        for x in range(x0 + 3, x1 - 1, 5):
            c.rect(x, y0, x, y1, lo)
        c.rect(x0 + 9, y0 + 6, x0 + 11, y0 + 7, lo)
    elif d == "hoops":                                    # tonneau : deux cercles de fer, douelles
        for y in (y0 + 3, y1 - 3):
            c.rect(x0, y, x1, y + 1, C(58, 58, 66))
            c.rect(x0, y, x1, y, C(96, 96, 106))
        for x in range(x0 + 4, x1 - 1, 6):
            c.rect(x, y0, x, y1, lo)
    elif d == "crystals":                                 # pierre sombre semée d'éclats de cristal
        for cx, cy in ((x0 + 6, y1 - 1), (x1 - 7, y1 - 1), (x0 + 16, y1 - 1)):
            for k in range(8):                            # éclat de 8 px qui pousse du bas, ombré à droite
                w = k // 3
                c.rect(cx - w, cy - 7 + k, cx + w, cy - 7 + k, st["band"][1])
                c.put(cx + w, cy - 7 + k, st["band"][2])
    elif d == "lava":                                     # fonte fendue de lave
        x = x0 + 9
        for y in range(y0, y1 + 1):
            x += 1 if (y // 2) % 3 == 0 else (-1 if (y // 2) % 3 == 1 else 0)
            c.put(x, y, C(255, 140, 48))
            c.put(x + 1, y, C(200, 60, 24))
        c.rect(x1 - 9, y1 - 6, x1 - 6, y1 - 5, C(255, 140, 48))
    elif d in ("stones", "bricks"):                       # joints de pierres ou de briques
        h = 5 if d == "stones" else 4
        for i, y in enumerate(range(y0 + h, y1, h)):
            c.rect(x0, y, x1, y, lo)
            for x in range(x0 + (0 if i % 2 else h + 1), x1, 2 * h + 2):
                c.rect(x, y - h + 1, x, y - 1, lo)
    elif d == "shine":                                    # glace : reflets en diagonale
        for k in range(3):
            for i in range(6):
                c.put(x0 + 4 + k * 10 + i, y1 - 2 - i * 2, hi)
                c.put(x0 + 4 + k * 10 + i, y1 - 3 - i * 2, hi)
    elif d == "bolt":                                     # éclair jaune au milieu
        mx = (x0 + x1) // 2
        pts = [(mx + 2, y0 + 1), (mx - 2, y0 + 7), (mx + 1, y0 + 7), (mx - 3, y1 - 1)]
        for (ax, ay), (bx, by) in zip(pts, pts[1:]):
            n = max(abs(bx - ax), abs(by - ay))
            for i in range(n + 1):
                x, y = round(ax + (bx - ax) * i / n), round(ay + (by - ay) * i / n)
                c.rect(x, y, x + 1, y, YEL)


def drum_frame(pad_top, st=DEFAULT):
    c = Canvas(DW, DH)
    BOX, BOX_HI, BOX_LO = st["box"]
    # boîtier enfoncé dans le sol, bande en haut (danger jaune et noir par défaut)
    bx0, bx1, by0 = 5, DW - 6, GROUND + 1           # le boîtier commence juste sous le sol : on voit le ressort
    c.rect(bx0, by0, bx1, DH - 2, BOX)
    box_deco(c, st, bx0 + 2, bx1 - 2, by0 + 4, DH - 3)
    c.rect(bx0, by0 + 4, bx0 + 1, DH - 2, BOX_HI)
    c.rect(bx1 - 1, by0 + 4, bx1, DH - 2, BOX_LO)
    band(c, st, bx0, bx1, by0)
    if st["deco"] is None:
        for rx in (bx0 + 3, bx1 - 3):                   # rivets
            c.put(rx, by0 + 8, BOX_HI)
            c.put(rx, DH - 5, BOX_HI)
    # ressort entre le plateau et le boîtier
    pad_h = 7
    spring_coils(c, pad_top + pad_h, by0 - 1, 12, DW - 13, st["spring"])
    # plateau rouge, coins cassés, reflet, ombre, deux flèches jaunes ▲
    x0, x1 = 3, DW - 4
    c.rect(x0 + 1, pad_top, x1 - 1, pad_top, RED)
    c.rect(x0, pad_top + 1, x1, pad_top + pad_h - 2, RED)
    c.rect(x0 + 1, pad_top + pad_h - 1, x1 - 1, pad_top + pad_h - 1, RED_LO)
    c.rect(x0 + 2, pad_top + 1, x1 - 2, pad_top + 1, RED_HI)
    c.rect(x0, pad_top + pad_h - 2, x1, pad_top + pad_h - 2, RED_LO)
    for cx in (DW // 2 - 7, DW // 2 + 6):
        chevron(c, cx, pad_top + 1, YEL, YEL_LO)
    c.outline(st["ink"])
    return c.im


# ---------------------------------------------------------------- cuirassé (on lui saute dessus)
SW, SH = 40, 36


def stomper_frame(squash=0, blink=False, dazed=False, pad_up=0, st=DEFAULT):
    """squash : rangées écrasées (0 = debout) ; pad_up : le plateau remonte de N px (il se relève)."""
    c = Canvas(SW, SH)
    PURP, PURP_HI, PURP_LO = st["body"]
    FOOT, EYE_W, INK = st["foot"], st["eye"], st["ink"]
    STEEL, _, STEEL_LO = st["spring"]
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
    body_deco(c, st, cx, top, base, body_h)
    c.outline(INK)
    return c.im


def body_deco(c, st, cx, top, base, body_h):
    """Le détail du monde sur le corps du cuirassé (seulement sur des pixels déjà peints)."""
    d = st["deco"]
    _, hi, lo = st["body"]

    def dot(x, y, col):
        if c.px[x, y][3] and c.px[x, y][:3] in (st["body"][0][:3], st["body"][2][:3]):
            c.put(x, y, col)
    y_low = base - 4
    if d in ("grain", "stones", "bricks"):                # taches de mousse ou de pierre sur le dos
        for x, y in ((int(cx) - 11, y_low - 1), (int(cx) + 9, y_low - 2), (int(cx) + 10, y_low - 1)):
            dot(x, y, st["band"][1] if d != "bricks" else lo)
            dot(x + 1, y, st["band"][1] if d != "bricks" else lo)
    elif d == "crystals":
        for x in (int(cx) - 12, int(cx) + 11):
            for k in range(3):
                dot(x, y_low - 2 - k, st["band"][1])
    elif d == "lava":
        for i in range(6):
            dot(int(cx) - 10 + i, y_low - (i % 2), C(255, 140, 48))
    elif d == "shine":
        for i in range(3):
            dot(int(cx) + 6 + i, top + 3 + i, C(250, 252, 255))
    elif d == "bolt":
        for i, (x, y) in enumerate(((0, 0), (-1, 1), (0, 1), (-1, 2))):
            dot(int(cx) + 10 + x, y_low - 3 + y, YEL)
    elif d == "hoops":
        for x in range(int(cx) - 13, int(cx) + 14):
            dot(x, y_low - 1, lo)


BIOMES = ("sylve", "bayou", "echos", "forge", "echine", "givre", "cite", "orage", "sourd")


def frames(st):
    """Toutes les images d'un style : suffixe → image."""
    pads = {"0": GROUND - 16, "1": GROUND - 8, "2": GROUND - 22}       # repos, écrasé, détendu
    out = {f"drum_{k}": drum_frame(top, st) for k, top in pads.items()}
    out.update({
        "stomper_0": stomper_frame(st=st),
        "stomper_1": stomper_frame(squash=1, blink=True, st=st),
        "stomper_stomped_0": stomper_frame(squash=6, dazed=True, st=st),
        "stomper_stomped_1": stomper_frame(squash=9, dazed=True, st=st),
        "stomper_recover": stomper_frame(squash=0, pad_up=2, st=st),
    })
    return out


def biome_name(name, biome):
    """drum_0 → drum_sylve_0 ; stomper_stomped_1 → stomper_sylve_stomped_1."""
    kind, rest = name.split("_", 1)
    return f"{kind}_{biome}_{rest}"


def main():
    os.makedirs(OUT, exist_ok=True)
    for name, im in frames(DEFAULT).items():
        im.save(os.path.join(OUT, name + ".png"))
    for biome in BIOMES:
        for name, im in frames(style_of(biome)).items():
            im.save(os.path.join(OUT, biome_name(name, biome) + ".png"))
    print(f"tremplin {DW}×{DH} ×3, cuirassé {SW}×{SH} ×5, par défaut et pour {len(BIOMES)} biomes, dans {OUT}")


if __name__ == "__main__":
    main()
