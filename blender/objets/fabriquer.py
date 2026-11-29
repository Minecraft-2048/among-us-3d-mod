"""Bibliothèque d'objets 3D originaux (formes simples) posés par les corrections des cartes (type « objet »).

    python blender/objets/fabriquer.py

Écrit blender/objets/<nom>.au3m (format AU3M, voir au3m.py), dans le repère du mod (x est, y nord, haut = -z) et
autour de l'origine (centre de la base). Chaque maillage est :
  - un corps opaque (drapeaux 0) : couleurs propres x ombrage, écrit la profondeur ;
  - une peau à texture propre (drapeaux 1 | 16) : coordonnées de texture dans « dessin », nom de la texture dans
    « collision » (« tex:caisse » -> blender/textures/caisse.png) ;
  - une peau peinte avec le dessin du jeu (drapeaux 1 | 2) : coordonnées recalculées par le mod une fois l'objet posé
    (un point à la hauteur z montre le dessin de la carte en (x, y + z * k)).
Les couleurs « blanches » (1, 1, 1) prennent la teinte donnée à la pose.
"""
import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
import au3m  # noqa: E402

TEXTURE_PROPRE = 16
LUMIERE = (-0.30, 0.45, 0.84)


def ombre(nx, ny, nz):
    return 0.55 + 0.45 * max(0.0, nx * LUMIERE[0] + ny * LUMIERE[1] + nz * LUMIERE[2])


class Forme:
    """Accumule des faces planes (sommets propres à chaque face), en coordonnées « z vers le haut »."""

    def __init__(self):
        self.p, self.c, self.uv, self.s, self.t = [], [], [], [], []

    def face(self, pts, couleur, uvs=None):
        (x0, y0, z0), (x1, y1, z1), (x2, y2, z2) = pts[0], pts[1], pts[2]
        ux, uy, uz = x1 - x0, y1 - y0, z1 - z0
        vx, vy, vz = x2 - x0, y2 - y0, z2 - z0
        nx, ny, nz = uy * vz - uz * vy, uz * vx - ux * vz, ux * vy - uy * vx
        n = math.sqrt(nx * nx + ny * ny + nz * nz) or 1.0
        s = ombre(nx / n, ny / n, nz / n)
        base = len(self.p)
        for i, q in enumerate(pts):
            self.p.append(q)
            self.c.append(couleur)
            self.s.append(s)
            self.uv.append(uvs[i] if uvs else (0.0, 0.0))
        for i in range(1, len(pts) - 1):
            self.t += [base, base + i, base + i + 1]

    def maillage(self, nom, drapeaux=0, texture=""):
        m = au3m.Maillage(nom, texture, drapeaux, (1.0, 1.0, 1.0))
        m.positions = [(x, y, -z) for (x, y, z) in self.p]  # repère du mod : haut = -z
        m.ombrage = list(self.s)
        m.propres = list(self.c)
        if drapeaux & au3m.TEXTURED:
            m.dessin = list(self.uv)
        m.indices = list(self.t)
        return m


