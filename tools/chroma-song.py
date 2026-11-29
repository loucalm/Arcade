#!/usr/bin/env python3
"""Les notes qui sonnent dans un morceau, double-croche par double-croche (chromagramme, JSON à côté de la carte).

Retour du 29/11 : « le bruit des pièces ne joue pas dans la musique, ça sonne archi faux ». Les pièces prenaient la
« mélodie » de `analyse-song.py` (la fréquence la plus forte de la bande 400-2000 Hz : souvent une harmonique ou
l'accompagnement) ; mesuré sur l'audio, à la Forge, aux Échos et au Givre, 1 pièce sur 4 seulement jouait une note
qui sonnait à ce moment. Ici, pour chaque double-croche : l'énergie des 12 classes de hauteur (do … si), normalisée
0…1, sur la partie harmonique du morceau (percussions retirées). Le générateur en tire l'accord qui sonne au temps de
chaque pièce (`levelgen/engine.py`, `harmonize`).

Dépendances : numpy, librosa, soundfile (tools/requirements.txt). Le générateur ne lit que le JSON.
Usage : python3 tools/chroma-song.py <audio> tools/data/<niveau>_chroma.json --bpm 125 --offset 0.052 --beats 236
"""
import argparse
import json

import numpy as np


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
    fps = sr / hop
    spb = 60.0 / args.bpm
    out = []
    for k in range(args.beats * 4):
        t = args.offset + k * 0.25 * spb
        i0, i1 = int(t * fps), int((t + 0.25 * spb) * fps) + 1
        if i0 >= C.shape[1]:
            out.append([0.0] * 12)
            continue
        v = C[:, i0:i1].mean(axis=1)
        top = float(v.max()) or 1.0
        out.append([round(float(x / top), 2) for x in v])
    with open(args.out, "w", encoding="utf-8") as f:
        json.dump({"bpm": args.bpm, "offset": args.offset, "step": 0.25, "chroma": out}, f, separators=(",", ":"))
    print(f"{len(out)} doubles-croches → {args.out}")


if __name__ == "__main__":
    main()
