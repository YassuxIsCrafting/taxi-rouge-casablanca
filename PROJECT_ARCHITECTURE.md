# Architecture technique — Taxi Rouge : Casablanca (nom de code GTA Casablanca)

## Principes

1. **Un système = une assembly** (`.asmdef`) : compilation incrémentale rapide, dépendances explicites, aucun cycle.
2. **Communication découplée** : `ServiceLocator` (services persistants via interfaces) et `EventBus` (événements typés).
3. **Le monde est streamé** : jamais toute la ville dans une scène. Une scène persistante + des scènes secteur de 2 km.
4. **Configuration scriptée et rejouable** : `GTA ▸ Setup ▸ Run Full Setup` (idempotent) plutôt que des réglages manuels.
5. **Aucune dépendance à une plateforme** dans le code gameplay : stockage de sauvegarde, entrées, qualité abstraits.

## Assemblies

| Assembly | Dossier | Dépend de | Contenu actuel |
|---|---|---|---|
| `GTA.Core` | Scripts/Core | — | `GameBootstrap`, `ServiceLocator`, `EventBus`, `SceneLoader`, `ComponentPool<T>`, `SceneNames`, `GameLayers/GameTags` |
| `GTA.World` | Scripts/World | Core, Addressables | `GeoReference` (WGS84 ⇄ local), `WorldSectorGrid`, `WorldStreamer`, `StreamingTarget`, `SectorRoot` |
| `GTA.City` | Scripts/City | Core, World | `CityLayoutGenerator` (plan), `CitySectorBuilder` (géométrie), `CitySector`, `CitySkyline`, `CityConfig`, `MeshSink` |
| `GTA.SaveSystem` | Scripts/SaveSystem | Core | `ISaveable`, `SaveManager` (slots JSON, écriture atomique, versionnée), `ISaveStorage` |
| `GTA.Economy` | Scripts/Economy | Core | `Wallet` (dirhams, MAD) |
| `GTA.Interaction` | Scripts/Interaction | Core | `IInteractable` |
| `GTA.Player` | Scripts/Player | Core, Interaction, Input System, Cinemachine | `PlayerCharacterController`, `FootIK`, `ThirdPersonCameraInput`, `DevCameraToggle`, `DevFlyCamera`, `IPlayerCharacter` |
| `GTA.Vehicles` | Scripts/Vehicles | Core, Interaction | `IVehicle`, `VehicleCategory` |
| `GTA.NPC` | Scripts/NPC | Core, AI Navigation | `INpcAgent` |
| `GTA.Traffic` | Scripts/Traffic | Core, Vehicles | `ITrafficLane` |
| `GTA.Police` | Scripts/Police | Core, City, Traffic, Vehicles, Player, Economy | `WantedLevel` (règles pures), `PoliceManager` (délits, renforts, vue, fouille, arrestation), `PoliceCar` (conduite : `RouteMap` puis poursuite à vue). Les délits arrivent par `CrimeCommitted` sur l'EventBus |
| `GTA.Missions` | Scripts/Missions | Core | `IMission`, `MissionState` |
| `GTA.UI` | Scripts/UI | Core, SaveSystem, Input System | `MainMenuController` |
| `GTA.Editor` | Scripts/Editor | (Éditeur uniquement) | `ProjectSetup`, `MapSectorImporter`, `CasablancaMapEditorLoader`, `CharacterImportPostprocessor`, `PlayerSetup` |
| `GTA.Tests.EditMode` | Tests/EditMode | Core, World, City, Traffic, SaveSystem, Economy | 27 tests NUnit |
| `GTA.Tests.PlayMode` | Tests/PlayMode | Core, Player, World, Vehicles, City, Cinemachine | 21 tests (7 joueur, 5 véhicule, 2 trafic, 2 piétons, 2 taxi, 3 démo) (avatar, doigts, marche/course, saut, caméra, recentrage, IK pieds) |

Les systèmes futurs n'ont volontairement **que des contrats** (interfaces/modèles) : leur implémentation suivra la
validation de l'architecture (règle « pas de développement prématuré »).

## Démarrage et services

```
Bootstrap.unity (index 0)
  └ GameBootstrap ──► [RuntimeInitializeOnLoad BeforeSceneLoad] EnsureServices()
        crée "[GTA Services]" (DontDestroyOnLoad) : SceneLoader + installeurs des autres assemblies
        (ex. SaveManager s'enregistre via ServiceInstallers.Add en AfterAssembliesLoaded)
  └ charge MainMenu ──► Jouer ──► Casablanca_Map
```

