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


def test_every_enemy_plays_the_chord_that_sounds():
    """Chaque ennemi porte la note la plus forte de l'accord qui sonne à son temps (chromagramme du morceau,
    tools/chroma-song.py), dans le registre de la mélodie."""
    for name, fiche, chart in charts():
        song = engine.load_analysis()
        chroma = engine.load_chroma()
        assert chroma is not None, name
        center = engine.register_center(song)
        enemies = [e for e in chart["events"] if e["type"] == "enemy"]
        assert enemies, name
        for e in enemies:
            p = e.get("params") or {}
            assert p.get("hasNote") is True, (name, e["beat"])
            midi = engine.LUM_BASE_MIDI + p["note"]
            assert midi % 12 == engine.chord_at(chroma, e["beat"])[0], (name, e["beat"], p["note"])
            assert center - 6 <= midi < center + 6, (name, e["beat"], p["note"], center)


def test_coin_runs_climb_in_the_chord():
    """Une suite de pièces (moins d'un temps entre deux) monte dans l'accord : au moins une fois sur deux, la note est plus haute que la
    précédente, sauf quand elle repart d'en bas."""
    for name, fiche, chart in charts():
        coins = sorted((e for e in chart["events"] if e["type"] == "lum_at" and (e.get("params") or {}).get("hasNote")),
                       key=lambda e: e["beat"])
        ups = steps = 0
        for a, b in zip(coins, coins[1:]):
            if b["beat"] - a["beat"] <= 1.0:
                steps += 1
                ups += b["params"]["note"] > a["params"]["note"]
        assert steps == 0 or ups / steps >= 0.5, (name, ups, steps)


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
