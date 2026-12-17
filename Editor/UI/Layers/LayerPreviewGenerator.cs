/*
 * LayerPreviewGenerator.cs
 * Author: MurilloYonamine
 * Package date: December 15, 2026
 */

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEditor.U2D.Aseprite;
using UnityEngine;
using UnityEngine.UIElements;

namespace AsepriteLevelImporter.Editor
{
    /// <summary>Owns temporary point-filtered thumbnails generated from Aseprite cel pixels.</summary>
    internal sealed class LayerPreviewGenerator : IDisposable
    {
        readonly List<Texture2D> previews = new();
        /// <summary>Reports preview generation problems without preventing level configuration.</summary>
        public event Action<string> Warning;

        /// <summary>Reads image cels on demand and attaches thumbnails to the corresponding rows.</summary>
        /// <remarks>The generator owns the textures until disposal. No texture assets are written to disk.</remarks>
        public void Generate(string path, LevelDocument document, Dictionary<LevelDocument.Layer, VisualElement> rows)
        {
            if (!rows.Keys.Any(l => l.type == LayerTypes.Normal)) return;

            try
            {
                // Read only when this tab opens. The original may not yet have a prefab or atlas.
                using var file = AsepriteReader.ReadFile(path);
                if (file == null) return;
                
                foreach (var cell in file.frameData[0].chunks.OfType<CellChunk>())
                {
                    if (!cell.image.IsCreated || cell.layerIndex >= document.layers.Count) continue;
                   
                    var layer = document.layers[cell.layerIndex];
                    if (layer.type != LayerTypes.Normal || cell.width == 0 || cell.height == 0) continue;
                    
                    float scale = Mathf.Min(1f, 72f / Mathf.Max(cell.width, cell.height));
                    
                    int w = Mathf.Max(1, Mathf.RoundToInt(cell.width * scale));
                    int h = Mathf.Max(1, Mathf.RoundToInt(cell.height * scale));
                   
                    var pixels = new Color32[w * h];
                    for (int y = 0; y < h; y++)
                    {
                        for (int x = 0; x < w; x++)
                        {
                            int sx = (2 * x + 1) * cell.width / (2 * w);
                            int sy = (2 * y + 1) * cell.height / (2 * h);
                            pixels[(h - 1 - y) * w + x] = cell.image[sy * cell.width + sx];
                        }
                    }

                    var texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
                    {
                        filterMode = FilterMode.Point,
                        wrapMode = TextureWrapMode.Clamp,
                        hideFlags = HideFlags.HideAndDontSave
                    };

                    previews.Add(texture);
                    texture.SetPixels32(pixels);
                    texture.Apply(false, true);
                    rows[layer].Q<Image>("preview").image = texture;
                }
            }
            catch (Exception e)
            {
                Warning?.Invoke("Layer previews are unavailable: " + e.Message);
            }
        }

        /// <summary>Destroys all temporary textures created by this generator.</summary>
        public void Dispose()
        {
            foreach (var texture in previews)
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }

            previews.Clear();
        }
    }
}
