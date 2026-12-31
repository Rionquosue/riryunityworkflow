using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Find Unused Assets' changes: removes the unreached states holding the listed clips (only what that removal leaves is
    /// purged), then moves the files or sends them to the system trash.
    /// </summary>
    internal static class FindUnusedAssetsApply
    {
        /// <summary>
        /// Removes the unreached states whose clips went (StatesToRemove, KeepStatesOf), then purges only what that removal left unused
        /// (Controller Cleaner, limited to those sub-assets).
        /// One Undo group, or none when there is nothing to remove. Returns the removed states as "controller: state".
        /// </summary>
        internal static List<string> RemoveUnreachedStates(Dictionary<AnimatorController, List<AnimatorState>> statesToRemove)
        {
            var removed = new List<string>();
            if (statesToRemove.Count == 0) return removed;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(FindUnusedAssets.UndoName);
            foreach (KeyValuePair<AnimatorController, List<AnimatorState>> entry in statesToRemove)
            {
                AnimatorController controller = entry.Key;
                if (controller == null) continue;
                var before = new HashSet<Object>(ControllerCleanerScan.Scan(controller).Unused);

                // Synced layers keep an own motion and own behaviours per state: those entries go with it.
                DropSyncedEntries(controller, entry.Value);

                foreach (AnimatorState state in entry.Value)
                {
                    if (state == null) continue;
                    foreach (AnimatorControllerLayer layer in controller.layers)
                    {
                        AnimatorStateMachine owner = AnimatorGraph.OwnerOf(layer.stateMachine, state);
                        if (owner == null) continue;
                        removed.Add(controller.name + ": " + state.name);
                        // RemoveState deletes the state's blend tree, which another controller may play: the clean below copies it
                        // there first, so the state lets go of it. RecordObject would store the state too late, after RemoveState
                        // has deleted it, and one undo would bring it back without its motion.
                        Undo.RegisterCompleteObjectUndo(state, FindUnusedAssets.UndoName);
                        state.motion = null;
                        owner.RemoveState(state);
                        break;
                    }
                }

                ControllerCleanerScan.Result after = ControllerCleanerScan.Scan(controller);
                after.Unused.RemoveAll(item => before.Contains(item));
                ControllerCleanerClean.Clean(after);
            }
            Undo.CollapseUndoOperations(group);
            return removed;
        }

        private static void DropSyncedEntries(AnimatorController controller, List<AnimatorState> states)
        {
            var serialized = new SerializedObject(controller);
            SerializedProperty layers = serialized.FindProperty("m_AnimatorLayers");
            for (int i = 0; i < layers.arraySize; i++)
            {
                foreach (string list in new[] { "m_Motions", "m_Behaviours" })
                {
                    SerializedProperty entries = layers.GetArrayElementAtIndex(i).FindPropertyRelative(list);
                    for (int e = entries.arraySize - 1; e >= 0; e--)
                    {
                        if (states.Contains(entries.GetArrayElementAtIndex(e).FindPropertyRelative("m_State").objectReferenceValue as AnimatorState))
                            entries.DeleteArrayElementAtIndex(e);
                    }
                }
            }
            serialized.ApplyModifiedProperties();
        }

        /// <summary>
        /// The states to remove, per controller. Worked out before the files go: a controller that goes too is left alone, and
        /// is only known by its path until then.
        /// </summary>
        internal static Dictionary<AnimatorController, List<AnimatorState>> StatesToRemove(FindUnusedAssets.Result result)
        {
            return result.StatesToRemove.Where(entry => entry.Key != null && !result.Unused.Contains(AssetDatabase.GetAssetPath(entry.Key)))
                .ToDictionary(entry => entry.Key, entry => entry.Value.Where(state => state != null).ToList());
        }

        /// <summary>Takes out the states none of whose clips went (failed holds a line per file that didn't, starting with its path).</summary>
        internal static void KeepStatesOf(FindUnusedAssets.Result result, Dictionary<AnimatorController, List<AnimatorState>> states, List<string> failed)
        {
            var stayed = new HashSet<string>(result.Unused.Where(path => failed.Exists(line => line == path || line.StartsWith(path + ": ", StringComparison.Ordinal))));
            foreach (AnimatorController controller in states.Keys.ToList())
            {
                states[controller].RemoveAll(state => result.ClipsOf[state].IsSubsetOf(stayed));
                if (states[controller].Count == 0) states.Remove(controller);
            }
        }

        /// <summary>How many states RemoveUnreachedStates would remove (controllers that are themselves going are skipped).</summary>
        internal static int StatesToRemoveCount(FindUnusedAssets.Result result)
        {
            return StatesToRemove(result).Sum(entry => entry.Value.Count);
        }

        /// <summary>Why a Move to path (relative to Assets/) can't be used, or null.</summary>
        internal static string TargetError(string relative)
        {
            string trimmed = Target(relative).Substring(FindUnusedAssets.AssetsRoot.Length);
            if (trimmed.Length == 0) return "Enter a folder to move to.";
            if (trimmed.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || trimmed.IndexOfAny(new[] { ':', '*', '?', '"', '<', '>', '|', '\\' }) >= 0)
                return "The folder name has characters that can't be used in a path.";
            if (trimmed.Split('/').Any(part => part.Trim().Length == 0 || part == "." || part == ".."))
                return "Each folder in the path needs a name (no empty, \".\" or \"..\" parts).";
            // Unity leaves out folders like these, and Windows can't keep them.
            if (trimmed.Split('/').Any(part => part != part.Trim() || part.StartsWith(".") || part.EndsWith(".") || part.EndsWith("~") || Reserved.IsMatch(part)))
                return "A folder name can't start or end with a space or a dot, end with ~, or be a Windows device name such as con.";
            string path = FindUnusedAssets.AssetsRoot.TrimEnd('/');
            foreach (string part in trimmed.Split('/'))
            {
                path += "/" + part;
                if (File.Exists(Path.Combine(RiryToolsPaths.ProjectRoot, path))) return path + " is a file, not a folder.";
            }
            return null;
        }

        private static readonly Regex Reserved = new Regex(@"^(con|prn|aux|nul|com\d|lpt\d|cvs)(\..*)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>The Move to field as a path under Assets/; an "Assets/" typed in front isn't doubled.</summary>
        internal static string Target(string relative)
        {
            string trimmed = (relative ?? "").Trim().Trim('/');
            if (trimmed.Equals("Assets", StringComparison.OrdinalIgnoreCase)) trimmed = "";
            if (trimmed.StartsWith(FindUnusedAssets.AssetsRoot, StringComparison.OrdinalIgnoreCase)) trimmed = trimmed.Substring(FindUnusedAssets.AssetsRoot.Length).Trim('/');
            return FindUnusedAssets.AssetsRoot + trimmed;
        }

        /// <summary>
        /// Moves every unused asset under Assets/relative, keeping its path inside the scanned folder. Returns one line
        /// per asset that could not be moved.
        /// </summary>
        internal static List<string> Move(FindUnusedAssets.Result result, string relative)
        {
            var errors = new List<string>();
            string target = Target(relative);
            // The folders and free names first: inside the batch below, Unity doesn't see what was just made or moved.
            var moves = new List<KeyValuePair<string, string>>();
            var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string path in result.Unused)
            {
                if (path.StartsWith(target + "/", StringComparison.Ordinal))
                {
                    errors.Add(path + ": already in " + target);
                    continue;
                }
                string inside = path.Substring(result.Folder.Length).TrimStart('/');
                string destination = target + "/" + inside;
                string folder = Path.GetDirectoryName(destination).Replace('\\', '/');
                string error = AssetFolders.Ensure(folder);
                if (error != null)
                {
                    errors.Add(path + ": " + error);
                    continue;
                }
                string name = Path.GetFileNameWithoutExtension(destination);
                for (int number = 1; taken.Contains(destination) || File.Exists(Path.Combine(RiryToolsPaths.ProjectRoot, destination)); number++)
                    destination = folder + "/" + name + " " + number + Path.GetExtension(path);
                taken.Add(destination);
                moves.Add(new KeyValuePair<string, string>(path, destination));
            }
            // Imported once at the end, not after every file.
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (KeyValuePair<string, string> move in moves)
                {
                    string error = AssetDatabase.MoveAsset(move.Key, move.Value);
                    if (!string.IsNullOrEmpty(error)) errors.Add(move.Key + ": " + error);
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
            return errors;
        }

        /// <summary>Moves every unused asset to the system trash. Returns the paths that could not be.</summary>
        internal static List<string> Trash(FindUnusedAssets.Result result)
        {
            var failed = new List<string>();
            AssetDatabase.MoveAssetsToTrash(result.Unused.ToArray(), failed);
            return failed;
        }
    }
}

// ============================================================================
// GLOSSARY: FindUnusedAssetsApply
//   StatesToRemove(result)   The states to remove per controller, without controllers that go themselves; read before the files go.
//   KeepStatesOf(result, states, failed)  Leaves out states none of whose clips could be moved or trashed.
//   RemoveUnreachedStates(states)  Drops the states' entries in synced layers (DropSyncedEntries), removes the
//                            states, then runs Controller Cleaner's clean
//                            on only the sub-assets that removal left unused. One Undo group.
//   StatesToRemoveCount(result)  The states RemoveUnreachedStates would remove, for Move all's confirmation.
//   TargetError(relative)    Why a Move to path can't be used (characters, empty or Reserved names, a file in the way), or null.
//   Target(relative)         The Move to field as a path under Assets/, without a doubled "Assets/".
//   Move(result, relative)   Moves each asset under Assets/relative, keeping its path inside the scanned folder (unique name
//                            on a clash; files already under it are reported as not moved), in one
//                            StartAssetEditing batch. Asset moves can't be undone.
//   Trash(result)            AssetDatabase.MoveAssetsToTrash. Can't be undone in Unity; recoverable from the system trash.
// ============================================================================
