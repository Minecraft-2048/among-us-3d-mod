"""Construit la carte 3D de The Skeld : salles (plan.py, styles.py) + meubles du modèle de Pablopcb (objets.py), dans le repère du jeu.

    python construire.py <scene.gltf du modèle> <dossier de travail> apercu [salle,salle...]
    python construire.py <scene.gltf du modèle> <dossier de travail> cuire [finesse : 1 = essai rapide, 4 = définitif]

« cuire » calcule la lumière et écrit la carte dans cartes3d/skeld/integre, que le projet du mod embarque dans la DLL.
"""
import collections
import math
import os
import sys

import numpy as np

ICI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(ICI, "..", "commun"))
sys.path.insert(0, ICI)

import cuisson  # noqa: E402
import lumiere  # noqa: E402
import maille  # noqa: E402
import matieres  # noqa: E402
import objets  # noqa: E402
import plan  # noqa: E402
from styles import GRIS, STYLES  # noqa: E402

HP = 1.36  # hauteur des passages
NOMS = list(plan.SALLES)


def plan_modele():
    """Le même plan, sols prolongés jusqu'à la ligne de vision : c'est ainsi que le modèle d'origine est dessiné."""
    ns = {}
    src = open(os.path.join(ICI, "plan.py"), encoding="utf-8").read().replace("D = 0.65", "D = 0.0")
    exec(compile(src, "plan_modele", "exec"), ns)
    return ns["SALLES"]


MODELE = plan_modele()


# ---------------------------------------------------------------- salles
def profil(H, s):
    r, c = s["rail"], H - 0.30
    m, noir = s["moulure"], GRIS
    return [(0.035, 0.0, 0.035, 0.09, "metal", noir, 1.0, 0), (0.035, 0.09, 0.0, 0.12, "metal", noir, 1.0, 0),
            (0.0, 0.12, 0.0, r, s["tb"], s["bas"], None, 0),
            (0.0, r, 0.032, r + 0.012, "metal", noir, 1.0, 0), (0.032, r + 0.012, 0.032, r + 0.078, "metal", m, 1.0, 0),
            (0.032, r + 0.078, 0.0, r + 0.09, "metal", noir, 1.0, 0),
            (0.0, r + 0.09, 0.0, c, s["th"], s["haut"], 0.55 if s["th"] == "lames" else None if s["th"] == "panneau" else 1.6, 0),
            (0.0, c, 0.09, c + 0.055, "metal", noir, 1.0, 0), (0.09, c + 0.055, 0.09, H - 0.09, "metal", m, 1.0, 0),
            (0.09, H - 0.09, 0.17, H, "metal", tuple(0.8 * v for v in m), 1.0, 0)]


def lampe(m, lampes, x, y, z, lx, ly, coul, force, cadre=(0.10, 0.11, 0.12)):
    m.pave((x - lx / 2 - 0.05, y - ly / 2 - 0.05, z - 0.045), (x + lx / 2 + 0.05, y + ly / 2 + 0.05, z), tex="metal", teinte=cadre, faces="xXyYz")
    a, b, c, e = (x - lx / 2, y + ly / 2, z - 0.05), (x + lx / 2, y + ly / 2, z - 0.05), (x + lx / 2, y - ly / 2, z - 0.05), (x - lx / 2, y - ly / 2, z - 0.05)
    m.quad(a, b, c, e, tex="", teinte=coul, eclat=1.0, genre=3)
    lampes.append(((x, y, z - 0.055), (0, ly / 2, 0), (lx / 2, 0, 0), tuple(force * v ** 1.6 for v in coul)))


def grille_lampes(pts, pas, lx, ly):
    xs, ys = [p[0] for p in pts], [p[1] for p in pts]
    x0, x1, y0, y1 = min(xs), max(xs), min(ys), max(ys)
    nx, ny = max(1, round((x1 - x0) / pas)), max(1, round((y1 - y0) / pas))
    out = []
    for i in range(nx):
        for j in range(ny):
            x, y = x0 + (i + 0.5) * (x1 - x0) / nx, y0 + (j + 0.5) * (y1 - y0) / ny
            marge = 0.28
            coins = [(x + sx * (lx / 2 + marge), y + sy * (ly / 2 + marge)) for sx in (-1, 1) for sy in (-1, 1)]
            if all(plan.dedans(pts, *c) for c in coins):
                out.append((x, y))
    return out


LAMPES_COULOIR = {
    "couloir_no": [(-13.6, 1.0), (-11.4, 1.0), (-9.1, 1.0), (-7.2, 1.0)],
    "couloir_ne": [(6.0, 1.02)],
    "couloir_e": [(9.5, -1.9), (9.3, -3.4), (11.75, -3.4), (11.85, -5.2), (14.1, -4.7), (9.5, -6.5), (11.6, -6.45), (9.5, -8.9)],
    "couloir_s": [(2.1, -12.2), (4.0, -12.2), (6.0, -12.2), (5.1, -13.5)],
    "couloir_c": [(-0.7, -5.4), (-0.7, -7.1), (1.1, -7.1), (-0.7, -8.4)],
    "couloir_so": [(-13.8, -11.7), (-12.1, -11.9), (-12.1, -13.7), (-11.6, -14.6), (-9.5, -14.5), (-7.4, -14.5), (-9.5, -13.2)],
    "couloir_o": [(-16.9, -2.7), (-16.9, -5.4), (-18.4, -5.4), (-15.3, -5.4), (-16.9, -7.9)],
}


