"""Plan de The Skeld (unités du monde du jeu : x est, y nord) : salles, couloirs, passages, hauteurs, lampes.

Les coins sont relevés sur les murs et les sols du modèle « Among Us - Map "The Skeld" » de Pablopcb (CC-BY 4.0), à quelques
dixièmes près. Au nord d'une salle, le sol s'arrête D plus bas que le mur du modèle (le jeu dessine la face du mur entre les
deux). Le mod recale ensuite ce plan, chez chaque joueur, sur les vraies collisions de son jeu.
"""
D = 0.65

# salle : (hauteur du plafond, [(x, y, "M" mur | "P" passage)...]) dans le sens direct ; la lettre décrit le bord qui part du coin
M, P = "M", "P"
SALLES = {
    "refectoire": (2.35, [(-6.33, -2.02, M), (-3.84, -4.50, M), (-1.63, -4.50, P), (0.10, -4.50, M), (2.39, -4.50, M), (4.97, -1.93, M),
                          (4.97, 0.37, P), (4.97, 2.36 - D, M), (4.97, 3.86 - D, M), (2.03, 6.72 - D, M), (-4.26, 6.72 - D, M),
                          (-6.33, 4.68 - D, M), (-6.33, 2.36 - D, P), (-6.33, 0.27, M)]),
    "armes": (2.2, [(7.00, 0.16, M), (8.03, -0.92, M), (8.67, -0.92, P), (10.24, -0.92, M), (11.66, -0.92, M), (11.66, 2.22 - D, M),
                    (9.40, 4.39 - D, M), (7.00, 4.39 - D, M), (7.00, 2.36 - D, P), (7.00, 0.37, M)]),
    "o2": (2.1, [(3.98, -5.25, M), (7.82, -5.25, M), (7.82, -3.84, P), (7.82, -2.08 - D, M), (7.82, -1.36 - D, M), (5.60, -1.36 - D, M),
                 (5.60, -1.85 - D, M), (3.98, -3.75 - D, M)]),
    "navigation": (2.1, [(15.50, -6.79, M), (17.75, -6.79, M), (19.42, -5.44, M), (19.42, -3.48 - D, M), (17.83, -2.10 - D, M),
                         (15.50, -2.10 - D, M), (15.50, -3.43 - D, P), (15.50, -5.45, M)]),
    "boucliers": (2.2, [(6.85, -14.96, M), (9.46, -14.96, M), (11.70, -12.79, M), (11.70, -9.60 - D, M), (10.32, -9.60 - D, P),
                        (8.66, -9.60 - D, M), (7.97, -9.60 - D, M), (6.85, -11.05 - D, P), (6.85, -12.91, M)]),
    "comms": (2.05, [(2.56, -17.54, M), (5.47, -17.54, M), (6.78, -16.21, M), (6.78, -13.67 - D, M), (5.92, -13.67 - D, P),
                     (4.31, -13.67 - D, M), (1.44, -13.67 - D, M), (1.44, -16.49, M)]),
    "reserve": (2.5, [(-3.15, -17.58, M), (1.01, -17.58, M), (1.01, -12.91, P), (1.01, -11.05 - D, M), (1.01, -8.17 - D, M),
                      (0.10, -8.17 - D, P), (-1.63, -8.17 - D, M), (-3.60, -8.17 - D, M), (-5.27, -9.76 - D, M), (-5.27, -13.12 - D, P),
                      (-5.27, -15.21, M)]),
    "admin": (2.0, [(1.91, -10.40, M), (6.06, -10.40, M), (6.96, -9.50, M), (6.96, -5.85 - D, M), (1.91, -5.85 - D, P), (1.91, -8.17, M)]),
    "electricite": (2.05, [(-10.36, -12.60, P), (-8.64, -12.60, M), (-7.51, -12.60, M), (-6.31, -11.47, M), (-6.31, -9.45, M),
                           (-5.03, -8.24, M), (-5.03, -6.83 - D, M), (-10.36, -6.83 - D, M)]),
    "moteur_bas": (2.6, [(-18.25, -14.04, M), (-14.78, -14.04, M), (-14.78, -12.42, P), (-14.78, -10.33 - D, M), (-14.78, -8.73 - D, M),
                         (-16.07, -8.73 - D, P), (-17.70, -8.73 - D, M), (-19.52, -8.73 - D, M), (-19.52, -13.07, M)]),
    "moteur_haut": (2.6, [(-19.51, -1.64, M), (-17.70, -1.64, P), (-16.07, -1.64, M), (-14.71, -1.64, M), (-14.71, 0.27, P),
                          (-14.71, 2.36 - D, M), (-14.71, 3.61 - D, M), (-18.32, 3.61 - D, M), (-19.51, 2.59 - D, M)]),
    "reacteur": (2.7, [(-23.56, -7.96, M), (-21.71, -9.07, M), (-20.68, -9.07, M), (-20.68, -7.43, M), (-19.29, -7.43, M), (-19.29, -5.97, P),
                       (-19.29, -4.25 - D, M), (-19.29, -2.65 - D, M), (-20.68, -2.65 - D, M), (-20.68, -0.97 - D, M), (-21.70, -0.97 - D, M),
                       (-23.56, -2.13 - D, M)]),
    "securite": (2.0, [(-14.50, -7.42, M), (-11.80, -7.42, M), (-11.80, -2.64 - D, M), (-12.50, -1.93 - D, M), (-13.55, -1.93 - D, M),
                       (-14.50, -2.86 - D, M), (-14.50, -4.25 - D, P), (-14.50, -5.97, M)]),
    "infirmerie": (2.1, [(-11.23, -4.84, M), (-10.38, -5.96, M), (-5.10, -5.96, M), (-5.10, -4.47 - D, M), (-6.79, -2.81 - D, M),
                         (-6.79, -0.20 - D, M), (-8.46, -0.20 - D, P), (-9.73, -0.20 - D, M), (-11.23, -0.20 - D, M)]),
    "couloir_no": (1.8, [(-14.71, 0.27, M), (-9.73, 0.27, M), (-9.73, -0.20 - D, P), (-8.46, -0.20 - D, M), (-8.46, 0.27, M),
                         (-6.33, 0.27, P), (-6.33, 2.36 - D, M), (-14.71, 2.36 - D, P)]),
    "couloir_ne": (1.8, [(4.97, 0.37, M), (7.00, 0.37, P), (7.00, 2.36 - D, M), (4.97, 2.36 - D, P)]),
    "couloir_e": (1.8, [(7.82, -3.84, M), (11.04, -3.84, M), (11.04, -5.04 - D, M), (8.66, -5.04 - D, M), (8.66, -9.60 - D, P),
                        (10.32, -9.60 - D, M), (10.32, -7.14, M), (12.68, -7.14, M), (12.68, -5.45, M), (15.50, -5.45, P),
                        (15.50, -3.43 - D, M), (12.68, -3.43 - D, M), (12.68, -2.10 - D, M), (10.24, -2.10 - D, M), (10.24, -0.92, P),
                        (8.67, -0.92, M), (8.67, -2.08 - D, M), (7.82, -2.08 - D, P)]),
    "couloir_s": (1.8, [(1.01, -12.91, M), (4.31, -12.91, M), (4.31, -13.67 - D, P), (5.92, -13.67 - D, M), (5.92, -12.91, M),
                        (6.85, -12.91, P), (6.85, -11.05 - D, M), (1.01, -11.05 - D, P)]),
    "couloir_c": (1.8, [(-1.63, -8.17 - D, P), (0.10, -8.17 - D, M), (0.10, -8.17, M), (1.91, -8.17, P), (1.91, -5.85 - D, M),
                        (0.10, -5.85 - D, M), (0.10, -4.50, P), (-1.63, -4.50, M)]),
    "couloir_so": (1.8, [(-12.89, -15.21, M), (-5.27, -15.21, P), (-5.27, -13.12 - D, M), (-8.64, -13.12 - D, M), (-8.64, -12.60, P),
                         (-10.36, -12.60, M), (-10.36, -13.12 - D, M), (-11.25, -13.12 - D, M), (-11.25, -10.33 - D, M),
                         (-14.78, -10.33 - D, P), (-14.78, -12.42, M), (-12.89, -12.42, M)]),
    "couloir_o": (1.8, [(-17.70, -8.73 - D, P), (-16.07, -8.73 - D, M), (-16.07, -5.97, M), (-14.50, -5.97, P), (-14.50, -4.25 - D, M),
                        (-16.07, -4.25 - D, M), (-16.07, -1.64, P), (-17.70, -1.64, M), (-17.70, -4.25 - D, M), (-19.29, -4.25 - D, P),
                        (-19.29, -5.97, M), (-17.70, -5.97, M)]),
}

