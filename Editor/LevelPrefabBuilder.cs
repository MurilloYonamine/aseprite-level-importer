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
    internal static class LevelPrefabBuilder
    {
        internal static bool UsesYAxis()
        {
            var guid = ProjectDefaults.Current.rendererGuid;
            var renderer = string.IsNullOrEmpty(guid) ? null :
                AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(guid));
            if (!renderer && GraphicsSettings.currentRenderPipeline)
            {
                using var pipeline = new SerializedObject(GraphicsSettings.currentRenderPipeline);
                var list = pipeline.FindProperty("m_RendererDataList");
                int index = pipeline.FindProperty("m_DefaultRendererIndex")?.intValue ?? 0;
                if (list != null && index >= 0 && index < list.arraySize)
                    renderer = list.GetArrayElementAtIndex(index).objectReferenceValue;
            }
            if (!renderer && !GraphicsSettings.currentRenderPipeline)
                return GraphicsSettings.transparencySortMode == TransparencySortMode.CustomAxis
                    && GraphicsSettings.transparencySortAxis.y > 0;
            if (!renderer) return false;
            using var data = new SerializedObject(renderer);
            return data.FindProperty("m_TransparencySortMode")?.intValue == (int)TransparencySortMode.CustomAxis
                && data.FindProperty("m_TransparencySortAxis")?.vector3Value.y > 0;
        }

        public static GameObject Save(string snapshot, string path, LevelProfile profile, LevelDocument doc)
        {
            var materials = profile.materials.Select(guid =>
            {
                if (string.IsNullOrEmpty(guid)) return null;
                var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (!material) throw new InvalidDataException("Material ausente: " + guid);
                return material;
            }).ToArray();
            var palette = AssetDatabase.LoadAssetAtPath<GameObject>(snapshot);
            var source = palette ? palette.GetComponentInChildren<Tilemap>(true) : null;
            if (!source || source.GetUsedTilesCount() == 0)
                throw new InvalidDataException("O pacote não gerou um Tilemap utilizável.");
            var sprites = AssetDatabase.LoadAllAssetsAtPath(snapshot).OfType<Sprite>().ToArray();
            bool sharedOrder = profile.sharedObjectOrder && UsesYAxis();
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject(Path.GetFileNameWithoutExtension(path));
                SceneManager.MoveGameObjectToScene(root, scene);
                var grid = Child(root.transform, "Grid").AddComponent<Grid>();
                grid.cellSize = new Vector3(32, 32, 0) / profile.ppu;
                Child(root.transform, profile.categories[2]);
                Child(root.transform, profile.categories[3]);
                foreach (var layer in doc.layers)
                {
                    Renderer renderer;
                    if (layer.type == LayerTypes.Tilemap)
                    {
                        var parent = layer.legacy ? root.transform.Find(layer.name) : grid.transform;
                        var go = Child(parent, layer.legacy ? layer.name + "_Tiles" : layer.name);
                        if (layer.legacy) parent.gameObject.AddComponent<Grid>().cellSize = grid.cellSize;
                        renderer = Split(source, go, layer, profile.ppu, doc.paletteOrigin);
                    }
                    else
                    {
                        var go = layer.parent == "" ? root.transform.Find(layer.name).gameObject
                            : Child(root.transform.Find(layer.parent), layer.name);
                        go.SetActive(layer.visible);
                        if (layer.type == LayerTypes.Group) continue;
                        var sprite = sprites.SingleOrDefault(s => s.name == layer.spriteKey);
                        if (!sprite || sprite.pixelsPerUnit != profile.ppu)
                            throw new InvalidDataException("Sprite ausente ou recortado: " + layer.path);
                        var sr = go.AddComponent<SpriteRenderer>();
                        sr.sprite = sprite;
                        sr.spriteSortPoint = SpriteSortPoint.Pivot;
                        sr.color = new Color(1, 1, 1, layer.alpha);
                        // The official palette puts the first row at y=0 (top edge = 32 px).
                        var bottomLeft = new Vector2(layer.rect.x, 32 - layer.rect.yMax);
                        go.transform.localPosition = (bottomLeft + sprite.pivot) / profile.ppu;
                        renderer = sr;
                    }
                    renderer.enabled = layer.visible;
                    if (materials[layer.category]) renderer.sharedMaterial = materials[layer.category];
                    renderer.sortingLayerName = profile.sorting[layer.category];
                    renderer.sortingOrder = sharedOrder && layer.category >= 2 ? 0 : layer.index;
                }
                foreach (var p in source.cellBounds.allPositionsWithin)
                    if (source.HasTile(p) && (p.z < 0 || p.z >= doc.layers.Count ||
                        doc.layers[p.z].type != LayerTypes.Tilemap))
                        throw new InvalidDataException("Z inesperado na paleta: " + p.z);

                var prefab = PrefabUtility.SaveAsPrefabAsset(root, path, out var ok);
                if (!ok || !prefab) throw new IOException("Falha ao salvar " + path);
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

        static TilemapRenderer Split(Tilemap source, GameObject go, LevelDocument.Layer layer, int ppu, Vector3Int origin)
        {
            var map = go.AddComponent<Tilemap>();
            var renderer = go.AddComponent<TilemapRenderer>();
            map.tileAnchor = source.tileAnchor;
            map.color = source.color * new Color(1, 1, 1, layer.alpha);
            // TilePaletteGeneration truncates the cel offset to whole tiles.
            go.transform.localPosition = new Vector3(layer.rect.x % 32, -(layer.rect.y % 32), 0) / ppu;
            var bounds = source.cellBounds;
            var count = 0;
            for (int y = bounds.yMin; y < bounds.yMax; y++)
            for (int x = bounds.xMin; x < bounds.xMax; x++)
            {
                var p = new Vector3Int(x, y, layer.index);
                if (!source.HasTile(p)) continue;
                var tile = source.GetTile<Tile>(p);
                if (!tile || !tile.sprite || tile.sprite.pixelsPerUnit != ppu || tile.colliderType != Tile.ColliderType.None)
                    throw new InvalidDataException($"Tile inválido em {layer.name}: {p}");
                map.SetTile(new TileChangeData(new Vector3Int(x, y, 0) + origin, tile, source.GetColor(p),
                    source.GetTransformMatrix(p)), true);
                count++;
            }
            if (count == 0 && layer.rect.width > 0)
                throw new InvalidDataException($"Sem tiles em {layer.name} (Z={layer.index}).");
            map.CompressBounds();
            return renderer;
        }
    }
}