def passages(m):
    """Encadrement de chaque passage : deux montants et un linteau, à cheval sur la limite des deux salles."""
    for a, b, p, q in plan.verifier():
        (x0, y0), (x1, y1) = p, q
        t, d = (0.36, 0.42, 0.45), 0.13
        m.salle = NOMS.index(a)
        if abs(x0 - x1) < 1e-6:
            y0, y1 = min(y0, y1), max(y0, y1)
            m.pave((x0 - d, y0 - 0.05, 0), (x0 + d, y0 + 0.055, HP + 0.12), teinte=t)
            m.pave((x0 - d, y1 - 0.055, 0), (x0 + d, y1 + 0.05, HP + 0.12), teinte=t)
            m.pave((x0 - d - 0.02, y0 + 0.055, HP - 0.01), (x0 + d + 0.02, y1 - 0.055, HP + 0.12), teinte=t)
            m.pave((x0 - d + 0.02, y0 + 0.055, 0), (x0 + d - 0.02, y1 - 0.055, 0.012), tex="rayures", pas=0.4, faces="xXZ")
        else:
            x0, x1 = min(x0, x1), max(x0, x1)
            m.pave((x0 - 0.05, y0 - d, 0), (x0 + 0.055, y0 + d, HP + 0.12), teinte=t)
            m.pave((x1 - 0.055, y0 - d, 0), (x1 + 0.05, y0 + d, HP + 0.12), teinte=t)
            m.pave((x0 + 0.055, y0 - d - 0.02, HP - 0.01), (x1 - 0.055, y0 + d + 0.02, HP + 0.12), teinte=t)
            m.pave((x0 + 0.055, y0 - d + 0.02, 0), (x1 - 0.055, y0 + d - 0.02, 0.012), tex="rayures", pas=0.4, faces="yYZ")


def salle(m, lampes, nom):
    H, pts = plan.SALLES[nom]
    s = STYLES[nom]
    m.salle = NOMS.index(nom)
    fosse = nom in FOSSES
    if fosse:
        maille.dalle(m, pts, -0.5, "circuits", (0.95, 0.80, 0.20) if nom == "boucliers" else (0.85, 0.85, 0.88), matieres.TAILLE["circuits"], pas=0.4)
    else:
        maille.dalle(m, pts, 0.0, s["sol"], s["teinte_sol"], matieres.TAILLE[s["sol"]], pas=0.25, angle=s["angle"], genre=cuisson.SOL)
    maille.dalle(m, pts, H, s["plafond_mat"], s["plafond"], (1.0, 1.0), pas=0.5, vers_haut=False)
    pr = profil(H, s)
    if fosse:
        pr = [(0.0, -0.5, 0.0, 0.0, "metal", (0.16, 0.15, 0.14), 1.0, 0)] + pr
    maille.murs(m, pts, pr, HP)
    lx, ly = s["forme"]
    if nom in LAMPES_COULOIR:
        pos = LAMPES_COULOIR[nom]
    else:
        pos = grille_lampes(pts, s["pas"], lx, ly)
    aire = plan.aire(pts)
    force = 2.35 * s["force"] * aire / max(1, len(pos)) / (lx * ly)
    force = min(force, 60.0) * (0.66 if nom == "refectoire" else 1.05)
    for x, y in pos:
        lampe(m, lampes, x, y, H, lx, ly, s["lampe"], force)
    # poutres du plafond, entre les lampes
    xs = [p[0] for p in pts]
    if not nom.startswith("couloir"):
        nx = max(1, round((max(xs) - min(xs)) / s["pas"]))
        for i in range(1, nx):
            x = min(xs) + i * (max(xs) - min(xs)) / nx
            ys = []
            n = len(pts)
            for k in range(n):
                (xa, ya), (xb, yb) = pts[k][:2], pts[(k + 1) % n][:2]
                if (xa > x) != (xb > x):
                    ys.append(ya + (yb - ya) * (x - xa) / (xb - xa))
            ys.sort()
            for y0, y1 in zip(ys[0::2], ys[1::2]):
                m.pave((x - 0.07, y0, H - 0.12), (x + 0.07, y1, H), teinte=s["moulure"], faces="xXz")


def bord_lumineux(m, nom):
    """Couloirs : petites lumières au pied des murs."""
    H, pts = plan.SALLES[nom]
    m.salle = NOMS.index(nom)
    ns = maille.normales(pts)
    for i in range(len(pts)):
        if pts[i][2] != "M":
            continue
        a, b = np.array(pts[i][:2]), np.array(pts[(i + 1) % len(pts)][:2])
        l = np.linalg.norm(b - a)
        if l < 0.7:
            continue
        d, n = (b - a) / l, np.array(ns[i])
        k = int((l - 0.5) / 0.42)
        for j in range(k):
            c = a + d * (0.25 + (j + 0.5) * (l - 0.5) / k) + n * 0.125
            u, v = d * 0.105, n * 0.032
            q = [tuple(c - u - v) + (0.006,), tuple(c + u - v) + (0.006,), tuple(c + u + v) + (0.006,), tuple(c - u + v) + (0.006,)]
            m.quad(*q, tex="", teinte=(0.78, 0.96, 1.0), eclat=1.0)


# ---------------------------------------------------------------- meubles
HAUTEUR = collections.defaultdict(lambda: 1.35, reacteur=1.08, moteur_haut=1.10, moteur_bas=1.10, navigation=1.30, armes=1.30, boucliers=1.35)
# emplacements des bouches d'aération : celles du modèle sont enlevées, le mod pose les siennes à leur vraie place
BOUCHES = [(2.54, -9.96), (9.38, -6.44), (4.26, -0.28), (-9.78, -8.03), (-15.29, 2.52), (-10.61, -4.18), (16.01, -3.17), (16.01, -6.38), (-15.25, -13.66),
           (-20.80, -6.95), (-21.88, -3.05), (-12.53, -6.95), (9.52, -14.34), (8.82, 3.32)]
