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

---

# Ajout : personnage jouable (2026-12-13)

| # | Vérification | Résultat | Preuve |
|---|---|---|---|
| 14 | Génération Blender (headless) | ✅ 20 412 triangles, 21 os, 5 actions | sortie `PROTAGONIST_DONE`, aperçus `Docs/Screenshots/protagonist_*` |
| 15 | Import Unity | ✅ avatar Humanoid valide (19 os mappés, clavicules optionnelles non utilisées), 5 clips, 10 matériaux URP Lit | requête `script eval` |
| 16 | Compilation | ✅ 0 erreur | `console status` |
| 17 | Tests PlayMode (Player_Test) | ✅ **4/4** : avatar, marche 1,7 m/s puis course 5,2 m/s, saut ≈ 1,1 m + état Jump + atterrissage, distance caméra | `unity command test run --mode playmode` |
| 18 | Casablanca_Map en Play Mode, secteurs NON préouverts | ✅ spawn Place Mohammed V, attente du streaming (X2_Y5, X2_Y6, X3_Y4), joueur posé au sol, marche ~75 m jusqu'à un mur (collision bâtiment) | requêtes + `Docs/Screenshots/player_downtown.png` |

Limites : style simplifié (pas réaliste) ; skinning rigide par pièce (petites coutures visibles aux genoux/coudes) ;
pas d'IK des pieds ; caméra en orbite libre (pas de recentrage automatique derrière le joueur) ; contrôles manette
non testés physiquement (liaisons présentes dans InputSystem_Actions).

---

# Ajout : personnage v2 (2026-12-14)

