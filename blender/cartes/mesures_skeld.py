"""The Skeld : volumes peints (corrections de type « prisme ») calculés à partir de points relevés dans le dessin de la
carte. Réécrit les prismes de blender/cartes/skeld.json (les corrections « retirer » restent telles quelles).

    python blender/cartes/mesures_skeld.py

Chaque objet est décrit par ce que montre le dessin du jeu (x est, y nord, unités du monde) : le bord du bas et le bord du
haut de ses faces avant, et les coins de son dessus. Le volume 3D est posé sur le sol (ou sur le dessus d'un autre objet)
et chaque coin reçoit son point du dessin : les faces avant et le dessus montrent exactement les faces dessinées, les
côtés jamais dessinés prennent une couleur unie (relevée sur le dessin). Rien n'est redessiné : le mod peint ces faces
avec le dessin de la carte du jeu de chaque joueur. Hauteur 3D = hauteur dessinée / k.
"""
import io
import json
import math
import os

ICI = os.path.dirname(os.path.abspath(__file__))
FICHIER = os.path.join(ICI, "skeld.json")

K_TAS = 1.1  # tas de la réserve : la grande caisse posée sur le conteneur vert reste sous le haut des murs (2,0)

# couleurs unies des côtés cachés (moyennes relevées sur les faces dessinées voisines)
C_CAISSE = [0.24, 0.38, 0.35]
C_VERT = [0.36, 0.51, 0.44]
C_BLEU = [0.27, 0.40, 0.47]
C_ROUGE = [0.51, 0.37, 0.36]
C_BIDON = [0.30, 0.40, 0.47]
C_MOTEUR = [0.48, 0.35, 0.32]
C_PUPITRE = [0.34, 0.37, 0.37]
C_CONSOLE = [0.22, 0.25, 0.30]

# carrelage de la réserve : lignes jaunes tous les 1,53 (x) et 0,8675 (y) ; un morceau de sol pris à un nombre entier de
# carreaux se raccorde au sol autour
CARREAU_Y = 0.8675


def r3(v):
    return round(v, 3)


def pts(liste):
    return [[r3(x), r3(y)] for x, y in liste]


class Conteneur:
    """Volume droit : sol x0..x1 (ouest-est), y0 (avant) .. y1 (fond). Face avant dessinée de « avant_bas » à
    « avant_haut » ; dessus dessiné de « avant_haut » (bord avant) à « fond » (bord du fond, par coin si liste [ouest, est])."""

    def __init__(self, nom, x0, x1, y0, y1, avant_bas, avant_haut, fond, k, cotes, hauteur=None, base=0.0):
        self.nom, self.x0, self.x1, self.y0, self.y1 = nom, x0, x1, y0, y1
        self.avant_haut = avant_haut
        self.fond = fond if isinstance(fond, (list, tuple)) else [fond, fond]
        self.h = hauteur if hauteur is not None else (avant_haut - avant_bas) / k
        self.base = base
        self.json = {
            "type": "prisme", "nom": nom,
            "sol": pts([(x0, y0), (x1, y0), (x1, y1), (x0, y1)]),
            "base": r3(base), "hauteur": r3(self.h),
            "dessin_bas": pts([(x0, avant_bas), (x1, avant_bas), (x1, y1), (x0, y1)]),
            "dessin_haut": pts([(x0, avant_haut), (x1, avant_haut), (x1, self.fond[1]), (x0, self.fond[0])]),
            "cotes": cotes,
        }

    @property
    def dessus(self):
        return self.base + self.h

    def _fond(self, x):
        t = (x - self.x0) / (self.x1 - self.x0)
        return self.fond[0] + t * (self.fond[1] - self.fond[0])

    def vers_dessin(self, x, y):
        """Point du dessus (monde) -> point du dessin qu'il montre."""
        t = (y - self.y0) / (self.y1 - self.y0)
        return x, self.avant_haut + t * (self._fond(x) - self.avant_haut)

    def vers_monde(self, x, yd):
        """Point du dessin sur le dessus -> point du dessus (monde)."""
        t = (yd - self.avant_haut) / (self._fond(x) - self.avant_haut)
        return x, self.y0 + t * (self.y1 - self.y0)


