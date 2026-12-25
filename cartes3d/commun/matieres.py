"""Matières des cartes 3D : textures originales, toutes calculées ici (bruit, joints, biseaux, usure). Aucune image du jeu.

    python matieres.py <dossier>

Chaque matière couvre TAILLE[nom] unités du monde (largeur, hauteur) et se répète sans raccord, sauf celles qui valent None
(image posée une seule fois). Les matières grises prennent la couleur de la pièce où elles sont posées.
"""
import math
import os
import sys

import numpy as np
from PIL import Image

N = 1024  # finesse du calcul
SORTIE = 1024
TAILLE = {}
IMAGES = {}


def matiere(nom, taille, sortie=SORTIE):
    def deco(f):
        IMAGES[nom] = (f, sortie)
        TAILLE[nom] = taille
        return f
    return deco


# ---------------------------------------------------------------- outils (tout se répète bord à bord)
def alea(graine):
    return np.random.default_rng(graine)


def grille(w=N, h=N):
    return np.meshgrid((np.arange(w) + 0.5) / w, (np.arange(h) + 0.5) / h)


def bruit(graine, bas=2, haut=64, pente=1.6, w=N, h=N, etire=1.0):
    """Bruit lisse entre 0 et 1 : fréquences de « bas » à « haut » par texture ; « etire » > 1 l'allonge en largeur."""
    r = alea(graine)
    fx = np.fft.fftfreq(w) * w
    fy = np.fft.fftfreq(h) * h
    k = np.hypot(fx[None, :] * etire, fy[:, None])
    amp = np.where((k >= bas) & (k <= haut), np.maximum(k, 1) ** -pente, 0)
    f = np.fft.ifft2(amp * np.exp(2j * np.pi * r.random((h, w)))).real
    lo, hi = np.percentile(f, [1, 99])
    return np.clip((f - lo) / (hi - lo), 0, 1)


