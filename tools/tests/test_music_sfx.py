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


def test_every_enemy_plays_one_of_the_smoothest_notes():
    """Chaque ennemi porte une des notes les plus douces avec ce qui sonne à son temps (rugosité mesurée sur le
    morceau, tools/chroma-song.py ; il sonne une octave sous la note écrite), dans le registre de la mélodie."""
    for name, fiche, chart in charts():
        data = engine._chroma_file()
        assert data is not None and data.get("rough"), name
        center = engine.register_center(engine.load_analysis())
        enemies = [e for e in chart["events"] if e["type"] == "enemy"]
        assert enemies, name
        for e in enemies:
            p = e.get("params") or {}
            assert p.get("hasNote") is True, (name, e["beat"])
            midi = engine.LUM_BASE_MIDI + p["note"]
            assert midi in engine.note_costs(data, e["beat"], center, center - 6, center + 5, shift=-12), (name, e["beat"])


def test_coin_runs_move_by_small_steps_and_follow_the_song_volume():
    """Une suite de pièces (moins d'un temps entre deux) avance par petits pas dans l'accord, comme un arpège joué
    (en moyenne moins de 4 demi-tons, jamais plus d'une octave) ; chaque pièce et chaque ennemi porte le volume du
    morceau à son temps (0,35 à 1 ; 0,2 au plus bas dans une rafale d'un niveau rapide)."""
    for name, fiche, chart in charts():
        coins = sorted((e for e in chart["events"] if e["type"] == "lum_at" and (e.get("params") or {}).get("hasNote")),
                       key=lambda e: e["beat"])
        steps = [abs(b["params"]["note"] - a["params"]["note"]) for a, b in zip(coins, coins[1:])
                 if b["beat"] - a["beat"] <= 1.0]
        assert not steps or sum(steps) / len(steps) < 4.0, (name, sum(steps) / len(steps))
        assert max(steps or [0]) <= 12, name
        for e in chart["events"]:
            p = e.get("params") or {}
            if p.get("hasNote") and e["type"] in ("lum_at", "enemy"):
                assert 0.2 <= p["vol"] <= 1.0, (name, e["beat"], p.get("vol"))


def test_chiptune_levels_ask_for_the_chip_timbre():
    """Les morceaux 8-bit (fiche `sfx="chip"`) l'écrivent dans la chart : le jeu y joue pièces et ennemis en chiptune."""
    for name, fiche, chart in charts():
        assert chart.get("sfx", "") == fiche.sfx, name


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
