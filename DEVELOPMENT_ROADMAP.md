# Feuille de route — Taxi Rouge : Casablanca (nom de code GTA Casablanca)

Les estimations sont indicatives. Chaque phase se termine par une vérification dans Unity (tests + Play Mode + capture).

## Phase 0 — Fondations ✅ (ce commit)
- Projet Unity 6.6 / URP, packages, layers, tags, physique, qualité PC, player settings.
- Architecture en assemblies, services, EventBus, sauvegarde, tests EditMode (12/12).
- Carte gen-map : 6 tuiles importées, scènes secteur, Addressables, streaming testé en Play Mode.

## Phase 1 — La ville jouable à pied
- ~~Importer les tuiles OSM~~ : remplacé par la ville fictive générée (décision du 2026-12-16).
- ✅ Personnage 3e personne : CharacterController, Cinemachine 3, Input System (clavier/souris + manette),
  marche/course/saut, Animator Humanoid ; joueur = `StreamingTarget` ; spawn Place Mohammed V.
- ✅ Personnage v2 : corps continu et skinning lissé, mains articulées (doigts), visage détaillé, IK des pieds, caméra recentrée.
- Personnage, suite : textures (tissu, peau, denim) et normal maps, animations plus riches (démarrage/arrêt, virages,
  atterrissage, accroupi, interactions), expressions faciales, variantes de tenue, PNJ dérivés du même générateur.
- Bake de l'occlusion par secteur ; mesure des performances (cible : 60 fps en 1080p sur GPU milieu de gamme).

## Ville fictive v1 ✅ (2026-12-16)
- Casablanca fictive 3 × 3 km générée par code, 9 quartiers, médina, Corniche, port, mosquée, ~9 800 bâtiments, streaming 36 secteurs.

## Variété des rues ✅ (2026-12-24)
- 6 nouveaux modèles de voitures conduisibles, héros v5 et 3 passants Meshy (12 tenues), 8 passants Blender de plus. Dans la version 0.2.0.
- Suite : remplacer les passants Blender par des modèles du niveau des Meshy, simulation de tissu ou os de robe, enfants et métiers.

## Graphismes, lot 1 ✅ (2026-12-29)
- Lumière, ciel, brume, reflets, trois qualités, nouvelle interface ; usure de toutes les surfaces à plusieurs échelles.
- Fenêtres renfoncées, joints creusés, rugosité par matière, occlusion ambiante (rues, balcons, pieds de murs), valises des clients.
- Distance d’affichage (Nul, Moyen, Bien, Épique) et immeubles chargés seulement là où le joueur regarde.
- Suite possible : arbres, détails de rue, modèles de voitures, pluie.

## Cycle jour-nuit ✅ (2026-12-31)
- Ciel HDRI calculé, source unique du soleil, de la lune, de l'ambiance, de la brume et des reflets ; lampadaires, phares et fenêtres la nuit.
- Suite possible : heure sauvegardée, lampes du taxi Meshy (pas de matériau de phare séparé), trafic et passants plus rares la nuit.

## Ombres douces et feuilles translucides ✅ (2027-01-01)
- Ombres nettes au pied, floues au loin ; feuilles traversées par le soleil, nervures visibles.
- Suite possible : alléger les ombres en Moyen (environ un quart des images par seconde).

## Particules ✅ (2027-01-01)
- Poussière derrière les pneus, feuilles emportées par le vent et les voitures.
- Suite possible : traces de pneus, feuilles arrêtées par les murs.

## Lumière dans l'air ✅ (2027-01-01)
- Rais de soleil coupés par les immeubles, faisceaux des phares la nuit.
- Suite possible : halo des lampadaires.

## Étalonnage de cinéma ✅ (2027-01-01)
- Ombres bleutées, lumières dorées, halo du soleil, bords assombris.

## Supercars et flou de vitesse ✅ (2027-01-01)
- Lynx, Vortex et Hyper, de 246 à 268 km/h ; flou de mouvement à haute vitesse.
- Suite possible : courses contre la montre ou contre des adversaires.

## GPS ✅ (2026-12-19)
- Itinéraire par les rues sur la mini-carte, distance restante, tarif et chrono sur le trajet réel. Dans la version 0.2.0.

## Achats : taxi et logements ✅ (2027-01-01)
- 2 000 DH de départ, taxi à acheter, vol de taxi puni, six logements (appartements, penthouse, villas), sommeil, départ chez soi.
- Intérieurs visitables (trois plans, six décors) et prix réglés sur 150 courses mesurées.
- Suite possible : garage pour plusieurs voitures, achat des supercars, loyers.

