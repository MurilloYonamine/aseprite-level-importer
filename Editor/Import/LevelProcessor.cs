/*
 * LevelProcessor.cs
 * -------------------------------------------------------
 * Author: MurilloYonamine
 * Package date: December 15, 2026
 *
 * Description:
 * Manage snapshots, safe prefab updates and automatic reimports.
 */

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AsepriteLevelImporter.Editor
{
    /// <summary>Coordinates validation, snapshot updates and prefab generation for a source asset.</summary>
    internal static class LevelProcessor
    {
        private const int LAYOUT_VERSION = 2;
        private const string OWNER_PREFIX = "AsepriteLevel.Visuals:";
        static bool busy;

        /// <summary>Generated layout revision used to detect snapshots that need rebuilding.</summary>
        public static int LayoutVersion => LAYOUT_VERSION;
        /// <summary>Checks whether an Assets path has an original Aseprite extension and no managed suffix.</summary>
        public static bool IsSource(string path)
        {
            var isInAssets = path.StartsWith("Assets/");
            var isSnapshot = LevelSnapshot.IsSnapshot(path);
            var isAse = path.EndsWith(".ase", StringComparison.OrdinalIgnoreCase);
            var isAseprite = path.EndsWith(".aseprite", StringComparison.OrdinalIgnoreCase);

            return isInAssets && !isSnapshot && (isAse || isAseprite);
        }

        /// <summary>Enumerates managed copy paths under Assets, including legacy naming conventions.</summary>
        public static IEnumerable<string> Snapshots()
        {
            return AssetDatabase.GetAllAssetPaths().Where(p => p.StartsWith("Assets/") && LevelSnapshot.IsSnapshot(p));
        }

        /// <summary>Looks up the managed copy associated with an original asset GUID.</summary>
        /// <returns>The snapshot path, or null if the source has not been imported.</returns>
        /// <exception cref="InvalidOperationException">Multiple snapshots reference the same source.</exception>
        public static string Find(string guid)
        {
            var matches = Snapshots().Where(p => LevelSnapshot.Profile(AssetImporter.GetAtPath(p))?.sourceGuid == guid);
            return matches.SingleOrDefault();
        }

        /// <summary>Derives the sibling visuals prefab path from a current or legacy snapshot path.</summary>
        public static string PrefabPath(string snapshot)
        {
            var suffixLength = LevelSnapshot.Suffix.Length;
            if (LevelSnapshot.IsLegacy(snapshot))
            {
                suffixLength = ProjectDefaults.Current.legacySuffix.Length;
            }
            return snapshot[..^suffixLength] + "_Visuals.prefab";
        }

        /// <summary>Validates the level and creates or updates its managed copy and visuals prefab.</summary>
        /// <param name="source">Original .ase or .aseprite asset path under Assets.</param>
        /// <param name="folder">Destination for a first import. Existing outputs keep their registered location.</param>
        /// <param name="profile">Settings associated with the original source GUID.</param>
        /// <returns>The saved prefab asset, ready to instantiate.</returns>
        /// <exception cref="InvalidOperationException">Another import is active or the editor is entering or running Play Mode.</exception>
        /// <exception cref="InvalidDataException">The source, configuration or document fails validation.</exception>
        /// <exception cref="IOException">An output path conflicts with an unmanaged asset or a write fails.</exception>
        public static GameObject Import(string source, string folder, LevelProfile profile)
        {
            if (busy || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("Wait for the Unity Editor to return to Edit Mode.");
            }

            if (!IsSource(source) || !File.Exists(source) || profile.sourceGuid != AssetDatabase.AssetPathToGUID(source))
            {
                throw new InvalidDataException("Select the original .ase or .aseprite file under Assets.");
            }

            if (profile.ppu <= 0)
            {
                throw new InvalidDataException("Pixels per unit must be greater than zero.");
            }

            foreach (var pivot in profile.pivots)
            {
                if (!(pivot.value.x >= 0 && pivot.value.x <= 1 && pivot.value.y >= 0 && pivot.value.y <= 1))
                    throw new InvalidDataException("Pivot coordinates must be between 0 and 1: " + pivot.path);
            }

            var existing = Find(profile.sourceGuid);
            profile.nativeHierarchy = existing == null || LevelSnapshot.Profile(AssetImporter.GetAtPath(existing)).nativeHierarchy;
            var doc = LevelDocument.Read(source, profile, existing);
            if (doc.errors.Count != 0) throw new InvalidDataException(string.Join("\n", doc.errors));
            var names = SortingLayer.layers.Select(s => s.name).ToHashSet();
            foreach (var layer in doc.layers.Where(l => !l.excluded))
            {
                if (!names.Contains(profile.Resolve(layer.path).sorting))
                {
                    throw new InvalidDataException("Invalid Sorting Layer for: " + layer.path);
                }
            }

            folder = folder.Trim().Replace('\\', '/').TrimEnd('/');

            var segments = folder.Split('/');
            var hasDotSegment = segments.Any(segment => segment == ".");
            var hasDotDotSegment = segments.Any(segment => segment == "..");
            var hasEmptySegment = segments.Any(segment => segment == "");
            var hasEditorSegment = segments.Any(segment => segment.Equals("Editor", StringComparison.OrdinalIgnoreCase));
            var hasInvalidFileNameCharacter = segments.Any(segment => segment.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0);
            var hasInvalidSegment = hasDotSegment || hasDotDotSegment || hasEmptySegment || hasEditorSegment || hasInvalidFileNameCharacter;
            var isValidFolder = folder.StartsWith("Assets/") && !hasInvalidSegment;

            if (!isValidFolder)
            {
                throw new InvalidDataException("Choose a subfolder of Assets outside any Editor folder.");
            }


            var snapshot = existing ?? folder + "/" + Path.GetFileNameWithoutExtension(source) + LevelSnapshot.Suffix;
            var prefab = PrefabPath(snapshot);
            if (existing == null && (File.Exists(snapshot) || File.Exists(snapshot + ".meta")))
            {
                throw new IOException("The output path is already in use: " + snapshot);
            }

            var hasPrefab = File.Exists(prefab) || File.Exists(prefab + ".meta");
            var prefabImporter = AssetImporter.GetAtPath(prefab);
            var owner = LevelSnapshot.IsLegacy(existing) ? ProjectDefaults.Current.legacyOwner : OWNER_PREFIX;
            var isManagedPrefab = existing != null && prefabImporter != null &&
                prefabImporter.userData == owner + AssetDatabase.AssetPathToGUID(existing);
            if (hasPrefab && (existing == null || !isManagedPrefab))
            {
                throw new IOException("Cannot overwrite an unmanaged prefab: " + prefab);
            }

            var backups = new Dictionary<string, byte[]>();
            foreach (var file in new[] { snapshot, prefab })
            {
                foreach (var path in new[] { file, file + ".meta" })
                {
                    backups[path] = File.Exists(path) ? File.ReadAllBytes(path) : null;
                }
            }
            busy = true;


            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(snapshot));

                var bytes = File.ReadAllBytes(source);
                var changed = existing == null || !bytes.SequenceEqual(backups[snapshot]);
                if (changed) File.WriteAllBytes(snapshot, bytes);

                if (existing == null) AssetDatabase.ImportAsset(snapshot, ImportAssetOptions.ForceSynchronousImport);

                var importer = AssetImporter.GetAtPath(snapshot);
                if (!importer) throw new IOException("Failed to import " + snapshot);
                profile.layoutVersion = LAYOUT_VERSION;

                var settings = LevelSnapshot.Marker + JsonUtility.ToJson(profile);
                if (importer.userData != settings)
                {
                    importer.userData = settings;
                    EditorUtility.SetDirty(importer);
                    AssetDatabase.WriteImportSettingsIfDirty(snapshot);
                    changed = true;
                }

                if (changed) AssetDatabase.ImportAsset(snapshot, ImportAssetOptions.ForceSynchronousImport);

                var result = LevelPrefabBuilder.Save(snapshot, prefab, profile, doc);
                var output = AssetImporter.GetAtPath(prefab);
                output.userData = owner + AssetDatabase.AssetPathToGUID(snapshot);
                AssetDatabase.WriteImportSettingsIfDirty(prefab);

                return result;
            }
            catch
            {
                foreach (var file in new[] { snapshot, prefab })
                {
                    if (backups[file] == null)
                    {
                        AssetDatabase.DeleteAsset(file);
                        continue;
                    }

                    File.WriteAllBytes(file, backups[file]);
                    File.WriteAllBytes(file + ".meta", backups[file + ".meta"]);

                    AssetDatabase.ImportAsset(file, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                }
                throw;
            }
            finally
            {
                busy = false;
            }
        }
    }

    /// <summary>Queues automatic rebuilds after source changes and resumes pending work after a domain reload.</summary>
    internal sealed class LevelReimport : AssetPostprocessor
    {
        private const string QUEUE_KEY = "AsepriteLevelImporter.Pending";
        static readonly HashSet<string> Pending = new();

        [InitializeOnLoadMethod]
        static void Resume()
        {
            var oldKey = ProjectDefaults.Current.legacyQueue;
            if (!string.IsNullOrEmpty(oldKey))
            {
                foreach (var guid in SessionState.GetString(oldKey, "").Split(','))
                {
                    {
                        if (guid.Length > 0) Pending.Add(guid);
                    }
                }
                SessionState.EraseString(oldKey);
            }

            foreach (var guid in SessionState.GetString(QUEUE_KEY, "").Split(','))
            {
                if (guid.Length > 0) Pending.Add(guid);
            }

            EditorApplication.update += Flush;
        }

        static bool checkVersion = true;

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] from)
        {
            foreach (var path in imported.Where(LevelProcessor.IsSource))
            {
                Pending.Add(AssetDatabase.AssetPathToGUID(path));
            }

            if (Pending.Count == 0) return;

            SessionState.SetString(QUEUE_KEY, string.Join(",", Pending));
            EditorApplication.update -= Flush;
            if (checkVersion)
            {
                checkVersion = false;
                foreach (var path in LevelProcessor.Snapshots())
                {
                    var profile = LevelSnapshot.Profile(AssetImporter.GetAtPath(path));
                    if (profile != null && profile.automatic && profile.layoutVersion < LevelProcessor.LayoutVersion)
                    {
                        Pending.Add(profile.sourceGuid);
                    }
                }
            }

            SessionState.EraseString(QUEUE_KEY);
            EditorApplication.update += Flush;
        }

        static void Flush()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;

            EditorApplication.update -= Flush;

            var guids = Pending.ToArray();
            Pending.Clear();

            foreach (var guid in guids)
            {
                try
                {
                    var snapshot = LevelProcessor.Find(guid);
                    if (snapshot == null) continue;
                    var profile = LevelSnapshot.Profile(AssetImporter.GetAtPath(snapshot));
                    if (profile.automatic)
                    {
                        LevelProcessor.Import(AssetDatabase.GUIDToAssetPath(guid), Path.GetDirectoryName(snapshot), profile);
                    }
                }
                catch (Exception e) { Debug.LogError("Aseprite Level Importer: " + e.Message); }
            }
        }
    }
}
