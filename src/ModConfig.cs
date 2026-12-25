using BepInEx.Configuration;
using UnityEngine;

namespace AmongUs3D
{
    internal enum ControlScheme { Auto, Tank, Strafe }
    internal enum ToggleMode { Auto, Always, Never }
    internal enum ScreenCorner { Auto, BottomLeft, BottomRight, TopLeft, TopRight, TopCenter }

    /// <summary>
    /// Réglages (fichier BepInEx/config/fr.mods.amongus3d.cfg, modifiable avec un éditeur de texte).
    /// </summary>
    internal static class ModConfig
    {
        // Général
        public static ConfigEntry<bool> Enable3DAtStart;
        public static ConfigEntry<bool> Show2DInVent;
        public static ConfigEntry<ToggleMode> OnScreenButtons;
        public static ConfigEntry<float> ButtonScale;

        // Touches (PC)
        public static ConfigEntry<KeyCode> KeyToggle3D;
        public static ConfigEntry<KeyCode> KeyToggleCamera;
        public static ConfigEntry<KeyCode> KeyToggleMinimap;
        public static ConfigEntry<KeyCode> KeyMouseCapture;
        public static ConfigEntry<KeyCode> KeyDiagnostics;
        public static ConfigEntry<KeyCode> KeyTurnLeft;
        public static ConfigEntry<KeyCode> KeyTurnRight;
        public static ConfigEntry<KeyCode> KeyFreeCursor;
        public static ConfigEntry<KeyCode> KeySensitivityDown;
        public static ConfigEntry<KeyCode> KeySensitivityUp;
        public static ConfigEntry<KeyCode> KeyScreenshot;
        public static ConfigEntry<KeyCode> KeyMapStyle;

        // Contrôles
        public static ConfigEntry<ControlScheme> Scheme;
        public static ConfigEntry<float> TurnSpeed;
        public static ConfigEntry<float> TurnStepDegrees;
        public static ConfigEntry<float> MouseSensitivity;
        public static ConfigEntry<float> TouchLookSpeed;
        public static ConfigEntry<bool> InvertLookY;
        public static ConfigEntry<float> MaxPitch;
        public static ConfigEntry<bool> KeyHintsOnButtons;
        public static ConfigEntry<bool> LookAtPetWhenPetting;
        public static ConfigEntry<bool> Hats3D;
        public static ConfigEntry<bool> Accessories3D;
        public static ConfigEntry<bool> Inventory3D;
        public static ConfigEntry<bool> Ghosts3D;
        public static ConfigEntry<bool> MouseLookAtStart;
        public static ConfigEntry<bool> ClickToUse;
        public static ConfigEntry<float> MouseAxisScale;
        public static ConfigEntry<int> ConfigVersion;
        public static ConfigEntry<bool> WallTrim;

        // Caméra
        public static ConfigEntry<bool> StartInThirdPerson;
        public static ConfigEntry<float> FieldOfView;
        public static ConfigEntry<float> EyeHeight;
        public static ConfigEntry<float> ThirdPersonDistance;
        public static ConfigEntry<float> ThirdPersonHeight;
        public static ConfigEntry<float> ThirdPersonZoom;
        public static ConfigEntry<bool> WheelZoom;

