/*
 * ImporterView.cs
 * Author: MurilloYonamine
 * Package date: December 15, 2026
 */

using System.IO;
using UnityEditor;
using UnityEngine.UIElements;

namespace AsepriteLevelImporter.Editor
{
    /// <summary>Loads package UI resources and applies shared display behavior.</summary>
    internal static class ImporterView
    {
        private const string UI_ROOT = "Packages/com.murilloyonamine.aseprite-level-importer/Editor/UI/";

        /// <summary>Loads a UI asset relative to the package's Editor/UI directory.</summary>
        /// <typeparam name="T">Unity asset type expected at the given path.</typeparam>
        /// <exception cref="FileNotFoundException">The requested asset cannot be loaded as the expected type.</exception>
        public static T Load<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(UI_ROOT + path);
           
            if (!asset) throw new FileNotFoundException("Missing importer asset: " + path);
            
            return asset;
        }

        /// <summary>Appends a UXML template to the target element.</summary>
        /// <param name="target">Parent for the cloned elements.</param>
        /// <param name="path">Template path relative to Editor/UI, without the .uxml extension.</param>
        public static void Clone(VisualElement target, string path)
        {
            Load<VisualTreeAsset>(path + ".uxml").CloneTree(target);
        }

        /// <summary>Shows an element or removes it from the layout without detaching it from the visual tree.</summary>
        public static void Show(this VisualElement element, bool visible)
        {
            element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