Comme `EnsureServices()` tourne avant **n'importe quelle** première scène, chaque scène se lance seule en Play Mode
(Casablanca_Map, Player_Test, Vehicle_Test) avec les mêmes services.

## Monde ouvert et streaming

### Référentiel géographique
- Projection de la carte : `+proj=tmerc +lat_0=33.5624 +lon_0=-7.59114 +k=1 +ellps=WGS84` (mètres).
- Convention Unity du projet : **X = est, Y = altitude (m, absolue), Z = nord**. Origine (0,0) = 33.5624 N, 7.59114 W.
- `GeoReference.GeoToLocal(lat, lon)` / `LocalToGeo` (Transverse Mercator, série de Snyder, précision millimétrique sur 16 km).
- Les GLB sont en glTF (droitier, z = −nord). glTFast convertit en gaucher en inversant X : les tuiles arrivent tournées
  de 180°. L'importeur **mesure** le centre du terrain de chaque tuile, le compare au manifeste et applique la rotation
  (vérifié sur les 6 tuiles : océan au nord, Hassan II au nord-ouest).
- Distances max ±8 km de l'origine : précision float suffisante (~1 mm). Un *floating origin* sera nécessaire si la carte
  dépasse ~20 km.

### Secteurs
- `Casablanca_World.asset` (`WorldSectorGrid`) : 8 × 8 secteurs de 2 000 m, bornes, statistiques OSM, état d'import,
  adresse Addressables. Généré depuis `Gen-map_export/scene_manifest.json`.
- Un secteur importé = une scène `Scenes/Sectors/Sector_Xc_Yr.unity` : `SectorRoot` → instance du modèle GLB,
  MeshColliders (terrain, routes, bâtiments), layers, flags `Occluder/Occludee Static`, ombres désactivées sur sol/routes.
- Groupe Addressables `World_Sectors` : **un bundle par secteur** (LZ4), label `sector`, construit avec le player.

### WorldStreamer (scène Casablanca_Map)
- Toutes les 0,5 s : charge le secteur importé le plus proche sous `loadRadius` (1 500 m), sinon décharge le plus
  lointain au-delà de `unloadRadius` (2 500 m). Hystérésis = pas d'aller-retour aux frontières. Un seul chargement à la fois.
