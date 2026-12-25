"""Outils de géométrie des cartes 3D : accumulation de triangles, sols découpés, murs moulurés, déformation d'une salle."""
import math

import numpy as np


class Maille:
    """Triangles : positions, normales, coordonnées de texture, matière, teinte, éclat propre (0 = éclairé par la salle)."""

    CHAMPS = ("P", "N", "U", "tex", "teinte", "eclat", "salle", "groupe", "piece", "genre")

    def __init__(self):
        self.d = {c: [] for c in self.CHAMPS}
        self.salle = 0
        self.groupe = 0  # meuble entier (0 : murs, sols, plafonds)
        self.piece = 0  # partie d'un seul tenant de ce meuble : règle l'épaisseur du trait noir

    def ajoute(self, P, N=None, U=None, tex="", teinte=(1, 1, 1), eclat=0.0, genre=0):
        P = np.asarray(P, float).reshape(-1, 3, 3)
        n = len(P)
        if n == 0:
            return
        if N is None:
            f = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0])
            f /= np.maximum(np.linalg.norm(f, axis=1, keepdims=True), 1e-12)
            N = np.repeat(f[:, None], 3, 1)
        d = self.d
        d["P"].append(P)
        d["N"].append(np.asarray(N, float).reshape(-1, 3, 3))
        d["U"].append(np.zeros((n, 3, 2)) if U is None else np.asarray(U, float).reshape(-1, 3, 2))
        d["tex"].append(np.full(n, tex, dtype="U20") if isinstance(tex, str) else np.asarray(tex))
        t = np.asarray(teinte, float)
        d["teinte"].append(np.tile(t, (n, 1)) if t.ndim == 1 else t)
        d["eclat"].append(np.full(n, eclat, float) if np.isscalar(eclat) else np.asarray(eclat, float))
        d["salle"].append(np.full(n, self.salle, int))
        d["groupe"].append(np.full(n, self.groupe, int))
        d["piece"].append(np.full(n, self.piece, int))
        d["genre"].append(np.full(n, genre, int))

    def quad(self, a, b, c, e, ua=(0, 0), ub=(1, 0), uc=(1, 1), ue=(0, 1), **k):
        """Quadrilatère a b c e (sens direct vu de dehors)."""
        self.ajoute([[a, b, c], [a, c, e]], None, [[ua, ub, uc], [ua, uc, ue]], **k)

    def pave(self, lo, hi, tex="metal", teinte=(1, 1, 1), eclat=0.0, pas=1.0, faces="xXyYzZ", image=False, biseau=0.0, genre=0):
        """Boîte droite ; « pas » = unités par répétition de la matière ; image = une image entière par face."""
        x0, y0, z0 = lo
        x1, y1, z1 = hi
        F = {"Z": [(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], "z": [(x0, y1, z0), (x1, y1, z0), (x1, y0, z0), (x0, y0, z0)],
             "y": [(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], "Y": [(x1, y1, z0), (x0, y1, z0), (x0, y1, z1), (x1, y1, z1)],
             "x": [(x0, y1, z0), (x0, y0, z0), (x0, y0, z1), (x0, y1, z1)], "X": [(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)]}
        for f in faces:
            a, b, c, e = [np.array(p, float) for p in F[f]]
            l, h = np.linalg.norm(b - a), np.linalg.norm(e - a)
            u = (1, 1) if image else (l / pas, h / pas)
            self.quad(a, b, c, e, (0, 0), (u[0], 0), u, (0, u[1]), tex=tex, teinte=teinte, eclat=eclat, genre=genre)

    def barre(self, a, b, larg, haut, tex="metal", teinte=(1, 1, 1), eclat=0.0, pas=1.0, genre=0):
        """Barre droite de section larg x haut (haut = verticale) entre deux points du sol ou en l'air."""
        a, b = np.array(a, float), np.array(b, float)
        d = b - a
        l = np.linalg.norm(d)
        d /= l
        n = np.cross((0, 0, 1), d)
        n /= max(np.linalg.norm(n), 1e-9)
        v = np.cross(d, n)
        C = lambda t, s, h: a + d * l * t + n * larg / 2 * s + v * haut / 2 * h
        for (s0, h0), (s1, h1) in (((-1, -1), (1, -1)), ((1, -1), (1, 1)), ((1, 1), (-1, 1)), ((-1, 1), (-1, -1))):
            k = larg if h0 == h1 else haut
            self.quad(C(0, s1, h1), C(1, s1, h1), C(1, s0, h0), C(0, s0, h0), (0, k / pas), (l / pas, k / pas), (l / pas, 0), (0, 0),
                      tex=tex, teinte=teinte, eclat=eclat, genre=genre)
        for t, g in ((0, 1), (1, -1)):
            q = [C(t, -1, -1), C(t, -1, 1), C(t, 1, 1), C(t, 1, -1)]
            q = q if g > 0 else q[::-1]
            self.quad(*q, tex=tex, teinte=teinte, eclat=eclat, genre=genre)

    def cylindre(self, c, r, z0, z1, n=24, tex="metal", teinte=(1, 1, 1), eclat=0.0, pas=1.0, r1=None, dessus=True, genre=0):
        r1 = r if r1 is None else r1
        a = np.linspace(0, 2 * math.pi, n + 1)
        cs, sn = np.cos(a), np.sin(a)
        P, N, U = [], [], []
        for i in range(n):
            q = [(c[0] + r * cs[i], c[1] + r * sn[i], z0), (c[0] + r * cs[i + 1], c[1] + r * sn[i + 1], z0),
                 (c[0] + r1 * cs[i + 1], c[1] + r1 * sn[i + 1], z1), (c[0] + r1 * cs[i], c[1] + r1 * sn[i], z1)]
            m = [(cs[i], sn[i], 0), (cs[i + 1], sn[i + 1], 0)]
            u0, u1 = a[i] * r / pas, a[i + 1] * r / pas
            P += [[q[0], q[1], q[2]], [q[0], q[2], q[3]]]
            N += [[m[0], m[1], m[1]], [m[0], m[1], m[0]]]
            U += [[(u0, 0), (u1, 0), (u1, (z1 - z0) / pas)], [(u0, 0), (u1, (z1 - z0) / pas), (u0, (z1 - z0) / pas)]]
        self.ajoute(P, N, U, tex=tex, teinte=teinte, eclat=eclat, genre=genre)
        if dessus:
            P = [[(c[0], c[1], z1), (c[0] + r1 * cs[i], c[1] + r1 * sn[i], z1), (c[0] + r1 * cs[i + 1], c[1] + r1 * sn[i + 1], z1)] for i in range(n)]
            U = [[(0.5, 0.5), (0.5 + r1 * cs[i] / pas, 0.5 + r1 * sn[i] / pas), (0.5 + r1 * cs[i + 1] / pas, 0.5 + r1 * sn[i + 1] / pas)] for i in range(n)]
            self.ajoute(P, None, U, tex=tex, teinte=teinte, eclat=eclat, genre=genre)

    def fini(self):
        return {c: np.concatenate(v) for c, v in self.d.items()}


# ---------------------------------------------------------------- sols et plafonds
def _coupe(poly, axe, v, garde_bas):
    """Coupe un polygone convexe par x = v (axe 0) ou y = v (axe 1)."""
    out = []
    n = len(poly)
    for i in range(n):
        a, b = poly[i], poly[(i + 1) % n]
        da, db = a[axe] - v, b[axe] - v
        if not garde_bas:
            da, db = -da, -db
        if da <= 0:
            out.append(a)
        if (da < 0 < db) or (db < 0 < da):
            t = da / (da - db)
            p = [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t]
            p[axe] = v
            out.append(tuple(p))
    return out


def carreler(pts, pas):
    """Polygone quelconque découpé en petits morceaux convexes alignés sur une grille de « pas »."""
    n = len(pts)
    ys = sorted({round(p[1], 5) for p in pts} | {round(k * pas, 5) for k in range(math.ceil(min(p[1] for p in pts) / pas), math.floor(max(p[1] for p in pts) / pas) + 1)})
    out = []
    for ya, yb in zip(ys, ys[1:]):
        if yb - ya < 1e-4:
            continue
        ym = (ya + yb) / 2
        c = []
        for i in range(n):
            (x0, y0), (x1, y1) = pts[i][:2], pts[(i + 1) % n][:2]
            if (y0 > ym) != (y1 > ym):
                f = lambda y: x0 + (x1 - x0) * (y - y0) / (y1 - y0)
                c.append((f(ym), f(ya), f(yb)))
        c.sort()
        for g, d in zip(c[0::2], c[1::2]):
            trap = [(g[1], ya), (d[1], ya), (d[2], yb), (g[2], yb)]
            x0, x1 = min(g[1], g[2]), max(d[1], d[2])
            cx = [k * pas for k in range(math.ceil((x0 + 1e-6) / pas), math.floor((x1 - 1e-6) / pas) + 1)]
            reste = trap
            for v in cx:
                bout = _coupe(reste, 0, v, True)
                reste = _coupe(reste, 0, v, False)
                if len(bout) >= 3:
                    out.append(bout)
                if len(reste) < 3:
                    break
            if len(reste) >= 3:
                out.append(reste)
    res = []
    for q in out:
        r = [q[i] for i in range(len(q)) if math.hypot(q[i][0] - q[i - 1][0], q[i][1] - q[i - 1][1]) > 1e-5]
        if len(r) >= 3:
            res.append(r)
    return res


def dalle(m, pts, z, tex, teinte, taille, pas=0.25, angle=0.0, vers_haut=True, trous=None, **k):
    """Sol (ou plafond) d'un contour : « taille » = unités couvertes par la matière."""
    ca, sa = math.cos(math.radians(angle)), math.sin(math.radians(angle))
    P, U = [], []
    uv = lambda x, y: ((x * ca + y * sa) / taille[0], (-x * sa + y * ca) / taille[1])
    for q in carreler(pts, pas):
        if trous and trous(sum(p[0] for p in q) / len(q), sum(p[1] for p in q) / len(q)):
            continue
        for i in range(1, len(q) - 1):
            t = [q[0], q[i], q[i + 1]]
            if not vers_haut:
                t = t[::-1]
            P.append([(p[0], p[1], z) for p in t])
            U.append([uv(*p) for p in t])
    m.ajoute(P, None, U, tex=tex, teinte=teinte, **k)


# ---------------------------------------------------------------- murs
def normales(pts):
    """Normale vers l'intérieur de chaque bord (contour en sens direct)."""
    out = []
    for i in range(len(pts)):
        (x0, y0), (x1, y1) = pts[i][:2], pts[(i + 1) % len(pts)][:2]
        l = math.hypot(x1 - x0, y1 - y0)
        out.append((-(y1 - y0) / l, (x1 - x0) / l))
    return out


def decale(pts, i, bout, o, mur):
    """Point du bord i (bout 0 ou 1) décalé de o vers l'intérieur, en onglet avec le mur voisin s'il y en a un."""
    n = len(pts)
    ns = normales(pts)
    a = pts[(i + bout) % n]
    ni = ns[i]
    j = (i - 1) % n if bout == 0 else (i + 1) % n
    if not mur[j]:
        return a[0] + ni[0] * o, a[1] + ni[1] * o
    nj = ns[j]
    k = 1 + ni[0] * nj[0] + ni[1] * nj[1]
    if k < 0.2:
        return a[0] + ni[0] * o, a[1] + ni[1] * o
    return a[0] + (ni[0] + nj[0]) * o / k, a[1] + (ni[1] + nj[1]) * o / k


def murs(m, pts, profil, haut_passage, pas=0.3, panneau=1.1):
    """Extrude un profil le long des murs. profil : [(o0, z0, o1, z1, matière, teinte, hauteur de matière ou None, éclat)] du bas vers
    le haut (o = saillie). Au-dessus d'un passage, le mur reprend à « haut_passage »."""
    n = len(pts)
    mur = [p[2] == "M" for p in pts]
    tous = [True] * n
    for i in range(n):
        l = math.hypot(pts[(i + 1) % n][0] - pts[i][0], pts[(i + 1) % n][1] - pts[i][1])
        nb = max(1, round(l / panneau))
        col = max(1, math.ceil(l / pas))
        for (o0, z0, o1, z1, tex, teinte, hm, ecl) in profil:
            if not mur[i]:
                if z1 <= haut_passage + 1e-3:
                    continue
                if z0 < haut_passage:
                    t = (haut_passage - z0) / (z1 - z0)
                    o0, z0 = o0 + (o1 - o0) * t, haut_passage
            voisins = tous if z0 >= haut_passage - 1e-3 else mur
            A0, B0 = np.array(decale(pts, i, 0, o0, voisins)), np.array(decale(pts, i, 1, o0, voisins))
            A1, B1 = np.array(decale(pts, i, 0, o1, voisins)), np.array(decale(pts, i, 1, o1, voisins))
            h = math.hypot(z1 - z0, o1 - o0)
            lig = max(1, math.ceil(h / pas))
            t = np.linspace(0, 1, col + 1)
            s = np.linspace(0, 1, lig + 1)
            bas = A0 + (B0 - A0) * t[:, None]
            hau = A1 + (B1 - A1) * t[:, None]
            P, U = [], []
            for r in range(lig):
                for c in range(col):
                    f = lambda c, r: tuple(bas[c] + (hau[c] - bas[c]) * s[r]) + (z0 + (z1 - z0) * s[r],)
                    v = (lambda r: s[r] if hm is None else (z0 + (z1 - z0) * s[r]) / hm)
                    a, b, cc, e = f(c, r), f(c + 1, r), f(c + 1, r + 1), f(c, r + 1)
                    ua, ub, uc, ue = (t[c] * nb, v(r)), (t[c + 1] * nb, v(r)), (t[c + 1] * nb, v(r + 1)), (t[c] * nb, v(r + 1))
                    P += [[b, a, e], [b, e, cc]]
                    U += [[ub, ua, ue], [ub, ue, uc]]
            m.ajoute(P, None, U, tex=tex, teinte=teinte, eclat=ecl)


# ---------------------------------------------------------------- déformation d'une salle (coordonnées de la valeur moyenne)
def poids(pts, Q):
    """Poids de chaque coin du contour pour chaque point : exacts sur les bords, lisses dedans."""
    V = np.array([p[:2] for p in pts], float)
    Q = np.asarray(Q, float).reshape(-1, 2)
    n = len(V)
    d = V[None] - Q[:, None]
    r = np.linalg.norm(d, axis=2)
    e = np.roll(d, -1, 1)
    re = np.roll(r, -1, 1)
    cr = d[..., 0] * e[..., 1] - d[..., 1] * e[..., 0]
    do = (d * e).sum(2)
    W = np.zeros((len(Q), n))
    L = np.linalg.norm(np.roll(V, -1, 0) - V, axis=1)
    bord = (np.abs(cr) <= 1e-4 * L[None]) & (do <= 1e-9 + 1e-4 * L[None] ** 2)
    sur = bord.any(1)
    dedans = ~sur
    if dedans.any():
        t = np.where(np.abs(cr) > 1e-12, (r * re - do) / np.where(np.abs(cr) > 1e-12, cr, 1), 0)[dedans]
        w = (np.roll(t, 1, 1) + t) / np.maximum(r[dedans], 1e-9)
        W[dedans] = w / w.sum(1, keepdims=True)
    for k in np.where(sur)[0]:
        i = int(np.argmax(bord[k]))
        t = np.clip(np.dot(Q[k] - V[i], V[(i + 1) % n] - V[i]) / L[i] ** 2, 0, 1)
        W[k, i] += 1 - t
        W[k, (i + 1) % n] += t
    return W


def deforme(avant, apres, Q):
    return poids(avant, Q) @ np.array([p[:2] for p in apres], float)
