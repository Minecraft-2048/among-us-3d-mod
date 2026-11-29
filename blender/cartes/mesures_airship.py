"""The Airship : corrections des formes 3D (comme mesures_skeld.py, mesures_mira.py et mesures_polus.py), calculées à
partir de points relevés dans le dessin de la carte. Écrit blender/cartes/airship.json.

    python blender/cartes/mesures_airship.py

Rien n'est redessiné : le mod peint ces faces avec le dessin de la carte du jeu de chaque joueur.
"""
import io
import json
import os
import sys

ICI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, ICI)  # lancé avec python -I : le dossier du script n'est pas cherché d'office
from mesures_skeld import caisse, pts, r3  # noqa: E402,F401
FICHIER = os.path.join(ICI, "airship.json")

C_OR = [0.80, 0.55, 0.13]  # côtés du tas d'or (un peu plus sombres que son dessin)


def interpole(table, x):
    """Valeur en x d'une ligne brisée [(x, y), ...] (x croissants), prolongée à plat aux bouts."""
    if x <= table[0][0]:
        return table[0][1]
    for (xa, ya), (xb, yb) in zip(table, table[1:]):
        if x <= xb:
            return ya + (yb - ya) * (x - xa) / (xb - xa)
    return table[-1][1]


def etage(nom, sol, base, h, cotes):
    """Volume « projeté » : chaque sommet (x, y, z) reçoit le point du dessin (x, y + z), là où le dessin du jeu le
    montre (le jeu dessine la hauteur vers le nord). Des étages posés ainsi les uns sur les autres refont exactement le
    dessin vu de face, et gardent un relief vu d'ailleurs."""
    return {"type": "prisme", "nom": nom, "sol": pts(sol), "base": r3(base), "hauteur": r3(h),
            "dessin_bas": pts([(x, y + base) for x, y in sol]),
            "dessin_haut": pts([(x, y + base + h) for x, y in sol]),
            "cotes": cotes, "dessin": "complet"}


# Tas d'or de la chambre forte : pied le long de sa collision, haut de sa silhouette dessinée (relevé par colonnes)
OR_PIED = [(-11.85, 9.25), (-11.725, 9.11), (-11.52, 9.00), (-9.89, 9.00), (-9.725, 9.23), (-9.39, 9.47), (-9.30, 9.55)]
OR_HAUT = [(-11.85, 10.00), (-11.70, 10.32), (-11.60, 10.41), (-11.50, 10.55), (-11.40, 10.72), (-11.30, 10.91),
           (-11.20, 11.16), (-11.10, 11.28), (-11.00, 11.49), (-10.90, 11.62), (-10.80, 11.70), (-10.70, 11.74),
           (-10.60, 11.76), (-10.50, 11.76), (-10.40, 11.74), (-10.30, 11.64), (-10.20, 11.60), (-10.10, 11.60),
           (-10.00, 11.57), (-9.90, 11.55), (-9.80, 11.53), (-9.70, 11.55), (-9.60, 11.55), (-9.50, 11.57),
           (-9.40, 11.45), (-9.30, 11.35)]


def fond_d_etage(xs, z):
    """Bord du fond d'un étage dont le dessus est à la hauteur z : son dessus montre le dessin jusqu'au haut de la
    silhouette, pas au-delà (le fond du dessus est en y = haut(x) - z)."""
    return [(x, interpole(OR_HAUT, x) - z) for x in xs]


