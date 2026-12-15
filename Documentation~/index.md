# Level import guide

## Prepare the artwork

Use one frame, Normal blending and embedded 32 × 32 tilesets. Tile size is
independent of pixels per unit. Two root tilemaps are required. The two optional
object groups support nested groups and normal image layers:

```text
Grounds             Tilemap
Wall                Tilemap
Props               Group
  Interior          Group
    Table           Image
Interactables       Group
  Door              Image
```

Use unique image names, no `/`, and 100% group opacity. Reserve `Grid` for the
generated hierarchy. A tilemap in an object slot is preserved as a tilemap for
older artwork. Split it into image layers to edit individual pivots.

## Profiles and overrides

Create an **Aseprite > Level Import Profile** in the Project window. In the
Inspector, enter the four root names exactly as written in Aseprite. Each slot
accepts a Sorting Layer name and an optional standalone Material asset. Leave
the material empty to keep the renderer default. Choose a positive PPU, output
subfolder of `Assets` outside `Editor`, automatic import and optional Y sorting.

Select the source in **Tools > Aseprite Level Importer**. Choose a profile in
**Geral** and click **Aplicar**. Applying an empty field restores project defaults.
Applying a profile copies its values; editing the asset later requires applying
it again. Pivot overrides belong to the source and are kept by full layer path.
**Reler** discards pending edits. **Importar cenário** saves the effective settings.

Use **Renderização** to override Sorting Layers and materials per level.
Sorting Layer takes precedence over document order. For exact stacking, use the
same Sorting Layer and disable shared order. To share order zero with characters,
configure positive Y custom-axis sorting on the default renderer or built-in
graphics settings. The importer does not change global graphics settings.

In **Layers e pivôs**, search by path or name. Pivots are normalized: `(0,0)`
is bottom left; `(0.5,0)` is bottom center. Position compensates for pivot changes.
The top edge of the first tile row is `32 / PPU` units above the origin.

## Reimport and version control

Keep the source, `<name>.AsepriteLevel.ase`, `<name>_Visuals.prefab`, profiles
and their `.meta` files. The managed copy stores the accepted artwork and its
importer metadata links it to the original GUID. Move both outputs together
in the Project window. The first import fixes the destination. Save automatic
import to rebuild after changes to the original in Edit Mode. Keep gameplay
components and colliders outside the generated prefab.

No project settings file is required. Projects migrating older snapshots may
provide `ProjectSettings/AsepriteLevelImporter.json` with `folder`, `sorting`
(four strings), `materialGuid` and `rendererGuid`. The optional compatibility
keys `legacySuffix`, `legacyMarker`, `legacyOwner`, `legacySpritePrefix`,
`legacyPreferences` and `legacyQueue` must match the old writer. Keep this
file in the project while legacy filenames exist. Restart Unity after editing.

## Version constraints

In 3.0.2 the palette Z index counts every layer including groups. To recover
the canvas offset after palette normalization, the importer reads the internal
`CellChunk.tileIndices` property. Verify this API before upgrading. The official
importer can discard per-tile flip and rotation flags; draw variants in the
tileset instead. Avoid excessive transparent borders on image layers and names
that collide with generated tileset sprites.

## Edit Mode tests

The test assembly is compiled only when tests are enabled and Unity Test Framework
is available. Unity Collections 2.6.8 already depends on the framework. The suite
was developed with Test Framework 1.6.0. For a non-embedded package, add
`"testables": ["com.murilloyonamine.aseprite-level-importer"]` at the top level
of `Packages/manifest.json`, merging with any existing entries. Open
**Window > General > Test Runner > EditMode** and run `LevelImporterTests`.
The tests use temporary copies of the sample under `Assets`. In batch mode,
omit `-nographics` to run the window test, which needs a graphics device.
