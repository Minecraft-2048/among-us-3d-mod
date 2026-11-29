"""Polus : corrections des formes 3D (comme mesures_skeld.py et mesures_mira.py), calculées à partir de points relevés
dans le dessin de la carte. Écrit blender/cartes/polus.json.

    python blender/cartes/mesures_polus.py

Au pied de la rampe du vaisseau d'arrivée, deux tas de caisses (et deux bidons à gauche) étaient montés en murs de 2,0
à partir de leurs collisions (« Collider »), de leurs formes d'ombre (« Shadow ») et de la limite de la zone jouable
(« Walls ») qui passe en biais sous les caisses. Ces murs sont retirés là (les collisions du jeu restent, invisibles ; le
bord de la rampe reste) et remplacés par des volumes peints avec le vrai dessin : caisses de biais décrites par leurs
coins dessinés (bas : gauche, avant, droite ; haut : gauche, avant, droite, fond), bidons en cylindres (couvercle et pied
en ellipses). Les coins du bas relevés tombent sur les contours des collisions du jeu (à 1 ou 2 cm près). Hauteur 3D =
hauteur dessinée (k = 1, comme le dessus des caisses, dessiné aussi profond que leur pied). Rien n'est redessiné : le mod
peint ces faces avec le dessin de la carte du jeu de chaque joueur.
"""
import io
import json
import os
import sys

ICI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, ICI)  # lancé avec python -I : le dossier du script n'est pas cherché d'office
from mesures_skeld import caisse, cylindre, pts, r3, sol_propre  # noqa: E402,F401
FICHIER = os.path.join(ICI, "polus.json")

C_CAISSE = [0.24, 0.36, 0.34]  # vert des caisses (médiane relevée sur leurs faces)
C_BIDON = [0.28, 0.41, 0.48]   # bleu des bidons
C_ROCHER = [0.38, 0.32, 0.43]  # gris violet du gros rocher

# Le sol dehors est fait d'aplats : violet clair, et violet foncé dans l'ombre du vaisseau (limite vers y -6,9). Les
# morceaux de sol « couleur_de » prennent la couleur d'un de ces points (unis sur 7 x 7 pixels) : bords nets, sans fondu.
VIOLET_CLAIR = (24.40, -13.85)
VIOLET_OMBRE = (12.27, -6.75)


def sol_uni(nom, zone, point):
    return {"type": "sol", "nom": nom, "zone": pts(zone), "couleur_de": [r3(point[0]), r3(point[1])]}


def interpole(table, x):
    """Valeur en x d'une ligne brisée [(x, y), ...] (x croissants), prolongée à plat aux bouts."""
    if x <= table[0][0]:
        return table[0][1]
    for (xa, ya), (xb, yb) in zip(table, table[1:]):
        if x <= xb:
            return ya + (yb - ya) * (x - xa) / (xb - xa)
    return table[-1][1]


def complet(prisme):
    """Peint avec la carte entière."""
    d = prisme if isinstance(prisme, dict) else prisme.json
    d["dessin"] = "complet"
    return d


def tas_rampe_ouest():
    """Tas à gauche de la rampe : trois caisses (devant, milieu, fond) et deux bidons (fond à gauche, devant à droite)."""
    return [
        {"type": "retirer", "nom": "Vaisseau : murs du tas de caisses à gauche de la rampe",
         # s'arrête avant le bord de la rampe (x 14,24) et avant le muret de la limite à l'ouest (x 11,81) ; monte jusqu'au
         # haut de la forme d'ombre, derrière la caisse du fond (y -6,00)
         "zone": pts([(12.18, -8.10), (14.12, -8.10), (14.12, -5.95), (12.18, -5.95)]), "marge": 0.0,
         "collisions": ["Collider", "Shadow", "Walls"]},
        complet(caisse("Vaisseau : caisse de devant (tas de gauche)", (12.339, -7.684), (12.669, -8.014), (13.259, -7.806),
                       (12.339, -7.110), (12.669, -7.441), (13.259, -7.215), (12.929, -6.885), 1.0, C_CAISSE)),
        complet(caisse("Vaisseau : caisse du milieu (tas de gauche)", (12.999, -7.353), (13.346, -7.684), (13.936, -7.458),
                       (12.999, -6.780), (13.346, -7.111), (13.936, -6.885), (13.589, -6.554), 1.0, C_CAISSE)),
        # caisse du fond : son bas est caché par la caisse du milieu (même hauteur que les autres)
        complet(caisse("Vaisseau : caisse du fond (tas de gauche)", (12.808, -6.833), (13.120, -7.198), (13.728, -6.938),
                       (12.808, -6.260), (13.120, -6.625), (13.728, -6.365), (13.400, -6.020), 1.0, C_CAISSE)),
        # bidons : couvercle dessiné (ellipse), pied 0,551 plus bas ; le bidon de devant est reculé jusqu'au contour de
        # sa collision (y -7,96 devant lui)
        complet(cylindre("Vaisseau : bidon du fond (tas de gauche)", 12.700, -7.185, 0.235, -7.185, -6.634, 0.130, 1.0,
                         C_BIDON)),
        complet(cylindre("Vaisseau : bidon de devant (tas de gauche)", 13.7625, -7.750, 0.243, -7.804, -7.256, 0.134, 1.0,
                         C_BIDON)),
        # le dessin des dessus et des couvercles, resté au sol derrière les volumes : sol d'aplats, coupé à la limite du
        # violet clair et de l'ombre du vaisseau (y -6,93 de chaque côté du tas)
        sol_uni("Vaisseau : sol derrière le tas de gauche (ombre)",
                [(13.97, -6.93), (13.97, -6.87), (13.76, -6.66), (13.76, -6.34), (13.47, -6.06), (13.22, -6.06),
                 (12.78, -6.24), (12.78, -6.49), (12.55, -6.49), (12.435, -6.60), (12.435, -6.93)], VIOLET_OMBRE),
        sol_uni("Vaisseau : sol derrière le tas de gauche",
                [(12.31, -7.64), (12.67, -7.97), (13.26, -7.77), (13.36, -7.66), (13.53, -7.78), (13.76, -7.90),
                 (13.99, -7.78), (14.035, -7.68), (14.035, -7.24), (13.97, -7.12), (13.97, -6.93), (12.435, -6.93),
                 (12.435, -7.05), (12.31, -7.09)], VIOLET_CLAIR),
    ]


