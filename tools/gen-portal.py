#!/usr/bin/env python3
"""Portail de gravité en pixel art (retour du 29/11 : « l'affichage de la gravité est moche »).

L'ancien portail était tracé en carrés de couleur dans le code : un grand rectangle cyan à rayures fixes et des
chevrons blancs, qui se lisait comme une boîte d'interface posée sur le décor. Le nouveau :
  - gportal_cap (32 × 12, pivot en bas) : un émetteur de métal posé au sol, le même retourné en haut (flipY) ;
  - gportal_glow (32 × 12) : le cœur lumineux de l'émetteur, en blanc, teinté à la couleur du biome en jeu ;
  - gportal_field_0..3 (24 × 80, pivot en bas) : le champ entre les deux émetteurs, qui se raccorde verticalement ;
    traînées, étincelles et une flèche ▲ par tuile défilent vers le haut de 20 px d'une image à l'autre (la flèche
    dit le sens de la chute, le mouvement le confirme). Pour un retour au sol, le jeu retourne les tuiles (flipY).
Blanc et gris : la couleur vient de la teinte (`BiomeTheme.spark`). Contour encre d'1 px, ni dégradé ni rotation.
Usage : python3 tools/gen-portal.py, puis menu Kenta > Installer les sprites des héros et des ennemis.
"""
import os

from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "game", "Assets", "_Project", "Art", "Kenta", "Gen", "world")

INK = (24, 18, 36, 255)
MET, MET_HI, MET_LO, MET_DK = (118, 124, 146, 255), (176, 182, 202, 255), (78, 82, 104, 255), (52, 54, 72, 255)
W = (255, 255, 255)

CW, CH = 32, 12          # émetteur
FW, FH = 24, 80          # tuile du champ (2 u de haut)
FRAMES, STEP = 4, 20     # 4 images, 20 px de défilement par image : FH = FRAMES × STEP


def new(w, h):
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    return im, im.load()


def outline(im, px):
    w, h = im.size
    solid = [[px[x, y][3] > 0 for y in range(h)] for x in range(w)]
    for x in range(w):
        for y in range(h):
            if solid[x][y]:
                continue
            if any(0 <= x + dx < w and 0 <= y + dy < h and solid[x + dx][y + dy]
                   for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))):
                px[x, y] = INK


def cap():
    """Émetteur : socle trapèze de métal, deux rivets, une fente lumineuse en haut (le cœur est à part)."""
    im, px = new(CW, CH)
    for y in range(CH - 1):                     # rangée 0 = haut (côté champ), rangée CH-2 = bas (au sol)
        inset = max(0, 4 - y) if y < 4 else 1
        for x in range(1 + inset, CW - 1 - inset):
            col = MET
            if y == 0 or x == 1 + inset:
                col = MET_HI
            elif x == CW - 2 - inset or y == CH - 2:
                col = MET_LO
            px[x, y] = col
    for x in range(8, CW - 8):                  # fente où brille le cœur
        px[x, 1] = MET_DK
        px[x, 2] = MET_DK
    for rx in (5, CW - 6):                      # rivets
        px[rx, 7] = MET_HI
        px[rx, 8] = MET_LO
    outline(im, px)
    return im


def glow():
    """Cœur de l'émetteur, en blanc (teinté en jeu) : la fente pleine et un halo de 3 pixels au-dessus."""
    im, px = new(CW, CH)
    for x in range(8, CW - 8):
        px[x, 1] = (*W, 255)
        px[x, 2] = (*W, 220)
    for x in range(10, CW - 10):
        px[x, 0] = (*W, 150)
    return im


def chevron(px, cx, top):
    """Flèche ▲ blanche de 13 × 7, trait de 2 px, contour encre (la tuile n'a pas d'autre contour)."""
    pts = set()
    for k in range(7):
        for x in range(cx - k - 1, cx + k + 2):
            if k < 2 or abs(x - cx) >= k - 1:          # pointe pleine, puis deux branches de 2 px
                if abs(x - cx) <= 6:
                    pts.add((x, top + k))
    ring = {(x + dx, y + dy) for x, y in pts for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))} - pts
    for x, y in ring:
        if 0 <= x < FW and 0 <= y < FH:
            px[x, y] = INK
    for x, y in pts:
        if 0 <= x < FW and 0 <= y < FH:
            px[x, y] = (*W, 255)


# éléments de la tuile, en coordonnées de base (y = rangée depuis le haut), décalés de f × STEP vers le haut par image
STREAKS = [(4, 6, 7, 170), (9, 30, 5, 140), (15, 52, 9, 190), (19, 14, 4, 120), (6, 64, 6, 160), (12, 2, 3, 110)]
SPARKS = [(3, 22), (20, 40), (8, 46), (17, 70), (13, 76), (5, 36)]


def field(f):
    im, px = new(FW, FH)
    off = f * STEP
    for y in range(FH):                         # voile du champ (teinté en jeu) et ses bords plus vifs
        for x in range(2, FW - 2):
            px[x, y] = (*W, 84)
        for x in (1, FW - 2):
            px[x, y] = (*W, 210)
        for x in (0, FW - 1):
            px[x, y] = (*W, 110)
    for x, y0, n, a in STREAKS:                 # traînées qui montent
        for k in range(n):
            y = (y0 + k - off) % FH
            px[x, y] = (*W, a if k else 255)
    for x, y0 in SPARKS:                        # étincelles
        y = (y0 - off) % FH
        px[x, y] = (*W, 255)
    top = (28 - off) % FH                       # une flèche par tuile ; elle ne doit pas être coupée au raccord
    if top > FH - 8:
        top -= FH
    chevron(px, FW // 2, top)
    if top < 0:
        chevron(px, FW // 2, top + FH)
    return im


def main():
    os.makedirs(OUT, exist_ok=True)
    cap().save(os.path.join(OUT, "gportal_cap.png"))
    glow().save(os.path.join(OUT, "gportal_glow.png"))
    for f in range(FRAMES):
        field(f).save(os.path.join(OUT, f"gportal_field_{f}.png"))
    print(f"portail de gravité : émetteur {CW}×{CH}, champ {FW}×{FH} ×{FRAMES} dans {OUT}")


if __name__ == "__main__":
    main()
