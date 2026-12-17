/*
 * ImporterTabBar.cs
 * Author: MurilloYonamine
 * Package date: December 15, 2026
 */

using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace AsepriteLevelImporter.Editor
{
    /// <summary>Tracks the active importer tab and remembers it between sessions.</summary>
    internal sealed class ImporterTabBar : VisualElement
    {
        readonly Button[] buttons;
        /// <summary>Zero-based index of the active tab.</summary>
        public int Index { get; private set; }
        /// <summary>Raised with the selected index after updating the tab buttons.</summary>
        public event Action<int> Selected;

        /// <summary>Binds the tab buttons and restores the last valid selection.</summary>
        public ImporterTabBar()
        {
            ImporterView.Clone(this, "Components/ImporterTabBar");
            buttons = this.Query<Button>(className: "tab").ToList().ToArray();
            for (int i = 0; i < buttons.Length; i++)
            {
                int index = i;
                buttons[i].clicked += () => Select(index);
            }
            Select(Mathf.Clamp(EditorPrefs.GetInt(ImporterState.Preferences + "Tab"), 0, buttons.Length - 1));
        }

        /// <summary>Persists the tab index, updates the highlight and notifies the window.</summary>
        public void Select(int index)
        {
            Index = index;
            EditorPrefs.SetInt(ImporterState.Preferences + "Tab", index);
            for (int i = 0; i < buttons.Length; i++) buttons[i].EnableInClassList("selected", i == index);
            Selected?.Invoke(index);
        }
    }
}
