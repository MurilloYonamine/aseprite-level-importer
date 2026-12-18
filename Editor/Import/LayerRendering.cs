/*
 * LayerRendering.cs
 * Author: MurilloYonamine
 * Package date: December 15, 2026
 */

using System;

namespace AsepriteLevelImporter.Editor
{
    /// <summary>Overrides rendering settings for one document path and its descendants.</summary>
    [Serializable]
    internal sealed class LayerRendering
    {
        public string path;
        public string sorting;
        public bool overrideOrder;
        public int order;
        public string material;
        /// <summary>When enabled, an empty material GUID explicitly clears the inherited material.</summary>
        public bool overrideMaterial;
    }
}
