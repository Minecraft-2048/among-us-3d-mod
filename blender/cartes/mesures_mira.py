"""MIRA HQ : corrections des formes 3D (comme mesures_skeld.py), calculées à partir de points relevés dans le dessin de
la carte. Écrit blender/cartes/mira.json.

    python blender/cartes/mesures_mira.py

Réserve : les étagères (rangée du mur nord, meuble du milieu) et le grand carton étaient montés en murs de 2,0 de haut à
partir de leurs collisions (plaques grises). Ces murs sont retirés (les collisions du jeu restent, invisibles) et
remplacés par des volumes peints avec le vrai dessin (face avant et dessus dessinés, côtés jamais dessinés d'une couleur
unie) ; le dessin resté au sol derrière eux est recouvert de sol propre (damier de 0,4167, répété tous les 0,8333).
Rien n'est redessiné : le mod peint ces faces avec le dessin de la carte du jeu de chaque joueur.
"""
import io
import json
import os
import sys

ICI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, ICI)  # lancé avec python -I : le dossier du script n'est pas cherché d'office
from mesures_skeld import Conteneur, caisse, pts, r3, sol_propre  # noqa: E402
FICHIER = os.path.join(ICI, "mira.json")

DAMIER = 0.8333  # pas du damier du sol de la réserve (deux carreaux de 20 pixels)
C_METAL = [0.21, 0.23, 0.27]
C_CARTON = [0.55, 0.48, 0.40]


C_BLEU_VERT = [0.22, 0.38, 0.38]
C_BLEU_FONCE = [0.17, 0.29, 0.32]


def complet(prisme):
    """Peint avec la carte entière (les étagères et les cartons peuvent être des dessins à part du sol)."""
    d = prisme if isinstance(prisme, dict) else prisme.json
    d["dessin"] = "complet"
    return d


def caisse_posee(nom, L, F, R, Lh, Fh, Rh, Bh, base, cotes):
    """Caisse de biais posée sur une autre, de hauteur « base » : un point à la hauteur z est dessiné en (x, y + z), donc
    son bas dessiné est ramené au sol en retirant base."""
    hd = ((Lh[1] - L[1]) + (Fh[1] - F[1]) + (Rh[1] - R[1])) / 3.0
    Lw, Fw, Rw = (L[0], L[1] - base), (F[0], F[1] - base), (R[0], R[1] - base)
    Bw = (Lw[0] + Rw[0] - Fw[0], Lw[1] + Rw[1] - Fw[1])
    return {"type": "prisme", "nom": nom, "sol": pts([Lw, Fw, Rw, Bw]), "base": r3(base), "hauteur": r3(hd),
            "dessin_bas": pts([L, F, R, (Bw[0], Bw[1] + base)]), "dessin_haut": pts([Lh, Fh, Rh, Bh]), "cotes": cotes,
            "dessin": "complet"}


