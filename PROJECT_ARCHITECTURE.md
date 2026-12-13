# Architecture technique — GTA CASABLANCA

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
| `GTA.SaveSystem` | Scripts/SaveSystem | Core | `ISaveable`, `SaveManager` (slots JSON, écriture atomique, versionnée), `ISaveStorage` |
| `GTA.Economy` | Scripts/Economy | Core | `Wallet` (dirhams, MAD) |
| `GTA.Interaction` | Scripts/Interaction | Core | `IInteractable` |
| `GTA.Player` | Scripts/Player | Core, Interaction, Input System, Cinemachine | `IPlayerCharacter`, `DevFlyCamera` (outil de dev) |
| `GTA.Vehicles` | Scripts/Vehicles | Core, Interaction | `IVehicle`, `VehicleCategory` |
| `GTA.NPC` | Scripts/NPC | Core, AI Navigation | `INpcAgent` |
| `GTA.Traffic` | Scripts/Traffic | Core, Vehicles | `ITrafficLane` |
| `GTA.Police` | Scripts/Police | Core | `WantedLevel` (0-5 étoiles) |
| `GTA.Missions` | Scripts/Missions | Core | `IMission`, `MissionState` |
| `GTA.UI` | Scripts/UI | Core, SaveSystem, Input System | `MainMenuController` |
| `GTA.Editor` | Scripts/Editor | (Éditeur uniquement) | `ProjectSetup`, `MapSectorImporter`, `CasablancaMapEditorLoader` |
| `GTA.Tests.EditMode` | Tests/EditMode | Core, World, SaveSystem, Economy | 12 tests NUnit |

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

## Layers et tags

Layers : `Terrain(6) Road(7) Building(8) Player(9) Vehicle(10) NPC(11) Interactable(12) Prop(13) Trigger(14)`.
Tags : `Vehicle NPC Police Interactable SpawnPoint Sector` (+ `Player`, `MainCamera` intégrés).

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
| `Casablanca_Map` | **scène principale du monde** : soleil, volume post-process, brouillard, WorldStreamer, caméra de dev, PlayerSpawn (posé au sol par raycast) |
| `Player_Test` | banc d'essai joueur (sol primitif de test 500 m — temporaire) |
| `Vehicle_Test` | banc d'essai véhicules (sol primitif de test 2 km — temporaire) |
| `Sectors/Sector_*` | une scène par tuile importée, chargée par Addressables |
