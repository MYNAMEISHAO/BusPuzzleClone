# Board obstacles

Runtime flow: **Level -> ObstacleContainer -> Obstacle**. GlassHouse and HideHuman inherit Obstacle. The old GlassHouseContainer script GUID was preserved when moving it to ObstacleContainer. Level's serialized container reference uses FormerlySerializedAs so existing prefabs retain their assignment.

Obstacle owns a region, the shared Human dispatch lock, initialization/release and SimplePool lifetime. Derived classes provide Cells, Tick, IsRevealed, OnHumanBoarded and cleanup. The container forwards the completed-boarding count and drives one Tick from Level. Region overlaps are forbidden, so one obstacle cannot accidentally unlock Humans still owned by another.

## HideHuman

In Human Map Painter, select **Tô vùng HideHuman**, add/select a region, then drag across existing Human cells. The region can have an arbitrary shape or disconnected parts. Shift-drag (or the erase-hidden toggle) removes only the hidden annotation. Delete-region preserves its Humans. Normal Human erasing removes the annotation too. Undo, level save/load, image import clearing, resizing, Scene preview and JSON replay snapshots include hideHumans data.

All region members retain their real color IDs but display the shared white HideHuman material. Question marks use world XZ coordinates and shader time, so they move across body meshes as one pattern. There are no individual question-mark GameObjects, text labels, material instances, or per-Human Update callbacks. Both baked and source body renderers are covered; shadows and name UI are not replaced. Original material arrays are restored on reveal/clear/pool release.

Edit **Materials/Effect/HideHuman.mat**: Pattern Scale controls repetitions per world unit; Scroll X/Y controls world X/Z movement. The prefab in Resources/Prefabs/Generated/HideHuman.prefab is assigned in GlobalPrefabConfig and uses the existing SimplePool.

Each hidden Human reveals independently when at least one of its four cardinal neighbour cells inside the Human map becomes walkable. A change at one boundary never reveals the rest of the region. Diagonal cells and outside-map space do not qualify. A neighbouring idle Human, Key footprint, GlassHouse or static wall still blocks exposure. Humans already exposed on load start their reveal jump; editor previews intentionally show authored hidden regions regardless of exposure.

A cell-to-region index is built once per load. HumanNavigationGrid.HumanCellOpened queues only the four neighbouring hidden cells for checking. There is no full-grid scan each frame, new physics query, or extra flow-field rebuild. Revealed Humans remain normal idle walls until the existing dispatch/state flow moves them.

## Other existing mechanics

| Mechanic | Fit with this base |
| --- | --- |
| GlassHouse | Implemented: board region locked until completed-boarding threshold, then shatter and release. Existing particles still use EffectManager. |
| HideHuman | Implemented: arbitrary Human region, visual disguise and individual exposure-triggered reveal. |
| Key footprint | Candidate for a future KeyRegionObstacle: its grid blocking/exposure can share region infrastructure. Keep the moving Key's Idle/Fly/Unlock state machine as a composed entity rather than forcing the moving collectible to inherit a board-region class. |
| Car Lock | A car attachment/modifier, not a Human-map region; keep its existing Lock/Key flow. A separate CarModifier base would be more appropriate if more car modifiers are added. |
| HiddenCar | A car presentation modifier; does not own Human-map cells. |
| LinkedCar | A relation between two cars, already represented by LinkedCar and its container; not a board obstacle. |
| Static navigation walls | Keep the existing spatial wall map and cached queries; creating obstacle components for every wall would add unnecessary objects. |

This change does not force unrelated mechanics into the inheritance tree. A new board obstacle can implement this base and add its data/spawn/editor authoring, while reusing the container's tick, events, region locks and pool cleanup.

## Individual reveal animation

HideHuman keeps the shared white material/pattern until an exposed Human reaches the top of its reveal jump, then restores only that Human's original materials. It uses JumpState's reveal mode (the same Idle/Run/Jump state machine), HumanUpdateManager, AnimationManager.Fly/RotateWorldY and the existing shadow handling. The jump does not require a car, reservation or boarding collider changes. IsBoarding stays false and BlocksNavigation stays true during reveal. The cell remains blocked, so the animation itself cannot expose another hidden Human. At landing, the exact starting position/rotation are restored, the Human returns to Idle and only its own obstacle dispatch lock is released. It can then be called to a car by the existing dispatcher.

The prefab exposes Reveal Jump Height (world units), Reveal Jump Duration (game seconds) and Reveal Turns (whole turns around world Y). Defaults: 0.4 / 0.65 / 1. No X/Z somersault is added. Cancellation/clear restores pose, true materials and shadow; callbacks and ownership locks are cleaned before pool reuse.
