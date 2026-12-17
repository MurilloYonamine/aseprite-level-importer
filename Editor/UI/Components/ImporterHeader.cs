/*
 * ImporterHeader.cs
 * Author: MurilloYonamine
 * Package date: December 15, 2026
 */

using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace AsepriteLevelImporter.Editor
{
    /// <summary>Connects the source asset field to the importer's current selection.</summary>
    internal sealed class ImporterHeader : VisualElement
    {
        readonly ObjectField source;
        readonly Label badge;

        /// <summary>Binds source selection to the shared window state.</summary>
        public ImporterHeader(ImporterState state)
        {
            ImporterView.Clone(this, "Components/ImporterHeader");
           
            this.Q<Image>("tool-icon").image = EditorGUIUtility.ObjectContent(null, typeof(Grid)).image;
            badge = this.Q<Label>("file-state");
            
            source = this.Q<ObjectField>("source");
            SourcePicker.Attach(source);
            source.RegisterValueChangedCallback(e => state.Select(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(e.newValue))));
        }

        /// <summary>Reflects the selected source without triggering another selection change.</summary>
        public void Refresh(ImporterState state)
        {
            source.SetValueWithoutNotify(AssetDatabase.LoadMainAssetAtPath(state.SourcePath));
            bool invalid = state.Document == null ? source.value != null : state.Document.errors.Count > 0;
            if (invalid)
            {
                badge.text = "Invalid";
            }
            else if (state.Document == null)
            {
                badge.text = "No file";
            }
            else if (state.Snapshot == null)
            {
                badge.text = "New";
            }
            else
            {
                badge.text = "Registered";
            }

            badge.EnableInClassList("ready", !invalid && state.Document != null);
            badge.EnableInClassList("error", invalid);
        }
    }
}
