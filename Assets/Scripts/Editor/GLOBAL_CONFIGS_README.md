# Global colors, prefabs and image painter

## Setup
Unity automatically initializes missing global assets after compilation. Alternatively use **Bus Puzzle 3D > Setup Global Configs**.
- `Assets/Resources/Configs/GlobalColorConfig.asset`: stable non-negative `colorIndex`, matching/preview `displayColor`, separate car and human materials. Duplicate IDs and missing materials are rejected. IDs are not list positions: reordering entries does not change saved levels. Do not change an existing ID without migrating level data.
- `Assets/Resources/Configs/GlobalPrefabConfig.asset`: Level, Human, Car, CarLine and WaitSlot prefabs. Setup moves the existing config while preserving its GUID and assigned references; missing Human/CarLine prefabs are generated. Other assigned prefabs are not overwritten.

Runtime examples: `GlobalColorConfig.Instance.Get(colorIndex).carMaterial`, `.humanMaterial`; `GlobalPrefabConfig.Instance.HumanPrefab`. Car and TileHuman expose ColorIndex; existing color properties remain compatible. All entity spawners now use the global prefab config. Prefab-authored visuals are reused instead of generating duplicate bodies.

## Painter
Open **Bus Puzzle 3D > Human Map Painter**. Existing resize (1..64), palette painting, overwrite, continuous strokes, erase, Clear, loading/saving LevelData and scene preview remain.
Choose an image Texture2D or PNG/JPG from disk. Apply the requested board size before conversion. Keep aspect adds empty padding; disabling it stretches the image. Pixels with alpha at or below the threshold become -1; others map to the nearest palette displayColor in linear RGB. Press Convert, touch up using the original paint tools, then Save. Conversion does not immediately overwrite the asset. Texture importer Read/Write settings are not modified.
The preview defaults to the global Human prefab; its local override remains available. Image conversion does not generate car queues: update per-color seats to match people before playing.

## Checks
**Bus Puzzle 3D > Validate Global Configs And Image Import** verifies prefab references, sparse color IDs, nearest-color matching, alpha, row orientation, padding, non-readable texture GPU conversion and duplicate ID rejection. Results: `Assets/Resources/Configs/Validation.txt`.
