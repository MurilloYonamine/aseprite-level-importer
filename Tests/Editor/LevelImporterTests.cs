/*
 * LevelImporterTests.cs
 * -------------------------------------------------------
 * Author: MurilloYonamine
 * Package date: December 15, 2026
 *
 * Description:
 * Verify import, reimport, profile mappings and preview cleanup in Edit Mode.
 */

using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.UIElements;

namespace AsepriteLevelImporter.Editor.Tests
{
    public class LevelImporterTests
    {
        private const string TREE_PATH = "Outside/Plants/Tree";

        string folder, source;
        LevelImportProfile preset;
        LevelProfile profile;

        [SetUp]
        public void SetUp()
        {
            folder = "Assets/LevelTest_" + System.Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets", Path.GetFileName(folder));
            LoadFixture("Tests/Editor/Fixtures~/Blocks.ase");
            preset = ScriptableObject.CreateInstance<LevelImportProfile>();
            AssetDatabase.CreateAsset(preset, folder + "/Preset.asset");
            profile = preset.Apply(AssetDatabase.AssetPathToGUID(source));
        }

        [TearDown]
        public void TearDown() => AssetDatabase.DeleteAsset(folder);

        [Test]
        public void SourcePickerOnlyListsOriginalAsepriteFiles()
        {
            LevelProcessor.Import(source, folder, profile);
            LoadFixture("Samples~/Crystal Vault/Crystal Vault.aseprite");
            var paths = SourcePicker.Sources().Where(path => path.StartsWith(folder + "/"));
            Assert.That(paths, Is.EquivalentTo(new[] { folder + "/Blocks.ase", source }));
        }

        [Test]
        public void OrderOverridesSurviveReloadAndResetToGroupThenDocument()
        {
            var prefab = LevelProcessor.Import(source, folder, profile);
            int BoxOrder() => prefab.transform.Find("Props/Box").GetComponent<SpriteRenderer>().sortingOrder;
            int automatic = BoxOrder();
            Assert.That(automatic, Is.GreaterThan(0));
            var group = profile.Override("Props");
            group.overrideOrder = true;
            group.order = -12;
            var box = profile.Override("Props/Box");
            box.overrideOrder = true;
            box.order = 0;
            var ground = profile.Override("Grounds");
            ground.overrideOrder = true;
            ground.order = -25;
            prefab = LevelProcessor.Import(source, folder, profile);
            Assert.That(BoxOrder(), Is.Zero);
            profile = LevelSnapshot.Profile(AssetImporter.GetAtPath(LevelProcessor.Find(profile.sourceGuid)));
            profile.Override("Props/Box").overrideOrder = false;
            prefab = LevelProcessor.Import(source, folder, profile);
            Assert.That(BoxOrder(), Is.EqualTo(-12));
            Assert.That(prefab.transform.Find("Grounds").GetComponent<TilemapRenderer>().sortingOrder, Is.EqualTo(-25));
            profile.Override("Props").overrideOrder = false;
            prefab = LevelProcessor.Import(source, folder, profile);
            Assert.That(BoxOrder(), Is.EqualTo(automatic));
        }

        [Test]
        public void ReimportKeepsReferencesAndCompensatesPivot()
        {
            var original = File.ReadAllBytes(source + ".meta");
            profile.ppu = 16;
            var prefab = LevelProcessor.Import(source, folder, profile);
            var path = LevelProcessor.Find(profile.sourceGuid);
            var prefabGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(prefab));
            var map = prefab.transform.Find("Grounds").GetComponent<Tilemap>();
            Assert.That(map.GetTile<Tile>(Vector3Int.zero).colliderType, Is.EqualTo(Tile.ColliderType.None));
            Assert.That(prefab.GetComponentInChildren<Grid>().cellSize.x, Is.EqualTo(2));
            var box = prefab.GetComponentInChildren<SpriteRenderer>();
            var center = box.bounds.center;
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(box.sprite, out var guid, out long id);
            profile.For("Props/Box").value = Vector2.one;
            prefab = LevelProcessor.Import(source, folder, profile);
            box = prefab.GetComponentInChildren<SpriteRenderer>();
            Assert.That(box.sprite.pivot, Is.EqualTo(new Vector2(12, 12)));
            Assert.That(box.bounds.center, Is.EqualTo(center));
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(box.sprite, out var after, out long localId);
            Assert.That((after, localId), Is.EqualTo((guid, id)));
            Assert.That(AssetDatabase.AssetPathToGUID(LevelProcessor.PrefabPath(path)), Is.EqualTo(prefabGuid));
            Assert.That(File.ReadAllBytes(source + ".meta"), Is.EqualTo(original));
        }

