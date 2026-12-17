# Aseprite Level Importer

Create visual Unity prefabs from static Aseprite levels. The official **2D Aseprite Importer**
provides the atlas, tiles and layer data. This Editor-only package builds separate
tilemaps and pivot-aware sprites without changing the artist's import settings.

![Crystal Vault rendered by the sample camera in Unity](Documentation~/images/crystal-vault.png)

*Crystal Vault in Unity: three tilemaps and 24 sprite objects, including one hidden
chest. Artwork: [Kenney Tiny Dungeon](https://kenney.nl/assets/tiny-dungeon) (CC0).*

## Install

Use Unity **6000.3** and 2D Aseprite Importer **3.0.2**. In Package Manager,
choose **Install package from Git URL** and paste:

```text
https://github.com/MurilloYonamine/aseprite-level-importer.git#v0.3.0
```

For local installation, choose **Install package from disk** and select `package.json`.
UPM resolves the dependencies. No custom render pipeline is required.

## Organize your level in Aseprite

Use **one frame**. Put repeating scenery on tilemap layers, give each independent
object its own image layer, and use groups to build the Unity hierarchy.
The names below come from Crystal Vault. You can use your own.

| Scenery → Unity Tilemaps | Objects → Unity SpriteRenderers |
| --- | --- |
| ![Aseprite Timeline showing Earth, Ramparts and Fittings](Documentation~/images/aseprite-tilemaps.png) | ![Aseprite Timeline showing separate sprites in Residents](Documentation~/images/aseprite-residents.png) |
| `Earth` sits below the walls. `Ramparts` and `Fittings` share the `Masonry` group. | `Explorer` has its own pivot. The closed eye beside `Secret` makes the chest start hidden. |

[See the full Aseprite setup](Documentation~/index.md#prepare-the-artwork), including
tile size, stacking order and how to check the imported prefab.

## Try Crystal Vault

1. In **Window > Package Manager**, select **Aseprite Level Importer > Samples**
   and click **Import** next to **Crystal Vault**.
2. Under `Assets/Samples/Aseprite Level Importer/<version>/Crystal Vault/`, open
   `Crystal Vault.unity`. Set the **Game** view to **16:9** to see the whole room.
3. Select `Crystal Vault.aseprite` in the Project window and open
   **Tools > Aseprite Level Importer**. The sample already has a linked prefab,
   so you can inspect the result before importing anything again.

| Browse the Aseprite hierarchy | Search for `Residents` and edit pivots |
| --- | --- |
| ![Nested groups, tilemaps and sprite previews](Documentation~/images/hierarchy.png) | ![Filtered sprites and their X and Y pivots](Documentation~/images/layers.png) |

[Follow the illustrated walkthrough](Documentation~/index.md#crystal-vault-walkthrough)
to inspect the source, edit a pivot and check the result in the scene.

Layers and groups are discovered automatically. Profiles are optional. Create
reusable rendering settings with **Assets > Create > Aseprite > Level Import Profile**.

[User guide and tests](Documentation~/index.md) · [Changelog](CHANGELOG.md) ·
[MIT](LICENSE.md) · [MurilloYonamine](https://github.com/MurilloYonamine/)
