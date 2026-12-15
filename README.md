# Aseprite Level Importer

Create visual Unity prefabs from static Aseprite levels. The official **2D Aseprite Importer**
provides the atlas, tiles and layer data. This Editor-only package builds separate
tilemaps and pivot-aware sprites without changing the artist's import settings.

## Install

Use Unity **6000.3** and 2D Aseprite Importer **3.0.2**. In Package Manager,
choose **Install package from Git URL** and paste:

```text
https://github.com/MurilloYonamine/aseprite-level-importer.git#v0.1.0
```

For local installation, choose **Install package from disk** and select `package.json`.
UPM resolves the dependencies. No custom render pipeline is required.

## Try the sample

1. In Package Manager, import **Default Level Profile** from Samples.
2. Select `Blocks.ase` and open **Tools > Aseprite Level Importer**.
3. In **Geral**, assign `Default Level Profile` and click **Aplicar**.
4. Check the box sprite in **Layers e pivôs**, then click **Importar cenário**.
5. Drag `Assets/Levels/Blocks_Visuals.prefab` into a scene.

The default layout expects `Grounds` and `Wall` tilemaps with embedded 32 × 32 tiles.
Use `Props` and `Interactables` groups for independent images. Create other mappings
with **Assets > Create > Aseprite > Level Import Profile**.

[User guide and tests](Documentation~/index.md) · [Changelog](CHANGELOG.md) ·
[MIT](LICENSE.md) · [MurilloYonamine](https://github.com/MurilloYonamine/)