def lisse(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def ligne(d, l, flou=0.0015):
    """1 sur une ligne de demi-largeur l (d = distance signée ou non)."""
    return 1 - lisse(l - flou, l + flou, np.abs(d))


def boite(x, y, x0, y0, x1, y1, r=0.0):
    """Distance signée au rectangle arrondi (négative dedans)."""
    dx = np.abs(x - (x0 + x1) / 2) - (x1 - x0) / 2 + r
    dy = np.abs(y - (y0 + y1) / 2) - (y1 - y0) / 2 + r
    return np.hypot(np.maximum(dx, 0), np.maximum(dy, 0)) + np.minimum(np.maximum(dx, dy), 0) - r


def biseau(d, l, fort=0.16):
    """Biseau éclairé d'en haut à gauche, le long du bord (d < 0 dedans) sur une largeur l."""
    gy, gx = np.gradient(d)
    n = np.maximum(np.hypot(gx, gy), 1e-9)
    bord = lisse(-l, -l * 0.35, d) * (d < 0)
    return bord * fort * (-(gx * 0.55 - gy * -0.83) / n)


def rayures(graine, n, fort=0.10, long=(0.05, 0.25), w=N, h=N):
    """Fines griffures droites, dans tous les sens."""
    r = alea(graine)
    im = np.zeros((h, w))
    for _ in range(n):
        x, y, a = r.random(), r.random(), r.random() * math.pi
        l = r.uniform(*long)
        k = int(l * w * 1.4)
        t = np.linspace(0, l, k)
        px = ((x + t * math.cos(a)) * w).astype(int) % w
        py = ((y + t * math.sin(a) + 0.02 * np.sin(t * 9 + x * 6)) * h).astype(int) % h
        im[py, px] = np.maximum(im[py, px], r.uniform(0.3, 1) * np.sin(np.linspace(0, math.pi, k)))
    return im * fort


def couleur(g, rgb=(1, 1, 1)):
    return g[..., None] * np.asarray(rgb, float)


def melange(a, b, t):
    return a * (1 - t[..., None]) + np.asarray(b, float) * t[..., None]


PROPRE = 0.5  # 1 : vieux vaisseau sale ; 0 : surfaces unies. Un dessin animé reste assez net.


def tache(im, graine, fort=0.12, bas=1.5, haut=14):
    b = bruit(graine, bas, haut, 1.4)
    return im * (1 - PROPRE * fort * (0.35 * b + 0.65 * lisse(0.30, 1.25, b) * 1.3))[..., None]


def grain(im, graine, fort=0.035):
    g = bruit(graine, 60, 420, 0.4) - 0.5
    return im * (1 + 2 * fort * g)[..., None]


# ---------------------------------------------------------------- sols
@matiere("carreaux", (2.0, 2.0))
def carreaux():
    x, y = grille()
    n = 4
    i, j = np.floor(x * n).astype(int), np.floor(y * n).astype(int)
    u, v = x * n - i, y * n - j
    d = boite(u, v, 0, 0, 1, 1, 0.02)
    clair = ((i + j) % 2 == 0)
    var = alea(3).uniform(0.955, 1.02, (n, n))[j, i]
    c = np.where(clair[..., None], [0.93, 0.92, 0.85], [0.70, 0.70, 0.645]) * var[..., None]
    c = c * (1 + biseau(d, 0.03, 0.10))[..., None]
    c = tache(c, 5, 0.10)
    c = tache(c, 6, 0.07, 6, 40)
    c = melange(c, [0.34, 0.34, 0.32], ligne(d, 0.010, 0.006))
    c += rayures(7, 60, 0.05)[..., None]
    return grain(c, 8, 0.02)


@matiere("plaques", (2.0, 2.0))
def plaques():
    x, y = grille()
    g = np.full((N, N), 0.86)
    lignes = np.zeros((N, N))
    for i in range(2):
        for j in range(2):
            dx = 0.0
            u, v = (x - 0.5 * i + dx) * 2 % 1, y * 2 % 1
            sel = (np.floor(x * 2) == i) & (np.floor(y * 2) == j)
            d = boite(u, v, 0.012, 0.012, 0.988, 0.988, 0.05)
            t = 0.86 + alea(20 + i + 2 * j).uniform(-0.035, 0.035) + biseau(d, 0.045, 0.22)
            # nervures
            for k in range(5):
                yy = 0.2 + 0.15 * k
                e = boite(u, v, 0.10, yy - 0.018, 0.90, yy + 0.018, 0.018)
                t = t + np.where(e < 0, 0.05, 0) + biseau(e, 0.016, 0.30)
            g = np.where(sel, t, g)
            lignes = np.where(sel, np.maximum(ligne(d, 0.012, 0.008), (d > 0) * 1.0), lignes)
    c = couleur(g, (0.94, 0.985, 1.0))
    c = tache(c, 25, 0.16)
    c = tache(c, 26, 0.10, 10, 60)
    c = melange(c, [0.12, 0.15, 0.17], lignes)
    c += rayures(27, 140, 0.09)[..., None]
    return grain(c, 28, 0.03)


@matiere("dalles", (2.0, 2.0))
def dalles():
    x, y = grille()
    rangs = 3
    j = np.floor(y * rangs).astype(int)
    v = y * rangs - j
    dec = np.array([0.0, 0.37, 0.13])[j]
    xx = (x + dec) % 1.0
    coupe = np.array([0.42, 0.58, 0.50])[j]
    i = (xx > coupe).astype(int)
    u = np.where(i == 0, xx / coupe, (xx - coupe) / (1 - coupe))
    larg = np.where(i == 0, coupe, 1 - coupe) * rangs
    d = boite(u * larg, v, 0, 0, larg, 1, 0.03)
    var = alea(31).uniform(-0.05, 0.05, (3, 2))[j, i]
    g = 0.86 + var + biseau(d, 0.05, 0.20)
    c = couleur(g)
    c = tache(c, 33, 0.17)
    c = tache(c, 34, 0.10, 8, 50)
    c = melange(c, [0.17, 0.18, 0.20], ligne(d, 0.022, 0.010))
    c += rayures(35, 110, 0.07)[..., None]
    return grain(c, 36, 0.03)


@matiere("quadrillage", (2.0, 2.0))
def quadrillage():
    x, y = grille()
    u, v = x * 2 % 1, y * 2 % 1
    i, j = np.floor(x * 2).astype(int), np.floor(y * 2).astype(int)
    d = boite(u, v, 0.0, 0.0, 1.0, 1.0, 0.0)
    e = boite(u, v, 0.07, 0.07, 0.93, 0.93, 0.03)
    var = alea(41).uniform(-0.03, 0.03, (2, 2))[j, i]
    g = 0.72 + var + biseau(e, 0.03, 0.22)
    c = couleur(g, (0.90, 0.97, 1.0))
    c = tache(c, 42, 0.20)
    c = tache(c, 43, 0.12, 10, 60)
    usure = lisse(0.28, 0.42, bruit(44, 6, 70, 1.0))
    bande = lisse(-0.052, -0.046, d)
    c = c * (1 - bande[..., None]) + (np.array([0.80, 0.70, 0.30]) * (0.86 + 0.14 * bruit(45, 8, 80, 1.0))[..., None] * usure[..., None] + c * 0.75 * (1 - usure[..., None])) * bande[..., None]
    c = melange(c, [0.13, 0.15, 0.17], np.maximum(ligne(d, 0.006, 0.004), ligne(e, 0.008, 0.005)))
    c += rayures(46, 130, 0.08)[..., None]
    return grain(c, 47, 0.03)


@matiere("lino", (1.5, 1.5))
def lino():
    x, y = grille()
    g = 0.88 + 0.05 * (bruit(51, 100, 500, 0.2) - 0.5) + 0.05 * (bruit(52, 3, 20, 1.2) - 0.5)
    c = couleur(g)
    l = np.zeros((N, N))
    for a, b in ((x, y), (y, x)):
        for p in (0.0, 0.06, 0.5):
            dd = (a - p + 0.5) % 1 - 0.5
            l = np.maximum(l, ligne(dd, 0.0035, 0.002) * (0.55 if p else 0.9))
    c = melange(c, [0.40, 0.42, 0.42], l * 0.75)
    c = tache(c, 53, 0.14)
    return grain(c, 54, 0.02)


@matiere("planches", (1.6, 1.6))
def planches():
    x, y = grille()
    n = 4
    j = np.floor(y * n).astype(int)
    v = y * n - j
    veine = bruit(61, 3, 200, 0.9, etire=9.0)
    var = alea(62).uniform(-0.06, 0.05, n)[j]
    d = np.minimum(v, 1 - v)
    joint = (x + np.array([0.12, 0.62, 0.35, 0.86])[j]) % 1
    db = np.minimum(joint, 1 - joint) * n
    dd = np.minimum(d, db)
    g = 0.84 + var + 0.13 * (veine - 0.5) + 0.06 * (lisse(0.0, 0.10, dd) - 1) + 0.05 * ((v < 0.10) & (v > 0.03))
    c = couleur(g)
    c = tache(c, 63, 0.14)
    c = melange(c, [0.13, 0.13, 0.14], 1 - lisse(0.012, 0.028, dd))
    return grain(c, 64, 0.025)


@matiere("moquette", (1.0, 1.0))
def moquette():
    f = bruit(71, 120, 512, 0.0) * 0.6 + bruit(72, 40, 200, 0.4) * 0.4
    g = 0.74 + 0.36 * (f - 0.5) + 0.08 * (bruit(73, 2, 9, 1.2) - 0.5)
    return couleur(g)


@matiere("usine", (2.2, 2.2))
def usine():
    x, y = grille()
    g = 0.78 + 0.14 * (bruit(81, 3, 40, 1.3) - 0.5) + 0.08 * (bruit(82, 40, 300, 0.7) - 0.5)
    c = couleur(g)
    c = tache(c, 83, 0.30, 2, 10)
    d = np.minimum(np.abs((x + 0.5) % 1 - 0.5), np.abs((y + 0.5) % 1 - 0.5))
    c = c * (1 - 0.10 * (1 - lisse(0.0, 0.04, d)))[..., None]
    c = melange(c, [0.16, 0.15, 0.13], ligne(d, 0.004, 0.003))
    e = np.minimum(np.abs(x - 0.5), np.abs(y - 0.5))
    c = melange(c, [0.30, 0.29, 0.25], ligne(e, 0.0022, 0.002) * 0.8)
    c += rayures(84, 160, 0.10)[..., None]
    return grain(c, 85, 0.05)


@matiere("granito", (1.2, 1.2))
def granito():
    b1, b2 = bruit(91, 60, 200, 0.2), bruit(92, 80, 260, 0.2)
    g = np.full((N, N), 0.80) + 0.06 * (bruit(93, 2, 12, 1.2) - 0.5)
    c = couleur(g)
    c = melange(c, [0.95, 0.93, 0.90], lisse(0.80, 0.90, b1))
    c = melange(c, [0.48, 0.45, 0.44], lisse(0.82, 0.92, b2))
    c = tache(c, 94, 0.12)
    return grain(c, 95, 0.02)


@matiere("grille", (0.8, 0.8), 256)
def caillebotis():
    x, y = grille()
    n = 5
    u, v = x * n % 1, y * n % 1
    d = boite(u, v, 0.14, 0.14, 0.86, 0.86, 0.08)
    g = 0.62 + biseau(-d, 0.14, 0.5)
    c = melange(couleur(g), [0.055, 0.06, 0.07], 1 - lisse(-0.03, 0.01, d))
    return grain(c, 101, 0.05)


@matiere("circuits", (3.0, 1.5))
def circuits():
    w, h = N, N
    im = Image.new("L", (w, h), 0)
    from PIL import ImageDraw
    dr = ImageDraw.Draw(im)
    r = alea(111)
    for _ in range(46):
        px, py = r.integers(0, 32) * 32, r.integers(0, 32) * 32
        a = r.integers(0, 4) * 90
        l = int(r.integers(3, 8))
        pts = [(px, py)]
        for _ in range(r.integers(2, 5)):
            k = r.integers(1, 5) * 32
            px += int(round(math.cos(math.radians(a)))) * k
            py += int(round(math.sin(math.radians(a)))) * k
            pts.append((px, py))
            a += int(r.choice([-45, 45, 0]))
            q = 32 * r.integers(1, 3)
            px += int(np.sign(round(math.cos(math.radians(a)), 3))) * q
            py += int(np.sign(round(math.sin(math.radians(a)), 3))) * q
            pts.append((px, py))
            a = int(round(a / 90.0)) * 90
        for ox in (-w, 0, w):
            for oy in (-h, 0, h):
                q = [(p[0] + ox, p[1] + oy) for p in pts]
                dr.line(q, fill=int(r.integers(150, 255)), width=l)
                for e in (q[0], q[-1]):
                    dr.ellipse([e[0] - 11, e[1] - 11, e[0] + 11, e[1] + 11], fill=255)
                    dr.ellipse([e[0] - 5, e[1] - 5, e[0] + 5, e[1] + 5], fill=0)
    t = np.asarray(im, float) / 255
    c = couleur(0.16 + 0.05 * bruit(112, 4, 60, 1.0))
    return melange(c, [1, 1, 1], t)


# ---------------------------------------------------------------- murs et plafonds
def _tole(graine, g0=0.86):
    return g0 + 0.05 * (bruit(graine, 3, 30, 1.4) - 0.5) + 0.05 * (bruit(graine + 1, 60, 500, 0.6, etire=0.06) - 0.5)


@matiere("panneau", (1.1, 1.0))
def panneau():
    x, y = grille()
    X, Y = x * 1.1, y
    d = boite(X, Y, 0.0, 0.0, 1.1, 1.0, 0.0)
    e = boite(X, Y, 0.085, 0.10, 1.015, 0.90, 0.04)
    g = _tole(121) + biseau(d, 0.022, 0.16) + np.where(e < 0, -0.045, 0.0) - biseau(e, 0.020, 0.30)
    for rx in (0.045, 1.055):
        for ry in (0.055, 0.945):
            q = np.hypot(X - rx, Y - ry)
            g = g + 0.10 * (q < 0.014) - 0.22 * ligne(q - 0.016, 0.003, 0.002)
    c = couleur(g)
    c = c * (1 - 0.20 * lisse(0.35, 0.0, 1 - y) * bruit(123, 5, 60, 1.0))[..., None]
    c = tache(c, 124, 0.12)
    c = melange(c, [0.06, 0.07, 0.08], np.maximum(ligne(np.minimum(X, 1.1 - X), 0.011, 0.003), 0.55 * ligne(e, 0.004, 0.003)))
    c += rayures(125, 80, 0.07)[..., None]
    return grain(c, 126, 0.02)


@matiere("lames", (1.1, 0.55))
def lames():
    x, y = grille()
    X = x * 1.1
    n = 3
    v = y * n % 1
    g = _tole(131, 0.84) + 0.10 * lisse(0.0, 0.10, v) - 0.10 * lisse(0.80, 1.0, v) - 0.05
    c = couleur(g)
    c = tache(c, 133, 0.14)
    c = melange(c, [0.07, 0.08, 0.09], np.maximum(ligne(np.minimum(X, 1.1 - X), 0.010, 0.003), ligne((v + 0.5) % 1 - 0.5, 0.030, 0.012)))
    c += rayures(134, 60, 0.06)[..., None]
    return grain(c, 135, 0.02)


@matiere("lisse", (1.6, 1.6))
def lisse_mur():
    """Mur peint, presque uni."""
    g = 0.91 + 0.012 * (bruit(141, 2, 18, 1.3) - 0.5) + 0.022 * (bruit(142, 80, 500, 0.5) - 0.5)
    c = tache(couleur(g), 143, 0.03)
    return c + rayures(144, 26, 0.04)[..., None]


@matiere("caisson", (1.0, 1.0))
def caisson():
    x, y = grille()
    d = boite(x, y, 0, 0, 1, 1)
    e = boite(x, y, 0.07, 0.07, 0.93, 0.93, 0.02)
    f = boite(x, y, 0.24, 0.24, 0.76, 0.76, 0.02)
    g = _tole(151, 0.80) - np.where(e < 0, 0.10, 0) - biseau(e, 0.03, 0.42) + np.where(f < 0, 0.05, 0) + biseau(f, 0.022, 0.30)
    c = tache(couleur(g), 153, 0.14)
    c = melange(c, [0.05, 0.055, 0.065], np.maximum(ligne(d, 0.010, 0.004), 0.6 * np.maximum(ligne(e, 0.004, 0.003), ligne(f, 0.004, 0.003))))
    return grain(c, 154, 0.03)


@matiere("rayures", (0.8, 0.8), 256)
def bandes():
    x, y = grille()
    t = (x + y) * 2 % 1
    j = lisse(0.0, 0.012, t) * (1 - lisse(0.5, 0.512, t))
    u = lisse(0.16, 0.30, bruit(161, 6, 90, 1.0))
    c = np.array([0.10, 0.10, 0.11]) * (1 - (j * u)[..., None]) + np.array([0.95, 0.74, 0.16]) * (j * u)[..., None]
    return grain(c, 162, 0.06)


# ---------------------------------------------------------------- objets
@matiere("metal", (1.0, 1.0))
def metal():
    g = 0.88 + 0.07 * (bruit(171, 60, 512, 0.5, etire=0.05) - 0.5) + 0.05 * (bruit(172, 2, 14, 1.3) - 0.5)
    c = tache(couleur(g), 173, 0.10)
    return c + rayures(174, 90, 0.10)[..., None]


@matiere("tissu", (0.5, 0.5), 256)
def tissu():
    x, y = grille()
    t = 0.5 + 0.25 * np.sin(2 * np.pi * 56 * x) * np.sign(np.sin(2 * np.pi * 28 * y)) + 0.25 * np.sin(2 * np.pi * 56 * y) * np.sign(np.sin(2 * np.pi * 28 * x))
    g = 0.82 + 0.12 * (t - 0.5) + 0.12 * (bruit(181, 2, 30, 1.2) - 0.5)
    return couleur(g)


@matiere("bois", (1.4, 0.7))
def bois():
    x, y = grille()
    warp = bruit(191, 1, 6, 1.6)
    anneaux = 0.5 + 0.5 * np.sin(2 * np.pi * (15 * y + 1.5 * warp + 0.10 * np.sin(2 * np.pi * x)))
    f = bruit(192, 20, 512, 0.6, etire=0.04)
    t = 0.55 * anneaux + 0.45 * f
    c = np.array([0.45, 0.28, 0.18]) * (1 - t[..., None]) + np.array([0.68, 0.46, 0.31]) * t[..., None]
    c = melange(c, [0.16, 0.09, 0.06], ligne((y * 3 + 0.5) % 1 - 0.5, 0.012, 0.006))
    c = tache(c, 193, 0.12)
    return grain(c, 194, 0.03)


@matiere("caisse", None)
def caisse():
    x, y = grille()
    d = boite(x, y, 0, 0, 1, 1, 0.0)
    e = boite(x, y, 0.085, 0.085, 0.915, 0.915, 0.02)
    g = _tole(201, 0.84) + biseau(d, 0.018, 0.20)
    ond = 0.5 + 0.5 * np.cos(2 * np.pi * 9 * x)
    g = np.where(e < 0, 0.76 + 0.10 * (ond - 0.5) + 0.05 * (bruit(202, 4, 60, 1.1) - 0.5), g) - biseau(e, 0.022, 0.36)
    for rx in (0.045, 0.955):
        for ry in (0.045, 0.955):
            q = np.hypot(x - rx, y - ry)
            g = g + 0.12 * (q < 0.016) - 0.30 * ligne(q - 0.018, 0.003, 0.002)
    c = tache(couleur(g), 203, 0.18)
    p = boite(x, y, 0.36, 0.44, 0.64, 0.56, 0.015)
    c = melange(c, [0.93, 0.93, 0.90], (p < 0) * 0.85)
    for k in range(5):
        q = boite(x, y, 0.385, 0.458 + 0.018 * k, 0.385 + [0.23, 0.17, 0.20, 0.12, 0.21][k], 0.466 + 0.018 * k)
        c = melange(c, [0.15, 0.15, 0.16], (q < 0) * 0.8)
    c = melange(c, [0.05, 0.055, 0.06], np.maximum(ligne(d, 0.012, 0.004), 0.7 * ligne(e, 0.005, 0.003)))
    c += rayures(204, 120, 0.12)[..., None]
    return grain(c, 205, 0.03)


@matiere("feuilles", (1.0, 1.0))
def feuilles():
    """Herbe et feuillage dense, vus de dessus."""
    from PIL import ImageDraw
    r = alea(211)
    im = Image.new("RGB", (N, N), (30, 52, 22))
    dr = ImageDraw.Draw(im)
    for k in range(1500):
        x, y, a = r.random() * N, r.random() * N, r.random() * 2 * math.pi
        l = r.uniform(36, 86)
        t = 0.30 + 0.70 * k / 1500
        col = tuple(int(255 * t * v) for v in (0.36 + 0.10 * r.random(), 0.60 + 0.10 * r.random(), 0.22))
        pts = []
        for s in np.linspace(0, 1, 9):
            pts.append((s * l, 0.22 * l * math.sin(math.pi * s ** 0.8)))
        for s in np.linspace(1, 0, 9):
            pts.append((s * l, -0.22 * l * math.sin(math.pi * s ** 0.8)))
        c, s_ = math.cos(a), math.sin(a)
        for ox in (-N, 0, N):
            for oy in (-N, 0, N):
                if -l < x + ox < N + l and -l < y + oy < N + l:
                    q = [(x + ox + u * c - v * s_, y + oy + u * s_ + v * c) for u, v in pts]
                    dr.polygon(q, fill=col, outline=tuple(int(v * 0.45) for v in col))
                    dr.line([q[0], q[8]], fill=tuple(int(v * 0.7) for v in col), width=2)
    return np.asarray(im, float) / 255


@matiere("eau", (1.4, 1.4), 256)
def eau():
    x, y = grille()
    r = alea(221)
    p = r.random((26, 2))
    d1 = np.full((N, N), 9.0)
    d2 = np.full((N, N), 9.0)
    wx, wy = x + 0.02 * np.sin(2 * np.pi * 3 * y), y + 0.02 * np.sin(2 * np.pi * 2 * x)
    for px, py in p:
        dx, dy = np.abs((wx - px + 0.5) % 1 - 0.5), np.abs((wy - py + 0.5) % 1 - 0.5)
        q = np.hypot(dx, dy)
        d2 = np.where(q < d1, d1, np.minimum(d2, q))
        d1 = np.minimum(d1, q)
    t = 1 - lisse(0.0, 0.055, d2 - d1)
    c = couleur(0.55 + 0.25 * bruit(222, 2, 12, 1.2), (0.25, 0.80, 0.85))
    return melange(c, [0.86, 1.0, 1.0], 0.75 * t)


# ---------------------------------------------------------------- images posées une fois
@matiere("etoiles", None, 1024)
def etoiles():
    r = alea(231)
    n = bruit(232, 1, 24, 1.7)
    m = bruit(233, 1, 18, 1.6)
    c = np.zeros((N, N, 3)) + np.array([0.012, 0.016, 0.045])
    c += (lisse(0.45, 1.0, n) ** 1.4)[..., None] * np.array([0.30, 0.10, 0.36])
    c += (lisse(0.55, 1.0, m) ** 1.6)[..., None] * np.array([0.05, 0.20, 0.36])
    for k in range(900):
        x, y = r.integers(0, N, 2)
        b = r.random() ** 3
        s = 1 if b < 0.5 else 2
        c[y:y + s, x:x + s] += (0.35 + 0.65 * b) * np.array([1, 0.97, 0.92] if r.random() < 0.6 else [0.75, 0.86, 1.0])
    for _ in range(26):
        x, y = r.integers(20, N - 20, 2)
        yy, xx = np.mgrid[-18:19, -18:19]
        q = np.exp(-(xx ** 2 + yy ** 2) / 7.0) + 0.5 * np.exp(-np.abs(xx) / 4.0 - yy ** 2 / 0.8) + 0.5 * np.exp(-np.abs(yy) / 4.0 - xx ** 2 / 0.8)
        c[y - 18:y + 19, x - 18:x + 19] += (q * r.uniform(0.5, 1))[..., None] * np.array([1, 0.96, 0.9])
    return c


def _ecran(graine, fond, trait):
    from PIL import ImageDraw
    r = alea(graine)
    n = 512
    im = Image.new("RGB", (n, n), tuple(int(255 * v) for v in fond))
    dr = ImageDraw.Draw(im)
    tr = lambda k: tuple(int(255 * (f + (t - f) * k)) for f, t in zip(fond, trait))
    for k in range(0, n, 32):
        dr.line([(k, 0), (k, n)], fill=tr(0.10), width=1)
        dr.line([(0, k), (n, k)], fill=tr(0.10), width=1)
    return im, dr, tr, r, n


def _fini(im):
    a = np.asarray(im.resize((N, N), Image.LANCZOS), float) / 255
    y = np.arange(N)[:, None, None]
    return a * (0.93 + 0.07 * np.sin(y * 2 * np.pi / 8))


@matiere("ecran_courbes", None, 256)
def ecran_courbes():
    im, dr, tr, r, n = _ecran(241, (0.02, 0.16, 0.17), (0.45, 1.0, 0.93))
    for k, a in enumerate((60, 34)):
        x = np.arange(20, n - 20, 4)
        v = 190 + 70 * k + a * np.sin(x / (28.0 + 9 * k)) * np.sin(x / 71.0 + k) + 8 * r.standard_normal(len(x))
        dr.line(list(zip(x.tolist(), v.tolist())), fill=tr(1.0 - 0.35 * k), width=5)
    for k in range(9):
        h = int(r.integers(20, 110))
        dr.rectangle([30 + 52 * k, n - 30 - h, 62 + 52 * k, n - 30], fill=tr(0.75))
    dr.rectangle([20, 20, 210, 44], fill=tr(0.85))
    dr.rectangle([20, 56, 150, 66], fill=tr(0.45))
    return _fini(im)


@matiere("ecran_cadrans", None, 256)
def ecran_cadrans():
    im, dr, tr, r, n = _ecran(242, (0.03, 0.15, 0.07), (0.50, 1.0, 0.55))
    for k in range(4):
        cx, cy = 130 + 250 * (k % 2), 130 + 250 * (k // 2)
        dr.ellipse([cx - 92, cy - 92, cx + 92, cy + 92], outline=tr(0.9), width=8)
        for a in range(0, 360, 30):
            c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
            dr.line([cx + 72 * c, cy + 72 * s, cx + 86 * c, cy + 86 * s], fill=tr(0.7), width=5)
        a = math.radians(r.uniform(200, 340))
        dr.line([cx, cy, cx + 66 * math.cos(a), cy + 66 * math.sin(a)], fill=tr(1), width=9)
        dr.ellipse([cx - 12, cy - 12, cx + 12, cy + 12], fill=tr(1))
    return _fini(im)


@matiere("ecran_texte", None, 256)
def ecran_texte():
    im, dr, tr, r, n = _ecran(243, (0.03, 0.12, 0.20), (0.55, 0.88, 1.0))
    y = 26
    while y < n - 30:
        x = 26 + 24 * int(r.integers(0, 3))
        while x < n - 80:
            l = int(r.integers(18, 90))
            dr.rectangle([x, y, min(n - 26, x + l), y + 11], fill=tr(r.uniform(0.35, 1)))
            x += l + 14
            if r.random() < 0.18:
                break
        y += 24
    return _fini(im)


@matiere("ecran_radar", None, 256)
def ecran_radar():
    im, dr, tr, r, n = _ecran(244, (0.02, 0.13, 0.08), (0.45, 1.0, 0.60))
    c = n // 2
    for q in (70, 140, 210):
        dr.ellipse([c - q, c - q, c + q, c + q], outline=tr(0.55), width=4)
    dr.line([c, 30, c, n - 30], fill=tr(0.4), width=3)
    dr.line([30, c, n - 30, c], fill=tr(0.4), width=3)
    a = np.asarray(im, float) / 255
    yy, xx = np.mgrid[0:n, 0:n] - c
    ang = (np.arctan2(yy, xx) - math.radians(-60)) % (2 * np.pi)
    sec = np.clip(1 - ang / 1.3, 0, 1) * (np.hypot(xx, yy) < 210)
    a = a + sec[..., None] * np.array([0.10, 0.62, 0.30])
    for _ in range(6):
        q, t = r.uniform(40, 200), r.uniform(0, 2 * math.pi)
        px, py = q * math.cos(t), q * math.sin(t)
        a = np.maximum(a, (np.hypot(xx - px, yy - py) < 9)[..., None] * np.array([0.75, 1, 0.8]))
    return _fini(Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)))