# pièces du modèle qui ne sont pas des meubles : dessus et dos des murs bas, montants de porte, coque et bassins sous le vaisseau
NOIR_DEHORS = {1, 33, 62, 66, 71, 72, 1165, 1195, 1196, 1201, 1208, 1209, 1210, 1211, 1516, 1517, 1529, 1530, 1535, 1549, 1564, 1583, 1684, 1685, 1873}
FOSSES = ("armes", "boucliers")
MARQUES = set(range(2083, 2090)) | set(range(2456, 2463)) | {1068}  # peintes au sol : posées juste au-dessus du sol du mod
ECRANS = {"monito01": "ecran_texte", "monito02": "ecran_cadrans", "monitor": "ecran_courbes", "textura": "ecran_radar"}
LUMINEUX = {"Color_04": (0.70, 1.0, 1.0), "Color03": (0.60, 1.0, 1.0), "0087_Cya": (0.55, 1.0, 1.0), "Color_E0": (1.0, 0.95, 0.45), "Color_F0": (0.35, 1.0, 0.50)}
BLANCS = {"Foregrou", "Color_09", "Quartz_L", "Caja_t01", "Caja_t02", "Caja_t03", "Caja_tex"}


def trier(pieces):
    battants = [p for p in pieces if p.nom == "Color_01" and len(p.P) in (58, 40) and p.hi[2] - p.lo[2] > 0.7]
    bouches = [p for p in pieces if p.nom == "Color_01" and 0.004 < p.hi[2] <= 0.035 and 0.4 < p.hi[0] - p.lo[0] < 0.55 and 0.3 < p.hi[1] - p.lo[1] < 0.42]
    garde = []
    for p in pieces:
        c = (p.lo + p.hi) / 2
        if p.hi[2] < 0.06 and max(p.hi[:2] - p.lo[:2]) < 0.8 and any(abs(c[0] - x) < 0.45 and abs(c[1] - y) < 0.4 for x, y in BOUCHES):
            continue
        if p.nom in objets.MURS or (p.nom in objets.SOLS and p.nom != "Water_Da") or p.id in NOIR_DEHORS:
            continue
        if any((p.lo[:2] > b.lo[:2] - 0.03).all() and (p.hi[:2] < b.hi[:2] + 0.03).all() and p.hi[2] < 0.05 for b in bouches):
            continue  # bouches d'aération : posées par le mod à leur vraie place
        if p.nom.startswith("Caja") and p.lo[0] < -0.4 and p.lo[1] < -10.5:
            continue  # tas de caisses de la réserve : refait aux vraies mesures (caisses())
        if any((p.lo > b.lo - 0.07).all() and (p.hi < b.hi + 0.07).all() for b in battants):
            continue
        p.salle = objets.salle_de(*c[:2])
        if (p.hi[2] < 0.006 or p.hi[2] < 0.012 and p.lo[2] < -0.02) and p.salle not in FOSSES and p.nom != "Water_Da" and p.id not in MARQUES:
            continue  # sous le sol
        garde.append(p)
    return garde


def aspect(p, mats):
    """(matière, teinte, éclat, genre) d'une pièce du modèle."""
    b = mats[p.mat].get("pbrMetallicRoughness", {}).get("baseColorFactor", [0.8, 0.8, 0.8, 1])
    t = tuple(b[:3])
    if p.nom in ECRANS:
        return ECRANS[p.nom], (1, 1, 1), 0.95, 0
    if p.nom == "Color_04" and 0.12 < p.aire < 1.2 and p.lo[2] > 0.15 and p.salle in ("comms", "securite"):
        return ("ecran_texte", "ecran_courbes", "ecran_cadrans", "ecran_radar")[p.id % 4], (1, 1, 1), 0.95, 0
    if p.nom in LUMINEUX:
        return "", LUMINEUX[p.nom], 1.0, 0
    if p.nom == "Water_Da":
        return "eau", (0.85, 1.0, 1.0), 0.55, 0
    if p.nom in ("medicina", "test_med"):
        return "grillage_vert", (1, 1, 1), 0.95, 0
    if p.nom in ("Transluc", "0066_Hon"):
        return "", t, 0.0, 2
    if p.nom == "Transl01":
        if p.hi[2] - p.lo[2] < 0.05:
            return "metal", (0.13, 0.17, 0.27), 0.0, 0
        return "etoiles", (1, 1, 1), 0.9, 0
    if p.nom in BLANCS:
        return "tissu", (0.93, 0.93, 0.92), 0.0, 0
    if p.nom in ("Color_16", "Color_B0", "Color_I", "Color_11", "Formica"):
        return "tissu", t, 0.0, 0
    if p.nom in ("Groundco",):
        return "moquette", (0.80, 0.62, 0.40), 0.0, 0
    return "metal", t, 0.0, 0


def coord(P, N, taille):
    """Coordonnées de matière projetées sur l'axe dominant de chaque triangle."""
    n = np.abs(np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]))
    ax = np.argmax(n, axis=1)
    U = np.zeros(P.shape[:2] + (2,))
    for k, (a, b) in enumerate(((1, 2), (0, 2), (0, 1))):
        s = ax == k
        U[s, :, 0], U[s, :, 1] = P[s][:, :, a] / taille[0], P[s][:, :, b] / taille[1]
    return U


