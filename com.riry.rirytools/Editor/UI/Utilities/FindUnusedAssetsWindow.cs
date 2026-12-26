using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// The Find Unused Assets popup: the unused files of the right-clicked folder in a scroll box, a Move to folder under
    /// Assets/ (the prefix is not shown), then Cancel, Move all and Delete all.
    /// </summary>
    internal sealed class FindUnusedAssetsWindow : EditorWindow
    {
        private const float ListHeight = 240f;
        private FindUnusedAssets.Result result;
        // Kept through a script reload, which loses the result.
        [SerializeField] private string folder = "";
        [SerializeField] private string moveTo = FindUnusedAssets.DefaultTarget;
        private Vector2 scroll;

        internal static void Open(string folder)
        {
            FindUnusedAssets.Result scanned = Scan(folder);
            if (scanned == null) return;
            var window = CreateInstance<FindUnusedAssetsWindow>();
            window.titleContent = new GUIContent(FindUnusedAssets.Title);
            window.result = scanned;
            window.folder = folder;
            window.minSize = new Vector2(420f, 360f);
            window.ShowUtility();
        }

        // Asks to save when something is unsaved; false to stop. An open prefab can only be saved by the user.
        private static bool SaveFirst()
        {
            string unsaved = FindUnusedAssetsScan.Unsaved(out bool prefabMode);
            if (unsaved == null) return true;
            string message = "Not saved yet: " + unsaved + ".\n\nWhat they use isn't seen until they are saved, so files in use could be listed as unused.";
            if (prefabMode)
            {
                EditorUtility.DisplayDialog(FindUnusedAssets.Title, message + "\n\nSave the prefab open in Prefab Mode, then scan again.", "OK");
                return false;
            }
            if (!EditorUtility.DisplayDialog(FindUnusedAssets.Title, message, "Save and scan", "Cancel")) return false;
            AssetDatabase.SaveAssets();
            return EditorSceneManager.SaveOpenScenes();
        }

        // Scans behind a progress bar and logs the outcome; null when cancelled.
        private static FindUnusedAssets.Result Scan(string folder)
        {
            if (!SaveFirst())
            {
                RiryLog.Info(RiryLog.FindUnusedAssets, "Scan of " + folder + " cancelled; nothing was changed.");
                return null;
            }
            FindUnusedAssets.Result scanned;
            try
            {
                scanned = FindUnusedAssetsScan.Scan(folder,
                    (message, progress) => EditorUtility.DisplayCancelableProgressBar(FindUnusedAssets.Title, message, progress));
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
            if (scanned == null)
            {
                RiryLog.Info(RiryLog.FindUnusedAssets, "Scan of " + folder + " cancelled; nothing was changed.");
                return null;
            }
            RiryLog.Info(RiryLog.FindUnusedAssets, "Scanned " + folder + ": " + scanned.Unused.Count + " unused asset(s)" +
                (scanned.UnreachedIn.Count > 0 ? ", " + scanned.UnreachedIn.Count + " clip(s) only in unreached states" : "") + ".");
            return scanned;
        }

        private void OnGUI()
        {
            if (RiryToolGUI.Stopped()) return;
            if (result == null)
            {
                EditorGUILayout.HelpBox("The list was lost when the scripts reloaded.", MessageType.Info);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Cancel")) Close();
                    using (new EditorGUI.DisabledScope(!AssetDatabase.IsValidFolder(folder)))
                    {
                        if (GUILayout.Button("Scan again"))
                        {
                            result = Scan(folder);
                            RiryToolGUI.ExitAfterModal();
                        }
                    }
                }
                return;
            }
            EditorGUILayout.LabelField("Unused in " + result.Folder + " (" + result.Unused.Count + ")", EditorStyles.boldLabel);
            using (var view = new EditorGUILayout.ScrollViewScope(scroll, EditorStyles.helpBox, GUILayout.Height(ListHeight)))
            {
                scroll = view.scrollPosition;
                if (result.Unused.Count == 0)
                    EditorGUILayout.LabelField("No unused files found. Scripts, shaders, assembly definitions, DLLs, Editor folders and files that only use each other aren't listed.", EditorStyles.wordWrappedMiniLabel);
                foreach (string path in result.Unused)
                {
                    string label = path.Substring(result.Folder.Length).TrimStart('/');
                    List<UnityEditor.Animations.AnimatorController> via;
                    if (result.UnreachedIn.TryGetValue(path, out via))
                        label += "  (only in unreached states of " + string.Join(", ", via.ConvertAll(c => c != null ? c.name : "?")) + ")";
                    if (EditorGUILayout.LinkButton(new GUIContent(label, "Select " + path + " in the Project window.")))
                    {
                        Object asset = AssetDatabase.LoadMainAssetAtPath(path);
                        if (asset != null)
                        {
                            Selection.activeObject = asset;
                            EditorGUIUtility.PingObject(asset);
                        }
                    }
                }
            }

            GUILayout.FlexibleSpace();
            moveTo = EditorGUILayout.TextField(new GUIContent("Move to", "A folder inside the project's Assets folder. " +
                "Subfolders of " + result.Folder + " are kept below it."), moveTo);
            string targetError = FindUnusedAssetsApply.TargetError(moveTo);
            if (targetError != null) EditorGUILayout.HelpBox(targetError, MessageType.Warning);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Cancel")) Close();
                using (new EditorGUI.DisabledScope(result.Unused.Count == 0))
                {
                    using (new EditorGUI.DisabledScope(targetError != null))
                    {
                        if (GUILayout.Button("Move all"))
                        {
                            MoveAll();
                            RiryToolGUI.ExitAfterModal();
                        }
                    }
                    if (GUILayout.Button("Delete all"))
                    {
                        DeleteAll();
                        RiryToolGUI.ExitAfterModal();
                    }
                }
            }
        }

        // The list is from when the popup opened: scans again, and when anything changed since, shows the new list instead.
        private bool StillTheSame()
        {
            FindUnusedAssets.Result now = Scan(folder);
            if (now == null) return false;
            bool same = now.SameAs(result);
            result = now;
            if (same) return true;
            RiryLog.Info(RiryLog.FindUnusedAssets, "The unused files of " + folder + " changed since the popup opened; nothing was changed.");
            EditorUtility.DisplayDialog(FindUnusedAssets.Title, "The list changed since the popup opened, and was updated. Check it, then choose again.", "OK");
            return false;
        }

        private void MoveAll()
        {
            if (!StillTheSame()) return;
            int states = FindUnusedAssetsApply.StatesToRemoveCount(result);
            if (!EditorUtility.DisplayDialog(FindUnusedAssets.Title,
                    "Move " + result.Unused.Count + " asset(s) to " + FindUnusedAssetsApply.Target(moveTo) + "? Unity can't undo this." +
                    (states > 0 ? "\n\nThis also removes " + states + " unreached state(s) holding the listed clips from their controllers " +
                        "(one Ctrl+Z restores them)." : ""), "Move all", "Cancel"))
            {
                Cancelled("Move all");
                return;
            }
            var toRemove = FindUnusedAssetsApply.StatesToRemove(result);
            List<string> errors;
            EditorUtility.DisplayProgressBar(FindUnusedAssets.Title, "Moving " + result.Unused.Count + " asset(s)", 0.5f);
            try
            {
                errors = FindUnusedAssetsApply.Move(result, moveTo);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
            FindUnusedAssetsApply.KeepStatesOf(result, toRemove, errors);
            List<string> removed = FindUnusedAssetsApply.RemoveUnreachedStates(toRemove);
            Report("Moved", FindUnusedAssetsApply.Target(moveTo), removed, errors);
        }

        private void DeleteAll()
        {
            if (!StillTheSame()) return;
            int count = FindUnusedAssetsApply.StatesToRemoveCount(result);
            if (!EditorUtility.DisplayDialog(FindUnusedAssets.Title,
                    "Move " + result.Unused.Count + " asset(s) to the system trash? Unity can't undo this; they can be restored " +
                    "from the trash." + (count > 0 ? "\n\nThis also removes " + count + " unreached state(s) holding the listed clips from " +
                        "their controllers. Ctrl+Z restores the states only, not their clips." : ""), "Delete all", "Cancel"))
            {
                Cancelled("Delete all");
                return;
            }
            var toRemove = FindUnusedAssetsApply.StatesToRemove(result);
            List<string> errors = FindUnusedAssetsApply.Trash(result);
            FindUnusedAssetsApply.KeepStatesOf(result, toRemove, errors);
            List<string> states = FindUnusedAssetsApply.RemoveUnreachedStates(toRemove);
            Report("Moved to the trash", null, states, errors);
        }

        private void Cancelled(string action)
        {
            RiryLog.Info(RiryLog.FindUnusedAssets, action + " for " + result.Folder + " cancelled; nothing was changed.");
        }

        private void Report(string verb, string target, List<string> states, List<string> errors)
        {
            int done = result.Unused.Count - errors.Count;
            string message = verb + " " + done + " asset(s) from " + result.Folder + (target != null ? " to " + target : "") +
                ". Ctrl+Z doesn't undo this.\n" + string.Join("\n", result.Unused.Where(path => !errors.Exists(error => error == path || error.StartsWith(path + ": "))));
            if (states.Count > 0) message += "\n\nRemoved unreached states (Ctrl+Z restores them):\n" + string.Join("\n", states);
            RiryLog.Info(RiryLog.FindUnusedAssets, message);
            if (errors.Count > 0)
            {
                RiryLog.Warn(RiryLog.FindUnusedAssets, "Not done:\n" + string.Join("\n", errors));
                EditorUtility.DisplayDialog(FindUnusedAssets.Title, errors.Count + " asset(s) could not be handled. See the Console.", "OK");
            }
            Close();
        }
    }
}

// ============================================================================
// GLOSSARY: FindUnusedAssetsWindow
//   ListHeight               240: the scroll box of unused assets.
//   result / moveTo          The scan of the right-clicked folder / the Move to field, relative to Assets/ ("unused/"). A script
//                            reload loses the result; folder and moveTo stay, and the popup offers Scan again.
//   scroll                   The list's scroll position.
//   Open(folder) / Scan(folder)  Scans with a cancellable progress bar, then shows the popup (ShowUtility).
//   SaveFirst()              Before a scan, asks to save unsaved scenes and assets (FindUnusedAssetsScan.Unsaved); false stops.
//   OnGUI()                  The list (links that select and ping each asset; clips only in unreached states name their
//                            controllers), Move to with its warning, then Cancel, Move all and Delete all.
//   StillTheSame()           Scans again before a change; when the result differs (Result.SameAs), shows the new list and stops.
//   MoveAll() / DeleteAll()  Move / trash the assets, then remove the unreached states whose clips went; both ask first.
//   Cancelled(action)        The log line when that question is answered with Cancel.
//   Report(...)              One log entry with a line per file and state, a warning with what failed, a dialog when something failed, then closes.
// ============================================================================
