using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.Presets;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Copies a model's clips into Animations/ next to it (or the Destination in
    /// its Extract Animation settings) while the model is imported as Generic, so
    /// the copies keep plain bone curves instead of Humanoid muscle curves. The
    /// model's real preset is applied afterwards. With Automatically clean keys on in
    /// the settings given, the copies are cleaned with Clean Animation Keys.
    /// </summary>
    internal static class ImportPresetAnimations
    {
        internal const string FolderName = "Animations";

        private static string PendingFolder
        {
            get { return Path.Combine(RiryToolsPaths.Library("ImportPresets"), "Pending"); }
        }

        // Pending markers are files because a first import can run in an import
        // worker process, and they survive a domain reload before processing.
        internal static void MarkPending(string assetPath)
        {
            Directory.CreateDirectory(PendingFolder);
            // The GUID finds the model when it is renamed before it is extracted.
            File.WriteAllText(PendingFile(assetPath), assetPath + "\n" + AssetDatabase.AssetPathToGUID(assetPath), new UTF8Encoding(false));
        }

        internal static bool IsPending(string assetPath)
        {
            return File.Exists(PendingFile(assetPath));
        }

        internal static void ClearPending(string assetPath)
        {
            string file = PendingFile(assetPath);
            if (File.Exists(file)) File.Delete(file);
        }

        internal static List<string> PendingPaths()
        {
            var paths = new List<string>();
            if (!Directory.Exists(PendingFolder)) return paths;
            foreach (string file in Directory.GetFiles(PendingFolder, "*.txt"))
            {
                string path = File.ReadAllText(file).Split('\n')[0].Trim();
                if (path.Length > 0) paths.Add(path);
            }
            return paths;
        }

        // Where the marked model is now: its path, or the one its GUID has after a rename.
        private static string Current(string assetPath)
        {
            string file = PendingFile(assetPath);
            if (File.Exists(assetPath) || !File.Exists(file)) return assetPath;
            string[] lines = File.ReadAllText(file).Split('\n');
            string moved = lines.Length > 1 ? AssetDatabase.GUIDToAssetPath(lines[1].Trim()) : "";
            return moved.Length > 0 ? moved : assetPath;
        }

        private static string PendingFile(string assetPath)
        {
            using (SHA1 sha = SHA1.Create())
            {
                byte[] digest = sha.ComputeHash(Encoding.UTF8.GetBytes(assetPath));
                return Path.Combine(PendingFolder, BitConverter.ToString(digest).Replace("-", "") + ".txt");
            }
        }

        /// <summary>
        /// Finishes a first import marked pending: extract as Generic, then apply
        /// the folder's preset for the model and reimport.
        /// </summary>
        internal static void ProcessFirstImport(string assetPath)
        {
            string marked = assetPath;
            assetPath = Current(marked);
            // Clear first, so the reimports below are not queued again.
            ClearPending(marked);
            var importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
            if (importer == null)
            {
                RiryLog.Warn(RiryLog.ImportPresets, "The animations of " + marked + " were not extracted: the model is gone.");
                return;
            }

            Extraction result = null;
            try
            {
                EnsureGeneric(importer);
                // The settings file keeps the name the model was imported with.
                ImportPresetAnimationExtraction settings = ImportPresetAnimationExtraction.Load(assetPath) ?? ImportPresetAnimationExtraction.Load(marked);
                result = ExtractClips(assetPath, settings);
                ReportSkipped(assetPath, result.Skipped);
            }
            catch (Exception exception)
            {
                // The preset is still applied, so the model isn't left as Generic.
                RiryLog.Exception(RiryLog.ImportPresets, "Animation extraction failed for " + assetPath +
                    "; its folder's import preset is applied without it", exception, AssetDatabase.LoadMainAssetAtPath(assetPath));
            }

            ImportPresetMarker.Rules rules = ImportPresetMarker.RulesFor(assetPath);
            string applied = null;
            if (rules != null)
            {
                ImportPresetMarker.Target target = rules.For(importer);
                if (target.Configuration != null &&
                    ImportPresetLibrary.TryApply(importer, target.Configuration, target.Preset, out applied))
                    importer.SaveAndReimport();
            }
            result?.Log(assetPath, "Extracted " + result.Written + " clip(s) from " + assetPath + " to " + result.Folder +
                (applied != null ? ", then applied " + applied : ""));
        }

        /// <summary>What one extraction did, so each model gets one Console line.</summary>
        internal sealed class Extraction
        {
            public int Written;
            /// <summary>How many of them replaced a clip that was there.</summary>
            public int Replaced;
            /// <summary>Run by the Extract button, so Ctrl+Z brings replaced clips back.</summary>
            public bool Undoable;
            /// <summary>Cancelled in the question about replacing: nothing was written.</summary>
            public bool Cancelled;
            /// <summary>The clips written.</summary>
            public readonly List<string> Paths = new List<string>();
            public readonly List<string> Skipped = new List<string>();
            /// <summary>The folder the clips went to (Destination, or Animations/ when it was not valid).</summary>
            public string Folder;
            /// <summary>The cleaning's summary, or null when the clips were not cleaned.</summary>
            public string Cleaned;
            public bool CleanFailed;

            /// <summary>Logs the line with the cleaning appended, pinging the model: a warning when cleaning failed or nothing was written.</summary>
            internal void Log(string modelPath, string line)
            {
                line += Cleaned != null ? "; " + Cleaned.TrimEnd('.') + "." : ".";
                if (Written > 0)
                    line += !Undoable ? " Ctrl+Z doesn't undo writing the clips."
                        : Replaced == 0 ? " Ctrl+Z doesn't remove the new clips."
                        : Replaced == Written ? " Ctrl+Z brings the replaced clips back."
                        : " Ctrl+Z brings the " + Replaced + " replaced clip(s) back; the new ones stay.";
                UnityEngine.Object model = AssetDatabase.LoadMainAssetAtPath(modelPath);
                if (CleanFailed || Written == 0) RiryLog.Warn(RiryLog.ImportPresets, line, model);
                else RiryLog.Info(RiryLog.ImportPresets, line, model);
            }
        }

        /// <summary>
        /// Extracts clips from a model whose settings may already be configured:
        /// a snapshot of its settings is restored after a temporary Generic import.
        /// <paramref name="ask"/> is given by the Extract button's run only: it gets the files that were edited or not
        /// made by this tool and says whether to replace them (null: cancel). Only that run is recorded for Undo;
        /// automatic runs (first import, re-export, Folder Rules Apply) keep those files and never take the user's next Ctrl+Z.
        /// </summary>
        internal static Extraction ExtractPreservingSettings(ModelImporter importer, ImportPresetAnimationExtraction settings,
            Func<List<string>, bool?> ask = null)
        {
            Preset snapshot = new Preset(importer);
            bool changed = false;
            try
            {
                changed = EnsureGeneric(importer);
                return ExtractClips(importer.assetPath, settings, ask);
            }
            finally
            {
                if (changed)
                {
                    if (snapshot.ApplyTo(importer)) importer.SaveAndReimport();
                    else
                        RiryLog.Error(RiryLog.ImportPresets, "Could not put back the import settings of " + importer.assetPath +
                            " after extracting its clips, so it was left as Generic. Set its Rig (and the rest) again in the " +
                            "Inspector, or reapply its preset.", AssetDatabase.LoadMainAssetAtPath(importer.assetPath));
                }
                UnityEngine.Object.DestroyImmediate(snapshot);
            }
        }

        /// <summary>
        /// An automatic run on a model already in the project, with its saved settings: logs the result or the failure,
        /// so a caller with several models goes on with the next.
        /// </summary>
        internal static void ExtractAgain(ModelImporter importer)
        {
            string path = importer.assetPath;
            try
            {
                Extraction result = ExtractPreservingSettings(importer, ImportPresetAnimationExtraction.Load(path));
                ReportSkipped(path, result.Skipped);
                result.Log(path, "Extracted " + result.Written + " clip(s) from " + path + " to " + result.Folder);
            }
            catch (Exception exception)
            {
                RiryLog.Exception(RiryLog.ImportPresets, "Animation extraction failed for " + path, exception, AssetDatabase.LoadMainAssetAtPath(path));
            }
        }

        private static bool EnsureGeneric(ModelImporter importer)
        {
            if (importer.animationType == ModelImporterAnimationType.Generic && importer.importAnimation)
                return false;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.importAnimation = true;
            importer.SaveAndReimport();
            return true;
        }

        internal static string AnimationsFolder(string modelPath)
        {
            return ImportPresetMarker.ParentFolder(modelPath) + "/" + FolderName;
        }

        /// <summary>Whether clips are extracted before the model's preset is applied: its Automatically extract animations.</summary>
        internal static bool ShouldExtract(string modelPath)
        {
            ImportPresetAnimationExtraction settings = ImportPresetAnimationExtraction.Load(modelPath);
            return settings != null && settings.AutoExtract;
        }

        /// <summary>A Destination as typed, with forward slashes and none at the end.</summary>
        internal static string Normalized(string folder)
        {
            return folder.Trim().Replace('\\', '/').TrimEnd('/');
        }

        /// <summary>The settings' Destination when it is valid, else Animations/ next to the model.</summary>
        internal static string Destination(string modelPath, ImportPresetAnimationExtraction settings)
        {
            if (settings == null || settings.Destination.Length == 0) return AnimationsFolder(modelPath);
            string chosen = Normalized(settings.Destination);
            if (DestinationProblem(chosen) == null) return chosen;
            // Reported once, by the extraction that uses it (ExtractClips).
            return AnimationsFolder(modelPath);
        }

        /// <summary>Why a Destination cannot be used, or null.</summary>
        internal static string DestinationProblem(string folder)
        {
            if (folder != "Assets" && !folder.StartsWith("Assets/", StringComparison.Ordinal))
                return "Destination must be a folder in Assets.";
            string soFar = "";
            foreach (string part in folder.Split('/'))
            {
                soFar += (soFar.Length > 0 ? "/" : "") + part;
                if (part.Length == 0 || part == "." || part == ".." || part.Trim() != part ||
                    part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || part.IndexOfAny("/\\:*?\"<>|".ToCharArray()) >= 0)
                    return "Destination is not a valid folder path.";
                if (part.StartsWith(".", StringComparison.Ordinal) || part.EndsWith("~", StringComparison.Ordinal) ||
                    part.Equals("cvs", StringComparison.OrdinalIgnoreCase))
                    return "Unity ignores folders named like \"" + part + "\" (a dot in front, \"~\" at the end, or \"cvs\").";
                if (File.Exists(soFar)) return soFar + " is a file, not a folder.";
            }
            return null;
        }

        /// <summary>The clips inside the model.</summary>
        internal static List<AnimationClip> Clips(string modelPath)
        {
            var clips = new List<AnimationClip>();
            foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetRepresentationsAtPath(modelPath))
            {
                var clip = asset as AnimationClip;
                if (clip != null && !clip.name.StartsWith("__preview__", StringComparison.Ordinal)) clips.Add(clip);
            }
            return clips;
        }

        /// <summary>Paths the model's clips extract to. Clip names do not depend on the rig type.</summary>
        private static List<string> PlannedPaths(string modelPath, string folder)
        {
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var paths = new List<string>();
            string modelName = Path.GetFileNameWithoutExtension(modelPath);
            foreach (AnimationClip clip in Clips(modelPath))
                paths.Add(folder + "/" + ClipFileName(modelName, clip.name, used));
            return paths;
        }

        /// <summary>The model's clips already extracted to the folder.</summary>
        internal static List<AnimationClip> ExtractedClips(string modelPath, string folder)
        {
            var clips = new List<AnimationClip>();
            foreach (string path in PlannedPaths(modelPath, folder))
            {
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (clip != null) clips.Add(clip);
            }
            return clips;
        }

        internal const string UndoName = "Extract Animation";

        private static Extraction ExtractClips(string modelPath, ImportPresetAnimationExtraction settings, Func<List<string>, bool?> ask = null)
        {
            bool undoable = ask != null;
            var result = new Extraction { Undoable = undoable };
            List<string> skipped = result.Skipped;
            string folder = Destination(modelPath, settings);
            result.Folder = folder;
            List<AnimationClip> clips = Clips(modelPath);
            if (clips.Count == 0) return result;

            if (settings != null && settings.Destination.Length > 0 && DestinationProblem(Normalized(settings.Destination)) != null)
                RiryLog.Warn(RiryLog.ImportPresets, DestinationProblem(Normalized(settings.Destination)) + " (" + settings.Destination +
                    ") Extracting " + modelPath + " to " + folder + ".");
            string modelName = Path.GetFileNameWithoutExtension(modelPath);
            string modelGuid = AssetDatabase.AssetPathToGUID(modelPath);
            bool replaceAll = false;
            if (ask != null)
            {
                // Another model's clips are kept whatever is chosen, so they are not asked about.
                List<string> blocked = PlannedPaths(modelPath, folder).FindAll(path => File.Exists(path) &&
                    !ImportPresetOwnedFiles.IsUnchanged(path) && !ImportPresetOwnedFiles.OwnedByOther(path, modelGuid));
                bool? answer = blocked.Count > 0 ? ask(blocked) : false;
                result.Cancelled = answer == null;
                if (result.Cancelled) return result;
                replaceAll = answer.Value;
            }
            string error = AssetFolders.Ensure(folder);
            if (error != null) throw new IOException("Extract Animation " + error + ".");

            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var written = new List<string>();
            // One Undo step: replacing a clip (and cleaning it) undoes back to the clip as it was. New clip files are not
            // removed by Undo. The group starts with the first replaced or cleaned clip, so there is never an empty step.
            int groupBefore = Undo.GetCurrentGroup();
            try
            {
                foreach (AnimationClip clip in clips)
                {
                    string path = folder + "/" + ClipFileName(modelName, clip.name, used);
                    // A clip extracted from another model of the same name is never replaced, even when asked.
                    if (ImportPresetOwnedFiles.OwnedByOther(path, modelGuid))
                    {
                        skipped.Add(path + " (extracted from " + ImportPresetOwnedFiles.OwnerPath(path) + "; set another Destination)");
                        continue;
                    }
                    var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                    if ((existing != null || File.Exists(path)) && !replaceAll && !ImportPresetOwnedFiles.IsUnchanged(path))
                    {
                        skipped.Add(path);
                        continue;
                    }
                    string readOnly = existing != null ? ReadOnlyAsset.Reason(existing) : null;
                    if (readOnly != null)
                    {
                        skipped.Add(path + " (" + readOnly + ")");
                        continue;
                    }
                    AnimationClip copy = UnityEngine.Object.Instantiate(clip);
                    copy.name = Path.GetFileNameWithoutExtension(path);
                    if (existing != null)
                    {
                        // Copy into the existing asset so its GUID and references stay. Recorded first,
                        // so Ctrl+Z puts the replaced clip back instead of losing it.
                        if (undoable)
                        {
                            if (result.Replaced == 0) Undo.IncrementCurrentGroup();
                            Undo.RegisterCompleteObjectUndo(existing, UndoName);
                        }
                        result.Replaced++;
                        EditorUtility.CopySerialized(copy, existing);
                        UnityEngine.Object.DestroyImmediate(copy);
                        EditorUtility.SetDirty(existing);
                        AssetDatabase.SaveAssetIfDirty(existing);
                    }
                    else
                    {
                        AssetDatabase.CreateAsset(copy, path);
                    }
                    written.Add(path);
                    // Recorded at once, so it still counts as this tool's when a later clip fails.
                    ImportPresetOwnedFiles.Record(path, modelGuid);
                }
                if (settings != null && settings.AutoClean && (undoable || settings.SaveCleanSettings) && written.Count > 0) Clean(written, settings, result);
            }
            finally
            {
                if (undoable && Undo.GetCurrentGroup() > groupBefore)
                {
                    Undo.SetCurrentGroupName(UndoName);
                    Undo.CollapseUndoOperations(groupBefore + 1);
                }
                // An automatic run records nothing; the clips' older steps no longer fit them and are cleared.
                if (!undoable)
                {
                    foreach (string path in written)
                    {
                        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                        if (clip != null) Undo.ClearUndo(clip);
                    }
                }
            }
            // Recorded again after cleaning, so a cleaned clip still counts as unchanged.
            foreach (string path in written) ImportPresetOwnedFiles.Record(path, modelGuid);
            result.Written = written.Count;
            result.Paths.AddRange(written);
            return result;
        }

        // Cleans the clips; the summary goes into the model's line. A failed clip is logged by CleanAnimationKeys itself.
        private static void Clean(List<string> paths, ImportPresetAnimationExtraction settings, Extraction result)
        {
            var clips = new List<AnimationClip>();
            foreach (string path in paths)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (clip != null) clips.Add(clip);
            }
            try
            {
                result.Cleaned = CleanAnimationKeys.Clean(clips, settings.CleanOptions, settings.Whitelist, false, result.Undoable);
            }
            catch (InvalidOperationException exception)
            {
                result.Cleaned = "cleaning keys failed: " + exception.Message;
                result.CleanFailed = true;
            }
        }

        /// <summary>"Model_Clip.anim" with unsafe characters replaced, unique within one extraction.</summary>
        internal static string ClipFileName(string modelName, string clipName, HashSet<string> used)
        {
            string stem = Sanitize(modelName) + "_" + Sanitize(clipName);
            // File systems take 255 bytes; ".anim.meta" and a number need 15 of them.
            while (Encoding.UTF8.GetByteCount(stem) > 240) stem = stem.Substring(0, stem.Length - (char.IsLowSurrogate(stem[stem.Length - 1]) ? 2 : 1));
            string name = stem + ".anim";
            for (int i = 2; !used.Add(name); i++) name = stem + "_" + i + ".anim";
            return name;
        }

        private static string Sanitize(string text)
        {
            var builder = new StringBuilder(text.Length);
            foreach (char character in text)
            {
                bool invalid = Array.IndexOf(Path.GetInvalidFileNameChars(), character) >= 0 ||
                    "/\\:*?\"<>|".IndexOf(character) >= 0 || char.IsControl(character);
                builder.Append(invalid ? '_' : character);
            }
            string result = builder.ToString().Trim().TrimEnd('.');
            return result.Length > 0 ? result : "Clip";
        }

        private static void ReportSkipped(string modelPath, List<string> skipped)
        {
            if (skipped.Count == 0) return;
            RiryLog.Warn(RiryLog.ImportPresets, "Kept " + skipped.Count + " clip(s) from " + modelPath +
                " that were edited, not created by this tool, write-protected, or extracted from another model:\n" + string.Join("\n", skipped));
        }

        /// <summary>
        /// Extract in the Extract Animation window: extracts the model with the window's
        /// settings; ask is called once about files the user edited or made (null: cancel).
        /// Returns the clips written.
        /// </summary>
        internal static List<string> Extract(ModelImporter importer, ImportPresetAnimationExtraction settings, Func<List<string>, bool?> ask)
        {
            Extraction result = ExtractPreservingSettings(importer, settings, ask);
            if (result.Cancelled) return result.Paths;
            ReportSkipped(importer.assetPath, result.Skipped);
            result.Log(importer.assetPath, "Extracted " + result.Written + " clip(s) from " + importer.assetPath + " to " + result.Folder);
            return result.Paths;
        }

        /// <summary>The model selected in the Project window (of several, the active one, else the first), or null.</summary>
        internal static string SelectedModel()
        {
            return SelectedModel(out _);
        }

        /// <summary>The same; count is how many models are selected.</summary>
        internal static string SelectedModel(out int count)
        {
            var models = new List<string>();
            string active = AssetDatabase.GetAssetPath(Selection.activeObject);
            foreach (UnityEngine.Object selected in Selection.objects)
            {
                string path = AssetDatabase.GetAssetPath(selected);
                if (!string.IsNullOrEmpty(path) && !models.Contains(path) && AssetImporter.GetAtPath(path) is ModelImporter) models.Add(path);
            }
            count = models.Count;
            return models.Contains(active) ? active : count > 0 ? models[0] : null;
        }
    }
}

