#!/usr/bin/env python3
"""Génère les bruitages d'action (WAV mono 16 bits 44,1 kHz), sans dépendance.
Usage : gen-sfx.py dossier_sortie"""
import math, os, random, struct, sys, wave
SR = 44100
rng = random.Random(7)

def save(path, s):
    peak = max(1e-9, max(abs(x) for x in s))
    with wave.open(path, "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes(b"".join(struct.pack("<h", int(x / peak * 0.85 * 32767)) for x in s))

def sweep(f0, f1, dur, decay, wave_fn=math.sin):
    out, ph, n = [], 0.0, int(dur * SR)
    for i in range(n):
        t = i / n
        ph += 2 * math.pi * (f0 + (f1 - f0) * t) / SR
        out.append(wave_fn(ph) * math.exp(-t * decay) * min(1, i / 60))
    return out

def noise(dur, decay, lp=0.5):
    out, prev = [], 0.0
    for i in range(int(dur * SR)):
        prev = prev + lp * ((rng.random() * 2 - 1) - prev)
        out.append(prev * math.exp(-i / SR * decay))
    return out

def mix(*parts):
    n = max(len(p) for p in parts)
    return [sum(p[i] for p in parts if i < len(p)) for i in range(n)]

square = lambda ph: 1.0 if math.sin(ph) >= 0 else -1.0
out = sys.argv[1]; os.makedirs(out, exist_ok=True)
save(os.path.join(out, "sfx_jump.wav"), sweep(320, 980, 0.12, 4, square))
save(os.path.join(out, "sfx_hit.wav"), noise(0.07, 45, 0.9))
save(os.path.join(out, "sfx_kill.wav"), mix(noise(0.16, 22, 0.6), [0.8 * x for x in sweep(520, 90, 0.16, 6)]))
save(os.path.join(out, "sfx_slide.wav"), noise(0.22, 9, 0.25))
# Pièce (29/11) : un « pling » de kalimba, la 880 Hz. Seulement des harmoniques justes (1, 2, 3 et 4 fois la
# fondamentale, qui s'éteignent plus vite qu'elle) : la cloche FM d'avant (rapport 1:3,5) avait des partiels faux par
# construction et sonnait faux sur la musique. Attaque douce (3 ms), extinction en 0,35 s. Le jeu la transpose sur une
# note de l'accord qui sonne au temps de la pièce (LumNote, engine.harmonize).
def bell(f, dur=0.42):
    n = int(SR * dur)
    out = []
    for i in range(n):
        t = i / SR
        att = min(1.0, t / 0.003)
        body = math.sin(2 * math.pi * f * t) * math.exp(-t * 9)
        harm = (0.30 * math.sin(4 * math.pi * f * t) * math.exp(-t * 22)
                + 0.12 * math.sin(6 * math.pi * f * t) * math.exp(-t * 35)
                + 0.08 * math.sin(8 * math.pi * f * t) * math.exp(-t * 50))
        out.append(att * (body + harm))
    return out
save(os.path.join(out, "sfx_lum.wav"), bell(880))
save(os.path.join(out, "sfx_land.wav"), sweep(140, 50, 0.07, 10))
save(os.path.join(out, "sfx_hurt.wav"), sweep(260, 55, 0.4, 3, lambda ph: (ph / math.pi % 2) - 1))
save(os.path.join(out, "sfx_checkpoint.wav"), sweep(523, 523, 0.12, 5) + sweep(784, 784, 0.3, 6))
# frappe propre à chaque héros (docs/da-kenta.md : Kenta la caisse claire, Aiko la flûte, Ryo la basse)
def flute(f, dur, decay):
    n = int(SR * dur)
    return [min(1.0, i / (SR * 0.012)) * math.exp(-decay * i / SR)
            * (math.sin(2 * math.pi * f * i / SR + 0.15 * math.sin(2 * math.pi * 6 * i / SR))
               + 0.25 * math.sin(4 * math.pi * f * i / SR)) * 0.7 for i in range(n)]
save(os.path.join(out, "sfx_hit_kenta.wav"), mix(noise(0.09, 38, 0.85), [0.6 * x for x in sweep(230, 180, 0.08, 30)]))
# Coups de katana d'Aiko et de Ryo (refaits le 30/11) : avant, une note de flûte (do 1046 Hz, « perturbante » : une note
# fixe qui sonne faux sur la musique) et un grondement à 110 Hz (inaudible : couvert par la basse du morceau). Plus de
# note : des souffles de lame, chacun son caractère. Aiko : vif et aérien (souffle clair qui enfle puis coupe sec) ;
# Ryo : lourd et tranchant (claquement aigu, souffle sombre, coup sourd riche en harmoniques, audible sur un petit
# haut-parleur). Bruit tiré d'un générateur à part, et les tirages des anciens sons consommés : les sons d'après ne
# changent pas.
_rng_main = rng
for _ in range(2 * int(0.03 * SR)):
    _rng_main.random()
rng = random.Random(30)


def swell(part, rise):
    """Enveloppe qui enfle sur `rise` secondes (un souffle qui arrive), puis garde la décroissance de `part`."""
    n = int(rise * SR)
    return [x * min(1.0, i / max(1, n)) for i, x in enumerate(part)]


save(os.path.join(out, "sfx_hit_aiko.wav"), mix(swell(noise(0.11, 30, 0.92), 0.025),
                                             [0.45 * x for x in swell(noise(0.09, 34, 0.55), 0.02)],
                                             [0.35 * x for x in noise(0.008, 400, 0.95)]))
heavy = lambda ph: math.sin(ph) + 0.5 * math.sin(2 * ph) + 0.3 * math.sin(3 * ph) + 0.15 * math.sin(5 * ph)
save(os.path.join(out, "sfx_hit_ryo.wav"), mix([0.8 * x for x in noise(0.012, 300, 0.95)],
                                            swell(noise(0.15, 18, 0.55), 0.012),
                                            [0.5 * x for x in sweep(200, 75, 0.12, 16, heavy)]))
rng = _rng_main
# Lasers de la Sourdine (niveau 9, 2026-11-29) : « tic » d'annonce sur les temps avant le tir (hauteur changée en jeu :
# aigu = laser haut, rester au sol ; grave = laser bas, sauter), puis le « zap » pile sur le tir.
save(os.path.join(out, "sfx_laser_tick.wav"), mix(sweep(880, 880, 0.08, 30, square), [0.4 * x for x in sweep(1760, 1760, 0.05, 50)]))
save(os.path.join(out, "sfx_laser_fire.wav"), mix(sweep(1600, 140, 0.32, 5, square), [0.7 * x for x in noise(0.32, 9, 0.7)]))
# Mort du héros (die and retry, 2026-11-29) : explosion chiptune sèche, « pop » aigu puis grondement qui tombe. Bruit tiré
# d'un générateur à part : les sons au-dessus ne changent pas.
rng = random.Random(29)
save(os.path.join(out, "sfx_death.wav"), mix(sweep(1400, 700, 0.05, 30, square),
                                             [0.9 * x for x in sweep(520, 45, 0.42, 4, square)],
                                             [0.8 * x for x in noise(0.42, 7, 0.55)]))
# Tremplin et cuirassé (bloc 3, 2026-11-29) : « boing » de ressort, une note qui monte avec un vibrato rapide.
def boing(dur=0.28):
    n = int(SR * dur)
    out, ph = [], 0.0
    for i in range(n):
        t = i / n
        f = 220 + 520 * (1 - (1 - t) ** 3) + 40 * math.sin(2 * math.pi * 32 * i / SR) * (1 - t)
        ph += 2 * math.pi * f / SR
        out.append((0.8 * math.sin(ph) + 0.35 * square(ph * 2)) * math.exp(-t * 4) * min(1, i / 80))
    return out
save(os.path.join(out, "sfx_spring.wav"), boing())
# Charge du laser (niveau 9, 2026-11-29) : 0,85 s (4 temps de grille à 280 BPM), une note qui monte de plus en plus vite avec
# un trémolo qui s'accélère : elle finit pile sur le ZAP.
def charge(dur=0.85):
    n = int(SR * dur)
    out, ph = [], 0.0
    for i in range(n):
        t = i / n
        f = 160 + 1100 * t ** 2.2
        ph += 2 * math.pi * f / SR
        trem = 0.55 + 0.45 * math.sin(2 * math.pi * (8 + 40 * t) * i / SR)
        out.append(square(ph) * trem * (0.25 + 0.75 * t) * min(1, i / 200))
    return out
save(os.path.join(out, "sfx_laser_charge.wav"), charge())
# Ennemi tué (29/11) : une note pincée, la 440 Hz (une octave sous la pièce), transposée en jeu sur la note de la
# mélodie au temps de l'ennemi (EnemyNote). Carré à filtre qui se ferme vite, plus un coup grave : du corps, pas un bip.
def pluck(f, dur=0.3):
    n = int(SR * dur)
    out, ph, lp = [], 0.0, 0.0
    for i in range(n):
        t = i / SR
        ph += 2 * math.pi * f / SR
        raw = square(ph) * 0.6 + math.sin(ph * 0.5) * 0.5
        k = 0.05 + 0.6 * math.exp(-t * 28)              # filtre qui se ferme : l'attaque claque, la note s'arrondit
        lp += k * (raw - lp)
        out.append(lp * math.exp(-t * 9) * min(1.0, i / 30))
    return out
save(os.path.join(out, "sfx_enemy_note.wav"), pluck(440))
# Registres graves (29/11 : « au niveau de lave, la pièce fait un bruit aigu alors que le niveau est grave ») : les notes
# suivent maintenant le registre de la mélodie de chaque morceau ; le jeu prend la version la plus proche de la note,
# pour ne jamais transposer de plus d'une demi-octave (transposée de 2 octaves, la clochette devenait molle et longue).
save(os.path.join(out, "sfx_lum_mid.wav"), bell(440, 0.5))
save(os.path.join(out, "sfx_lum_low.wav"), bell(220, 0.6))
save(os.path.join(out, "sfx_enemy_note_low.wav"), pluck(110, 0.36))
# Timbre chiptune (29/11, « que le son s'intègre dans la musique ») pour les morceaux 8-bit (chart `sfx: chip`) : la
# pièce en onde pulse à 25 % (le son d'une voix de console), adoucie d'un filtre ; l'ennemi en onde triangle, la basse
# des consoles. Mêmes hauteurs que la kalimba et la note pincée : le jeu choisit la plus proche (ActionSfx.Pick).
def chip_pulse(f, dur=0.22):
    n = int(SR * dur)
    out, lp = [], 0.0
    for i in range(n):
        t = i / SR
        ph = (f * t) % 1.0
        raw = 1.0 if ph < 0.25 else -0.35
        lp += 0.35 * (raw - lp)
        out.append(lp * min(1.0, t / 0.002) * math.exp(-t * 11))
    return out
def chip_triangle(f, dur=0.3):
    n = int(SR * dur)
    out = []
    for i in range(n):
        t = i / SR
        ph = (f * t) % 1.0
        tri = 4 * ph - 1 if ph < 0.5 else 3 - 4 * ph
        out.append(tri * min(1.0, t / 0.002) * math.exp(-t * 8))
    return out
save(os.path.join(out, "sfx_lum_chip.wav"), chip_pulse(880))
save(os.path.join(out, "sfx_lum_chip_mid.wav"), chip_pulse(440, 0.26))
save(os.path.join(out, "sfx_lum_chip_low.wav"), chip_pulse(220, 0.3))
save(os.path.join(out, "sfx_enemy_note_chip.wav"), chip_triangle(440))
save(os.path.join(out, "sfx_enemy_note_chip_low.wav"), chip_triangle(110, 0.36))
print("ok")

# Pièces du niveau 4, la Forge (01/12 : « des coups de guitare pour les pièces ») : un accord de puissance saturé, court
# (fondamentale, quinte, octave ; corde pincée de Karplus-Strong, puis saturation douce et sourdine de paume), en trois
# hauteurs comme la clochette (880, 440, 220 Hz), transposé par le jeu sur la note de la pièce. Chargé par le jeu depuis
# Resources/Sfx (ActionSfx, timbre « guitar » de la chart) : pas de changement de scène. Générateur de bruit à part.
krng = random.Random(41)


def pluck(f, dur, damp=0.996):
    n = int(SR * dur)
    period = max(2, int(round(SR / f)))
    buf = [krng.random() * 2 - 1 for _ in range(period)]
    out = []
    for i in range(n):
        j = i % period
        v = buf[j]
        out.append(v)
        buf[j] = damp * 0.5 * (v + buf[(j + 1) % period])
    return out


def power_chord(f, dur=0.32):
    parts = [pluck(f, dur), [0.8 * x for x in pluck(f * 1.4983, dur)], [0.55 * x for x in pluck(f * 2, dur, 0.994)]]
    raw = mix(*parts)
    n = len(raw)
    return [math.tanh(2.6 * x) * math.exp(-7.5 * i / SR) * min(1.0, i / (SR * 0.002)) for i, x in enumerate(raw)]


res = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "game", "Assets", "_Project", "Resources", "Sfx")
os.makedirs(res, exist_ok=True)
save(os.path.join(res, "sfx_lum_guitar.wav"), power_chord(880))
save(os.path.join(res, "sfx_lum_guitar_mid.wav"), power_chord(440))
save(os.path.join(res, "sfx_lum_guitar_low.wav"), power_chord(220))

