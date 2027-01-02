# Taxi Rouge : Casablanca

> Titre public du jeu. « GTA Casablanca » reste le nom de code interne (dossier, dépôt, espaces de noms `GTA.*`) ;
> il ne doit pas apparaître dans ce que voient les joueurs, « GTA » étant une marque de Take-Two/Rockstar.

![Menu principal](Docs/Screenshots/menu_title.png)

Jeu d'action-aventure en monde ouvert situé à **Casablanca (Maroc)**, inspiré de GTA IV et des GTA modernes.
Projet original : aucun asset, nom de personnage ou contenu d'un jeu existant n'est utilisé.

| | |
|---|---|
| Moteur | Unity **6000.6.8f1** (Unity 6.6) — voir « Version de Unity » |
| Rendu | Universal Render Pipeline 17.6 (profil PC) |
| Plateforme | PC Windows (consoles prévues plus tard) |
| Monde | **Casablanca fictive** 3 × 3 km générée par code (quartiers, médina, Corniche, port, mosquée), streamée par secteurs de 500 m |
| État | Ville + voitures + trafic + piétons + **HUD et courses de taxi** (première activité) + **police et étoiles de recherche** |

![La Casablanca fictive vue du ciel](Docs/Screenshots/city_aerial.png)

## Organisation du dépôt

```
GTA Casablanca/                 ← racine du dépôt Git
├── GTA_CASABLANCA/             ← projet Unity
│   └── Assets/_Project/        ← tout le contenu du jeu (voir PROJECT_ARCHITECTURE.md)
├── Gen-map_export/             ← carte source fournie (originaux NON modifiés)
│   ├── Meshes_GLB/*.glb        ← 64 tuiles (1,8 Go) — ignorées par Git, importées tuile par tuile
│   ├── Meshes_GLB/*.features.json, Instances/, Heightmaps/, scene_manifest.json, LICENSE_CREDITS.txt
├── Docs/                       ← captures et rapports
├── README.md · PROJECT_ARCHITECTURE.md · ASSET_SOURCES.md · DEVELOPMENT_ROADMAP.md · TEST_REPORT.md
```

## Démarrer

1. Installer Unity **6000.6.8f1** via Unity Hub (ou `unity install 6000.6.8f1`).
2. Ouvrir le dossier `GTA_CASABLANCA` (premier import : plusieurs minutes, ~3 Go de cache `Library/`).
3. Ouvrir `Assets/_Project/Scenes/City_Main.unity` : les secteurs proches du spawn s'ouvrent automatiquement
   (édition multi-scènes, désactivable dans **GTA ▸ World ▸ Auto-open Sectors**).
4. **Play** depuis `Bootstrap` pour le flux complet (Bootstrap → Menu → Ville), ou directement depuis `City_Main`
   (le joueur apparaît sur la place centrale de la ville) ou `Player_Test`.

### Commandes

| Action | Clavier / souris | Manette |
|---|---|---|
| Se déplacer (marche) | ZQSD / WASD, flèches | stick gauche |
| Courir | Maj gauche (maintenu) | clic stick gauche |
| Sauter | Espace | A / Croix |
| Caméra | souris | stick droit |
| Libérer / reprendre la souris | Échap / clic | — |
| Monter / descendre d'une voiture | E | Y / Triangle |
| Conduire : accélérer / freiner-reculer / tourner | ZQSD / WASD | stick gauche |
| Frein à main | Espace | A / Croix |
| Caméra libre de développement | F1 (puis clic droit + WASD, Q/E, Maj, molette) | — |

![Le protagoniste dans le centre-ville](Docs/Screenshots/player_v2_downtown_portrait.png)

## La ville : Casablanca fictive

Comme Los Santos pour Los Angeles : une ville **originale** inspirée de Casablanca, pensée pour le jeu (3 × 3 km).

