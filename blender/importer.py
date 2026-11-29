"""Blender : construit la scène d'une carte à partir de l'export du mod (outil de test « modele exporter »).

    blender --background --factory-startup --python blender/importer.py -- <dossier des modèles> <carte> <sortie.blend>

Entrées (dans le dossier des modèles, BepInEx/AmongUs3D-modeles) : <carte>-procedural.au3m (formes), <carte>.json (cadrage)
et les images <carte>-carte.png / <carte>-sol.png (la carte vue de dessus, venue du jeu installé : référence locale, à ne
jamais publier). Repère Blender : x est, y nord, z haut (le mod a haut = -z).
"""
import json
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import au3m  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
dossier, carte, sortie = argv[0], argv[1], argv[2]
meta = json.load(open(os.path.join(dossier, carte + ".json"), encoding="utf-8"))
X0, Y0, X1, Y1 = meta["x0"], meta["y0"], meta["x1"], meta["y1"]


def vider():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for coll in (bpy.data.meshes, bpy.data.materials, bpy.data.images, bpy.data.cameras, bpy.data.lights):
        for d in list(coll):
            coll.remove(d)


def noeuds(mat):
    if hasattr(mat, "use_nodes"):
        try:
            mat.use_nodes = True
        except Exception:
            pass
    nt = mat.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    return nt, out


def materiau_couleur():
    """Couleur des sommets (couleur de base x ombrage, déjà calculée), sans éclairage : comme dans le jeu."""
    mat = bpy.data.materials.new("AU3D_Couleur")
    nt, out = noeuds(mat)
    attr = nt.nodes.new("ShaderNodeVertexColor")
    attr.layer_name = "Couleur"
    em = nt.nodes.new("ShaderNodeEmission")
    nt.links.new(attr.outputs["Color"], em.inputs["Color"])
    nt.links.new(em.outputs["Emission"], out.inputs["Surface"])
    return mat


def materiau_ombre():
    """Ombre douce posée sur le sol (opacité par sommet)."""
    mat = bpy.data.materials.new("AU3D_Ombre")
    nt, out = noeuds(mat)
    attr = nt.nodes.new("ShaderNodeVertexColor")
    attr.layer_name = "Couleur"
    em = nt.nodes.new("ShaderNodeEmission")
    tr = nt.nodes.new("ShaderNodeBsdfTransparent")
    mix = nt.nodes.new("ShaderNodeMixShader")
    nt.links.new(attr.outputs["Color"], em.inputs["Color"])
    nt.links.new(attr.outputs["Alpha"], mix.inputs[0])
    nt.links.new(tr.outputs[0], mix.inputs[1])
    nt.links.new(em.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], out.inputs["Surface"])
    for prop, val in (("surface_render_method", "BLENDED"), ("blend_method", "BLEND")):
        if hasattr(mat, prop):
            try:
                setattr(mat, prop, val)
            except Exception:
                pass
    return mat


def materiau_dessin(nom, image):
    """Dessin de la carte (référence locale), lu aux coordonnées « Dessin » de chaque sommet."""
    mat = bpy.data.materials.new(nom)
    nt, out = noeuds(mat)
    uv = nt.nodes.new("ShaderNodeUVMap")
    uv.uv_map = "Dessin"
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = image
    tex.interpolation = "Closest"
    em = nt.nodes.new("ShaderNodeEmission")
    nt.links.new(uv.outputs["UV"], tex.inputs["Vector"])
    nt.links.new(tex.outputs["Color"], em.inputs["Color"])
    nt.links.new(em.outputs["Emission"], out.inputs["Surface"])
    return mat


def image(nom):
    chemin = os.path.join(dossier, nom)
    if not os.path.exists(chemin):
        return None
    # l'image reste un fichier local à côté du .blend (jamais empaquetée dedans)
    return bpy.data.images.load(chemin, check_existing=True)


def dessin_uv(ax, ay):
    return ((ax - X0) / (X1 - X0), (ay - Y0) / (Y1 - Y0))


