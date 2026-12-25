# AmongUs3D — jouer à Among Us en vue 3D

Mod **client** pour Among Us (Windows, BepInEx 6) qui remplace la vue de dessus par une **vraie vue 3D à la
première personne** : la souris dirige la caméra comme dans Minecraft, les murs et les meubles ont du volume,
et les joueurs sont de vrais petits personnages 3D.

![Le réfectoire de la carte modélisée](docs/images/carte3d-refectoire.jpg)

## Deux décors au choix : F4 passe de l'un à l'autre

**1. La carte modélisée** (The Skeld). Toute la carte est un vrai modèle 3D : cloisons à panneaux, plafonds bas et lampes,
meubles et machines en volume, contours noirs, lumière et ombres calculées à l'avance, sols brillants qui reflètent la salle.

| Administration | Oxygène |
|---|---|
| ![Administration](docs/images/carte3d-administration.jpg) | ![Oxygène](docs/images/carte3d-oxygene.jpg) |
| **Sécurité** | **Réacteur** |
| ![Sécurité](docs/images/carte3d-securite.jpg) | ![Réacteur](docs/images/carte3d-reacteur.jpg) |
| **Infirmerie** | **Réserve** |
| ![Infirmerie](docs/images/carte3d-infirmerie.jpg) | ![Réserve](docs/images/carte3d-reserve.jpg) |

