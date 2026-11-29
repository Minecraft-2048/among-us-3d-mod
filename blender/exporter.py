"""Blender : écrit le modèle d'une carte pour le mod (format AU3M), à partir de la scène retravaillée.

    blender --background <scene.blend> --python blender/exporter.py -- <sortie.au3m>

Exporte les objets maillage visibles des collections « Procedural » et « Modele » (pas la collection « Reference ») :
modificateurs appliqués, repère monde, triangulé. Chaque objet porte (voir importer.py) : « nom », « drapeaux »
(1 peint avec le dessin de la carte, 2 dessin « sol seul », 4 dynamique, 8 mur vision), « couleur » (R, G, B) ; son
maillage : attributs de sommet « Ombrage » (float), « Propre » (couleur, facultatif), « DessinX » / « DessinY »
(coordonnées dans le dessin de la carte, pour un objet peint) et l'alpha de « Couleur » pour une ombre posée au sol.
"""
import os
import sys

import bmesh
import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import au3m  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
sortie = argv[0]
scene = bpy.context.scene
deps = bpy.context.evaluated_depsgraph_get()


def valeurs(me, nom, defaut, largeur=1):
    a = me.attributes.get(nom)
    if a is None or a.domain != "POINT":
        return None
    if largeur == 1:
        return [d.value for d in a.data]
    return [tuple(d.color[:largeur]) for d in a.data]


def maillage_de(ob):
    eval_ob = ob.evaluated_get(deps)
    me = bpy.data.meshes.new_from_object(eval_ob, preserve_all_data_layers=True, depsgraph=deps)
    me.transform(ob.matrix_world)
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bm.to_mesh(me)
    bm.free()
    return me


maillages = []
for nom_coll in ("Procedural", "Modele"):
    coll = bpy.data.collections.get(nom_coll)
    if coll is None:
        continue
    for ob in list(coll.all_objects):  # liste figée : créer des maillages pendant le parcours le dérègle
        if ob.type != "MESH" or ob.hide_render or ob.get("exclure", False):
            continue
        me = maillage_de(ob)
        n = len(me.vertices)
        if n == 0 or len(me.polygons) == 0:
            bpy.data.meshes.remove(me)
            continue
        drapeaux = int(ob.get("drapeaux", 0))
        m = au3m.Maillage(ob.get("nom", ob.name), ob.get("collision", ""), drapeaux, tuple(ob.get("couleur", (0.6, 0.6, 0.65))))
        m.positions = [(v.co.x, v.co.y, -v.co.z) for v in me.vertices]
        m.ombrage = valeurs(me, "Ombrage", 1.0) or [1.0] * n
        propres = valeurs(me, "Propre", None, 3)
        m.propres = propres
        if drapeaux & au3m.TEXTURED:
            dx, dy = valeurs(me, "DessinX", None), valeurs(me, "DessinY", None)
            if dx is None or dy is None:  # objet peint créé sans coordonnées : dessin pris juste en dessous
                dx = [v.co.x for v in me.vertices]
                dy = [v.co.y for v in me.vertices]
            m.dessin = list(zip(dx, dy))
        coul = me.color_attributes.get("Couleur")
        if coul is not None and coul.domain == "POINT" and any(d.color[3] < 0.999 for d in coul.data):
            m.opacites = bytes(max(0, min(255, int(round(d.color[3] * 255)))) for d in coul.data)
        m.indices = [i for p in me.polygons for i in p.vertices]
        maillages.append(m)
        bpy.data.meshes.remove(me)

au3m.ecrire(sortie, scene.get("carte", "?"), maillages)
print("EXPORT|%s|%d maillages|%d sommets" % (sortie, len(maillages), sum(len(m.positions) for m in maillages)))