def coord_image(P):
    """Une image entière sur la pièce : largeur horizontale, hauteur vers le haut (ou vers le nord si elle est à plat)."""
    q = P.reshape(-1, 3)
    n = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]).sum(0)
    n /= max(np.linalg.norm(n), 1e-9)
    if abs(n[2]) > 0.8:
        u, v = np.array([1.0, 0, 0]), np.array([0, 1.0, 0])
    else:
        u = np.cross((0, 0, 1), n)
        u /= np.linalg.norm(u)
        v = np.cross(n, u)
    a, b = q @ u, q @ v
    U = np.stack([(a - a.min()) / max(np.ptp(a), 1e-6), (b - b.min()) / max(np.ptp(b), 1e-6)], 1)
    return U.reshape(-1, 3, 2)


def poser(nom, groupe):
    """Fonction (P -> P) qui pose un groupe de pièces dans sa salle. Les meubles isolés ne se déforment pas."""
    avant, apres = MODELE[nom][1], plan.SALLES[nom][1]
    lo, hi = np.min([p.lo for p in groupe], 0), np.max([p.hi for p in groupe], 0)
    kz = HAUTEUR[nom]
    c = (lo + hi) / 2
    if max(hi[:2] - lo[:2]) < 2.7:
        # point d'ancrage : le plus proche d'un mur, pour que le dos reste contre lui
        coins = np.array([[x, y] for x in (lo[0], c[0], hi[0]) for y in (lo[1], c[1], hi[1])])
        d = [min(_dist(avant, i, q) for i in range(len(avant)) if avant[i][2] == "M") for q in coins]
        a = coins[int(np.argmin(d))] if min(d) < 0.25 else c[:2]
        dep = maille.deforme(avant, apres, [a])[0] - a
        return lambda P: np.concatenate([P[..., :2] + dep, P[..., 2:] * kz], -1)

    def f(P):
        q = maille.deforme(avant, apres, P.reshape(-1, 3)[:, :2]).reshape(P.shape[:-1] + (2,))
        return np.concatenate([q, P[..., 2:] * kz], -1)
    return f


def _dist(pts, i, q):
    a, b = np.array(pts[i][:2]), np.array(pts[(i + 1) % len(pts)][:2])
    t = np.clip(np.dot(q - a, b - a) / max(np.dot(b - a, b - a), 1e-12), 0, 1)  # un côté peut être de longueur nulle
    return np.hypot(*(a + t * (b - a) - q))


def meubles(m, chemin):
    pieces, mats = objets.lire(chemin)
    garde = trier(pieces)
    par = collections.defaultdict(list)
    for p in garde:
        par[p.salle].append(p)
    g = k = 0
    for nom, liste in par.items():
        m.salle = NOMS.index(nom)
        for groupe in objets.grouper(liste):
            g += 1
            m.groupe = g
            f = poser(nom, groupe)
            creuse = nom == "admin" and min(p.lo[2] for p in groupe) < -0.01
            for p in groupe:
                k += 1
                m.piece = k
                P = f(p.P)
                tex, t, ecl, genre = aspect(p, mats)
                if creuse:
                    P[..., 2] += 0.18 * HAUTEUR[nom]
                    if p.nom == "textura":
                        tex = "carte"
                if p.nom == "Water_Da":
                    P[..., 2] = 0.016
                if p.id in MARQUES:
                    P[..., 2] = 0.006
                if nom in ("securite", "comms") and p.nom == "Color_D0":
                    tex, t = "bois", (1, 1, 1)
                if nom in ("armes", "boucliers") and p.nom in ("Color_13", "Color_C0") and p.hi[2] < 0.01:
                    tex, t = "granito", (0.60, 0.53, 0.50) if p.nom == "Color_13" else (0.42, 0.40, 0.39)
                img = tex.startswith("ecran") or tex in ("etoiles", "carte")
                U = coord_image(P) if img else coord(P, p.N, matieres.TAILLE.get(tex) or (1, 1))
                N = p.N.copy()
                N[..., 2] /= HAUTEUR[nom]
                N /= np.maximum(np.linalg.norm(N, axis=2, keepdims=True), 1e-9)
                m.ajoute(P, N, U, tex=tex, teinte=t, eclat=ecl, genre=genre)
    m.groupe = m.piece = 0


def boite_tournee(m, c, z0, h, tex, teinte):
    """Caisse posée sur quatre coins (sens direct), image entière sur chaque face."""
    c = [np.array(p, float) for p in c]
    m.piece += 1
    for i in range(4):
        a, b = c[i], c[(i + 1) % 4]
        m.quad((*a, z0), (*b, z0), (*b, z0 + h), (*a, z0 + h), tex=tex, teinte=teinte)
    m.quad(*[(*p, z0 + h) for p in c], tex=tex, teinte=teinte)


def caisses(m):
    m.salle = NOMS.index("reserve")
    m.groupe, m.piece = 9001, 100000
    vert, rouge, bleu, caisse = (0.40, 0.60, 0.50), (0.90, 0.40, 0.37), (0.29, 0.43, 0.56), (0.42, 0.62, 0.52)
    R = lambda x0, y0, x1, y1: [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]
    boite_tournee(m, R(-3.24, -13.61, -2.54, -11.37), 0, 0.918, "caisse", bleu)
    boite_tournee(m, R(-2.53, -14.14, -0.64, -12.62), 0, 1.273, "caisse", vert)
    boite_tournee(m, R(-2.53, -12.60, -0.28, -11.13), 0, 1.25, "caisse", rouge)
    boite_tournee(m, [(-2.263, -14.565), (-1.597, -14.815), (-1.18, -14.46), (-1.846, -14.21)], 0, 0.627, "caisse", caisse)
    boite_tournee(m, [(-4.075, -12.97), (-3.534, -13.18), (-3.242, -12.91), (-3.783, -12.7)], 0, 0.524, "caisse", caisse)
    boite_tournee(m, [(-2.409, -12.926), (-1.659, -13.388), (-1.243, -12.721), (-1.993, -12.259)], 1.273, 0.7, "caisse", caisse)
    boite_tournee(m, [(-3.013, -12.549), (-2.68, -13.004), (-2.555, -12.869), (-2.888, -12.414)], 0.918, 0.515, "caisse", caisse)
    m.piece += 1
    bidon(m, (-0.40, -13.40), 0.23, 0.47, (0.36, 0.60, 0.78))
    m.groupe = m.piece = 0