# le modèle d'origine dessine le sol jusqu'à la ligne de vision : bornes nord-sud de chaque salle avant le décalage D
def bornes(nom):
    pts = SALLES[nom][1]
    xs = [p[0] for p in pts]; ys = [p[1] for p in pts]
    return min(xs), min(ys), max(xs), max(ys)


def aire(pts):
    return 0.5 * sum(pts[i][0] * pts[(i + 1) % len(pts)][1] - pts[(i + 1) % len(pts)][0] * pts[i][1] for i in range(len(pts)))


def dedans(pts, x, y):
    c = False
    n = len(pts)
    for i in range(n):
        x0, y0, x1, y1 = pts[i][0], pts[i][1], pts[(i + 1) % n][0], pts[(i + 1) % n][1]
        if (y0 > y) != (y1 > y) and x < x0 + (x1 - x0) * (y - y0) / (y1 - y0):
            c = not c
    return c


def verifier():
    """Chaque passage doit être décrit par deux salles, aux mêmes coins, en sens contraire."""
    bords = {}
    for nom, (h, pts) in SALLES.items():
        assert aire(pts) > 0, nom + " : sens inverse"
        for i, (x, y, k) in enumerate(pts):
            if k == P:
                q = pts[(i + 1) % len(pts)]
                bords[(round(x, 3), round(y, 3), round(q[0], 3), round(q[1], 3))] = nom
    passages = []
    for (a, b, c, d), nom in bords.items():
        autre = bords.get((c, d, a, b))
        if autre is None:
            print("passage sans vis-à-vis :", nom, a, b, c, d)
        elif nom < autre:
            passages.append((nom, autre, (a, b), (c, d)))
    return passages


if __name__ == "__main__":
    for p in verifier():
        print(p)
    print(len(SALLES), "salles,", round(sum(aire(p) for _, p in SALLES.values()), 1), "unités carrées")
