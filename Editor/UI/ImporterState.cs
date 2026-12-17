/*
 * ImporterState.cs
 * Author: MurilloYonamine
 * Package date: December 15, 2026
 */

using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace AsepriteLevelImporter.Editor
{
    /// <summary>Coordinates the selected source, editable settings and notifications for one importer window.</summary>
    [Serializable]
    internal sealed class ImporterState
    {
        [SerializeField] string sourceGuid;
        /// <summary>Asset GUID retained across editor domain reloads.</summary>
        public string SourceGuid => sourceGuid;
        /// <summary>Current asset path resolved from the selected GUID.</summary>
        public string SourcePath => AssetDatabase.GUIDToAssetPath(sourceGuid ?? "");
        /// <summary>Parsed document with validation results, or null when no document could be loaded.</summary>
        public LevelDocument Document { get; private set; }
        /// <summary>Editable settings for the loaded document, including changes not yet imported.</summary>
        public LevelProfile Profile { get; private set; }
        /// <summary>Registered managed copy path, or null before the first import.</summary>
        public string Snapshot { get; private set; }
        /// <summary>Output directory, taken from the managed copy when one already exists.</summary>
        public string Folder { get; private set; }
        /// <summary>Indicates that edits have not yet been saved by importing the level.</summary>
        public bool Pending { get; private set; }
        /// <summary>Indicates whether the selected GUID resolves to an eligible source path.</summary>
        public bool HasSource => LevelProcessor.IsSource(SourcePath);
        /// <summary>Expected prefab path, or null if there is no registered snapshot.</summary>
        public string PrefabPath => Snapshot == null ? null : LevelProcessor.PrefabPath(Snapshot);
        /// <summary>Raised after a load attempt, including when the selection is cleared or loading fails.</summary>
        public event Action Loaded;
        /// <summary>Raised when a configuration edit marks the current level as pending.</summary>
        public event Action Changed;
        /// <summary>Reports a message and a flag indicating whether it describes an error.</summary>
        public event Action<string, bool> Status;

        /// <summary>Prefix for editor preference keys, honoring legacy project settings.</summary>
        public static string Preferences
        {
            get
            {
                if (string.IsNullOrEmpty(ProjectDefaults.Current.legacyPreferences))
                {
                    return "AsepriteLevelImporter.";
                }

                return ProjectDefaults.Current.legacyPreferences;
            }
        }

        /// <summary>Selects an original asset by GUID and reloads its settings.</summary>
        public void Select(string guid)
        {
            sourceGuid = guid;
            Reload();
        }

        /// <summary>Discards pending changes and reads the saved settings or project defaults.</summary>
        public void Reload() => Load(null, ProjectDefaults.Current.folder);

        /// <summary>Replaces the current settings while retaining per-layer pivots.</summary>
        /// <param name="preset">Preset to copy, or null to restore project defaults.</param>
        public void Apply(LevelImportProfile preset)
        {
            var next = preset ? preset.Apply(sourceGuid) : ProjectDefaults.Current.Create(sourceGuid);
            next.pivots = Profile.pivots;
            Load(next, preset ? preset.outputFolder : ProjectDefaults.Current.folder);
           
            if (Document != null && Document.errors.Count == 0) MarkChanged();
        }

        void Load(LevelProfile applied, string folder)
        {
            Pending = false;
            Document = null;
            Profile = null;
            Snapshot = null;
            Folder = folder;

            try
            {
                if (HasSource)
                {
                    Snapshot = LevelProcessor.Find(sourceGuid);
                    if (Snapshot != null) Folder = Path.GetDirectoryName(Snapshot).Replace('\\', '/');
                    
                    LevelProfile profile;
                    if (applied != null)
                    {
                        profile = applied;
                    }
                    else if (Snapshot == null)
                    {
                        profile = ProjectDefaults.Current.Create(sourceGuid);
                    }
                    else
                    {
                        profile = LevelSnapshot.Profile(AssetImporter.GetAtPath(Snapshot));
                    }

                    Document = LevelDocument.Read(SourcePath, profile, Snapshot);
                    Profile = profile;
                }
            }
            catch (Exception e)
            {
                Loaded?.Invoke();
                ReportError(e.Message);
                return;
            }

            Loaded?.Invoke();
        }

        /// <summary>Updates the requested destination and marks the settings as pending.</summary>
        public void SetFolder(string value)
        {
            Folder = value;
            MarkChanged();
        }

        /// <summary>Flags unsaved edits and notifies the window.</summary>
        public void MarkChanged()
        {
            Pending = true;
            Changed?.Invoke();
        }

        /// <summary>Sends an error message to the window's status display.</summary>
        public void ReportError(string message) => Status?.Invoke(message, true);

        /// <summary>Imports pending settings and reloads the saved state on success. Failures are reported through the status event.</summary>
        public void Import()
        {
            try
            {
                var prefab = LevelProcessor.Import(SourcePath, Folder, Profile);
                Reload();
                Status?.Invoke("Saved: " + AssetDatabase.GetAssetPath(prefab), false);
            }
            catch (Exception e) { ReportError(e.Message); }
        }
    }
}