def bidon(m, c, r, h, t):
    m.cylindre(c, r, 0, h, 20, teinte=t)
    for z in (0.02, 0.33 * h, 0.66 * h, h - 0.03):
        m.cylindre(c, r + 0.012, z, z + 0.03, 20, teinte=tuple(0.55 * v for v in t), dessus=z > h - 0.05)


def hublot(m, nom, i, t0, t1, z0, z1, n=1, u=(0.0, 1.0), v=(0.3, 0.72)):
    """Vitres sur l'espace le long du mur i de la salle, entre les fractions t0 et t1 de ce mur."""
    pts = plan.SALLES[nom][1]
    m.salle = NOMS.index(nom)
    a, b = np.array(pts[i][:2]), np.array(pts[(i + 1) % len(pts)][:2])
    d = b - a
    l = np.linalg.norm(d)
    nn = np.array(maille.normales(pts)[i])
    c = lambda t, o, z: tuple(a + d * t + nn * o) + (z,)
    for k in range(n):
        e = (t1 - t0) / n
        p, q = t0 + k * e + 0.06 / l, t0 + (k + 1) * e - 0.06 / l
        up, uq = u[1] - (u[1] - u[0]) * k / n, u[1] - (u[1] - u[0]) * (k + 1) / n
        m.quad(c(q, 0.014, z0), c(p, 0.014, z0), c(p, 0.014, z1), c(q, 0.014, z1), (uq, v[0]), (up, v[0]), (up, v[1]), (uq, v[1]), tex="etoiles", eclat=1.0)
        f = 0.045 / l
        noir = (0.15, 0.17, 0.19)
        zz = (z0 + z1) / 2
        m.barre(c(p - f, 0.02, z0 - 0.022), c(q + f, 0.02, z0 - 0.022), 0.05, 0.045, teinte=noir)
        m.barre(c(p - f, 0.02, z1 + 0.022), c(q + f, 0.02, z1 + 0.022), 0.05, 0.045, teinte=noir)
        for w in (p - f / 2, q + f / 2):
            m.barre(c(w - f / 2, 0.02, zz), c(w + f / 2, 0.02, zz), 0.05, z1 - z0, teinte=noir)


def hublots(m):
    hublot(m, "refectoire", 9, 0.03, 0.97, 1.09, 1.92, 5)
    hublot(m, "navigation", 1, 0.06, 0.94, 0.86, 1.62, 2, (0.55, 0.95), (0.05, 0.3))
    hublot(m, "navigation", 2, 0.05, 0.95, 0.86, 1.62, 1, (0.25, 0.55), (0.05, 0.3))
    hublot(m, "navigation", 3, 0.06, 0.94, 0.86, 1.62, 2, (0.0, 0.25), (0.05, 0.3))


# ---------------------------------------------------------------- détails
def tuyau(m, a, b, r, teinte, colliers=1.1):
    """Tuyau droit entre deux points, avec ses colliers."""
    a, b = np.array(a, float), np.array(b, float)
    d = b - a
    l = np.linalg.norm(d)
    d /= l
    n = np.cross(d, (0, 0, 1) if abs(d[2]) < 0.9 else (1, 0, 0))
    n /= np.linalg.norm(n)
    v = np.cross(n, d)

    def anneau(s0, s1, r, t, k=10):
        an = np.linspace(0, 2 * math.pi, k + 1)
        e = [n * math.cos(x) + v * math.sin(x) for x in an]
        P, N = [], []
        for i in range(k):
            q = [a + d * s0 + e[i] * r, a + d * s1 + e[i] * r, a + d * s1 + e[i + 1] * r, a + d * s0 + e[i + 1] * r]
            P += [[q[0], q[1], q[2]], [q[0], q[2], q[3]]]
            N += [[e[i], e[i], e[i + 1]], [e[i], e[i + 1], e[i + 1]]]
        P, N = np.array(P), np.array(N)
        if (np.cross(P[0, 1] - P[0, 0], P[0, 2] - P[0, 0]) @ N[0, 0]) < 0:
            P, N = P[:, ::-1], N[:, ::-1]
        m.ajoute(P, N, coord(P, N, (1, 1)), tex="metal", teinte=t)

    k = max(1, math.ceil(l / 0.6))
    for i in range(k):
        anneau(l * i / k, l * (i + 1) / k, r, teinte)
    for i in range(int(l / colliers) + 1):
        s0 = min(l - 0.05, 0.12 + i * colliers)
        anneau(s0, s0 + 0.045, r + 0.014, tuple(0.5 * x for x in teinte))


def long_du_mur(nom, i, o, z, t0=0.0, t1=1.0):
    pts = plan.SALLES[nom][1]
    mur = [p[2] == "M" for p in pts]
    a, b = np.array(maille.decale(pts, i, 0, o, mur)), np.array(maille.decale(pts, i, 1, o, mur))
    return tuple(a + (b - a) * t0) + (z,), tuple(a + (b - a) * t1) + (z,)