def caisse(nom, L, F, R, Lh, Fh, Rh, Bh, k, cotes=C_CAISSE, support=None):
    """Caisse de biais : coins du bas dessinés L (gauche), F (avant), R (droite) et coins du dessus dessinés Lh, Fh, Rh,
    Bh (fond). Posée au sol, ou sur le dessus d'un conteneur : son bas dessiné y est ramené à sa place sur ce dessus."""
    hd = ((Lh[1] - L[1]) + (Fh[1] - F[1]) + (Rh[1] - R[1])) / 3.0
    if support is None:
        Lw, Fw, Rw, base = L, F, R, 0.0
    else:
        Lw, Fw, Rw, base = support.vers_monde(*L), support.vers_monde(*F), support.vers_monde(*R), support.dessus
    Bw = (Lw[0] + Rw[0] - Fw[0], Lw[1] + Rw[1] - Fw[1])  # quatrième coin du sol (parallélogramme)
    Bd = Bw if support is None else support.vers_dessin(*Bw)
    return {
        "type": "prisme", "nom": nom,
        "sol": pts([Lw, Fw, Rw, Bw]), "base": r3(base), "hauteur": r3(hd / k),
        "dessin_bas": pts([L, F, R, Bd]), "dessin_haut": pts([Lh, Fh, Rh, Bh]),
        "cotes": cotes,
    }


def cylindre(nom, cx, cy, rayon, bas_y, haut_y, ry, k, cotes, cotes_n=20):
    """Bidon debout : cercle de sol (cx, cy, rayon) ; dans le dessin, ellipses de demi-axes (rayon, ry) centrées en
    (cx, bas_y) pour le pied et en (cx, haut_y) pour le couvercle."""
    sol, bas, haut = [], [], []
    for i in range(cotes_n):
        a = 2 * math.pi * i / cotes_n
        ca, sa = math.cos(a), math.sin(a)
        sol.append((cx + rayon * ca, cy + rayon * sa))
        bas.append((cx + rayon * ca, bas_y + ry * sa))
        haut.append((cx + rayon * ca, haut_y + ry * sa))
    return {"type": "prisme", "nom": nom, "sol": pts(sol), "base": 0.0, "hauteur": r3((haut_y - bas_y) / k),
            "dessin_bas": pts(bas), "dessin_haut": pts(haut), "cotes": cotes}


def sol_propre(nom, zone, dx, dy):
    """Morceau de sol propre posé sur un dessin resté au sol (le dessus d'une caisse dessiné derrière son volume) : le sol
    pris en (x + dx, y + dy), zone source vérifiée propre sur l'image du sol."""
    return {"type": "sol", "nom": nom, "zone": pts(zone), "decalage": [r3(dx), r3(dy)]}


def reserve():
    bleu = Conteneur("Réserve : conteneur bleu", -3.24, -2.53, -13.61, -11.37, -13.61, -12.60, -11.27, K_TAS, C_BLEU)
    vert = Conteneur("Réserve : grand conteneur vert", -2.53, -0.63, -14.14, -11.25, -14.14, -12.74, -11.05, K_TAS, C_VERT)
    # conteneur rouge, derrière le vert (on n'en voit qu'une bande à droite) : même hauteur que le vert
    rouge = Conteneur("Réserve : conteneur rouge", -0.63, -0.28, -12.97, -11.13, -12.97, -11.83, -10.96, 1.0, C_ROUGE,
                      hauteur=vert.h)
    return [
        bleu.json, vert.json, rouge.json,
        cylindre("Réserve : bidon bleu", -0.40, -13.40, 0.23, -13.54, -13.05, 0.12, K_TAS, C_BIDON),
        caisse("Réserve : caisse devant", (-2.263, -14.565), (-1.597, -14.815), (-1.180, -14.460),
               (-2.263, -13.860), (-1.597, -14.160), (-1.180, -13.750), (-1.780, -13.475), K_TAS),
        caisse("Réserve : caisse à gauche", (-4.075, -12.970), (-3.534, -13.180), (-3.242, -12.910),
               (-4.075, -12.410), (-3.534, -12.640), (-3.242, -12.280), (-3.700, -12.090), K_TAS),
        caisse("Réserve : grande caisse sur le conteneur vert", (-2.409, -12.030), (-1.659, -12.300), (-1.243, -11.910),
               (-2.409, -11.240), (-1.659, -11.550), (-1.243, -11.140), (-1.909, -10.840), K_TAS, support=vert),
        caisse("Réserve : caisse sur le conteneur bleu", (-3.013, -11.970), (-2.680, -12.240), (-2.555, -12.160),
               (-3.013, -11.350), (-2.680, -11.700), (-2.555, -11.620), (-2.850, -11.300), K_TAS, support=bleu),
        # dessus des caisses dessinés au sol derrière les volumes (vus du nord et de l'ouest) : recouverts de sol propre
        sol_propre("Réserve : sol derrière le tas (ouest)", [(-3.30, -11.45), (-1.22, -11.45), (-1.22, -10.70),
                                                             (-2.50, -10.70), (-2.50, -11.10), (-3.30, -11.10)], 0.0, CARREAU_Y),
        sol_propre("Réserve : sol derrière le tas (est)", [(-1.22, -11.30), (-0.30, -11.30), (-0.30, -11.42),
                                                           (-0.12, -11.42), (-0.12, -10.40), (-1.22, -10.40)], 0.0, CARREAU_Y),
        sol_propre("Réserve : sol derrière la caisse à gauche", [(-4.14, -12.95), (-3.245, -12.95), (-3.245, -12.00),
                                                                 (-4.14, -12.00)], 0.0, CARREAU_Y),
        sol_propre("Réserve : sol derrière le bidon", [(-0.62, -13.25), (-0.12, -13.25), (-0.12, -12.88), (-0.62, -12.88)],
                   0.0, -CARREAU_Y),
    ]


