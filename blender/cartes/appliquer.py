"""Blender : applique à la scène importée les corrections d'une carte (blender/cartes/<carte>.json), pour les voir
avant de les essayer dans le jeu. Le mod applique le même fichier au chargement de la carte (CorrectionsDesCartes).

    blender --background <scene.blend> --python blender/cartes/appliquer.py -- <carte.json> <sortie.blend>

Une correction « retirer » enlève les faces dont un coin est dans la zone (ou à moins de « marge » de son bord), sur
les murs, façades, dessus, murets, couvercles, raccords et meubles modelés venus des collisions nommées (seulement les
morceaux nommés dans « morceaux », s'il y en a) ; une correction « prisme » pose
un volume dont chaque coin reçoit son point du dessin en bas et en haut (faces avant et dessus peints, autres côtés de
couleur unie) ; une correction « bloc » pose un prisme qui suit le contour, de la hauteur donnée, peint avec le dessin
du jeu (un point à la hauteur z montre le dessin en (x, y + z * k)). Les « objet » ne sont pas montrés ici.
"""
import json
import os
import sys

import bpy

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
import outils  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
fichier, sortie = argv[0], argv[1]
MURS = ("AU3D_Wall", "AU3D_Mur", "AU3D_Face", "AU3D_DessusMur", "AU3D_Muret", "AU3D_Couvercle", "AU3D_Raccord",
        "AU3D_Obstacle", "AU3D_Tas")


def seulement(collisions, morceaux=()):
    """Épargne tout objet qui ne vient pas de ces collisions (les raccords, communs à toute la carte, sont retirés) ;
    avec « morceaux », épargne aussi les morceaux d'un autre nom (« AU3D_Mur », « AU3D_Raccord »...)."""
    def garder(ob):
        nom = ob.get("nom", ob.name)
        if morceaux and nom not in morceaux:
            return True
        if nom.startswith("AU3D_Raccord"):
            return False
        return ob.get("collision", "") not in collisions
    return garder


donnees = json.load(open(fichier, encoding="utf-8"))
for c in donnees["corrections"]:
    if c["type"] == "retirer":
        zone = [tuple(p) for p in c["zone"]]
        n = outils.retirer_faces(zone, MURS + ("AU3D_Meuble3D",), marge=c.get("marge", 0.0),
                                 garder=seulement(set(c.get("collisions", [])), set(c.get("morceaux", []))))
        print("CORRECTION|retirer|%s|%d faces" % (c.get("nom", "?"), n))
    elif c["type"] == "bloc":
        outils.bloc(c["nom"], [tuple(p) for p in c["contour"]], c["hauteur"], c.get("k", 1.0))
        print("CORRECTION|bloc|%s|hauteur %.2f" % (c["nom"], c["hauteur"]))
    elif c["type"] == "prisme":
        outils.prisme(c["nom"], c["sol"], c["hauteur"], c.get("base", 0.0), c.get("dessin_bas"), c.get("dessin_haut"),
                      c.get("k", 1.0), c.get("cotes"))
        print("CORRECTION|prisme|%s|hauteur %.2f" % (c["nom"], c["hauteur"]))
    elif c["type"] == "objet":
        print("CORRECTION|objet|%s|non montré dans Blender" % c.get("nom", "?"))
bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(sortie))
