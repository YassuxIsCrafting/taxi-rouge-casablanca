# Sources et licences des assets

Tout asset externe ajouté au projet **doit** être listé ici avec sa source, sa licence et ses obligations.

## 1. Carte de Casablanca (fournie par le propriétaire du projet)

| | |
|---|---|
| Dossier | `Gen-map_export/` (originaux non modifiés) ; copies importées : `GTA_CASABLANCA/Assets/_Project/Art/Environment/Casablanca_Map/Tiles/` |
| Générateur | gen-map, version « run33 · 82b9819 », preset A — https://github.com/charliesome/gen-map |
| Contenu | 64 tuiles GLB (glTF 2.0 binaire, textures PNG intégrées), `features.json` par tuile, instances d'arbres, heightmaps 16 bits, `scene_manifest.json` |
| Emprise | 16 × 16 km centrés sur 33.5624 N, 7.59114 W ; secteurs de 2 km ; projection Transverse Mercator locale |
| Date des données OSM | 2026-12-13 (Overpass API) |

### Données OpenStreetMap — ODbL 1.0
- Attribution obligatoire : **« © contributeurs OpenStreetMap »**, licence ODbL 1.0
  (https://www.openstreetmap.org/copyright · https://opendatacommons.org/licenses/odbl/1-0/).
- Les modèles 3D générés sont des *Produced Works* : publiables (dans le jeu) avec l'attribution ci-dessus.
  L'attribution figure dans le menu principal et dans `WorldSectorGrid.attribution` (écran de crédits à venir).
- `features.json`, les *extras* glTF et les identifiants/tags OSM sont du **contenu de base de données** : s'ils sont
  partagés en tant que données (ex. dépôt public), ils restent sous ODbL (attribution + partage à l'identique).
  Le dépôt GitHub est actuellement **privé**.

### Élévation — Copernicus DEM GLO-30
- « Contains modified Copernicus data (2021), Copernicus DEM GLO-30 © DLR e.V. 2010-2014 and © Airbus Defence and Space
  GmbH 2014-2018 provided under COPERNICUS by the European Union and ESA; all rights reserved. »
- Le champ `asset.copyright` des GLB mentionne aussi « Terrain Tiles (AWS Open Data, Mapzen Joerd) » :
  attribution correspondante : https://github.com/tilezen/joerd/blob/master/docs/attribution.md
- Usage : non destiné à la navigation, à l'arpentage ou à l'ingénierie (fourni « en l'état »).

Texte complet d'origine : [`Gen-map_export/LICENSE_CREDITS.txt`](Gen-map_export/LICENSE_CREDITS.txt).

## 1 bis. Textures photo CC0 — ambientCG

Licence **CC0 1.0** (domaine public, aucune attribution obligatoire) — https://ambientcg.com (téléchargées le 2026-12-16,
résolution 1K JPG ; seules les cartes Color, NormalGL, Roughness et AmbientOcclusion sont conservées).

| Asset ambientCG | Usage | Dossier |
|---|---|---|
| Asphalt031 | routes | `Art/City/Textures/CC0/Asphalt031` |
| Concrete034 | trottoirs, bordures, toits, quais, façades modernes | `…/Concrete034` |
| PaintedPlaster017 | base des façades (enduit blanc), remparts | `…/PaintedPlaster017` |
| PavingStones138 | ruelles de la médina, places, esplanades | `…/PavingStones138` |
| Ground054 | plage, campagne lointaine | `…/Ground054` |
| Grass004 | parcs, jardins, terre-pleins | `…/Grass004` |
| RoofingTiles006 | (réserve : toits de tuiles) | `…/RoofingTiles006` |

## 1 ter. Modèles générés par IA — Meshy (CC BY 4.0)

Générés le 2026-12-17 et le 2026-12-19 sur meshy.ai (compte du propriétaire du projet, offre gratuite). Licence **CC BY 4.0** :
usage commercial autorisé **avec attribution** (« Generated with Meshy — https://www.meshy.ai »), à reprendre dans les
crédits du jeu.

| Fichier source | Contenu | Chaîne | Utilisé par |
|---|---|---|---|
| `Tools/Meshy/hero.glb` | protagoniste v5, bras écartés (98k → 40k triangles, texture 2K PBR) | image Nano Banana → Meshy 6 Lite → texture par image | `Art/Characters/Protagonist/` via `rig_meshy_character.py` |
| `Tools/Meshy/protagonist.glb` | protagoniste v4 (88k triangles), **remplacé**, gardé comme source | image Nano Banana (planche en référence) → Meshy 6 Lite → texture par prompt texte | (n'est plus dans le jeu ; `rig_meshy_protagonist.py`) |
| `Tools/Meshy/ped_djellaba.glb` | homme en djellaba rayée (100k → 14k triangles) | image Nano Banana → Meshy 6 Lite → texture par image | `Pedestrians/Ped_M1` via `rig_meshy_character.py` |
| `Tools/Meshy/ped_hijab.glb` | femme en hijab et long manteau (150k → 14k) | idem | `Pedestrians/Ped_M2`, idem |
| `Tools/Meshy/ped_denim.glb` | jeune femme en veste en jean (130k → 14k) | idem | `Pedestrians/Ped_M3`, idem |
| `Tools/Meshy/taxi.glb` | petit taxi rouge (110k → 6k triangles) | image Nano Banana → Meshy 6 Lite → texture par image | `Art/Vehicles/Taxi/` via `import_meshy_taxi.py` |

Marques : la planche de référence montre des baskets d'une marque existante ; les images générées les recopiaient.
La v4 avait donc été peinte à partir d'un texte seul. La v5 est texturée d'après une image générée sans logo ; vérifiée en
gros plan des deux côtés de la chaussure : le motif latéral est une forme abstraite, aucun logo de marque. Le taxi n'a ni logo ni inscription.

## 2. Packages Unity (Unity Package Manager, registre officiel Unity)

| Package | Version | Licence |
|---|---|---|
| Universal RP | 17.6.0 | Unity Companion License |
| Input System | 1.20.1 | Unity Companion License |
| Cinemachine | 3.1.8 | Unity Companion License |
| AI Navigation | 2.0.17 | Unity Companion License |
| Addressables | 5.0.0 | Unity Companion License |
| Test Framework | 1.8.0 | Unity Companion License |
| glTFast (`com.unity.cloud.gltfast`) | 6.22.0 | Apache 2.0 |
| Pipeline (`com.unity.pipeline`, outillage CLI) | 1.1.0 | Unity Companion License |

## 3. Assets créés pour le projet

| Asset | Auteur | Licence |
|---|---|---|
| `Art/Materials/MapOverrides/OSM_Water.mat` | créé par script (`MapSectorImporter`) | propriété du projet |
| `Art/Characters/Protagonist/Protagonist.fbx` + `Textures/` (v5) | maillage et texture **Meshy (CC BY 4.0)**, rig et animations du projet (`rig_meshy_character.py`, `build_protagonist.py`) | CC BY 4.0 — attribution Meshy |
| `Art/Characters/Pedestrians/Ped_M1..M3.fbx` + `Textures/` | **Meshy (CC BY 4.0)** ; modifiés : décimation, rig, animations, tenues recolorées B, C, D (`rig_meshy_character.py`) | CC BY 4.0 — attribution Meshy |
| `Art/Vehicles/Civilian/*.fbx` (citadine, berline, grand taxi, SUV, fourgon, bus, police sans insigne officiel) | générés par `Tools/Blender/build_vehicles.py`, formes génériques sans marque | propriété du projet |
| `Art/Characters/Pedestrians/Ped_0..13.fbx` | générés par `build_protagonist.py` (variantes `build_pedestrians.js`) | propriété du projet |
| `Art/Vehicles/Taxi/Taxi.fbx` + `Textures/` | **Meshy (CC BY 4.0)**, roues séparées et décimé par `import_meshy_taxi.py` | CC BY 4.0 — attribution Meshy |
| `Art/Vehicles/Civilian/{Lynx,Vortex,Hyper}.fbx` (supercars) | modélisées par `Tools/Blender/build_wedges.py` et `build_hyper.py`, inspirées de photos de supercars existantes, sans logo ni nom de marque | propriété du projet |
| `Art/City/Props/*.fbx` (palmier, lampadaire, ficus, fontaine, conteneur, banc, **mosquée**) | générés par `Tools/Blender/build_city_props.py` | propriété du projet (mosquée : création originale, non copie d'un édifice existant) |
| `Art/City/Textures/Facades/*.png` (atlas de façades, silhouette) | générés par `FacadeTextureGenerator` sur les photos CC0 ci-dessus | propriété du projet |
| `Art/Shaders/*`, `Art/Sky/*` (shaders, textures de bruit), `Resources/UI/*.png` | générés par `WeatheredSetup`, `LookSetup`, `UiSprites` | propriété du projet |
| `Art/Sky/SkyCycle.exr`, `SkyCycle.json` (panoramas HDR) | calculés par `Tools/Blender/build_sky_hdri.py` (ciel physique de Blender, aucune photo) | propriété du projet |
| `Art/Props/Interiors/*` (trois logements meublés, textures, tapis, tableau) | modélisés et peints par `Tools/Blender/build_interiors.py` | propriété du projet |
| `Art/Props/Luggage/*` (valise, trois cuirs) | modélisée par `Tools/Blender/build_suitcase.py` | propriété du projet |
| `Art/City/Textures/CityOcclusion.png` | calculée par `CityOcclusionBaker` à partir du plan de la ville | propriété du projet |
| `Art/UI/MenuPhoto.jpg` | capture du jeu (taxi : Meshy, CC BY 4.0) | propriété du projet — attribution Meshy pour le taxi |
| `Resources/UI/Inter-*.ttf` | police **Inter**, copiée de l'installation de l'éditeur Unity | SIL Open Font License 1.1 (`Inter-LICENSE.txt`) |
| Ville (plan, bâtiments, routes) | générée par `CityLayoutGenerator` | propriété du projet — ville fictive, aucune enseigne ni marque réelle |
| `Docs/Reference/protagonist_reference.webp` | planche fournie par le propriétaire du projet (référence visuelle uniquement, non incluse dans le jeu) | voir note ci-dessous |
| `Tools/Blender/output/Protagonist.blend` | source Blender du personnage | propriété du projet |
| `Animations/Protagonist.controller`, `Prefabs/Characters/Player.prefab` | générés par `PlayerSetup` | propriété du projet |
| Scènes, scripts, réglages | projet Taxi Rouge : Casablanca | propriété du projet |
| Police `LegacyRuntime.ttf` (menu) | ressource intégrée à Unity | licence de l'éditeur Unity |

## 4. Marques

La planche de référence montre des baskets d'une marque existante (logos déposés). Le modèle du jeu reprend seulement
l'idée d'une high-top noir et blanc : **aucun logo, nom ou motif de marque** n'est reproduit. Le palmier brodé est un
dessin original généré par le script. Ne pas ajouter de logos de marques réelles aux assets du jeu.

## 5. Aucun autre asset externe

Seuls tiers : les textures CC0 d'ambientCG et les deux modèles Meshy CC BY 4.0 ci-dessus. Aucun asset d'un jeu existant n'est utilisé.


## Sons et images du launcher

| Élément | Source | Licence |
|---|---|---|
| Sons (moteur, klaxon, chocs, ambiance, caisse) | synthétisés par code (`ProceduralAudio.cs`) | propriété du projet |
| Logo | rendu Blender (`Tools/Blender/render_logo.py`), police par défaut de Blender (DejaVu/Bfont, libre) | propriété du projet |
| Jaquette, bannière | captures du jeu + logo | propriété du projet |
