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
    [Serializable]
    internal sealed class ImporterState
    {
        [SerializeField] string sourceGuid;
        public string SourceGuid => sourceGuid;
        public string SourcePath => AssetDatabase.GUIDToAssetPath(sourceGuid ?? "");
        public LevelDocument Document { get; private set; }
        public LevelProfile Profile { get; private set; }
        public string Snapshot { get; private set; }
        public string Folder { get; private set; }
        public bool Pending { get; private set; }
        public bool HasSource => LevelProcessor.IsSource(SourcePath);
        public string PrefabPath => Snapshot == null ? null : LevelProcessor.PrefabPath(Snapshot);
        public event Action Loaded;
        public event Action Changed;
        public event Action<string, bool> Status;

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

        public void Select(string guid)
        {
            sourceGuid = guid;
            Reload();
        }

        public void Reload() => Load(null, ProjectDefaults.Current.folder);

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

        public void SetFolder(string value)
        {
            Folder = value;
            MarkChanged();
        }

        public void MarkChanged()
        {
            Pending = true;
            Changed?.Invoke();
        }

        public void ReportError(string message) => Status?.Invoke(message, true);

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