def tas_d_or():
    """Chambre forte : le tas d'or était un bloc de 2,0 (collision « Collider », forme d'ombre « Shadow » : mur de vision
    et couvercle peint) dont le dessin n'était peint que sur le bas de la face avant et sur le couvercle. Remplacé par un
    monticule en trois étages projetés (0,55 ; 1,10 ; 1,40), dans le contour de sa collision : vu de face, il refait
    le dessin ; le haut de chaque étage s'arrête là où le dessin du tas s'arrête."""
    xs1 = [-9.30, -9.50, -9.80, -10.10, -10.30, -10.50, -10.70, -10.90, -11.10, -11.30, -11.50, -11.70, -11.85]
    t1 = OR_PIED + fond_d_etage(xs1, 0.55)
    t2 = [(-11.30, 9.50), (-9.90, 9.50), (-9.70, 9.65), (-9.55, 9.80)] + fond_d_etage(
        [-9.55, -9.70, -9.90, -10.10, -10.30, -10.50, -10.70, -10.90, -11.10, -11.30], 1.10)
    t3 = [(-10.90, 9.95), (-10.20, 9.95)] + fond_d_etage([-10.20, -10.50, -10.70, -10.90], 1.40)
    return [
        {"type": "retirer", "nom": "Chambre forte : bloc de 2 m du tas d'or",
         "zone": pts([(-12.10, 8.90), (-9.20, 8.90), (-9.20, 11.45), (-12.10, 11.45)]), "marge": 0.0,
         "collisions": ["Collider", "Shadow"]},
        etage("Chambre forte : tas d'or (pied)", t1, 0.0, 0.55, C_OR),
        etage("Chambre forte : tas d'or (milieu)", t2, 0.55, 0.55, C_OR),
        etage("Chambre forte : tas d'or (sommet)", t3, 1.10, 0.30, C_OR),
    ]


def soute():
    """Soute : la grande caisse au filet jaune du milieu (collision « Colliders », forme d'ombre « Shadows » : mur de
    vision et couvercle) était un bloc de 2,0 peint seulement sur son bas. Volume de 0,88 : la face avant montre le
    caisson (face sombre et côté droit clair, dessinés en perspective) jusqu'à y 0,36, le dessus montre le haut du
    caisson et du filet jusqu'à 0,77 ; coin avant droit biseauté pour rester dans la collision."""
    sol = [(34.83, -0.50), (36.70, -0.50), (36.93, -0.30), (36.93, 0.45), (34.83, 0.45)]
    return [
        {"type": "retirer", "nom": "Soute : bloc de 2 m de la caisse au filet",
         "zone": pts([(34.55, -0.65), (37.10, -0.65), (37.10, 0.80), (34.55, 0.80)]), "marge": 0.0,
         "collisions": ["Colliders", "Shadows"]},
        {"type": "prisme", "nom": "Soute : caisse au filet", "sol": pts(sol), "base": 0.0, "hauteur": 0.88,
         "dessin_bas": pts([(34.83, -0.52), (36.70, -0.43), (36.93, -0.40), (36.93, 0.45), (34.83, 0.45)]),
         "dessin_haut": pts([(34.83, 0.36), (36.70, 0.43), (36.93, 0.45), (36.93, 0.62), (34.83, 0.77)]),
         "cotes": [0.45, 0.32, 0.18], "dessin": "complet"},
    ]


# Grande pile de caisses sous un filet jaune, contre le mur ouest de la soute : haut de son dessin (le filet), relevé
PILE_HAUT = [(29.66, 1.68), (29.98, 1.61), (30.69, 1.43), (31.29, 1.17), (31.88, 0.96), (32.24, 0.84), (32.48, 0.57),
             (32.60, 0.21), (32.74, -0.38)]