@matiere("grillage_vert", (0.55, 0.55), 256)
def grillage_vert():
    x, y = grille()
    n = 5
    d = np.minimum(np.abs((x * n + 0.5) % 1 - 0.5), np.abs((y * n + 0.5) % 1 - 0.5))
    t = 1 - lisse(0.045, 0.075, d)
    h = np.exp(-d * 9)
    return couleur(0.05 + 0.16 * h, (0.25, 1.0, 0.75)) + t[..., None] * np.array([0.62, 1.0, 0.86])


@matiere("porte", None)
def porte():
    x, y = grille()
    d = boite(x, y, 0.02, 0.0, 0.98, 1.0, 0.03)
    g = _tole(251, 0.80) + biseau(d, 0.03, 0.25)
    for k, (a, b) in enumerate(((0.60, 0.90), (0.10, 0.53))):
        e = boite(x, y, 0.12, a, 0.88, b, 0.04)
        g = g + np.where(e < 0, -0.07, 0) - biseau(e, 0.028, 0.45)
    c = tache(couleur(g, (0.90, 0.97, 1.0)), 253, 0.16)
    b = boite(x, y, 0.02, 0.545, 0.98, 0.585)
    t = ((x * 7 + y * 7) % 1 < 0.5) * 1.0
    c = np.where((b < 0)[..., None], np.where((t > 0)[..., None], [0.93, 0.72, 0.16], [0.10, 0.10, 0.11]), c)
    f = boite(x, y, 0.28, 0.19, 0.72, 0.43, 0.05)
    c = melange(c, [0.10, 0.17, 0.20], (f < 0) * 1.0)
    c = melange(c, [0.30, 0.46, 0.52], (f < 0) * lisse(0.10, 0.0, np.abs(x + y * 0.8 - 0.75)) * 0.8)
    c = melange(c, [0.05, 0.055, 0.06], np.maximum(ligne(d, 0.014, 0.004), ligne(f, 0.012, 0.004)))
    c += rayures(254, 90, 0.10)[..., None]
    return grain(c, 255, 0.03)