def boite(f, x0, y0, z0, x1, y1, z1, couleur, uv=False, dessous=False):
    """Pavé : faces extérieures orientées vers le dehors ; uv = chaque face reçoit toute la texture."""
    U = [(0.0, 0.0), (1.0, 0.0), (1.0, 1.0), (0.0, 1.0)] if uv else None
    f.face([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], couleur, U)  # sud (avant)
    f.face([(x1, y1, z0), (x0, y1, z0), (x0, y1, z1), (x1, y1, z1)], couleur, U)  # nord
    f.face([(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)], couleur, U)  # est
    f.face([(x0, y1, z0), (x0, y0, z0), (x0, y0, z1), (x0, y1, z1)], couleur, U)  # ouest
    f.face([(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], couleur, U)  # dessus
    if dessous:
        f.face([(x0, y1, z0), (x1, y1, z0), (x1, y0, z0), (x0, y0, z0)], couleur, U)


def cylindre(f, cx, cy, cz, r, longueur, axe, couleur, cotes=20, bouts=True, couleur_bouts=None):
    """Cylindre d'axe 'x' (couché) ou 'z' (debout), centré en (cx, cy, cz)."""
    pts = []
    for i in range(cotes):
        a = 2 * math.pi * i / cotes
        pts.append((math.cos(a) * r, math.sin(a) * r))
    h = longueur / 2
    for i in range(cotes):
        (a0, b0), (a1, b1) = pts[i], pts[(i + 1) % cotes]
        if axe == "z":
            f.face([(cx + a0, cy + b0, cz - h), (cx + a1, cy + b1, cz - h), (cx + a1, cy + b1, cz + h), (cx + a0, cy + b0, cz + h)], couleur)
        else:
            f.face([(cx - h, cy + a0, cz + b0), (cx - h, cy + a1, cz + b1), (cx + h, cy + a1, cz + b1), (cx + h, cy + a0, cz + b0)][::-1], couleur)
    if bouts:
        cb = couleur_bouts or couleur
        if axe == "z":
            f.face([(cx + a, cy + b, cz + h) for (a, b) in pts], cb)
        else:
            f.face([(cx + h, cy + a, cz + b) for (a, b) in pts], cb)
            f.face([(cx - h, cy + a, cz + b) for (a, b) in reversed(pts)], cb)


def caisse():
    """Caisse de 1 x 1 x 1 : corps vert foncé, peau à la texture « caisse » sur les côtés et le dessus."""
    corps, peau = Forme(), Forme()
    boite(corps, -0.5, -0.5, 0.0, 0.5, 0.5, 1.0, (0.24, 0.42, 0.30))
    boite(peau, -0.5, -0.5, 0.0, 0.5, 0.5, 1.0, (1.0, 1.0, 1.0), uv=True)
    return [corps.maillage("AU3D_CaisseCorps"), peau.maillage("AU3D_Caisse", au3m.TEXTURED | TEXTURE_PROPRE, "tex:caisse")]


def boite_unie():
    """Pavé de 1 x 1 x 1 de couleur unie (teinte donnée à la pose), avec un liseré plus foncé en bas."""
    f = Forme()
    boite(f, -0.5, -0.5, 0.0, 0.5, 0.5, 0.08, (0.55, 0.55, 0.55))
    boite(f, -0.5, -0.5, 0.08, 0.5, 0.5, 1.0, (1.0, 1.0, 1.0))
    return [f.maillage("AU3D_Boite")]


def baril():
    """Bidon de diamètre 1 et de hauteur 1, cerclé de deux bandes plus foncées."""
    f = Forme()
    cylindre(f, 0, 0, 0.5, 0.5, 1.0, "z", (1.0, 1.0, 1.0), cotes=24, couleur_bouts=(0.85, 0.85, 0.85))
    for z in (0.2, 0.8):
        cylindre(f, 0, 0, z, 0.515, 0.07, "z", (0.6, 0.6, 0.6), cotes=24, bouts=False)
    return [f.maillage("AU3D_Baril")]


def moteur():
    """Machine-moteur de 3,78 x 1,96 (avant en y = -0,70) : socle, caisson dont la face avant montre le dessin du jeu,
    gros cylindre couché cerclé d'anneaux, bouts plus sombres. Couleurs : rouge brique et métal gris."""
    corps, art = Forme(), Forme()
    x0, x1, y0, y1 = -1.89, 1.89, -0.70, 1.26
    boite(corps, x0, y0, 0.0, x1, y1, 0.12, (0.30, 0.31, 0.34))                         # socle
    boite(corps, x0 + 0.08, y0 + 0.02, 0.12, x1 - 0.08, 0.30, 1.15, (0.55, 0.30, 0.25))  # caisson
    cylindre(corps, 0.0, 0.62, 1.05, 0.62, x1 - x0 - 0.30, "x", (0.62, 0.34, 0.28), cotes=24, couleur_bouts=(0.36, 0.22, 0.20))
    for x in (-1.15, 0.0, 1.15):
        cylindre(corps, x, 0.62, 1.05, 0.66, 0.14, "x", (0.58, 0.60, 0.64), cotes=24, bouts=False)
    # face avant du caisson : le dessin du jeu (recalé par le mod sur la position de l'objet)
    art.face([(x0 + 0.08, y0 + 0.02 - 0.003, 0.12), (x1 - 0.08, y0 + 0.02 - 0.003, 0.12),
              (x1 - 0.08, y0 + 0.02 - 0.003, 1.15), (x0 + 0.08, y0 + 0.02 - 0.003, 1.15)], (1.0, 1.0, 1.0))
    return [corps.maillage("AU3D_MoteurCorps"), art.maillage("AU3D_MoteurAvant", au3m.TEXTURED | au3m.GROUND_ART)]


if __name__ == "__main__":
    dossier = os.path.dirname(os.path.abspath(__file__))
    for nom, fabrique in (("caisse", caisse), ("boite", boite_unie), ("baril", baril), ("moteur", moteur)):
        maillages = fabrique()
        au3m.ecrire(os.path.join(dossier, nom + ".au3m"), "objet", maillages)
        print("OBJET|%s|%d maillages|%d sommets" % (nom, len(maillages), sum(len(m.positions) for m in maillages)))
