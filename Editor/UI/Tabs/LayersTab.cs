/*
 * LayersTab.cs
 * Author: MurilloYonamine
 * Package date: December 15, 2026
 */

using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace AsepriteLevelImporter.Editor
{
    /// <summary>Hosts the layer search field and pivot editor.</summary>
    internal sealed class LayersTab : VisualElement
    {
        /// <summary>Layer hierarchy built on demand when this tab becomes visible.</summary>
        public LayerTreeView Tree { get; }

        /// <summary>Connects the layer tree to the tab's search field.</summary>
        public LayersTab(ImporterState state)
        {
            ImporterView.Clone(this, "Tabs/LayersTab");
            Tree = new LayerTreeView(state, this.Q<ToolbarSearchField>("search"));
            this.Q("layers").Add(Tree);
        }
    }
}