        [Test]
        public void InvalidMappingKeepsLastAcceptedSnapshot()
        {
            LevelProcessor.Import(source, folder, profile);
            var path = LevelProcessor.Find(profile.sourceGuid);
            var previous = File.ReadAllBytes(path + ".meta");
            preset.walls.layerName = preset.floor.layerName;
            var invalid = preset.Apply(profile.sourceGuid);
            Assert.Throws<InvalidDataException>(() => LevelProcessor.Import(source, folder, invalid));
            Assert.That(File.ReadAllBytes(path + ".meta"), Is.EqualTo(previous));
        }

        [Test]
        public void CustomNamesAreUsedInThePrefab()
        {
            var bytes = File.ReadAllBytes(source);
            var encoding = System.Text.Encoding.GetEncoding(28591);
            var text = encoding.GetString(bytes).Replace("Wall", "Rock").Replace("Props", "Items");
            File.WriteAllBytes(source, encoding.GetBytes(text));
            AssetDatabase.ImportAsset(source, ImportAssetOptions.ForceSynchronousImport);
            preset.walls.layerName = "Rock";
            preset.decorations.layerName = "Items";
            var prefab = LevelProcessor.Import(source, folder, preset.Apply(profile.sourceGuid));
            Assert.That(prefab.transform.Find("Rock"), Is.Not.Null);
            Assert.That(prefab.transform.Find("Items/Box"), Is.Not.Null);
        }

        [Test]
        public void UnmatchedPresetNamesDoNotRestrictImportedLayers()
        {
            preset.walls.layerName = "Unused";
            var prefab = LevelProcessor.Import(source, folder, preset.Apply(profile.sourceGuid));
            Assert.That(prefab.transform.Find("Wall").GetComponent<Tilemap>(), Is.Not.Null);
        }