        // Monde 3D
        public static ConfigEntry<float> WallHeight;
        public static ConfigEntry<float> ObstacleHeight;
        public static ConfigEntry<bool> RaiseWallArt;
        public static ConfigEntry<bool> Decor3D;
        public static ConfigEntry<bool> CompleteWalls;
        public static ConfigEntry<bool> TasksOver3D;
        public static ConfigEntry<ToggleMode> Ceiling;
        public static ConfigEntry<int> AntiAliasing;
        public static ConfigEntry<bool> ContactShadows;
        public static ConfigEntry<bool> TrueHeights;
        public static ConfigEntry<bool> MeasureArt;
        public static ConfigEntry<bool> BlackOutlines;
        public static ConfigEntry<bool> DressedWalls;
        public static ConfigEntry<bool> RoomLights;
        public static ConfigEntry<bool> ModeledMap;
        public static ConfigEntry<ToggleMode> FloorReflections;
        public static ConfigEntry<bool> LampGlow;
        public static ConfigEntry<bool> ArtFromSprite;
        public static ConfigEntry<bool> Relief;
        public static ConfigEntry<bool> TestTools;
        public static ConfigEntry<KeyCode> KeyChat;
        public static ConfigEntry<KeyCode> KeySettings;
        public static ConfigEntry<bool> Animations3D;
        public static ConfigEntry<ToggleMode> OuterWalls;
        public static ConfigEntry<bool> Characters3D;
        public static ConfigEntry<bool> SabotageArrows3D;
        public static ConfigEntry<float> CharacterScale;
        public static ConfigEntry<bool> DumpGeometry;
        public static ConfigEntry<float> FloorViewDistance;
        public static ConfigEntry<int> FloorTextureSize;
        public static ConfigEntry<bool> GroundWithoutProps;
        public static ConfigEntry<bool> MapModels, MapCorrections;
        public static ConfigEntry<string> WallLayers;
        public static ConfigEntry<string> ObstacleLayers;
        public static ConfigEntry<string> FloorHiddenLayers;
        public static ConfigEntry<string> ExtraUiLayers;
        public static ConfigEntry<int> Layer3D;
        public static ConfigEntry<int> LayerMinimap;
        public static ConfigEntry<string> BackgroundColor;
        public static ConfigEntry<string> WallColorSkeld;
        public static ConfigEntry<string> WallColorMira;
        public static ConfigEntry<string> WallColorPolus;
        public static ConfigEntry<string> WallColorAirship;
        public static ConfigEntry<string> WallColorFungle;
        public static ConfigEntry<string> WallColorLobby;
        public static ConfigEntry<string> DoorColor;
        public static ConfigEntry<string> ObstacleColor;

        // Vision
        public static ConfigEntry<bool> SimulateVision;
        public static ConfigEntry<float> AmbientInDarkness;

        // Mini-carte
        public static ConfigEntry<bool> MinimapAtStart;
        public static ConfigEntry<float> MinimapSize;
        public static ConfigEntry<ScreenCorner> MinimapPosition;

