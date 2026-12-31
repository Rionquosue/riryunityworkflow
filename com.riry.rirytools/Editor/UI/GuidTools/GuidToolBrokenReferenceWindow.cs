using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Lists every missing GUID in a set of files with every replacement found for
    /// it and how each was found; the user picks one (a single one is pre-selected)
    /// or any other asset. A missing GUID with nothing chosen is shown in red. State
    /// and actions; the drawing is in Editor/UI/GuidTools/GuidToolBrokenReferenceWindow.UI.cs.
    /// </summary>
    internal sealed partial class GuidToolBrokenReferenceWindow : EditorWindow
    {
        [SerializeField] private List<string> files = new List<string>();
        [SerializeField] private string reason = "";
        [NonSerialized] private GuidToolRepairPlan plan;
        // Missing GUID to the chosen candidate index; Other (the list's length) uses others.
        private readonly Dictionary<string, int> choices = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, Object> others = new Dictionary<string, Object>(StringComparer.Ordinal);
        // Restores whose Break detected button is open.
        private readonly HashSet<GuidToolRepairCandidate> expanded = new HashSet<GuidToolRepairCandidate>();
        // Candidates already searched, kept between the passes after each Apply.
        private GuidToolRepairCache cache = new GuidToolRepairCache();
        private Vector2 scroll;

        // Whether the scan opens animator controllers: only when started from the Project window (Repair Missing GUID References).
        [SerializeField] private bool intoControllers;

        internal static void Open(List<string> files, string reason, bool intoControllers = false)
        {
            GuidToolBrokenReferenceWindow window = GetWindow<GuidToolBrokenReferenceWindow>(true, GuidToolReferenceRepair.Title);
            window.minSize = new Vector2(520f, 360f);
            window.files = files;
            window.reason = reason;
            window.intoControllers = intoControllers;
            window.Show();
            window.Rescan();
        }

        /// <summary>Checks the open scenes and the prefab open in Prefab Mode.</summary>
        internal static void OpenForOpenScenes(string reason)
        {
            List<string> paths = OpenPaths();
            if (paths.Count == 0)
            {
                EditorUtility.DisplayDialog(GuidToolReferenceRepair.Title, "Open a saved scene or prefab first.", "OK");
                return;
            }
            Open(paths, reason);
        }

        internal static List<string> OpenPaths()
        {
            var paths = new List<string>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                if (!string.IsNullOrEmpty(SceneManager.GetSceneAt(i).path)) paths.Add(SceneManager.GetSceneAt(i).path);
            }
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && !string.IsNullOrEmpty(stage.assetPath)) paths.Add(stage.assetPath);
            return paths;
        }

        /// <summary>Scans and collects candidates; the next pass after Apply keeps the cache, a new scan does not.</summary>
        private void Rescan(bool nextPass = false)
        {
            if (!nextPass) cache = new GuidToolRepairCache();
            GuidToolLog log = GuidToolLog.Open("Check for Broken References");
            try
            {
                rowHeights.Clear();
                plan = GuidToolReferenceRepair.Scan(files, log, intoControllers);
                GuidToolReferenceRepair.Suggest(plan, null, cache, log);
                choices.Clear();
                others.Clear();
                expanded.Clear();
                PreselectSingles();
            }
            catch (OperationCanceledException)
            {
                plan = null;
            }
            catch (Exception exception)
            {
                plan = null;
                RiryLog.Exception(RiryLog.GuidTools, GuidToolReferenceRepair.Title + ": the scan failed", exception);
                EditorUtility.DisplayDialog(GuidToolReferenceRepair.Title, exception.Message, "OK");
            }
            finally
            {
                log.Dispose();
            }
        }

        private const string ExitMessage = "Exit without repairing all broken GUID references?";

        private bool quitting;
        private void OnEnable() { EditorApplication.quitting += Quitting; }
        private void Quitting() { quitting = true; }

        // Unity's native unsaved-changes dialog cannot rename Save. Reopen with
        // the same choices if the user declines to close the utility window.
        private void OnDestroy()
        {
            EditorApplication.quitting -= Quitting;
            if (quitting || plan == null) return;
            var ignored = GuidToolIgnoredReferences.All();
            if (!plan.Missing.Keys.Concat(plan.MissingObjects.Keys).Any(key => !ignored.Contains(key))) return;
            if (!EditorUtility.DisplayDialog(GuidToolReferenceRepair.Title, ExitMessage, "Keep Open", "Close")) return;
            var bounds = position;
            EditorApplication.delayCall += () =>
            {
                var copy = CreateInstance<GuidToolBrokenReferenceWindow>();
                copy.titleContent = new GUIContent(GuidToolReferenceRepair.Title);
                copy.minSize = new Vector2(520f, 360f);
                copy.position = bounds;
                copy.files = files;
                copy.plan = plan;
                copy.reason = reason;
                copy.cache = cache;
                copy.intoControllers = intoControllers;
                copy.scroll = scroll;
                copy.showIgnored = showIgnored;
                foreach (var pair in choices) copy.choices.Add(pair.Key, pair.Value);
                foreach (var pair in others) copy.others.Add(pair.Key, pair.Value);
                copy.expanded.UnionWith(expanded);
                copy.openPlaces.UnionWith(openPlaces);
                copy.ShowUtility();
            };
        }

        // A missing GUID with exactly one candidate starts with it chosen.
        private void PreselectSingles()
        {
            foreach (KeyValuePair<string, List<GuidToolRepairCandidate>> entry in plan.Candidates)
            {
                if (entry.Value.Count == 1 && !choices.ContainsKey(entry.Key)) choices[entry.Key] = 0;
            }
        }

        private GuidToolRepairCandidate Chosen(string guid)
        {
            int index;
            List<GuidToolRepairCandidate> candidates;
            if (!choices.TryGetValue(guid, out index) || !plan.Candidates.TryGetValue(guid, out candidates) ||
                index < 0 || index >= candidates.Count)
                return null;
            return candidates[index];
        }

        private bool OtherChosen(string guid)
        {
            int index;
            List<GuidToolRepairCandidate> candidates;
            return choices.TryGetValue(guid, out index) && plan.Candidates.TryGetValue(guid, out candidates) &&
                index == candidates.Count;
        }

        /// <summary>Missing GUID to the asset GUID it is redirected to.</summary>
        private Dictionary<string, string> Redirects(HashSet<string> ignored = null)
        {
            ignored = ignored ?? GuidToolIgnoredReferences.All();
            var redirects = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string missing in plan.Missing.Keys)
            {
                if (ignored.Contains(missing)) continue;
                GuidToolRepairCandidate chosen = Chosen(missing);
                string guid = chosen != null && !chosen.IsRestore ? chosen.TargetGuid : null;
                Object other;
                long localId;
                if (OtherChosen(missing) && others.TryGetValue(missing, out other) && other != null)
                    AssetDatabase.TryGetGUIDAndLocalFileIdentifier(other, out guid, out localId);
                if (!string.IsNullOrEmpty(guid) && guid != missing) redirects[missing] = guid;
            }
            return redirects;
        }

        private List<GuidToolRepairCandidate> Restores(HashSet<string> ignored = null)
        {
            ignored = ignored ?? GuidToolIgnoredReferences.All();
            var restores = new List<GuidToolRepairCandidate>();
            foreach (string missing in plan.Missing.Keys)
            {
                if (ignored.Contains(missing)) continue;
                GuidToolRepairCandidate chosen = Chosen(missing);
                if (chosen != null && chosen.IsRestore) restores.Add(chosen);
            }
            return restores;
        }

        /// <summary>Fix for a restored file's missing references: adds them to the list, with their own candidates.</summary>
        private void FixMissingReferences(string owner, GuidToolRepairCandidate restore)
        {
            GuidToolLog log = GuidToolLog.Open("Check for Broken References");
            try
            {
                // Past the third level, the references wait for the next pass, which lists them by itself.
                if (plan.DepthOf(owner) < GuidToolRepairPlan.MaxFixDepth)
                    GuidToolReferenceRepair.AddDependencies(plan, owner, restore, cache, log);
                restore.MissingDecision = GuidToolBreakDecision.Fix;
                PreselectSingles();
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                log.Dispose();
            }
        }

        // Scrub unused overrides (GuidToolUnusedOverrides) in the scanned files: asks first, logs what changed, then rescans.
        private void ScrubUnusedOverrides()
        {
            if (ScrubUnusedOverrides(plan != null ? plan.Files : files)) Rescan();
        }

        // Prefab Cleaner: also the Project window's RiryTools > Prefab Cleaner and the Prefab Cleaner popup. Asks first, separately for
        // overrides of missing objects; returns whether the user went ahead with either.
        internal static bool ScrubUnusedOverrides(List<string> scanned)
        {
            List<string> found = GuidToolUnusedOverrides.Find(scanned, out List<string> closed, out Dictionary<string, List<string>> missing);
            string skipped = closed.Count == 0 ? "" : "\n\nSkipped closed scenes. Open them to check them:\n" + string.Join("\n", closed);
            if (closed.Count > 0) RiryLog.Warn(RiryLog.GuidTools, GuidToolUnusedOverrides.Title + skipped);
            if (found.Count == 0 && missing.Count == 0)
            {
                EditorUtility.DisplayDialog(GuidToolUnusedOverrides.Title, "No unused overrides were found in the files checked." + skipped, "OK");
                RiryLog.Info(RiryLog.GuidTools, GuidToolUnusedOverrides.Title + ": no unused overrides were found.");
                return false;
            }
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            bool prefabFiles = found.Any(path => path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) && (stage == null || stage.assetPath != path));
            if (found.Count > 0 && !EditorUtility.DisplayDialog(GuidToolUnusedOverrides.Title, "Remove unused overrides in:\n\n" + string.Join("\n", found.Take(15)) +
                    (found.Count > 15 ? "\nand " + (found.Count - 15) + " more" : "") +
                    (prefabFiles ? "\n\nPrefab files are saved straight away; Ctrl+Z can't undo those." : "") + skipped, "Clean", "Cancel"))
            {
                RiryLog.Info(RiryLog.GuidTools, GuidToolUnusedOverrides.Title + ": cancelled; nothing removed.");
                return false;
            }
            List<string> objects = missing.Values.SelectMany(names => names).ToList();
            if (objects.Count > 0 && !EditorUtility.DisplayDialog(GuidToolUnusedOverrides.Title,
                    "Overrides were found that targeted an object that no longer exists. Would you like to remove them?\n\n" +
                    string.Join("\n", objects.Take(15)) + (objects.Count > 15 ? "\nand " + (objects.Count - 15) + " more" : ""), "Yes", "No"))
            {
                RiryLog.Info(RiryLog.GuidTools, GuidToolUnusedOverrides.Title + ": kept the overrides of missing objects on " + string.Join(", ", objects) + ".");
                missing.Clear();
                if (found.Count == 0) return false;
            }
            try
            {
                int scrubbed = GuidToolUnusedOverrides.Scrub(found, missing.Keys);
                RiryLog.Info(RiryLog.GuidTools, GuidToolUnusedOverrides.Title + ": removed overrides from " + scrubbed + " prefab instance(s) in " +
                    string.Join(", ", found.Union(missing.Keys)) + ".");
            }
            catch (Exception exception)
            {
                RiryLog.Exception(RiryLog.GuidTools, GuidToolUnusedOverrides.Title + ": cleaning failed", exception);
                EditorUtility.DisplayDialog(GuidToolUnusedOverrides.Title, "Cleaning stopped. Earlier changes may have been applied.\n\n" + exception.Message, "OK");
            }
            return true;
        }

        // After Apply: Controller Cleaner on the controllers that had broken references removes their unused sub-assets,
        // and the broken references left in them. Asks first; one Ctrl+Z undoes the clean.
        private static void OfferControllerCleaner(List<string> controllers)
        {
            var found = controllers.Select(AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>).Where(c => c != null)
                .Select(ControllerCleanerScan.Scan).Where(r => r.Unused.Count > 0).ToList();
            if (found.Count == 0) return;
            if (!EditorUtility.DisplayDialog(GuidToolReferenceRepair.Title, "Run Controller Cleaner on " + found.Count + " affected controller(s)? It removes " +
                    found.Sum(r => r.Unused.Count) + " unused sub-asset(s) and the broken references in them." + ControllerCleanerCopies.Note(found), "Clean", "Not now"))
            {
                RiryLog.Info(RiryLog.ControllerCleaner, "Not run after the GUID repair; " + found.Count + " controller(s) still have unused sub-assets.");
                return;
            }
            ControllerCleanerClean.All(found, " after the GUID repair");
        }

        private void ApplyRedirects()
        {
            if (EditorSettings.serializationMode != SerializationMode.ForceText)
            {
                using (var stopped = GuidToolLog.Open("Apply Broken Reference Repairs"))
                    stopped.Write("Stopped: Asset Serialization is not Force Text.");
                EditorUtility.DisplayDialog("Force Text Required",
                    "Set Edit > Project Settings > Editor > Asset Serialization to Force Text first.", "OK");
                RiryLog.Warn(RiryLog.GuidTools, GuidToolReferenceRepair.Title + ": nothing repaired: Asset Serialization is not Force Text.");
                return;
            }
            // The prefab open in Prefab Mode is repaired in memory (GuidToolPrefabStageRepair), not rewritten on disk.
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            string stagePath = stage?.assetPath;
            if (stage != null && !EditorUtility.DisplayDialog(GuidToolReferenceRepair.Title, "Repair GUID in prefab mode?", "Yes", "No"))
            {
                RiryLog.Info(RiryLog.GuidTools, GuidToolReferenceRepair.Title + ": cancelled; nothing repaired.");
                return;
            }
            List<GuidToolRepairCandidate> restores = Restores();
            // A break without Fix (accepted, or not decided) stays broken after Apply.
            if (restores.Exists(restore => restore.Unfixed) &&
                !EditorUtility.DisplayDialog(GuidToolReferenceRepair.Title,
                    "This repair will cause further broken references. Please run tool again afterwards.",
                    "ACCEPT BROKEN REFERENCES", "ABORT"))
            {
                RiryLog.Info(RiryLog.GuidTools, GuidToolReferenceRepair.Title + ": aborted; nothing repaired.");
                return;
            }
            // Saving a scene with broken references could overwrite the good file, so
            // open scenes are reloaded from disk instead of saved.
            if (!EditorUtility.DisplayDialog(GuidToolReferenceRepair.Title,
                    (restores.Count > 0 ? "Restore " + restores.Count + " asset(s) from Git, then r" : "R") +
                    "ewrite " + Redirects().Count + " missing GUID(s) on disk? Open scenes reload only if files change." +
                    (GuidToolRegenerate.ScenesAreSaved() ? "" : "\n\nReloading discards unsaved scene changes.") +
                    "\n\nThis bypasses Unity Undo.", "Apply", "Cancel"))
            {
                RiryLog.Info(RiryLog.GuidTools, GuidToolReferenceRepair.Title + ": cancelled; nothing repaired.");
                return;
            }

            // The controllers this repair touches, for the Controller Cleaner offer afterwards.
            List<string> controllers = plan.References.Keys.Where(path =>
                typeof(RuntimeAnimatorController).IsAssignableFrom(AssetDatabase.GetMainAssetTypeAtPath(path) ?? typeof(Object))).ToList();
            GuidToolLog log = GuidToolLog.Open("Apply Broken Reference Repairs");
            bool applied = false;
            var restoredFiles = new List<string>();
            try
            {
                int inStage = 0;
                var unresolved = new List<string>();
                foreach (var candidate in restores) GuidToolReferenceRepair.ValidateRestore(candidate);
                if (stage != null && plan.References.ContainsKey(stagePath))
                {
                    inStage = GuidToolPrefabStageRepair.Apply(stage, Redirects(), unresolved);
                    plan.References.Remove(stagePath);
                    plan.Files.Remove(stagePath);
                }
                int changed = GuidToolReferenceRepair.Apply(plan, Redirects(), restores, restoredFiles, log);
                RiryLog.Info(RiryLog.GuidTools, GuidToolReferenceRepair.Title + ": rewrote " + changed + " file(s), restored " + restoredFiles.Count + " asset(s)" +
                    (restoredFiles.Count > 0 ? ", restored paths: " + string.Join(", ", restoredFiles) : "") +
                    (stagePath != null ? "; set " + inStage + " reference(s) in " + stagePath + " in Prefab Mode (not saved yet)" : "") +
                    (unresolved.Count > 0 ? "; no matching object for " + string.Join(", ", unresolved) : "") + ".");
                applied = true;
            }
            catch (Exception exception)
            {
                log.Write("FAILURE: " + exception);
                RiryLog.Exception(RiryLog.GuidTools, GuidToolReferenceRepair.Title + ": the repair failed", exception);
                EditorUtility.DisplayDialog(GuidToolReferenceRepair.Title + " Failed", exception.Message, "OK");
            }
            finally
            {
                log.Dispose();
            }
            if (!applied)
            {
                Rescan();
                return;
            }
            OfferControllerCleaner(controllers);
            // The next pass: the same files plus the restored ones, with what was already found.
            foreach (string restored in restoredFiles)
            {
                if (GuidToolRegenerate.IsSerializedFile(restored) && !files.Contains(restored))
                    files.Add(restored);
            }
            reason = "Next pass: what is still broken after the last Apply.";
            Rescan(true);
        }
    }
}

