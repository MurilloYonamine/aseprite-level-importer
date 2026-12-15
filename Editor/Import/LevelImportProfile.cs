/*
 * LevelImportProfile.cs
 * -------------------------------------------------------
 * Author: MurilloYonamine
 * Package date: December 15, 2026
 *
 * Description:
 * Define reusable import presets and optional project defaults.
 */

using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEngine;

[assembly: InternalsVisibleTo("AsepriteLevelImporter.Editor.Tests")]

namespace AsepriteLevelImporter.Editor
{
    [CreateAssetMenu(menuName = "Aseprite/Level Import Profile", fileName = "Level Profile")]
    public sealed class LevelImportProfile : ScriptableObject
    {
        [Serializable]
        public sealed class Mapping
        {
            public string layerName;
            public string sortingLayer = "Default";
            public Material material;

            public Mapping(string name) => layerName = name;
        }

        public string outputFolder = "Assets/Levels";
        [Min(1)] public int pixelsPerUnit = 32;
        public bool automatic;
        public bool sharedObjectOrder;
        public bool excludeHidden;
        [Header("Tilemaps")]
        public Mapping floor = new("Grounds");
        public Mapping walls = new("Wall");
        [Header("Object groups")]
        public Mapping decorations = new("Props");
        public Mapping interactions = new("Interactables");
        [Header("Additional paths (Group/Layer)")]
        public Mapping[] additional = Array.Empty<Mapping>();

        internal LevelProfile Apply(string sourceGuid)
        {
            var mappings = new[] { floor, walls, decorations, interactions }
                .Concat(additional ?? Array.Empty<Mapping>())
                .Where(m => m != null && !string.IsNullOrWhiteSpace(m.layerName)).ToArray();
            
            return new LevelProfile
            {
                sourceGuid = sourceGuid,
                presetGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(this)),
                ppu = pixelsPerUnit,
                automatic = automatic,
                sharedObjectOrder = sharedObjectOrder,
                excludeHidden = excludeHidden,
                categories = mappings.Select(m => m.layerName).ToArray(),
                sorting = mappings.Select(m => m.sortingLayer).ToArray(),
                materials = mappings.Select(m => m.material ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(m.material)) : "").ToArray()
            };
        }
    }

    // Project overrides stay outside the package. Import workers must be able to
    // read the compatibility keys without loading other assets during import.
    [Serializable]
    internal sealed class ProjectDefaults
    {
        private const string SETTINGS_PATH = "ProjectSettings/AsepriteLevelImporter.json";
        public static readonly ProjectDefaults Current = Read();
        public string folder = "Assets/Levels";
        public string[] sorting = { "Default", "Default", "Default", "Default" };
        public string materialGuid = "", rendererGuid = "";
        public string legacySuffix = "", legacyMarker = "", legacyOwner = "";
        public string legacySpritePrefix = "", legacyPreferences = "", legacyQueue = "";

        static ProjectDefaults Read()
        {
            var settings = new ProjectDefaults();
            if (File.Exists(SETTINGS_PATH)) JsonUtility.FromJsonOverwrite(File.ReadAllText(SETTINGS_PATH), settings);
            return settings;
        }

        public LevelProfile Create(string guid) => new()
        {
            sourceGuid = guid,
            sorting = (string[])sorting.Clone(),
            materials = Enumerable.Repeat(materialGuid, 4).ToArray()
        };
    }
}