- Cible : `StreamingTarget.Active` (joueur plus tard ; aujourd'hui la caméra de dev), sinon `Camera.main`.
- En Éditeur, les secteurs déjà ouverts (multi-scènes) sont **adoptés** au lieu d'être rechargés.
- Événements `SectorLoadedEvent` / `SectorUnloadedEvent` sur l'EventBus (pour PNJ, trafic, intérieurs…).

### Optimisation — en place / prévu
| Sujet | État |
|---|---|
| Streaming de secteurs (Addressables, async) | **en place et testé** |
| Occlusion culling | flags statiques posés ; bake à faire quand plusieurs secteurs seront finalisés |
| Texture streaming (mipmaps) | activé, budget 1 Go |
| SRP Batcher | activé |
| Collisions précuisinées au build | activé (`bakeCollisionMeshes`) |
| LOD | **pas encore** : gen-map fusionne tous les bâtiments d'une tuile en un seul mesh ; il faudra les découper par bâtiment (attribut `_FEATURE_ID`) pour des LODGroups / un culling fin |
| GPU instancing / GPU Resident Drawer | à activer pour la végétation et les props quand ils seront des prefabs instanciés |
| Pooling | `ComponentPool<T>` prêt pour PNJ, trafic, VFX |
| Physique | pas de collisions statique↔statique, matrice des triggers, pas fixe 1/60 (véhicules) |

## Ville procédurale (Casablanca fictive)

```
CityLayoutGenerator.Generate(seed)  ── données pures, déterministes (~0,3 s) ──►  CityLayout
   routes de délimitation + quadrillage par quartier (lignes fixes aux boulevards traversants)
   ResolveIntersections : aucune surface de route ne se chevauche (croisement : la route E-O possède le carré,
                          la N-S est coupée ; T : la route continue possède le carré ; coin : la route E-O l'étend)
   îlots = cellules entre routes ; parcelles en périmètre (centre, résidentiel), tours, villas, entrepôts, place, parcs
   médina : partition récursive avec ruelles, remparts et 4 portes alignées sur les deux ruelles principales
   côte : promenade, plage (talus dans l'eau), presqu'île de la mosquée, port à jetées, mobilier urbain
CitySector (une scène par secteur de 500 m, 6 × 6)
   Play Mode : CitySectorBuilder.Generate sur un thread de fond (C# pur, tangentes analytiques)
               puis création étalée : colliders → un maillage par image → props par lots de 120
   Éditeur   : construction synchrone en aperçu (HideFlags.DontSave : rien n'est sauvegardé dans la scène)
CitySkyline (scène City_Main, toujours chargée) : volumes de tous les bâtiments avec texture de fenêtres répétée,
   sol, routes, mer, campagne jusqu'à 6 km ; légèrement en retrait/plus bas que la géométrie détaillée
```

- **Façades** : atlas 1024×512 par style (`FacadeTextureGenerator`), 4 tuiles RDC + 4 tuiles d'étage, peints sur les
  photos CC0 d'enduit/béton, carte de normales issue d'une carte de hauteur. Teintes = 5 matériaux par style.
  Géométrie par travée (3,3 m × 3,2 m), RDC 4,2 m ; balcons art déco et corniches en 3D sur les faces côté rue ;
  faces sur cour simplifiées ; acrotère, toit, réservoirs et climatiseurs.
- **Collisions** : boîtes (bâtiments, trottoirs surélevés de 15 cm, terre-pleins, quais), props (troncs, lampadaires, mosquée).
- **Layers** : sol/routes `Road`, bâtiments `Building`, props `Prop` (caméra et IK des pieds les prennent en compte).
- **Chiffres (graine 1907)** : 115 routes, 607 îlots, 9 825 bâtiments, 11 123 props ; secteur du centre ≈ 300 bâtiments,
  ≈ 380 000 sommets.

## Joueur (à pied)

```
Player (prefab, tag Player, layer Player)
├ CharacterController (h 1,8 m, r 0,28, marche 0,35 m, pente 50°)
├ PlayerCharacterController  ── Input System (map Player : Move, Look, Jump, Sprint)
├ StreamingTarget (priorité 10 : le monde se charge autour du joueur)
├ Model  (Protagonist.fbx, Animator Humanoid → Protagonist.controller, IK pass) + FootIK
└ CameraTarget (1,55 m)
Player Camera : CinemachineCamera + OrbitalFollow (sphère 4,2 m, -15°..60°) + RotationComposer
               + Deoccluder (Building/Terrain/Road/Prop) + ThirdPersonCameraInput (recentrage auto)
Main Camera   : CinemachineBrain + DevFlyCamera (désactivée) + DevCameraToggle (F1)
```

- Déplacement relatif à la caméra, marche 1,7 m/s, course 5,2 m/s (Sprint), saut 1,1 m, gravité -20 m/s², contrôle aérien 35 %.
- Animator : blend tree 1D `Speed` (Idle 0 / Walk 1,7 / Run 5,2), états Jump et Fall pilotés par `Grounded` et `VerticalSpeed`.
  Clips « in place » : le CharacterController déplace le corps, pas de root motion.
- **Attente du sol** : au spawn, la gravité est suspendue tant qu'aucun collider n'existe sous le joueur
  (les secteurs arrivent en asynchrone), puis le joueur est posé dessus.
- `MoveOverride` (relatif caméra), `MoveWorldOverride` (direction monde), `SprintOverride`, `RequestJump()` : pilotage sans
  clavier (tests, cinématiques, IA).
- **FootIK** (`OnAnimatorIK`) : raycast sous chaque pied animé, cible = sol + hauteur animée du pied (les balancements
  de marche/course sont conservés), rotation alignée sur la normale, bassin abaissé du décalage le plus bas ; poids
  1 à l'arrêt, 0 à partir de 3,5 m/s et en l'air.
- **Recentrage caméra** : après 1,2 s sans entrée de visée et si le joueur se déplace, l'orbite pivote derrière lui
  (110°/s) et revient à l'inclinaison par défaut.
- Spawn par défaut : Place Mohammed V (33.5928 N, 7.6187 W), recherche en spirale d'un point de **route** (jamais un toit).
- Import des personnages (`CharacterImportPostprocessor`) : tout FBX sous `Art/Characters/` devient Humanoid,
  matériaux URP, clips renommés, boucles pour Idle/Walk/Run/Fall. Si le squelette gagne des os (doigts) alors que le
  mapping mémorisé n'en a pas, le mapping est réinitialisé pour que Unity refasse l'auto-mapping complet (51 os).
- Personnage (Blender) : maillage en « lofts » continus, poids = inverse de la distance aux segments d'os (puissance 5-8),
  filtrés par zone pour le torse (les cuisses n'agissent que sous la taille, les clavicules que sur le haut du buste).

## Véhicules

```
Taxi (prefab, layer Vehicle, tag Vehicle)
├ Rigidbody 1 250 kg, centre de masse bas, interpolation, collisions continues
├ BoxCollider caisse + toit (garde au sol ~0,5 m : les roues sont des rayons)
├ VehicleController (IVehicle) ─ 4 rayons de suspension, adhérence, moteur, freins, frein à main, auto-redressement
├ Model (Taxi.fbx Meshy, tourné de 180° : l'export des props regarde vers -Z)
└ DriverSeat · CameraTarget · ExitLeft / ExitRight / ExitRear
Player ─ PlayerVehicleInteraction : E → monte dans le véhicule le plus proche (OverlapSphere, layer Vehicle) ;
          Move → accélérateur/direction, Jump → frein à main ; caméra : Follow = CameraTarget, rayon 7,5 m, amortissement réduit
```

- **Roues** : `VehicleWheels` (ajouté au réveil) prend les quatre objets `Wheel_*` du modèle. Angle = distance parcourue / rayon ; braquage du
  `VehicleController`, ou lu dans la courbe pour le trafic. Au-delà d'une vitesse, le pas par image est limité (158° / nombre de branches), sinon la jante
  semblerait tourner à l'envers. Rien n'est calculé pour une voiture garée ou hors champ.
- **Modèles** : carrosserie à la racine, roues enfants avec l'origine au moyeu (`Tools/Blender/car_wheels.py`). Les roues modélisées ont un seul matériau,
  `Car_Wheel`, dont la texture est une bande de six couleurs ; celles du taxi gardent la texture Meshy.
- **Repos** : sans conducteur et immobile 1,5 s, la voiture redevient cinématique (aucun rayon, aucun coût).
- **Streaming** : à la montée, la voiture est détachée de son secteur et déplacée dans la scène du joueur ;
  `CityRuntime.TakeSpot` empêche qu'un secteur rechargé la fasse réapparaître à son emplacement.
- **Modèles** : `CityConfig.cars` liste prefab, peintures et poids d'apparition (Taxi, Hatch, Sedan, GrandTaxi, Suv, Van, Bus) ;
  `SpawnCar` choisit la peinture. `CivilianVehicleSetup` construit les prefabs ; `HalfLength`, `HalfWidth` et `CameraScale`
  adaptent distances de sécurité et caméra au gabarit. Les bus ne se garent pas.
- **Ville** : `CityConfig.taxiPrefab` remplace le taxi statique ; ~490 places, ~150 voitures dans les secteurs chargés.
- L'action Interagir est un appui simple (l'interaction « Hold » du modèle Unity a été retirée).

## Trafic IA

```
TrafficNetwork (données pures, une fois par graine)   ← CityLayout.roads
  Lane  : une par route ; décalage = 42 % de la demi-largeur (+ terre-plein) ; vitesse rue 11 / boulevard 14 / autoroute 22 m/s
  Node  : croisement route horizontale × verticale ; Options() = tout droit + virages vers les branches qui continuent
  Turn(): courbe de Bézier quadratique de la ligne d'arrêt à la sortie (point de contrôle = croisement des voies)
TrafficManager (City_Main) ─ instancie un modèle de CityConfig.cars + TrafficDriver
TrafficDriver ─ Rigidbody cinématique (MovePosition) ; BoxCast avant (Vehicle, Player) → distance de freinage ;
                réservation exclusive du carrefour ; anti-blocage 20 s ; collision > 3 m/s → épave physique ;
                VehicleController.HasDriver (vol) → abandon
```

- Conduite à droite : voie = (horizontale ? −sens : +sens) × décalage.
- La circulation n'existe que dans les secteurs chargés (contrôle par rayon sur le layer Road avant l'apparition).