def reserve():
    return [
        {"type": "retirer", "nom": "Réserve : faux mur devant les étagères du mur nord",
         "zone": pts([(17.85, 4.60), (21.15, 4.60), (21.15, 5.45), (17.85, 5.45)]), "marge": 0.0,
         "collisions": ["storage-top"]},
        {"type": "retirer", "nom": "Réserve : murs du meuble du milieu, de son ombre et du grand carton",
         "zone": pts([(18.95, 2.35), (21.15, 2.35), (21.15, 4.45), (18.95, 4.45)]), "marge": 0.02,
         "collisions": ["Collider", "Shadow", "storage-box2", "storage-box2 (2)"]},
        # meuble à étagères du milieu : face avant dessinée de y 2,656 à 3,593, dessus de 3,593 à 3,794
        complet(Conteneur("Réserve : meuble à étagères du milieu", 19.04, 21.05, 2.66, 3.20, 2.656, 3.593, 3.794, 1.0,
                          C_METAL)),
        # grand carton posé au sol derrière le meuble (sa collision : y 3,45 à 4,36) ; dessus dessiné jusqu'à 4,50
        complet(Conteneur("Réserve : grand carton derrière le meuble", 20.04, 20.89, 3.45, 4.05, 3.45, 4.07, 4.50, 1.0,
                          C_CARTON)),
        # rangée du mur nord : deux meubles à étagères, face avant de y 5,217 à 6,125, dessus jusqu'à 6,31
        complet(Conteneur("Réserve : étagères du mur nord", 18.98, 20.47, 5.22, 5.55, 5.217, 6.125, 6.31, 1.0, C_METAL)),
        # carton ouvert, de biais, à gauche de la rangée nord (coins du bas et du dessus relevés au pixel)
        complet(caisse("Réserve : carton ouvert du mur nord", (18.273, 5.052), (18.716, 4.778), (19.146, 5.065),
                       (18.273, 5.494), (18.716, 5.260), (19.146, 5.455), (18.703, 5.690), 1.0, C_CARTON)),
        # deux caisses bleu-vert empilées, de biais, à droite de la rangée nord (la pelle est peinte sur leurs faces)
        complet(caisse("Réserve : caisse bleu-vert du bas", (20.306, 5.121), (20.580, 4.848), (21.061, 5.082),
                       (20.306, 5.538), (20.580, 5.395), (21.048, 5.499), (20.801, 5.655), 1.0, C_BLEU_VERT)),
        caisse_posee("Réserve : caisse bleu-vert du haut", (20.423, 5.499), (20.710, 5.395), (20.931, 5.486),
                     (20.423, 5.850), (20.710, 5.759), (20.931, 5.890), (20.645, 6.033), 0.46, C_BLEU_FONCE),
        sol_propre("Réserve : sol derrière le meuble du milieu", [(19.00, 3.20), (20.04, 3.20), (20.04, 3.95), (19.00, 3.95)],
                   0.0, DAMIER),
        sol_propre("Réserve : sol derrière le grand carton", [(20.04, 4.05), (20.92, 4.05), (20.92, 4.55), (20.04, 4.55)],
                   -DAMIER, 0.0),
    ]


def reacteur():
    """Réacteur : les cloisons sombres entre les bureaux des deux côtés (collisions « Shadow » et « reactor_Border »)
    étaient des lames de 2,0 de haut (marches vues de haut). Retirées, en s'arrêtant avant le mur de la salle (x 0,08 à
    l'ouest, 4,92 à l'est : la face des lames collée au mur reste, cachée) ; les bureaux restent des meubles 3D."""
    return [
        {"type": "retirer", "nom": "Réacteur : cloisons hautes du côté ouest",
         "zone": pts([(0.12, 9.80), (0.85, 9.80), (0.85, 14.10), (0.12, 14.10)]), "marge": 0.0,
         "collisions": ["Shadow", "reactor_Border-Top", "reactor_Border-Mid", "reactor_Border-Bottom",
                        "reactor_Border-Bottom (2)"]},
        {"type": "retirer", "nom": "Réacteur : cloisons hautes du côté est",
         "zone": pts([(4.15, 11.30), (4.86, 11.30), (4.86, 14.10), (4.15, 14.10)]), "marge": 0.0,
         "collisions": ["Shadow", "reactor_Border-Top (1)", "reactor_Border-Mid (1)", "reactor_Border-Bottom (1)"]},
    ]


def lancement():
    """Aire de lancement : la collision « LaunchPad » faisait des murs de 2,0 le long des deux rangées de poteaux à chaînes
    (x −6,76 et −2,83) et au bord nord de la plateforme (y 4,04), avec un dessus de mur à 2,0 entre les deux rangées (la
    plaque qui flotte). Ces morceaux sont retirés (les chaînes restent dessinées au sol, la collision bloque toujours) ;
    le bord avec la zone d'arrivée (y 0) et le couloir est restent. L'engin sombre du fond devient un volume bas : façade
    dessinée de y 4,24 à 4,66, dessus (trappe à grille) jusqu'au fond."""
    return [
        {"type": "retirer", "nom": "Aire de lancement : murs hauts le long des poteaux et du bord nord",
         # zone en U : bande des poteaux ouest, bande du bord nord, bande des poteaux est
         "zone": pts([(-7.00, 0.10), (-6.50, 0.10), (-6.50, 3.85), (-3.05, 3.85), (-3.05, 0.10), (-2.55, 0.10),
                      (-2.55, 5.00), (-7.00, 5.00)]),
         "marge": 0.0, "collisions": ["LaunchPad"]},
        complet(Conteneur("Aire de lancement : engin du fond", -7.15, -2.05, 4.24, 7.50, 4.24, 4.66, 7.95, 1.0,
                          [0.16, 0.19, 0.20])),
    ]


