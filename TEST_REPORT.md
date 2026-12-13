# Rapport de tests — fondations (2026-12-13)

## Environnement
| | |
|---|---|
| OS | Windows 11 Pro 10.0.22621 |
| CPU / RAM | Intel Core i5-1245U (10 cœurs / 12 threads) · 7,8 Go |
| GPU | Intel Iris Xe (intégré, mémoire partagée) — **sous le minimum visé pour le jeu final** |
| Disques | C: ~9,5 Go libres après import · D: 238 Go libres |
| Outils | Unity 6000.6.8f1 · Unity CLI 1.0.0-beta.16 (1.3.0 disponible) · Git 2.55 · Git LFS 3.7.1 · Blender 5.2 · Visual Studio 18 · gh (connecté) |
| Absents | Unity 6.3 LTS (non installé, choix : rester en 6.6), Python, GPU dédié |

## Carte fournie — inspection
- 64 GLB dans `Gen-map_export/Meshes_GLB` : en-tête glTF v2 et longueur déclarée vérifiés pour **les 64 fichiers → aucun corrompu**.
- 1,8 Go au total ; textures PNG intégrées (128-256 px), 16+ matériaux PBR `OSM_*`, couleurs de sommets, arbres en meshes.
- Coordonnées : mètres, origine commune → les tuiles s'emboîtent sans transformation.
- Compléments : `features.json` (bâtiments/routes OSM), instances d'arbres, heightmaps 16 bits + splatmaps, manifeste, licences.
- Aucune donnée complémentaire n'a été nécessaire ni téléchargée.

## Vérifications effectuées
| # | Vérification | Résultat | Preuve |
|---|---|---|---|
| 1 | Création du projet (template URP) | ✅ | `unity projects create` success |
| 2 | Packages (AI Nav, Addressables, Test Framework, glTFast + URP, Input, Cinemachine) | ✅ | `Packages/manifest.json` |
| 3 | Compilation | ✅ 0 erreur, 0 warning | `console status` : compilationFailed=false |
| 4 | Setup (layers, tags, physique, qualité, player, scènes, build list) | ✅ | sortie de `ProjectSetup.RunAll()` |
| 5 | Import de 6 tuiles | ✅ ~4,1 M triangles, 73 MeshColliders | sortie de `ImportSector` |
| 6 | Orientation (océan au nord, Hassan II au NO) | ✅ rotation 180° auto-détectée | bornes des renderers d'eau |
| 7 | Rendu Casablanca_Map (Game view) | ✅ | `Docs/Screenshots/casablanca_downtown_hassan2.png` |
| 8 | Tests EditMode | ✅ **12/12** | `GTA_CASABLANCA/Logs/editmode_tests.json` (local) |
| 9 | Streaming Play Mode : chargement Addressables | ✅ X2_Y5 + X3_Y4 chargés en 1,4 s | journal `[WorldStreamer]` |
| 10 | Streaming : déplacement 4 km → 3 chargés, 1 déchargé | ✅ conforme au calcul | journal + liste des scènes |
| 11 | Colliders en jeu (raycasts) | ✅ toits (Building) et terrain (Terrain) | sortie raycast |
| 12 | Flux Bootstrap → MainMenu, services | ✅ sans warning | `Docs/Screenshots/mainmenu.png` |
| 13 | Projet rouvrable / éditeur stable après modifications | ✅ | éditeur resté `ready` |

## Problèmes rencontrés et corrections
- **Rendu rouge** sur la capture « camera » : artefact de l'outil de capture (rendu HDR), la Game view réelle est correcte.
- **Eau cyan uni** (matériau gen-map) : remplacée via `MapOverrides/OSM_Water.mat`.
- **API obsolète** `Physics.autoSyncTransforms` : supprimée.
- Requêtes CLI renvoyant HTTP 400 pendant les rechargements de domaine : commandes relancées après `status --until-ready`.

## Limites connues (honnêtes)
- **Qualité visuelle : niveau « maquette », pas GTA IV.** Bâtiments extrudés, textures 128 px, sol herbe générique partout.
  La phase 2 de la roadmap traite ce point.
- Bâtiments fusionnés par tuile → pas de LOD par bâtiment pour l'instant.
- Performances non mesurées de façon formelle ; GPU intégré, 7,8 Go de RAM : prévoir un PC plus puissant pour la production.
- Aucun build exécutable produit (non demandé à ce stade) ; les bundles Addressables seront générés au premier build.
- Systèmes joueur/véhicules/PNJ/police/missions : contrats seulement (volontaire).
- Unity 6.6 au lieu de 6.3 LTS (choix explicite).
