#!/usr/bin/env python3
"""Produit l'instance statique de Material Symbols Rounded pour MAUI.

La police variable officielle (15,2 Mo, axes FILL, GRAD, opsz, wght) est figée aux réglages par défaut de la
charte : FILL=0, wght=400, GRAD=0, opsz=24. Le résultat remplace fonts/maui/MaterialSymbolsRounded.ttf.

Usage :
    python -I scripts/material-symbols-instance.py <police-variable-source.ttf> <sortie.ttf>

Prérequis : pip install -r scripts/requirements.txt (dans un environnement virtuel).
La source est vérifiée par somme SHA-256 ; la provenance est décrite dans README.md.
"""
import hashlib
import sys

from fontTools.ttLib import TTFont
from fontTools.varLib import instancer

# Source : google/material-design-icons, commit 10ecc14790612ca8fd164e3f4ffe9c16fc50d5b7,
# variablefont/MaterialSymbolsRounded[FILL,GRAD,opsz,wght].ttf (15 235 612 octets).
SOURCE_SHA256 = "7e74e36533ccee12c2b81e75bfcf3ccf123d3bb7e7e46d65d94445f23db0c97c"

# Réglages par défaut de la charte.
AXES = {"FILL": 0, "wght": 400, "GRAD": 0, "opsz": 24}


def sha256_of(path):
    """Calcule la somme SHA-256 d'un fichier."""
    digest = hashlib.sha256()
    with open(path, "rb") as handle:
        for chunk in iter(lambda: handle.read(1 << 20), b""):
            digest.update(chunk)
    return digest.hexdigest()


def main(argv):
    if len(argv) != 3:
        print("Usage: material-symbols-instance.py <source-variable.ttf> <output.ttf>", file=sys.stderr)
        return 2
    source, output = argv[1], argv[2]

    actual = sha256_of(source)
    if actual != SOURCE_SHA256:
        print(f"Source checksum mismatch: expected {SOURCE_SHA256}, got {actual}", file=sys.stderr)
        return 1

    font = TTFont(source)
    # updateFontNames renomme la famille d'après les valeurs d'axes (peut être indisponible selon la police).
    try:
        instance = instancer.instantiateVariableFont(font, AXES, inplace=False, updateFontNames=True)
    except Exception as error:  # noqa: BLE001 - repli documenté : STAT absent ou incomplet
        print(f"updateFontNames unavailable ({error}); instancing without renaming")
        font = TTFont(source)
        instance = instancer.instantiateVariableFont(font, AXES, inplace=False)

    instance.save(output)
    print(f"Wrote {output} ({sha256_of(output)})")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
