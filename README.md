# GTA CASABLANCA

Jeu d'action-aventure en monde ouvert situé à **Casablanca (Maroc)**, inspiré de GTA IV et des GTA modernes.
Projet original : aucun asset, nom de personnage ou contenu d'un jeu existant n'est utilisé.

| | |
|---|---|
| Moteur | Unity **6000.6.8f1** (Unity 6.6) — voir « Version de Unity » |
| Rendu | Universal Render Pipeline 17.6 (profil PC) |
| Plateforme | PC Windows (consoles prévues plus tard) |
| Carte | Export gen-map de Casablanca (OSM + Copernicus DEM), 16 × 16 km, 64 tuiles de 2 km |
| État | Fondations + **personnage jouable** (marche, course, saut, caméra 3e personne) dans 6 tuiles de la ville |

![Centre-ville de Casablanca dans Unity](Docs/Screenshots/casablanca_downtown_hassan2.png)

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
3. Ouvrir `Assets/_Project/Scenes/Casablanca_Map.unity` : les secteurs importés s'ouvrent automatiquement
   (édition multi-scènes, désactivable dans **GTA ▸ World ▸ Auto-open Sectors**).
4. **Play** depuis `Bootstrap` pour le flux complet (Bootstrap → Menu → Carte), ou directement depuis `Casablanca_Map`
   (le joueur apparaît Place Mohammed V) ou `Player_Test`.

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

## Importer d'autres tuiles (tuile par tuile)

La carte source reste dans `Gen-map_export/`. Pour ajouter un quartier :

- Menu **GTA ▸ World ▸ Import Central Sectors**, ou
- via la CLI : `unity command script eval --code "GTA.Editor.MapSectorImporter.ImportSector(2,4)"`

Chaque import copie le GLB dans `Assets/_Project/Art/Environment/Casablanca_Map/Tiles/`, crée la scène
`Scenes/Sectors/Sector_Xc_Yr.unity` (orientation vérifiée, colliders, layers, flags statiques), l'enregistre dans
Addressables et met à jour `Settings/World/Casablanca_World.asset`. Puis commit + push de la tuile.

Tuiles importées : **X3_Y3, X4_Y3, X3_Y4, X4_Y4** (centre géométrique) et **X2_Y5, X2_Y6** (centre-ville,
Twin Center, Place Mohammed V, ancienne Médina, Mosquée Hassan II, front de mer).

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