| Quartier | Contenu |
|---|---|
| Centre | damier art déco (4-8 étages, balcons, corniches, boutiques à auvents), deux boulevards de palmiers, **place centrale** avec fontaine |
| Médina | vieille ville fortifiée (remparts, 4 portes), ruelles pavées, maisons blanches à portes arquées, moucharabiehs, échoppes |
| Corniche | boulevard, promenade de palmiers, plage, **grande mosquée** (création originale) sur presqu'île |
| Affaires | tours de verre, dont deux tours jumelles |
| Villas | villas blanches à jardins et palmiers sur la côte ouest |
| Maârif / Populaire | immeubles résidentiels (volets roulants, climatiseurs, balcons), rues commerçantes, deux parcs |
| Industriel / Port | entrepôts, quais, trois jetées, parcs à conteneurs ; rocade autoroutière sud et est |

**Fonctionnement** : le plan entier est calculé à partir d'une graine (`CityLayoutGenerator`, même graine = même ville).
Chaque scène-secteur (`City_Xc_Yr`, 36 × 500 m) ne contient qu'un composant `CitySector` qui construit routes, trottoirs,
bâtiments, props et collisions quand le streaming la charge (calcul en arrière-plan, création étalée sur plusieurs images).
Une **silhouette lointaine** de toute la ville (`CitySkyline`) reste toujours affichée. Rien de généré n'est stocké :
le dépôt reste léger et la ville se modifie en changeant le code.

Reconstruire après modification : **GTA ▸ City ▸ Build City** (atlas de façades, matériaux, props, secteurs, scène `City_Main`).

| Place centrale | Médina | Corniche et mosquée | Quartier populaire |
|---|---|---|---|
| ![](Docs/Screenshots/city_place2.png) | ![](Docs/Screenshots/city_medina.png) | ![](Docs/Screenshots/city_corniche.png) | ![](Docs/Screenshots/city_populaire2.png) |

L'ancienne carte OSM (`Casablanca_Map`, tuiles gen-map) reste dans le projet comme référence mais n'est plus jouée.

## Voitures

