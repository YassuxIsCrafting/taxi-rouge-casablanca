# Documentation technique (dans le projet)

La documentation complète est à la racine du dépôt :
`README.md`, `PROJECT_ARCHITECTURE.md`, `ASSET_SOURCES.md`, `DEVELOPMENT_ROADMAP.md`, `TEST_REPORT.md`.

Aide-mémoire :
- **GTA ▸ Setup ▸ Run Full Setup** : reconfigure le projet (idempotent).
- **GTA ▸ World ▸ Import Central Sectors** / `MapSectorImporter.ImportSector(col,row)` : ajoute une tuile.
- **GTA ▸ World ▸ Open Imported Sectors / Close Sector Scenes** : édition multi-scènes de la ville.
- Remplacer un matériau de la carte : créer `Art/Materials/MapOverrides/<NomDuMateriauOSM>.mat` puis réimporter les tuiles.
- Convention spatiale : X = est, Y = altitude, Z = nord (mètres). `GeoReference` pour les conversions lat/lon.
