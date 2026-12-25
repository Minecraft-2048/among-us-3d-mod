"""Lumière précalculée et fichier de carte (.au3c) lu par le mod.

Murs, plafonds et meubles : la lumière est rangée dans la couleur de chaque sommet. Sols : couleur douce par sommet, plus une
carte d'ombres fine pour toute la carte (« ombres.png » : noir plus ou moins opaque), pour des ombres nettes sous les meubles.
"""
import gzip
import os
import struct

import numpy as np
from PIL import Image

import lumiere

NORMAL, VITRE, LAMPE, SOL, CONTOUR = 0, 2, 3, 4, 5  # « genre » d'un triangle (1 est réservé)
FINESSE = 24  # points de la carte d'ombres par unité


def ton(v):
    """Même courbe que les aperçus : linéaire, puis les fortes lumières s'écrasent doucement vers le blanc."""
    v = np.maximum(v, 0)
    return np.where(v < 0.7, v, 0.7 + 0.3 * (1 - np.exp(-(v - 0.7) / 0.3)))


def _unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


def decouper(d, sel, lmax, tours=6):
    """Coupe en deux les arêtes plus longues que lmax (mêmes coupes des deux côtés d'une arête : pas de fente)."""
    g = {k: v[sel] for k, v in d.items()}
    fini = []
    for _ in range(tours):
        P = g["P"]
        l = np.linalg.norm(P - np.roll(P, -1, 1), axis=2)  # arête i : sommets i, i + 1
        m = l > lmax
        n = m.sum(1)
        fini.append({k: v[n == 0] for k, v in g.items()})
        if not (n > 0).any():
            g = None
            break
        out = []
        for motif in range(1, 8):
            bits = [bool(motif >> i & 1) for i in range(3)]
            s = (m == bits).all(1)
            if not s.any():
                continue
            h = {k: v[s] for k, v in g.items()}
            c = {}
            for k in ("P", "N", "U"):
                a = h[k]
                mil = (a + np.roll(a, -1, 1)) / 2
                c[k] = np.concatenate([a, _unit(mil) if k == "N" else mil], 1)  # 0 1 2 coins, 3 4 5 milieux
            nb = sum(bits)
            if nb == 3:
                T = [(0, 3, 5), (3, 1, 4), (5, 4, 2), (3, 4, 5)]
            elif nb == 1:
                i = bits.index(True)
                T = [(i, 3 + i, (i + 2) % 3), (3 + i, (i + 1) % 3, (i + 2) % 3)]
            else:
                i = bits.index(False)  # arête i intacte ; milieux des deux autres
                a, b, e = i, (i + 1) % 3, (i + 2) % 3
                T = [(a, b, 3 + b), (a, 3 + b, 3 + e), (3 + e, 3 + b, e)]
            for t in T:
                q = {k: v for k, v in h.items()}
                for k in ("P", "N", "U"):
                    q[k] = c[k][:, list(t)]
                out.append(q)
        g = {k: np.concatenate([q[k] for q in out]) for k in g}
    if g is not None:
        fini.append(g)
    return {k: np.concatenate([q[k] for q in fini]) for k in d}


def fusion(*ds):
    return {k: np.concatenate([d[k] for d in ds]) for k in ds[0]}


def retourner(d, bin_):
    """Faces dont la normale regarde l'intérieur d'un meuble : retournées vers le côté que l'on voit, celui qui reçoit la lumière.
    Décidé pour toutes les faces d'une pièce qui regardent du même côté : une seule peut être cachée par un objet posé devant.
    Murs et sols sont déjà bons."""
    P = d["P"]
    f = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0])
    aire = np.linalg.norm(f, axis=1)
    f = _unit(f)
    # sens des sommets accordé à la normale
    inv = (f * d["N"].mean(1)).sum(1) < 0
    c = P.mean(1)
    n = np.where(inv[:, None], -f, f)
    ret, enfoui = np.zeros(len(P), bool), np.zeros(len(P), bool)
    m = np.flatnonzero(d["groupe"] > 0)
    ea, a = lumiere.cuire(bin_, c[m] + n[m] * 0.004, n[m], 12, 1, True)
    eb, b = lumiere.cuire(bin_, c[m] - n[m] * 0.004, -n[m], 12, 1, True)
    _, k = np.unique(np.concatenate([d["piece"][m, None], np.round(n[m] * 4).astype(int)], 1), axis=0, return_inverse=True)
    k = k.reshape(-1)
    moy = lambda v: np.bincount(k, v * aire[m]) / np.maximum(np.bincount(k, aire[m]), 1e-12)
    ga, gb, la, lb = moy(a), moy(b), moy(ea.mean(1)), moy(eb.mean(1))
    # enfouie d'un côté et libre de l'autre, ou dans le noir (dedans du meuble) d'un côté et éclairée de l'autre
    ret[m] = ((ga < 0.03) & (gb > 0.08) & (gb > 3 * ga) | (la < 0.12 * lb) & (lb > 0.02) & (gb > 0.03))[k]
    enfoui[m] = np.maximum(a, b) < 0.01
    d["N"][ret] *= -1
    tourne = inv ^ ret
    for k in ("P", "N", "U"):
        d[k][tourne] = d[k][tourne][:, ::-1]
    print("    %d faces retournées sur %d, %d enfouies" % (ret.sum(), len(m), (enfoui & (aire > 1e-9)).sum()))
    return d


