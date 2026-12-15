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
    internal sealed class ImporterTabBar : VisualElement
    {
        readonly Button[] buttons;
        public int Index { get; private set; }
        public event Action<int> Selected;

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

        public void Select(int index)
        {
            Index = index;
            EditorPrefs.SetInt(ImporterState.Preferences + "Tab", index);
            for (int i = 0; i < buttons.Length; i++) buttons[i].EnableInClassList("selected", i == index);
            Selected?.Invoke(index);
        }
    }
}