| # | Vérification | Résultat | Preuve |
|---|---|---|---|
| 19 | Génération Blender v2 | ✅ 43 856 triangles, 51 os, ≤ 3 influences/sommet, 17 matériaux, 5 actions | sortie `PROTAGONIST_DONE` + aperçus `Docs/Screenshots/protagonist_v2_*` |
| 20 | Revue visuelle Blender (4 itérations) | ✅ corrigés : détails de veste qui flottaient en course, z-fighting barbe/panneau, yeux saillants, pouce perpendiculaire | rendus face/main/course |
| 21 | Avatar Unity | ✅ valide, **51 os mappés** (doigts + clavicules) après correction du mapping mémorisé | requête `script eval` |
| 22 | Tests EditMode | ✅ 12/12 | `unity command test run --mode editor` |
| 23 | Tests PlayMode | ✅ **7/7** : avatar, doigts, marche/course, saut, distance caméra, recentrage caméra (cap fixe vers l'est), IK des pieds sur rampe 15° | `TestResults.xml` / journal éditeur |
| 24 | IK en jeu (rampe) | ✅ bassin -6,5 cm, deux pieds posés, poids 1 | requête + `Docs/Screenshots/player_v2_ramp_ik.png` |
| 25 | Casablanca_Map | ✅ spawn Place Mohammed V, sol trouvé après streaming | `Docs/Screenshots/player_v2_downtown_portrait.png` |

Problème trouvé et corrigé : le premier test de recentrage était mal conçu (« droite » relative à la caméra fait tourner
le joueur avec elle) ; ajout de `MoveWorldOverride` et test sur un cap monde fixe.
Limites : pas de textures (couleurs unies), mains encore simplifiées (paume en volume lisse), pas d'expressions faciales,
IK désactivée en course rapide (choix volontaire pour éviter les à-coups).

---

# Ajout : personnage v3 d'après la planche de référence (2026-12-15)

| # | Vérification | Résultat | Preuve |
|---|---|---|---|
| 26 | Génération Blender v3 | ✅ 80 962 triangles, 51 os, ≤ 3 influences, 20 matériaux, 5 actions | `PROTAGONIST_DONE` |
| 27 | Comparaison à la planche (face, profil, dos, visage, chaussures, course) — 4 itérations | ✅ corrigés : dégradé qui couvrait le visage (bug : découpes évaluées en mètres au lieu des coordonnées de la sphère), palmier du dos enfoui, tronc en pointillés, chaussures cubiques, lacets flottants, yeux saillants | `Docs/Screenshots/protagonist_v3_*` |
| 28 | Avatar Unity | ✅ valide, 51 os mappés, 80 866 triangles importés | requête `script eval` |
| 29 | Tests PlayMode | ✅ **7/7** | journal éditeur |
| 30 | Rendu en jeu (URP) | ✅ face et dos (palmier visible) | `Docs/Screenshots/player_v3_front.png`, `player_v3_back.png` |

Écarts assumés avec la planche : pas de logos sur les baskets (marque déposée), pas de textures (tissu, peau) ni de
cheveux photoréalistes, visage stylisé. 81k triangles : à réduire avec un LOD pour les PNJ.

---

# Ajout : ville fictive v1 (2026-12-16)

| # | Vérification | Résultat | Preuve |
|---|---|---|---|
| 31 | Textures CC0 ambientCG (7) | ✅ archives ZIP valides, seules les images extraites (pas de .blend/.usdc) | contenu des archives listé |
| 32 | Props Blender (7) | ✅ 84 à 2 676 triangles, rendus vérifiés | planche de contrôle |
| 33 | Tests EditMode | ✅ **18/18** dont 6 sur la ville : déterminisme, tous les quartiers, **aucun chevauchement de routes**, **aucun bâtiment sur une route ni superposé**, spawn sur la terre, portes de la médina dégagées | `unity command test run` |
| 34 | Bugs trouvés par ces tests et corrigés | ✅ 74 bâtiments sur le boulevard x = −520 (quadrillage ignorant un boulevard traversant) ; socle des tours jumelles chevauchant les tours | tests rouges puis verts |
| 35 | Build City | ✅ 36 secteurs, City_Main, 22 matériaux, 4 atlas | sortie de `CitySetup.BuildAll` |
| 36 | Play Mode City_Main | ✅ streaming de 11 secteurs autour du spawn, joueur posé sur le trottoir de la place, aucune erreur | journal `[WorldStreamer]` |
| 37 | Visite (place, médina, Corniche/mosquée, affaires, populaire, vue aérienne) | ✅ | `Docs/Screenshots/city_*.png` |
| 38 | Saccades de streaming | ⚠️ amélioré : 160 ms – 2,3 s → 48 – 150 ms (pic 300 ms) par secteur, mesuré dans l'éditeur | `CitySector.LastStats` |

Limites : façades répétitives (4 tuiles par style), routes uniquement droites, pas de feux/panneaux, eau sans vagues,
mosquée et props simples ; performances non mesurées en build autonome ; quelques saccades de 50 à 300 ms au chargement d'un secteur.

---

# Ajout : protagoniste et taxi Meshy (2026-12-17/18)

| # | Vérification | Résultat | Preuve |
|---|---|---|---|
| 39 | Pistes de génération IA | Unity AI Generators : plugin installé (CLI 1.3.0) mais `NO_SUBSCRIPTION` + conditions non acceptées ; Meshy API : refusée sur l'offre gratuite (402, aucun crédit débité) ; **Meshy site web** (navigateur intégré) : OK | sorties `unity ai doctor`, `meshy` |
| 40 | Coût Meshy | taxi 23 crédits, personnage 26 crédits (deux images de 3, modèle 10, texture 10) ; solde 101 | compteur du site |
| 41 | Logos | 1re et 2e image avec logos de baskets → texture repeinte par prompt texte : baskets neutres | captures |
| 42 | Rig (4 itérations) | corrigés : mains détectées sur les poches, inversion du skinning explosive, mains collées aux cuisses (masque peau/tissu), facettes de jonction (257 coupées) | `Docs/Screenshots/meshy_protagonist_rig_poses.png` |
| 43 | Avatar Unity | valide, 51 os mappés, pose de référence T | `ProtagonistAssetSetup.Configure` |
| 44 | Tests | EditMode **18/18**, PlayMode **7/7** | journal éditeur |
| 45 | Ville | 6k triangles par taxi, ~490 garés ; secteur centre 0,67 M triangles (contre 1,37 M à 12k et 3× plus de taxis) | `CitySetup.BuildAll` |

Limites : mains sans doigts animés (doigts soudés par Meshy), dos du hoodie sans palmier (texture Meshy), légère
brillance des vêtements, taxis non conduisibles (décor), attribution CC BY à afficher dans les crédits du jeu.

---

# Ajout : voitures conduisibles (2026-12-18)

| # | Vérification | Résultat | Preuve |
|---|---|---|---|
| 46 | Compilation | ✅ 0 erreur | `console status` |
| 47 | Essai scripté Vehicle_Test | ✅ montée, 5 s d'accélération, freinage, marche arrière, virage 93°, descente au sol à côté | `script eval` |
| 48 | Réglage | ⚠️→✅ vitesse plafonnée à 14 m/s (résistance au roulement trop forte) → 27 m/s en 6 s ; le prefab gardait les anciennes valeurs sérialisées (reconstruit) | tests |
| 49 | Caméra | ⚠️→✅ retard de 12 m à haute vitesse → amortissement de suivi réduit en conduite | test `Camera_FollowsTheCar` |
| 50 | Orientation du modèle | ⚠️→✅ taxi monté à l'envers (la voiture « reculait » visuellement) → modèle tourné de 180° dans le prefab | capture `drive_city.png` |
| 51 | Tests | ✅ EditMode **18/18**, PlayMode **12/12** (montée/accélération/freinage/descente/remise au repos, virage + marche arrière, frein à main, caméra, mur sans traversée) | journal éditeur |
| 52 | Ville | ✅ 155 voitures dans les secteurs chargés au spawn ; un taxi garé pris en main, 0→27 m/s en 6 s dans les rues, rattaché à City_Main | `script eval` |

Limites : roues non séparées (pas de rotation/braquage visuels), pas de son, pas de dégâts, pas de sortie en marche
rapide, voitures garées immobiles quand on les percute (cinématiques), pas encore de trafic.

---

# Ajout : trafic IA (2026-12-18)

| # | Vérification | Résultat | Preuve |
|---|---|---|---|
| 53 | Réseau de voies (EditMode) | ✅ 3/3 : lanes et nœuds, voies à l'écart du terre-plein et du stationnement, **aucune trajectoire de carrefour dans un bâtiment** | `TrafficNetworkTests` |
| 54 | Lenteur d'un test | ⚠️→✅ 9 825 bâtiments × chaque point = test de plus de 10 min qui bloquait l'éditeur → filtrage par carrefour (0,4 s) | journal |
| 55 | Référence de config | ⚠️→✅ champ vide dans la scène (affectation par SerializedObject non enregistrée) → champ public affecté directement | scène City_Main |
| 56 | Observation en jeu (1 min) | ✅ 31-32 voitures, ~8 m/s de moyenne, quelques-unes en attente aux carrefours, aucune dans un bâtiment, aucune erreur | `script eval` |
| 57 | Tests PlayMode | ✅ **14/14** dont trafic (densité, mouvement, bâtiments) et vol de voiture | journal éditeur |

Limites : toutes les voitures IA sont des taxis rouges, pas de feux ni de priorité à droite (réservation simple), pas de
changement de voie ni de dépassement, une épave reste où elle s'arrête, pas encore de piétons.

---

# Ajout : piétons (2026-12-18)

| # | Vérification | Résultat | Preuve |
|---|---|---|---|
| 58 | Variantes Blender | ✅ 6 passants, 17,9k à 22,3k triangles, 51 os, avatars Humanoid valides | sortie `build_pedestrians.js`, import |
| 59 | Réseau de trottoirs (EditMode) | ✅ 2/2 : >400 boucles, aucun point dans un bâtiment ni sur la chaussée ; >500 traversées, toutes vers un autre îlot sans traverser de bâtiment | `SidewalkNetworkTests` |
| 60 | Observation en jeu (1 min) | ✅ 40 passants, 32-37 en marche, jusqu'à 4 en traversée, aucun dans un bâtiment, aucune erreur | `script eval` |
| 61 | Tests PlayMode | ✅ **16/16** dont piétons : foule, marche, hors bâtiments ; fuite devant une voiture à 15 m/s ; renversé par une voiture à 12 m/s | journal éditeur |

Limites : pas de ragdoll (le corps bascule d'un bloc), uniquement des jeunes hommes en hoodie, pas de piétons dans
la médina ni sur la Corniche, chevauchements possibles quand deux passants se croisent de près.

---

# Ajout : titre public (2026-12-18)

| # | Vérification | Résultat | Preuve |
|---|---|---|---|
| 62 | Renommage | ✅ productName « Taxi Rouge : Casablanca », identifiant com.taxirouge.casablanca, titre et crédits du menu (Meshy CC BY 4.0, ambientCG CC0) | capture `Docs/Screenshots/menu_title.png` |

Note : le changement de productName déplace le dossier persistentDataPath (et TestResults.xml) vers LocalLow/Taxi Rouge/Taxi Rouge _ Casablanca.

---

# Ajout : interface et courses de taxi (2026-12-18)

| # | Vérification | Résultat | Preuve |
|---|---|---|---|
| 63 | Course complète en jeu | ✅ client appelé au Centre-ville, pris en charge, déposé au Quartier des affaires, payé 86 DH (200 → 286 DH), client suivant appelé | `script eval` + captures |
| 64 | Interface | ✅ argent, objectif, chrono, mini-carte orientée avec repère, quartier, vitesse ; repère jaune visible dans la rue | `hud_taxi.png`, `taxi_pickup.png` |
| 65 | Tests EditMode | ✅ 25/25 (tarifs, nom de quartier pour chaque îlot) | journal |
| 66 | Tests PlayMode | ✅ 18/18 (course payée + HUD, annulation après 15 s hors du taxi) | journal |

Correction : le test de renversement de piéton visait en ligne droite et pouvait manquer un passant en marche ;
la voiture de test le suit désormais. Limites : pas de GPS sur la route (seulement un point sur la mini-carte),
le client « monte » sans animation, repère en cylindre translucide (signal de jeu), tests qui remettent l'argent à 200 DH.

---

# Ajout : démo 0.1.0 (2026-12-18)

| # | Vérification | Résultat | Preuve |
|---|---|---|---|
| 67 | Tests PlayMode | ✅ **21/21** (dont pause, son du moteur et ambiance, menu Jouer/Crédits/Quitter) | journal éditeur |
| 68 | Build Windows 64 bits | ✅ Addressables + joueur, 0 erreur, 835 Mo | BuildReport |
| 69 | Exe lancé (`-autoplay`) | ✅ ville chargée, joueur au sol, 187 voitures (garées + trafic), HUD correct, 34-37 i/s sur le portable de dev, aucune exception | Player.log, capture |
| 70 | Zip testé comme un joueur | ❌ **contrôle erroné** : le fichier (874 680 320 octets) était un tar renommé en .zip, relu avec le même `tar` ; voir #71 | `file` |

Limites : 34-37 images/s sur le portable de développement (à vérifier sur d'autres machines) ; premier chargement de la ville de quelques secondes.

---

# Correction du zip et GPS (2026-12-19)

| # | Vérification | Résultat | Preuve |
|---|---|---|---|
| 71 | Archive 0.1.0 | ✅ release remplacée par un vrai zip (671 338 550 octets) : 262 fichiers, 874 455 144 octets décompressés, comme le build ; `TaxiRouge.exe` à la racine | sommaire du zip lu à distance |
| 72 | `Tools/Release/make_zip.ps1` | ✅ compression de l'Explorateur Windows ; contrôle indépendant .NET : signature PK, 262 fichiers, SHA-256 identiques | sortie du script |
| 73 | GPS en jeu | ✅ client à 353 m par la route (230 m à vol d'oiseau), destination à 853 m (665 m) ; ligne visible, aucune erreur | `gps_route.png` |
| 74 | Tests EditMode | ✅ 27/27 (60 trajets : toujours sur la chaussée, longueur exacte, distance qui diminue) | journal |
| 75 | Tests PlayMode | ✅ 20/21 sur la série complète, puis les 3 tests de démo relancés après correction du test du son (il n'attendait pas le chargement des voitures) | journal |

Correction : les scènes Player_Test et Vehicle_Test avaient été retirées de la liste du projet pour le build 0.1.0, ce qui
cassait 12 tests PlayMode. Elles sont remises ; `GTA/Release/Build Windows Demo` choisit lui-même les scènes publiques
(commande compilée, pas encore exécutée).

---

# Variété des voitures et des passants (2026-12-24)

| # | Vérification | Résultat | Preuve |
|---|---|---|---|
| 76 | Héros v5 (Meshy) en jeu | ✅ avatar valide, 51 os ; ❌ puis corrigé : il était tout blanc (matériau non relié), vu à la capture alors que les tests passaient ; un test le contrôle maintenant | `meshy_people_street.png` |
| 77 | Passants | ✅ 26 prefabs (14 Blender + 12 tenues Meshy), les 3 modèles Meshy vus en jeu | captures |
| 78 | Conduite des 7 modèles de voitures | ✅ hauteur sur roues, accélération, virage. Premier échec dû au test : il mesurait depuis le point d'apparition, 0,1 m au-dessus de la route | `VarietyPlayTests` |
| 79 | Son | ❌ puis corrigé : dans l'éditeur, tous les sons étaient muets à partir de la deuxième partie (clips détruits gardés en cache) | `ProceduralAudio.cs`, deux parties de suite |
| 80 | Tests EditMode | ✅ 27/27 | journal |
| 81 | Tests PlayMode | ✅ 22/23 sur la série complète ; le 23e (piétons) a dépassé son délai parce que l'ordinateur s'est mis en veille (journal Windows), relancé seul : réussi | journal |
| 82 | Fluidité | ⚠️ 14 images/s dans l'éditeur, 400 à 600 Mo de mémoire libre ; pas comparable aux 34-37 de l'exe 0.1.0, à mesurer dans le build 0.2.0 | mesure sur 22 s |

Limites : personnages stylisés, pas photoréalistes ; les passants Blender sont plus simples que les Meshy et cela se voit de près ;
petites déchirures au bas des robes et manteaux en marche rapide ; pas de simulation de tissu.

---

# Version 0.2.0 (2026-12-28)

| # | Vérification | Résultat | Preuve |
|---|---|---|---|
| 83 | Build Windows 64 bits (`GTA/Release/Build Windows Demo`) | ✅ 0 erreur, 850 Mo | BuildReport |
| 84 | Exe lancé (`-autoplay`) | ✅ ville chargée, joueur au sol, héros texturé, aucune exception | Player.log, capture |
| 85 | Fluidité, même machine, l'un après l'autre | ✅ 0.2.0 : 40, 40, 40 images/s ; 0.1.0 : 44, 40, 40 (joueur immobile sur la grande place) | Player.log |
| 86 | Zip (`make_zip.ps1`, compression Windows) | ✅ 672 181 255 octets, signature PK, 262 fichiers, SHA-256 identiques au build | sortie du script |

Limites : mesure faite à l'arrêt, pas en conduisant ; une seule machine ; menu et courses non rejoués dans cet exe (testés dans l'éditeur).

## Police et étoiles de recherche — 28 décembre 2026 (éditeur, pas encore d'exe)

| # | Vérification | Résultat | Preuve |
|---|---|---|---|
| 87 | Tests EditMode (dont 4 sur les étoiles) | ✅ 31/31 | TestResults.xml |
| 88 | Tests PlayMode, suite complète (dont 3 sur la police) | ✅ 26/26 | TestResults.xml |
| 89 | Suspect garé, deux étoiles, deux endroits | ✅ arrêté en 10 à 20 s environ | mesures en jeu |
| 90 | Suspect qui roule | ✅ rattrapé quand il s'arrête ; semé à 80 km/h | mesures en jeu |

Deux suites précédentes ont échoué (3 tests, puis 1). Causes établies : la touche E tapée dans une autre fenêtre parvenait à Unity et sortait le
joueur de la voiture (entrées réelles coupées pendant les tests, `NoRealInput.cs`) ; deux tests lançaient une voiture en ligne droite sans vérifier le
passage (corrigés). L'échec isolé de `FootIK_OnRamp` n'est pas expliqué avec certitude ; il ne s'est pas reproduit.
Limites : aucune mesure de fluidité avec la police ; la conduite des voitures de police reste simple (demi-tours lents, marche arrière quand elles sont bloquées).

## Graphismes : usure, relief, rugosité, occlusion — 30 décembre 2026 (éditeur, pas encore d'exe)

| # | Vérification | Résultat | Preuve |
|---|---|---|---|
| 91 | Tests EditMode (dont bruit, relief, rugosité, occlusion, niveaux de qualité) | ✅ 38/38 | sortie de `test run` |
| 92 | Tests PlayMode, suite complète (dont reflets et interface) | ✅ 28/28 | TestResults.xml |
| 93 | Briques, fenêtres renfoncées, balcons, pieds de murs, valises, ruelle de la médina avec et sans occlusion | ✅ vus en jeu | captures |

Bug trouvé et corrigé : le format compact des maillages (`SetVertexBufferData`) laissait leurs dimensions à zéro, donc le sol et les immeubles
n'étaient plus dessinés. `RecalculateBounds` ajouté, et un test le surveille.
Limites : **ni build ni mesure de fluidité avec ces graphismes** (PC sur batterie) ; environ 10 millions de sommets pour les immeubles de toute la
ville, donc mémoire à surveiller ; la porte de la ruelle reste très sombre ; arbres et palmiers encore simplifiés.

## Distance d'affichage et chargement selon le regard — 31 décembre 2026 (éditeur)

| # | Vérification | Résultat | Preuve |
|---|---|---|---|
| 94 | Tests EditMode (dont niveaux de distance, cellules voulues devant, derrière, à côté) | ✅ 40/40 | sortie de `test run` |
| 95 | Tests PlayMode, suite complète (dont chargement et libération des cellules) | ✅ 29/29 | TestResults.xml |
| 96 | Immeubles en mémoire sur la grande place | ✅ Nul 23 Mo, Moyen 40 Mo, Bien 80 Mo, Épique 188 Mo (321 k, 550 k, 1,08 M et 2,54 M de sommets ; 10,3 M pour toute la ville) | mesure en jeu |
| 97 | Menu Options avec le réglage | ✅ | capture |

Limites : changement d'aspect des immeubles lointains pas encore observé en roulant vite.

## Exe de développement et fluidité — 31 décembre 2026 (non publié)

| # | Vérification | Résultat | Preuve |
|---|---|---|---|
| 98 | Build Windows | ✅ 0 erreur, 1 145 Mo (0.2.0 : 850 Mo) | BuildReport |
| 99 | Sept lancements `-autoplay`, aucune exception, joueur au sol | ✅ | journaux SMOKE |

Images par seconde (trois relevés de 10 s, le premier pendant le chargement ; plafond du jeu : 60) :

| Version | Qualité | Distance | Images/s | Mémoire allouée |
|---|---|---|---|---|
| 0.2.0, au début | — | — | 42, 38, 38 | non relevée |
| Nouvelle | Bas | Moyen | 53, 60, 60 | 660 Mo |
| Nouvelle | Moyen | Moyen | 44, 60, 60 | 695 Mo |
| Nouvelle | Ultra | Moyen | 57, 60, 56 | 733 Mo |
| Nouvelle | Moyen | Nul | 57, 60, 60 | 691 Mo |
| Nouvelle | Moyen | Épique | 54, 39, 40 | 1 212 Mo |
| 0.2.0, à la fin | — | — | 39, 28, 28 | non relevée |

La 0.2.0 est passée de 38 à 28 entre le début et la fin (PC sans doute plus chaud) : l'écart avec les nouvelles mesures est donc plutôt sous-estimé.
Limites : joueur immobile sur la grande place, une seule machine (Intel Iris Xe) ; ni conduite, ni police, ni médina ; menu et courses non rejoués dans cet exe.

## Partie jouée à l'écran dans l'exe, puis corrections (31 décembre 2026)

Le build précédent a été joué au clavier et à la souris : menus, pause, options, marche, course, conduite à 86 km/h, prise en charge d'un client,
étoiles, arrestation et amende fonctionnent, 0 erreur dans le journal. Deux défauts trouvés, corrigés pour la 0.3.0.

| # | Contrôle | Résultat | Preuve |
|---|---|---|---|
| 100 | Feuillage entre la caméra et le joueur | ✅ les feuilles s'ouvrent, l'arbre et son ombre restent entiers ailleurs | captures avant / après dans l'éditeur |
| 101 | Échap ferme les Crédits du menu principal | ✅ | `MainMenu_HasPlayCreditsQuit` |
| 102 | EditMode | ✅ 40 / 40 | Test Runner |
| 103 | PlayMode | ✅ 28 / 29 au passage complet ; le 29e (Échap) échouait à cause du test, qui passe une fois corrigé (code du jeu inchangé entre les deux) | Test Runner |

Limite : le feuillage n'a pas de test automatique, il est vérifié sur captures.

### Exe 0.3.0 joué à l'écran (31 décembre 2026)

| # | Contrôle | Résultat | Preuve |
|---|---|---|---|
| 104 | Build Windows 0.3.0 | ✅ 0 erreur, 1 064 Mo | BuildReport |
| 105 | Menu « Démo 0.3.0 », Crédits ouverts puis fermés avec Échap | ✅ | captures |
| 106 | Taxi arrêté contre un arbre : voiture et rue visibles à travers les feuilles | ✅ | captures |
| 107 | Marche, course, vol d'un taxi, appel d'un client, conduite à 52 km/h, étoiles, arrestation, amende de 60 DH | ✅ | captures |
| 108 | Pause, retour au menu, Quitter | ✅ 0 erreur dans le journal | captures, journal |

Restent à voir : la caméra peut entrer dans un bus arrêté juste derrière la voiture (vu une fois). Non joués : course menée jusqu'au bout, semer la police,
médina. Images par seconde non remesurées sur ce build.

### Ciel HDRI et cycle jour-nuit (1er janvier 2027)

| # | Contrôle | Résultat | Preuve |
|---|---|---|---|
| 109 | 14 panoramas HDR calculés par Blender, importés en 16 bits | ✅ | `Panoramas_OneHdrSlicePerKey` |
| 110 | Soleil : levé à l'est, au sud à midi, couché à l'ouest ; aucun saut de lumière sur 24 h | ✅ | `SkyCycleTests` |
| 111 | Lumière ambiante égale à celle du ciel affiché ; au couchant elle vient de l'ouest | ✅ | `Ambient_IsTheSkysOwnLight` |
| 112 | En jeu : soleil, ambiance, brume et reflets suivent l'heure ; même heure, même lumière | ✅ | `Everything_FollowsTheSky` |
| 113 | Lampadaires, fenêtres, phares, lune, étoiles ; personnages éclairés par les lampadaires | ✅ | captures 12 h 30, 17 h 36, 20 h 30, 21 h, 23 h 30 |
| 114 | EditMode | ✅ 44 / 44 | Test Runner |
| 115 | PlayMode | ✅ 30 / 30 | Test Runner |

Limites : les lampadaires ne font pas d'ombres ; les phares du taxi éclairent la route mais leur verre ne brille pas ; l'heure n'est pas sauvegardée.

Fluidité, exe local non publié (1 180 Mo), 2880 × 1827, distance Moyen, joueur immobile sur la grande place. Trois relevés de 10 s, le premier pendant le chargement :

| Version | Qualité | Heure | Images/s |
|---|---|---|---|
| 0.3.0, au début | Moyen | fixe | 15, 19, 19 |
| Jour-nuit | Moyen | 15 h | 11, 17, 20 |
| Jour-nuit | Moyen | 22 h | 11, 24, 24 |
| Jour-nuit | Bas | 22 h | 44, 49, 49 |
| Jour-nuit | Ultra | 22 h | 10, 19, 17 |
| 0.3.0, à la fin | Moyen | fixe | 24, 24, 24 |
| Seconde série, 0.3.0 puis jour-nuit | Moyen | fixe / 15 h | 31, 30, 27 / 17, 25, 25 |

Cause de l'écart avec les 60 images/s de la veille : la **définition**. La veille, les exe tournaient en 1280 × 720 ; ici en 2880 × 1827 (5,7 fois plus
de pixels). Remesuré après avoir fermé Caméra, Edge et Teams, qualité Moyen, distance Moyen :

| Version | Heure | 2880 × 1827 | 1280 × 720 |
|---|---|---|---|
| 0.3.0 | fixe | 31, 32, 32 puis 31, 31, 29 | 57, 60, 60 |
| Jour-nuit | 15 h | 24, 32, 32 puis 20, 28, 27 | 46, 60, 60 |
| Jour-nuit | 22 h | 26, 36, 35 | 46, 60, 60 |

✅ Le jour-nuit tourne comme la 0.3.0 (60 est le plafond du jeu, un petit écart en 1280 × 720 ne se verrait pas). ⚠️ Sur un écran très défini, les deux
versions restent vers 30 images/s en Moyen : il manque un réglage de définition dans les Options.

### Réglage « Définition » (1er janvier 2027)

Options → Définition : 720p, 900p, 1080p (par défaut) ou Écran. Exe local non publié, fenêtre de 2880 × 1827, distance Moyen, joueur immobile :

| Qualité | Définition | Ville dessinée en | Images/s (trois relevés de 10 s, le premier pendant le chargement) |
|---|---|---|---|
| Moyen | Écran (comme avant) | 2880 × 1827 | 24, 32, 31 |
| Moyen | 1080p, par défaut | 1702 × 1080 | 36, 49, 49 |
| Moyen, 22 h | 1080p | 1702 × 1080 | 44, 49, 49 |
| Moyen | 900p | 1419 × 900 | 40, 57, 53 |
| Moyen | 720p | 1135 × 720 | 43, 60, 60 |
| Bas | 1080p | 1362 × 864 | 54, 60, 60 |

| # | Contrôle | Résultat | Preuve |
|---|---|---|---|
| 116 | La définition limite les lignes dessinées dans les trois qualités, jamais plus que la fenêtre | ✅ | `Definition_LimitsTheLinesDrawn_AtEveryQuality`, `Definition_NeverDrawsMoreThanTheWindow` |
| 117 | Ligne dans les Options, clic, taille réelle affichée, textes nets | ✅ | capture |
| 118 | EditMode 45 / 45, PlayMode 31 / 31 | ✅ | Test Runner |

Défaut trouvé à la mesure et corrigé : avec `-definition` au lancement, la réduction s'appliquait deux fois. Ce cas n'a pas de test automatique, il se
vérifie dans le journal (`drawn=`).

## Ombres douces et feuilles à contre-jour — 1er janvier 2027 (exe local non publié)

| # | Contrôle | Résultat | Preuve |
|---|---|---|---|
| 119 | Ombre d'une tour d'essai : bord flou sur 0,10 à 0,13 m au pied, 0,75 à 0,85 m à 38 m, largeur juste (3,8 à 3,9 m pour 4 m) | ✅ | `SoftShadowPlayTests` : Moyen et Ultra, pleine définition et 0,6 |
| 120 | Feuilles de palmier et d'arbre : soleil à travers, tige et nervures sombres | ✅ | captures à contre-jour, `SoftLightTests` |
| 121 | Tours du Quartier des affaires à 15 h 30 et 16 h 54, nuit, qualité Bas | ✅ | captures |
| 122 | EditMode 53 / 53, PlayMode 35 / 35 | ✅ | Test Runner |
| 123 | Dans l'exe, ombres du joueur et des troncs présentes, façades justes | ✅ | captures, 0 exception |

Images/s (PC sur secteur, 16 h 30, 1080p, distance Moyen, joueur immobile ; trois relevés de 10 s, le premier pendant le chargement) :

| Qualité | Avant | Après |
|---|---|---|
| Moyen, 1re série | 22, 59, 57 | 33, 44, 45 |
| Moyen, 2e série | 44, 60, 60 | 35, 46, 45 |
| Ultra | 35, 42, 45 | 32, 40, 40 |
| Bas (ombres simples) | non remesuré | 52, 60, 60 |

⚠️ En Moyen, les ombres douces coûtent environ un quart des images par seconde, peut-être plus : 60 est le plafond du jeu.

Défaut trouvé dans l'exe et corrigé : sous la pleine définition, les ombres du joueur et des troncs disparaissaient et des façades devenaient sombres
(`_ScreenParams` au lieu de `_ScaledScreenParams`). Le test 119 échoue si on remet le défaut.
Limites : pas de canal dans la ville, les tours portent leur ombre sur les rues et les places. En Bas, les ombres restent simples.

## Particules : poussière des pneus et feuilles emportées — 1er janvier 2027 (exe local non publié)

| # | Contrôle | Résultat | Preuve |
|---|---|---|---|
| 124 | La poussière naît aux roues, jamais devant la voiture | ✅ | `Tyres_RaiseDust_BehindTheCar_OnlyWhenItMoves` |
| 125 | Chaussée, sable, dérapage, allure lente, nuit | ✅ | captures dans l'éditeur |
| 126 | Feuilles autour des arbres, jamais sous le sol, emportées par une voiture | ✅ | `Leaves_LieAroundTheTrees_AndACarCarriesThemAway`, capture |
| 127 | Sol trouvé sous chaque point : trottoir, chaussée, terre-plein | ✅ | `CityGroundTests` |
| 128 | EditMode 55 / 55, PlayMode 37 / 37 | ✅ | Test Runner |
| 129 | Feuilles visibles dans l'exe, 0 exception | ✅ | captures |

Images/s (PC sur secteur, 16 h 30, 1080p, distance Moyen, joueur immobile ; trois relevés de 10 s, le premier pendant le chargement) :

| Qualité | Avant | Après |
|---|---|---|
| Moyen, 1re série | 29, 35, 32 | 35, 40, 36 |
| Moyen, 2e série | 27, 38, 36 | 26, 38, 35 |
| Bas | 54, 60, 60 | 53, 60, 60 |

✅ Pas d'écart mesurable. Le PC était plus lent que pour la mesure des ombres (35 au lieu de 45, même exe) : ne comparer que dans une même série.
Calcul des particules : 0,13 ms par image dans l'éditeur. ⚠️ Images/s non mesurées en roulant dans la poussière.

Défauts trouvés et corrigés : rotation des feuilles qui dérivait (erreur à chaque image) ; erreur de `NightLights` dans l'éditeur après une compilation.
Limite : les feuilles ne connaissent pas les murs, une feuille portée par le vent peut en traverser un.

## Lumière dans l'air : rais de soleil et faisceaux des phares — 1er janvier 2027 (exe local non publié)

| # | Contrôle | Résultat | Preuve |
|---|---|---|---|
| 130 | L'air brille au soleil, pas derrière un mur (3 qualités, définition 100 % et 60 %) | ✅ | `Sun_LightsTheAir_ExceptBehindAWall` |
| 131 | Le faisceau part de la lampe, s'élargit, rien derrière elle, caché par un objet devant (3 qualités) | ✅ | `Beam_StartsAtTheLamp_Widens_AndHidesBehindThings` |
| 132 | Deux faisceaux par voiture éclairée la nuit, aucun le jour | ✅ | `Everything_FollowsTheSky` |
| 133 | Rais entre les tours, phares de face, de côté et de derrière ; Bas, Moyen, Ultra | ✅ | captures dans l'éditeur |
| 134 | EditMode 61 / 61, PlayMode 46 / 46 | ✅ | Test Runner |
| 135 | Exe : 0 exception (5 lancements), air plus lumineux au soleil bas | ✅ | journaux, captures avant / après |

Images/s (PC sur secteur, 1080p, distance Moyen, joueur immobile ; trois relevés de 10 s, le premier pendant le chargement) :

| Qualité, heure | Avant | Après |
|---|---|---|
| Moyen, 16 h 30, 1re série | 18, 30, 28 | 29, 32, 27 |
| Moyen, 16 h 30, 2e série | 19, 33, 30 | 15, 28, 27 |
| Moyen, 22 h | 14, 31, 32 | 14, 29, 30 |
| Bas, 16 h 30 | 47, 59, 59 | 42, 56, 57 |
| Ultra, 16 h 30 | 12, 23, 23 | 10, 21, 20 |

Coût : environ 2 images/s en Bas, Moyen et Ultra (4 à 11 %). ⚠️ Le PC est plus lent que lors des séries précédentes, même avec l'ancien exe : ne comparer
que dans une même série. ⚠️ Images/s non mesurées au volant ; faisceaux et rais entre les tours vus dans l'éditeur, pas dans l'exe.

Essai corrigé : `Leaves_LieAroundTheTrees…` a échoué une fois sur la suite complète (aucune feuille posée à l'instant regardé) ; il attend maintenant qu'une
feuille se pose, 10 s au plus.
Limites : un objet placé dans un faisceau n'y découpe pas d'ombre ; 4 voitures à la fois ; les trouées de lumière sont un motif, pas les vrais nuages.

## Supercars et flou de vitesse — 1er janvier 2027 (exe local non publié)

| # | Contrôle | Résultat | Preuve |
|---|---|---|---|
| 136 | Trois supercars près du départ, chacune sort sans toucher les autres, jamais dans le trafic | ✅ | `RaceCars_WaitByTheStart_AndNeverDriveInTheTraffic` |
| 137 | Plus de 200 km/h, virage sans tête-à-queue, arrêt contre un mur (3 modèles) : Lynx 246, Vortex 259, Hyper 268 km/h en 11 s | ✅ | `RaceCar_Passes200_TurnsWithoutSpinning_AndAWallStopsIt` |
| 138 | Flou nul à l'arrêt et à 54 km/h ; à 216 km/h le contraste du mur passe de 0,087 à 0,008-0,020, celui de la voiture ne change pas (3 qualités) | ✅ | `SpeedPlayTests`, essai du flou |
| 139 | Façades qui filent vers l'horizon, voiture nette à 199 et 208 km/h | ✅ | captures dans l'éditeur |
| 140 | EditMode 61 / 61, PlayMode 53 / 53 | ✅ | Test Runner |
| 141 | Exe : 0 exception (5 lancements) | ✅ | journaux |

Images/s (PC sur secteur, 1080p, distance Moyen, joueur immobile, donc sans flou ; trois relevés de 10 s, le premier pendant le chargement) :

| Qualité, heure | Avant | Après |
|---|---|---|
| Moyen, 16 h 30, 1re série | 24, 27, 26 | 22, 27, 26 |
| Moyen, 16 h 30, 2e série | 10, 21, 23 | 10, 21, 23 |
| Moyen, 22 h | 12, 21, 26 | 12, 23, 26 |
| Bas, 16 h 30 | 36, 43, 37 | 29, 39, 37 |
| Ultra, 16 h 30 | 7, 15, 15 | 7, 13, 14 |

Au volant à plus de 180 km/h, dans l'éditeur seulement, une seconde de mesure à la fois : 13 à 22 images/s avec le flou, 21 à 25 sans. Mesures dispersées :
le flou coûte des images/s à haute vitesse, le chiffre exact n'est pas établi.
⚠️ Le PC a ralenti pendant la série, avec l'ancien exe comme avec le nouveau. ⚠️ Supercars et flou vus dans l'éditeur, pas conduits dans l'exe.

Défaut trouvé par l'essai du flou et corrigé : le trajet vertical était inversé, ce qui laissait le mur presque net et traçait de fausses traînées verticales.
Essai adapté : ceux des particules prenaient une supercar comme « voiture garée ordinaire » ; ils attendent maintenant une voiture de rue.
Limites : les instants sont reconstruits à partir d'une seule image et du mouvement de la caméra, la ville n'est pas dessinée plusieurs fois ; les autres
voitures sont floutées par le mouvement de la caméra, pas par le leur.

## Étalonnage de cinéma — 1er janvier 2027 (exe local non publié)

Mêmes vues, temps figé, éditeur, qualité Moyen.

| # | Contrôle | Résultat | Preuve |
|---|---|---|---|
| 142 | Ombres bleutées : bleu/rouge des pixels sombres 0,78 → 1,23 (16 h 24) et 0,90 → 1,25 (15 h) | ✅ | captures mesurées |
| 143 | Lumières dorées : rouge/bleu des pixels clairs 1,14 → 1,21 et 1,12 → 1,15 | ✅ | captures mesurées |
| 144 | Halo léger : face au soleil à 16 h 24, 21,5 % de l'image brûlée avant, 0,1 % après ; le disque et les façades se voient | ✅ | `etalonnage.png` |
| 145 | Bords assombris (vignette 0,22 → 0,33), interface intacte, nuit lisible | ✅ | captures, `GradingTests` |
| 146 | 53 essais en jeu et 62 essais éditeur ; exe construit, 5 lancements sans exception | ✅ | `TestResults.xml`, journaux de l'exe |

Images/s à l'arrêt, trois relevés par lancement, ancien exe puis nouveau :

| Réglage | Avant | Après |
|---|---|---|
| Moyen, 16 h 30 | 22, 27, 25 et 20, 28, 26 | 15, 22, 25 et 30, 31, 31 |
| Moyen, 22 h | 21, 35, 29 | 20, 34, 34 |
| Bas, 16 h 30 | 49, 60, 50 | 45, 60, 60 |
| Ultra, 16 h 30 | 13, 23, 23 | 11, 23, 23 |

Aucun coût mesurable : les écarts viennent du PC. Défaut trouvé et corrigé : le bloom se déclenchait sur tout le ciel clair (seuil 1,1 → 2,5).
Les rais de soleil sont plus faibles qu'avant dès que le soleil dépasse 4° ; ceux du soir ne changent pas.

## Achats : taxi et logements — 1er janvier 2027 (éditeur, non publié)

| # | Contrôle | Résultat | Preuve |
|---|---|---|---|
| 147 | Nouvelle partie : 2 000 DH, taxi à vendre près du départ, acheté 1 500 DH, conduit sans police | ✅ | `EstatePlayTests` |
| 148 | Taxi non acheté : une étoile de recherche dès qu'on le prend | ✅ | `EstatePlayTests`, capture |
| 149 | Six logements : porte sur un trottoir, place sur la rue, six immeubles différents | ✅ | `HomeListingsTests` |
| 150 | Villa : refusée sans argent, achetée, sommeil 12 h → 20 h, taxi revenu au trottoir, partie suivante devant la porte | ✅ | `EstatePlayTests` |
| 151 | Prix, menu Immobilier et commandes lisibles | ✅ | captures, `immobilier.png` |

56 essais en jeu et 64 essais éditeur passent.

Défaut trouvé et corrigé : les essais utilisaient la partie enregistrée ; une villa achetée à la main déplaçait leur départ et en faisait échouer trois. Ils la
mettent maintenant de côté.
Essais adaptés : les courses utilisent le taxi du joueur ; « voiture garée libre » ne concerne plus les taxis.
Limites : prix non réglés sur une longue partie ; intérieurs absents ; touche B essayée par son action, pas au clavier ; exe non reconstruit.

## Intérieurs et prix (2027-01-01)

| N° | Essai | Résultat | Preuve |
|---|---|---|---|
| 152 | Six logements : on entre, on tient sur le sol, on marche de la porte au lit, aucun trou dans les murs, on ressort | ✅ | `EstatePlayTests` |
| 153 | Villa : entrée, sommeil près du lit 12 h → 20 h, sortie devant la vraie porte, pièce détruite | ✅ | `EstatePlayTests` |
| 154 | Rendu de jour et de nuit, réglages Bas et Moyen ; lumière, brume et occlusion de la rue remises à la sortie | ✅ | captures, `interieur-villa.png` |
| 155 | 150 courses tirées au sort : 911 m en moyenne (+ 325 m jusqu'au client), soit 212 DH ou 265 DH avec pourboire | ✅ | mesure dans l'éditeur |
| 156 | Villa en moins de 30 courses moyennes sans pourboire, studio en moins de 5 | ✅ | `HomeListingsTests` |
| 157 | .exe 0.5.0 : villa, studio et grand appartement affichés sans erreur ; rue à vue égale 24 à 26 images/s (0.4.0 : 23 à 26) | ✅ | trois lancements par version |

57 essais en jeu et 65 essais éditeur passent.

### Roues qui tournent (0.5.0)

| N° | Vérification | Résultat | Preuve |
|---|---|---|---|
| 158 | Les 11 voitures ont une carrosserie et quatre roues séparées, centrées sur leur moyeu | ✅ | journal Blender, `Traffic_WheelsRoll_AndParkedOnesRest` |
| 159 | Au pas, angle de la roue = distance parcourue / rayon ; roues avant braquées, roues arrière droites ; frein à main : arrière bloqué | ✅ | `Wheels_RollWithTheRoad_Steer_AndLock` |
| 160 | Le trafic fait tourner ses roues, les voitures garées non | ✅ | `Traffic_WheelsRoll_AndParkedOnesRest` |
| 161 | Hyper : l'étrier de frein traversait la jante braquée ; il braque maintenant avec la roue | ✅ | captures, `roues.png` |
| 162 | .exe : 42 à 45 images/s en Moyen, comme la 0.4.0 au même endroit ; +60 Mo de mémoire (pièces meublées et roues) ; aucune erreur | ✅ | trois lancements par version, en alternance |
| 163 | L'essai du flou de vitesse échouait par moments (la traînée dépend des images/s) : cadence fixée, trois passages identiques | ✅ | `SpeedPlayTests` |

Les 59 essais en jeu ont tourné en entier (58 réussis, et le flou de vitesse, corrigé depuis). Après l'étrier : voitures, trafic, variété, police et vitesse relancés. 65 essais éditeur passent.

Défauts trouvés et corrigés : angles salis par l'occlusion ambiante, pièces trop sombres de jour, grain du bois trop marqué, drap qui perçait la couverture.
Limites : trois plans pour six logements ; la caméra est proche du personnage dans le studio ; touche B essayée par son action, pas au clavier.