## Missions et interface

```
TaxiJob (GTA.Missions, City_Main)  OffDuty → ToClient → ToDestination → OffDuty
  arrêts : point de boucle de trottoir (hors médina/parc/place, loin des coins) + bord de chaussée vérifié sur le plan
  prise en charge : taxi à < 9 m et < 2,5 m/s ; dépôt : < 10 m ; temps = trajet par la route / 10 m/s + 25 s
  GPS : RouteMap (GTA.Traffic) = Dijkstra depuis la destination sur les carrefours, une fois par course ; Trace(position)
        redonne le trajet restant ; GameHud le dessine 4 fois/s sur la mini-carte, avec la distance
  Fare() : 30 DH + 20 DH/100 m, +25 % si > 40 % du temps restant ; événement Message → HUD
PlayerMoney (GTA.Economy)  Wallet persistant (PlayerPrefs), 2 000 DH donnés une fois
Ownership (GTA.Economy)  achats persistants (taxi, logements, dans l'ordre) ; LastHome = départ de la partie
HomeListings (GTA.Missions)  choisit les logements dans le CityLayout (déterministe), porte sur le trottoir, place au bord de la rue
HomeInterior (GTA.Missions)  prefab Home_<id> (CityConfig.interiors), créé à l'entrée 60 m sous la vraie porte, détruit à la sortie ; lampes et rideaux selon DayNight.Night
DayNight.Indoors           dans une pièce : ni soleil ni brume, lumière ambiante d'intérieur ; RoomOcclusion baisse l'occlusion ambiante puis la remet
InteriorSetup (éditeur)    GTA/Setup/Home Interiors : trois plans (Studio, Flat, House .fbx), six jeux de couleurs ; COW_/COL_ = collisions, MK_ = porte, lit, lampes
Estate (GTA.Missions, ajouté par GameHud)  achat (touche B), vol d'un taxi → CrimeCommitted, sommeil (DayNight.Hour), taxi garé, GPS
CityZones (GTA.City)  noms des quartiers, zone d'un point
GameHud (GTA.UI)  canvas construit en code ; mini-carte = texture 5 m/px du CityLayout, pivot sur le joueur, rotation caméra
```

