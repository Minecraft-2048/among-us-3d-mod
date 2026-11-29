"""Outils de correction d'une carte dans Blender (à utiliser depuis un script de carte, voir cartes/).

Toutes les formes ajoutées sont simples (blocs, prismes) et peintes avec le dessin du jeu au moment de jouer :
un point à la hauteur z montre le dessin de la carte en (x, y + z * k), comme les faces redressées du mod.
Repère Blender : x est, y nord, z haut.
"""
import math

import bmesh
import bpy

TEXTURED, GROUND_ART = 1, 2


def collection(nom="Modele"):
    coll = bpy.data.collections.get(nom)
    if coll is None:
        coll = bpy.data.collections.new(nom)
        bpy.context.scene.collection.children.link(coll)
    return coll


def objets(prefixe=None, collection_nom="Procedural"):
    coll = bpy.data.collections.get(collection_nom)
    if coll is None:
        return []
    return [o for o in coll.all_objects if o.type == "MESH" and (prefixe is None or o.get("nom", o.name).startswith(prefixe))]


def dans(px, py, zone):
    """zone = (x0, y0, x1, y1) ou liste de points [(x, y), ...] (polygone)."""
    if len(zone) == 4 and not isinstance(zone[0], (tuple, list)):
        x0, y0, x1, y1 = zone
        return min(x0, x1) <= px <= max(x0, x1) and min(y0, y1) <= py <= max(y0, y1)
    inside = False
    n = len(zone)
    for i in range(n):
        ax, ay = zone[i]
        bx, by = zone[(i + 1) % n]
        if (ay > py) != (by > py) and px < ax + (bx - ax) * (py - ay) / (by - ay):
            inside = not inside
    return inside


def _dist_seg(px, py, ax, ay, bx, by):
    dx, dy = bx - ax, by - ay
    l2 = dx * dx + dy * dy
    t = 0.0 if l2 < 1e-12 else max(0.0, min(1.0, ((px - ax) * dx + (py - ay) * dy) / l2))
    return math.hypot(px - (ax + dx * t), py - (ay + dy * t))


def pres(px, py, zone, marge):
    """Dans la zone, ou à moins de marge de son bord (zone = polygone [(x, y), ...])."""
    if dans(px, py, zone):
        return True
    n = len(zone)
    return any(_dist_seg(px, py, zone[i][0], zone[i][1], zone[(i + 1) % n][0], zone[(i + 1) % n][1]) <= marge for i in range(n))


def retirer_faces(zone, prefixes=("AU3D_",), zmin=-1.0, zmax=99.0, garder=None, marge=0.0):
    """Retire les faces dont un coin est dans la zone (vue de dessus), ou à moins de marge de son bord, sur les objets
    dont le nom commence par un des préfixes : une plaque à cheval sur le bord part entière (ses deux triangles), au
    lieu de laisser un triangle en biais. garder(ob) -> True pour épargner un objet. Renvoie le nombre de faces retirées."""
    total = 0
    for ob in objets():
        nom = ob.get("nom", ob.name)
        if not any(nom.startswith(p) for p in prefixes) or (garder is not None and garder(ob)):
            continue
        me = ob.data
        bm = bmesh.new()
        bm.from_mesh(me)
        mw = ob.matrix_world
        a_retirer = []
        for f in bm.faces:
            c = mw @ f.calc_center_median()
            if not (zmin <= c.z <= zmax):
                continue
            for v in f.verts:
                p = mw @ v.co
                if pres(p.x, p.y, zone, marge) if marge > 0 else dans(p.x, p.y, zone):
                    a_retirer.append(f)
                    break
        if a_retirer:
            bmesh.ops.delete(bm, geom=a_retirer, context="FACES")
            bm.to_mesh(me)
            me.update()
            total += len(a_retirer)
        bm.free()
    return total


def _ombrage(nx, ny, nz):
    """Luminosité d'une face selon sa normale (lumière d'en haut, un peu du nord-ouest), comme PropShape.Shade."""
    lx, ly, lz = -0.30, 0.45, 0.84
    d = max(0.0, nx * lx + ny * ly + nz * lz)
    return 0.55 + 0.45 * d