# Fin du niveau 9 (01/12, « le son doit être en conséquence ») : la lame qui tranche l'écran, puis l'impact. Chargés par
# le jeu depuis Resources/Sfx (FX/ScreenSlash). Générateur de bruit à part : les autres sons ne changent pas.
frng = random.Random(53)


def fnoise(dur, decay, lp=0.5):
    out, prev = [], 0.0
    for i in range(int(dur * SR)):
        prev = prev + lp * ((frng.random() * 2 - 1) - prev)
        out.append(prev * math.exp(-i / SR * decay))
    return out


def ring(freqs, dur, decay):
    """Partiels inharmoniques d'une lame frappée (« shing »)."""
    n = int(SR * dur)
    return [sum(a * math.sin(2 * math.pi * f * i / SR) for f, a in freqs) * math.exp(-decay * i / SR) * min(1.0, i / (SR * 0.003))
            for i in range(n)]


whoosh = fnoise(0.35, 6, 0.6)
whoosh = [x * min(1.0, i / (SR * 0.18)) for i, x in enumerate(whoosh)]          # le souffle de la lame qui arrive
blade = ring([(2350, 0.6), (3720, 0.4), (5130, 0.3), (6980, 0.15)], 1.1, 3.2)
save(os.path.join(res, "sfx_finale_slash.wav"), mix(whoosh, [0.0] * int(SR * 0.16) + [0.7 * x for x in blade]))
boom = mix(sweep(95, 32, 1.0, 4, lambda ph: math.sin(ph) + 0.4 * math.sin(2 * ph)),
           [0.8 * x for x in fnoise(0.5, 7, 0.25)], [0.5 * x for x in fnoise(0.03, 120, 0.95)])
save(os.path.join(res, "sfx_finale_boom.wav"), boom)