def cuire_sommets(d, bin_, rayons=40):
    """Éclairement (n triangles, 3 coins, 3) : moyenne de points un peu rentrés dans chaque triangle voisin."""
    n = len(d["P"])
    P, N = d["P"].reshape(-1, 3), _unit(d["N"].reshape(-1, 3))
    C = np.repeat(d["P"].mean(1), 3, 0)
    cle = np.concatenate([np.round(P / 0.001), np.round(N * 6)], 1).astype(np.int32)
    _, inv = np.unique(cle, axis=0, return_inverse=True)
    inv = inv.reshape(-1)
    m = inv.max() + 1
    # au plus trois coins par sommet, pris au hasard
    r = np.random.default_rng(5)
    o = np.lexsort((r.random(len(inv)), inv))
    s = inv[o]
    deb = np.r_[0, np.flatnonzero(s[1:] != s[:-1]) + 1]
    rang = np.arange(len(s)) - np.repeat(deb, np.diff(np.r_[deb, len(s)]))
    pris = o[rang < 3]
    v = C[pris] - P[pris]
    l = np.linalg.norm(v, axis=1, keepdims=True)
    Q = P[pris] + v * np.minimum(0.3, 0.05 / np.maximum(l, 1e-6)) + N[pris] * 0.005
    E, libre = lumiere.cuire(bin_, Q, N[pris], rayons, 3)
    w = np.clip((libre - 0.008) / 0.04, 1e-4, 1)
    som, tot = np.zeros((m, 3)), np.zeros(m)
    np.add.at(som, inv[pris], E * w[:, None])
    np.add.at(tot, inv[pris], w)
    E = som / tot[:, None]
    # adoucissement le long des surfaces continues : enlève le grain du calcul sans toucher aux vraies ombres
    I = inv.reshape(-1, 3)
    a = np.concatenate([I[:, 0], I[:, 1], I[:, 2]])
    b = np.concatenate([I[:, 1], I[:, 2], I[:, 0]])
    a, b = np.r_[a, b], np.r_[b, a]
    conf = np.minimum(tot, 1.0)
    for _ in range(2):
        la, lb = E[a].mean(1), E[b].mean(1)
        ww = conf[b] * np.exp(-((la - lb) / (0.25 * np.maximum(la, lb) + 0.03)) ** 2) * 0.5
        som, t = E * conf[:, None] * 2 + 0, conf * 2 + 0
        np.add.at(som, a, E[b] * ww[:, None])
        np.add.at(t, a, ww)
        E = np.where(t[:, None] > 1e-6, som / np.maximum(t, 1e-6)[:, None], E)
    # sommets enfouis : lumière des voisins
    mort = tot < 0.02
    for _ in range(4):
        if not mort.any():
            break
        s_, t = np.zeros((m, 3)), np.zeros(m)
        ok = mort[a] & ~mort[b]
        np.add.at(s_, a[ok], E[b[ok]])
        np.add.at(t, a[ok], 1)
        k = mort & (t > 0)
        E[k] = s_[k] / t[k][:, None]
        mort &= ~k
    return E[inv].reshape(n, 3, 3)


# ---------------------------------------------------------------- sols
def flou(a, sigma):
    """Flou gaussien d'une image (h, w) ou (h, w, c), bords prolongés."""
    k = int(np.ceil(3 * sigma))
    g = np.exp(-0.5 * (np.arange(-k, k + 1) / sigma) ** 2)
    g /= g.sum()
    for ax in (0, 1):
        p = [(0, 0)] * a.ndim
        p[ax] = (k, k)
        q = np.pad(a, p, mode="edge")
        a = sum(g[i] * np.take(q, np.arange(i, i + a.shape[ax]), axis=ax) for i in range(2 * k + 1))
    return a


