/*
 * GeneralTab.cs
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
    /// <summary>Displays source information and edits output, scale and import behavior.</summary>
    internal sealed class GeneralTab : VisualElement
    {
        readonly ImporterState state;
        readonly TextField folder;
        readonly ObjectField preset;

        /// <summary>Binds the general settings controls to the current window state.</summary>
        public GeneralTab(ImporterState state)
        {
            this.state = state;
            ImporterView.Clone(this, "Tabs/GeneralTab");
            folder = this.Q<TextField>("folder");
           
            preset = this.Q<ObjectField>("preset");
            preset.objectType = typeof(LevelImportProfile);

            this.Q<Button>("apply").clicked += () => state.Apply(preset.value as LevelImportProfile);
            this.Q<Button>("browse").clicked += Browse;

            folder.RegisterValueChangedCallback(e => state.SetFolder(e.newValue));
           
            this.Q<IntegerField>("ppu").RegisterValueChangedCallback(e => { state.Profile.ppu = e.newValue; state.MarkChanged(); });
            this.Q<Toggle>("automatic").RegisterValueChangedCallback(e => { state.Profile.automatic = e.newValue; state.MarkChanged(); });
            this.Q<Toggle>("hidden").RegisterValueChangedCallback(e => { state.Profile.excludeHidden = !e.newValue; state.MarkChanged(); });
            this.Q<Toggle>("center").RegisterValueChangedCallback(e => { state.Profile.centerLevelAtOrigin = e.newValue; state.MarkChanged(); });
        }

        /// <summary>Displays loaded settings and locks the output directory for registered snapshots.</summary>
        public void Refresh()
        {
            var path = state.SourcePath;
            var document = state.Document;
            var profile = state.Profile;
            var snapshot = state.Snapshot;

            if (string.IsNullOrEmpty(profile.presetGuid))
            {
                preset.SetValueWithoutNotify(null);
            }
            else
            {
                preset.SetValueWithoutNotify(AssetDatabase.LoadAssetAtPath<LevelImportProfile>(AssetDatabase.GUIDToAssetPath(profile.presetGuid)));
            }

            folder.SetValueWithoutNotify(state.Folder);
            folder.SetEnabled(snapshot == null);

            if (snapshot == null)
            {
                folder.tooltip = "Choose a folder under Assets for the prefab and managed copy.";
            }
            else
            {
                folder.tooltip = "Output already registered. Move the prefab and managed copy together in the Project window.";
            }

            this.Q<Button>("browse").SetEnabled(snapshot == null);
            this.Q<IntegerField>("ppu").SetValueWithoutNotify(profile.ppu);
            this.Q<Toggle>("automatic").SetValueWithoutNotify(profile.automatic);
            this.Q<Toggle>("hidden").SetValueWithoutNotify(!profile.excludeHidden);
            this.Q<Toggle>("center").SetValueWithoutNotify(profile.centerLevelAtOrigin);
            this.Q<Label>("filename").text = Path.GetFileName(path);
            this.Q<Label>("filepath").text = Path.GetDirectoryName(path).Replace('\\', '/');
            this.Q<Label>("size").text = $"{document.size.x} × {document.size.y} px";
            this.Q<Label>("maps").text = document.layers.Count(l => l.type == LayerTypes.Tilemap).ToString();
            this.Q<Label>("objects").text = document.layers.Count(l => l.type == LayerTypes.Normal).ToString();
        }

        void Browse()
        {
            var path = EditorUtility.OpenFolderPanel("Output Folder", Directory.Exists(folder.value) ? folder.value : "Assets", "");
            if (string.IsNullOrEmpty(path)) return;

            string relative = FileUtil.GetProjectRelativePath(path);

            if (relative.StartsWith("Assets/"))
            {
                folder.value = relative;
            }
            else
            {
                state.ReportError("Choose a subfolder of Assets.");
            }
        }
    }
}