## Piétons

```
SidewalkNetwork (données pures)  ← CityLayout.blocks
  Loop : rectangle au milieu du trottoir (place/parc : 3 m du bord) ; PointOn(s), coins, SOf(point)
  CrossingFrom(coin, cap) : îlot en face, de l'autre côté de la rue, point d'arrivée sur sa boucle
PedestrianManager (City_Main) ─ 40 passants, 26 prefabs : Ped_0..13 (Blender) + Ped_M1..M3 × 4 tenues (Meshy)
PedestrianAgent ─ Rigidbody cinématique + capsule (layer NPC) ; états Walk / Pause / WaitToCross / Cross ;
                  SphereCast avant (NPC, Player) → arrêt puis pas de côté ; scan 0,2 s des voitures dynamiques > 6 m/s
                  qui arrivent → fuite latérale ; collision > 4 m/s → renversé (corps physique), recyclé après 8 s
Animator : Protagonist.controller (clips Humanoid du protagoniste), culling complet hors écran, skinning 2 os
```

- Le trafic détecte aussi le layer NPC : les voitures IA s'arrêtent pour les piétons qui traversent.
- Meshy : `NpcSetup` crée un matériau (double face) et un prefab par texture `Ped_M*_BaseColor*.png` ;
  `ProtagonistAssetSetup.ConfigureModel` fait l'avatar Humanoid du héros et de ces passants (même squelette de 51 os).
- Variantes générées par `build_protagonist.py` avec `GTA_VARIANT` (couleurs, palmier, boucles, décimation).

## Layers et tags

Layers : `Terrain(6) Road(7) Building(8) Player(9) Vehicle(10) NPC(11) Interactable(12) Prop(13) Trigger(14)`.
Tags : `Vehicle NPC Police Interactable SpawnPoint Sector` (+ `Player`, `MainCamera` intégrés).

## Rendu et surfaces

- `LookSetup` (GTA/Look/Apply To City) installe le ciel jour-nuit (`CitySky.shader`, `DayNight`), l'étalonnage et les trois qualités
  Bas / Moyen / Ultra. `CityReflections` : cubemap du ciel pour tout, sonde de la rue redessinée quand le joueur avance (sauf en Bas).
