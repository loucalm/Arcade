#!/usr/bin/env python3
"""Les notes qui sonnent dans un morceau, double-croche par double-croche (chromagramme, JSON à côté de la carte).

Retour du 29/11 : « le bruit des pièces ne joue pas dans la musique, ça sonne archi faux ». Les pièces prenaient la
« mélodie » de `analyse-song.py` (la fréquence la plus forte de la bande 400-2000 Hz : souvent une harmonique ou
l'accompagnement) ; mesuré sur l'audio, à la Forge, aux Échos et au Givre, 1 pièce sur 4 seulement jouait une note
qui sonnait à ce moment. Ici, pour chaque double-croche : l'énergie des 12 classes de hauteur (do … si), normalisée
0…1, sur la partie harmonique du morceau (percussions retirées), et son volume (`loud`, 0…1 : 1 = le 90e centile du
morceau), et la **rugosité** que chaque note ajouterait (`rough`, MIDI 36 à 100, 0…99) : modèle de Plomp-Levelt /
Sethares sur les pics réels du spectre (mélodie comprise) pendant le demi-temps qui suit, avec un son à 6 harmoniques.
Une note de l'accord peut frotter avec la mélodie qui passe à côté : c'est ce qui faisait « ressortir » des pièces
(retour du 29/11). Le générateur en tire l'accord, la note la plus douce et le volume de chaque pièce
(`levelgen/engine.py`, `harmonize`).

Dépendances : numpy, librosa, soundfile (tools/requirements.txt). Le générateur ne lit que le JSON.
Usage : python3 tools/chroma-song.py <audio> tools/data/<niveau>_chroma.json --bpm 125 --offset 0.052 --beats 236
"""
import argparse
import json

import numpy as np

ROUGH_MIDI = np.arange(36, 101)        # notes évaluées (do 65 Hz … mi 2,6 kHz)
_K = np.arange(1, 7)                   # harmoniques du son de référence (amplitude 1/k)


def rough_table(S, f, fps, spb, offset, n16, npk=24):
    """Rugosité ajoutée par chaque note de ROUGH_MIDI, pour chaque double-croche (fenêtre d'un demi-temps)."""
    band = (f > 60) & (f < 5000)
    cf = 440.0 * 2 ** ((ROUGH_MIDI[:, None] - 69) / 12.0) * _K[None, :]
    ca = np.repeat((1.0 / _K)[None, :], len(ROUGH_MIDI), 0)
    out = []
    for k in range(n16):
        t = offset + k * 0.25 * spb
        i0, i1 = int(t * fps), int((t + 0.5 * spb) * fps) + 1
        spec = S[:, i0:i1].mean(axis=1) * band if i0 < S.shape[1] else np.zeros(len(f))
        pk = np.where((spec[1:-1] > spec[:-2]) & (spec[1:-1] >= spec[2:]))[0] + 1
        pk = pk[np.argsort(-spec[pk])][:npk]
        if len(pk) == 0 or spec[pk].max() <= 0:
            out.append(np.zeros(len(ROUGH_MIDI)))
            continue
        pf, pa = f[pk], spec[pk] / spec[pk].max()
        f1 = np.minimum(cf[:, :, None], pf[None, None, :])
        f2 = np.maximum(cf[:, :, None], pf[None, None, :])
        s = 0.24 / (0.0207 * f1 + 18.96)
        d = np.exp(-3.5 * s * (f2 - f1)) - np.exp(-5.75 * s * (f2 - f1))
        out.append((ca[:, :, None] * pa[None, None, :] * d).sum(axis=(1, 2)))
    R = np.array(out)
    top = float(np.percentile(R, 99)) or 1.0
    return [[int(min(99, round(v / top * 99))) for v in row] for row in R]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("audio")
    ap.add_argument("out")
    ap.add_argument("--bpm", type=float, required=True)
    ap.add_argument("--offset", type=float, required=True)
    ap.add_argument("--beats", type=int, required=True)
    args = ap.parse_args()

    import librosa
    y, sr = librosa.load(args.audio, sr=22050, mono=True)
    harm = librosa.effects.harmonic(y, margin=3.0)            # sans les percussions : elles brouillent les hauteurs
    hop = 256
    C = librosa.feature.chroma_cqt(y=harm, sr=sr, hop_length=hop)
    rms = librosa.feature.rms(y=y, hop_length=hop)[0]           # volume du morceau entier (les pièces le suivent)
    S = np.abs(librosa.stft(harm, n_fft=4096, hop_length=hop))
    rough = rough_table(S, librosa.fft_frequencies(sr=sr, n_fft=4096), sr / hop, 60.0 / args.bpm, args.offset,
                        args.beats * 4)
    fps = sr / hop
    spb = 60.0 / args.bpm
    out, loud = [], []
    ref = float(np.percentile(rms, 90)) or 1.0                    # « fort » = le 90e centile du morceau
    for k in range(args.beats * 4):
        t = args.offset + k * 0.25 * spb
        i0, i1 = int(t * fps), int((t + 0.25 * spb) * fps) + 1
        if i0 >= C.shape[1]:
            out.append([0.0] * 12)
            loud.append(0.0)
            continue
        v = C[:, i0:i1].mean(axis=1)
        top = float(v.max()) or 1.0
        out.append([round(float(x / top), 2) for x in v])
        loud.append(round(min(1.0, float(rms[i0:i1].mean()) / ref), 2))
    with open(args.out, "w", encoding="utf-8") as f:
        json.dump({"bpm": args.bpm, "offset": args.offset, "step": 0.25, "chroma": out, "loud": loud,
                   "rough_midi0": int(ROUGH_MIDI[0]), "rough": rough}, f, separators=(",", ":"))
    print(f"{len(out)} doubles-croches → {args.out}")


if __name__ == "__main__":
    main()
