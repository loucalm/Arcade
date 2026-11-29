"""Sons tirés de la musique (retour du 29/11) : chaque ennemi d'une chart porte la note de la mélodie à son temps,
dans la gamme du niveau, comme les pièces ; le jeu la joue quand on le tue (`ActionSfx.EnemyNote`).
Et le portail de gravité dessiné (tools/gen-portal.py) : ses tuiles se raccordent et défilent."""
import importlib
import importlib.util
import json
import os
import pkgutil
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
TOOLS = os.path.join(HERE, "..")
sys.path.insert(0, TOOLS)

import levels  # noqa: E402
from levelgen import engine  # noqa: E402


def charts():
    for m in sorted(pkgutil.iter_modules(levels.__path__), key=lambda m: m.name):
        fiche = importlib.import_module("levels." + m.name).FICHE
        engine.use(fiche)
        path = engine.chart_path(fiche)
        if os.path.exists(path):
            yield m.name, fiche, json.load(open(path, encoding="utf-8"))


def test_every_enemy_plays_a_note_of_the_level_scale():
    for name, fiche, chart in charts():
        song = engine.load_analysis()
        enemies = [e for e in chart["events"] if e["type"] == "enemy"]
        assert enemies, name
        for e in enemies:
            p = e.get("params") or {}
            assert p.get("hasNote") is True, (name, e["beat"])
            midi = engine.LUM_BASE_MIDI + p["note"]
            assert midi % 12 in fiche.scale, (name, e["beat"], p["note"])
            center = engine.register_center(song)                 # registre de la mélodie du morceau
            assert center - 6 <= midi <= center + 7, (name, e["beat"], p["note"], center)


def test_portal_field_tiles_loop_and_scroll():
    spec = importlib.util.spec_from_file_location("gen_portal", os.path.join(TOOLS, "gen-portal.py"))
    gen = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(gen)
    frames = [gen.field(f) for f in range(gen.FRAMES)]
    assert gen.FRAMES * gen.STEP == gen.FH
    rows = lambda im: [tuple(im.getpixel((x, y)) for x in range(im.width)) for y in range(im.height)]
    r0 = rows(frames[0])
    for f in range(1, gen.FRAMES):
        rf = rows(frames[f])
        shifted = [rf[(y - f * gen.STEP) % gen.FH] for y in range(gen.FH)]
        # l'image f est l'image 0 remontée de f × STEP px (en boucle) : les tuiles empilées se raccordent toujours
        assert shifted == r0, f
