/*
 * LevelPrefabBuilder.cs
 * -------------------------------------------------------
 * Author: MurilloYonamine
 * Package date: December 15, 2026
 *
 * Description:
 * Build visual tilemaps and sprite hierarchies in a preview scene.
 */

using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Aseprite;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;

namespace AsepriteLevelImporter.Editor
{
    /// <summary>Builds tilemaps and sprite hierarchies in an isolated preview scene.</summary>
    internal static class LevelPrefabBuilder
    {
        /// <summary>Checks whether the configured renderer uses a custom transparency sort axis with a positive Y component.</summary>
        internal static bool UsesYAxis()
        {
            var guid = ProjectDefaults.Current.rendererGuid;
            var renderer = string.IsNullOrEmpty(guid) ? null : AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(guid));
            if (!renderer && GraphicsSettings.currentRenderPipeline)
            {
                using var pipeline = new SerializedObject(GraphicsSettings.currentRenderPipeline);
                var list = pipeline.FindProperty("m_RendererDataList");
                int index = pipeline.FindProperty("m_DefaultRendererIndex")?.intValue ?? 0;

                if (list != null && index >= 0 && index < list.arraySize)
                {
                    renderer = list.GetArrayElementAtIndex(index).objectReferenceValue;
                }
            }

            if (!renderer && !GraphicsSettings.currentRenderPipeline)
            {
                bool usesCustomAxis = GraphicsSettings.transparencySortMode == TransparencySortMode.CustomAxis;
                bool positiveYAxis = GraphicsSettings.transparencySortAxis.y > 0;
                return usesCustomAxis && positiveYAxis;
            }

            if (!renderer) return false;

            using var data = new SerializedObject(renderer);

            var sortMode = data.FindProperty("m_TransparencySortMode")?.intValue;
            var sortAxis = data.FindProperty("m_TransparencySortAxis")?.vector3Value;

            return sortMode == (int)TransparencySortMode.CustomAxis && sortAxis?.y > 0;
        }