Ses meubles viennent du modèle [« Among Us - Map "The Skeld" »](https://sketchfab.com/3d-models/among-us-map-the-skeld-59a93886f9e74ff6836dff0c269da45f)
de [Pablopcb](https://sketchfab.com/pablopcb), sous licence [CC-BY 4.0](https://creativecommons.org/licenses/by/4.0/) (voir [Mentions](#mentions)).

**2. Le décor fait avec les dessins du jeu** (toutes les cartes). Le mod construit la 3D à partir des dessins et des collisions
de ton jeu : façades redressées, murs habillés aux mêmes couleurs, meubles en volume peints avec leur vrai dessin.

| Un réfectoire | Une salle des machines, à la 3e personne |
|---|---|
| ![Réfectoire](docs/images/dessins-refectoire.jpg) | ![Salle des machines](docs/images/dessins-machines.jpg) |
| **Une réserve** | **Une porte fermée** |
| ![Réserve](docs/images/dessins-reserve.jpg) | ![Porte](docs/images/dessins-porte.jpg) |

> Toutes ces images sont calculées avec le vrai code du mod, mais **hors du jeu**, par son banc d'essai (`tests/banc`).
> Celles du second décor montrent un petit vaisseau inventé pour les essais : dans le jeu, ce sont les dessins de ta carte.

Les joueurs, les cadavres, les chapeaux et les fantômes sont aussi en 3D (photos prises en jeu avec la version 1.1 ; le
décor a beaucoup changé depuis) :

| Un autre joueur | Un cadavre à signaler |
|---|---|
| ![Personnage 3D](docs/images/personnage-3d.jpg) | ![Cadavre 3D](docs/images/cadavre-3d.jpg) |

![Chapeau 3D vu de côté, de face et de dos](docs/images/chapeau-3d.jpg)

![Touches sur les boutons et fantôme 3D avec son chapeau](docs/images/touches-et-fantome.jpg)

Le jeu lui-même n'est pas modifié : vitesse, collisions, tâches, votes, réseau… tout reste celui d'Among Us.
Les autres joueurs n'ont **pas** besoin du mod et ne voient aucune différence.

> Mod non officiel. Il n'apporte aucun avantage : il reproduit la vision du jeu, et une vue 3D voit même
> *moins* qu'une vue de dessus. Joue-le de préférence en partie privée avec tes amis.

---

## Ce que fait le mod

| Élément | En 3D |
|---|---|
| **Caméra** | Première personne (ou troisième personne avec F6). La souris tourne la caméra, haut/bas compris. En troisième personne, elle tourne autour du personnage : regarder vers le bas la fait monter, comme dans Minecraft. Elle **ne traverse jamais les murs** ni le plafond et passe sous le dessus des portes : contre une cloison, elle se rapproche du personnage, qui s'efface s'il bouche la vue, puis elle s'éloigne de nouveau en douceur. La **molette** la rapproche ou l'éloigne ; tout près, on passe en première personne. |
| **Déplacements** | Relatifs à la caméra : avancer, reculer, pas de côté. La vitesse et les collisions restent celles du jeu. |
| **Carte modélisée** | Sur **The Skeld**, la carte entière est un modèle 3D (**F4** passe au décor fait avec les dessins, et inversement, même en pleine partie ; le choix est retenu). Ses murs sont calés sur ceux du jeu, là où le personnage bute vraiment, et ses meubles sur leurs collisions : seule l'apparence change. La lumière, les ombres et les ombres d'angle sont calculées à l'avance salle par salle. Les portes coulissent, les écrans et les tubes restent allumés dans le noir, les lampes s'éteignent avec le sabotage des lumières, et les bouches d'aération et les objets à utiliser s'éclairent comme dans le jeu. La version retournée de la carte (« dlekS ehT ») est reconnue. |
| **Murs** | Construits là où le personnage bute réellement. Leur dessin d'origine (fenêtres, consoles de tâches, portes, sièges…) est **redressé à la verticale**. Les portes apparaissent quand elles se ferment. Les murs sont **complets** : les trous dans un mur droit et les côtés de salle dont la cloison est en retrait sont refermés à pleine hauteur, et de petits raccords ferment les fentes entre deux murs voisins. Vus d'en haut, les murs ont un **dessus** : on ne voit plus leur dessin couché au sol entre la façade et l'arrière, et les blocs fermés (blocs de mur, tas d'or de la chambre forte de The Airship) ont un couvercle peint avec leur dessin. Sur Polus, les trous d'un mur droit (couloirs couverts) deviennent des **fenêtres** : un appui et un linteau, on voit dehors au travers comme en 2D. Sur les cartes d'intérieur, ils sont **habillés** : au-dessus de la façade dessinée et sur les côtés de la pièce, que le jeu ne dessine jamais, des panneaux, des lames, une corniche et une plinthe en relief prennent les couleurs de la salle, relevées sur ses dessins. |
| **Portes** | Une porte fermée est **debout** dans son encadrement, avec son dessin (portes de sabotage, portes de décontamination de MIRA HQ et de Polus…). Elle s'efface quand elle s'ouvre. Le passage a un vrai encadrement : deux montants et un dessus de porte aux couleurs de chaque salle. Les portes que le jeu ne montre que par la tranche (passages est-ouest) ont de vrais battants. |
| **Plafond et lumière** | Sur les cartes d'intérieur, un plafond à dalles ferme les salles, avec de vraies **lampes** au-dessus des endroits où l'on marche. Chaque lampe éclaire sa salle : lumière teintée par la couleur des murs, **ombres douces** au pied des murs et sous les meubles, coins plus sombres. Le plafond s'efface quand la caméra de la 3e personne monte au-dessus des murs. |
| **Meubles** | De **vrais objets modelés en 3D**, comme dans Blender : tables rondes à pied central entourées de bancs, bouton d'urgence en dôme rouge, consoles inclinées, caisses à cadre, lits (même collés à une cloison), chaises de bureau. Les meubles non reconnus gardent leur forme, avec des arêtes arrondies et une plinthe, y compris les objets adossés à un mur (cœur du réacteur, pupitre de la sécurité…). Le mod **mesure chaque dessin** avant de le poser : largeur, hauteur du dessus et de la face avant, couleurs. Le dessin tombe donc à sa place, sur la bonne face ; les faces que le jeu ne montre jamais (côtés, arrière) prennent la face avant en miroir ou sa couleur unie, jamais un bout de sol. Les objets ronds (colonnes, bidons, cuves) sont vraiment ronds. Tous ont un **contour noir**, comme dans un dessin animé. Les **meubles hauts** (distributeurs de MIRA HQ, armoires, machines) ont leur vraie hauteur. Un meuble dessiné dans le contour même de la pièce (lits de l'infirmerie de The Airship, tas de caisses de la réserve de Polus, placard, évier) devient un **bloc bas** peint avec son dessin devant et dessus, au lieu d'un mur de 2 m portant son image. |
| **Sol** | La carte 2D d'origine (bouches d'aération, surbrillances, décor) est plaquée au sol, mise à jour en direct, **sans les meubles ni les portes** déjà dressés en 3D : on ne voit plus la table dessinée à plat sous la table 3D. Quand le dessin d'un meuble fait partie de l'image de la pièce (tables de la cafétéria et lits de l'infirmerie de The Skeld), il est **effacé** : le carrelage voisin, copié en suivant ses joints, le remplace. Ce qui dépasse du meuble dans le dessin (les feuilles d'une plante) est découpé et dressé debout. S'il n'y a pas de sol semblable à côté, une ombre douce le recouvre. Les murs sont peints de la même façon (un pupitre posé devant un mur n'y est plus recopié), et le dessin plaqué sur le dessus des meubles est calé sur la hauteur que montre leur dessin. |
| **Relief** | Sur **The Fungle**, le terrain a de vrais niveaux : les hauteurs que l'on atteint par les échelles sont au-dessus de la jungle, la falaise monte (en pente raide), et la caméra s'élève quand on grimpe. |
| **Personnages** | Vrais modèles 3D aux couleurs du joueur : corps, visière, sac à dos, jambes qui marchent, contour noir. Les cadavres aussi (demi-corps et os). Le nom reste affiché au-dessus. Une petite ombre ronde les pose sur le sol. |
| **Animations** | Elles sont jouées **en 3D**. Quand un joueur est tué, son corps **tombe à plat** sur le sol, dans la direction où il regardait, avec un petit rebond. Tué par la **Vipère**, le corps s'affaisse, verdit et **se dissout** dans une flaque d'acide, au rythme du jeu. Les joueurs **sautent dans les bouches d'aération** et en ressortent, grimpent aux échelles dos à toi, et apparaissent en grandissant. |
| **Chapeaux et accessoires** | Ils deviennent des **objets en volume**, fabriqués à partir de leur dessin : le chapeau sur la tête, la **visière** sur l'avant du visage, l'**animal** qui te suit (il se tourne dans le sens de la marche et sautille). Les chapeaux qui entourent la tête (casquettes, bonnets, couronnes, capuches, perruques, hauts-de-forme, même penchés) l'**épousent comme une vraie coiffe**, fermée sur le dessus, et les pointes d'une couronne se répartissent tout autour ; ce qui dépasse (visière de casquette, cornes, oreilles) et les objets posés sur la tête (gâteau, étoile, ballon) sont arrondis, sans devenir des plaques. De côté on retrouve le dessin du jeu, avec un contour noir. La **combinaison** est peinte sur le corps et les jambes 3D. Les parties fines des animaux (oreilles, queues, antennes) restent rondes. Tous les objets du magasin ont été vérifiés un par un. |
| **Inventaire** | Dans le menu Inventaire, ton personnage est montré **en 3D** (avec chapeau, visière et combinaison) et tourne doucement sur lui-même. **F5** repasse l'aperçu en 2D (et inversement). |
| **Fantômes** | Quand tu meurs, la vue **reste en 3D** et tu deviens un **fantôme 3D** transparent qui flotte, avec une queue à la place des jambes (ton chapeau aussi). Les autres fantômes sont en 3D de la même façon. |
| **Animaux** | Quand tu caresses ton animal, la main et les cœurs s'affichent **sur l'animal**. En 1re personne, la caméra recule un peu et se tourne vers lui le temps de l'animation. |
| **Touches sur les boutons** | En petit, en bas de chaque bouton du jeu (Tuer, Sabotage, Conduit, Signaler, Utiliser, Capacité, Caresser, Carte…), la touche du clavier qui fait la même chose, lue dans tes réglages de touches d'Among Us. La lettre affichée est celle de **ton** clavier : le jeu repère les touches par leur place, donc sur un clavier français (AZERTY) « Tuer » est sur **A**. |
| **Vision** | Le rayon de vision du jeu est respecté : obscurité au-delà, joueurs invisibles hors de vue ou derrière un mur, sabotage des lumières, vision d'imposteur, vision totale des fantômes. |
| **Interface** | Le HUD du jeu (Utiliser, Signaler, Tuer, tâches, carte, chat) reste affiché par-dessus la 3D. |
| **Flèches de sabotage** | Elles suivent la caméra : posées juste au-dessus de l'endroit visé quand il est devant toi, sinon en boussole autour du centre de l'écran (en haut = devant, à droite = à droite, en bas = derrière). |
| **Mini-carte** | Une petite copie de la vue 2D normale, avec une flèche qui indique où tu regardes. |
| **Tâches** | La fenêtre d'une tâche ou d'un mini-jeu (caméras, ordinateur…) s'affiche en 2D **par-dessus la vue 3D**, qui reste en arrière-plan. Le curseur revient tout seul. |
| **Bouches d'aération** | Dans un conduit, la vue reste en 3D : la caméra se place au-dessus de la grille, comme à la 3e personne, et des **flèches posées sur le sol** mènent aux conduits voisins (clic dessus). |
| **Fantôme qui suit un joueur** | Quand un fantôme « hante » un joueur, la vue reste en 3D, caméra derrière le joueur suivi. |
| **Retour en 2D automatique** | Seulement pour les écrans pleins : réunions, éjections et intro. |

---

## Commandes (PC)

Les touches de déplacement sont celles du jeu (ZQSD / WASD / flèches, selon tes réglages Among Us).

| Action | Commande |
|---|---|
| Regarder autour de soi | **Souris** (curseur caché, comme dans Minecraft) |
| Avancer / reculer / pas de côté | Touches de déplacement du jeu |
| Utiliser (tâche, bouton, **bouche d'aération**) | **Clic gauche**, ou la touche habituelle du jeu. Le clic ne caresse jamais l'animal : c'est la touche du jeu qui le fait |
| Ouvrir le chat (quand il est disponible) | **T** |
| Ouvrir les paramètres du jeu | **Échap** |
| Dans un conduit : changer de conduit / tourner la vue | **Clic** sur une flèche du sol / **clic droit maintenu** |
| Libérer le curseur pour cliquer sur l'interface | **Alt gauche maintenu** |
| Caméra à la souris oui / non | **F8** (sans la souris : gauche / droite tournent la caméra) |
| Sensibilité de la caméra − / + | **F10** / **F11** |
| 3D / 2D | **F5** (dans l'inventaire : aperçu du personnage en 3D / 2D) |
| Changer de décor sur The Skeld : carte modélisée / dessins du jeu | **F4** |
| 1re / 3e personne | **F6** |
| Rapprocher / éloigner la caméra de la 3e personne | **Molette** (tout près = 1re personne ; depuis la 1re personne, molette vers soi = 3e personne) |
| Mini-carte | **F7** |
| Capture d'écran (dossier `BepInEx/AmongUs3D-captures`) | **F12** |
| Diagnostic dans le journal | **F9** |
| Tuer, Sabotage, Signaler, Carte… | Touches habituelles du jeu, **écrites en petit sur chaque bouton** (sur un clavier français : A, Tab, R, Tab…) |

Le curseur est rendu automatiquement dès qu'un menu, une tâche, le chat ou la carte est ouvert.

> Règle les contrôles d'Among Us sur **Clavier** ou **Clavier et souris** (pas « Souris seule »,
> qui envoie le personnage vers le curseur).

---

## Installation (Windows)

1. **Installe BepInEx 6 (IL2CPP)**, build *be.735* — celle des mods Among Us actuels :
   - Steam / itch.io : [BepInEx IL2CPP **x86**](https://builds.bepinex.dev/projects/bepinex_be/735/BepInEx-Unity.IL2CPP-win-x86-6.0.0-be.735%2B5fef357.zip)
   - Epic / Xbox / Microsoft Store : [BepInEx IL2CPP **x64**](https://builds.bepinex.dev/projects/bepinex_be/735/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.735%2B5fef357.zip)
2. Extrais le zip **dans le dossier du jeu** (là où se trouve `Among Us.exe`).
3. Lance le jeu **une première fois** (c'est long : BepInEx prépare ses fichiers), puis quitte.
4. Télécharge `AmongUs3D.dll` dans les [Releases](../../releases) et copie-le dans `Among Us/BepInEx/plugins/`.
5. Lance le jeu : la 3D s'active dès que tu entres dans un lobby ou une partie.

Pour désinstaller : supprime `BepInEx/plugins/AmongUs3D.dll`.

**Fenêtré ou plein écran** (petit mod facultatif, indépendant de la 3D) : `AmongUsFenetre.dll` dans
`BepInEx/plugins/`. **Alt + Entrée** passe d'une fenêtre 16:9 au plein écran à la résolution de l'écran, et le dernier
mode est repris au lancement suivant. Le curseur au bord haut de l'image fait aussi apparaître, en haut à droite, un
petit menu **Plein écran / Fenêtré** avec les touches assignées, comme une fenêtre de Windows. Voir
[son propre dépôt](https://github.com/Minecraft-2048/among-us-windowed-mod).

### Ce qui a été essayé

- **Essayé en jeu** (novembre 2026, Among Us 2026.9.29, version Microsoft Store / Xbox, BepInEx be.735 x64) :
  The Skeld, The Fungle, le lobby ; souris, tâches, réunion, bouches d'aération, imposteur, cadavres.
  Version 1.1 : touches sur les boutons (équipier et imposteur), chapeau 3D, caresse de l'animal et fantôme 3D
  (rôle d'ange gardien de l'Entraînement), sur The Skeld.
  Version 1.3, sur The Skeld en Entraînement : les quatre lits de l'infirmerie en 3D, le mur du couloir nord
  complété ; un mannequin tué dont le corps bascule et finit couché à plat ; en Vipère, le corps qui se dissout
  dans sa flaque en 15 secondes environ ; le saut dans une bouche d'aération et la sortie (vus à la 3e personne
  avec `Vue2DDansLesBouches = false`) ; la touche [A] affichée sur « Tuer » avec un clavier français.
  Version 1.4, en Entraînement : la caméra de la 3e personne dos à un mur (elle ne le traverse plus) et le zoom à la
  molette jusqu'à la 1re personne ; tout le magasin rendu en 3D et vérifié un par un (outil de catalogue du mode test,
  dans l'inventaire) : 583 chapeaux, 184 visières, 214 combinaisons et 51 animaux ; sur MIRA HQ, les portes de décontamination debout puis ouvertes, les distributeurs
  en meubles hauts, le plafond, une tâche en 2D sur fond 3D, la vue 3D d'un conduit et le clic sur ses flèches,
  T (chat) et Échap (paramètres) ; sur The Fungle, la falaise en hauteur vue d'en bas et d'en haut.
  Version 1.4.1, en Entraînement sur The Skeld et MIRA HQ : le sol sans les meubles (avant / après).
  Version 1.4.2, en Entraînement : toutes les salles de Polus (14) et de The Airship (21) photographiées une par une,
  vues de haut et image du sol avec et sans les meubles, puis les corrections vues de près (réserve et couloir de
  décontamination de Polus ; infirmerie, chambre forte, moteurs, cuisine et salle de réunion de The Airship) ;
  The Skeld et MIRA HQ revus après coup.
  Version 1.5, en Entraînement : sur The Skeld, le tas de la réserve (vu de face, des côtés, du nord et de l'ouest)
  et les deux moteurs ; sur MIRA HQ, la réserve, le réacteur, l'aire de lancement et les communications vus de près,
  puis le tour complet des 18 salles avant et après les corrections.
  Version 1.5.1, en Entraînement : sur MIRA HQ, le bureau (la borne et le bureau du coin) ; sur Polus, les deux tas de
  caisses vus de dessus et depuis la rampe, la rampe dégagée et le gros rocher vu à hauteur d'yeux ; sur The Airship,
  le tour des 21 salles, puis le tas d'or et la caisse de la soute vus de face, de biais et de dessus, et toute la
  soute (grande pile, valises, coffre) vue de dessus et de biais ; le palier gauche de la salle de la plateforme vu de
  dessus et de biais ; sur The Fungle, le tour des 15 salles, puis la réserve, les plaques, les rochers, les cristaux,
  les champignons et la plage vus de dessus et de biais.
- **Version 1.6.1, chargée en jeu** (décembre 2026, Among Us 2026.12.1, version Microsoft Store / Xbox) : sur The Skeld,
  la carte modélisée se construit et s'affiche (234 morceaux, 21 salles, 137 murs sur 155 retrouvés sur ceux du jeu,
  prête en 1,4 s), sans erreur dans le journal. Elle avait d'abord été vérifiée hors du jeu : la carte modélisée et une
  carte d'essai rendues avec le vrai code du mod (toutes les salles, passage d'un décor à l'autre, carte retournée), 280
  tests de calcul, 2,2 millions de positions de la caméra de la 3e personne ; chaque fonction que le mod appelle existe
  dans les versions officielles PC et Android du jeu, ou est recréée par BepInEx comme dans la 1.5.1. Restent à juger en
  jeu : le calage de la carte modélisée sur la vraie carte, les couleurs et la fluidité.
- **Pas encore essayé** : Polus et The Airship en vraie partie (seulement en Entraînement) et les versions Steam / Epic.
  Pour la version 1.4 : le fantôme qui suit un joueur (il faut une vraie partie), la montée d'une échelle de The Fungle. Pour la version 1.3 : les échelles et
  l'apparition (il n'y a pas d'échelle sur The Skeld), le saut d'un autre joueur dans une bouche (essayé seulement
  avec son propre personnage), les murs complétés des autres cartes.
- **Android (Starlight)** : le code est prévu pour (commandes tactiles, boutons à l'écran), mais il n'a jamais
  tourné sur un téléphone, et Starlight ne charge que les mods approuvés par son équipe.

Si une fonction du jeu manque ou qu'une erreur se répète, le mod coupe seulement la partie concernée, ou
repasse en 2D normale, au lieu de faire planter le jeu.

---

## Réglages

Après un premier lancement, le fichier **`BepInEx/config/fr.mods.amongus3d.cfg`** est créé.
Ouvre-le avec un éditeur de texte (jeu fermé). Les plus utiles :

| Réglage | Défaut | Effet |
|---|---|---|
| `SourisCommeMinecraft` | `true` | La souris dirige la caméra dès l'entrée en 3D. |
| `SensibiliteSouris` | `0.2` | Degrés par point de souris (Minecraft à 100 % = 0.15). F10 / F11 la changent en jeu. |
| `VitesseRotation` | `240` | Degrés par seconde au clavier, quand la souris est libre. |
| `ClicGaucheUtiliser` | `true` | Le clic gauche fait « Utiliser ». |
| `InclinaisonMax` | `60` | Angle maximal pour regarder vers le haut ou le bas. |
| `RotationParPas` | `0` | `90` = un quart de tour par appui (souris libre). |
| `ChampDeVision` / `HauteurDesYeux` | `70` / `0.55` | Caméra à la première personne. |
| `ZoomALaMolette` / `ZoomTroisiemePersonne` | `true` / `1` | La molette règle l'éloignement de la caméra de la 3e personne ; la dernière valeur choisie est retenue (de `0.4` à `2.6`). |
| `Personnages3D` / `TaillePersonnages3D` | `true` / `1` | Modèles 3D des joueurs ; `false` = images plates. |
| `Chapeaux3D` | `true` | Chapeaux en volume ; `false` = chapeaux plats tournés vers la caméra. |
| `Accessoires3D` | `true` | Visière, combinaison et animal en 3D ; `false` = visière et combinaison masquées sur les modèles 3D, animal en image plate. |
| `Inventaire3D` | `true` | Aperçu 3D du personnage dans l'inventaire (F5 le change aussi). |
| `Fantomes3D` | `true` | Fantômes en 3D ; `false` = images plates. |
| `TouchesSurLesBoutons` | `true` | Touches du clavier écrites sur les boutons du jeu. |
| `RegarderLAnimalCaresse` | `true` | En 1re personne, la caméra se tourne vers l'animal pendant la caresse. |
| `Fleches3D` | `true` | Flèches de sabotage orientées selon la caméra ; `false` = flèches de la vue de dessus. |
| `CarteModelisee` / `ChangerDeDecor` | `true` / `F4` | The Skeld entièrement modélisée en 3D ; `false` = décor fait avec les dessins du jeu. La touche change en jeu et le choix est retenu ici. |
| `RefletsAuSol` / `HaloDesLampes` | `Auto` / `true` | Carte modélisée : sols brillants qui reflètent la salle (`Never` = sans), halo autour des lampes. |
| `MursHabilles` | `true` | Panneaux, corniche et plinthe aux couleurs de la salle sur les murs que le jeu ne dessine pas ; `false` = murs lisses d'une seule couleur. |
| `LumiereDesSalles` | `true` | Lampes, lumière teintée par la salle et ombres douces ; `false` = éclairage uniforme. |
| `ContoursNoirs` | `true` | Traits noirs autour des meubles et le long des murs. |
| `MesurerLesDessins` | `true` | Mesure chaque dessin pour le poser à sa place et assortir les faces cachées ; `false` = formes et couleurs par défaut. |
| `MursDebout` | `true` | Dessin des murs redressé ; `false` = ancien rendu à plat. |
| `Decor3D` | `true` | Meubles modelés en 3D ; `false` = anciens blocs extrudés. |
| `MursComplets` | `true` | Murs restés bas complétés à pleine hauteur (cartes d'intérieur ; sur Polus, seulement les fenêtres), raccords entre murs, objets adossés aux murs en volume ; `false` = rendu de la version 1.2. |
| `Plafond` | `Auto` | Plafond sur les cartes d'intérieur ; `Never` = pas de plafond. |
| `VraieHauteurDesMeubles` | `true` | Meubles hauts à leur vraie hauteur ; `false` = meubles bas de la version 1.3. |
| `SolSansLesMeubles` | `true` | Le sol et les murs ne recopient pas à plat les meubles et les portes 3D (second rendu de la carte vue de dessus, ombre sous les meubles dessinés dans le sol) ; `false` = un seul rendu, si le jeu rame. |
| `DessinCaleSurLeMeuble` | `true` | Dessin du dessus des meubles bas calé sur la hauteur lue sur leur dessin ; `false` = calage de la version 1.4. |
| `CorrectionsDesCartes` | `true` | Corrections des formes 3D préparées dans Blender et fournies avec le mod (contours, hauteurs et points du dessin seulement, appliqués à la 3D construite à partir de ton jeu) : des objets qui devenaient des murs de 2 m ou des formes de biais deviennent des volumes dont les faces avant et le dessus montrent leurs vraies faces dessinées, côtés cachés de couleur unie, et le dessin resté au sol derrière eux est recouvert de sol propre. Sur The Skeld : le tas de la réserve (conteneurs, caisses, bidon) et les moteurs (console du carburant). Sur MIRA HQ : les étagères, cartons et caisses de la réserve, les cloisons du réacteur, les poteaux et l'engin de l'aire de lancement, les bureaux des communications, la borne et un bureau du bureau (office). Sur Polus : les tas de caisses et de bidons au pied de la rampe du vaisseau (et les bords de la rampe, qui faisaient un couloir de 2 m), le gros rocher (en tranches qui suivent sa silhouette) ; le sol de Polus, fait d'aplats, est recouvert d'une seule couleur prise dans le dessin. Sur The Airship : le tas d'or de la chambre forte (un monticule en trois étages qui refait son dessin vu de face) ; dans la soute, la caisse au filet du milieu, la grande pile de caisses sous son filet, les valises (un socle bas qui suit leur collision, peint de leur dessin vu de dessus) et le coffre jaune ; dans la salle de la plateforme mobile, des garde-corps bas peints au palier gauche, à la place de murs de 2 m. Sur The Fungle : l'étagère du milieu de la réserve et les objets posés dehors (plaques de métal, rochers, cristaux, champignons lumineux, branche échouée, objets de la plage), qui étaient des blocs verts de 2 m, deviennent des volumes bas peints de leur dessin. |
| `ModelesDeCartes` | `true` | Utilise un modèle de carte retravaillé dans Blender sur ce PC (`BepInEx/AmongUs3D-modeles/<carte>.au3m`), s'il existe, à la place de la construction automatique (voir `blender/LISEZMOI.md`). |
| `Relief` | `true` | Niveaux du terrain sur The Fungle ; `false` = carte plate. |
| `AntiCrenelage` | `4` | Lissage des bords de la 3D (0, 2, 4 ou 8) ; à baisser si le jeu rame. |
| `OmbresAuSol` | `true` | Ombre ronde sous les personnages. |
| `TachesSurFond3D` | `true` | Tâches en 2D sur fond 3D ; `false` = toute la vue repasse en 2D. |
| `OuvrirLeChat` / `OuvrirLesParametres` | `T` / `Escape` | Touches du chat et des paramètres en vue 3D (`None` = désactivé). |
| `Animations3D` | `true` | Chute des corps, dissolution par la Vipère, bouches d'aération, échelles et apparition en 3D ; `false` = cadavre debout, images plates pendant ces animations. |
| `MursExterieurs` | `Auto` | Murs aux limites de la carte (cartes d'intérieur seulement en `Auto`). |
| `HauteurDesMurs` / `HauteurDesObstacles` | `2` / `0.3` | Hauteur des murs et des meubles. |
| `DistanceDeVueDuSol` / `ResolutionDuSol` | `0` / `0` | Zone et finesse du décor. `0` = automatique : 18 et 4096 avec une vraie carte graphique, 14 et 2048 sinon (à baisser si le jeu rame). |
| `SimulerLaVision` / `LumiereDansLObscurite` | `true` / `0.16` | Vision du jeu et luminosité hors vision. |
| `Vue2DDansLesBouches` | `false` | `true` = retour en 2D dans les bouches d'aération (ancien comportement). |
| `MiniCarteAuDemarrage` / `TailleMiniCarte` | `true` / `0.28` | Mini-carte. |

## Dépannage

Le journal est **`BepInEx/LogOutput.log`**. **F9** y écrit un diagnostic complet (caméras, murs, personnages).

| Problème | Piste |
|---|---|
| La souris est trop lente ou trop rapide | **F10 / F11** en jeu, ou `SensibiliteSouris`. |
| Je n'arrive pas à cliquer sur un bouton | Maintiens **Alt gauche**, ou appuie sur **F8**. |
| Des murs bizarres sur une carte | `MursComplets = false` d'abord, puis `MursDebout = false` pour revenir au rendu simple, et envoie le journal. |
| Les personnages 3D ne te plaisent pas | `Personnages3D = false`. |
| Un chapeau 3D a une forme bizarre | `Chapeaux3D = false` remet les chapeaux plats. |
| Un meuble 3D a une forme bizarre | `Decor3D = false` remet les blocs simples. |
| La carte modélisée a un mur ou un meuble mal placé | **F4** revient au décor fait avec les dessins ; envoie le journal (ligne « Carte modélisée prête »). |
| Le jeu rame | `RefletsAuSol = Never` avec la carte modélisée ; sinon `AntiCrenelage = 0`, `ResolutionDuSol = 1024`, `DistanceDeVueDuSol = 10`, `MiniCarteAuDemarrage = false`, puis `SolSansLesMeubles = false`. |
| The Fungle a l'air bizarre | `Relief = false` remet la carte à plat. |
| « Trop d'erreurs : vue 3D désactivée » | Le mod s'est mis en sécurité : envoie `LogOutput.log`. |

## Limites connues

- La carte modélisée n'existe que pour The Skeld : MIRA HQ, Polus, The Airship et The Fungle gardent le décor fait avec leurs
  dessins. Ce n'est pas la copie exacte du jeu : ses meubles sont ceux du modèle de Pablopcb, et certains objets de tâche
  sont signalés par un repère lumineux.
- Le style reste celui d'un dessin animé, pas d'une photo : un mod ne peut utiliser que les effets graphiques présents dans
  Among Us, un jeu en 2D. La lumière est calculée à l'avance : un personnage qui passe sous une lampe ne projette pas
  d'ombre à sa forme, seulement une ombre ronde.
- Les décors d'Among Us sont des dessins 2D : de très près, le dessin redressé des murs est flou.
- La combinaison est peinte sur le corps 3D d'après son dessin de profil : ses petits détails sont simplifiés.
- Dans l'inventaire, l'animal reste en 2D à côté du personnage 3D.
- Un chapeau 3D est fabriqué à partir de son dessin vu de côté : de face, son épaisseur est devinée (arrondie).
  Un chapeau ou une visière animés restent figés sur une image.
- Pas de plafond en plein air (Polus, The Fungle) : au-dessus des murs, c'est la couleur de fond.
- The Fungle : la falaise est une pente raide sur laquelle son dessin est étiré, pas encore une paroi verticale.
- Les murs ne suivent pas les plateformes mobiles (The Airship). Dans la salle de la plateforme, la fosse n'est pas
  creusée, et le palier droit reste entre deux murs : celui du sud est une forme de vision du jeu, qui cache l'étage du
  bas depuis le palier.
- Dans la soute de The Airship, les valises adossées au mur sud ne montrent leur dessin que sur leur dessus : le jeu ne
  dessine que leurs faces tournées vers ce mur, et on les voit de dos. Les deux caisses posées devant les casiers du
  nord-est font partie du mur nord : des blocs de sa hauteur.

---

## Compiler soi-même

Prérequis : [SDK .NET 8 ou plus récent](https://dotnet.microsoft.com/download).

```bash
dotnet build AmongUs3D.csproj -c Release
```

Les corrections des cartes (`blender/cartes/*.json`) sont intégrées à la DLL ; pour en préparer de nouvelles avec
Blender, voir [`blender/LISEZMOI.md`](blender/LISEZMOI.md).

La compilation télécharge les bibliothèques officielles du jeu (flux `nuget.bepinex.dev`). La DLL est dans
`bin/Release/net6.0/AmongUs3D.dll`.

Avec le jeu installé (BepInEx lancé une fois), on peut compiler contre ses propres fichiers et installer le mod
d'un coup :

```bash
dotnet build AmongUs3D.csproj -c Release -p:GameDir="C:\XboxGames\Among Us\Content"
```

Tests de la partie mathématique (aucun jeu requis) :

```bash
dotnet run --project tests/AmongUs3D.Tests.csproj -c Release
```

Banc d'essai visuel (aucun jeu requis) : il construit une petite carte inventée avec le vrai code du mod, sur une imitation
des fonctions d'Unity, et enregistre des photos :

```bash
dotnet run --project tests/banc -c Release -- photos
```

La carte modélisée est déjà prête dans `cartes3d/skeld/integre`, que la compilation range dans la DLL. Pour la refaire
(changer une couleur, un meuble, une lampe), voir [`cartes3d/LISEZMOI.md`](cartes3d/LISEZMOI.md).

| Fichier | Rôle |
|---|---|
| `src/Plugin.cs` | Point d'entrée BepInEx |
| `src/View3D.cs` | Chef d'orchestre : quand activer la 3D, mise à jour à chaque image |
| `src/Rig.cs` | Caméras : 3D, sol (carte vue de dessus), interface, mini-carte |
| `src/WallSystem.cs` | Collisions de la carte → murs, faces redressées, meubles, portes, éclairage |
| `src/WallSystem.Decor.cs` | Habillage des murs salle par salle, encadrement des portes, plafond, lampes, ombres du sol |
| `src/WallSystem.Measure.cs`, `src/MapPhoto.cs` | Photo des dessins de la carte : mesure des meubles et couleurs (testé) |
| `src/WallSystem.Paint.cs`, `src/PaintedPrism.cs` | Meubles peints : chaque face reçoit la bonne partie du dessin (testé) |
| `src/WallSystem.Props.cs`, `src/CleanFloor.cs` | Meubles posés sur le sol, et carrelage remis à leur place dans le dessin (testé) |
| `src/WalkGrid.cs`, `src/RoomLight.cs` | Plan praticable et salles, lumière et ombres douces (testés) |
| `src/ModelMap.cs`, `src/ModelView.cs`, `src/ModelView.Props.cs` | Carte modélisée : lecture et calage sur les murs du jeu (testés), affichage, portes, conduits |
| `src/MapSchedule.cs` | Quand construire le décor (pendant le chargement ou l'intro) et quand l'afficher (testé) |
| `src/ChaseCamera.cs` | Place de la caméra de la 3e personne |
| `src/WallRules.cs` | Règles pures (testées) : côté praticable, murs à compléter, objets adossés |
| `src/Terrain.cs` | Relief (testé) : zones praticables, niveaux déduits des échelles |
| `src/ProxySystem.cs` | Joueurs, animaux, cadavres |
| `src/CrewShape.cs`, `src/CrewModel.cs` | Forme et modèle 3D des personnages (vivants, cadavres, fantômes) |
| `src/HatShape.cs`, `src/HatCapture.cs` | Chapeaux 3D : photo du dessin du chapeau, puis volume « gonflé » |
| `src/KeyHints.cs` | Touches du clavier écrites sur les boutons du jeu |
| `src/Controls.cs`, `src/MovementPatch.cs` | Caméra (souris, clavier, tactile) et déplacements relatifs à la caméra |
| `src/Game.cs`, `src/InputCompat.cs` | Accès protégé au jeu et aux entrées |
| `src/MathUtil.cs` | Mathématiques pures (testées) |
| `cartes3d/` | Carte modélisée : plan, meubles, matières et calcul de la lumière |
| `tests/`, `tests/banc/` | Tests de calcul, banc d'essai visuel |

---

## Mentions

Mod de fan, sous licence [MIT](LICENSE). This mod is not affiliated with Among Us or Innersloth LLC, and the
content contained therein is not endorsed or otherwise sponsored by Innersloth LLC. Portions of the materials
contained herein are property of Innersloth LLC. © Innersloth LLC.

**Carte modélisée** : This work is based on ["Among Us - Map "The Skeld""](https://sketchfab.com/3d-models/among-us-map-the-skeld-59a93886f9e74ff6836dff0c269da45f)
by [Pablopcb](https://sketchfab.com/pablopcb) licensed under [CC-BY-4.0](http://creativecommons.org/licenses/by/4.0/).
Modifications : ses meubles ont été replacés sur les collisions du jeu et repeints ; les murs, les sols, les plafonds, les
lampes, les matières et la lumière ont été refaits pour le mod. La carte modélisée (`cartes3d/skeld/integre`) reste sous
CC-BY 4.0. Le dessin de The Skeld appartient à Innersloth LLC.

Comme le demande la [politique des mods d'Innersloth](https://www.innersloth.com/among-us-mod-policy/), le mod affiche
le tampon des mods d'Among Us, en haut à droite du jeu.

À ne pas confondre avec *Among Us 3D*, le jeu officiel séparé d'Innersloth et Schell Games : ce mod transforme
le Among Us classique.