## Interface + courses de taxi ✅ (2026-12-18)
- HUD (argent, objectif, chrono, mini-carte, quartier, vitesse), courses de taxi rémunérées.
- Suite pour la démo : son, menu pause/options, build .exe testé, variété des voitures et passants, écran de crédits, 2e type de mission.

## Piétons v1 ✅ (2026-12-18)
- 40 passants, 6 tenues, trottoirs, traversées, fuite, renversement ; voitures IA qui s'arrêtent pour eux.
- Suite : ragdoll, femmes et personnes âgées, djellabas, téléphone/conversation, réactions au joueur (insultes, bagarre), médina et Corniche.

## Trafic v1 ✅ (2026-12-18)
- Taxis IA sur un réseau de voies tiré du plan, carrefours réservés, distances, vol de voiture, épaves.
- Suite : feux tricolores, rond-points, autres modèles et couleurs, klaxons, réactions au joueur (fuite, colère), piétons.

## Véhicules v1 ✅ (2026-12-18)
- Taxis conduisibles : physique arcade, monter/descendre, caméra de conduite, voitures garées endormies, tests.
- Suite : roues visuelles séparées (modèle à découper), sons moteur/crissement, dégâts et fumée, phares, sortie en marche (roulade), radio, autres modèles (petite citadine, utilitaire, bus, police), puis **trafic IA**.

## Assets IA ✅ (2026-12-17)
- Protagoniste v4 et taxi générés avec Meshy (CC BY 4.0), riggé/intégrés par script. À faire : écran de crédits avec l'attribution Meshy.

## Ville v2 (prochaine)
- Variété : plus de tuiles de façade par style, bâtiments d'angle à pans coupés, rez-de-chaussée à arcades, enseignes sans marques.
- Médina : terrasses, linge, petites mosquées de quartier, souks couverts ; portes d'entrée praticables.
- Côte : vagues/shader d'eau, parasols, phare ; port : grues et navires.
- Routes : courbes (Corniche, échangeurs), feux tricolores, panneaux, rond-points ; graphe de voies pour le trafic.
- Performances : LOD par bâtiment, occlusion, création des maillages via MeshData/Jobs pour supprimer les dernières saccades.

## Phase 2 — Qualité visuelle de la ville
- Découper les bâtiments fusionnés par `_FEATURE_ID` (features.json) → un objet par bâtiment, LODGroup, culling fin.
- Matériaux PBR via `MapOverrides` : façades blanches casablancaises, enduits, toits-terrasses, asphalte, trottoirs, eau
  (shader océan), sol urbain au lieu de l'herbe générique.
- Bâtiments emblématiques modélisés dans Blender (MCP Blender) : Mosquée Hassan II, Twin Center, Place Mohammed V,
  remparts de la Médina, Casa-Port… façades art déco/néo-mauresques, moucharabiehs, zellige, balcons.
- Végétation instanciée (palmiers, ficus) à partir de `Instances/*.trees.json` (GPU instancing).
- Météo (brume atlantique, pluie).

## Phase 3 — Véhicules
- `IVehicle` : physique WheelCollider ou contrôleur custom, voitures (petit taxi rouge, grand taxi, berlines),
  scooters/motos, camions, bus. Entrée/sortie, dégâts, sons moteur.

## Phase 4 — Population et trafic
- NavMesh par secteur (AI Navigation, NavMeshSurface chargée avec la scène secteur).
- Piétons poolés (`ComponentPool`), densité selon le quartier, réactions (`INpcAgent.ReactTo`).
- Graphe de voies généré depuis les routes OSM (sens, nombre de voies, limites), feux, rond-points.

## Phase 5 — Gameplay
- ✅ Police : délits, étoiles, voitures en poursuite, arrestation et amende. Suite : policiers à pied, barrages, piétons témoins.
- Missions data-driven (ScriptableObjects), économie (dirhams), commerces, inventaire, intérieurs (scènes additives).
- HUD (minimap à partir des données OSM), menus pause/options, sauvegarde complète.

## Phase 6 — Production
- Profils de qualité (bas/moyen/ultra), build PC, audio (ambiances de la ville), localisation FR/AR/EN.
- Préparation consoles (IL2CPP, stockage plateforme) quand les SDK seront disponibles.
