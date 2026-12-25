"""Meubles et machines de The Skeld, pris dans le modèle « Among Us - Map "The Skeld" » de Pablopcb (CC-BY 4.0) :
https://sketchfab.com/3d-models/among-us-map-the-skeld-59a93886f9e74ff6836dff0c269da45f

Lit scene.gltf (format d'origine), sépare les pièces, enlève ce que construire.py refait (murs bas, sols, noir extérieur, battants
de porte), range chaque pièce dans sa salle et la pose dans le repère du jeu. Seules les formes et les couleurs servent : les
images du modèle ne sont pas reprises.
"""
import collections
import json
import os
import struct

import numpy as np

import plan

TYPES = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
NOMBRE = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}
KX, KY, KZ = 5.3655, 5.3774, 5.37  # échelle du modèle dans les unités du jeu

MURS = {"pared_ad", "pared_al", "pared_ca", "pared_es", "paredes", "TEXTURA", "TEXTUR01", "text_com"}
SOLS = {"PISO_M01", "PISO_M02", "PISO_MED", "TEXT_NAV", "reacto01", "reactor", "separado", "text_c01", "motores", "textu_01", "textu_pi",
        "piso_alm", "piso_caf", "piso_cam", "piso_com", "piso_ele", "piso_p01", "piso_pas", "piso_t01", "piso_t02", "piso_t03", "piso_t04",
        "piso_tex", "Water_Da"}


class Piece:
    __slots__ = ("P", "N", "U", "mat", "nom", "lo", "hi", "aire", "salle", "groupe", "id")


def _matrice(n):
    if "matrix" in n:
        return np.array(n["matrix"], float).reshape(4, 4).T
    m = np.eye(4)
    if "scale" in n:
        m = np.diag(list(n["scale"]) + [1]) @ m
    if "rotation" in n:
        x, y, z, w = n["rotation"]
        r = np.eye(4)
        r[:3, :3] = [[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]
        m = r @ m
    if "translation" in n:
        t = np.eye(4)
        t[:3, 3] = n["translation"]
        m = t @ m
    return m


def lire(chemin):
    """Pièces séparées (triangles reliés entre eux), dans le repère du jeu à l'échelle du modèle."""
    g = json.load(open(chemin, encoding="utf-8"))
    dossier = os.path.dirname(chemin)
    bufs = [open(os.path.join(dossier, b["uri"]), "rb").read() for b in g["buffers"]]

    def acc(i):
        a = g["accessors"][i]
        v = g["bufferViews"][a["bufferView"]]
        t, n = TYPES[a["componentType"]], NOMBRE[a["type"]]
        o = v.get("byteOffset", 0) + a.get("byteOffset", 0)
        taille = np.dtype(t).itemsize * n
        pas = v.get("byteStride", 0) or taille
        brut = np.frombuffer(bufs[v["buffer"]], np.uint8, count=pas * (a["count"] - 1) + taille, offset=o)
        idx = np.arange(a["count"])[:, None] * pas + np.arange(taille)[None, :]
        return brut[idx].reshape(-1).view(t).reshape(a["count"], n)

    pieces = []

    def visite(i, M):
        n = g["nodes"][i]
        W = M @ _matrice(n)
        if "mesh" in n:
            for pr in g["meshes"][n["mesh"]]["primitives"]:
                P = acc(pr["attributes"]["POSITION"]).astype(float) @ W[:3, :3].T + W[:3, 3]
                N = acc(pr["attributes"]["NORMAL"]).astype(float) @ np.linalg.inv(W[:3, :3])
                N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
                U = acc(pr["attributes"]["TEXCOORD_0"]).astype(float)
                I = acc(pr["indices"]).astype(np.int64).reshape(-1, 3)
                Q = np.stack([KX * P[:, 0] - 25.898, -KY * P[:, 2] - 18.8066, KZ * P[:, 1]], 1)
                N = np.stack([N[:, 0], -N[:, 2], N[:, 1]], 1)
                _separer(pieces, Q, N, U, I, pr["material"], g["materials"][pr["material"]]["name"])
        for c in n.get("children", []):
            visite(c, W)

    for s in g["scenes"]:
        for r in s["nodes"]:
            visite(r, np.eye(4))
    for k, p in enumerate(pieces):
        p.id = k
    return pieces, g["materials"]


def _separer(pieces, Q, N, U, I, mat, nom):
    _, inv = np.unique(np.round(Q / 0.002).astype(np.int64), axis=0, return_inverse=True)
    J = inv.reshape(-1)[I]
    pere = np.arange(J.max() + 1)

    def racine(a):
        while pere[a] != a:
            pere[a] = pere[pere[a]]
            a = pere[a]
        return a

    for a, b, c in J:
        ra = racine(a)
        pere[racine(b)] = ra
        pere[racine(c)] = ra
    rac = np.array([racine(a) for a in J[:, 0]])
    for r in np.unique(rac):
        t = I[rac == r]
        p = Piece()
        p.P, p.N, p.U, p.mat, p.nom = Q[t], N[t], U[t], mat, nom
        q = p.P.reshape(-1, 3)
        p.lo, p.hi = q.min(0), q.max(0)
        p.aire = 0.5 * np.linalg.norm(np.cross(p.P[:, 1] - p.P[:, 0], p.P[:, 2] - p.P[:, 0]), axis=1).sum()
        p.salle = p.groupe = None
        pieces.append(p)


def salle_de(x, y):
    """Salle où tombe un point du modèle (dont le sol monte jusqu'à la ligne de vision, D plus au nord)."""
    for nom, (h, pts) in plan.SALLES.items():
        if plan.dedans(pts, x, y) or plan.dedans(pts, x, y - plan.D):
            return nom
    # sinon la plus proche (objet accroché au mur, donc un peu dehors)
    best, bd = None, 1e9
    for nom, (h, pts) in plan.SALLES.items():
        for i in range(len(pts)):
            a, b = np.array(pts[i][:2]), np.array(pts[(i + 1) % len(pts)][:2])
            for q in ([x, y], [x, y - plan.D]):
                t = np.clip(np.dot(q - a, b - a) / max(np.dot(b - a, b - a), 1e-9), 0, 1)
                d = np.hypot(*(a + t * (b - a) - q))
                if d < bd:
                    best, bd = nom, d
    return best


def vers_jeu(nom, P):
    """Du sol du modèle (jusqu'à la ligne de vision) au sol où l'on marche : la salle est un peu moins profonde."""
    x0, y0, x1, y1 = plan.bornes(nom)
    k = (y1 - y0) / (y1 - y0 + plan.D)
    Q = P.copy()
    Q[..., 1] = y0 + (P[..., 1] - y0) * k
    return Q


def grouper(pieces, marge=0.012):
    """Réunit les pièces qui se touchent (boîtes qui se recouvrent) : un ventilateur et ses pales, un lit et son oreiller..."""
    n = len(pieces)
    lo = np.array([p.lo for p in pieces]) - marge
    hi = np.array([p.hi for p in pieces]) + marge
    pere = np.arange(n)

    def racine(a):
        while pere[a] != a:
            pere[a] = pere[pere[a]]
            a = pere[a]
        return a

    ordre = np.argsort(lo[:, 0])
    for a in range(n):
        i = ordre[a]
        for b in range(a + 1, n):
            j = ordre[b]
            if lo[j, 0] > hi[i, 0]:
                break
            if (lo[i] <= hi[j]).all() and (lo[j] <= hi[i]).all():
                pere[racine(i)] = racine(j)
    groupes = collections.defaultdict(list)
    for i in range(n):
        groupes[racine(i)].append(pieces[i])
    return list(groupes.values())
