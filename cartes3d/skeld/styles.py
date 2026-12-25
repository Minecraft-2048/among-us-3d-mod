"""Décor de chaque salle de The Skeld : matières, teintes, plafond, lampes. Rien ici ne vient des fichiers du jeu."""

GRIS = (0.13, 0.14, 0.15)


def _s(sol, teinte_sol, bas, haut, moulure, plafond, lampe, force=1.0, brillant=0.10, angle=0.0, tb="panneau", th="lames", rail=1.12, pas=2.5,
       forme=(0.95, 0.30), plafond_mat="caisson", ambiance=(0.10, 0.10, 0.11)):
    return dict(sol=sol, teinte_sol=teinte_sol, bas=bas, haut=haut, moulure=moulure, plafond=plafond, lampe=lampe, force=force, brillant=brillant,
                angle=angle, tb=tb, th=th, rail=rail, pas=pas, forme=forme, plafond_mat=plafond_mat, ambiance=ambiance)


CHAUD, BLANC, FROID = (1.0, 0.93, 0.80), (1.0, 0.98, 0.94), (0.82, 0.94, 1.0)

STYLES = {
    "refectoire": _s("carreaux", (1.0, 1.0, 1.0), (0.56, 0.22, 0.29), (0.31, 0.55, 0.58), (0.20, 0.33, 0.36), (0.42, 0.50, 0.52), CHAUD,
                     brillant=0.12, th="panneau", rail=0.95, pas=2.7, forme=(1.15, 0.36)),
    "armes": _s("granito", (0.60, 0.53, 0.50), (0.60, 0.55, 0.42), (0.50, 0.46, 0.36), (0.30, 0.27, 0.22), (0.40, 0.38, 0.34), CHAUD, brillant=0.06),
    "o2": _s("planches", (0.60, 0.72, 0.58), (0.56, 0.63, 0.58), (0.44, 0.53, 0.47), (0.25, 0.33, 0.29), (0.34, 0.42, 0.38), (0.93, 1.0, 0.82),
             brillant=0.05, pas=2.1),
    "navigation": _s("dalles", (0.33, 0.40, 0.52), (0.38, 0.46, 0.56), (0.32, 0.39, 0.50), (0.20, 0.25, 0.33), (0.30, 0.35, 0.44), FROID, force=1.35,
                     brillant=0.14),
    "boucliers": _s("granito", (0.60, 0.53, 0.50), (0.60, 0.55, 0.42), (0.50, 0.46, 0.36), (0.30, 0.27, 0.22), (0.40, 0.38, 0.34), CHAUD, brillant=0.06),
    "comms": _s("planches", (0.40, 0.55, 0.58), (0.50, 0.58, 0.56), (0.40, 0.48, 0.48), (0.24, 0.30, 0.31), (0.36, 0.43, 0.44), BLANC, angle=45,
                brillant=0.10),
    "reserve": _s("quadrillage", (1.0, 1.0, 1.0), (0.56, 0.58, 0.59), (0.46, 0.49, 0.50), (0.28, 0.30, 0.32), (0.40, 0.43, 0.45), CHAUD, brillant=0.07,
                  pas=2.9, forme=(1.1, 0.36)),
    "admin": _s("moquette", (0.60, 0.13, 0.20), (0.46, 0.53, 0.58), (0.38, 0.45, 0.50), (0.22, 0.27, 0.31), (0.34, 0.38, 0.42), BLANC, force=0.75,
                brillant=0.0),
    "electricite": _s("usine", (0.62, 0.60, 0.47), (0.62, 0.59, 0.45), (0.48, 0.46, 0.36), (0.28, 0.27, 0.22), (0.30, 0.30, 0.28), BLANC, force=0.72,
                      brillant=0.05, forme=(0.42, 0.42), pas=1.7),
    "moteur_bas": _s("dalles", (0.55, 0.49, 0.43), (0.58, 0.51, 0.42), (0.48, 0.42, 0.35), (0.28, 0.25, 0.21), (0.38, 0.35, 0.31), CHAUD, brillant=0.07),
    "moteur_haut": _s("dalles", (0.55, 0.49, 0.43), (0.58, 0.51, 0.42), (0.48, 0.42, 0.35), (0.28, 0.25, 0.21), (0.38, 0.35, 0.31), CHAUD, brillant=0.07),
    "reacteur": _s("dalles", (0.52, 0.50, 0.72), (0.38, 0.40, 0.64), (0.31, 0.33, 0.55), (0.19, 0.20, 0.35), (0.31, 0.32, 0.46), (0.86, 0.88, 1.0),
                   force=0.7, brillant=0.14),
    "securite": _s("lino", (0.24, 0.55, 0.44), (0.34, 0.52, 0.55), (0.28, 0.45, 0.48), (0.17, 0.27, 0.29), (0.32, 0.40, 0.42), BLANC, force=0.85,
                   brillant=0.16),
    "infirmerie": _s("dalles", (0.74, 0.84, 0.87), (0.32, 0.55, 0.76), (0.88, 0.93, 0.95), (0.55, 0.66, 0.72), (0.72, 0.78, 0.81), BLANC, force=1.15,
                     brillant=0.24, th="lisse", rail=0.62),
}
for _c in ("no", "ne", "e", "s", "c", "so"):
    STYLES["couloir_" + _c] = _s("plaques", (0.74, 0.86, 0.92), (0.30, 0.46, 0.51), (0.25, 0.39, 0.44), (0.15, 0.23, 0.26), (0.32, 0.39, 0.42), FROID,
                                 force=0.8, brillant=0.10, rail=0.98, pas=2.4, forme=(0.62, 0.24))
STYLES["couloir_o"] = _s("dalles", (0.55, 0.49, 0.43), (0.33, 0.45, 0.48), (0.27, 0.38, 0.41), (0.16, 0.22, 0.24), (0.34, 0.36, 0.36), CHAUD, force=0.75,
                         brillant=0.07, rail=0.98, pas=2.3, forme=(0.62, 0.24))