// ============================================================================
// GLOSSARY: Broken References window, fields and actions
// Drawing is in GuidToolBrokenReferenceWindow.UI.cs; the scan and repair are in Editor/GuidTools/GuidToolReferenceRepair.cs. Git history is searched when the project is in a repository.
// ============================================================================
//
// GuidToolBrokenReferenceWindow (this part)
//   files                 List<string>  Files scanned.
//   reason                string        Why the window opened.
//   plan                  GuidToolRepairPlan    Missing GUIDs, their files and candidates.
//   choices               Dictionary<string, int>  Chosen candidate per missing GUID (its list length = Other).
//   expanded              HashSet<GuidToolRepairCandidate>  Restores whose break options are open.
//   others                Dictionary<string, Object>  The asset picked under Other.
//   scroll                Vector2       Scroll position.
//   Open(files, reason)   Opens the window and scans.
//   OpenForOpenScenes(reason)  Scans the open scenes and the prefab in Prefab Mode.
//   OpenPaths()           Paths of the open scenes and that prefab.
//   Rescan(nextPass)      Scans, collects candidates (reusing the cache on a next pass), pre-selects single ones.
//   cache                 GuidToolRepairCache   Candidates already searched, kept between passes.
//   PreselectSingles()    Chooses the candidate of each missing GUID that has exactly one.
//   Chosen(guid) / OtherChosen(guid)  The chosen candidate, or whether Other is chosen.
//   Redirects()           Missing GUID to chosen asset GUID.
//   Restores()            Chosen Git restores.
//   FixMissingReferences(owner, restore)  Adds a restored file's missing references to the list, one level deeper.
//   ScrubUnusedOverrides(scanned)  Prefab Cleaner: asks before removing unused overrides, and separately (Yes / No) before
//                         removing those of missing objects.
//   ApplyRedirects()      Warns when a restore's break has no Fix (ABORT / ACCEPT BROKEN REFERENCES),
//                         confirms, restores, rewrites, reloads, then starts the next pass with the
//                         restored files added, until nothing is broken.
//