Les taxis garés dans la ville sont de **vraies voitures** : approche-toi, **E** pour monter, conduis, **E** pour
descendre (à l'arrêt ou presque, par la portière gauche ou la première sortie libre).

- Physique arcade maison sur Rigidbody (`VehicleController`) : 4 roues à suspension par rayons, adhérence
  latérale limitée par la friction, moteur / frein / marche arrière, braquage qui diminue avec la vitesse, frein à main
  qui fait glisser l'arrière, appui aérodynamique, remise sur roues automatique après un tonneau.
- ~0 à 80 km/h en 6 s, ~110 km/h en pointe ; franchit les bordures de trottoir ; s'arrête contre les murs.
- **Roues qui tournent vraiment** : chaque voiture est une carrosserie et quatre roues séparées. Elles roulent selon la distance parcourue, braquent,
  suivent la suspension, et le frein à main bloque celles de l'arrière. Pareil pour le trafic et la police.
- Voitures garées « endormies » (cinématiques, aucun coût) jusqu'à ce qu'on y monte ; une voiture prise est rattachée à
  la scène principale (le streaming ne la détruit pas) et ne réapparaît pas à sa place d'origine.
- Caméra de conduite plus reculée, qui suit la voiture et se replace derrière elle.
- Scène de test `Vehicle_Test` : taxi, bordure, rampe, murs ; menu **GTA ▸ Vehicles ▸ Build Vehicles**.

![Au volant d'un taxi dans le centre](Docs/Screenshots/drive_city.png)

### Supercars

Trois voitures très rapides attendent garées près du départ, sur la grande place, et quelques autres sont garées en ville. Elles ne roulent jamais dans le trafic.

| Voiture | Allure | Vitesse atteinte en 11 s |
|---|---|---|
| Lynx | rouge et noire, phares en Y | 246 km/h |
| Vortex | grise, liserés rouges, dérive et grand aileron | 259 km/h |
| Hyper | bleue et noire, grand arc argenté | 268 km/h |

Modèles originaux inspirés de photos de supercars, sans logo ni marque ([build_wedges.py](Tools/Blender/build_wedges.py), [build_hyper.py](Tools/Blender/build_hyper.py)) ; formes simplifiées, non photoréalistes.

**Flou de mouvement** : à partir de 90 km/h, plein effet à 180 km/h. Le décor file, la voiture du joueur reste nette.

![Les trois supercars](Docs/Screenshots/supercars_place.png)
![La Lynx à 199 km/h](Docs/Screenshots/speed_blur.png)

### Étalonnage de cinéma

Ombres bleutées, lumières dorées, léger halo autour du soleil et des lampes, bords de l'image assombris. L'interface n'est pas touchée.

![Face au soleil, avant et après](Docs/Screenshots/etalonnage.png)

## Trafic

Une trentaine de voitures IA circulent autour du joueur : petits taxis rouges, citadines, berlines, grands taxis, SUV,
fourgons et bus, en plusieurs couleurs. Tous se conduisent, avec leur propre masse et leur gabarit. Les six modèles
ajoutés aux taxis sont générés par [build_vehicles.py](Tools/Blender/build_vehicles.py), sans marque. Les voitures roulent **à droite** comme au Maroc, et tournent aux carrefours.

- Réseau de voies tiré du plan de la ville (`TrafficNetwork`) : une voie par sens, décalée pour éviter le
  terre-plein central et les voitures garées ; un nœud par carrefour ; tout droit (2 chances sur 4) ou à gauche/droite.
- Conducteurs IA (`TrafficDriver`) : voitures cinématiques (peu coûteuses) qui suivent leur voie, ralentissent dans
  les virages, gardent leurs distances, s'arrêtent devant le joueur et attendent que le carrefour soit libre
  (une voiture à la fois). Percutée fort, une voiture IA devient une épave physique.
- **Vol de voiture** : E près d'une voiture IA, le conducteur IA cède le volant.
- `TrafficManager` : apparition entre 70 et 220 m (sol déjà chargé uniquement), recyclage au-delà de 280 m.

![Voitures variées au carrefour](Docs/Screenshots/traffic_variety.png)

| Dans la rue (0.1.0) | Vue aérienne (0.1.0) |
|---|---|
| ![](Docs/Screenshots/traffic_street.png) | ![](Docs/Screenshots/traffic_aerial.png) |

## Démo 0.5.0 (Windows)

- Télécharger : release GitHub (voir [Docs/Launcher/FICHE.md](Docs/Launcher/FICHE.md)), décompresser, lancer `TaxiRouge.exe`.
- Menu principal : Jouer, Crédits, Quitter. En jeu, **Échap** : pause, options (sensibilité, axe inversé, volume, qualité), commandes.
- Son synthétisé par code (moteur selon la vitesse, klaxon **H**, chocs, ambiance de rue, caisse) : aucun fichier audio téléchargé.
- Contrôle du build : `TaxiRouge.exe -autoplay` entre directement en ville, écrit trois mesures « SMOKE » dans le journal,
  enregistre une capture, puis quitte.
- Fiche du launcher, logo, jaquette et bannière : [Docs/Launcher](Docs/Launcher).

| Pause | Crédits |
|---|---|
| ![](Docs/Screenshots/pause.png) | ![](Docs/Screenshots/menu_credits.png) |

## Police et étoiles de recherche

Voler une voiture occupée ou renverser un passant : **une étoile** (cinq au maximum). Percuter la circulation compte moins : il faut
trois chocs. Prendre un taxi garé qui n'est pas à toi : une étoile aussi. Les autres voitures garées restent libres.

- Une voiture de police par étoile arrive par les rues, gyrophare et sirène, et suit la dernière position connue du joueur.
- **Se faire arrêter** : rester à l'arrêt 3 s à côté d'une voiture de police. Amende de 60 DH par étoile, puis on repart à pied.
- **Les semer** : rester hors de vue (16 s à une étoile, 32 s à cinq). Les étoiles clignotent tant que personne ne te voit ;
  la police fouille les rues voisines. Ses voitures sont les points rouge et bleu de la mini-carte.

![Une voiture de police en poursuite](Docs/Screenshots/police_chase.png)

La voiture est générée par [build_vehicles.py](Tools/Blender/build_vehicles.py) (marquage générique, sans insigne officiel) et mise en place
par **GTA ▸ Police ▸ Build Police**. Pas encore faits : policiers à pied, barrages, armes.

## Ton taxi et tes logements

Une nouvelle partie commence avec **2 000 DH**, et un taxi à vendre (1 500 DH) devant toi. **B** pour acheter, n'importe quel taxi garé
convient. Sans l'acheter, c'est un vol : la police arrive. Une ancienne partie reçoit les 2 000 DH une fois, en plus de son argent.

Six logements sont à vendre (**Échap ▸ Immobilier** : un clic lance le GPS), de vrais immeubles de la ville :

| Logement | Quartier | Prix |
|---|---|---|
| Studio | Quartiers populaires | 800 DH |
| Appartement | Maârif | 1 500 DH |
| Grand appartement | Centre-ville | 2 500 DH |
| Penthouse | Quartier des affaires | 4 000 DH |
| Villa | Les Villas | 6 000 DH |
| Grande villa | Les Villas | 9 000 DH |

Devant ta porte, **B** pour entrer. Chaque logement est meublé (salon marocain, cuisine, chambre) et a ses couleurs. Près du lit, **B** pour
dormir jusqu'au soir ou au matin : ton taxi revient au trottoir. Près de la porte, **B** pour sortir. La partie suivante commence devant le
dernier logement acheté. Une course moyenne rapporte environ 210 DH, ou 265 DH avec le pourboire : compte 23 à 29 courses pour la villa.

![Dans la villa](Docs/Screenshots/interieur-villa.png)

![Devant une villa à vendre](Docs/Screenshots/immobilier.png)

## Courses de taxi et interface

La première activité du jeu : monte dans ton taxi (E), un client appelle.

1. **Va le chercher** : un repère jaune (et un point jaune sur la mini-carte) marque le trottoir où il attend, à 120-350 m.
2. **Arrête-toi à côté** : il monte, et sa destination s'affiche en vert, avec un chrono.
3. **Dépose-le à temps** : 30 DH + 20 DH par 100 m, +25 % de pourboire si tu arrives vite. Trop lent : il part sans payer.
   Quitter le taxi plus de 15 s annule la course.

**GPS** : une ligne bleue suit les rues jusqu'au client puis jusqu'à l'adresse, et la distance restante s'affiche.
Le tarif et le chrono se calculent sur ce trajet réel.

![GPS sur la mini-carte](Docs/Screenshots/gps_route.png)

Interface (`GameHud`) : argent en dirhams (sauvegardé), objectif et chrono, messages, mini-carte qui tourne avec la
caméra (dessinée depuis le plan de la ville), nom du quartier, vitesse en km/h.

| En route | Le client attend |
|---|---|
| ![](Docs/Screenshots/hud_taxi.png) | ![](Docs/Screenshots/taxi_pickup.png) |

## Piétons

Une quarantaine de passants marchent autour du joueur sur les trottoirs.

- **3 personnages Meshy** (IA, CC BY 4.0), 4 tenues chacun, 14 000 triangles : homme en djellaba, femme en hijab et long
  manteau, jeune femme en veste en jean. Rig par [rig_meshy_character.py](Tools/Blender/rig_meshy_character.py) : le tissu long
  suit les deux jambes, la doublure cachée est supprimée, les autres tenues sont des recolorations de la texture.
- **14 passants générés par script Blender** ([build_pedestrians.js](Tools/Blender/build_pedestrians.js)), plus stylisés ; même
  squelette, donc mêmes animations. Le mélange des deux styles se voit de près.
- Réseau de trottoirs tiré du plan (`SidewalkNetwork`) : boucle au milieu du trottoir de chaque îlot, traversées
  aux coins vers l'îlot d'en face.
- Comportement (`PedestrianAgent`) : marche à vitesse variable, pauses, contournement des gens, traversée seulement
  quand aucune voiture n'arrive ; **fuite** quand une voiture rapide fonce sur eux ; **renversés** si une voiture les
  percute. Les voitures IA s'arrêtent devant les piétons.
- `PedestrianManager` : apparition entre 25 et 110 m, recyclage au-delà de 150 m.

![Le héros et les passants Meshy en jeu](Docs/Screenshots/meshy_people_street.png)

| Sur le trottoir (0.1.0) | Premières tenues (0.1.0) |
|---|---|
| ![](Docs/Screenshots/peds_street.png) | ![](Docs/Screenshots/pedestrian_variants.png) |

## Le protagoniste

Version 5 : modèle **généré par IA avec Meshy** (meshy.ai, offre gratuite, licence **CC BY 4.0**), ressemblant à la
planche de référence ([Docs/Reference/protagonist_reference.webp](Docs/Reference/protagonist_reference.webp)) sans en être
une copie, puis riggé et animé par script dans Blender ([rig_meshy_character.py](Tools/Blender/rig_meshy_character.py)).

- Chaîne Meshy : image (Nano Banana, personnage bras écartés, sans logo) → modèle 3D (Meshy 6 Lite) → texture PBR.
- Rig : squelette et animations du générateur ([build_protagonist.py](Tools/Blender/build_protagonist.py)) posés sur les
  bras et jambes du maillage ; les bras écartés séparent nettement mains et cuisses, ce que la version 4 devait corriger.
- Unity : avatar Humanoid à mapping explicite (51 os) et pose de référence en T ([ProtagonistAssetSetup](GTA_CASABLANCA/Assets/_Project/Scripts/Editor/ProtagonistAssetSetup.cs)),
  matériau URP Lit (couleur, normales, métal/lissé).
- 40 000 triangles (88 000 avant), une texture 2K ; animations Idle, Walk, Run, Jump, Fall ; IK des pieds ; caméra recentrée.

| En jeu | Dos | Poses (Blender) |
|---|---|---|
| ![](Docs/Screenshots/meshy_front.png) | ![](Docs/Screenshots/meshy_back.png) | ![](Docs/Screenshots/meshy_protagonist_rig_poses.png) |

Taxis : même chaîne Meshy, allégés à 6 000 triangles ([import_meshy_taxi.py](Tools/Blender/import_meshy_taxi.py)) et
garés le long des trottoirs du centre, de Maârif et du quartier populaire.

Crédit (CC BY 4.0) : protagoniste et taxi générés avec Meshy — https://www.meshy.ai.

## Version de Unity

Le cahier des charges demandait Unity 6.3 LTS (6000.3.30f1). Elle n'était pas installée et, à ta demande, le projet utilise
la version déjà présente **6000.6.8f1** (branche « Supported », non LTS). Passer à une LTS plus tard (ex. 6000.7 LTS)
se fera par `unity projects upgrade`.

## Documentation

- [PROJECT_ARCHITECTURE.md](PROJECT_ARCHITECTURE.md) — systèmes, assemblies, streaming, conventions
- [ASSET_SOURCES.md](ASSET_SOURCES.md) — sources et licences (OSM/ODbL, Copernicus)
- [DEVELOPMENT_ROADMAP.md](DEVELOPMENT_ROADMAP.md) — étapes suivantes
- [TEST_REPORT.md](TEST_REPORT.md) — vérifications effectuées et limites connues
