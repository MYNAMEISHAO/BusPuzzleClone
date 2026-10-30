# Level Tool

Open **Bus Puzzle 3D > Human Map Painter**. The command opens `Scenes/LevelTool.unity` and the existing authoring window. The scene has one `Tool` root containing its cameras, lighting, managers and a `LevelToolSession` component. Disposable authoring previews are also parented under `Tool`.

## Record

1. Choose and edit Level Data in the painter, then **save the level**.
2. JSON recordings are selected automatically by the GUID of the current LevelData asset.
3. Press **Record** in the painter or Tool inspector. Unity enters Play Mode and restarts the selected level using the existing GameManager / LevelManager loading flow.
4. Click cars in **Game View**. The recording stores successful input handling, including non-front-car bump attempts, as car IDs and game-time timestamps.
5. Press **Stop**, exit Play Mode, or finish the game. The recording is saved as `Assets/Tools/Recordings/Json/<LevelData GUID>.json`. During Record, changes are also saved at most once per second. A new Record asks before replacing an existing recording for this level.

Selecting another LevelData automatically loads its own JSON; selecting the first level again restores its recording. JSON persists after closing the tool or Unity. Moving/renaming a LevelData preserves its GUID and recording; duplicating it gives it a separate recording. Use **Hiện file JSON** to locate the current file. Existing asset recordings are migrated to JSON automatically. Each level keeps one latest recording. Files use atomic replacement and a hidden backup; invalid files are reported and not silently overwritten during loading.

## Replay

Press **Replay**. It restarts the recorded level snapshot with the recorded random seed and sends the inputs to `Level.TrySelectCar` in their original order. Manual car input is blocked during playback. If a car is not ready, playback waits up to 20 game seconds and reports the blocked step instead of silently selecting another car. The game's final-car autopark remains active.

Use **1x, 2x, 4x, 8x** or the speed slider before or during playback. Speed uses the existing GameSpeed clock and delta times; it does not change Unity Time.timeScale. The editor override takes priority over automatic 2x until the tool session is disabled. In normal player builds the override and recording hooks are excluded.

The recording stores a JSON snapshot of LevelData, so editing the original asset later does not change the car IDs of a recorded run. A snapshot does not include prefabs or movement settings: changing these or using very high speeds can change simulation outcomes. Replay reports blocked/mismatched inputs; it is not a frame-by-frame physics recording.

This scene is for Editor use. It has not been added to build settings. The normal game scene remains unchanged. Preview objects are never saved into the tool scene.

Opening the tool prompts Unity's normal save dialog if the current scene has unsaved changes. The Record button temporarily sets the Play Mode Start Scene to LevelTool, then restores the previous setting when Play Mode ends.
