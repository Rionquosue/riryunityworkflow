using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Applies a folder's import presets to files imported for the first time directly in it;
    /// ordinary reimports change nothing, so manual changes stay. Animation
    /// extraction and Better FBX exports run after the import finishes.
    /// </summary>
    internal sealed class ImportPresetPostprocessor : AssetPostprocessor
    {
        private static readonly List<string> extractQueue = new List<string>();
        private static readonly List<string> exportQueue = new List<string>();
        private static bool scheduled;
        // Presets applied on first import in this batch of imports, logged as one line when the batch ends.
        private static readonly List<string> appliedThisBatch = new List<string>();

        private void OnPreprocessAsset()
        {
            if (StopAllToolScripts.Active) return;
            // Only a first import (no .meta settings yet) is configured. Files
            // brought in with their .meta, such as from a .unitypackage, keep theirs.
            if (!assetImporter.importSettingsMissing) return;
            string path = assetPath;
            if (string.IsNullOrEmpty(path) || Directory.Exists(path) || IsMarker(path)) return;

            ImportPresetMarker.Rules rules = ImportPresetMarker.RulesFor(path);
            if (rules == null) return;
            string extension = ImportPresetLibrary.NormalizeExtension(Path.GetExtension(path));
            // A Better FBX source is not configured itself; its exported FBX is.
            if (rules.BetterFbx.Contains(extension)) return;
            ImportPresetMarker.Target target = rules.For(assetImporter);
            // A preset picked with the scroll wheel while the file was dragged onto this folder.
            ImportPresetMarker.Target picked;
            if (ImportPresetDropChoices.TryTake(path, out picked)) target = picked;

            if (assetImporter is ModelImporter && ImportPresetAnimations.ShouldExtract(path))
            {
                // Import with default (Generic) settings first; the preset is
                // applied after the clips are copied out.
                ImportPresetAnimations.MarkPending(path);
                return;
            }
            if (target.Configuration == null) return;
            string applied;
            if (ImportPresetLibrary.TryApply(assetImporter, target.Configuration, target.Preset, out applied))
                appliedThisBatch.Add(path + " (" + target.Configuration + "/" + applied + ")");
        }

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved,
            string[] movedFrom)
        {
            if (StopAllToolScripts.Active) return;
            ImportPresetLibrary.EndImportBatch();
            if (appliedThisBatch.Count > 0)
            {
                RiryLog.Info(RiryLog.ImportPresets, "Applied folder import presets to " + appliedThisBatch.Count + " new file(s):\n" +
                    string.Join("\n", appliedThisBatch));
                appliedThisBatch.Clear();
            }
            foreach (string path in imported)
            {
                if (ImportPresetAnimations.IsPending(path))
                {
                    Enqueue(extractQueue, path);
                    continue;
                }
                ImportPresetMarker.Rules rules = ExportRules(path);
                if (rules != null) Enqueue(exportQueue, path);
            }
        }

        private static bool IsMarker(string path)
        {
            return string.Equals(Path.GetFileName(path), ImportPresetMarker.FileName, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>The governing rules when this file is a Better FBX source, else null.</summary>
        internal static ImportPresetMarker.Rules ExportRules(string path)
        {
            if (Directory.Exists(path) || IsMarker(path)) return null;
            // Only Blender files can be opened by Blender; any other listed type
            // (an .fbx would even overwrite itself) is ignored.
            string extension = ImportPresetLibrary.NormalizeExtension(Path.GetExtension(path));
            if (extension != ImportPresetBetterFBX.SourceExtension) return null;
            ImportPresetMarker.Rules rules = ImportPresetMarker.RulesFor(path);
            return rules != null && rules.BetterFbx.Contains(extension) ? rules : null;
        }

        [InitializeOnLoadMethod]
        private static void ResumeAfterReload()
        {
            if (StopAllToolScripts.Active) return;
            // Pending extractions are stored on disk and survive a domain reload.
            foreach (string path in ImportPresetAnimations.PendingPaths()) Enqueue(extractQueue, path);
        }

        private static void Enqueue(List<string> queue, string path)
        {
            if (!queue.Contains(path)) queue.Add(path);
            if (scheduled) return;
            scheduled = true;
            EditorApplication.delayCall += ProcessQueues;
        }

        private static void ProcessQueues()
        {
            scheduled = false;
            // Never run Blender or reimport during Play Mode or another import.
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
                EditorApplication.isUpdating)
            {
                scheduled = true;
                EditorApplication.delayCall += ProcessQueues;
                return;
            }

            while (exportQueue.Count > 0)
            {
                string source = exportQueue[0];
                exportQueue.RemoveAt(0);
                ExportOne(source, false);
            }
            while (extractQueue.Count > 0)
            {
                string model = extractQueue[0];
                extractQueue.RemoveAt(0);
                try
                {
                    ImportPresetAnimations.ProcessFirstImport(model);
                }
                catch (Exception exception)
                {
                    RiryLog.Exception(RiryLog.ImportPresets, "Animation extraction failed for " + model, exception,
                        AssetDatabase.LoadMainAssetAtPath(model));
                }
            }
        }

        /// <summary>Exports one Better FBX source and re-extracts clips from an FBX that already existed.</summary>
        internal static void ExportOne(string source, bool force)
        {
            if (!File.Exists(source)) return;
            try
            {
                bool existed = File.Exists(ImportPresetBetterFBX.FbxPathFor(source));
                string message;
                string fbx;
                try
                {
                    fbx = ImportPresetBetterFBX.Export(source, force, out message, ImportPresetExportProgress.Show);
                }
                finally
                {
                    ImportPresetExportProgress.Clear();
                }
                if (fbx == null)
                {
                    // A lasting state (Blender missing, a kept FBX, bad options) is reported once per session, not per file
                    // and save; the first file it stopped is named.
                    if (message != null && !message.EndsWith("is up to date.", StringComparison.Ordinal))
                        ImportPresetLibrary.ReportOnce("better-fbx:" + message, message + " (" + source + ")");
                    return;
                }
                // A new FBX is handled by its first import. An updated one keeps
                // its settings, so its clips are refreshed here when configured; one line for both.
                var importer = AssetImporter.GetAtPath(fbx) as ModelImporter;
                if (!existed || importer == null || !ImportPresetAnimations.ShouldExtract(fbx))
                {
                    RiryLog.Info(RiryLog.ImportPresets, message, AssetDatabase.LoadMainAssetAtPath(fbx));
                    return;
                }
                ImportPresetAnimations.Extraction result = ImportPresetAnimations.ExtractPreservingSettings(importer,
                    ImportPresetAnimationExtraction.Load(fbx));
                result.Log(fbx, message.TrimEnd('.') + "; refreshed " + result.Written + " clip(s) in " + result.Folder +
                    (result.Skipped.Count > 0 ? ", kept " + result.Skipped.Count + " clip(s) that were edited or extracted from another model" : ""));
            }
            catch (Exception exception)
            {
                RiryLog.Exception(RiryLog.ImportPresets, "Better FBX export failed for " + source, exception,
                    AssetDatabase.LoadMainAssetAtPath(source));
            }
        }
    }
}