def etaler(a, ok, tours):
    """Prolonge les valeurs valides autour d'elles."""
    a, ok = a.copy(), ok.copy()
    for _ in range(tours):
        if ok.all():
            break
        s, t = np.zeros_like(a), np.zeros(ok.shape)
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0), (1, 1), (-1, -1), (1, -1), (-1, 1)):
            o = np.roll(ok, (dy, dx), (0, 1))
            s += np.roll(a, (dy, dx), (0, 1)) * o[..., None]
            t += o
        k = ~ok & (t > 0)
        a[k] = s[k] / t[k][:, None]
        ok |= k
    return a


def maximum(a, r):
    """Maximum local dans un carré de rayon r."""
    for ax in (0, 1):
        p = [(r, r) if i == ax else (0, 0) for i in range(2)]
        q = np.pad(a, p, mode="edge")
        a = np.max([np.take(q, np.arange(i, i + a.shape[ax]), axis=ax) for i in range(2 * r + 1)], 0)
    return a


class Sols:
    """Lumière des sols sur une grille fine. « salles » : [(contour, couleur moyenne du sol, z)] ; ce qui n'est pas du sol reste vide."""

    def __init__(self, salles, dedans, bin_, rayons=48):
        xs = [p[0] for s in salles for p in s[0]]
        ys = [p[1] for s in salles for p in s[0]]
        self.x0, self.y0 = np.floor(min(xs)) - 0.5, np.floor(min(ys)) - 0.5
        self.w = int(np.ceil((max(xs) + 0.5 - self.x0) * FINESSE / 4) * 4)
        self.h = int(np.ceil((max(ys) + 0.5 - self.y0) * FINESSE / 4) * 4)
        gx, gy = np.meshgrid(self.x0 + (np.arange(self.w) + 0.5) / FINESSE, self.y0 + (np.arange(self.h) + 0.5) / FINESSE)
        self.salle = np.full((self.h, self.w), -1)
        teinte = np.ones((self.h, self.w, 3))
        for i, (pts, t, z) in enumerate(salles):
            m = masque(pts, gx, gy) & (self.salle < 0)
            self.salle[m] = i if z == 0 else -2
            teinte[m] = t
        ok = self.salle >= 0
        P = np.stack([gx[ok], gy[ok], np.full(ok.sum(), 0.005)], 1)
        N = np.tile([0.0, 0, 1], (len(P), 1))
        E, libre = lumiere.cuire(bin_, P, N, rayons, 3)
        self.E = np.zeros((self.h, self.w, 3))
        self.E[ok] = E
        bon = np.zeros_like(ok)
        bon[ok] = libre > 0.02
        # grain du calcul : moyenne avec les voisins semblables
        for _ in range(2):
            s, t = self.E * bon[..., None] * 1.0, bon * 1.0
            L = self.E.mean(2)
            for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0), (1, 1), (-1, -1), (1, -1), (-1, 1)):
                r = np.roll(L, (dy, dx), (0, 1))
                w = np.roll(bon, (dy, dx), (0, 1)) * bon * np.exp(-((L - r) / (0.22 * np.maximum(L, r) + 0.02)) ** 2) * 0.8
                s += np.roll(self.E, (dy, dx), (0, 1)) * w[..., None]
                t += w
            self.E = np.where(t[..., None] > 0, s / np.maximum(t, 1e-9)[..., None], self.E)
        self.E = etaler(self.E, bon, 14)
        plein = etaler(teinte * ok[..., None], ok, 14)
        c = ton(plein * self.E) / np.maximum(plein, 0.02)
        self.lum = c.max(2)
        doux = flou(c, 0.35 * FINESSE)
        self.hue = doux / np.maximum(doux.max(2, keepdims=True), 1e-6)
        self.haut = np.clip(flou(maximum(self.lum, int(0.35 * FINESSE)), 0.4 * FINESSE), 0.02, 1.0)
        self.haut = np.maximum(self.haut, flou(self.lum, 1.0) * 0.98)
        self.haut = flou(self.haut, 0.12 * FINESSE)

    def lire(self, a, x, y):
        u, v = np.clip((x - self.x0) * FINESSE - 0.5, 0, self.w - 1.001), np.clip((y - self.y0) * FINESSE - 0.5, 0, self.h - 1.001)
        i, j = u.astype(int), v.astype(int)
        f, g = (u - i)[..., None], (v - j)[..., None]
        b = a if a.ndim == 3 else a[..., None]
        r = (b[j, i] * (1 - f) + b[j, i + 1] * f) * (1 - g) + (b[j + 1, i] * (1 - f) + b[j + 1, i + 1] * f) * g
        return r if a.ndim == 3 else r[..., 0]

    def ombres(self, chemin):
        """Image noire dont l'opacité assombrit le sol (rangée 0 en haut = nord)."""
        a = np.clip(1 - self.lum / self.haut, 0, 1)
        im = np.zeros((self.h, self.w, 4), np.uint8)
        im[..., 3] = np.round(a * 255)
        Image.fromarray(im[::-1], "RGBA").save(chemin, optimize=True)
        return os.path.getsize(chemin)

    def ambiance(self, pas=0.5):
        """Couleur de la lumière à hauteur des personnages, sur une grille large."""
        w, h = int(np.ceil(self.w / FINESSE / pas)), int(np.ceil(self.h / FINESSE / pas))
        gx, gy = np.meshgrid(self.x0 + (np.arange(w) + 0.5) * pas, self.y0 + (np.arange(h) + 0.5) * pas)
        c = self.lire(flou(self.E, 0.4 * FINESSE), gx, gy)
        return w, h, pas, np.round(np.clip(ton(c), 0, 1) * 255).astype(np.uint8)