def tas_rampe_est():
    """Tas à droite de la rampe : trois caisses (fond, droite, devant enneigée)."""
    return [
        {"type": "retirer", "nom": "Vaisseau : murs du tas de caisses à droite de la rampe",
         # s'arrête après le bord de la rampe (x 19,20) et avant le muret de la limite à l'est (x 21,48)
         "zone": pts([(19.22, -8.45), (21.40, -8.45), (21.40, -6.15), (19.22, -6.15)]), "marge": 0.0,
         "collisions": ["Collider", "Shadow", "Walls"]},
        complet(caisse("Vaisseau : caisse du fond (tas de droite)", (19.664, -7.020), (20.210, -7.229), (20.574, -6.916),
                       (19.664, -6.447), (20.210, -6.656), (20.574, -6.343), (20.028, -6.134), 1.0, C_CAISSE)),
        complet(caisse("Vaisseau : caisse de droite (tas de droite)", (20.181, -7.558), (20.765, -7.790), (21.112, -7.472),
                       (20.181, -6.985), (20.765, -7.217), (21.112, -6.899), (20.528, -6.667), 1.0, C_CAISSE)),
        complet(caisse("Vaisseau : caisse enneigée de devant (tas de droite)", (19.247, -8.114), (19.844, -8.322),
                       (20.181, -8.003), (19.247, -7.541), (19.844, -7.749), (20.181, -7.430), (19.584, -7.222), 1.0,
                       C_CAISSE)),
        # ici la limite de l'ombre remonte vers la rampe : de y -6,64 (x 19,6) à -6,93 (x 21,18), suivie en ligne droite
        sol_uni("Vaisseau : sol derrière le tas de droite (ombre)",
                [(21.18, -6.93), (21.18, -6.84), (20.62, -6.62), (20.62, -6.31), (20.03, -6.10), (19.60, -6.40),
                 (19.607, -6.642)], VIOLET_OMBRE),
        sol_uni("Vaisseau : sol derrière le tas de droite",
                [(19.217, -8.074), (19.844, -8.282), (20.181, -7.963), (20.181, -7.60), (20.765, -7.75), (21.10, -7.44),
                 (21.18, -7.30), (21.18, -6.93), (19.607, -6.642), (19.62, -7.08), (19.55, -7.17), (19.21, -7.46)],
                VIOLET_CLAIR),
    ]


def rampe():
    """Rampe du vaisseau : ses deux bords (limite « Walls ») étaient des murs de 2,0, comme un couloir qui cachait les
    tas de caisses ; le dessin ne montre que le bord de la rampe. Retirés du pied de la rampe jusqu'à y -6,30 (la coque
    du vaisseau, au-dessus, garde ses murs). La collision du jeu reste : on ne descend toujours pas par les côtés."""
    return [
        {"type": "retirer", "nom": "Vaisseau : mur du bord ouest de la rampe",
         "zone": pts([(14.15, -8.05), (14.50, -8.05), (14.50, -6.30), (14.15, -6.30)]), "marge": 0.0,
         "collisions": ["Walls"]},
        {"type": "retirer", "nom": "Vaisseau : mur du bord est de la rampe",
         "zone": pts([(18.85, -8.05), (19.21, -8.05), (19.21, -6.30), (18.85, -6.30)]), "marge": 0.0,
         "collisions": ["Walls"]},
    ]