- **Cycle jour-nuit** : `Tools/Blender/build_sky_hdri.py` calcule 14 panoramas HDR (soleil de -62° à +62°, pleine lune opposée) →
  `Art/Sky/SkyCycle.exr` + `SkyCycle.json`. `DayNight` (une seule valeur : `Hour`) en tire tout : ciel affiché, soleil ou lune, lumière ambiante
  (harmoniques sphériques intégrées sur le panorama), brume ; `CityReflections` redessine les reflets quand le ciel a assez changé.
  24 h de jeu = 48 min réelles, départ à 15 h à chaque lancement (heure non sauvegardée). Exe : `-hour 22` pour une session de mesure.
- **Nuit** : `NightLights` dessine les lampadaires dans une carte de la ville lue par `GTA/Weathered` (une texture, pas de vraies lampes, donc pas
  d'ombres) et éclaire les personnages ; 4 vrais faisceaux de phares pour la voiture conduite et les plus proches. Fenêtres allumées dans le shader.
- `GTA/Weathered` (`Art/Shaders`) = URP Lit + usure calculée en mètres (monde pour la ville, objet pour les voitures et le mobilier).
  Une seule texture de bruit (`SurfaceNoise.png`) lue à trois échelles : grandes zones, taches, grain. Un mot-clé par surface :
  `PLASTER` (coulures, humidité, pied de mur sale, enduit tombé sur la brique), `BRICK` (teinte, relief et brillance tirés par brique),
  `STONE`, `PAVING` (dalle par dalle), `ASPHALT`, `MARKING`, `PAINT` (peinture passée, poussière basse), `PLAIN` (mobilier).
- **Ombres douces** (Moyen et Ultra) : `SoftSunShadows.shader` remplace celui de la passe « Screen Space Shadows » d'URP. Il cherche ce qui cache le
  soleil puis floute selon la distance (`DayNight.shadowSoftness`, 2,5 m au plus). Dans ce shader, toujours `_ScaledScreenParams`.
- **Feuilles** : mot-clé `LEAF` de `GTA/Weathered` (limbe, tige, nervures, soleil à travers) ; les UV viennent de `build_city_props.py`.
- **Particules** : `StreetParticles` (un seul pour la ville). Poussière : un ParticleSystem partagé, jusqu'à 70 m, selon la vitesse, le glissement des
  pneus et le sol (`CityGround.At`, sans raycast). Feuilles : 130 / 260 / 400 selon la qualité, autour des palmiers et arbres proches, poussées par
  `Wind` et les voitures, dessinées en un appel. Shaders `TyreDust` et `BlownLeaf`, motifs calculés, aucune image ajoutée.
- **Lumière dans l'air** : `AirLight` (ScriptableRendererFeature des 3 renderers, posé par `LookSetup.Air`) et `AirLight.shader`. Petite image (1/4, 1/3, 1/2
  selon la qualité) : rayon suivi jusqu'à la profondeur, carte d'ombres du soleil (10 / 16 / 28 points), cônes des phares ; lissage, puis ajout avant le
  post-traitement. `DayNight` donne la couleur, `NightLights` les lampes (8 au plus).
- **Étalonnage** : `City_VolumeProfile`, écrit par `LookSetup.BuildGrading` (ne pas régler à la main). Le seuil du bloom (2,5) est au-dessus du ciel clair :
  seuls le soleil, ses reflets et les lampes rayonnent ; plus bas, tout le ciel brûle. Les rais de `DayNight` faiblissent quand le soleil monte de 4° à 24°.
- **Flou de vitesse** : `SpeedBlur` (ScriptableRendererFeature des 3 renderers, posé par `LookSetup.Speed`) et `SpeedBlur.shader`, avant le post-traitement.
  Le trajet de chaque point à l'écran vient de la profondeur et de la caméra de l'image précédente ; moyenne de 8 / 10 / 16 instants selon la qualité, pose
  de 0,03 s quel que soit le nombre d'images/s, puis lissage le long du trajet. La voiture du joueur (`VehicleController.Player`) est masquée par sa boîte.
- **Supercars** : `supercar_kit.py` (surface, découpes, roues, export) sert à `build_hyper.py` et `build_wedges.py`. Après `CivilianVehicleSetup.BuildAll`, lancer
  `WeatheredSetup.Apply` puis `PlaceRaceCars`. `CarModel.traffic` = faux : garées seulement.