def pile_au_filet():
    """Soute : la grande pile au filet faisait partie du contour des murs de la salle (« Walls ») : murs de 2,0 avec le
    bas de leur face peint, dessus plats, et le contour de sa forme de vision (« Shadows »). Retirés à partir de x 30,0 :
    la lame de vision le long de x 29,98 reste, c'est la face intérieure du mur ouest (dessiné épais jusqu'à x 29,96),
    comme le pilier du bas ; la zone s'arrête aussi avant le mur nord aux casiers (y 1,92). Remplacés par un volume de
    1,25 qui suit sa collision, contre ce mur : la face avant montre les caisses (y -0,97 à 0,28), le dessus montre le
    filet jusqu'au haut du dessin."""
    sol = [(29.98, -0.96), (31.96, -0.98), (32.70, -1.28), (32.70, 0.10), (32.05, 0.76), (31.59, 0.82), (31.13, 0.87),
           (30.97, 1.07), (30.81, 1.26), (30.42, 1.34), (29.98, 1.42)]
    h = 1.25
    haut = []
    for i, (x, y) in enumerate(sol):
        s = interpole(PILE_HAUT, x)
        if i in (0, 1, 2):                # coins de devant : le dessin monte de h, sans dépasser le haut de la pile
            haut.append((x, min(y + h, s - 0.05)))
        else:                             # coins du fond : le haut du dessin
            haut.append((x, s))
    bas = [(x, y - 0.02 if i in (0, 1, 2) else y) for i, (x, y) in enumerate(sol)]
    return [
        {"type": "retirer", "nom": "Soute : murs de 2 m de la pile au filet",
         "zone": pts([(30.00, -1.10), (32.00, -1.10), (32.70, -1.42), (32.95, -1.25), (32.95, 0.10), (32.15, 0.95),
                      (31.10, 1.00), (30.90, 1.40), (30.00, 1.62)]), "marge": 0.0,
         "collisions": ["Walls", "Shadows"]},
        {"type": "prisme", "nom": "Soute : pile de caisses au filet", "sol": pts(sol), "base": 0.0, "hauteur": h,
         "dessin_bas": pts(bas), "dessin_haut": pts(haut), "cotes": [0.45, 0.33, 0.20], "dessin": "complet"},
    ]


# Valises, malle, carton « SHIP Hats », boîte à chapeau et coffre, contre le mur sud de la soute : contour de leur
# collision relevé dans le jeu (lignes GEO du mur « Walls »), qui va jusqu'au haut de leur dessin
VALISES = [(33.691, -4.17), (36.659, -4.17), (36.669, -4.022), (35.609, -3.336), (35.880, -3.101), (36.276, -3.269),
           (36.768, -2.843), (36.774, -2.629), (37.740, -2.600), (37.821, -2.468), (38.270, -2.494), (38.564, -2.177),
           (38.571, -1.835), (37.719, -1.687), (37.593, -1.415), (36.177, -1.443), (36.041, -1.528), (35.520, -1.306),
           (34.131, -2.346), (34.155, -2.921), (33.873, -2.971), (33.644, -3.263), (33.554, -3.505), (33.664, -3.627),
           (33.969, -3.622), (33.980, -3.862), (33.712, -4.075)]


def valises():
    """Soute : les valises étaient des blocs bruns de 2,0 sans dessin vus de la salle (murs « Walls » et forme de vision
    « Shadows » qui suit le haut de leur dessin). Elles sont adossées au mur sud : le dessin ne montre que leurs faces
    tournées vers ce mur, et on les voit de dos. Socle bas (0,50) qui suit leur collision, son dessus peint avec leur
    dessin tel qu'il est vu de dessus ; le coffre jaune (objet « task_safe ») est un volume à part, de biais, de 0,80,
    avec ses faces dessinées (pied reculé de 0,10 pour rester dans la collision)."""
    zone = [(33.70, -4.10), (36.66, -4.10)] + VALISES[2:]
    L, F, R = (35.926, -3.172), (36.297, -3.345), (36.724, -2.946)
    Lh, Fh, Rh, Bh = (35.926, -2.373), (36.297, -2.546), (36.724, -2.165), (36.353, -1.992)
    B = (L[0] + R[0] - F[0], L[1] + R[1] - F[1])
    recul = 0.10
    coffre = {"type": "prisme", "nom": "Soute : coffre jaune",
              "sol": pts([(x, y + recul) for x, y in (L, F, R, B)]), "base": 0.0, "hauteur": 0.80,
              "dessin_bas": pts([L, F, R, B]), "dessin_haut": pts([Lh, Fh, Rh, Bh]),
              "cotes": [0.66, 0.40, 0.14], "dessin": "complet"}
    return [
        {"type": "retirer", "nom": "Soute : blocs de 2 m des valises", "zone": pts(zone), "marge": 0.03,
         "collisions": ["Walls", "Shadows"]},
        {"type": "prisme", "nom": "Soute : socle des valises", "sol": pts(VALISES), "base": 0.0, "hauteur": 0.50,
         "dessin_bas": pts(VALISES), "dessin_haut": pts(VALISES), "cotes": [0.40, 0.29, 0.18], "dessin": "complet"},
        coffre,
    ]


