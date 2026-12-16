# GTA CASABLANCA

Jeu d'action-aventure en monde ouvert situé à **Casablanca (Maroc)**, inspiré de GTA IV et des GTA modernes.
Projet original : aucun asset, nom de personnage ou contenu d'un jeu existant n'est utilisé.

| | |
|---|---|
| Moteur | Unity **6000.6.8f1** (Unity 6.6) — voir « Version de Unity » |
| Rendu | Universal Render Pipeline 17.6 (profil PC) |
| Plateforme | PC Windows (consoles prévues plus tard) |
| Monde | **Casablanca fictive** 3 × 3 km générée par code (quartiers, médina, Corniche, port, mosquée), streamée par secteurs de 500 m |
| État | Fondations + personnage jouable + **ville v1** (routes, ~9 800 bâtiments, props, collisions) |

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

## Le protagoniste

Personnage original modélisé, riggé et animé **par script dans Blender 5.2** ([Tools/Blender/build_protagonist.py](Tools/Blender/build_protagonist.py)),
version 3, d'après la planche de référence du projet ([Docs/Reference/protagonist_reference.webp](Docs/Reference/protagonist_reference.webp)) :

- jeune homme, cheveux bouclés en volume (~370 boucles) avec dégradé sur les côtés, sourcils épais, bouc et barbe légère ;
- hoodie noir oversize (capuche baissée, cordons, poche kangourou, bord-côtes), **palmiers brodés** sur la poitrine et
  dans le dos, t-shirt blanc qui dépasse, cargo noir à poches latérales, high-tops noir et blanc **sans logo de marque** ;
- corps continu, skinning lissé, 51 os (doigts compris), ~81 000 triangles, 20 matériaux URP ;
- animations Idle, Walk, Run, Jump, Fall ; en jeu : IK des pieds et caméra qui se recentre.

Style stylisé (formes lisses, couleurs unies, pas de textures) : inspiré de la planche, ce n'est **pas** un rendu photoréaliste.

| Face | Dos | Visage | En jeu |
|---|---|---|---|
| ![](Docs/Screenshots/protagonist_v3_front_blender.png) | ![](Docs/Screenshots/protagonist_v3_back_blender.png) | ![](Docs/Screenshots/protagonist_v3_face_blender.png) | ![](Docs/Screenshots/player_v3_back.png) |

Régénérer : `blender --background --factory-startup --python Tools/Blender/build_protagonist.py -- <fbx> <blend> [dossier_aperçus]`,
puis dans Unity **GTA ▸ Player ▸ Build Player** (Animator, prefab, caméra, placement dans les scènes).

## Version de Unity

Le cahier des charges demandait Unity 6.3 LTS (6000.3.30f1). Elle n'était pas installée et, à ta demande, le projet utilise
la version déjà présente **6000.6.8f1** (branche « Supported », non LTS). Passer à une LTS plus tard (ex. 6000.7 LTS)
se fera par `unity projects upgrade`.

## Documentation

- [PROJECT_ARCHITECTURE.md](PROJECT_ARCHITECTURE.md) — systèmes, assemblies, streaming, conventions
- [ASSET_SOURCES.md](ASSET_SOURCES.md) — sources et licences (OSM/ODbL, Copernicus)
- [DEVELOPMENT_ROADMAP.md](DEVELOPMENT_ROADMAP.md) — étapes suivantes
- [TEST_REPORT.md](TEST_REPORT.md) — vérifications effectuées et limites connues