def objet(m, mats, collection):
    n = len(m.positions)
    verts = [(x, y, -z) for (x, y, z) in m.positions]
    faces = [tuple(m.indices[i:i + 3]) for i in range(0, len(m.indices) - 2, 3)]
    me = bpy.data.meshes.new(m.nom)
    me.from_pydata(verts, [], faces)
    me.validate(clean_customdata=False)
    me.update()
    # couleur de chaque sommet = (couleur propre ou couleur du maillage) x ombrage ; alpha = opacité
    col = me.color_attributes.new(name="Couleur", type="FLOAT_COLOR", domain="POINT")
    for i in range(n):
        base = m.propres[i] if m.propres is not None else m.couleur
        s = m.ombrage[i] if i < len(m.ombrage) else 1.0
        a = (m.opacites[i] / 255.0) if m.opacites is not None else 1.0
        col.data[i].color = (base[0] * s, base[1] * s, base[2] * s, a)
    # ombrage, couleurs propres et coordonnées du dessin gardés tels quels (pour le retour vers le mod)
    omb = me.attributes.new(name="Ombrage", type="FLOAT", domain="POINT")
    for i in range(n):
        omb.data[i].value = m.ombrage[i] if i < len(m.ombrage) else 1.0
    if m.propres is not None:
        pr = me.color_attributes.new(name="Propre", type="FLOAT_COLOR", domain="POINT")
        for i in range(n):
            pr.data[i].color = (m.propres[i][0], m.propres[i][1], m.propres[i][2], 1.0)
    if m.dessin is not None:
        uvl = me.uv_layers.new(name="Dessin")
        dx = me.attributes.new(name="DessinX", type="FLOAT", domain="POINT")
        dy = me.attributes.new(name="DessinY", type="FLOAT", domain="POINT")
        for i in range(n):
            dx.data[i].value, dy.data[i].value = m.dessin[i]
        for li, loop in enumerate(me.loops):
            uvl.data[li].uv = dessin_uv(*m.dessin[loop.vertex_index])
        me.materials.append(mats["sol"] if (m.drapeaux & au3m.GROUND_ART) else mats["carte"])
    elif m.opacites is not None:
        me.materials.append(mats["ombre"])
    else:
        me.materials.append(mats["couleur"])
    ob = bpy.data.objects.new(m.nom, me)
    ob["nom"] = m.nom
    ob["collision"] = m.collision
    ob["drapeaux"] = m.drapeaux
    ob["couleur"] = list(m.couleur)
    ob["couleurs_propres"] = m.propres is not None
    collection.objects.link(ob)
    return ob


def sol(mats, collection):
    me = bpy.data.meshes.new("AU3D_Sol")
    me.from_pydata([(X0, Y0, 0.0), (X1, Y0, 0.0), (X1, Y1, 0.0), (X0, Y1, 0.0)], [], [(0, 1, 2, 3)])
    uvl = me.uv_layers.new(name="Dessin")
    for li, (u, v) in enumerate(((0, 0), (1, 0), (1, 1), (0, 1))):
        uvl.data[li].uv = (u, v)
    me.materials.append(mats["sol"])
    ob = bpy.data.objects.new("AU3D_Sol", me)
    collection.objects.link(ob)


vider()
nom_carte, maillages = au3m.lire(os.path.join(dossier, carte + "-procedural.au3m"))
img_carte, img_sol = image(carte + "-carte.png"), image(carte + "-sol.png")
mats = {
    "couleur": materiau_couleur(),
    "ombre": materiau_ombre(),
    "carte": materiau_dessin("AU3D_DessinCarte", img_carte),
    "sol": materiau_dessin("AU3D_DessinSol", img_sol or img_carte),
}
scene = bpy.context.scene
proc = bpy.data.collections.new("Procedural")
scene.collection.children.link(proc)
decor = bpy.data.collections.new("Reference")
scene.collection.children.link(decor)
compte = {}
for m in maillages:
    objet(m, mats, proc)
    compte[m.nom] = compte.get(m.nom, 0) + 1
sol(mats, decor)
scene["carte"] = nom_carte
scene["cadrage"] = [X0, Y0, X1, Y1]
bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(sortie))
print("IMPORT|%s|%d maillages|%s" % (nom_carte, len(maillages), ", ".join("%s %d" % kv for kv in sorted(compte.items()))))