C_RAMBARDE = [0.36, 0.42, 0.47]  # gris-bleu des garde-corps


def rambarde(nom, x0, x1, y0, y1, bas, haut, h=0.35):
    """Garde-corps bas, mince, le long d'un bord : face sud peinte avec le garde-corps dessiné (de « bas » à « haut »),
    dessus peint avec le dessin vu de dessus, autres côtés gris."""
    sol = [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]
    return {"type": "prisme", "nom": nom, "sol": pts(sol), "base": 0.0, "hauteur": r3(h),
            "dessin_bas": pts([(x0, bas), (x1, bas), (x1, y1), (x0, y1)]),
            "dessin_haut": pts([(x0, haut), (x1, haut), (x1, y1), (x0, y1)]),
            "cotes": C_RAMBARDE, "dessin": "complet"}


def palier_gauche():
    """Salle de la plateforme mobile : le palier gauche était fermé par des murs de 2,0 le long de son bord sud et de sa
    passerelle (côtés est et sud), là où le dessin montre des garde-corps et où le jeu ne coupe pas la vue (aucune forme
    de vision : la fosse se voit depuis le palier). Ces murs (« Walls » : murs, faces, dessus, raccords) sont retirés ; les
    murets du bord côté vide (x 5,97) et du bord nord restent, comme le mur ouest et sa porte. À leur place, des
    garde-corps bas (0,35) peints. Le palier droit garde son mur sud : c'est une forme de vision du jeu (LedgeShadow),
    qui cache l'étage du bas depuis le palier."""
    return [
        {"type": "retirer", "nom": "Plateforme : murs de 2 m du bord sud du palier gauche et de sa passerelle",
         "zone": pts([(2.98, 6.10), (4.65, 6.10), (4.65, 7.60), (5.99, 7.60), (5.99, 7.95), (4.40, 7.95),
                      (4.40, 6.35), (2.98, 6.35)]), "marge": 0.0,
         "collisions": ["Walls"], "morceaux": ["AU3D_Mur", "AU3D_Face", "AU3D_DessusMur", "AU3D_Raccord"]},
        # bord sud du palier : garde-corps dessiné de y 7,71 (pied) à 7,99 (main courante)
        rambarde("Plateforme : garde-corps du palier gauche", 4.52, 5.90, 7.72, 7.80, 7.71, 7.99),
        # passerelle, côté sud : de y 6,22 à 6,53
        rambarde("Plateforme : garde-corps sud de la passerelle", 2.93, 4.60, 6.23, 6.31, 6.22, 6.53),
        # passerelle, côté est (tourné vers la fosse : côté gris, dessus peint avec le garde-corps vu de dessus)
        {"type": "prisme", "nom": "Plateforme : garde-corps est de la passerelle",
         "sol": pts([(4.52, 6.31), (4.60, 6.31), (4.60, 7.72), (4.52, 7.72)]), "base": 0.0, "hauteur": 0.35,
         "dessin_bas": pts([(4.52, 6.31), (4.60, 6.31), (4.60, 7.72), (4.52, 7.72)]),
         "dessin_haut": pts([(4.52, 6.31), (4.63, 6.31), (4.63, 7.72), (4.52, 7.72)]),
         "cotes": C_RAMBARDE, "dessin": "complet"},
    ]


def main():
    corrections = tas_d_or() + soute() + pile_au_filet() + valises() + palier_gauche()
    donnees = {
        "carte": "Airship",
        "note": ("Corrections des formes 3D de The Airship. Les contours des collisions du jeu restent (invisibles) ; à "
                 "leur place, des volumes peints (« prisme ») avec le vrai dessin de la carte. Calculées par "
                 "mesures_airship.py. Unités du monde : x est, y nord. Appliquées par le mod (réglage "
                 "CorrectionsDesCartes)."),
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
    print("AIRSHIP|%d corrections" % len(corrections))


if __name__ == "__main__":
    main()
