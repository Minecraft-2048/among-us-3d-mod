"""Format AU3M : maillages 3D d'une carte, échangés entre le mod (export / chargement) et Blender.

Fichier compressé (gzip), petit-boutiste :
    "AU3M", version (int32 = 1), nom de la carte (chaîne), nombre de maillages (int32), puis pour chaque maillage :
    nom (chaîne), collision d'origine (chaîne), drapeaux (octet : 1 = peint avec le dessin de la carte, 2 = dessin "sol seul",
    4 = dynamique (porte...), 8 = mur "vision"), couleur R G B (3 float32), nombre de sommets n (int32),
    positions x y z (n x 3 float32, repère du mod : x est, y nord, haut = -z), ombrage (n float32),
    [si drapeau 1] coordonnées dans le dessin de la carte (n x 2 float32, unités du monde),
    couleurs propres (booléen, puis n x 3 float32), opacités (booléen, puis n octets), indices (int32 + n int32).
Une chaîne = longueur en octets (int32) + UTF-8. Aucune image n'est mise dans ce fichier.
"""
import gzip
import struct

TEXTURED, GROUND_ART, DYNAMIC, VISION = 1, 2, 4, 8


class Maillage:
    def __init__(self, nom="", collision="", drapeaux=0, couleur=(1.0, 1.0, 1.0)):
        self.nom = nom
        self.collision = collision
        self.drapeaux = drapeaux
        self.couleur = tuple(couleur)
        self.positions = []   # [(x, y, z)] repère du mod
        self.ombrage = []     # [s]
        self.dessin = None    # [(ax, ay)] ou None
        self.propres = None   # [(r, g, b)] ou None
        self.opacites = None  # bytes ou None
        self.indices = []     # [i, j, k, ...]

    @property
    def peint(self):
        return bool(self.drapeaux & TEXTURED)


def lire(chemin):
    with gzip.open(chemin, "rb") as f:
        data = f.read()
    pos = 0

    def take(fmt):
        nonlocal pos
        v = struct.unpack_from(fmt, data, pos)
        pos += struct.calcsize(fmt)
        return v

    def chaine():
        nonlocal pos
        (n,) = take("<i")
        s = data[pos:pos + n].decode("utf-8")
        pos += n
        return s

    if data[:4] != b"AU3M":
        raise ValueError("pas un fichier AU3M : " + chemin)
    pos = 4
    (version,) = take("<i")
    if version != 1:
        raise ValueError("version AU3M inconnue : %d" % version)
    carte = chaine()
    (compte,) = take("<i")
    maillages = []
    for _ in range(compte):
        m = Maillage(chaine(), chaine())
        (m.drapeaux,) = take("<B")
        m.couleur = take("<3f")
        (n,) = take("<i")
        xyz = take("<%df" % (3 * n))
        m.positions = [xyz[3 * i:3 * i + 3] for i in range(n)]
        m.ombrage = list(take("<%df" % n))
        if m.drapeaux & TEXTURED:
            uv = take("<%df" % (2 * n))
            m.dessin = [uv[2 * i:2 * i + 2] for i in range(n)]
        (propres,) = take("<?")
        if propres:
            c = take("<%df" % (3 * n))
            m.propres = [c[3 * i:3 * i + 3] for i in range(n)]
        (opaque,) = take("<?")
        if opaque:
            m.opacites = data[pos:pos + n]
            pos += n
        (t,) = take("<i")
        m.indices = list(take("<%di" % t))
        maillages.append(m)
    return carte, maillages


def ecrire(chemin, carte, maillages):
    out = bytearray()

    def put(fmt, *v):
        out.extend(struct.pack(fmt, *v))

    def chaine(s):
        b = (s or "").encode("utf-8")
        put("<i", len(b))
        out.extend(b)

    out.extend(b"AU3M")
    put("<i", 1)
    chaine(carte)
    put("<i", len(maillages))
    for m in maillages:
        n = len(m.positions)
        chaine(m.nom)
        chaine(m.collision)
        drapeaux = m.drapeaux | (TEXTURED if m.dessin is not None else 0)
        if m.dessin is None:
            drapeaux &= ~(TEXTURED | GROUND_ART)
        put("<B", drapeaux)
        put("<3f", *m.couleur)
        put("<i", n)
        put("<%df" % (3 * n), *[c for p in m.positions for c in p])
        put("<%df" % n, *(m.ombrage if len(m.ombrage) == n else [1.0] * n))
        if m.dessin is not None:
            put("<%df" % (2 * n), *[c for p in m.dessin for c in p])
        put("<?", m.propres is not None)
        if m.propres is not None:
            put("<%df" % (3 * n), *[c for p in m.propres for c in p])
        put("<?", m.opacites is not None)
        if m.opacites is not None:
            out.extend(bytes(m.opacites))
        put("<i", len(m.indices))
        put("<%di" % len(m.indices), *m.indices)
    with gzip.open(chemin, "wb", compresslevel=6) as f:
        f.write(bytes(out))
