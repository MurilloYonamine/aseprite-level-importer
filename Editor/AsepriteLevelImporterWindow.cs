/*
 * AsepriteLevelImporterWindow.cs
 * -------------------------------------------------------
 * Author: MurilloYonamine
 * Package date: December 15, 2026
 *
 * Description:
 * Display import settings, layer previews and pivot controls.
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
    public sealed class AsepriteLevelImporterWindow : EditorWindow
    {
        static string Preferences => string.IsNullOrEmpty(ProjectDefaults.Current.legacyPreferences)
            ? "AsepriteLevelImporter." : ProjectDefaults.Current.legacyPreferences;
        static readonly string[] Tabs = { "general", "layers", "render" };

        [SerializeField] string sourceGuid;
        VisualElement tool;
        VisualTreeAsset rowTemplate;
        ObjectField source;
        TextField folder;
        ToolbarSearchField search;
        Button import, locate;
        Label fileState, status;
        ScrollView scroll;
        LevelDocument document;
        LevelProfile profile;
        string snapshot;
        int tab;
        readonly List<Texture2D> previews = new();
        readonly Dictionary<LevelDocument.Layer, VisualElement> rows = new();
        string SourcePath => AssetDatabase.GUIDToAssetPath(sourceGuid ?? "");

        [MenuItem("Tools/Aseprite Level Importer")]
        public static void Open()
        {
            var window = GetWindow<AsepriteLevelImporterWindow>("Aseprite Level Importer");
            var path = AssetDatabase.GetAssetPath(Selection.activeObject);
            if (!LevelProcessor.IsSource(path)) return;
            var guid = AssetDatabase.AssetPathToGUID(path);
            if (window.sourceGuid == guid) return;
            window.sourceGuid = guid;
            if (window.source != null) window.source.value = AssetDatabase.LoadMainAssetAtPath(path);
        }

        public void CreateGUI()
        {
            minSize = new Vector2(360, 340);
            var root = rootVisualElement;
            root.Clear();
            string directory = Path.GetDirectoryName(AssetDatabase.GetAssetPath(MonoScript.FromScriptableObject(this)))
                .Replace('\\', '/') + "/";
            var layout = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(directory + nameof(AsepriteLevelImporterWindow) + ".uxml");
            var styles = AssetDatabase.LoadAssetAtPath<StyleSheet>(directory + nameof(AsepriteLevelImporterWindow) + ".uss");
            rowTemplate = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(directory + "LayerRow.uxml");
            if (!layout || !styles || !rowTemplate)
            {
                root.Add(new HelpBox("Não foi possível carregar o UXML ou USS da ferramenta.", HelpBoxMessageType.Error));
                return;
            }
            layout.CloneTree(root);
            tool = root.Q("tool");
            tool.styleSheets.Add(styles);
            tool.EnableInClassList("light", !EditorGUIUtility.isProSkin);
            tool.EnableInClassList("dark", EditorGUIUtility.isProSkin);
            tool.RegisterCallback<GeometryChangedEvent>(e => tool.EnableInClassList("compact", e.newRect.width < 440));
            tool.Q<Image>("tool-icon").image = EditorGUIUtility.ObjectContent(null, typeof(Grid)).image;
            source = tool.Q<ObjectField>("source");
            source.SetValueWithoutNotify(AssetDatabase.LoadMainAssetAtPath(SourcePath));
            source.RegisterValueChangedCallback(evt =>
            {
                sourceGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(evt.newValue));
                search.SetValueWithoutNotify("");
                Load();
            });
            scroll = tool.Q<ScrollView>("scroll");
            folder = tool.Q<TextField>("folder");
            var preset = tool.Q<ObjectField>("preset");
            preset.objectType = typeof(LevelImportProfile);
            tool.Q<Button>("apply").clicked += () =>
            {
                var selected = preset.value as LevelImportProfile;
                var next = selected ? selected.Apply(sourceGuid) : ProjectDefaults.Current.Create(sourceGuid);
                next.pivots = profile.pivots;
                Load(next, selected ? selected.outputFolder : ProjectDefaults.Current.folder);
                if (document != null && document.errors.Count == 0) Changed();
            };
            search = tool.Q<ToolbarSearchField>("search");
            search.RegisterValueChangedCallback(_ => Filter());
            fileState = tool.Q<Label>("file-state");
            status = tool.Q<Label>("status");
            import = tool.Q<Button>("import");
            locate = tool.Q<Button>("locate");
            import.clicked += Import;
            locate.clicked += () => EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(LevelProcessor.PrefabPath(snapshot)));
            tool.Q<Button>("reload").clicked += Load;
            tool.Q<Button>("browse").clicked += Browse;
            folder.RegisterValueChangedCallback(_ => Changed());
            tool.Q<IntegerField>("ppu").RegisterValueChangedCallback(e => { profile.ppu = e.newValue; Changed(); });
            tool.Q<Toggle>("automatic").RegisterValueChangedCallback(e => { profile.automatic = e.newValue; Changed(); });
            tool.Q<Toggle>("shared").RegisterValueChangedCallback(e => { profile.sharedObjectOrder = e.newValue; Changed(); });
            var fields = tool.Q("sorting").Query<DropdownField>().ToList();
            for (int i = 0; i < fields.Count; i++)
            {
                int index = i;
                fields[i].RegisterValueChangedCallback(e => { profile.sorting[index] = e.newValue; Changed(); });
                var material = tool.Q<ObjectField>("material" + i);
                material.objectType = typeof(Material);
                material.RegisterValueChangedCallback(e =>
                {
                    profile.materials[index] = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(e.newValue));
                    Changed();
                });
            }
            for (int i = 0; i < Tabs.Length; i++)
            {
                int index = i;
                tool.Q<Button>(Tabs[i] + "-tab").clicked += () => SelectTab(index);
            }
            tab = Mathf.Clamp(EditorPrefs.GetInt(Preferences + "Tab"), 0, Tabs.Length - 1);
            Load();
        }

        void Load() => Load(null, ProjectDefaults.Current.folder);

        void Load(LevelProfile applied, string outputFolder)
        {
            ClearTree();
            document = null;
            profile = null;
            snapshot = null;
            tool.Q("messages").Clear();
            import.SetEnabled(false);
            import.text = "Importar cenário";
            locate.SetEnabled(false);
            var path = SourcePath;
            bool valid = LevelProcessor.IsSource(path);
            tool.Q<Button>("reload").SetEnabled(valid);
            tool.Q("tabs").SetEnabled(false);
            SelectTab(tab);
            if (!valid)
            {
                FileState(source.value ? "Invalid" : "No file", source.value != null);
                tool.Q("messages").Add(new HelpBox("Selecione ou arraste o arquivo .ase ou .aseprite original do Project para o campo Source.", HelpBoxMessageType.Info));
                Message("Aguardando um arquivo Aseprite.");
                return;
            }
            try
            {
                snapshot = LevelProcessor.Find(sourceGuid);
                profile = applied ?? (snapshot == null ? ProjectDefaults.Current.Create(sourceGuid)
                    : LevelSnapshot.Profile(AssetImporter.GetAtPath(snapshot)));
                document = LevelDocument.Read(path, profile, snapshot);
                tool.Q<ObjectField>("preset").SetValueWithoutNotify(string.IsNullOrEmpty(profile.presetGuid)
                    ? null : AssetDatabase.LoadAssetAtPath<LevelImportProfile>(AssetDatabase.GUIDToAssetPath(profile.presetGuid)));
                folder.SetValueWithoutNotify(snapshot == null ? outputFolder
                    : Path.GetDirectoryName(snapshot).Replace('\\', '/'));
                folder.SetEnabled(snapshot == null);
                folder.tooltip = snapshot == null ? "Subpasta de Assets para o prefab e a cópia gerenciada."
                    : "Saída registrada. Mova o prefab e a cópia gerenciada juntos no Project.";
                tool.Q<Button>("browse").SetEnabled(snapshot == null);
                tool.Q<IntegerField>("ppu").SetValueWithoutNotify(profile.ppu);
                tool.Q<Toggle>("automatic").SetValueWithoutNotify(profile.automatic);
                tool.Q<Label>("filename").text = Path.GetFileName(path);
                tool.Q<Label>("filepath").text = Path.GetDirectoryName(path).Replace('\\', '/');
                tool.Q<Label>("size").text = $"{document.size.x} × {document.size.y} px";
                tool.Q<Label>("maps").text = document.layers.Count(l => l.type == LayerTypes.Tilemap).ToString();
                tool.Q<Label>("objects").text = document.layers.Count(l => l.type == LayerTypes.Normal).ToString();
                var choices = SortingLayer.layers.Select(s => s.name).ToList();
                var fields = tool.Q("sorting").Query<DropdownField>().ToList();
                for (int i = 0; i < fields.Count; i++)
                {
                    fields[i].label = profile.categories[i];
                    fields[i].tooltip = "Sorting Layer de " + profile.categories[i] + " no prefab visual.";
                    var material = tool.Q<ObjectField>("material" + i);
                    material.label = profile.categories[i];
                    material.SetValueWithoutNotify(string.IsNullOrEmpty(profile.materials[i]) ? null :
                        AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(profile.materials[i])));
                    fields[i].choices = choices;
                    fields[i].SetValueWithoutNotify(profile.sorting[i]);
                }
                var shared = tool.Q<Toggle>("shared");
                shared.SetEnabled(LevelPrefabBuilder.UsesYAxis());
                shared.SetValueWithoutNotify(shared.enabledSelf && profile.sharedObjectOrder);
                tool.Q<HelpBox>("renderer-info").text = shared.enabledSelf
                    ? "Y-Sort requer a mesma Sorting Layer e ordem do personagem."
                    : "Y-Sort inativo no Renderer2D. Usando a ordem do Aseprite dentro de cada Sorting Layer.";
                foreach (var warning in document.warnings)
                    tool.Q("messages").Add(new HelpBox(warning, HelpBoxMessageType.Warning));
                foreach (var error in document.errors)
                    tool.Q("messages").Add(new HelpBox(error, HelpBoxMessageType.Error));
                tool.Q("tabs").SetEnabled(true);
                SelectTab(tab);
                bool errors = document.errors.Count != 0;
                FileState(errors ? "Invalid" : snapshot == null ? "New" : "Registered", errors);
                import.text = snapshot == null ? "Importar cenário" : "Reimportar cenário";
                import.SetEnabled(!errors);
                locate.SetEnabled(snapshot != null && File.Exists(LevelProcessor.PrefabPath(snapshot)));
                Message(errors ? "Corrija os erros do arquivo antes de importar."
                    : snapshot == null ? "Pronto para importar." : "Configurações salvas carregadas.", errors);
            }
            catch (Exception e)
            {
                profile = null;
                FileState("Error", true);
                ShowError(e);
            }
        }

        internal void SelectTab(int index)
        {
            tab = index;
            EditorPrefs.SetInt(Preferences + "Tab", tab);
            for (int i = 0; i < Tabs.Length; i++)
            {
                tool.Q(Tabs[i] + "-tab").EnableInClassList("selected", i == tab);
                Show(tool.Q(Tabs[i]), profile != null && i == tab);
            }
            scroll.scrollOffset = Vector2.zero;
            if (tab == 1 && profile != null && rows.Count == 0) BuildTree();
        }

        void BuildTree()
        {
            var tree = tool.Q("tree");
            var parents = new Dictionary<string, VisualElement> { [""] = tree };
            foreach (var layer in document.layers.OrderBy(l => l.category))
            {
                if (!parents.TryGetValue(layer.parent, out var parent)) parent = tree;
                string name = layer.name + (layer.visible ? "" : " (oculta)");
                if (layer.type == LayerTypes.Group)
                {
                    string key = GroupKey(layer);
                    var group = new Foldout { text = name, value = EditorPrefs.GetBool(key, true) };
                    group.AddToClassList("group");
                    group.RegisterValueChangedCallback(e =>
                    {
                        if (e.target == group && string.IsNullOrWhiteSpace(search.value))
                            EditorPrefs.SetBool(key, e.newValue);
                    });
                    parents[layer.path] = group;
                    rows[layer] = group;
                    parent.Add(group);
                    continue;
                }
                var row = rowTemplate.Instantiate();
                rows[layer] = row;
                parent.Add(row);
                row.Q<Label>("name").text = name;
                row.Q<Label>("name").tooltip = layer.path;
                var image = row.Q<Image>("preview");
                image.scaleMode = ScaleMode.ScaleToFit;
                if (layer.type == LayerTypes.Tilemap)
                {
                    row.AddToClassList("tile");
                    image.image = EditorGUIUtility.ObjectContent(null, typeof(UnityEngine.Tilemaps.Tilemap)).image;
                    Show(row.Q("pivot"), false);
                    Show(row.Q("dimensions"), false);
                    continue;
                }
                image.image = EditorGUIUtility.ObjectContent(null, typeof(Sprite)).image;
                row.Q<Label>("dimensions").text = $"{layer.rect.width} × {layer.rect.height} px";
                var pivot = profile.For(layer.path);
                BindPivot(row.Q<FloatField>("x"), pivot, 0);
                BindPivot(row.Q<FloatField>("y"), pivot, 1);
            }
            Filter();
            LoadPreviews();
        }

        void BindPivot(FloatField field, LevelProfile.Pivot pivot, int axis)
        {
            field.SetValueWithoutNotify(pivot.value[axis]);
            field.RegisterValueChangedCallback(e =>
            {
                pivot.value[axis] = e.newValue;
                Changed();
            });
        }

        string GroupKey(LevelDocument.Layer layer) => Preferences + sourceGuid + "." + layer.path;

        void Filter()
        {
            string query = search.value?.Trim() ?? "";
            bool any = false;
            var matches = new HashSet<string>();
            foreach (var layer in rows.Keys)
            {
                if (layer.path.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) continue;
                string path = layer.path;
                while (matches.Add(path) && path.Contains("/"))
                    path = path.Substring(0, path.LastIndexOf('/'));
            }
            foreach (var pair in rows)
            {
                bool visible = matches.Contains(pair.Key.path);
                Show(pair.Value, visible);
                any |= visible;
                if (pair.Value is Foldout group)
                    group.SetValueWithoutNotify(query.Length > 0 || EditorPrefs.GetBool(GroupKey(pair.Key), true));
            }
            Show(tool.Q("no-results"), !any);
        }

        void LoadPreviews()
        {
            if (!rows.Keys.Any(l => l.type == LayerTypes.Normal)) return;
            try
            {
                // Read only when this tab opens. The original may not yet have a prefab or atlas.
                using var file = AsepriteReader.ReadFile(SourcePath);
                if (file == null) return;
                foreach (var cell in file.frameData[0].chunks.OfType<CellChunk>())
                {
                    if (!cell.image.IsCreated || cell.layerIndex >= document.layers.Count) continue;
                    var layer = document.layers[cell.layerIndex];
                    if (layer.type != LayerTypes.Normal || cell.width == 0 || cell.height == 0) continue;
                    float scale = Mathf.Min(1f, 72f / Mathf.Max(cell.width, cell.height));
                    int w = Mathf.Max(1, Mathf.RoundToInt(cell.width * scale));
                    int h = Mathf.Max(1, Mathf.RoundToInt(cell.height * scale));
                    var pixels = new Color32[w * h];
                    for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int sx = (2 * x + 1) * cell.width / (2 * w);
                        int sy = (2 * y + 1) * cell.height / (2 * h);
                        pixels[(h - 1 - y) * w + x] = cell.image[sy * cell.width + sx];
                    }
                    var texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
                    {
                        filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
                        hideFlags = HideFlags.HideAndDontSave
                    };
                    previews.Add(texture);
                    texture.SetPixels32(pixels);
                    texture.Apply(false, true);
                    rows[layer].Q<Image>("preview").image = texture;
                }
            }
            catch (Exception e)
            {
                tool.Q("messages").Add(new HelpBox("Miniaturas indisponíveis: " + e.Message, HelpBoxMessageType.Warning));
            }
        }

        void ClearTree()
        {
            tool?.Q("tree")?.Clear();
            rows.Clear();
            foreach (var texture in previews) DestroyImmediate(texture);
            previews.Clear();
        }

        void OnDisable() => ClearTree();

        void Browse()
        {
            var path = EditorUtility.OpenFolderPanel("Pasta de saída", Directory.Exists(folder.value) ? folder.value : "Assets", "");
            if (string.IsNullOrEmpty(path)) return;
            string relative = FileUtil.GetProjectRelativePath(path);
            if (relative.StartsWith("Assets/")) folder.value = relative;
            else Message("Escolha uma subpasta de Assets.", true);
        }

        void Import()
        {
            try
            {
                var prefab = LevelProcessor.Import(SourcePath, folder.value, profile);
                Load();
                Message("Salvo: " + AssetDatabase.GetAssetPath(prefab));
                tool.Q("dot").AddToClassList("success");
            }
            catch (Exception e) { ShowError(e); }
        }

        void ShowError(Exception e)
        {
            tool.Q("messages").Q("failure")?.RemoveFromHierarchy();
            tool.Q("messages").Add(new HelpBox(e.Message, HelpBoxMessageType.Error) { name = "failure" });
            scroll.scrollOffset = Vector2.zero;
            Message(e.Message, true);
        }

        void FileState(string text, bool error)
        {
            fileState.text = text;
            fileState.EnableInClassList("ready", !error && profile != null);
            fileState.EnableInClassList("error", error);
        }

        static void Show(VisualElement element, bool visible) =>
            element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        void Changed() => Message("Alterações pendentes. Importe para salvar.");

        void Message(string text, bool error = false)
        {
            status.text = status.tooltip = text;
            status.EnableInClassList("error", error);
            tool.Q("dot").EnableInClassList("error", error);
            tool.Q("dot").RemoveFromClassList("success");
        }
    }
}