def aeration(m, nom, i, t, z, larg=0.62, haut=0.34):
    """Grille d'aération sur un mur."""
    pts = plan.SALLES[nom][1]
    m.salle = NOMS.index(nom)
    a, b = np.array(pts[i][:2]), np.array(pts[(i + 1) % len(pts)][:2])
    l = np.linalg.norm(b - a)
    d, n = (b - a) / l, np.array(maille.normales(pts)[i])
    c = a + (b - a) * t
    e = 0.035
    p, q = c - d * larg / 2, c + d * larg / 2
    f = lambda w, o, zz: tuple(w + n * o) + (zz,)
    m.quad(f(q, e, z), f(p, e, z), f(p, e, z + haut), f(q, e, z + haut), tex="bouche", teinte=(0.80, 0.84, 0.86))
    for (u, v, z0, z1) in ((q, q, z, z + haut), (p, p, z, z + haut)):
        m.quad(f(u, 0, z0), f(u, e, z0), f(u, e, z1), f(u, 0, z1), tex="metal", teinte=(0.4, 0.43, 0.45))
        m.quad(f(u, e, z0), f(u, 0, z0), f(u, 0, z1), f(u, e, z1), tex="metal", teinte=(0.4, 0.43, 0.45))
    m.quad(f(p, 0, z + haut), f(q, 0, z + haut), f(q, e, z + haut), f(p, e, z + haut), tex="metal", teinte=(0.5, 0.53, 0.55))
    m.quad(f(p, e, z), f(q, e, z), f(q, 0, z), f(p, 0, z), tex="metal", teinte=(0.3, 0.33, 0.35))


def touffe(m, x, y, z, h, n, graine, teinte=(0.30, 0.62, 0.22)):
    """Plante basse : quelques feuilles courbes."""
    r = np.random.default_rng(graine)
    for k in range(n):
        a = 2 * math.pi * (k + r.uniform(-0.3, 0.3)) / n
        d, c = np.array([math.cos(a), math.sin(a), 0]), np.array([-math.sin(a), math.cos(a), 0])
        hh, ll, w = h * r.uniform(0.7, 1.1), h * r.uniform(0.35, 0.75), h * r.uniform(0.09, 0.14)
        t = [0, 0.35, 0.7, 1.0]
        axe = [np.array([x, y, z]) + d * ll * s ** 1.5 + np.array([0, 0, hh * math.sin(1.9 * s)]) for s in t]
        lar = [0.5 * w, w, 0.8 * w, 0.02 * w]
        v = r.uniform(0.75, 1.1)
        for i in range(3):
            p0, p1, p2, p3 = axe[i] - c * lar[i], axe[i] + c * lar[i], axe[i + 1] + c * lar[i + 1], axe[i + 1] - c * lar[i + 1]
            for q in ((p0, p1, p2, p3), (p3, p2, p1, p0)):
                m.quad(*q, tex="", teinte=tuple(min(1, v * (0.8 + 0.2 * i) * e) for e in teinte))


def details(m):
    cuivre, gris, bleu = (0.60, 0.40, 0.28), (0.48, 0.52, 0.55), (0.30, 0.42, 0.52)
    for nom, i, o, dz, r, t in (("couloir_no", 6, 0.16, 0.42, 0.045, gris), ("couloir_no", 6, 0.15, 0.53, 0.030, cuivre), ("couloir_so", 0, 0.15, 0.42, 0.045, gris),
                                ("couloir_s", 6, 0.15, 0.42, 0.045, gris), ("couloir_s", 6, 0.14, 0.53, 0.030, cuivre), ("couloir_e", 4, 0.15, 0.42, 0.045, gris),
                                ("couloir_e", 8, 0.15, 0.42, 0.040, cuivre), ("couloir_o", 1, 0.15, 0.42, 0.040, cuivre), ("couloir_o", 5, 0.15, 0.42, 0.040, cuivre),
                                ("moteur_haut", 7, 0.20, 0.50, 0.070, cuivre), ("moteur_bas", 0, 0.20, 0.50, 0.070, cuivre), ("moteur_haut", 8, 0.20, 0.50, 0.070, cuivre),
                                ("electricite", 6, 0.16, 0.42, 0.045, bleu), ("electricite", 6, 0.15, 0.53, 0.030, cuivre), ("reserve", 10, 0.18, 0.46, 0.060, gris),
                                ("reserve", 1, 0.18, 0.46, 0.060, gris), ("reacteur", 11, 0.18, 0.46, 0.055, bleu), ("reacteur", 0, 0.18, 0.46, 0.055, bleu)):
        H = plan.SALLES[nom][0]
        m.salle = NOMS.index(nom)
        a, b = long_du_mur(nom, i, o, H - dz)
        tuyau(m, a, b, r, t)
    for nom, i, t, z in (("refectoire", 0, 0.5, 1.30), ("refectoire", 3, 0.5, 1.30), ("refectoire", 8, 0.62, 1.42), ("refectoire", 10, 0.45, 1.42), ("couloir_no", 0, 0.5, 1.12),
                         ("couloir_e", 0, 0.5, 1.12), ("couloir_e", 10, 0.5, 1.12), ("couloir_so", 2, 0.35, 1.12), ("couloir_s", 0, 0.5, 1.12), ("comms", 2, 0.5, 1.30),
                         ("admin", 2, 0.5, 1.30), ("admin", 0, 0.3, 1.30), ("infirmerie", 1, 0.5, 1.32), ("securite", 1, 0.35, 1.30), ("electricite", 4, 0.5, 1.30),
                         ("reserve", 0, 0.5, 1.40), ("armes", 4, 0.4, 1.34), ("boucliers", 2, 0.5, 1.34), ("o2", 0, 0.5, 1.34), ("navigation", 0, 0.5, 1.34),
                         ("moteur_haut", 3, 0.5, 1.4), ("moteur_bas", 4, 0.5, 1.4)):
        aeration(m, nom, i, t, z)
    m.salle = NOMS.index("o2")
    for k, (x, y, h) in enumerate(((4.35, -4.85, 0.34), (4.95, -5.0, 0.26), (5.5, -4.8, 0.36), (6.15, -4.95, 0.28), (6.7, -4.8, 0.34), (7.3, -4.95, 0.30), (4.15, -4.35, 0.28),
                                   (5.75, -2.75, 0.30), (6.75, -2.55, 0.42), (6.65, -2.75, 0.34), (6.9, -2.72, 0.36), (7.45, -2.6, 0.30))):
        touffe(m, x, y, 0.02 if k not in (8, 9, 10) else 0.40, h, 11, 300 + k)