// ============================================================================
// GLOSSARY: Import Presets animation extraction (window: Editor/UI/ImportPresets/ImportPresetExtractAnimationWindow.cs)
// ============================================================================
//
// ImportPresetAnimations (this file)
//   FolderName / AnimationsFolder(modelPath)  "Animations": the default folder next to the model.
//   MarkPending / IsPending / ClearPending / PendingPaths / PendingFile  A model's first import waiting to be extracted: a
//                            file with its path and GUID, named by the SHA-1 of the path, in Library/RiryTools/ImportPresets/Pending (PendingFolder),
//                            since a first import can run in an import worker and must survive a domain reload.
//   Current(assetPath)       A marked model's path now, by its GUID after a rename.
//   ProcessFirstImport(assetPath)  Clears the marker, imports as Generic (EnsureGeneric), extracts (replacing only unchanged
//                            clips), then applies the folder's preset for the model (also when extracting failed)
//                            and logs one line.
//   ExtractPreservingSettings(importer, settings, ask)  Snapshots the import settings, extracts as Generic,
//                            then puts them back (logs an error when that fails). Only the Extract button's run has ask and is undoable.
//   ExtractAgain(importer)   Folder Presets' Apply: an automatic run with the saved settings that logs its result or failure.
//   Extraction               Written, Replaced, Undoable, Cancelled, Paths, Skipped, Folder, Cleaned, CleanFailed; Log(modelPath, line): one Console line per model,
//                            a warning when cleaning failed or no clip was written; its end says what Ctrl+Z does.
//   ShouldExtract / Normalized / Destination / DestinationProblem  Automatically extract animations; the Destination (Normalized: "/" only, none
//                            at the end) when valid, else
//                            Animations/; why a Destination can't be used
//                            (outside Assets, not valid, ignored by Unity, or a file).
//   Clips / PlannedPaths / ExtractedClips  The model's clips; where they extract to; those already extracted.
//   ExtractClips(...)        Writes each clip as ClipFileName in the folder, one undo group UndoName ("Extract Animation") when a
//                            clip is replaced or cleaned by the button's run,
//                            asking about edited and foreign files (ask), skipping those it may not replace and read-only ones; cleans them (Clean) when the settings
//                            say so (automatic runs only with Save animation extract settings); records
//                            them as owned (ImportPresetOwnedFiles).
//   ClipFileName / Sanitize  "Model_Clip.anim", unsafe characters replaced, cut to 240 bytes, numbered when used twice.
//   ReportSkipped(modelPath, skipped)  A warning listing the clips that were kept.
//   Extract(importer, settings, ask)  The Extract Animation window's Extract: ask is called once, after the Generic import,
//                            with the edited or foreign files
//                            (another model's are always kept), extracts, logs.
//   SelectedModel([count])   The model selected in the Project window (the active one, else the first), or null; count: how
//                            many are selected.

