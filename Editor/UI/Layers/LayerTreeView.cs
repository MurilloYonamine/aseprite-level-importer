/*
 * LayerTreeView.cs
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
    internal sealed class LayerTreeView : VisualElement, IDisposable
    {
        readonly LayerPreviewGenerator previews = new();
        readonly VisualTreeAsset template = ImporterView.Load<VisualTreeAsset>("Layers/LayerRow.uxml");
        readonly Dictionary<LevelDocument.Layer, VisualElement> rows = new();
        readonly ToolbarSearchField search;
        readonly ImporterState state;
        string sourceGuid;
        public event Action<string> Warning;

        public LayerTreeView(ImporterState state, ToolbarSearchField search)
        {
            this.state = state;
            this.search = search;

            ImporterView.Clone(this, "Layers/LayerTreeView");
            search.RegisterValueChangedCallback(_ => Filter());
            previews.Warning += message => Warning?.Invoke(message);
        }

        public void ResetTree()
        {
            this.Q("tree").Clear();
            rows.Clear();
            previews.Dispose();

            if (sourceGuid != state.SourceGuid) search.SetValueWithoutNotify("");

            sourceGuid = state.SourceGuid;
        }

        public void Dispose() => ResetTree();

        public void BuildTree()
        {
            if (rows.Count != 0 || state.Document == null) return;

            var document = state.Document;
            var tree = this.Q("tree");
            var parents = new Dictionary<string, VisualElement> { [""] = tree };

            foreach (var layer in document.layers)
            {
                if (!parents.TryGetValue(layer.parent, out var parent)) parent = tree;
                string name = layer.name + (layer.visible ? "" : " (hidden)");
                if (layer.type == LayerTypes.Group)
                {
                    string key = GroupKey(layer);
                    var group = new Foldout { text = name, value = EditorPrefs.GetBool(key, true) };
                    group.AddToClassList("group");
                    group.RegisterValueChangedCallback(e =>
                    {
                        if (e.target == group && string.IsNullOrWhiteSpace(search.value))
                        {
                            EditorPrefs.SetBool(key, e.newValue);
                        }
                    });

                    parents[layer.path] = group;
                    rows[layer] = group;
                    parent.Add(group);

                    continue;
                }
                var row = new LayerRow(template, layer, state.Profile, name);
                row.PivotChanged += state.MarkChanged;
                rows[layer] = row;

                parent.Add(row);
            }
            
            Filter();
            previews.Generate(state.SourcePath, document, rows);
        }

        string GroupKey(LevelDocument.Layer layer) => ImporterState.Preferences + sourceGuid + "." + layer.path;

        void Filter()
        {
            string query = search.value?.Trim() ?? "";
            bool any = false;
            var matches = new HashSet<string>();

            foreach (var layer in rows.Keys)
            {
                if (layer.path.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) continue;
                string path = layer.path;
                while (matches.Add(path) && path.Contains("/"))
                {
                    path = path.Substring(0, path.LastIndexOf('/'));
                }
            }

            foreach (var pair in rows)
            {
                bool visible = matches.Contains(pair.Key.path);
                pair.Value.Show(visible);
                any |= visible;
                if (pair.Value is Foldout group)
                {
                    group.SetValueWithoutNotify(query.Length > 0 || EditorPrefs.GetBool(GroupKey(pair.Key), true));
                }
            }
            this.Q("no-results").Show(!any);
        }
    }
}
