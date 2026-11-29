# Retravailler une carte dans Blender

Ces scripts servent à voir dans Blender les formes 3D que le mod construit à partir du jeu installé, à y repérer les
erreurs et à préparer leurs corrections. Ils ne contiennent aucune donnée du jeu : tout est lu sur ce PC.

## Ce qui est partagé avec le mod

Les **corrections** d'une carte sont dans `cartes/<carte>.json` : seulement des contours (coordonnées du monde) et des
hauteurs. Elles sont intégrées à `AmongUs3D.dll` et le mod les applique, chez chaque joueur, à la 3D qu'il construit
à partir de son propre jeu (réglage `CorrectionsDesCartes`) :

- `retirer` : enlève les murs, façades, dessus, murets et couvercles venus des collisions nommées, dans une zone
  (tout morceau dont un coin est dans la zone ou à moins de `marge` de son bord) ;
- `prisme` : pose un volume sur le contour `sol` (de `base` à `base` + `hauteur`) dont chaque coin reçoit son point du
  dessin de la carte en bas (`dessin_bas`) et en haut (`dessin_haut`). Les faces tournées vers le sud (celles que le
  jeu dessine) montrent exactement la face dessinée entre son bord du bas et son bord du haut, le dessus montre le
  dessus dessiné ; les autres côtés, jamais dessinés dans le jeu, prennent la couleur unie `cotes`. Un corps opaque est
  posé sous la peau peinte. Les points viennent de mesures sur le dessin (`cartes/mesures_skeld.py`) : ce sont des
  nombres, le dessin lui-même est pris dans le jeu de chaque joueur ;
- `bloc` : prisme qui suit le contour, de la hauteur donnée, peint en entier avec le dessin du jeu (un point à la hauteur
  z montre le dessin de la carte en (x, y + z × k)) ;
- `objet` : pose un objet de la bibliothèque `objets/` (formes simples originales).

## Préparer une correction

1. **Export** (en Entraînement, réglage `OutilsDeTest = true`) : la commande de test `modele exporter` écrit dans
   `BepInEx/AmongUs3D-modeles` la scène 3D construite (`<carte>-procedural.au3m`, formes seulement), l'image de la
   carte vue de dessus (`<carte>-carte.png`, `<carte>-sol.png`) et son cadrage (`<carte>.json`).
2. **Import** : `blender --background --factory-startup --python blender/importer.py -- <dossier> <carte> <scene.blend>`.
3. **Aperçus** : `blender --background <scene.blend> --python blender/apercu.py -- <sortie> dessus nom:x:y:z:lacet:tangage`.
4. **Corrections** : écrire `cartes/<carte>.json`, puis les voir dans Blender :
   `blender --background <scene.blend> --python blender/cartes/appliquer.py -- blender/cartes/<carte>.json <corrige.blend>`.
5. **Essai dans le jeu** : recompiler le mod (le fichier est intégré à la DLL).

Pour une expérience locale, `blender/exporter.py` écrit aussi un modèle complet (`<carte>.au3m`) que le mod charge à la
place de sa construction (réglage `ModelesDeCartes`). Ce modèle, les scènes `.blend` et les images viennent du jeu
installé : ils restent sur ce PC, jamais dans le dépôt ni dans une version publiée (voir `.gitignore`).

## Corrections faites

- **The Skeld** : les contours des collisions restent invisibles ; à leur place, des volumes peints avec leurs vraies
  faces dessinées (`python blender/cartes/mesures_skeld.py` les recalcule) :
  - réserve : conteneurs bleu, vert et rouge, bidon bleu, quatre caisses de biais (deux au sol, deux posées sur les
    conteneurs) ;
  - moteurs haut et bas : pupitre bas à gauche, caisson dont la face avant montre la rambarde et le bas du moteur, et
    le dessus le haut du moteur avec son hublot ; côtés et arrière de couleur unie.
