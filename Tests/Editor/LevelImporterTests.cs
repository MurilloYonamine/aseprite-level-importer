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
        string folder, source;
        LevelImportProfile preset;
        LevelProfile profile;

        [SetUp]
        public void SetUp()
        {
            folder = "Assets/LevelTest_" + System.Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets", Path.GetFileName(folder));
            source = folder + "/Blocks.ase";
            var package = PackageInfo.FindForAssembly(typeof(LevelImportProfile).Assembly);
            var samples = Path.Combine(package.resolvedPath, "Samples~/Default Profile");
            File.Copy(Path.Combine(samples, "Blocks.ase"), source);
            File.Copy(Path.Combine(samples, "Default Level Profile.asset"), folder + "/Preset.asset");
            AssetDatabase.ImportAsset(source, ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.ImportAsset(folder + "/Preset.asset", ImportAssetOptions.ForceSynchronousImport);
            preset = AssetDatabase.LoadAssetAtPath<LevelImportProfile>(folder + "/Preset.asset");
            profile = preset.Apply(AssetDatabase.AssetPathToGUID(source));
        }

        [TearDown]
        public void TearDown() => AssetDatabase.DeleteAsset(folder);

        [Test]
        public void ReimportKeepsReferencesAndCompensatesPivot()
        {
            var original = File.ReadAllBytes(source + ".meta");
            profile.ppu = 16;
            var prefab = LevelProcessor.Import(source, folder, profile);
            var path = LevelProcessor.Find(profile.sourceGuid);
            var prefabGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(prefab));
            var map = prefab.transform.Find("Grid/Grounds").GetComponent<Tilemap>();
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
            preset.walls.layerName = "Missing";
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
            Assert.That(prefab.transform.Find("Grid/Rock"), Is.Not.Null);
            Assert.That(prefab.transform.Find("Items/Box"), Is.Not.Null);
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
                root.Q<ObjectField>("source").value = AssetDatabase.LoadMainAssetAtPath(source);
                window.SelectTab(1);
                preview = root.Query<Image>("preview").ToList().Select(i => i.image).OfType<Texture2D>()
                    .Single(t => t.hideFlags == HideFlags.HideAndDontSave && t.width == 12);
                Assert.That(preview.filterMode, Is.EqualTo(FilterMode.Point));
                var row = root.Query<TemplateContainer>().ToList().Single(r => r.Q<Label>("name")?.text == "Box");
                var pivot = row.Q<FloatField>("x");
                Assert.That(pivot.value, Is.EqualTo(.5f));
                pivot.value = .25f;
                window.SelectTab(0);
                window.SelectTab(1);
                Assert.That(pivot.value, Is.EqualTo(.25f));
                root.Q<ToolbarSearchField>("search").value = "Wall";
                Assert.That(row.style.display.value, Is.EqualTo(DisplayStyle.None));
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