def masque(pts, gx, gy):
    m = np.zeros(gx.shape, bool)
    n = len(pts)
    for i in range(n):
        (x0, y0), (x1, y1) = pts[i][:2], pts[(i + 1) % n][:2]
        if y0 == y1:
            continue
        c = (y0 > gy) != (y1 > gy)
        m ^= c & (gx < x0 + (x1 - x0) * (gy - y0) / (y1 - y0))
    return m


# ---------------------------------------------------------------- contours noirs
def contours(d, sel, epais=0.011, mini=0.035):
    """Coque noire un peu plus grande que chaque meuble, dont on ne voit que l'intérieur : le trait d'un dessin animé.
    Les très petites pièces (touches, vis) n'en ont pas : elles deviendraient des taches."""
    P, G = d["P"][sel], np.unique(d["piece"][sel], return_inverse=True)[1].reshape(-1)
    if len(P) == 0:
        return np.zeros((0, 3, 3)), np.zeros(0, int)
    f = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0])
    a = np.linalg.norm(f, axis=1)
    q = np.round(P / 0.0015).astype(np.int64)
    # faces en double dos à dos : une seule coque
    cle = np.concatenate([np.sort(q.reshape(-1, 3).view([("", q.dtype)] * 3).reshape(-1, 3), 1).view(q.dtype).reshape(-1, 9), G[:, None]], 1)
    _, u = np.unique(cle, axis=0, return_index=True)
    u = u[a[u] > 1e-10]
    P, G, f, a, q = P[u], G[u], f[u], a[u], q[u]
    n = f / a[:, None]
    _, inv = np.unique(np.concatenate([q.reshape(-1, 3), np.repeat(G, 3)[:, None]], 1), axis=0, return_inverse=True)
    inv = inv.reshape(-1, 3)
    m = inv.max() + 1
    e = [P[:, (i + 1) % 3] - P[:, i] for i in range(3)]
    N = np.zeros((m, 3))
    for i in range(3):
        u1, u2 = _unit(e[i]), _unit(-e[i - 1])
        ang = np.arccos(np.clip((u1 * u2).sum(1), -1, 1))
        np.add.at(N, inv[:, i], n * ang[:, None])
    force = np.linalg.norm(N, axis=1)
    N = _unit(N)
    # aux arêtes vives, on pousse un peu plus pour que le trait garde son épaisseur
    c = np.ones(m)
    for i in range(3):
        np.minimum.at(c, inv[:, i], (N[inv[:, i]] * n).sum(1))
    c = np.clip(c, 0.45, 1)
    # taille du morceau : trait plus fin sur les petits objets
    t = np.zeros(G.max() + 1)
    lo, hi = np.full((G.max() + 1, 3), 1e9), np.full((G.max() + 1, 3), -1e9)
    for i in range(3):
        np.minimum.at(lo, G, P[:, i])
        np.maximum.at(hi, G, P[:, i])
    t = np.sort(np.maximum(hi - lo, 0), 1)[:, 1]  # deuxième dimension : un câble long et fin reste fin
    ep = np.clip(t * 0.045, 0.0025, epais)[G]
    Q = P + (N[inv] / c[inv][..., None]) * ep[:, None, None] * (force[inv] > 1e-3)[..., None]
    g = t[G] > mini
    return Q[g], u[g]


