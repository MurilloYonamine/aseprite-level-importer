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
    internal static class ImporterView
    {
        private const string UI_ROOT = "Packages/com.murilloyonamine.aseprite-level-importer/Editor/UI/";

        public static T Load<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(UI_ROOT + path);
           
            if (!asset) throw new FileNotFoundException("Missing importer asset: " + path);
            
            return asset;
        }

        public static void Clone(VisualElement target, string path)
        {
            Load<VisualTreeAsset>(path + ".uxml").CloneTree(target);
        }

        public static void Show(this VisualElement element, bool visible)
        {
            element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
