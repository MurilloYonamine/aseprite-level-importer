/*
 * LevelDocument.cs
 * -------------------------------------------------------
 * Author: MurilloYonamine
 * Package date: December 15, 2026
 *
 * Description:
 * Read and validate a single-frame document and restore its tile origin.
 */

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Unity.Collections;
using UnityEditor.U2D.Aseprite;
using UnityEngine;

namespace AsepriteLevelImporter.Editor
{
    /// <summary>Stores the import settings, rendering overrides and sprite pivots for one source file.</summary>
    [Serializable]
    internal sealed class LevelProfile
    {
        /// <summary>Identifies a sprite pivot by its full layer path.</summary>
        [Serializable]
        public class Pivot
        {
            public string path;
            /// <summary>Normalized coordinates measured from the bottom left of the sprite.</summary>
            public Vector2 value = new(.5f, 0);
        }

        public string sourceGuid;
        public int layoutVersion;
        public bool automatic;
        public int ppu = 32;
        public string presetGuid;
        public string[] categories = { "Grounds", "Wall", "Props", "Interactables" };
        public string[] sorting = { "Default", "Default", "Default", "Default" };
        public string[] materials = { "", "", "", "" };
        public bool sharedObjectOrder;
        public bool excludeHidden;
        public bool centerLevelAtOrigin;
        public bool nativeHierarchy;
        public List<LayerRendering> overrides = new();
        public List<Pivot> pivots = new();

        /// <summary>Gets or creates the editable rendering rule for an exact document path.</summary>
        public LayerRendering Override(string path)
        {
            var rule = overrides.Find(r => r.path == path);
            if (rule != null) return rule;
            
            rule = new LayerRendering { path = path };
            overrides.Add(rule);

            return rule;
        }

        // Older snapshots stored parallel arrays. Match those defaults by name,
        // then apply the most specific override for each property independently.
        /// <summary>Resolves each rendering property independently, walking from the layer toward the root.</summary>
        /// <param name="path">Slash-separated layer or group path.</param>
        /// <returns>The Sorting Layer, material GUID and optional explicit order.</returns>
        public (string sorting, string material, int? order) Resolve(string path)
        {
            string sortingName = null, material = null;
            int? order = null;
            while (!string.IsNullOrEmpty(path))
            {
                var rule = overrides.Find(r => r.path == path);
                if (!string.IsNullOrEmpty(rule?.sorting)) sortingName ??= rule.sorting;
                if (rule?.overrideOrder == true) order ??= Mathf.Clamp(rule.order, short.MinValue, short.MaxValue);
                if (rule?.overrideMaterial == true) material ??= rule.material ?? "";
               
                int index = Array.IndexOf(categories, path);
                if (index >= 0)
                {
                    sortingName ??= sorting[index];
                    material ??= materials[index];
                }

                int slash = path.LastIndexOf('/');
                if (slash < 0) break;
                path = path.Substring(0, slash);
            }
            return (sortingName ?? "Default", material ?? "", order);
        }

        /// <summary>Uses document order unless an object shares order zero for Y sorting.</summary>
        public int AutomaticOrder(LevelDocument.Layer layer, bool sharedOrder)
        {
            bool legacyObject = !nativeHierarchy && layer.parent == "" &&
                                categories.Skip(2).Take(2).Contains(layer.name);
            return sharedOrder && (layer.type == LayerTypes.Normal || legacyObject) ? 0 : layer.index;
        }

        /// <summary>Gets the pivot for a layer path, creating a bottom-center pivot on first use.</summary>
        public Pivot For(string path)
        {
            var item = pivots.Find(p => p.path == path);
            if (item != null) return item;
            item = new Pivot { path = path };
            pivots.Add(item);
            return item;
        }
    }

    /// <summary>Describes one Aseprite frame in source order, including groups and excluded layers.</summary>
    internal sealed class LevelDocument
    {
        public readonly List<Layer> layers = new();
        public readonly List<string> warnings = new();
        public readonly List<string> errors = new();
        public Vector2Int size;
        public Vector2Int tileSize;
        /// <summary>Y coordinate of the canvas top in pixels, relative to the first tile row or the sprite-only canvas bottom.</summary>
        public int Top => tileSize.y == 0 ? size.y : tileSize.y;
        /// <summary>Cell offset that restores the margins removed by Unity's tile palette generation.</summary>
        public Vector3Int paletteOrigin;
        bool hasTiles;