def communications():
    """Communications : la collision « comms-top » fait le tour des deux bureaux, de l'armoire du milieu et des deux
    fauteuils ; le meuble 3D qui en était tiré avait deux pointes de biais vers les fauteuils. Il est retiré (les écrans
    FixCommsConsole et SurvLogConsole restent des meubles 3D à part, les fauteuils restent dessinés au sol) et remplacé
    par trois volumes peints : bureau de gauche, armoire du milieu, bureau de droite. Les bureaux ont des pieds courts
    sur le dessin (0,21) : k = 0,47 pour une hauteur de table (0,45)."""
    k_bureau = 0.47
    return [
        {"type": "retirer", "nom": "Communications : meuble des bureaux en dents de scie",
         "zone": pts([(14.10, 4.70), (17.00, 4.70), (17.00, 5.80), (14.10, 5.80)]), "marge": 0.05,
         "collisions": ["comms-top"]},
        complet(Conteneur("Communications : bureau de gauche", 14.25, 15.25, 5.07, 5.50, 5.07, 5.28, 5.72, k_bureau,
                          [0.36, 0.27, 0.22])),
        complet(Conteneur("Communications : armoire du milieu", 15.27, 15.80, 5.08, 5.40, 5.08, 5.98, 6.13, 1.0,
                          [0.30, 0.33, 0.32])),
        complet(Conteneur("Communications : bureau de droite", 15.90, 16.92, 5.07, 5.50, 5.07, 5.28, 5.72, k_bureau,
                          [0.36, 0.27, 0.22])),
    ]


def bureau():
    """Bureau (office) : la borne du coin nord-est (collision ronde « divertElevStand ») était un cylindre gris de 2,0 ;
    elle devient un petit volume peint : face avant dessinée de y 19,66 à 20,16 (caisson et écran), dessus = le toit rouge
    (pointe en 20,29), côtés gris-bleu ; son socle rond reste dessiné au sol. Le dessin du haut de la borne, resté au sol
    derrière le volume, est recouvert de sol propre (chevrons pris à gauche et plus bas, décalage relevé sur le sol seul).
    Le bureau du coin sud-ouest (« computerTableB ») avait des plaques de 2,0 le long de son côté ouest et en biais à son
    coin sud-ouest (mur et raccords) : retirées, le bureau modelé reste."""
    x0, x1, y0, y1 = 16.00, 16.40, 19.66, 19.94
    avant_bas, avant_haut = 19.66, 20.16
    borne = {"type": "prisme", "nom": "Bureau : borne du coin nord-est",
             "sol": pts([(x0, y0), (x1, y0), (x1, y1), (x0, y1)]), "base": 0.0, "hauteur": r3(avant_haut - avant_bas),
             "dessin_bas": pts([(x0, avant_bas), (x1, avant_bas), (x1, y1), (x0, y1)]),
             "dessin_haut": pts([(x0, avant_haut), (x1, avant_haut), (16.22, 20.29), (16.16, 20.29)]),
             "cotes": [0.37, 0.41, 0.47], "dessin": "complet"}
    return [
        {"type": "retirer", "nom": "Bureau : cylindre de 2 m de la borne",
         "zone": pts([(15.90, 19.52), (16.50, 19.52), (16.50, 20.04), (15.90, 20.04)]), "marge": 0.02,
         "collisions": ["divertElevStand"]},
        borne,
        sol_propre("Bureau : sol derrière la borne", [(15.99, 19.94), (16.41, 19.94), (16.41, 20.30), (15.99, 20.30)],
                   -0.8542, -0.4583),
        {"type": "retirer", "nom": "Bureau : plaques hautes du bureau sud-ouest",
         "zone": pts([(12.90, 16.98), (13.42, 16.98), (13.42, 18.30), (12.90, 18.30)]), "marge": 0.0,
         "collisions": ["computerTableB"], "morceaux": ["AU3D_Mur", "AU3D_Raccord"]},
    ]


def main():
    corrections = reserve() + reacteur() + lancement() + communications() + bureau()
    donnees = {
        "carte": "Mira",
        "note": ("Corrections des formes 3D de MIRA HQ. Les contours des collisions du jeu restent (invisibles) ; à leur "
                 "place, des volumes peints (« prisme ») avec le vrai dessin de la carte, et du sol propre sur le dessin "
                 "resté au sol. Calculées par mesures_mira.py. Unités du monde : x est, y nord. Appliquées par le mod "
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
    print("MIRA|%d corrections" % len(corrections))


if __name__ == "__main__":
    main()