        public static void Bind(ConfigFile cfg)
        {
            const string G = "1. General", K = "2. Touches (PC)", C = "3. Controles", CAM = "4. Camera",
                         W = "5. Monde 3D", V = "6. Vision", MM = "7. Mini-carte";

            Enable3DAtStart = cfg.Bind(G, "Activer3DAuDemarrage", true, "Active la vue 3D dès que l'on entre dans le lobby ou une partie.");
            Show2DInVent = cfg.Bind(G, "Vue2DDansLesBouches", false, "false = dans une bouche d'aération la vue reste en 3D, caméra au-dessus du conduit comme à la 3e personne : on clique les flèches dessinées sur le sol, clic droit maintenu = tourner. true = repasse en 2D (ancien comportement).");
            TasksOver3D = cfg.Bind(G, "TachesSurFond3D", true, "Pendant une tâche ou un mini-jeu (caméras, ordinateur...), la fenêtre de la tâche reste en 2D mais l'arrière-plan reste la vue 3D. false = toute la vue repasse en 2D (ancien comportement).");
            OnScreenButtons = cfg.Bind(G, "BoutonsAEcran", ToggleMode.Auto, "Boutons tactiles [3D] [1P/3P] [MAP] (et [DECO] sur The Skeld) en haut de l'écran. Auto = seulement sur mobile.");
            ButtonScale = cfg.Bind(G, "TailleBoutons", 1f, "Taille des boutons à l'écran (1 = normal).");

            KeyToggle3D = cfg.Bind(K, "Basculer3D", KeyCode.F5, "Active / désactive la vue 3D.");
            KeyToggleCamera = cfg.Bind(K, "BasculerCamera", KeyCode.F6, "Première personne / troisième personne.");
            KeyToggleMinimap = cfg.Bind(K, "BasculerMiniCarte", KeyCode.F7, "Affiche / masque la mini-carte 2D.");
            KeyMouseCapture = cfg.Bind(K, "CaptureSouris", KeyCode.F8, "Active / désactive la caméra à la souris (curseur caché, comme dans Minecraft).");
            KeyFreeCursor = cfg.Bind(K, "LibererLaSouris", KeyCode.LeftAlt, "Tant que cette touche est maintenue, le curseur est libéré pour cliquer sur l'interface (boutons, carte...).");
            KeySensitivityDown = cfg.Bind(K, "SensibiliteMoins", KeyCode.F10, "Diminue la sensibilité de la caméra (souris et clavier).");
            KeySensitivityUp = cfg.Bind(K, "SensibilitePlus", KeyCode.F11, "Augmente la sensibilité de la caméra (souris et clavier).");
            KeyScreenshot = cfg.Bind(K, "CaptureEcran", KeyCode.F12, "Enregistre une capture d'écran du jeu (le chemin du fichier est écrit dans le journal).");
            KeyDiagnostics = cfg.Bind(K, "Diagnostic", KeyCode.F9, "Écrit des informations techniques dans le journal BepInEx (pour signaler un problème).");
            KeyMapStyle = cfg.Bind(K, "ChangerDeDecor", KeyCode.F4, "Sur The Skeld, passe de la carte modélisée (entièrement en 3D) au décor fait avec les dessins du jeu, et inversement, même en pleine partie.");
            KeyChat = cfg.Bind(K, "OuvrirLeChat", KeyCode.T, "En vue 3D, ouvre le chat quand il est disponible (lobby, réunions, fantômes). None = désactivé.");
            KeySettings = cfg.Bind(K, "OuvrirLesParametres", KeyCode.Escape, "En vue 3D, ouvre les paramètres du jeu quand aucune fenêtre n'est ouverte. None = désactivé.");
            KeyTurnLeft = cfg.Bind(K, "TournerGauche", KeyCode.None, "Touche supplémentaire pour tourner à gauche (optionnel).");
            KeyTurnRight = cfg.Bind(K, "TournerDroite", KeyCode.None, "Touche supplémentaire pour tourner à droite (optionnel).");

            KeyHintsOnButtons = cfg.Bind(G, "TouchesSurLesBoutons", true, "Écrit en petit, en bas des boutons du jeu (Tuer, Sabotage, Signaler, Utiliser...), la touche du clavier qui fait la même chose (selon tes réglages de touches d'Among Us).");
            LookAtPetWhenPetting = cfg.Bind(C, "RegarderLAnimalCaresse", true, "En 1re personne, la caméra se tourne vers l'animal pendant qu'on le caresse, pour voir l'animation.");
            MouseLookAtStart = cfg.Bind(C, "SourisCommeMinecraft", true,
                "PC : dès l'entrée en 3D, la souris dirige la caméra (curseur caché) et les touches de déplacement deviennent avancer / reculer / pas de côté, comme dans Minecraft. " +
                "Le curseur revient tout seul dans les menus, réunions, tâches, bouches d'aération et quand la carte est ouverte.");
            ClickToUse = cfg.Bind(C, "ClicGaucheUtiliser", true, "Quand la souris dirige la caméra, le clic gauche fait la même chose que le bouton Utiliser du jeu (tâches, bouches d'aération). Il ne caresse jamais l'animal.");
            Scheme = cfg.Bind(C, "SchemaDeControle", ControlScheme.Auto,
                "Tank : haut/bas = avancer/reculer, gauche/droite = tourner la caméra. " +
                "Strafe : déplacements relatifs à la caméra (gauche/droite = pas de côté), on tourne avec la souris ou en glissant le doigt. " +
                "Auto = Strafe quand la souris dirige la caméra et sur mobile, Tank sinon.");
            TurnSpeed = cfg.Bind(C, "VitesseRotation", 240f, "Vitesse de rotation au clavier / joystick (degrés par seconde).");
            TurnStepDegrees = cfg.Bind(C, "RotationParPas", 0f, "0 = rotation continue. Par ex. 90 = chaque appui sur gauche/droite tourne d'un quart de tour.");
            MouseSensitivity = cfg.Bind(C, "SensibiliteSouris", 0.2f, "Degrés de rotation par point de déplacement de la souris (Minecraft à 100 % = 0.15). F10 / F11 la règlent en jeu.");
            TouchLookSpeed = cfg.Bind(C, "SensibiliteTactile", 260f, "Degrés de rotation pour un glissement sur toute la hauteur de l'écran.");
            InvertLookY = cfg.Bind(C, "InverserAxeVertical", false, "Inverse le regard haut/bas.");
            MaxPitch = cfg.Bind(C, "InclinaisonMax", 60f, "Angle maximal pour regarder vers le haut ou le bas (0 = désactivé).");
            MouseAxisScale = cfg.Bind(C, "EchelleAxeSouris", 20f, "Technique : nombre de points de souris pour une unité de l'axe 'Mouse X' du jeu (20 dans Among Us, mesuré en jeu). À ne changer que si la souris est beaucoup trop lente ou trop rapide après une mise à jour du jeu.");

            StartInThirdPerson = cfg.Bind(CAM, "TroisiemePersonneAuDemarrage", false, "Commencer en vue à la troisième personne.");
            FieldOfView = cfg.Bind(CAM, "ChampDeVision", 70f, "Champ de vision vertical (degrés).");
            EyeHeight = cfg.Bind(CAM, "HauteurDesYeux", 0.55f, "Hauteur de la caméra en première personne (un personnage mesure environ 0.8).");
            ThirdPersonDistance = cfg.Bind(CAM, "DistanceTroisiemePersonne", 2.2f, "Distance derrière le personnage en troisième personne.");
            ThirdPersonHeight = cfg.Bind(CAM, "HauteurTroisiemePersonne", 1.2f, "Hauteur de la caméra en troisième personne.");
            ThirdPersonZoom = cfg.Bind(CAM, "ZoomTroisiemePersonne", 1f, "Éloignement de la caméra de la 3e personne (1 = normal). La molette de la souris le change en jeu et il est retenu ici.");
            WheelZoom = cfg.Bind(CAM, "ZoomALaMolette", true, "La molette rapproche ou éloigne la caméra de la 3e personne. Tout près, on passe en 1re personne ; depuis la 1re personne, reculer la molette repasse derrière le personnage.");

            WallHeight = cfg.Bind(W, "HauteurDesMurs", 2.0f, "Hauteur des murs extrudés.");
            ObstacleHeight = cfg.Bind(W, "HauteurDesObstacles", 0.3f, "Hauteur des obstacles bas (tables, caisses...). 0 = ne pas les afficher.");
            WallTrim = cfg.Bind(W, "MursAvecPlinthes", true, "Dessine une plinthe sombre en bas des murs unis et un bandeau en haut, pour qu'ils ressemblent à de vraies cloisons.");
            RaiseWallArt = cfg.Bind(W, "MursDebout", true, "Redresse à la verticale le dessin des murs (fenêtres, consoles de tâches...) à l'endroit où le personnage bute réellement. false = ancien rendu (dessin des murs à plat au sol + muret bas).");
            Decor3D = cfg.Bind(W, "Decor3D", true, "Les meubles sont de vrais objets modelés en 3D : tables rondes à pied central entourées de bancs, bouton d'urgence en dôme, consoles inclinées, caisses à cadre, lits, chaises, et des formes aux arêtes arrondies pour le reste (dessus et faces avant peints avec le dessin du jeu). false = ancien rendu : blocs extrudés sur les collisions.");
            CompleteWalls = cfg.Bind(W, "MursComplets", true, "Complète les murs restés bas : trous dans un mur droit, côtés de salle dont le mur est en retrait. Les objets bas adossés à un mur (réacteur, pupitre...) deviennent des volumes. false = rendu de la version 1.2.");
            Animations3D = cfg.Bind(W, "Animations3D", true, "Les animations des personnages sont jouées en 3D : le corps d'un joueur tué tombe à plat sur le sol (et se dissout s'il a été tué par la Vipère), les joueurs sautent dans les bouches d'aération et en ressortent, grimpent aux échelles et apparaissent en 3D. false = cadavre debout et images plates pendant ces animations.");
            Ceiling = cfg.Bind(W, "Plafond", ToggleMode.Auto, "Plafond à dalles et luminaires au-dessus des murs. Auto = sur les cartes d'intérieur (pas Polus ni The Fungle). Il s'efface quand la caméra de la 3e personne monte au-dessus des murs.");
            AntiAliasing = cfg.Bind(W, "AntiCrenelage", 4, "Lissage des bords de la vue 3D : 0 (aucun), 2, 4 ou 8. À baisser si le jeu rame.");
            Relief = cfg.Bind(W, "Relief", true, "The Fungle : le terrain a de vrais niveaux. Les hauteurs que l'on atteint par les échelles sont au-dessus de la jungle, la falaise monte, et la caméra s'élève quand on grimpe. false = carte plate.");
            ArtFromSprite = cfg.Bind(W, "DessinCaleSurLeMeuble", true, "Le dessin plaqué sur le dessus et l'avant des meubles bas est calé sur la hauteur que montre leur dessin dans le jeu (false : calé sur la hauteur des anciens blocs, ce qui le décale : bout de sol au fond du plateau, bout de plateau sur l'avant).");
            TrueHeights = cfg.Bind(W, "VraieHauteurDesMeubles", true, "Les meubles prennent la hauteur que montre leur dessin dans le jeu (distributeurs, armoires, machines, plantes) au lieu d'être tous bas ; leur dessin se plaque alors sans déformation. false = meubles bas de la version 1.3.");
            MeasureArt = cfg.Bind(W, "MesurerLesDessins", true, "À la construction de la carte, le mod photographie les dessins du jeu pour mesurer les meubles (vraie largeur, vraie hauteur) et relever leurs couleurs et celles des murs : chaque dessin tombe à sa place et les côtés que le jeu ne montre jamais sont assortis. Rien n'est enregistré. false = formes et couleurs par défaut.");
            BlackOutlines = cfg.Bind(W, "ContoursNoirs", true, "Traits noirs épais autour des meubles, des machines et le long des murs, comme dans un dessin animé.");
            DressedWalls = cfg.Bind(W, "MursHabilles", true, "Les murs sont habillés comme de vraies cloisons : le dessin de la façade se prolonge jusqu'au plafond et sur les côtés de la pièce avec les mêmes couleurs, avec des panneaux, une corniche et une plinthe en relief. false = murs lisses d'une seule couleur.");
            RoomLights = cfg.Bind(W, "LumiereDesSalles", true, "Lumière de chaque salle : halos sous les lampes du plafond, teintés par la couleur de la pièce, et ombres douces au pied des murs et des meubles. false = éclairage uniforme.");
            ModeledMap = cfg.Bind(W, "CarteModelisee", !Platform.IsMobile, "The Skeld : montre la carte entièrement modélisée en 3D (lumières, ombres et reflets calculés ; meubles d'après le modèle de Pablopcb, CC-BY 4.0) à la place du décor fait avec les dessins du jeu. La touche ChangerDeDecor (F4) passe de l'un à l'autre et le choix est retenu ici.");
            FloorReflections = cfg.Bind(W, "RefletsAuSol", ToggleMode.Auto, "Carte modélisée : les sols brillants reflètent la salle. Auto = sur PC seulement. Never = désactivé (à essayer si le jeu rame).");
            LampGlow = cfg.Bind(W, "HaloDesLampes", true, "Carte modélisée : léger halo lumineux autour des lampes allumées.");
            ContactShadows = cfg.Bind(W, "OmbresAuSol", true, "Petite ombre ronde sous les personnages 3D, pour qu'ils aient l'air posés sur le sol.");
            OuterWalls = cfg.Bind(W, "MursExterieurs", ToggleMode.Auto, "Transforme aussi en murs les limites de la carte derrière lesquelles il n'y a rien. Auto = seulement sur les cartes d'intérieur (pas Polus ni The Fungle).");
            SabotageArrows3D = cfg.Bind(W, "Fleches3D", true, "Les flèches du jeu (sabotages...) suivent la caméra 3D : posées au-dessus de l'endroit visé quand il est devant soi, sinon en boussole autour du centre de l'écran (en haut = devant, en bas = derrière). false = flèches de la vue de dessus.");
            Hats3D = cfg.Bind(W, "Chapeaux3D", true, "Les chapeaux deviennent des objets en volume posés sur la tête des personnages 3D (fabriqués à partir de leur dessin). false = images plates tournées vers la caméra.");
            Accessories3D = cfg.Bind(W, "Accessoires3D", true, "La visière, la combinaison et l'animal deviennent aussi des objets 3D, comme les chapeaux : la visière et l'animal sont fabriqués à partir de leur dessin, la combinaison est peinte sur le corps 3D. false = visière et combinaison masquées sur les modèles 3D, animal en image plate.");
            Inventory3D = cfg.Bind(G, "Inventaire3D", true, "Dans l'inventaire (menu de personnalisation), l'aperçu du personnage est en 3D et tourne doucement. F5 (touche Basculer3D) passe de la 3D à la 2D pendant que le menu est ouvert.");
            Ghosts3D = cfg.Bind(W, "Fantomes3D", true, "Les fantômes (visibles quand on est mort soi-même) sont des modèles 3D transparents qui flottent. false = images plates.");
            Characters3D = cfg.Bind(W, "Personnages3D", true, "Les joueurs et les cadavres sont de vrais modèles 3D (corps, visière, sac à dos, jambes animées). false = panneaux plats tournés vers la caméra.");
            CharacterScale = cfg.Bind(W, "TaillePersonnages3D", 1f, "Taille des personnages 3D (1 = taille du jeu).");
            DumpGeometry = cfg.Bind(W, "ExporterLaGeometrie", false, "Diagnostic : écrit dans le journal toutes les collisions de la carte (lignes GEO|...) à chaque construction des murs.");
            FloorViewDistance = cfg.Bind(W, "DistanceDeVueDuSol", 0f, "Jusqu'où l'on voit le sol et les murs autour du joueur (6 à 40). 0 = automatique : 18 avec une texture du sol de 4096, sinon 14.");
            FloorTextureSize = cfg.Bind(W, "ResolutionDuSol", 0, "Résolution de la texture du sol, qui peint aussi les façades et les meubles : plus elle est grande, plus les dessins sont nets. 0 = automatique : 4096 avec une vraie carte graphique (4 Go ou plus), 2048 sur les autres PC, 1024 sur mobile.");
            MapCorrections = cfg.Bind(W, "CorrectionsDesCartes", true, "Applique les corrections de formes 3D préparées dans Blender pour chaque carte (fournies avec le mod : tas de caisses, moteurs de The Skeld...). false = construction automatique seule.");
            MapModels = cfg.Bind(W, "ModelesDeCartes", true, "Utilise le modèle 3D d'une carte retravaillé dans Blender (BepInEx/AmongUs3D-modeles/<carte>.au3m, voir le dossier blender du mod) quand il existe : il remplace les murs et les meubles construits automatiquement (les portes, le sol et le plafond restent ceux du mod). false = toujours la construction automatique.");
            GroundWithoutProps = cfg.Bind(W, "SolSansLesMeubles", true, "Le sol 3D ne montre pas à plat le dessin des meubles et des portes déjà dressés en 3D (sinon on voit la table dessinée sous la table). Demande un second rendu de la carte vue de dessus ; false = un seul rendu, comme avant.");
            WallLayers = cfg.Bind(W, "CalquesMurs", "auto", "Calques dont les collisions deviennent des murs pleine hauteur. auto = ce qui bloque la vision dans le jeu (Constants.ShadowMask), sinon des noms séparés par des virgules (ex. Shadow).");
            ObstacleLayers = cfg.Bind(W, "CalquesObstacles", "auto", "Calques des collisions physiques (murs où l'on bute, murets, meubles). auto = tout ce qui bloque les déplacements (Constants.ShipAndAllObjectsMask), sinon des noms (ex. Ship,ShortObjects).");
            FloorHiddenLayers = cfg.Bind(W, "CalquesCachesDuSol", "UI,Shadow,DrawShadows", "Calques à ne pas dessiner dans la texture du sol.");
            ExtraUiLayers = cfg.Bind(W, "CalquesInterfaceSupplementaires", "", "Calques supplémentaires à dessiner par-dessus la vue 3D (interface).");
            Layer3D = cfg.Bind(W, "NumeroCalque3D", -1, "Calque Unity libre utilisé pour la scène 3D (-1 = automatique).");
            LayerMinimap = cfg.Bind(W, "NumeroCalqueMiniCarte", -1, "Calque Unity libre utilisé pour la mini-carte (-1 = automatique).");
            BackgroundColor = cfg.Bind(W, "CouleurDuFond", "#05070C", "Couleur du ciel / de l'obscurité.");
            WallColorSkeld = cfg.Bind(W, "CouleurMursSkeld", "#6E7E94", "Couleur des murs sur The Skeld / Dleks.");
            WallColorMira = cfg.Bind(W, "CouleurMursMira", "#9CA8B6", "Couleur des murs sur MIRA HQ.");
            WallColorPolus = cfg.Bind(W, "CouleurMursPolus", "#8C7C6C", "Couleur des murs sur Polus.");
            WallColorAirship = cfg.Bind(W, "CouleurMursAirship", "#857362", "Couleur des murs sur The Airship.");
            WallColorFungle = cfg.Bind(W, "CouleurMursFungle", "#62785A", "Couleur des murs sur The Fungle.");
            WallColorLobby = cfg.Bind(W, "CouleurMursLobby", "#727E8E", "Couleur des murs dans le lobby.");
            DoorColor = cfg.Bind(W, "CouleurPortes", "#B4B4BE", "Couleur des portes fermées.");
            ObstacleColor = cfg.Bind(W, "CouleurObstacles", "#4C5260", "Couleur des obstacles bas.");

            SimulateVision = cfg.Bind(V, "SimulerLaVision", true, "Reproduit le rayon de vision du jeu (obscurité, sabotage des lumières, joueurs invisibles hors de vue).");
            AmbientInDarkness = cfg.Bind(V, "LumiereDansLObscurite", 0.16f, "Luminosité du décor hors du rayon de vision (0 = noir complet).");

            MinimapAtStart = cfg.Bind(MM, "MiniCarteAuDemarrage", true, "Affiche une petite vue 2D (exactement la vue normale du jeu) avec une flèche indiquant où l'on regarde.");
            MinimapSize = cfg.Bind(MM, "TailleMiniCarte", 0.28f, "Hauteur de la mini-carte en fraction de la hauteur de l'écran.");
            MinimapPosition = cfg.Bind(MM, "PositionMiniCarte", ScreenCorner.Auto, "Auto = en bas à gauche sur PC, en haut au centre sur mobile.");

            TestTools = cfg.Bind(G, "OutilsDeTest", false, "Réservé à la mise au point du mod, et seulement en Entraînement (jamais en partie) : Ctrl + la touche de diagnostic exécute la ligne écrite dans BepInEx/AmongUs3D-test.txt : « tp x y » place le personnage, « salles » liste les salles de la carte, « dessins x y » et « maillages x y r » décrivent ce qui se trouve autour d'un point, « sol png » enregistre la carte vue de dessus, « catalogue chapeaux 0 100 » (inventaire ouvert) enregistre des images 3D des objets du jeu. Les captures d'écran vont alors dans BepInEx/AmongUs3D-essais.");
            ConfigVersion = cfg.Bind(G, "VersionDesReglages", 0, "Ne pas modifier : sert à adopter les nouvelles valeurs par défaut quand le mod est mis à jour.");
            Migrate();
        }

