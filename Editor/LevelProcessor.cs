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
    internal static class LevelProcessor
    {
        public const int LayoutVersion = 2;
        const string Owner = "AsepriteLevel.Visuals:";
        static bool busy;

        public static bool IsSource(string path) => path.StartsWith("Assets/") &&
            !LevelSnapshot.IsSnapshot(path) &&
            (path.EndsWith(".ase", StringComparison.OrdinalIgnoreCase) ||
             path.EndsWith(".aseprite", StringComparison.OrdinalIgnoreCase));

        public static IEnumerable<string> Snapshots() =>
            AssetDatabase.GetAllAssetPaths().Where(p => p.StartsWith("Assets/") && LevelSnapshot.IsSnapshot(p));

        public static string Find(string guid)
        {
            var matches = Snapshots().Where(p =>
                LevelSnapshot.Profile(AssetImporter.GetAtPath(p))?.sourceGuid == guid);
            return matches.SingleOrDefault();
        }

        public static string PrefabPath(string snapshot) =>
            snapshot[..^(LevelSnapshot.IsLegacy(snapshot) ? ProjectDefaults.Current.legacySuffix.Length
                : LevelSnapshot.Suffix.Length)] + "_Visuals.prefab";

        public static GameObject Import(string source, string folder, LevelProfile profile)
        {
            if (busy || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("Aguarde o Editor em Edit Mode.");
            }

            if (!IsSource(source) || !File.Exists(source) || profile.sourceGuid != AssetDatabase.AssetPathToGUID(source))
            {
                throw new InvalidDataException("Selecione o original .ase ou .aseprite em Assets.");
            }

            if (profile.ppu <= 0 || profile.sorting.Any(n => !SortingLayer.layers.Any(s => s.name == n)))
            {
                throw new InvalidDataException("Verifique o PPU e as Sorting Layers.");
            }

            foreach (var pivot in profile.pivots)
            {
                if (!(pivot.value.x >= 0 && pivot.value.x <= 1 && pivot.value.y >= 0 && pivot.value.y <= 1))
                    throw new InvalidDataException("Pivot fora de 0–1: " + pivot.path);
            }

            var existing = Find(profile.sourceGuid);
            var doc = LevelDocument.Read(source, profile, existing);
            if (doc.errors.Count != 0) throw new InvalidDataException(string.Join("\n", doc.errors));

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
                throw new InvalidDataException("Use uma subpasta de Assets fora de Editor.");
            }


            var snapshot = existing ?? folder + "/" + Path.GetFileNameWithoutExtension(source) + LevelSnapshot.Suffix;
            var prefab = PrefabPath(snapshot);
            if (existing == null && (File.Exists(snapshot) || File.Exists(snapshot + ".meta")))
            {
                throw new IOException("Saída já ocupada: " + snapshot);
            }

            var hasPrefab = File.Exists(prefab) || File.Exists(prefab + ".meta");
            var prefabImporter = AssetImporter.GetAtPath(prefab);
            var owner = LevelSnapshot.IsLegacy(existing) ? ProjectDefaults.Current.legacyOwner : Owner;
            var isManagedPrefab = existing != null && prefabImporter != null &&
                prefabImporter.userData == owner + AssetDatabase.AssetPathToGUID(existing);
            if (hasPrefab && (existing == null || !isManagedPrefab))
            {
                throw new IOException("Prefab não gerenciado: " + prefab);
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
                if (!importer) throw new IOException("Falha ao importar " + snapshot);
                profile.layoutVersion = LayoutVersion;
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
            finally { busy = false; }
        }
    }

    internal sealed class LevelReimport : AssetPostprocessor
    {
        const string QueueKey = "AsepriteLevelImporter.Pending";
        static readonly HashSet<string> Pending = new();

        [InitializeOnLoadMethod]
        static void Resume()
        {
            var oldKey = ProjectDefaults.Current.legacyQueue;
            if (!string.IsNullOrEmpty(oldKey))
            {
                foreach (var guid in SessionState.GetString(oldKey, "").Split(','))
                    if (guid.Length > 0) Pending.Add(guid);
                SessionState.EraseString(oldKey);
            }
            foreach (var guid in SessionState.GetString(QueueKey, "").Split(','))
                if (guid.Length > 0) Pending.Add(guid);
            EditorApplication.update += Flush;
        }

        static bool checkVersion = true;

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] from)
        {
            foreach (var path in imported.Where(LevelProcessor.IsSource))
                Pending.Add(AssetDatabase.AssetPathToGUID(path));
            if (Pending.Count == 0) return;
            SessionState.SetString(QueueKey, string.Join(",", Pending));
            EditorApplication.update -= Flush;
            if (checkVersion)
            {
                checkVersion = false;
                foreach (var path in LevelProcessor.Snapshots())
                {
                    var profile = LevelSnapshot.Profile(AssetImporter.GetAtPath(path));
                    if (profile != null && profile.automatic && profile.layoutVersion < LevelProcessor.LayoutVersion)
                        Pending.Add(profile.sourceGuid);
                }
            }
            SessionState.EraseString(QueueKey);
            EditorApplication.update += Flush;
        }

        static void Flush()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
                EditorApplication.isUpdating) return;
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
                        LevelProcessor.Import(AssetDatabase.GUIDToAssetPath(guid), Path.GetDirectoryName(snapshot), profile);
                }
                catch (Exception e) { Debug.LogError("Aseprite Level Importer: " + e.Message); }
            }
        }
    }
}