def moteur(nom, dy):
    """Moteur (haut : dy = 0 ; bas : même dessin, 12,20 plus au sud). Pupitre à gauche (tuyaux bruns), derrière la console
    « aligner le moteur » que le mod modèle déjà en 3D (son socle reste au sol) ; caisson à droite : face avant = rambarde
    et bas du moteur, dessus = haut du moteur et son hublot. La console du carburant, mince et de biais, donnait une plaque
    au dessin étiré : elle est retirée et remplacée par un petit volume dont la face avant montre son dessin (carte
    entière : la console est un objet à part, absent du sol seul)."""
    pupitre = Conteneur(nom + " : pupitre", -19.54, -18.45, 0.15 + dy, 1.67 + dy, 0.15 + dy, 0.65 + dy, 2.00 + dy, 1.0, C_PUPITRE)
    corps = Conteneur(nom + " : caisson", -18.45, -15.76, -0.33 + dy, 1.67 + dy, -0.33 + dy, 0.67 + dy, [2.00 + dy, 1.92 + dy], 1.0,
                      C_MOTEUR)
    carburant = Conteneur(nom + " : console du carburant", -18.47, -18.19, -0.58 + dy, -0.34 + dy, -0.58 + dy, 0.02 + dy,
                          0.08 + dy, 1.0, C_CONSOLE)
    carburant.json["dessin"] = "complet"
    plaque = {"type": "retirer", "nom": nom + " : console du carburant (plaque)",
              "zone": pts([(-18.70, -0.90 + dy), (-17.80, -0.90 + dy), (-17.80, -0.05 + dy), (-18.70, -0.05 + dy)]),
              "marge": 0.05, "collisions": ["FuelEngineConsole"]}
    return [pupitre.json, corps.json, plaque, carburant.json]


def main():
    donnees = json.load(io.open(FICHIER, encoding="utf-8"))
    # les « retirer » relevés à la main restent ; ceux que ce script écrit (plaque de la console du carburant) sont refaits
    gardees = [c for c in donnees["corrections"] if c["type"] == "retirer" and "console du carburant" not in c["nom"]]
    reserve_zones = [c for c in gardees if c["nom"].startswith("Réserve")]
    moteur_zones = [c for c in gardees if c["nom"].startswith("Moteur haut")]
    bas_zones = [c for c in gardees if c["nom"].startswith("Moteur bas")]
    autres = [c for c in gardees if c not in reserve_zones + moteur_zones + bas_zones]
    donnees["note"] = ("Corrections des formes 3D de The Skeld. Les contours des collisions du jeu restent (invisibles) ; à leur "
                       "place, des volumes peints (« prisme ») : chaque coin reçoit son point du dessin de la carte, en bas et en "
                       "haut, pour que les faces avant et les dessus montrent les vraies faces dessinées ; les côtés jamais dessinés "
                       "sont d'une couleur unie. Calculés par mesures_skeld.py. Unités du monde : x est, y nord. Appliquées par le "
                       "mod (réglage CorrectionsDesCartes).")
    donnees["corrections"] = (reserve_zones + reserve() + moteur_zones + moteur("Moteur haut", 0.0)
                              + bas_zones + moteur("Moteur bas", -12.20) + autres)
    lignes = ["{",
              '  "carte": %s,' % json.dumps(donnees["carte"], ensure_ascii=False),
              '  "note": %s,' % json.dumps(donnees["note"], ensure_ascii=False),
              '  "corrections": [']
    for i, c in enumerate(donnees["corrections"]):
        lignes.append("    " + json.dumps(c, ensure_ascii=False) + ("," if i < len(donnees["corrections"]) - 1 else ""))
    lignes += ["  ]", "}"]
    io.open(FICHIER, "w", encoding="utf-8", newline="\n").write("\n".join(lignes) + "\n")
    print("PRISMES|%d corrections|%d prismes" % (len(donnees["corrections"]),
                                                 sum(1 for c in donnees["corrections"] if c["type"] == "prisme")))


if __name__ == "__main__":
    main()