- `*_Mask.png` des façades : R métal (vitres), G mur nu, B toile des stores, A brillance.
- Relief : `MeshSink.Opening` renfonce fenêtres, portes et vitrines (12 à 32 cm, table `FacadeAtlas.Opening`) ; `Relief()` creuse les joints
  dans le shader ; `ASHLAR` = pierre de taille. `LEATHER` et `GLASS` : cuir et vitres. La rugosité de chaque matière est dans les tables de `WeatheredSetup`.
- Définition (Options, `GameSettings.Definition`) : 720p, 900p, 1080p ou Écran. `RenderDefinition` règle l’échelle de rendu URP selon la hauteur de la
  fenêtre, multipliée par celle de la qualité (Bas : 0,8) ; l’interface garde tous les pixels. Exe : `-definition 0|1|2|3`.
- Distance d’affichage (Options, `GameSettings.ViewLevel`) : Nul 120 m, Moyen 250 m, Bien 450 m, Épique 900 m. `WorldStreamer` charge le sol, les
  collisions et le mobilier par secteur ; `CityDetailStreamer` charge les immeubles détaillés par carrés de 125 m : tout autour à moins de 130 m,
  puis seulement devant la caméra (libérés 8 s après être sortis de la vue). Ailleurs, `CitySkyline` montre la version légère.
  Exe : `-view 0|1|2|3` et `-quality 0|1|2` pour une session de mesure. Pas de tri des immeubles cachés derrière d’autres.
- Occlusion ambiante, trois sources : carte du ciel visible (`CityOcclusionBaker`, GTA/Look/Bake Street Occlusion, **à refaire si le plan de la
  ville change**), ombre par sommet sous les balcons et dans les ouvertures, SSAO pour les creux fins (Moyen et Ultra seulement).
- Maillages de la ville : 32 octets par sommet, sans copie en mémoire centrale en jeu ; `RecalculateBounds` est obligatoire après `SetVertexBufferData`.
- `WeatheredSetup` (GTA/Look/Weather Every Surface) l'applique ; tout nouveau matériau de la ville doit y être ajouté.

## Matériaux de la carte

Les matériaux glTF d'origine (`OSM_*`, shader glTFast URP) sont conservés. Un matériau projet placé dans
`Art/Materials/MapOverrides/` **portant le même nom** (ex. `OSM_Water.mat`) remplace l'original dans tous les secteurs
au prochain import. C'est le point d'entrée pour améliorer façades, toits, routes, eau sans toucher aux GLB.

## Sauvegarde

`SaveManager` : `Application.persistentDataPath/Saves/slot_N.json`, écriture dans `.tmp` puis remplacement (backup `.bak`),
champ `version` pour les migrations futures. Toute donnée persistante implémente `ISaveable` (clé stable). Le stockage
(`ISaveStorage`) sera remplacé par l'API de sauvegarde des consoles sans toucher au gameplay.

## Consoles (plus tard)

Rien n'est spécifique Windows dans le code. À prévoir : backend IL2CPP, `ISaveStorage` plateforme, profils de qualité
dédiés, certification (suspend/resume). Aucun build console n'est possible sans les SDK et licences des constructeurs.

## Scènes

| Scène | Rôle |
|---|---|
| `Bootstrap` | point d'entrée (index 0), services, puis menu |
| `MainMenu` | menu uGUI (Jouer, Test joueur, Test véhicules, Quitter) + attribution OSM |
| `City_Main` | **scène principale du monde** (ville fictive) : soleil, volume, brouillard, WorldStreamer (320/620 m, plus loin selon la distance d’affichage), CitySkyline, joueur + caméra |
| `CitySectors/City_Xc_Yr` | 36 secteurs de 500 m (un `CitySector` chacun), Addressables groupe `City_Sectors` |
| `Casablanca_Map` | *ancienne* carte OSM (référence, hors build) : soleil, volume post-process, brouillard, WorldStreamer, caméra de dev, PlayerSpawn (posé au sol par raycast) |
| `Player_Test` | banc d'essai joueur (sol primitif de test 500 m — temporaire) |
| `Vehicle_Test` | banc d'essai véhicules (sol primitif de test 2 km — temporaire) |
| `Sectors/Sector_*` | une scène par tuile importée, chargée par Addressables |
