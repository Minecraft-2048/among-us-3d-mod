"""Blender : images d'aperçu d'une scène de carte, pour repérer les erreurs.

    blender --background <scene.blend> --python blender/apercu.py -- <dossier de sortie> <vue> [<vue> ...]

Une vue : « dessus » (toute la carte vue d'en haut) ou « nom:x:y:z:lacet:tangage » (caméra en (x, y, z), lacet 0 = nord,
90 = est ; tangage négatif = vers le bas). Images de 1280 x 720 (dessus : à la forme de la carte).
"""
import math
import os
import sys

import bpy

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
sortie, vues = argv[0], argv[1:]
os.makedirs(sortie, exist_ok=True)
scene = bpy.context.scene

for moteur in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE", "BLENDER_WORKBENCH"):
    try:
        scene.render.engine = moteur
        break
    except Exception:
        continue
if scene.world is None:
    scene.world = bpy.data.worlds.new("Fond")
scene.world.color = (0.02, 0.03, 0.05)
try:
    scene.view_settings.view_transform = "Standard"  # couleurs du jeu telles quelles
except Exception:
    pass
scene.render.image_settings.file_format = "PNG"

cam_data = bpy.data.cameras.new("Apercu")
cam = bpy.data.objects.new("Apercu", cam_data)
scene.collection.objects.link(cam)
scene.camera = cam
x0, y0, x1, y1 = scene.get("cadrage", (-30.0, -20.0, 30.0, 20.0))

for vue in vues:
    if vue == "dessus":
        w, h = x1 - x0, y1 - y0
        scene.render.resolution_x = 1600
        scene.render.resolution_y = max(200, int(1600 * h / w))
        cam_data.type = "ORTHO"
        cam_data.ortho_scale = max(w, h)
        cam.location = ((x0 + x1) / 2, (y0 + y1) / 2, 30.0)
        cam.rotation_euler = (0.0, 0.0, 0.0)
        cam_data.clip_end = 100.0
        nom = "dessus"
    else:
        p = vue.split(":")
        nom = p[0]
        x, y, z, lacet, tangage = (float(v) for v in p[1:6])
        scene.render.resolution_x, scene.render.resolution_y = 1280, 720
        cam_data.type = "PERSP"
        cam_data.sensor_fit = "VERTICAL"
        cam_data.angle_y = math.radians(55.0)
        cam_data.clip_start, cam_data.clip_end = 0.05, 200.0
        cam.location = (x, y, z)
        cam.rotation_euler = (math.radians(90.0 + tangage), 0.0, math.radians(-lacet))
    scene.render.filepath = os.path.join(sortie, nom + ".png")
    bpy.ops.render.render(write_still=True)
    print("APERCU|" + scene.render.filepath)
