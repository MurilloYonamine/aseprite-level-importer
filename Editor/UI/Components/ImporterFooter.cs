/*
 * ImporterFooter.cs
 * Author: MurilloYonamine
 * Package date: December 15, 2026
 */

using System.IO;
using UnityEditor;
using UnityEngine.UIElements;

namespace AsepriteLevelImporter.Editor
{
    internal sealed class ImporterFooter : VisualElement
    {
        readonly Button import, locate, reload;
        readonly Label status;
        readonly VisualElement dot;

        public ImporterFooter(ImporterState state)
        {
            ImporterView.Clone(this, "Components/ImporterFooter");
            
            import = this.Q<Button>("import");
            locate = this.Q<Button>("locate");
            reload = this.Q<Button>("reload");
            status = this.Q<Label>("status");
            dot = this.Q("dot");
            
            import.clicked += state.Import;
            reload.clicked += state.Reload;
            
            locate.clicked += () => EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(state.PrefabPath));
        }

        public void Refresh(ImporterState state)
        {
            bool errors = state.Document != null && state.Document.errors.Count > 0;
            reload.SetEnabled(state.HasSource);
            locate.SetEnabled(File.Exists(state.PrefabPath));
            
            import.SetEnabled(state.Document != null && !errors);
            import.text = state.Snapshot == null ? "Import Level" : "Reimport Level";

            string message = string.Empty;
            if (state.Document == null)
            {
                message = "Waiting for an Aseprite file.";
            }
            else if (errors)
            {
                message = "Fix the file errors before importing.";
            }
            else if (state.Snapshot == null)
            {
                message = "Ready to import.";
            }
            else
            {
                message = "Saved settings loaded.";
            }

            Message(message, errors);
        }

        public void Pending() => Message("Unsaved changes. Import to save them.");

        public void Message(string text, bool error = false, bool success = false)
        {
            status.text = status.tooltip = text;
            status.EnableInClassList("error", error);
            
            dot.EnableInClassList("error", error);
            dot.EnableInClassList("success", success);
        }
    }
}