# ---------------------------------------------------------------- fichier
def _souder(P, U, C, G):
    """Sommets partagés : (positions en millièmes, uv, couleurs, meuble, triangles)."""
    k = np.concatenate([P.reshape(-1, 3), U.reshape(-1, 2), C.reshape(-1, 3), np.repeat(G, 3)[:, None]], 1).astype(np.int64)
    s, inv = np.unique(k, axis=0, return_inverse=True)
    I = inv.reshape(-1, 3)
    ok = (I[:, 0] != I[:, 1]) & (I[:, 1] != I[:, 2]) & (I[:, 0] != I[:, 2])
    I = I[ok]
    # ordre d'apparition : fichier plus compact et cache du processeur graphique mieux servi
    premier = np.full(len(s), len(I) * 3)
    np.minimum.at(premier, I.reshape(-1), np.arange(I.size))
    o = np.argsort(premier, kind="stable")
    o = o[premier[o] < len(I) * 3]
    rang = np.full(len(s), -1)
    rang[o] = np.arange(len(o))
    s = s[o]
    return s[:, :3], s[:, 3:5], s[:, 5:8], s[:, 8:9], rang[I]


class Ecrivain:
    def __init__(self):
        self.b = []

    def f(self, fmt, *a):
        self.b.append(struct.pack("<" + fmt, *a))

    def texte(self, s):
        s = s.encode("utf-8")
        self.f("i", len(s))
        self.b.append(s)

    def tableau(self, a, t):
        self.b.append(np.ascontiguousarray(a.astype(t)).tobytes())

    def colonnes(self, a, t):
        """Colonne par colonne, en écarts successifs : se compresse bien mieux."""
        a = a.astype(np.int64)
        d = np.diff(a, axis=0, prepend=np.zeros((1, a.shape[1]), np.int64))
        self.b.append(np.ascontiguousarray(d.T.astype(t)).tobytes())


def ecrire(chemin, credit, salles, passages, lampes, bouches, noms_tex, sols, morceaux):
    """salles : [(nom, hauteur, reflet, fosse, [(x, y, mur, nord)])] ; morceaux : [(salle, texture, genre, éclat propre, P, U, C, meuble)]."""
    w = Ecrivain()
    w.b.append(b"AU3C")
    w.f("i", 1)
    w.texte(credit)
    w.f("i", len(salles))
    for nom, h, reflet, fosse, pts in salles:
        w.texte(nom)
        w.f("ffBi", h, reflet, fosse, len(pts))
        for x, y, mur, nord in pts:
            w.f("ffBB", x, y, mur, nord)
    w.f("i", len(passages))
    for a, b, p, q in passages:
        w.f("hhffff", a, b, *p, *q)
    w.f("i", len(lampes))
    for s, c, lx, ly, col in lampes:
        w.f("h3fff3f", s, *c, lx, ly, *col)
    w.f("i", len(bouches))
    for x, y in bouches:
        w.f("ff", x, y)
    w.f("i", len(noms_tex))
    for n in noms_tex:
        w.texte(n)
    w.f("ffiif", sols.x0, sols.y0, sols.w, sols.h, FINESSE)
    aw, ah, pas, amb = sols.ambiance()
    w.f("iif", aw, ah, pas)
    w.tableau(amb, np.uint8)
    w.f("i", len(morceaux))
    nv = nt = 0
    for s, t, genre, eclat, P, U, C, G in morceaux:
        U = U - np.floor(U.min(1, keepdims=True) + 1e-6)  # la matière se répète : seules les fractions comptent
        p, u, c, g, I = _souder(np.round(P * 1000), np.round(np.clip(U, 0, 15.9) * 4096), np.round(np.clip(C, 0, 1) * 255), G)
        w.f("hhBBii", s, t, genre, eclat, len(p), len(I))
        w.colonnes(p, np.int16)
        w.colonnes(u, np.uint16)
        w.colonnes(c, np.uint8)
        w.colonnes(g, np.uint16)
        w.colonnes(I.reshape(-1, 1), np.uint16 if len(p) < 65536 else np.uint32)
        nv += len(p)
        nt += len(I)
    with open(chemin, "wb") as f:
        with gzip.GzipFile(filename="", fileobj=f, mode="wb", compresslevel=9, mtime=0) as z:
            z.write(b"".join(w.b))
    print("%s : %d morceaux, %d sommets, %d triangles, %d Ko" % (os.path.basename(chemin), len(morceaux), nv, nt, os.path.getsize(chemin) // 1024))