        [UnityEngine.TestTools.UnityTest]
        public System.Collections.IEnumerator AutomaticImportTracksChangesToOriginal()
        {
            profile.automatic = true;
            var prefab = LevelProcessor.Import(source, folder, profile);
            var path = AssetDatabase.GetAssetPath(prefab);
            var encoding = System.Text.Encoding.GetEncoding(28591);
            var text = encoding.GetString(File.ReadAllBytes(source)).Replace("Wall", "Rock");
            File.WriteAllBytes(source, encoding.GetBytes(text));
            AssetDatabase.ImportAsset(source, ImportAssetOptions.ForceSynchronousImport);
            for (int frame = 0; frame < 60; frame++)
            {
                yield return null;
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab && prefab.transform.Find("Rock")) break;
            }
            Assert.That(prefab.transform.Find("Rock"), Is.Not.Null);
            Assert.That(prefab.transform.Find("Wall"), Is.Null);
        }

        [Test]
        public void NewSpriteOnlyLevelCentersFullCanvasAtCustomScale()
        {
            LoadFixture("Tests/Editor/Fixtures~/Sprites.ase");
            profile = ProjectDefaults.Current.Create(profile.sourceGuid);
            profile.ppu = 16;
            var prefab = LevelProcessor.Import(source, folder, profile);
            Assert.That(prefab.transform.Find("Outside").localPosition, Is.EqualTo(new Vector3(-2, -1, 0)));
            profile.centerLevelAtOrigin = false;
            prefab = LevelProcessor.Import(source, folder, profile);
            Assert.That(prefab.transform.Find("Outside").localPosition, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void CenteringShiftsNestedTilesAndRootSpritesOnce()
        {
            LoadFixture("Samples~/Crystal Vault/Crystal Vault.aseprite");
            var prefab = LevelProcessor.Import(source, folder, profile);
            var gate = prefab.transform.Find("Vault gate").position;
            var tiles = prefab.transform.Find("Citadel/Masonry/Ramparts").position;
            preset.centerLevelAtOrigin = true;
            profile = preset.Apply(profile.sourceGuid);
            prefab = LevelProcessor.Import(source, folder, profile);
            profile = LevelSnapshot.Profile(AssetImporter.GetAtPath(LevelProcessor.Find(profile.sourceGuid)));
            Assert.That(profile.centerLevelAtOrigin, Is.True);
            prefab = LevelProcessor.Import(source, folder, profile);
            // Crystal Vault: 368 x 240 pixels, first tile row starts 16 pixels above zero.
            var offset = new Vector3(-184, 104, 0) / 32;
            Assert.That(prefab.transform.position, Is.EqualTo(Vector3.zero));
            Assert.That(prefab.transform.Find("Vault gate").position, Is.EqualTo(gate + offset));
            Assert.That(prefab.transform.Find("Citadel/Masonry/Ramparts").position, Is.EqualTo(tiles + offset));
        }

        [Test]
        public void CrystalVaultDiscoversNestedTilemapsAndHiddenSprites()
        {
            LoadFixture("Samples~/Crystal Vault/Crystal Vault.aseprite");
            var prefab = LevelProcessor.Import(source, folder, profile);
            Assert.That(prefab.GetComponentsInChildren<Tilemap>(true).Length, Is.EqualTo(3));
            var masonry = prefab.transform.Find("Citadel/Masonry");
            Assert.That(masonry.GetComponent<Grid>().cellSize.x, Is.EqualTo(.5f));
            Assert.That(masonry.Find("Ramparts").GetComponent<Tilemap>().GetUsedTilesCount(), Is.Positive);
            Assert.That(prefab.transform.Find("Vault gate").GetComponent<SpriteRenderer>().sprite, Is.Not.Null);
            Assert.That(prefab.GetComponentsInChildren<SpriteRenderer>(true).Length, Is.EqualTo(24));
            Assert.That(prefab.transform.Find("Residents/Secret").gameObject.activeSelf, Is.False);
            profile.excludeHidden = true;
            prefab = LevelProcessor.Import(source, folder, profile);
            Assert.That(prefab.transform.Find("Residents/Secret"), Is.Null);
        }

        [TestCase("Nested.ase")]
        [TestCase("Sprites.ase")]
        public void RootImagesAndNestedGroupsRespectOverrides(string filename)
        {
            LoadFixture("Tests/Editor/Fixtures~/" + filename);
            profile.excludeHidden = true;
            var material = new Material(Shader.Find("Sprites/Default"));
            AssetDatabase.CreateAsset(material, folder + "/Test.mat");
            var rule = profile.Override("Outside");
            rule.material = AssetDatabase.AssetPathToGUID(folder + "/Test.mat");
            rule.overrideMaterial = true;
            var prefab = LevelProcessor.Import(source, folder, profile);
            Assert.That(prefab.transform.Find("Cloud").GetComponent<SpriteRenderer>().sprite, Is.Not.Null);
            Assert.That(prefab.transform.Find("Outside/Hidden"), Is.Null);
            Assert.That(prefab.transform.Find(TREE_PATH).GetComponent<SpriteRenderer>().sharedMaterial, Is.EqualTo(material));
            if (filename == "Nested.ase")
                Assert.That(prefab.transform.Find("Outside/Plants").GetComponent<Grid>().cellSize, Is.EqualTo(new Vector3(.5f, .75f, 0)));
            profile.Override(TREE_PATH).overrideMaterial = true;
            prefab = LevelProcessor.Import(source, folder, profile);
            Assert.That(prefab.transform.Find(TREE_PATH).GetComponent<SpriteRenderer>().sharedMaterial, Is.Not.EqualTo(material));
        }

        void LoadFixture(string relativePath)
        {
            var package = PackageInfo.FindForAssembly(typeof(LevelImportProfile).Assembly);
            source = folder + "/" + Path.GetFileName(relativePath);
            File.Copy(Path.Combine(package.resolvedPath, relativePath), source);
            AssetDatabase.ImportAsset(source, ImportAssetOptions.ForceSynchronousImport);
            profile = new LevelProfile { sourceGuid = AssetDatabase.AssetPathToGUID(source) };
        }

        [Test]
        public void ApplyingPresetKeepsPivotsAndReloadRestoresAcceptedValues()
        {
            var state = new ImporterState();
            state.Select(profile.sourceGuid);
            state.Profile.For("Props/Box").value = new Vector2(.25f, .75f);
            preset.outputFolder = folder;
            preset.automatic = true;
            preset.pixelsPerUnit = 16;
            state.Apply(preset);
            Assert.That(state.Pending, Is.True);
            Assert.That(state.Folder, Is.EqualTo(folder));
            state.Import();
            Assert.That(state.Pending, Is.False);
            Assert.That(state.Profile.automatic, Is.True);
            Assert.That(state.Profile.For("Props/Box").value, Is.EqualTo(new Vector2(.25f, .75f)));
            state.Profile.ppu = 64;
            state.MarkChanged();
            state.Reload();
            Assert.That(state.Profile.ppu, Is.EqualTo(16));
            Assert.That(state.Pending, Is.False);
            Assert.That(state.PrefabPath, Is.EqualTo(folder + "/Blocks_Visuals.prefab"));
        }

        [Test]
        public void WindowLoadsSampleAndReleasesPreviews()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("EditorWindow requires graphics. Run this test without -nographics.");
            var prefix = ProjectDefaults.Current.legacyPreferences;
            var key = (string.IsNullOrEmpty(prefix) ? "AsepriteLevelImporter." : prefix) + "Tab";
            int previousTab = EditorPrefs.GetInt(key, -1);
            var window = ScriptableObject.CreateInstance<AsepriteLevelImporterWindow>();
            Texture2D preview;
            try
            {
                window.Show();
                var root = window.rootVisualElement;
                if (root.Q("tool") == null) window.CreateGUI();
                window.SelectTab(0);
                root.Q<ObjectField>("source").value = AssetDatabase.LoadMainAssetAtPath(source);
                Assert.That(root.Q<LayerRow>(), Is.Null);
                Assert.That(root.Q<Toggle>("shared").enabledSelf, Is.EqualTo(LevelPrefabBuilder.UsesYAxis()));
                Assert.That(root.Q("tool").ClassListContains("dark"), Is.EqualTo(EditorGUIUtility.isProSkin));
                window.SelectTab(1);
                preview = root.Query<Image>("preview").ToList().Select(i => i.image).OfType<Texture2D>()
                    .Single(t => t.hideFlags == HideFlags.HideAndDontSave && t.width == 12);
                Assert.That(preview.filterMode, Is.EqualTo(FilterMode.Point));
                var row = root.Query<LayerRow>().ToList().Single(r => r.Q<Label>("name")?.text == "Box");
                var pivot = row.Q<FloatField>("x");
                Assert.That(pivot.value, Is.EqualTo(.5f));
                pivot.value = .25f;
                window.SelectTab(0);
                window.SelectTab(1);
                Assert.That(pivot.value, Is.EqualTo(.25f));
                root.Q<ToolbarSearchField>("search").value = "Wall";
                Assert.That(row.style.display.value, Is.EqualTo(DisplayStyle.None));
                window.SelectTab(2);
                var orders = root.Q("orders");
                IntegerField Order(string path) => orders.Children().Single(r => r.Q<Label>().text == path).Q<IntegerField>();
                Order("Props").value = -8;
                Assert.That(Order("Props/Box").value, Is.EqualTo(-8));
                Order("Props/Box").value = 10;
                Order("Props").value = -5;
                Assert.That(Order("Props/Box").value, Is.EqualTo(10));
                window.SelectTab(1);
                window.CreateGUI();
                Assert.That(!preview, Is.True);
                Assert.That(root.Query<ImporterHeader>().ToList().Count, Is.EqualTo(1));
                Assert.That(root.Q<ObjectField>("source").value, Is.EqualTo(AssetDatabase.LoadMainAssetAtPath(source)));
                preview = root.Query<Image>("preview").ToList().Select(i => i.image).OfType<Texture2D>()
                    .Single(t => t.hideFlags == HideFlags.HideAndDontSave && t.width == 12);
            }
            finally
            {
                window.Close();
                if (previousTab < 0) EditorPrefs.DeleteKey(key);
                else EditorPrefs.SetInt(key, previousTab);
            }
            Assert.That(!preview, Is.True);
        }
    }
}
