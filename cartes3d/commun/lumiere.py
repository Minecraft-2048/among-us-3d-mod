"""Lien avec le traceur de rayons (cartes3d/traceur) : aperçus et lumière précalculée."""
import os
import struct
import subprocess
import tempfile

import numpy as np
from PIL import Image

ICI = os.path.dirname(os.path.abspath(__file__))
PROJET = os.path.join(ICI, "..", "traceur")


def _outil():
    d = os.environ.get("TRACEUR_SORTIE", os.path.join(tempfile.gettempdir(), "traceur_au3d"))
    dll = os.path.join(d, "Traceur.dll")
    src = max(os.path.getmtime(os.path.join(PROJET, f)) for f in os.listdir(PROJET) if f.endswith((".cs", ".csproj")))
    if not os.path.exists(dll) or os.path.getmtime(dll) < src:
        subprocess.run(["dotnet", "build", PROJET, "-c", "Release", "-o", d, "-p:BaseIntermediateOutputPath=" + os.path.join(d, "obj") + "/"],
                       check=True, stdout=subprocess.DEVNULL)
    return dll


def _lance(*a):
    r = subprocess.run(["dotnet", _outil()] + [str(x) for x in a], capture_output=True, text=True)
    if r.returncode:
        raise RuntimeError(r.stdout + r.stderr[-2000:])
    return r.stdout.strip().split("\n")[-1]


def scene(chemin, d, dossier_matieres, lampes, ciel=(0, 0, 0), brillant=None):
    """d = Maille.fini(). lampes : [(centre, demi-axe u, demi-axe v, émission rvb)]. Les matières lisent leur image dans le dossier."""
    noms = sorted({t for t in np.unique(d["tex"]) if t})
    ims = {}
    with open(chemin, "wb") as f:
        w = lambda fmt, *a: f.write(struct.pack("<" + fmt, *a))
        w("i", len(noms))
        for k, n in enumerate(noms):
            a = np.asarray(Image.open(os.path.join(dossier_matieres, n + ".png")).convert("RGBA"))[::-1]
            ims[n] = k
            w("ii", a.shape[1], a.shape[0])
            f.write(a.tobytes())
        cle = np.zeros((len(d["tex"]), 7), np.int64)
        cle[:, 0] = [ims.get(t, -1) for t in d["tex"]]
        cle[:, 1:4] = np.round(d["teinte"] * 1000)
        cle[:, 4] = np.round(d["eclat"] * 1000)
        cle[:, 5] = d["genre"]
        if brillant is not None:
            cle[:, 6] = np.round(brillant * 1000)
        u, inv = np.unique(cle, axis=0, return_inverse=True)
        w("i", len(u))
        for t, r, g, b, e, genre, br in u:
            e /= 1000.0
            flags = (1 if genre == 2 else 0) | (4 if e > 0 else 0) | (8 if genre == 3 else 0)
            alb = 0.0 if e > 0 else 1.0
            w("4fi3ffi", r / 1000, g / 1000, b / 1000, 0.35 if genre == 2 else 1, t, e, e, e, br / 1000, flags | (16 if alb == 0 else 0))
        n = len(d["P"])
        w("i", n)
        f.write(d["P"].astype(np.float32).reshape(n, 9).tobytes())
        f.write(d["N"].astype(np.float32).reshape(n, 9).tobytes())
        f.write(d["U"].astype(np.float32).reshape(n, 6).tobytes())
        f.write(inv.reshape(-1).astype(np.int32).tobytes())
        w("i", len(lampes))
        for c, a, b, e in lampes:
            w("12f", *c, *a, *b, *e)
        w("3f", *ciel)


def rendre(chemin, sortie, oeil, vers, champ=70, taille=(640, 400), rayons=24, rebonds=2, expo=1.0):
    _lance("rendu", chemin, sortie + ".ppm", taille[0], taille[1], rayons, rebonds, expo, *oeil, *vers, champ)
    im = Image.open(sortie + ".ppm")
    im.load()
    os.remove(sortie + ".ppm")
    im.save(sortie)


def cuire(chemin, P, N, rayons=64, rebonds=3, muet=False):
    """Éclairement (n, 3) reçu en chaque point et distance libre devant lui (n), presque nulle si le point est enfoui."""
    with tempfile.TemporaryDirectory() as t:
        a, b = os.path.join(t, "p"), os.path.join(t, "r")
        np.concatenate([P, N], 1).astype(np.float32).tofile(a)
        m = _lance("cuire", chemin, a, b, rayons, rebonds)
        if not muet:
            print("   ", m)
        r = np.fromfile(b, np.float32).reshape(-1, 4).astype(float)
        return r[:, :3], r[:, 3]