        // GridPaletteUtility aligns the leftmost occupied column and the top
        // occupied row across all layers to (0, 0), ignoring empty cel margins.
        // 3.0.2 exposes the decoded indices only as an internal CellChunk property.
        static readonly PropertyInfo TileIndices = typeof(CellChunk).GetProperty("tileIndices", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        /// <summary>Tracks occupied cells to recover the palette origin without counting empty cel margins.</summary>
        void IncludeTiles(CellChunk cell)
        {
            if (TileIndices?.GetValue(cell) is not NativeArray<uint> ids || !ids.IsCreated || ids.Length != cell.width * cell.height)
            {
                throw new InvalidDataException("Could not read tile indices from the Aseprite importer.");
            }

            for (int i = 0; i < ids.Length; i++)
            {
                if (ids[i] == 0) continue;

                int x = cell.posX / tileSize.x + i % cell.width;
                int y = -(cell.posY / tileSize.y + i / cell.width);

                if (!hasTiles || x < paletteOrigin.x) paletteOrigin.x = x;
                if (!hasTiles || y > paletteOrigin.y) paletteOrigin.y = y;

                hasTiles = true;
            }
        }

        /// <summary>Describes a source layer, its hierarchy path and the cel used to build its visual.</summary>
        internal class Layer
        {
            public int index;
            public string name, path, parent;
            public LayerTypes type;
            public float alpha;
            public bool visible;
            public RectInt rect;
            /// <summary>Indicates that the layer should be omitted rather than imported in a hidden state.</summary>
            public bool excluded;
            public string spriteKey;
        }

        /// <summary>Reads the hierarchy and validates it against the requested import settings.</summary>
        /// <param name="path">Path to the single-frame Aseprite file.</param>
        /// <param name="profile">Settings used to validate mappings and filter hidden layers.</param>
        /// <param name="snapshot">Existing managed copy path, or null for a first import.</param>
        /// <returns>The document with warnings and validation errors for the importer to display.</returns>
        /// <exception cref="InvalidDataException">The frame count, file length or layer hierarchy is invalid.</exception>
        public static LevelDocument Read(string path, LevelProfile profile, string snapshot)
        {
            var categories = profile.categories;
            var prefix = LevelSnapshot.IsLegacy(snapshot) ? ProjectDefaults.Current.legacySpritePrefix : "Sprite:";

            using var file = AsepriteReader.ReadFile(path);
            if (file == null || file.fileSize != new FileInfo(path).Length || file.noOfFrames != 1)
            {
                throw new InvalidDataException("Expected a valid single-frame Aseprite document.");
            }

            var doc = new LevelDocument { size = new Vector2Int(file.width, file.height) };
            if (categories.Distinct().Count() != categories.Length || categories.Any(string.IsNullOrWhiteSpace))
            {
                doc.errors.Add("Mapping paths must be unique and nonempty.");
            }

            // ASE header flags (offset 14, note 6). AsepriteReader doesn't expose
            // them. Older writers store zero in unused group opacity fields.

            using var header = new BinaryReader(File.OpenRead(path));
            header.BaseStream.Position = 14;

            var flags = header.ReadUInt32();
            bool hasOpacity = (flags & 1) != 0;
            bool hasGroupBlend = (flags & 2) != 0;
            var chunks = file.frameData[0].chunks;
            var cells = chunks.OfType<CellChunk>().ToDictionary(c => (int)c.layerIndex);
            var sets = chunks.OfType<TilesetChunk>().ToDictionary(t => t.tileSetId);
            var stack = new List<string>();
            var paths = new HashSet<string>();
            var excluded = new HashSet<string>();
            var names = new HashSet<string>();

            foreach (var raw in chunks.OfType<LayerChunk>())
            {
                if (raw.childLevel > stack.Count)
                {
                    throw new InvalidDataException("Invalid Aseprite layer hierarchy.");
                }

                stack.RemoveRange(raw.childLevel, stack.Count - raw.childLevel);
                bool useBlend = raw.layerType != LayerTypes.Group || hasGroupBlend;
                var layer = new Layer
                {
                    index = doc.layers.Count,
                    type = raw.layerType,
                    name = raw.name,
                    parent = string.Join("/", stack),
                    alpha = hasOpacity && useBlend ? raw.opacity / 255f : 1f,
                    visible = (raw.flags & LayerFlags.Visible) != 0
                };

                stack.Add(raw.name);

                layer.path = string.Join("/", stack);
                layer.spriteKey = prefix + layer.path;
                layer.excluded = profile.excludeHidden && (!layer.visible || excluded.Contains(layer.parent));

                if (layer.excluded)
                {
                    excluded.Add(layer.path);
                }
                doc.layers.Add(layer);

                if (string.IsNullOrWhiteSpace(raw.name) || raw.name.Contains("/") || !paths.Add(layer.path))
                {
                    doc.errors.Add("Invalid or duplicate layer name: " + layer.path);
                }

                if (!layer.excluded && useBlend && raw.blendMode != BlendModes.Normal)
                {
                    doc.errors.Add(layer.path + ": set the blend mode to Normal.");
                }

                if (layer.type == LayerTypes.Group)
                {
                    if (!layer.excluded && layer.alpha < 1)
                    {
                        doc.errors.Add(layer.path + ": set the group opacity to 100%.");
                    }
                    continue;
                }

                stack.RemoveAt(stack.Count - 1);

                if (layer.excluded && layer.type != LayerTypes.Tilemap) continue;

                if (!cells.TryGetValue(layer.index, out var cell))
                {
                    if (layer.type == LayerTypes.Normal)
                    {
                        doc.errors.Add(layer.path + ": the layer has no image.");
                    }
                    else
                    {
                        doc.warnings.Add(layer.path + ": the tilemap is empty.");
                    }

                    continue;
                }

                layer.alpha *= cell.opacity / 255f;
                layer.rect = new RectInt(cell.posX, cell.posY, cell.width, cell.height);

                if (layer.type == LayerTypes.Tilemap)
                {
                    if (!sets.TryGetValue(raw.tileSetIndex, out var set) || set.width == 0 || set.height == 0)
                    {
                        throw new InvalidDataException(layer.path + ": expected an embedded tileset.");
                    }

                    var dimensions = new Vector2Int(set.width, set.height);
                    if (doc.tileSize != Vector2Int.zero && doc.tileSize != dimensions)
                    {
                        throw new InvalidDataException("All tilesets must use the same tile dimensions.");
                    }

                    doc.tileSize = dimensions;
                    doc.IncludeTiles(cell);
                }
                else if (!cell.image.IsCreated || !names.Add(layer.name))
                {
                    doc.errors.Add(layer.path + ": provide an image with a unique name in this document.");
                }
            }

            if (!doc.layers.Any(l => !l.excluded && l.type != LayerTypes.Group))
            {
                doc.errors.Add("No layers are available to import.");
            }
            return doc;
        }
    }
}
