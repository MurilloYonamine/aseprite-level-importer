/*
 * RenderingTab.cs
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
    /// <summary>Edits inherited rendering settings and per-path overrides.</summary>
    internal sealed class RenderingTab : VisualElement
    {
        readonly ImporterState state;
        LevelProfile profile => state.Profile;

        /// <summary>Connects rendering controls to the editable level settings.</summary>
        public RenderingTab(ImporterState state)
        {
            this.state = state;
            ImporterView.Clone(this, "Tabs/RenderingTab");
            this.Q<Toggle>("shared").RegisterValueChangedCallback(e =>
            {
                profile.sharedObjectOrder = e.newValue;
                UpdateFields();
            });
        }

        /// <summary>Rebuilds rendering controls for the current document hierarchy.</summary>
        public void Refresh()
        {
            var choices = SortingLayer.layers.Select(s => s.name).ToList();
            var sorting = this.Q("sorting");
            var orders = this.Q("orders");
            var materials = this.Q("materials");

            sorting.Clear();
            orders.Clear();
            materials.Clear();

            foreach (var layer in state.Document.layers)
            {
                var path = layer.path;
                var field = new DropdownField(choices, 0);
                AddField(sorting, field, path, () => profile.Override(path).sorting = "");
                field.RegisterValueChangedCallback(e =>
                {
                    profile.Override(path).sorting = e.newValue;
                    UpdateFields();
                });
                
                AddOrderField(orders, path);

                var material = new ObjectField { objectType = typeof(Material), allowSceneObjects = false };
                AddField(materials, material, path, () => profile.Override(path).overrideMaterial = false);
                material.RegisterValueChangedCallback(e =>
                {
                    var rule = profile.Override(path);
                    rule.overrideMaterial = true;
                    rule.material = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(e.newValue));
                    UpdateFields();
                });
            }

            var shared = this.Q<Toggle>("shared");
            shared.SetEnabled(LevelPrefabBuilder.UsesYAxis());
            shared.SetValueWithoutNotify(shared.enabledSelf && profile.sharedObjectOrder);
            UpdateFields(false);
            if (shared.enabledSelf)
            {
                this.Q<HelpBox>("renderer-info").text = "Y-sorting requires the same Sorting Layer and order as the character.";
            }
            else
            {
                this.Q<HelpBox>("renderer-info").text = "Y-sorting is disabled. Automatic orders follow the Aseprite layer stack.";
            }
        }

        /// <summary>Lets a group assign one order to its descendants, or a layer pin its current order.</summary>
        void AddOrderField(VisualElement parent, string path)
        {
            var row = new VisualElement();
            row.AddToClassList("row");
            var label = new Label(path) { tooltip = path };
            label.AddToClassList("grow");
            label.AddToClassList("truncate");
            row.Add(label);
            var field = new IntegerField { isDelayed = true, tooltip = "Higher values draw in front within the same Sorting Layer." };
            void SetOrder(int value)
            {
                var rule = profile.Override(path);
                rule.overrideOrder = true;
                rule.order = Mathf.Clamp(value, short.MinValue, short.MaxValue);
                UpdateFields();
            }
            field.RegisterValueChangedCallback(e => SetOrder(e.newValue));
            row.Add(new Button(() => SetOrder(field.value)) { name = "pin", tooltip = "Set a fixed order for this path and its descendants." });
            row.Add(field);
            row.Add(new Button(() => { profile.Override(path).overrideOrder = false; UpdateFields(); })
                { name = "reset", text = "\u21ba", tooltip = "Restore inherited or automatic order" });
            parent.Add(row);
        }

        void AddField<T>(VisualElement parent, BaseField<T> field, string path, Action reset)
        {
            var row = new VisualElement();
            row.AddToClassList("row");
            
            field.AddToClassList("grow");
            field.label = field.tooltip = path;
            field.labelElement.AddToClassList("truncate");

            row.Add(field);
            row.Add(new Button(() => { reset(); UpdateFields(); }) { text = "\u21ba", tooltip = "Restore the inherited value" });

            parent.Add(row);
        }

        void UpdateFields(bool changed = true)
        {
            var sorting = this.Q("sorting");
            var orders = this.Q("orders");
            bool shared = this.Q<Toggle>("shared").value;
            var materials = this.Q("materials");
           
            foreach (var layer in state.Document.layers)
            {
                var settings = profile.Resolve(layer.path);
                var rule = profile.overrides.Find(r => r.path == layer.path);
                var index = layer.index;
                
                sorting[index].Q<DropdownField>().SetValueWithoutNotify(settings.sorting);
                sorting[index].Q<Button>().SetEnabled(!string.IsNullOrEmpty(rule?.sorting));

                var row = orders[index];
                var order = row.Q<IntegerField>();
                bool automaticGroup = layer.type == LayerTypes.Group && !settings.order.HasValue;
                bool custom = rule?.overrideOrder == true;
                order.style.display = automaticGroup ? DisplayStyle.None : DisplayStyle.Flex;
                order.SetValueWithoutNotify(settings.order ?? (automaticGroup ? 0 : profile.AutomaticOrder(layer, shared)));
                var pin = row.Q<Button>("pin");
                pin.text = automaticGroup ? "Set group order" : custom ? "Custom" : settings.order.HasValue ? "Inherited" : "Auto";
                pin.SetEnabled(!custom);
                row.Q<Button>("reset").SetEnabled(custom);
               
                var materialField = materials[index].Q<ObjectField>();
                if (string.IsNullOrEmpty(settings.material))
                {
                    materialField.SetValueWithoutNotify(null);
                }
                else
                {
                    materialField.SetValueWithoutNotify(AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(settings.material)));
                }

                materials[index].Q<Button>().SetEnabled(rule?.overrideMaterial == true);
            }

            if (changed)
            {
                state.MarkChanged();
            }
        }
    }
}
