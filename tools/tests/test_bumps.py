"""Tremplin et cuirassé « arcade » (tools/gen-bumps.py, ADR-050), déclinés par biome : la matière change, la lecture
« on rebondit ici » (plateau rouge à ▲ du tremplin, plateau jaune du cuirassé) reste la même partout."""
import importlib.util
import os

HERE = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location("gen_bumps", os.path.join(HERE, "..", "gen-bumps.py"))
gen = importlib.util.module_from_spec(spec)
spec.loader.exec_module(gen)

DEFAULT = gen.frames(gen.DEFAULT)
BY_BIOME = {b: gen.frames(gen.style_of(b)) for b in gen.BIOMES}


def colors(im):
    p = im.load()
    return {p[x, y] for x in range(im.width) for y in range(im.height) if p[x, y][3] == 255}


def test_every_biome_has_the_same_frames_and_sizes():
    for biome, frames in BY_BIOME.items():
        assert frames.keys() == DEFAULT.keys(), biome
        for name, im in frames.items():
            assert im.size == DEFAULT[name].size, (biome, name)


def test_the_bounce_cue_never_changes():
    """Plateau rouge et flèches jaunes sur chaque tremplin, plateau jaune sur chaque cuirassé."""
    for biome, frames in BY_BIOME.items():
        for name, im in frames.items():
            c = colors(im)
            if name.startswith("drum_"):
                assert gen.RED in c and gen.YEL in c, (biome, name)
            else:
                assert gen.YEL in c and gen.YEL_LO in c, (biome, name)


def test_biomes_look_different_from_the_default():
    for biome, frames in BY_BIOME.items():
        if biome == "bayou":            # le cuirassé par défaut est celui du Bayou (violet) ; son tremplin change
            assert colors(frames["drum_0"]) != colors(DEFAULT["drum_0"])
            continue
        assert colors(frames["drum_0"]) != colors(DEFAULT["drum_0"]), biome
        assert colors(frames["stomper_0"]) != colors(DEFAULT["stomper_0"]), biome


def test_biome_file_names_match_the_builder():
    """KentaBuilder lit drum_<biome>_0..2, stomper_<biome>_0..1, stomper_<biome>_stomped_*, stomper_<biome>_recover."""
    assert gen.biome_name("drum_2", "givre") == "drum_givre_2"
    assert gen.biome_name("stomper_1", "givre") == "stomper_givre_1"
    assert gen.biome_name("stomper_stomped_0", "givre") == "stomper_givre_stomped_0"
    assert gen.biome_name("stomper_recover", "givre") == "stomper_givre_recover"
