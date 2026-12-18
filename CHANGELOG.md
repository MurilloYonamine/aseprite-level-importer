# Changelog

## 0.4.0 — December 18, 2026

- Edit **Order in Layer** for sprites, tilemaps and groups in Rendering. Reset individual overrides to inherit a parent order or follow the Aseprite stack.

## 0.3.0 — December 17, 2026

- Add **Center Level at Origin** to General and import profiles. New imports without a preset center the full Aseprite canvas on the prefab root. Existing imports keep their placement until you opt in.
- Document the importer API with XML comments and illustrate the Aseprite workflow with Crystal Vault screenshots.
- Expand Edit Mode coverage to 13 tests, including centering for nested tilemaps and sprite-only levels.

## 0.2.0 — December 15, 2026

- Discover tilemaps, image layers and nested groups automatically. Profiles are optional.
- Configure sorting layers and materials by path, and choose whether to include hidden layers.
- Split the editor into General, Layers and Pivots, and Rendering tabs with searchable previews and English controls.
- Replace the Default Level Profile sample with Crystal Vault, a Unity scene with a linked prefab and Kenney Tiny Dungeon artwork (CC0).
- Filter the Source picker to original `.ase` and `.aseprite` files under `Assets`.
- Add an illustrated walkthrough and expand Edit Mode coverage to 11 tests.

## 0.1.0 — December 15, 2026

- Extracted an Editor-only UPM package with reusable layer mappings and material overrides.
- Added a light and dark UI Toolkit theme, a sample document, a preset and Edit Mode tests.
- Preserved pivot editing, hierarchy search, edge clipping and automatic reimport.
- Added optional project settings for existing snapshot formats and renderer overrides.
