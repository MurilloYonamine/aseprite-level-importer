/*
 * LevelSnapshot.cs
 * -------------------------------------------------------
 * Author: MurilloYonamine
 * Package date: December 15, 2026
 *
 * Description:
 * Configure the official importer and create stable sprite subassets.
 */

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D;
using UnityEditor.U2D.Aseprite;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace AsepriteLevelImporter.Editor
{
    // Only the managed copy has this marker. The artist's importer stays untouched.
    internal sealed class LevelSnapshot : AssetPostprocessor
    {
        private const string MARKER = "AsepriteLevel.v1:";
        private const string SUFFIX = ".AsepriteLevel.ase";
        static ProjectDefaults Defaults => ProjectDefaults.Current;
        public static string Marker => MARKER;
        public static string Suffix => SUFFIX;
        public static bool IsLegacy(string path)
        {
            bool hasLegacySuffix = !string.IsNullOrEmpty(Defaults.legacySuffix);
            bool hasPath = path != null;
            bool hasMatchingSuffix = hasPath && hasLegacySuffix && path.EndsWith(Defaults.legacySuffix, StringComparison.Ordinal);

            if (hasMatchingSuffix)
            {
                return true;
            }
            else
            {
                return false;
            }
        }

        public static bool IsSnapshot(string path)
        {
            return path.EndsWith(SUFFIX) || IsLegacy(path);
        }

        public static LevelProfile Profile(AssetImporter importer)
        {
            if (!importer) return null;
            return Decode(importer.userData);
        }

        internal static LevelProfile Decode(string data)
        {
            if (string.IsNullOrEmpty(data)) return null;
            var marker = data.StartsWith(MARKER) ? MARKER : Defaults.legacyMarker;
            if (string.IsNullOrEmpty(marker) || !data.StartsWith(marker)) return null;
            var profile = marker == MARKER ? new LevelProfile() : Defaults.Create("");
            JsonUtility.FromJsonOverwrite(data.Substring(marker.Length), profile);
            return profile;
        }

        void OnPreprocessAsset()
        {
            if (!IsSnapshot(assetPath) || assetImporter is not AsepriteImporter importer) return;

            var profile = Profile(importer);
            if (profile == null) return;

            importer.importMode = FileImportModes.TileSet;
            importer.spritePixelsPerUnit = profile.ppu;
            importer.includeHiddenLayers = true;
            importer.generatePhysicsShape = false;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.OnPostAsepriteImport -= Finish;
            importer.OnPostAsepriteImport += Finish;
        }

        static void Finish(AsepriteImporter.ImportEventArgs args)
        {
            var profile = Profile(args.importer);
            var objects = new List<Object>();
            args.context.GetObjects(objects);
            foreach (var tile in objects.OfType<Tile>()) tile.colliderType = Tile.ColliderType.None;

            // Tile Set mode packs image cels with tile-relative pivots.
            // Reuse the atlas to create one sprite per object with its own pivot.
            var doc = LevelDocument.Read(args.context.assetPath, profile, args.context.assetPath);
            var map = objects.OfType<GameObject>().Select(g => g.GetComponentInChildren<Tilemap>(true)).FirstOrDefault(m => m);
            if (map) ClipEdges(args, doc, map, profile.sourceGuid);

            foreach (var layer in doc.layers.Where(l => !l.excluded && l.type == LayerTypes.Normal))
            {
                var original = objects.OfType<Sprite>().SingleOrDefault(s => s.name == layer.name);
                if (!original || original.rect.size != (Vector2)layer.rect.size) continue;

                var sprite = Sprite.Create(original.texture, original.rect, profile.For(layer.path).value, profile.ppu, 0, SpriteMeshType.FullRect);

                sprite.name = layer.spriteKey;
                sprite.SetSpriteID(new GUID(Hash128.Compute(profile.sourceGuid + layer.spriteKey).ToString()));

                args.context.AddObjectToAsset(layer.spriteKey, sprite);
            }
        }

        // Aseprite clips to the canvas; Unity's palette always draws complete tiles.
        // Only partially visible edge tiles need a second rect on the same atlas.
        static void ClipEdges(AsepriteImporter.ImportEventArgs args, LevelDocument doc, Tilemap map, string guid)
        {
            var variants = new Dictionary<string, Tile>();
            foreach (var pos in map.cellBounds.allPositionsWithin)
            {
                var tile = map.GetTile<Tile>(pos);
                if (!tile || !tile.sprite) continue;
                var cel = doc.layers[pos.z].rect;
                var sprite = tile.sprite;
                var canvas = pos + doc.paletteOrigin;
                var size = doc.tileSize;

                var center = new Vector2(
                    x: size.x * canvas.x + cel.x % size.x + size.x * 0.5f,
                    y: -size.y * canvas.y + cel.y % size.y + size.y * 0.5f
                );

                var rect = sprite.rect;
                int left = Mathf.Max(0, Mathf.RoundToInt(sprite.pivot.x - center.x));
                int bottom = Mathf.Max(0, Mathf.RoundToInt(center.y + sprite.pivot.y - doc.size.y));
                int right = Mathf.Max(0, Mathf.RoundToInt(center.x - sprite.pivot.x + rect.width - doc.size.x));
                int top = Mathf.Max(0, Mathf.RoundToInt(rect.height - sprite.pivot.y - center.y));

                if (left + bottom + right + top == 0) continue;

                rect.xMin += left;
                rect.yMin += bottom;
                rect.xMax -= right;
                rect.yMax -= top;

                if (rect.width <= 0 || rect.height <= 0)
                {
                    map.SetTile(pos, null);
                    continue;
                }

                string key = $"Edge:{sprite.name}:{left}:{bottom}:{right}:{top}";
                if (!variants.TryGetValue(key, out var clipped))
                {
                    var pivot = (sprite.pivot - new Vector2(left, bottom)) / rect.size;
                    var image = Sprite.Create(sprite.texture, rect, pivot, sprite.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                    image.name = key;
                    image.SetSpriteID(new GUID(Hash128.Compute(guid + key).ToString()));
                    
                    args.context.AddObjectToAsset(key, image);

                    clipped = Object.Instantiate(tile);
                    clipped.name = key + ":Tile";
                    clipped.sprite = image;

                    args.context.AddObjectToAsset(clipped.name, clipped);
                    variants.Add(key, clipped);
                }

                map.SetTile(new TileChangeData(pos, clipped, map.GetColor(pos), map.GetTransformMatrix(pos)), true);
            }
        }
    }
}
