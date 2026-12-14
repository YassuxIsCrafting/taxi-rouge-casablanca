# Feuille de route — GTA CASABLANCA

Les estimations sont indicatives. Chaque phase se termine par une vérification dans Unity (tests + Play Mode + capture).

## Phase 0 — Fondations ✅ (ce commit)
- Projet Unity 6.6 / URP, packages, layers, tags, physique, qualité PC, player settings.
- Architecture en assemblies, services, EventBus, sauvegarde, tests EditMode (12/12).
- Carte gen-map : 6 tuiles importées, scènes secteur, Addressables, streaming testé en Play Mode.

## Phase 1 — La ville jouable à pied
- Importer progressivement les 58 tuiles restantes (priorité : X1_Y5, X2_Y4, X2_Y3, X1_Y4 = quartiers les plus denses ; X3_Y6 = port).
- Vérifier la continuité des routes aux bords de tuiles (coutures terrain/routes) et corriger dans Blender si besoin.
- ✅ Personnage 3e personne : CharacterController, Cinemachine 3, Input System (clavier/souris + manette),
  marche/course/saut, Animator Humanoid ; joueur = `StreamingTarget` ; spawn Place Mohammed V.
- ✅ Personnage v2 : corps continu et skinning lissé, mains articulées (doigts), visage détaillé, IK des pieds, caméra recentrée.
- Personnage, suite : textures (tissu, peau, denim) et normal maps, animations plus riches (démarrage/arrêt, virages,
  atterrissage, accroupi, interactions), expressions faciales, variantes de tenue, PNJ dérivés du même générateur.
- Bake de l'occlusion par secteur ; mesure des performances (cible : 60 fps en 1080p sur GPU milieu de gamme).

## Phase 2 — Qualité visuelle de la ville
- Découper les bâtiments fusionnés par `_FEATURE_ID` (features.json) → un objet par bâtiment, LODGroup, culling fin.
- Matériaux PBR via `MapOverrides` : façades blanches casablancaises, enduits, toits-terrasses, asphalte, trottoirs, eau
  (shader océan), sol urbain au lieu de l'herbe générique.
- Bâtiments emblématiques modélisés dans Blender (MCP Blender) : Mosquée Hassan II, Twin Center, Place Mohammed V,
  remparts de la Médina, Casa-Port… façades art déco/néo-mauresques, moucharabiehs, zellige, balcons.
- Végétation instanciée (palmiers, ficus) à partir de `Instances/*.trees.json` (GPU instancing).
- Cycle jour/nuit (soleil, éclairage public), météo (brume atlantique, pluie).

## Phase 3 — Véhicules
- `IVehicle` : physique WheelCollider ou contrôleur custom, voitures (petit taxi rouge, grand taxi, berlines),
  scooters/motos, camions, bus. Entrée/sortie, dégâts, sons moteur.

## Phase 4 — Population et trafic
- NavMesh par secteur (AI Navigation, NavMeshSurface chargée avec la scène secteur).
- Piétons poolés (`ComponentPool`), densité selon le quartier, réactions (`INpcAgent.ReactTo`).
- Graphe de voies généré depuis les routes OSM (sens, nombre de voies, limites), feux, rond-points.

## Phase 5 — Gameplay
- Police et niveau de recherche (`WantedLevel`), poursuites.
- Missions data-driven (ScriptableObjects), économie (dirhams), commerces, inventaire, intérieurs (scènes additives).
- HUD (minimap à partir des données OSM), menus pause/options, sauvegarde complète.

## Phase 6 — Production
- Profils de qualité (bas/moyen/ultra), build PC, audio (ambiances de la ville), localisation FR/AR/EN.
- Préparation consoles (IL2CPP, stockage plateforme) quand les SDK seront disponibles.
