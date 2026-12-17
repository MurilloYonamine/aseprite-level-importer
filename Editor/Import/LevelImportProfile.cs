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
    /// <summary>Stores reusable output, placement and rendering settings for Aseprite levels.</summary>
    /// <remarks>Applying a preset copies its settings. Each source keeps its own sprite pivots.</remarks>
    [CreateAssetMenu(menuName = "Aseprite/Level Import Profile", fileName = "Level Profile")]
    public sealed class LevelImportProfile : ScriptableObject
    {
        /// <summary>Associates a layer or group path with rendering defaults.</summary>
        [Serializable]
        public sealed class Mapping
        {
            /// <summary>Slash-separated path from the document root. Blank paths are ignored.</summary>
            public string layerName;
            /// <summary>Unity Sorting Layer inherited by descendants unless a more specific path overrides it.</summary>
            public string sortingLayer = "Default";
            /// <summary>Material to assign to renderers on this path.</summary>
            public Material material;

            /// <summary>Creates a mapping for the supplied layer or group path.</summary>
            /// <param name="name">Document path, for example <c>Citadel/Masonry</c>.</param>
            public Mapping(string name) => layerName = name;
        }

        /// <summary>Destination under Assets for new managed copies and prefabs.</summary>
        public string outputFolder = "Assets/Levels";
        /// <summary>Number of Aseprite pixels per Unity world unit for both sprites and tiles.</summary>
        [Min(1)] public int pixelsPerUnit = 32;
        /// <summary>Rebuilds the level when Unity reimports the original artwork.</summary>
        public bool automatic;
        /// <summary>Uses a common order for objects when the renderer sorts along the Y axis.</summary>
        public bool sharedObjectOrder;
        /// <summary>Omits hidden layers and descendants of hidden groups from the prefab.</summary>
        public bool excludeHidden;
        /// <summary>Aligns the full canvas center, including transparent margins, with the prefab root.</summary>
        public bool centerLevelAtOrigin;
        /// <summary>Optional rendering defaults for the floor path.</summary>
        [Header("Tilemaps")]
        public Mapping floor = new("Grounds");
        /// <summary>Optional rendering defaults for the wall path.</summary>
        public Mapping walls = new("Wall");
        /// <summary>Optional rendering defaults for the decoration path.</summary>
        [Header("Object groups")]
        public Mapping decorations = new("Props");
        /// <summary>Optional rendering defaults for the interactable path.</summary>
        public Mapping interactions = new("Interactables");
        /// <summary>Extra mappings for project-specific paths, including nested groups.</summary>
        [Header("Additional paths (Group/Layer)")]
        public Mapping[] additional = Array.Empty<Mapping>();

        /// <summary>Copies nonempty mappings and converts asset references to GUIDs for snapshot storage.</summary>
        /// <param name="sourceGuid">GUID of the original artwork.</param>
        /// <returns>A new profile for this source, independent of the preset asset.</returns>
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
                centerLevelAtOrigin = centerLevelAtOrigin,
                categories = mappings.Select(m => m.layerName).ToArray(),
                sorting = mappings.Select(m => m.sortingLayer).ToArray(),
                materials = mappings.Select(m => m.material ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(m.material)) : "").ToArray()
            };
        }
    }

    // Project overrides stay outside the package. Import workers must be able to
    // read the compatibility keys without loading other assets during import.
    /// <summary>Reads project settings and legacy asset identifiers from ProjectSettings/AsepriteLevelImporter.json.</summary>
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

        /// <summary>Creates per-source settings from the project defaults with canvas centering enabled.</summary>
        public LevelProfile Create(string guid) => new()
        {
            sourceGuid = guid,
            centerLevelAtOrigin = true,
            sorting = (string[])sorting.Clone(),
            materials = Enumerable.Repeat(materialGuid, 4).ToArray()
        };
    }
}