# Gros rocher au sud-est du milieu : pied le long de sa collision, haut de sa silhouette dessinée (relevé par colonnes)
ROCHER_PIED = [(24.55, -13.75), (25.25, -14.08), (26.05, -13.98), (26.70, -14.05), (27.50, -13.97), (28.30, -13.90)]
ROCHER_HAUT = [(24.65, -13.76), (24.85, -13.47), (24.95, -13.24), (25.05, -13.18), (25.15, -13.01), (25.25, -12.91),
               (25.35, -12.72), (25.45, -12.55), (25.55, -12.47), (25.65, -12.41), (25.75, -12.39), (25.85, -12.37),
               (25.95, -12.41), (26.05, -12.47), (26.15, -12.51), (26.25, -12.53), (26.35, -12.55), (26.45, -12.575),
               (26.75, -12.55), (26.95, -12.53), (27.05, -12.575), (27.15, -12.64), (27.25, -12.78), (27.35, -12.97),
               (27.45, -13.14), (27.55, -13.26), (27.75, -13.28), (27.95, -13.28), (28.05, -13.30), (28.15, -13.35),
               (28.25, -13.60), (28.35, -13.85)]
ROCHER_PROFONDEUR = 0.35  # le pied reste dans la bande de sa collision


def tranche_de_rocher(nom, xs, h):
    """Tranche du rocher, de hauteur h : pied le long de sa collision ; la face avant montre le dessin du pied jusqu'à
    h plus haut (ou presque jusqu'au haut de la silhouette si elle est plus basse), le dessus montre le reste jusqu'au
    haut de la silhouette (les sommets enneigés)."""
    pied = [(x, interpole(ROCHER_PIED, x)) for x in xs]
    fond = [(x, y + ROCHER_PROFONDEUR) for x, y in reversed(pied)]
    bas = pied + fond
    haut = [(x, min(y + h, interpole(ROCHER_HAUT, x) - 0.06)) for x, y in pied]
    haut += [(x, interpole(ROCHER_HAUT, x)) for x, _ in fond]
    return {"type": "prisme", "nom": nom, "sol": pts(pied + fond), "base": 0.0, "hauteur": r3(h),
            "dessin_bas": pts(bas), "dessin_haut": pts(haut), "cotes": C_ROCHER, "dessin": "complet"}


def rocher():
    """Gros rocher (« bigRock », doublé d'un « Collider », et sa forme d'ombre « Shadow ») : un mur de 2,0 au ras de son
    pied, avec un dessus plat à 2,0, devant le rocher resté dessiné à plat. Remplacé par cinq tranches de hauteurs qui
    suivent sa silhouette (0,40 aux bouts, 1,25 au milieu) ; ses pointes basses aux deux bouts restent dessinées au sol.
    Le haut du rocher resté au sol derrière les tranches est recouvert de violet clair."""
    xs_pied = [24.80, 25.00, 25.25, 25.40, 26.05, 26.70, 27.20, 27.50, 27.85, 28.25]
    zone_sol = [(x, interpole(ROCHER_PIED, x) + ROCHER_PROFONDEUR - 0.04) for x in xs_pied]
    zone_sol += [(x, y + 0.05) for x, y in reversed(ROCHER_HAUT) if 24.80 <= x <= 28.25]
    zone_sol += [(24.80, interpole(ROCHER_HAUT, 24.80) + 0.05)]
    return [
        {"type": "retirer", "nom": "Rocher : mur de 2 m à son pied",
         "zone": pts([(24.45, -14.20), (28.50, -14.20), (28.50, -13.20), (24.45, -13.20)]), "marge": 0.0,
         "collisions": ["bigRock", "Collider", "Shadow"]},
        tranche_de_rocher("Rocher : bout ouest", [24.80, 25.00], 0.40),
        tranche_de_rocher("Rocher : pente ouest", [25.00, 25.25, 25.40], 0.95),
        tranche_de_rocher("Rocher : milieu", [25.40, 25.85, 26.05, 26.30, 26.70, 27.20], 1.25),
        tranche_de_rocher("Rocher : pente est", [27.20, 27.50], 0.85),
        tranche_de_rocher("Rocher : bout est", [27.50, 27.85, 28.25], 0.55),
        sol_uni("Rocher : sol derrière lui", zone_sol, VIOLET_CLAIR),
    ]


def main():
    corrections = tas_rampe_ouest() + tas_rampe_est() + rampe() + rocher()
    donnees = {
        "carte": "Polus",
        "note": ("Corrections des formes 3D de Polus. Les contours des collisions du jeu restent (invisibles) ; à leur "
                 "place, des volumes peints (« prisme ») avec le vrai dessin de la carte, et du sol propre sur le dessin "
                 "resté au sol. Calculées par mesures_polus.py. Unités du monde : x est, y nord. Appliquées par le mod "
                 "(réglage CorrectionsDesCartes)."),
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
    print("POLUS|%d corrections" % len(corrections))


if __name__ == "__main__":
    main()