def bloc(nom, contour, hauteur, k=1.0, couleur=(1.0, 1.0, 1.0), peint=True, base=0.0, corps=True):
    """Prisme droit : contour [(x, y), ...] (sens quelconque), de base à base + hauteur. Peint : dessus et côtés
    montrent le dessin du jeu en (x, y + z * k) ; sinon couleur unie. Un objet peint reçoit aussi un corps opaque
    sur les mêmes sommets (« <nom>Corps ») : dans le jeu, la peau peinte n'écrit pas la profondeur et laisserait voir
    ses faces du fond. Renvoie l'objet peint (collection « Modele »)."""
    if peint and corps:
        bloc(nom + "Corps", contour, hauteur, k, (0.32, 0.33, 0.37), False, base, False)
    pts = list(contour)
    aire = sum(pts[i][0] * pts[(i + 1) % len(pts)][1] - pts[(i + 1) % len(pts)][0] * pts[i][1] for i in range(len(pts)))
    if aire < 0:
        pts.reverse()
    z0, z1 = base, base + hauteur
    bm = bmesh.new()
    bas = [bm.verts.new((x, y, z0)) for x, y in pts]
    haut = [bm.verts.new((x, y, z1)) for x, y in pts]
    bm.faces.new(haut)
    n = len(pts)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((bas[i], bas[j], haut[j], haut[i]))
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    # sommets séparés par face (ombrage net par face)
    bmesh.ops.split_edges(bm, edges=bm.edges[:])
    me = bpy.data.meshes.new(nom)
    bm.to_mesh(me)
    bm.free()
    _attributs(me, k, couleur, peint)
    ob = bpy.data.objects.new(nom, me)
    ob["nom"] = nom
    ob["collision"] = ""
    ob["drapeaux"] = (TEXTURED | GROUND_ART) if peint else 0
    ob["couleur"] = list(couleur)
    collection().objects.link(ob)
    return ob


def _attributs(me, k, couleur, peint):
    n = len(me.vertices)
    omb = me.attributes.new(name="Ombrage", type="FLOAT", domain="POINT")
    col = me.color_attributes.new(name="Couleur", type="FLOAT_COLOR", domain="POINT")
    dx = me.attributes.new(name="DessinX", type="FLOAT", domain="POINT")
    dy = me.attributes.new(name="DessinY", type="FLOAT", domain="POINT")
    valeur = [1.0] * n
    for p in me.polygons:
        s = _ombrage(*p.normal)
        for vi in p.vertices:
            valeur[vi] = s
    for i, v in enumerate(me.vertices):
        omb.data[i].value = valeur[i]
        dx.data[i].value = v.co.x
        dy.data[i].value = v.co.y + v.co.z * k
        c = (1.0, 1.0, 1.0) if peint else couleur
        col.data[i].color = (c[0] * valeur[i], c[1] * valeur[i], c[2] * valeur[i], 1.0)
    if peint:
        uv = me.uv_layers.new(name="Dessin")
        scene = bpy.context.scene
        x0, y0, x1, y1 = scene.get("cadrage", (0.0, 0.0, 1.0, 1.0))
        for li, loop in enumerate(me.loops):
            i = loop.vertex_index
            uv.data[li].uv = ((dx.data[i].value - x0) / (x1 - x0), (dy.data[i].value - y0) / (y1 - y0))
        mat = bpy.data.materials.get("AU3D_DessinSol")
        if mat is not None:
            me.materials.append(mat)
    else:
        mat = bpy.data.materials.get("AU3D_Couleur")
        if mat is not None:
            me.materials.append(mat)


class _Faces:
    """Faces planes à sommets propres (ombrage net par face) : coins, point du dessin, couleur et ombrage de chaque sommet."""

    def __init__(self):
        self.v, self.f, self.d, self.c, self.s = [], [], [], [], []

    def face(self, coins, dessin, couleur):
        (x0, y0, z0), (x1, y1, z1), (x2, y2, z2) = coins[0], coins[1], coins[2]
        ux, uy, uz, vx, vy, vz = x1 - x0, y1 - y0, z1 - z0, x2 - x0, y2 - y0, z2 - z0
        nx, ny, nz = uy * vz - uz * vy, uz * vx - ux * vz, ux * vy - uy * vx
        n = math.sqrt(nx * nx + ny * ny + nz * nz) or 1.0
        s = _ombrage(nx / n, ny / n, nz / n)
        base = len(self.v)
        self.v += list(coins)
        self.d += list(dessin)
        self.c += [tuple(couleur)] * len(coins)
        self.s += [s] * len(coins)
        self.f.append(tuple(range(base, base + len(coins))))

    def objet(self, nom, peint):
        me = bpy.data.meshes.new(nom)
        me.from_pydata(self.v, [], self.f)
        me.update()
        omb = me.attributes.new(name="Ombrage", type="FLOAT", domain="POINT")
        col = me.color_attributes.new(name="Couleur", type="FLOAT_COLOR", domain="POINT")
        for i, s in enumerate(self.s):
            omb.data[i].value = s
            c = (1.0, 1.0, 1.0) if peint else self.c[i]
            col.data[i].color = (c[0] * s, c[1] * s, c[2] * s, 1.0)
        if peint:
            dx = me.attributes.new(name="DessinX", type="FLOAT", domain="POINT")
            dy = me.attributes.new(name="DessinY", type="FLOAT", domain="POINT")
            for i, (x, y) in enumerate(self.d):
                dx.data[i].value, dy.data[i].value = x, y
            uv = me.uv_layers.new(name="Dessin")
            x0, y0, x1, y1 = bpy.context.scene.get("cadrage", (0.0, 0.0, 1.0, 1.0))
            for li, loop in enumerate(me.loops):
                x, y = self.d[loop.vertex_index]
                uv.data[li].uv = ((x - x0) / (x1 - x0), (y - y0) / (y1 - y0))
            mat = bpy.data.materials.get("AU3D_DessinSol")
        else:
            propre = me.color_attributes.new(name="Propre", type="FLOAT_COLOR", domain="POINT")
            for i, c in enumerate(self.c):
                propre.data[i].color = (c[0], c[1], c[2], 1.0)
            mat = bpy.data.materials.get("AU3D_Couleur")
        if mat is not None:
            me.materials.append(mat)
        ob = bpy.data.objects.new(nom, me)
        ob["nom"] = nom
        ob["collision"] = ""
        ob["drapeaux"] = (TEXTURED | GROUND_ART) if peint else 0
        ob["couleur"] = [1.0, 1.0, 1.0]
        collection().objects.link(ob)
        return ob


