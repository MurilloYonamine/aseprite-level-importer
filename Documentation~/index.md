# Level import guide

[Prepare a file in Aseprite](#prepare-the-artwork) · [Try the Unity sample](#crystal-vault-walkthrough) · [Configure rendering](#profiles-and-overrides)

## Crystal Vault walkthrough

Import **Crystal Vault** from the package's **Samples** tab in Package Manager.
Open `Crystal Vault.unity` and switch to **Game** at **16:9**. The camera frames
the linked `Generated/Crystal Vault_Visuals.prefab`. This is a visual example:
the characters are sprites without movement scripts.

### 1. Check the source and scale

In the Project window, select `Crystal Vault.aseprite`, then choose
**Tools > Aseprite Level Importer**. You can also click the circle beside **Source**
and search for `Crystal Vault`. The picker lists only original `.ase` and
`.aseprite` files under `Assets`, excluding managed copies.

In **General**, check that the canvas is
368 × 240 pixels, with three tilemaps and 24 image layers. Keep **16** pixels
per unit so a 16 × 16 tile fills one grid cell. The output folder is locked
because the scene already uses the generated prefab.

![General showing the Crystal Vault source, import settings and canvas size](images/general.png)

### 2. Move a sprite pivot

Open **Layers and Pivots** and search for `Residents`. On `Explorer`, leave **X**
at `0.5` and change **Y** from `0` to `0.5`. This moves the pivot from the
bottom center to the center of the sprite. Click **Reimport Level**.

![Residents filtered in the layer tree, with sprite previews and pivot fields](images/layers.png)

Expand the prefab instance in the Hierarchy and select `Residents/Explorer`.
In the Scene view, set the handle position to **Pivot** and use the Move tool.
The handle should now sit in the middle of the sprite while the artwork stays
in place. Restore **Y** to `0` and import again to return to the sample settings.

### 3. Inspect the drawing order

Open **Rendering**. Find `Citadel/Masonry` and its children `Ramparts`
and `Fittings`. Keeping them on **Default** preserves the Aseprite stacking
order. If your project has a separate foreground Sorting Layer, assigning it
to `Citadel/Masonry` changes both children unless they have their own overrides.
Click **Reload** to discard an unsaved experiment.

![Rendering showing Sorting Layer controls for nested groups and tilemaps](images/rendering.png)

### 4. Verify a change in the scene

Open the original `Crystal Vault.aseprite` in Aseprite, turn on the eye icon
for `Residents/Secret` and save. Back in Unity, click **Reload**, then
**Reimport Level**. The hidden chest should appear in **Game** without
replacing the prefab instance. Hide the layer and repeat to restore the room.

| `Residents/Secret` hidden | `Residents/Secret` visible |
| --- | --- |
| ![Scene detail with the chest hidden](images/hidden.png) | ![The same area with the chest visible](images/visible.png) |

Artwork: [Kenney Tiny Dungeon](https://kenney.nl/assets/tiny-dungeon) (CC0).

## Prepare the artwork

Open the sample's original `Crystal Vault.aseprite` in Aseprite. If the Timeline
is hidden, choose **View > Timeline** or press **Tab**. Drag its top
edge upward to see more layers. The column marked **1** is the room's only frame.

![Crystal Vault in Aseprite with the tileset on the left, the canvas in the center and the Timeline below](images/aseprite-workspace.png)

### 1. Set up one frame

Keep the entire room in **frame 1**. Add layers for different parts of the room
instead of adding frames. Use **Normal** blending and **100%** group opacity.
Give every layer a name and avoid `/`, which the importer uses to separate
levels of the hierarchy. Different projects can use different names.

### 2. Build the floor and walls with tilemaps

![Aseprite Timeline detail: Earth is selected below the expanded Masonry group](images/aseprite-tilemaps.png)

Read the Timeline from **bottom to top**. The small grid icon identifies a
tilemap. The folder icon identifies a group. Follow the indentation:

| Aseprite path | What to draw | Result in Unity |
| --- | --- | --- |
| `Citadel/Earth` | Ground and floor tiles | A Tilemap under `Citadel` |
| `Citadel/Masonry/Ramparts` | Walls and pillars above the floor | A Tilemap under `Masonry` |
| `Citadel/Masonry/Fittings` | Fixtures that sit over the walls | A second Tilemap under `Masonry` |
| `Vault gate` | One door on a normal image layer | A SpriteRenderer at the prefab root |

Use **Layer > New > New Tilemap Layer** for each surface you want to control separately.
Embed the tilesets in the document. Use the same tile width and height across
all tilemaps because Unity builds one palette grid. Rectangular tiles work too.
Crystal Vault uses 16 × 16 tiles on a 368 × 240 canvas (23 × 15 cells).
At 16 pixels per unit in Unity, one tile spans one world unit.

Each group becomes a GameObject. A group with direct tilemap children gets a
Grid. Keep the same Sorting Layer in Unity to preserve the document's stacking
order. The floor can extend under the walls: the upper tiles cover it.

### 3. Put independent objects on separate image layers

![The Residents group in Aseprite with a closed eye beside Secret and an open eye beside Explorer](images/aseprite-residents.png)

Create a group such as `Residents` (**Alt+Shift+N**) and add one **normal image layer** (**Shift+N**) for each
object that needs its own pivot. For example, draw `Slime A` and `Slime B` on
separate layers. Drawing both on the same layer produces one SpriteRenderer
with one pivot. Give image layers unique names across the whole document,
even when they belong to different groups.

The closed eye next to `Secret` hides the chest. With **Include Hidden Layers**
enabled, Unity keeps it as an inactive child. Turn that option off to omit hidden
layers and their descendants. [View the full Timeline](images/aseprite-timeline.png)
to see how `Residents`, `Treasures` and `Citadel` fit together.

### 4. Check the result in Unity

Save the `.ase` or `.aseprite` file under `Assets`. Select it and open
**Tools > Aseprite Level Importer**. In **Layers and Pivots**, search for a
group and compare its children with the Aseprite Timeline. Click **Import Level**
for a new file or **Reimport Level** for an existing one. Use **Locate Prefab**
to find the result and drag it into a scene.

**General > Center Level at Origin** aligns the full canvas center with the
prefab root, including transparent margins. Place the prefab at `(0, 0, 0)`
for a camera looking straight ahead from `(0, 0, -10)`. New imports without
a preset default to centered. Existing imports retain their placement until
you enable the option and click **Reimport Level**.

For the unmodified Crystal Vault sample, expect **3 Tilemaps** and **24 sprite
objects**, including the hidden chest. A sprite-only document also works.
No profile or specific group names are required.

## Profiles and overrides

Create an **Aseprite > Level Import Profile** in the Project window. In the
Inspector, enter paths exactly as written in Aseprite. Leave unused names blank
and use **Additional** to add more paths, such as `Citadel/Masonry`. Each slot
accepts a Sorting Layer name and an optional standalone Material asset. Leave
the material empty to keep the renderer default. Choose a positive PPU, output
subfolder of `Assets` outside `Editor`, automatic import and optional Y sorting.

Select the source in **Tools > Aseprite Level Importer**. Choose a profile in
**General** and click **Apply**. Applying an empty field restores project defaults.
Applying a profile copies its values; editing the asset later requires applying
it again. Pivot overrides belong to the source and are kept by full layer path.
**Reload** discards pending edits. **Import Level** saves the effective settings.

Use **Rendering** to override Sorting Layer, Order in Layer and material by path.
Children inherit settings from their parent unless a more specific mapping or
override exists. Use the reset button beside a field to remove its override.

**Order in Layer** defaults to **Auto**. Stack layers in Aseprite with the
foreground above the background. No special names or numbers are required.
On reimport, automatic orders follow the stack from bottom to top, starting
at zero. Groups also count toward the index, so gaps are normal. Unity sorts
by Sorting Layer first, then draws higher orders in front.

- Enter a number from `-32768` to `32767`, or click **Auto** to pin the current value.
- **Set group order** assigns the same number to all descendants without their
  own override. They no longer follow the stack relative to each other.
- Click **Inherited** to pin a child's current value. **↺** restores the closest
  parent override or automatic order. Overrides persist by path, so review
  them after renaming or moving layers.

For exact stacking, use the same Sorting Layer, reset overrides and disable
**Use Order 0 for Objects**. This option affects automatic object orders only.
To share order zero with characters,
configure positive Y custom-axis sorting on the default renderer or built-in
graphics settings. The importer does not change global graphics settings.

In **Layers and Pivots**, search by path or name. Pivots are normalized: `(0,0)`
is bottom left; `(0.5,0)` is bottom center. Position compensates for pivot changes.
The top edge of the first tile row is `tile height / PPU` units above the origin.
For sprite-only documents the origin is the lower left of the canvas.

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
The tests copy their fixtures into temporary folders under `Assets`. In batch mode,
omit `-nographics` to run the window test, which needs a graphics device.
