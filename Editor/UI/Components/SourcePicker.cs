/*
 * SourcePicker.cs
 * Author: MurilloYonamine
 * Package date: December 15, 2026
 */

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace AsepriteLevelImporter.Editor
{
    /// <summary>Lists original Aseprite files in a searchable dropdown, excluding generated snapshots.</summary>
    internal sealed class SourcePicker : AdvancedDropdown
    {
        readonly ObjectField field;

        SourcePicker(ObjectField field) : base(new AdvancedDropdownState())
        {
            this.field = field;
            minimumSize = new Vector2(360, 260);
        }

        /// <summary>Routes selector clicks and keyboard activation on the source field to the filtered dropdown.</summary>
        public static void Attach(ObjectField field)
        {
            var selector = field.Q(className: ObjectField.selectorUssClassName);
            void Open() => new SourcePicker(field).Show(field.worldBound);

            field.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0 || evt.target is not VisualElement target ||
                    (target != selector && !selector.Contains(target))) return;

                evt.StopImmediatePropagation();
                Open();
            }, TrickleDown.TrickleDown);

            field.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode != KeyCode.Return && evt.keyCode != KeyCode.KeypadEnter &&
                    evt.keyCode != KeyCode.Space) return;
                evt.StopImmediatePropagation();
                Open();
            }, TrickleDown.TrickleDown);
        }

        /// <summary>Returns eligible source file paths in case-insensitive alphabetical order.</summary>
        internal static IEnumerable<string> Sources()
        {
            return AssetDatabase.GetAllAssetPaths()
                .Where(path => LevelProcessor.IsSource(path) && !AssetDatabase.IsValidFolder(path))
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase);
        }

        protected override AdvancedDropdownItem BuildRoot()
        {
            var root = new AdvancedDropdownItem("Aseprite Sources");
            root.AddChild(new AdvancedDropdownItem("None"));
            foreach (var path in Sources())
            {
                root.AddChild(new AdvancedDropdownItem(path)
                {
                    icon = AssetDatabase.GetCachedIcon(path) as Texture2D
                });
            }
            return root;
        }

        protected override void ItemSelected(AdvancedDropdownItem item)
        {
            field.value = item.name == "None" ? null : AssetDatabase.LoadMainAssetAtPath(item.name);
        }
    }
}
