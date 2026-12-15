/*
 * LayerRendering.cs
 * Author: MurilloYonamine
 * Package date: December 15, 2026
 */

using System;

namespace AsepriteLevelImporter.Editor
{
    [Serializable]
    internal sealed class LayerRendering
    {
        public string path;
        public string sorting;
        public string material;
        public bool overrideMaterial;
    }
}