@matiere("bouche", None, 256)
def bouche():
    x, y = grille()
    d = boite(x, y, 0.0, 0.0, 1, 1, 0.05)
    e = boite(x, y, 0.11, 0.14, 0.89, 0.86, 0.03)
    g = 0.80 + biseau(d, 0.05, 0.35) - biseau(e, 0.03, 0.5)
    n = 5
    v = ((y - 0.14) / 0.72 * n) % 1
    lam = np.where(v < 0.58, 0.72 + 0.20 * (1 - v / 0.58), 0.05)
    c = np.where((e < 0)[..., None], couleur(lam, (0.93, 0.97, 1.0)), couleur(g, (0.93, 0.97, 1.0)))
    for rx in (0.055, 0.945):
        for ry in (0.07, 0.93):
            c = melange(c, [0.25, 0.27, 0.30], (np.hypot(x - rx, (y - ry) * 0.8) < 0.022) * 1.0)
    c = melange(c, [0.05, 0.055, 0.06], np.maximum(ligne(d, 0.02, 0.006), ligne(e, 0.012, 0.005)))
    return grain(c, 261, 0.04)


def fabriquer(dossier, noms=None):
    os.makedirs(dossier, exist_ok=True)
    for nom, (f, s) in IMAGES.items():
        if noms and nom not in noms:
            continue
        a = np.clip(f(), 0, 1)
        im = Image.fromarray((a * 255 + 0.5).astype(np.uint8)).resize((s, s), Image.LANCZOS)
        im.save(os.path.join(dossier, nom + ".png"))


if __name__ == "__main__":
    from concurrent.futures import ProcessPoolExecutor
    d, noms = sys.argv[1], (sys.argv[2].split(",") if len(sys.argv) > 2 else list(IMAGES))
    with ProcessPoolExecutor(4) as ex:
        list(ex.map(fabriquer, [d] * len(noms), [[n] for n in noms]))
    print(len(noms), "matières")
