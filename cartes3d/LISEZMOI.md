# Cartes modélisées

Ce dossier fabrique les cartes entièrement en 3D que le mod montre à la place du décor fait avec les dessins du jeu
(touche **F4**, réglage `CarteModelisee`). Pour l'instant : **The Skeld**.

## Crédit

This work is based on ["Among Us - Map "The Skeld""](https://sketchfab.com/3d-models/among-us-map-the-skeld-59a93886f9e74ff6836dff0c269da45f)
by [Pablopcb](https://sketchfab.com/pablopcb) licensed under [CC-BY-4.0](http://creativecommons.org/licenses/by/4.0/).

Ce qui a changé : les meubles du modèle ont été replacés sur les collisions du jeu, repeints et cernés de noir ; les murs,
les sols, les plafonds, les portes, les lampes, les matières et la lumière sont refaits ici. Le résultat
(`skeld/integre`) reste sous CC-BY 4.0. Le dessin de The Skeld appartient à Innersloth LLC ; ce mod n'est pas affilié à
Innersloth. Rien ici ne vient des fichiers du jeu installé.

## Ce que contient le dossier

| Fichier | Rôle |
|---|---|
| `skeld/plan.py` | Contour et hauteur des salles, portes, dans le repère du jeu |
| `skeld/styles.py` | Couleurs, matières, lampes et brillance de chaque salle |
| `skeld/objets.py` | Meubles pris dans le modèle de Pablopcb : lesquels, et où les poser |
| `skeld/construire.py` | Assemble la carte, calcule la lumière et écrit `skeld/integre` |
| `skeld/integre/` | La carte prête, que la compilation range dans la DLL (`skeld.au3c` et ses matières) |
| `commun/` | Outils : maillage, matières dessinées par calcul, cuisson de la lumière, images des cloisons |
| `traceur/` | Traceur de rayons (C#) qui calcule la lumière et les ombres |

## Refaire la carte

Il faut Python 3 avec `numpy` et `Pillow`, le SDK .NET 8, et le modèle de Pablopcb au format glTF (à télécharger sur Sketchfab,
il n'est pas fourni ici).

```bash
python cartes3d/skeld/construire.py modele/scene.gltf travail apercu refectoire,admin
```

montre quelques salles en moins d'une minute (images dans `travail`), et

```bash
python cartes3d/skeld/construire.py modele/scene.gltf travail cuire 4
```

calcule la lumière définitive et réécrit `cartes3d/skeld/integre`. Il reste à recompiler le mod.
