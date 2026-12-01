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
        runs = getattr(fiche, "enemy_runs", False)
        prev_b = None
        for e in sorted(enemies, key=lambda e: e["beat"]):
            p = e.get("params") or {}
            assert p.get("hasNote") is True, (name, e["beat"])
            midi = engine.LUM_BASE_MIDI + p["note"]
            if runs and prev_b is not None and e["beat"] - prev_b <= 1.0:
                # Fiche.enemy_runs (la Cité, ADR-054) : une suite d'ennemis monte dans l'accord qui sonne
                assert center - 6 <= midi <= center + 5 and midi % 12 in engine.chord_at(data["chroma"], e["beat"]), (name, e["beat"])
            else:
                assert midi in engine.note_costs(data, e["beat"], center, center - 6, center + 5, shift=-12), (name, e["beat"])
            prev_b = e["beat"]


def test_coin_runs_climb_the_chord_and_follow_the_song_volume():
    """Une suite de pièces (moins d'un temps entre deux) monte dans l'accord (ADR-054) : chaque pièce un cran plus haut
    (au plus une octave), sauf la reprise d'une rafale et le retour en bas de l'arpège ; elles sont numérotées (`link`,
    `chainLen`) et la dernière d'une suite d'au moins 3 porte l'accord final, sous sa note. Chaque pièce et chaque
    ennemi porte le volume du morceau à son temps (0,35 à 1 ; 0,2 au plus bas dans une rafale d'un niveau rapide)."""
    for name, fiche, chart in charts():
        coins = sorted((e for e in chart["events"] if e["type"] == "lum_at" and (e.get("params") or {}).get("hasNote")),
                       key=lambda e: e["beat"])
        ups = steps = 0
        for a, b in zip(coins, coins[1:]):
            pa, pb = a["params"], b["params"]
            if pb.get("link", 1) <= 1:
                continue
            assert pb["link"] == pa["link"] + 1 and pb["chainLen"] == pa["chainLen"], (name, b["beat"])
            d = pb["note"] - pa["note"]
            assert d <= 12, (name, b["beat"], d)
            if d != 0:
                steps += 1
                ups += d > 0
        assert steps == 0 or ups / steps >= 0.65, (name, ups, steps)          # mesuré : 69 % à 100 %
        for e in coins:
            p = e["params"]
            if p.get("chainLen", 0) >= 3 and p["link"] == p["chainLen"]:
                assert p["chordA"] < p["note"] and p["chordB"] < p["note"], (name, e["beat"])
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