def prisme(nom, sol, hauteur, base=0.0, dessin_bas=None, dessin_haut=None, k=1.0, cotes=None):
    """Volume peint, même règle que le mod (WallSystem.AddPrism) : prisme droit sur le contour « sol », de base à
    base + hauteur. Chaque coin a son point du dessin en bas (dessin_bas, sinon le coin) et en haut (dessin_haut,
    sinon le coin décalé de hauteur * k vers le nord) : une face avant montre la face dessinée entre ses deux bords,
    le dessus montre le dessus dessiné. Avec « cotes » (couleur), seuls le dessus et les faces tournées vers le sud
    sont peints, les autres côtés (jamais dessinés dans le jeu) sont de cette couleur. Corps opaque « <nom>Corps »
    sous la peau peinte. Renvoie la peau (collection « Modele »)."""
    n = len(sol)
    pts = [tuple(p) for p in sol]
    bas = [tuple(p) for p in dessin_bas] if dessin_bas and len(dessin_bas) == n else list(pts)
    haut = [tuple(p) for p in dessin_haut] if dessin_haut and len(dessin_haut) == n else [(x, y + hauteur * k) for x, y in pts]
    aire = sum(pts[i][0] * pts[(i + 1) % n][1] - pts[(i + 1) % n][0] * pts[i][1] for i in range(n))
    if aire < 0:
        pts.reverse()
        bas.reverse()
        haut.reverse()
    z0, z1 = base, base + hauteur
    uni = cotes is not None and len(cotes) >= 3
    gris = (0.32, 0.33, 0.37)
    peau, corps = _Faces(), _Faces()
    dessus = [(x, y, z1) for x, y in pts]
    peau.face(dessus, haut, (1.0, 1.0, 1.0))
    corps.face(dessus, haut, gris)
    for i in range(n):
        j = (i + 1) % n
        dx, dy = pts[j][0] - pts[i][0], pts[j][1] - pts[i][1]
        longueur = math.hypot(dx, dy)
        if longueur < 1e-4:
            continue
        dessinee = not uni or -dx / longueur < -0.05  # normale (dy, -dx) : face tournée vers le sud
        coins = [(pts[i][0], pts[i][1], z0), (pts[j][0], pts[j][1], z0), (pts[j][0], pts[j][1], z1), (pts[i][0], pts[i][1], z1)]
        dessin = [bas[i], bas[j], haut[j], haut[i]]
        corps.face(coins, dessin, gris if dessinee else tuple(cotes))
        if dessinee:
            peau.face(coins, dessin, (1.0, 1.0, 1.0))
    corps.objet(nom + "Corps", False)
    return peau.objet(nom, True)


def boite(nom, x0, y0, x1, y1, hauteur, k=1.0, couleur=(1.0, 1.0, 1.0), peint=True, base=0.0):
    return bloc(nom, [(x0, y0), (x1, y0), (x1, y1), (x0, y1)], hauteur, k, couleur, peint, base)


def cylindre(nom, cx, cy, rayon, hauteur, cotes=24, k=1.0, couleur=(1.0, 1.0, 1.0), peint=True, base=0.0):
    pts = [(cx + rayon * math.cos(2 * math.pi * i / cotes), cy + rayon * math.sin(2 * math.pi * i / cotes)) for i in range(cotes)]
    return bloc(nom, pts, hauteur, k, couleur, peint, base)