def tout(chemin):
    m, lampes = maille.Maille(), []
    for nom in NOMS:
        salle(m, lampes, nom)
        if nom.startswith("couloir") and nom != "couloir_o":
            bord_lumineux(m, nom)
    passages(m)
    caisses(m)
    hublots(m)
    details(m)
    meubles(m, chemin)
    return m.fini(), lampes


def carte_admin(dossier):
    """Écran de la table d'admin : les contours des salles (plan.py), en traits lumineux."""
    from PIL import Image, ImageDraw, ImageFilter
    w, h = 1024, 512
    im = Image.new("RGB", (w, h), (4, 34, 22))
    dr = ImageDraw.Draw(im)
    for k in range(0, w, 32):
        dr.line([(k, 0), (k, h)], fill=(8, 52, 34))
        dr.line([(0, k), (w, k)], fill=(8, 52, 34))
    xs = [p[0] for _, q in plan.SALLES.values() for p in q]
    ys = [p[1] for _, q in plan.SALLES.values() for p in q]
    e = min((w - 90) / (max(xs) - min(xs)), (h - 60) / (max(ys) - min(ys)))
    f = lambda p: (w / 2 + (p[0] - (min(xs) + max(xs)) / 2) * e, h / 2 - (p[1] - (min(ys) + max(ys)) / 2) * e)
    trait = Image.new("RGB", (w, h))
    dt = ImageDraw.Draw(trait)
    for _, q in plan.SALLES.values():
        dt.polygon([f(p) for p in q], fill=(10, 74, 46))
    for _, q in plan.SALLES.values():
        for i in range(len(q)):
            if q[i][2] == "M":
                dt.line([f(q[i]), f(q[(i + 1) % len(q)])], fill=(150, 255, 190), width=5)
    halo = trait.filter(ImageFilter.GaussianBlur(9))
    a = np.asarray(im, float) + np.asarray(trait, float) + 0.9 * np.asarray(halo, float)
    Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).resize((512, 256), Image.LANCZOS).save(os.path.join(dossier, "carte.png"))


VUES = {
    "refectoire": ((-0.7, -3.9, 0.95), (-0.7, 2.0, 0.75)), "refectoire2": ((3.6, 3.6, 0.95), (-3.0, -1.0, 0.6)), "armes": ((7.4, 1.0, 0.95), (11.0, 2.0, 0.6)),
    "o2": ((7.4, -3.3, 0.95), (4.4, -3.7, 0.6)), "navigation": ((15.9, -4.6, 0.95), (19.0, -4.4, 0.6)), "boucliers": ((9.4, -10.6, 0.95), (9.2, -14.0, 0.45)),
    "comms": ((5.1, -14.5, 0.95), (3.6, -17.3, 0.55)), "reserve": ((0.4, -16.8, 1.0), (-2.6, -11.5, 0.7)), "admin": ((2.2, -9.7, 0.95), (5.2, -7.0, 0.55)),
    "electricite": ((-8.9, -12.2, 0.95), (-8.0, -8.0, 0.7)), "moteur_haut": ((-15.1, -1.2, 1.0), (-18.6, 1.4, 0.7)), "reacteur": ((-19.4, -5.4, 1.0), (-23.4, -5.2, 0.85)),
    "securite": ((-13.9, -6.9, 0.95), (-12.9, -3.0, 0.65)), "infirmerie": ((-9.1, -1.5, 0.95), (-7.6, -5.6, 0.4)), "couloir_no": ((-13.9, 0.9, 0.9), (-7.0, 1.0, 0.7)),
    "couloir_e": ((9.4, -9.2, 0.9), (9.8, -4.5, 0.7)),
}


CREDIT = ('This work is based on "Among Us - Map "The Skeld"" (https://sketchfab.com/3d-models/among-us-map-the-skeld-59a93886f9e74ff6836dff0c269da45f) '
          'by Pablopcb (https://sketchfab.com/pablopcb) licensed under CC-BY-4.0 (http://creativecommons.org/licenses/by/4.0/)')


