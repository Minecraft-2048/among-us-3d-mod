"""Images du décor habituel (toutes les cartes) : cloison des murs et dalles du plafond. Dessinées ici, aucune image du jeu.

    python cloison.py <dossier de sortie>

cloison.jpg, de bas en haut : un panneau (moitié basse), trois lames (quart suivant), métal uni (dernier quart). L'image se
répète en largeur seulement. Voir src/WallSystem.Decor.cs.
"""
import os
import sys

import numpy as np
from PIL import Image

import matieres


def clair(a):
    """Éclaircit au maximum : à l'écran, une couleur ne peut pas dépasser celle de l'image."""
    g = 1 / np.percentile(a, 98.5)
    return np.clip(a * min(g, 1.5), 0, 1)


def reduire(a, w, h):
    return np.asarray(Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)).resize((w, h), Image.LANCZOS)) / 255.0


def ecrire(a, chemin):
    Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)).save(chemin, quality=90, subsampling=0)
    print(chemin, os.path.getsize(chemin) // 1024, "Ko")


if __name__ == "__main__":
    d = sys.argv[1]
    os.makedirs(d, exist_ok=True)
    f = lambda n: matieres.IMAGES[n][0]()
    haut = np.concatenate([reduire(clair(f("metal")), 1024, 512), reduire(clair(f("lames")), 1024, 512), reduire(clair(f("panneau")), 1024, 1024)])
    ecrire(haut, os.path.join(d, "cloison.jpg"))
    ecrire(reduire(clair(f("caisson")), 1024, 1024), os.path.join(d, "plafond.jpg"))
