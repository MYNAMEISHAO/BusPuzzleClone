# GlassHouse

## Use in a level

1. Open **Bus Puzzle 3D > Human Map Painter** and load a `LevelData` asset.
2. Paint the Humans that will be covered by glass.
3. Select **Đặt GLASS HOUSE**, set width, height and **Human cần lên xe**, then click the top-left cell of the region.
4. Save the level. The value is the number of Humans that have *finished boarding any car*.

At 40% of the requirement the glass gets light cracks; at 70% it gets dense cracks. At 100% it shatters and releases the Humans beneath it. The painter rejects overlapping GlassHouses and Keys, empty regions, and thresholds that cannot be reached from the available Humans outside the locked regions.

`Resources/Prefabs/Generated/GlassHouse.prefab` contains one shared rounded glass mesh and progress text. Runtime only resizes these objects; it never builds meshes, materials or effect templates. Edit the prefab directly; no asset-generation menu is required.

## Existing systems reused

- Level -> ObstacleContainer -> Obstacle (GlassHouse / HideHuman); ticked by Level with GameSpeed.DeltaTime.
- HumanBoarded event updates the count only after completed boarding.
- HumanNavigationGrid releases cells through its existing version and cell-open notifications.
- HumanGridLayout fits the region; TileHuman.CachedRenderers supplies existing renderer references.
- SimplePool owns runtime houses. Editor previews use Instantiate/DestroyImmediate.
- EffectManager owns Sparkle and Shatter, using SimplePool and automatic particle reclamation.
- A house returns to the pool immediately after opening its region; its detached shatter particles finish independently.

## Editable assets

- Resources/Prefabs/Effect/GlassHouseSparkle.prefab
- Resources/Prefabs/Effect/GlassHouseShatter.prefab
- Materials/Effect/GlassHouseGlass.mat

Particle prefabs are referenced by GlassHouse.prefab. No fallback templates are created at runtime. The painter supplies its own preview Humans when measuring the roof height, without reading Level.Instance.

Shards use world particle collision on the Default layer. The ground needs a collider on that layer for contact removal; particle lifetime remains a fallback.

Sparkle uses a procedural white four-point star shader, native particle alpha fade (1–2 second lifetime), and slow Z rotation. Edit GlassHouseSparkle.prefab to tune these values. Preview the particle prefab directly or run a level containing GlassHouse; the map painter does not simulate effects.

GlassHouse now inherits the shared Obstacle lifecycle; see ../Obstacle/README.md for region inheritance and HideHuman authoring.