def cuire(d, lampes, bin_, mat, finesse):
    from PIL import Image
    sortie = os.path.join(ICI, "integre")
    os.makedirs(sortie, exist_ok=True)
    for f in os.listdir(sortie):
        if f.endswith((".jpg", ".png", ".au3c")):
            os.remove(os.path.join(sortie, f))
    d = cuisson.retourner(d, bin_)
    sol, meuble = d["genre"] == cuisson.SOL, d["groupe"] > 0
    d = cuisson.fusion({k: v[sol] for k, v in d.items()}, cuisson.decouper(d, meuble & ~sol, 0.36), cuisson.decouper(d, ~meuble & ~sol, 0.42))
    sol, meuble, propre = d["genre"] == cuisson.SOL, d["groupe"] > 0, d["eclat"] > 0
    print("   ", len(sol), "triangles :", sol.sum(), "de sol,", meuble.sum(), "de meubles")

    # À l'écran, une couleur ne peut pas dépasser celle de l'image : les images sont éclaircies au maximum, et la teinte d'autant assombrie.
    noms = sorted({t for t in np.unique(d["tex"]) if t})
    images = {t for t in np.unique(d["tex"][propre]) if t}  # écrans, étoiles : tels quels
    gain, moyen = {"": 1.0}, {"": np.ones(3)}
    for n in noms + ["porte"]:  # les portes sont fabriquées par le mod (elles bougent), avec cette texture
        a = np.asarray(Image.open(os.path.join(mat, n + ".png")).convert("RGB"), float) / 255
        gain[n] = 1.0 if n in images or n == "porte" else float(np.clip(1 / np.quantile(a.max(2), 0.985), 1, 1.5))
        a = np.clip(a * gain[n], 0, 1)
        moyen[n] = np.maximum(np.median(a.reshape(-1, 3), 0), 0.2)
        Image.fromarray(np.round(a * 255).astype(np.uint8)).save(os.path.join(sortie, n + ".jpg"), quality=88, subsampling=0, optimize=True)
    d["teinte"] = d["teinte"] / np.array([gain[t] for t in d["tex"]])[:, None]
    moy = np.array([moyen[t] for t in d["tex"]])

    sols = cuisson.Sols([(p, np.array(STYLES[n]["teinte_sol"]) / gain[STYLES[n]["sol"]] * moyen[STYLES[n]["sol"]], -1 if n in FOSSES else 0)
                         for n, (h, p) in plan.SALLES.items()], plan.dedans, bin_, 14 * finesse)
    C = np.zeros((len(sol), 3, 3))
    e = ~sol & ~propre
    q = {k: v[e] for k, v in d.items()}
    C[e] = cuisson.ton((q["teinte"] * moy[e])[:, None] * cuisson.cuire_sommets(q, bin_, 10 * finesse)) / moy[e][:, None]
    C[propre] = np.clip(d["teinte"][propre] * d["eclat"][propre][:, None], 0, 1)[:, None]
    x, y = d["P"][sol][..., 0], d["P"][sol][..., 1]
    C[sol] = d["teinte"][sol][:, None] * sols.lire(sols.hue, x, y) * sols.lire(sols.haut, x, y)[..., None]
    print("    ombres.png :", sols.ombres(os.path.join(sortie, "ombres.png")) // 1024, "Ko")
    rang = {n: i for i, n in enumerate(noms)}
    tex = np.array([rang.get(t, -1) for t in d["tex"]])
    cle = np.stack([d["salle"], tex, d["genre"], propre], 1)
    u, inv = np.unique(cle, axis=0, return_inverse=True)
    inv = inv.reshape(-1)
    morceaux = []
    _, groupe = np.unique(np.where(meuble, d["groupe"], 0), return_inverse=True)  # 0 : murs, sols, plafonds
    groupe = groupe.reshape(-1)
    for i, (s, t, g, e_) in enumerate(u):
        k = inv == i
        morceaux.append((s, t, g, e_, d["P"][k], d["U"][k], C[k], groupe[k]))
    for s in range(len(NOMS)):
        k = np.flatnonzero(meuble & (d["genre"] == 0) & (d["salle"] == s))
        if len(k):
            Q, i = cuisson.contours(d, k)
            morceaux.append((s, -1, cuisson.CONTOUR, 0, Q, np.zeros(Q.shape[:2] + (2,)), np.zeros(Q.shape), groupe[k][i]))
    salles = []
    for n, (h, pts) in plan.SALLES.items():
        av = MODELE[n][1]
        salles.append((n, h, STYLES[n]["brillant"], n in FOSSES, [(p[0], p[1], p[2] == "M", abs(p[1] - a[1]) > 0.01) for p, a in zip(pts, av)]))
    passages_ = [(NOMS.index(a), NOMS.index(b), p, q) for a, b, p, q in plan.verifier()]
    lum = []
    for c, a, b, em in lampes:
        s = next((i for i, n in enumerate(NOMS) if plan.dedans(plan.SALLES[n][1], c[0], c[1])), 0)
        col = np.array(em) / max(em)
        lum.append((s, c, 2 * np.linalg.norm(b), 2 * np.linalg.norm(a), tuple(col)))
    cuisson.ecrire(os.path.join(sortie, "skeld.au3c"), CREDIT, salles, passages_, lum, BOUCHES, noms, sols, morceaux)
    print("    dossier :", sum(os.path.getsize(os.path.join(sortie, f)) for f in os.listdir(sortie)) // 1024, "Ko")


def main():
    chemin, travail, quoi = sys.argv[1:4]
    os.makedirs(travail, exist_ok=True)
    mat = os.path.join(travail, "matieres")
    if not os.path.exists(os.path.join(mat, "carte.png")):
        matieres.fabriquer(mat)
        carte_admin(mat)
    d, lampes = tout(chemin)
    print(len(d["P"]), "triangles,", len(lampes), "lampes")
    br = np.zeros(len(d["P"]))
    haut = d["genre"] == cuisson.SOL
    for i, nom in enumerate(NOMS):
        br[haut & (d["salle"] == i)] = STYLES[nom]["brillant"]
    bin_ = os.path.join(travail, "scene.bin")
    lumiere.scene(bin_, d, mat, lampes, brillant=br)
    if quoi == "apercu":
        noms = sys.argv[4].split(",") if len(sys.argv) > 4 else list(VUES)
        r = int(sys.argv[5]) if len(sys.argv) > 5 else 24
        for v in noms:
            o, c = VUES[v]
            lumiere.rendre(bin_, os.path.join(travail, "vue_" + v + ".png"), o, c, 78, (640, 400), r, 2, 1.0)


    elif quoi == "cuire":
        cuire(d, lampes, bin_, mat, int(sys.argv[4]) if len(sys.argv) > 4 else 4)


if __name__ == "__main__":
    main()
