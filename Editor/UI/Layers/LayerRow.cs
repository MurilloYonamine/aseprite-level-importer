/*
 * LayerRow.cs
 * Author: MurilloYonamine
 * Package date: December 15, 2026
 */

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEditor.U2D.Aseprite;
using UnityEngine;
using UnityEngine.UIElements;

namespace AsepriteLevelImporter.Editor
{
    /// <summary>Displays one layer and binds sprite pivot controls to the editable profile.</summary>
    internal sealed class LayerRow : VisualElement
    {
        /// <summary>Raised after a pivot edit updates the profile.</summary>
        public event Action PivotChanged;

        /// <summary>Creates a row from the shared template for a tilemap or image layer.</summary>
        public LayerRow(VisualTreeAsset template, LevelDocument.Layer layer, LevelProfile profile, string label)
        {
            template.CloneTree(this);
            
            this.Q<Label>("name").text = label;
            this.Q<Label>("name").tooltip = layer.path;
           
            var image = this.Q<Image>("preview");
            image.scaleMode = ScaleMode.ScaleToFit;
            if (layer.type == LayerTypes.Tilemap)
            {
                this.AddToClassList("tile");
                image.image = EditorGUIUtility.ObjectContent(null, typeof(UnityEngine.Tilemaps.Tilemap)).image;
                this.Q("pivot").Show(false);
                this.Q("dimensions").Show(false);
                return;
            }

            image.image = EditorGUIUtility.ObjectContent(null, typeof(Sprite)).image;
            this.Q<Label>("dimensions").text = $"{layer.rect.width} × {layer.rect.height} px";
           
            var pivot = profile.For(layer.path);
            BindPivot(this.Q<FloatField>("x"), pivot, 0);
            BindPivot(this.Q<FloatField>("y"), pivot, 1);
        }

        void BindPivot(FloatField field, LevelProfile.Pivot pivot, int axis)
        {
            field.SetValueWithoutNotify(pivot.value[axis]);
            field.RegisterValueChangedCallback(e =>
            {
                pivot.value[axis] = e.newValue;
                PivotChanged?.Invoke();
            });
        }
    }
}