        /// <summary>Builds a visuals prefab from the imported snapshot and applies placement once per root branch.</summary>
        /// <param name="snapshot">Managed asset containing the palette and sprite subassets.</param>
        /// <param name="path">Destination prefab asset path.</param>
        /// <param name="profile">Scale, hierarchy, placement and rendering settings.</param>
        /// <param name="doc">Validated source hierarchy and canvas geometry.</param>
        /// <returns>The saved prefab asset.</returns>
        /// <exception cref="InvalidDataException">A required tile, sprite or material is missing or incompatible.</exception>
        /// <exception cref="IOException">Unity cannot save the prefab.</exception>
        public static GameObject Save(string snapshot, string path, LevelProfile profile, LevelDocument doc)
        {
            var palette = AssetDatabase.LoadAssetAtPath<GameObject>(snapshot);
            var source = palette ? palette.GetComponentInChildren<Tilemap>(true) : null;
            if (!source && doc.layers.Any(l => !l.excluded && l.type == LayerTypes.Tilemap))
            {
                throw new InvalidDataException("The Aseprite importer did not generate a usable tilemap.");
            }

            var sprites = AssetDatabase.LoadAllAssetsAtPath(snapshot).OfType<Sprite>().ToArray();
            bool sharedOrder = profile.sharedObjectOrder && UsesYAxis();
            var scene = EditorSceneManager.NewPreviewScene();

            try
            {
                var root = new GameObject(Path.GetFileNameWithoutExtension(path));
                SceneManager.MoveGameObjectToScene(root, scene);
                var cellSize = new Vector3(doc.tileSize.x, doc.tileSize.y, 0) / profile.ppu;
                // Snapshots created before automatic discovery used a dedicated Grid
                // branch and two object containers. Preserve their prefab paths.
                Transform legacyGrid = null;
                if (!profile.nativeHierarchy)
                {
                    legacyGrid = Child(root.transform, "Grid").transform;
                    legacyGrid.gameObject.AddComponent<Grid>().cellSize = cellSize;
                    foreach (var category in profile.categories.Skip(2).Take(2))
                        Child(root.transform, category);
                }
                foreach (var layer in doc.layers)
                {
                    if (layer.excluded) continue;
                    var parent = layer.parent == "" ? root.transform : root.transform.Find(layer.parent);
                    var name = layer.name;
                    var oldContainer = legacyGrid && layer.parent == "" ? root.transform.Find(name) : null;
                    Renderer renderer;
                    if (layer.type == LayerTypes.Tilemap)
                    {
                        if (oldContainer)
                        {
                            parent = oldContainer;
                            name += "_Tiles";
                        }
                        else if (legacyGrid && layer.parent == "") parent = legacyGrid;
                        if (!parent.TryGetComponent<Grid>(out var grid))
                            parent.gameObject.AddComponent<Grid>().cellSize = cellSize;
                        renderer = Split(source, Child(parent, name), layer, profile.ppu, doc);
                    }
                    else
                    {
                        var go = oldContainer ? oldContainer.gameObject : Child(parent, name);
                        go.SetActive(layer.visible);
                        if (layer.type == LayerTypes.Group) continue;
                        var sprite = sprites.SingleOrDefault(s => s.name == layer.spriteKey);
                        if (!sprite || sprite.pixelsPerUnit != profile.ppu)
                            throw new InvalidDataException("Missing or cropped sprite: " + layer.path);
                        var sr = go.AddComponent<SpriteRenderer>();
                        sr.sprite = sprite;
                        sr.spriteSortPoint = SpriteSortPoint.Pivot;
                        sr.color = new Color(1, 1, 1, layer.alpha);
                        var bottomLeft = new Vector2(layer.rect.x, doc.Top - layer.rect.yMax);
                        go.transform.localPosition = (bottomLeft + sprite.pivot) / profile.ppu;
                        renderer = sr;
                    }
                    renderer.enabled = layer.visible;
                    var settings = profile.Resolve(layer.path);
                    if (!string.IsNullOrEmpty(settings.material))
                    {
                        var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(settings.material));
                        if (!material) throw new InvalidDataException("Missing material for: " + layer.path);
                        renderer.sharedMaterial = material;
                    }
                    renderer.sortingLayerName = settings.sorting;
                    renderer.sortingOrder = sharedOrder && (layer.type == LayerTypes.Normal || oldContainer) ? 0 : layer.index;
                }
                if (source)
                {
                    foreach (var p in source.cellBounds.allPositionsWithin)
                    {
                        bool isInLayerRange = p.z >= 0 && p.z < doc.layers.Count;
                        bool isValidTilemapLayer = isInLayerRange && doc.layers[p.z].type == LayerTypes.Tilemap;
                        if (source.HasTile(p) && (!isInLayerRange || !isValidTilemapLayer))
                        {
                            throw new InvalidDataException("Unexpected Z coordinate in the tile palette: " + p.z);
                        }
                    }
                }

                if (profile.centerLevelAtOrigin)
                {
                    // Shift each branch once, including hidden layers, relative to the full canvas.
                    var offset = new Vector3(-doc.size.x * .5f, doc.size.y * .5f - doc.Top, 0) / profile.ppu;
                    foreach (Transform child in root.transform)
                        child.localPosition += offset;
                }

                var prefab = PrefabUtility.SaveAsPrefabAsset(root, path, out var ok);
                if (!ok || !prefab) throw new IOException("Failed to save " + path);

                return prefab;
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        static GameObject Child(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        /// <summary>Copies one palette Z slice into a tilemap and restores whole-cell and subcell offsets.</summary>
        static TilemapRenderer Split(Tilemap source, GameObject go, LevelDocument.Layer layer, int ppu, LevelDocument doc)
        {
            var map = go.AddComponent<Tilemap>();
            var renderer = go.AddComponent<TilemapRenderer>();
            map.tileAnchor = source.tileAnchor;
            map.color = source.color * new Color(1, 1, 1, layer.alpha);
            // TilePaletteGeneration truncates the cel offset to whole tiles.
            go.transform.localPosition = new Vector3(layer.rect.x % doc.tileSize.x, -(layer.rect.y % doc.tileSize.y), 0) / ppu;

            var bounds = source.cellBounds;
            var count = 0;

            for (int y = bounds.yMin; y < bounds.yMax; y++)
                for (int x = bounds.xMin; x < bounds.xMax; x++)
                {
                    var p = new Vector3Int(x, y, layer.index);
                    if (!source.HasTile(p)) continue;
                  
                    var tile = source.GetTile<Tile>(p);
                    if (!tile || !tile.sprite || tile.sprite.pixelsPerUnit != ppu || tile.colliderType != Tile.ColliderType.None)
                    {
                        throw new InvalidDataException($"Invalid tile in {layer.name}: {p}");
                    }

                    map.SetTile(new TileChangeData(new Vector3Int(x, y, 0) + doc.paletteOrigin, tile, source.GetColor(p), source.GetTransformMatrix(p)), true);
                    
                    count++;
                }

            if (count == 0 && layer.rect.width > 0)
            {
                throw new InvalidDataException($"No tiles found in {layer.name} (Z={layer.index}).");
            }

            map.CompressBounds();
            return renderer;
        }
    }
}
