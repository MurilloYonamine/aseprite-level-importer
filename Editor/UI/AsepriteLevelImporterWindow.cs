/*
 * AsepriteLevelImporterWindow.cs
 * Author: MurilloYonamine
 * Package date: December 15, 2026
 */

using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace AsepriteLevelImporter.Editor
{
    /// <summary>Hosts the editor tools for configuring, importing and updating Aseprite level prefabs.</summary>
    public sealed class AsepriteLevelImporterWindow : EditorWindow
    {
        private const float COMPACT_WIDTH_THRESHOLD = 440f;

        [SerializeField] ImporterState state = new();
        ImporterHeader header;
        ImporterTabBar tabs;
        GeneralTab general;
        LayersTab layers;
        RenderingTab rendering;
        ImporterFooter footer;
        VisualElement messages;
        ScrollView scroll;

        /// <summary>Opens or focuses the importer and selects the active Project asset if it is an original Aseprite file.</summary>
        [MenuItem("Tools/Aseprite Level Importer")]
        public static void Open()
        {
            var window = GetWindow<AsepriteLevelImporterWindow>("Aseprite Level Importer");
            var path = AssetDatabase.GetAssetPath(Selection.activeObject);
            if (!LevelProcessor.IsSource(path)) return;
            var guid = AssetDatabase.AssetPathToGUID(path);
            if (window.state.SourceGuid != guid) window.state.Select(guid);
        }

        /// <summary>Rebuilds the UI Toolkit hierarchy and reconnects the window to its import state after a reload.</summary>
        public void CreateGUI()
        {
            OnDisable();
            minSize = new Vector2(360, 340);
            var root = rootVisualElement;
            root.Clear();
            try
            {
                ImporterView.Clone(root, nameof(AsepriteLevelImporterWindow));
                
                var tool = root.Q("tool");
                tool.styleSheets.Add(ImporterView.Load<StyleSheet>("Common.uss"));
                tool.EnableInClassList("light", !EditorGUIUtility.isProSkin);
                tool.EnableInClassList("dark", EditorGUIUtility.isProSkin);
                tool.RegisterCallback<GeometryChangedEvent>(e => tool.EnableInClassList("compact", e.newRect.width < COMPACT_WIDTH_THRESHOLD));

                scroll = tool.Q<ScrollView>("scroll");
                messages = tool.Q("messages");
                tool.Insert(0, header = new ImporterHeader(state));
                tool.Insert(1, tabs = new ImporterTabBar());
                
                var content = tool.Q("content");
                content.Add(general = new GeneralTab(state));
                content.Add(layers = new LayersTab(state));
                content.Add(rendering = new RenderingTab(state));
                tool.Add(footer = new ImporterFooter(state));

                layers.Tree.Warning += Warn;
                tabs.Selected += DisplayTab;
                state.Loaded += Refresh;
                state.Changed += footer.Pending;
                state.Status += Report;

                state.Reload();
            }
            catch (Exception e)
            {
                OnDisable();
                root.Clear();
                root.Add(new HelpBox(e.Message, HelpBoxMessageType.Error));
                Debug.LogException(e);
            }
        }

        void OnDisable()
        {
            if (tabs != null) tabs.Selected -= DisplayTab;

            if (layers != null)
            {
                layers.Tree.Warning -= Warn;
                layers.Tree.Dispose();
            }

            state.Loaded -= Refresh;
            state.Status -= Report;

            if (footer != null) state.Changed -= footer.Pending;
        }

        void Refresh()
        {
            layers.Tree.ResetTree();
            messages.Clear();
            header.Refresh(state);
            footer.Refresh(state);
            tabs.SetEnabled(state.Document != null);

            if (state.Document != null)
            {
                general.Refresh();
                rendering.Refresh();
                foreach (var warning in state.Document.warnings) Warn(warning);
                foreach (var error in state.Document.errors) messages.Add(new HelpBox(error, HelpBoxMessageType.Error));
            }
            else if (!state.HasSource)
            {
                messages.Add(new HelpBox("Select the original .ase or .aseprite file or drag it from the Project window into the Source field.", HelpBoxMessageType.Info));
            }

            DisplayTab(tabs.Index);
        }

        internal void SelectTab(int index) => tabs.Select(index);

        void DisplayTab(int index)
        {
            general.Show(state.Document != null && index == 0);
            layers.Show(state.Document != null && index == 1);
            rendering.Show(state.Document != null && index == 2);
            
            scroll.scrollOffset = Vector2.zero;

            if (index == 1) layers.Tree.BuildTree();
        }

        void Warn(string message) => messages.Add(new HelpBox(message, HelpBoxMessageType.Warning));

        void Report(string message, bool error)
        {
            if (error)
            {
                messages.Q("failure")?.RemoveFromHierarchy();
                messages.Add(new HelpBox(message, HelpBoxMessageType.Error) { name = "failure" });
                scroll.scrollOffset = Vector2.zero;
            }
            footer.Message(message, error, !error);
        }
    }
}
