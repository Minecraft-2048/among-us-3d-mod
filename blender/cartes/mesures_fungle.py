"""The Fungle : corrections des formes 3D (comme mesures_skeld.py et les autres), calculées à partir de points relevés dans
le dessin et dans les collisions du jeu. Écrit blender/cartes/fungle.json.

    python blender/cartes/mesures_fungle.py

Dehors, des objets posés (plaques de métal, rochers, cristaux, champignons lumineux, objets de la plage) étaient montés en
blocs verts de 2,0 à partir de leur collision et de leur forme de vision. Ils deviennent des volumes bas peints avec le
dessin : pied = contour de leur collision, hauteur naturelle, chaque point montre le dessin en bas (x, y) et en haut
(x, y + hauteur) sans dépasser le haut de sa silhouette dessinée (table OBJETS de fungle_objets.py). Dans la réserve,
l'étagère du milieu était une plaque verte de 2,0 : volume peint de 0,90. Le relief de la carte élève les volumes sur le
terrain (le mod pose chaque sommet sur le terrain). Rien n'est redessiné : le mod peint ces faces avec le dessin de la
carte du jeu de chaque joueur.
"""
import io
import json
import os
import sys

ICI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, ICI)  # lancé avec python -I : le dossier du script n'est pas cherché d'office
from mesures_skeld import Conteneur, pts  # noqa: E402,F401
from fungle_objets import OBJETS  # noqa: E402
FICHIER = os.path.join(ICI, "fungle.json")


def complet(prisme):
    d = prisme if isinstance(prisme, dict) else prisme.json
    d["dessin"] = "complet"
    return d


def objets():
    corrections = []
    for nom, h, pied, haut, cotes, vision in OBJETS:
        corrections.append({"type": "retirer", "nom": "Objet : %s (bloc de 2 m)" % nom, "zone": pts(pied), "marge": 0.14,
                            "collisions": [nom] + list(vision)})
        corrections.append({"type": "prisme", "nom": "Objet : %s" % nom, "sol": pts(pied), "base": 0.0, "hauteur": h,
                            "dessin_bas": pts(pied), "dessin_haut": pts(haut), "cotes": cotes, "dessin": "complet"})
    return corrections


def reserve():
    return [
        {"type": "retirer", "nom": "Réserve : plaque de 2 m de l'étagère du milieu",
         # zone en L : bord du haut jusqu'à x 3,50, bord du bas jusqu'à x 2,80 (le mur des bidons commence à x 2,87)
         "zone": pts([(0.10, 4.70), (2.80, 4.70), (2.80, 5.50), (3.50, 5.50), (3.50, 5.95), (0.10, 5.95)]), "marge": 0.0,
         "collisions": ["Walls", "Shadows"]},
        complet(Conteneur("Réserve : étagère du milieu", 0.32, 3.70, 4.84, 5.80, 4.84, 5.74, 5.97, 1.0, [0.30, 0.27, 0.28])),
    ]


def main():
    corrections = reserve() + objets()
    donnees = {
        "carte": "Fungle",
        "note": ("Corrections des formes 3D de The Fungle. Les contours des collisions du jeu restent (invisibles) ; à leur "
                 "place, des volumes peints (« prisme ») avec le vrai dessin de la carte. Calculées par mesures_fungle.py. "
                 "Unités du monde : x est, y nord. Appliquées par le mod (réglage CorrectionsDesCartes)."),
        "corrections": corrections,
    }
    lignes = ["{",
              '  "carte": %s,' % json.dumps(donnees["carte"], ensure_ascii=False),
              '  "note": %s,' % json.dumps(donnees["note"], ensure_ascii=False),
              '  "corrections": [']
    for i, c in enumerate(corrections):
        lignes.append("    " + json.dumps(c, ensure_ascii=False) + ("," if i < len(corrections) - 1 else ""))
    lignes += ["  ]", "}"]
    io.open(FICHIER, "w", encoding="utf-8", newline="\n").write("\n".join(lignes) + "\n")
    print("FUNGLE|%d corrections" % len(corrections))


if __name__ == "__main__":
    main()