        private const int CurrentConfigVersion = 4;

        /// <summary>
        /// Un fichier de réglages existant garde ses anciennes valeurs : quand une valeur par défaut change dans une
        /// nouvelle version du mod, on l'adopte à condition que le joueur n'y ait pas touché.
        /// </summary>
        private static void Migrate()
        {
            int from = ConfigVersion.Value;
            if (from >= CurrentConfigVersion) return;
            if (from < 2)
            {
                // 1.1 : caméra plus vive, regard vertical plus ample.
                Adopt(TurnSpeed, 150f, 240f);
                Adopt(MouseSensitivity, 0.15f, 0.25f);
                Adopt(TouchLookSpeed, 180f, 260f);
                Adopt(MaxPitch, 35f, 60f);
                if (DumpGeometry.Value) DumpGeometry.Value = false; // n'a servi qu'à mettre au point la 1.1
            }
            if (from < 3)
            {
                // 1.4 : dans une bouche d'aération, la vue reste en 3D au-dessus du conduit.
                if (Show2DInVent.Value) Show2DInVent.Value = false;
            }
            if (from < 4) Adopt(FloorViewDistance, 14f, 0f); // 1.6 : la distance de vue suit la résolution du sol
            ConfigVersion.Value = CurrentConfigVersion;
        }

        private static void Adopt(ConfigEntry<float> entry, float oldDefault, float newDefault)
        {
            if (System.MathF.Abs(entry.Value - oldDefault) < 1e-4f) entry.Value = newDefault;
        }

        /// <summary>Lit une couleur "#RRGGBB" (ou "#RRGGBBAA").</summary>
        public static bool TryParseHex(string s, out float r, out float g, out float b)
        {
            r = g = b = 1f;
            if (string.IsNullOrWhiteSpace(s)) return false;
            s = s.Trim().TrimStart('#');
            if (s.Length != 6 && s.Length != 8) return false;
            try
            {
                r = System.Convert.ToInt32(s.Substring(0, 2), 16) / 255f;
                g = System.Convert.ToInt32(s.Substring(2, 2), 16) / 255f;
                b = System.Convert.ToInt32(s.Substring(4, 2), 16) / 255f;
                return true;
            }
            catch { return false; }
        }
    }
}
