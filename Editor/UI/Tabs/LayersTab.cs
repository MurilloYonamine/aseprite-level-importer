/*
 * LayersTab.cs
 * Author: MurilloYonamine
 * Package date: December 15, 2026
 */

using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace AsepriteLevelImporter.Editor
{
    internal sealed class LayersTab : VisualElement
    {
        public LayerTreeView Tree { get; }

        public LayersTab(ImporterState state)
        {
            ImporterView.Clone(this, "Tabs/LayersTab");
            Tree = new LayerTreeView(state, this.Q<ToolbarSearchField>("search"));
            this.Q("layers").Add(Tree);
        }
    }
}
