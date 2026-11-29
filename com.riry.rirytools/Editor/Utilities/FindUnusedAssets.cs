using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Find Unused Assets: the files in a folder (recursively) that nothing in the project references by GUID, plus the
    /// clips of that folder's animator controllers that only sit in states nothing transitions to. Moves them to another
    /// folder or to the system trash; the unreached states holding a removed clip are taken out of their controllers first
    /// and only what that removal leaves behind is purged, so no broken local references remain.
    /// </summary>
    internal static class FindUnusedAssets
    {
        internal const string Title = "Find Unused Assets";
        internal const string AssetsRoot = "Assets/";
        // Under AssetsRoot.
        internal const string DefaultTarget = "unused/";
        internal const string UndoName = "Find Unused Assets";
        // Used without a GUID reference, so never listed.
        private static readonly string[] SkippedExtensions = { ".cs", ".shader", ".cginc", ".hlsl", ".asmdef", ".asmref", ".dll" };

        internal sealed class Result
        {
            internal string Folder;
            // Asset paths, sorted.
            internal readonly List<string> Unused = new List<string>();
            // Clip path to the controllers where it only sits in unreached states.
            internal readonly Dictionary<string, List<AnimatorController>> UnreachedIn = new Dictionary<string, List<AnimatorController>>();
            // The unreached states taken out before the clips go.
            internal readonly Dictionary<AnimatorController, List<AnimatorState>> StatesToRemove = new Dictionary<AnimatorController, List<AnimatorState>>();
        }

        /// <summary>The selected Project folder, or null when the selection is not exactly one folder.</summary>
        internal static string SelectedFolder()
        {
            string[] guids = Selection.assetGUIDs;
            if (guids == null || guids.Length != 1) return null;
            string path = AssetDatabase.GUIDToAssetPath(guids[0]);
            return AssetDatabase.IsValidFolder(path) ? path : null;
        }

        /// <summary>
        /// Scans folder. progress gets a message and 0..1 and returns true to cancel; Scan then returns null.
        /// </summary>
        internal static Result Scan(string folder, Func<string, float, bool> progress)
        {
            var result = new Result { Folder = folder };
            var candidates = new HashSet<string>(AssetDatabase.FindAssets("", new[] { folder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => !string.IsNullOrEmpty(path) && !AssetDatabase.IsValidFolder(path) && !Skipped(path)));
            var referrers = candidates.ToDictionary(path => path, path => new List<string>());

            string[] all = AssetDatabase.GetAllAssetPaths();
            for (int i = 0; i < all.Length; i++)
            {
                if (i % 200 == 0 && progress("Reading references (" + i + " / " + all.Length + ")", (float)i / all.Length)) return null;
                string path = all[i];
                if (AssetDatabase.IsValidFolder(path)) continue;
                foreach (string dependency in AssetDatabase.GetDependencies(path, false))
                {
                    List<string> list;
                    if (dependency != path && referrers.TryGetValue(dependency, out list)) list.Add(path);
                }
            }

            // Per controller in the folder: the clips that only sit in unreached states, and those states.
            var unreachedClips = new Dictionary<AnimatorController, Dictionary<string, List<AnimatorState>>>();
            foreach (string path in candidates)
            {
                var controller = AssetDatabase.LoadMainAssetAtPath(path) as AnimatorController;
                if (controller != null) unreachedClips[controller] = UnreachedClips(controller);
            }

            foreach (KeyValuePair<string, List<string>> entry in referrers)
            {
                bool unused = true;
                var via = new List<AnimatorController>();
                foreach (string referrer in entry.Value)
                {
                    var controller = AssetDatabase.LoadMainAssetAtPath(referrer) as AnimatorController;
                    Dictionary<string, List<AnimatorState>> clips;
                    if (controller != null && unreachedClips.TryGetValue(controller, out clips) && clips.ContainsKey(entry.Key))
                    {
                        via.Add(controller);
                        continue;
                    }
                    unused = false;
                    break;
                }
                if (!unused) continue;
                result.Unused.Add(entry.Key);
                if (via.Count == 0) continue;
                result.UnreachedIn[entry.Key] = via;
                foreach (AnimatorController controller in via)
                {
                    List<AnimatorState> states;
                    if (!result.StatesToRemove.TryGetValue(controller, out states)) result.StatesToRemove[controller] = states = new List<AnimatorState>();
                    foreach (AnimatorState state in unreachedClips[controller][entry.Key])
                    {
                        if (!states.Contains(state)) states.Add(state);
                    }
                }
            }
            result.Unused.Sort(StringComparer.OrdinalIgnoreCase);
            return result;
        }

        private static bool Skipped(string path)
        {
            string extension = Path.GetExtension(path).ToLowerInvariant();
            if (SkippedExtensions.Contains(extension)) return true;
            return ("/" + path + "/").IndexOf("/Editor/", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // Clip path to the unreached states that hold it, for clips no reached state holds.
        private static Dictionary<string, List<AnimatorState>> UnreachedClips(AnimatorController controller)
        {
            var reached = new HashSet<AnimatorState>();
            var states = new List<AnimatorState>();
            foreach (AnimatorControllerLayer layer in controller.layers)
                Reach(layer.stateMachine, true, reached, states, new HashSet<AnimatorStateMachine>());

            var reachedClips = new HashSet<string>();
            var found = new Dictionary<string, List<AnimatorState>>();
            foreach (AnimatorState state in states)
            {
                foreach (string clip in Clips(controller, state))
                {
                    if (reached.Contains(state))
                    {
                        reachedClips.Add(clip);
                        continue;
                    }
                    List<AnimatorState> list;
                    if (!found.TryGetValue(clip, out list)) found[clip] = list = new List<AnimatorState>();
                    if (!list.Contains(state)) list.Add(state);
                }
            }
            foreach (string clip in reachedClips) found.Remove(clip);
            return found;
        }

        // A state is reached when it is a state machine's default or any transition leads to it.
        private static void Reach(AnimatorStateMachine machine, bool root, HashSet<AnimatorState> reached, List<AnimatorState> states,
            HashSet<AnimatorStateMachine> seen)
        {
            if (machine == null || !seen.Add(machine)) return;
            if (machine.defaultState != null) reached.Add(machine.defaultState);
            Lead(machine.entryTransitions, reached);
            // Unity only uses Any State transitions on a layer's own state machine.
            if (root) Lead(machine.anyStateTransitions, reached);
            foreach (ChildAnimatorState child in machine.states)
            {
                if (child.state == null) continue;
                states.Add(child.state);
                Lead(child.state.transitions, reached);
            }
            foreach (ChildAnimatorStateMachine child in machine.stateMachines)
            {
                if (child.stateMachine == null) continue;
                Lead(machine.GetStateMachineTransitions(child.stateMachine), reached);
                Reach(child.stateMachine, false, reached, states, seen);
            }
        }

        private static void Lead(IEnumerable<AnimatorTransitionBase> transitions, HashSet<AnimatorState> reached)
        {
            foreach (AnimatorTransitionBase transition in transitions)
            {
                if (transition != null && transition.destinationState != null) reached.Add(transition.destinationState);
            }
        }

        // Clip paths a state plays: its motion and, on synced layers, its override motions, through blend trees.
        private static IEnumerable<string> Clips(AnimatorController controller, AnimatorState state)
        {
            var motions = new List<Motion> { state.motion };
            foreach (AnimatorControllerLayer layer in controller.layers)
            {
                if (layer.syncedLayerIndex >= 0) motions.Add(layer.GetOverrideMotion(state));
            }
            var paths = new HashSet<string>();
            foreach (Motion motion in motions) Collect(motion, paths, new HashSet<BlendTree>());
            return paths;
        }

        private static void Collect(Motion motion, HashSet<string> paths, HashSet<BlendTree> seen)
        {
            var tree = motion as BlendTree;
            if (tree != null)
            {
                if (!seen.Add(tree)) return;
                foreach (ChildMotion child in tree.children) Collect(child.motion, paths, seen);
                return;
            }
            if (motion is AnimationClip && AssetDatabase.IsMainAsset(motion)) paths.Add(AssetDatabase.GetAssetPath(motion));
        }

        /// <summary>
        /// Removes the unreached states holding the clips about to go, then purges only what that removal left unused
        /// (Controller Cleaner, limited to those sub-assets). Controllers that are themselves going are skipped.
        /// One Undo group. Returns the removed states as "controller: state".
        /// </summary>
        internal static List<string> RemoveUnreachedStates(Result result)
        {
            var removed = new List<string>();
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(UndoName);
            foreach (KeyValuePair<AnimatorController, List<AnimatorState>> entry in result.StatesToRemove)
            {
                AnimatorController controller = entry.Key;
                if (controller == null || result.Unused.Contains(AssetDatabase.GetAssetPath(controller))) continue;
                var before = new HashSet<Object>(ControllerCleanerScan.Scan(controller).Unused);

                // Synced layers keep their own motion per state: clear it so the clip is not still referenced.
                Undo.RecordObject(controller, UndoName);
                AnimatorControllerLayer[] layers = controller.layers;
                foreach (AnimatorControllerLayer layer in layers)
                {
                    if (layer.syncedLayerIndex < 0) continue;
                    foreach (AnimatorState state in entry.Value) layer.SetOverrideMotion(state, null);
                }
                controller.layers = layers;

                foreach (AnimatorState state in entry.Value)
                {
                    if (state == null) continue;
                    foreach (AnimatorControllerLayer layer in controller.layers)
                    {
                        AnimatorStateMachine owner = Owner(layer.stateMachine, state);
                        if (owner == null) continue;
                        removed.Add(controller.name + ": " + state.name);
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

        /// <summary>How many states RemoveUnreachedStates would remove (controllers that are themselves going are skipped).</summary>
        internal static int StatesToRemoveCount(Result result)
        {
            return result.StatesToRemove.Where(entry => entry.Key != null && !result.Unused.Contains(AssetDatabase.GetAssetPath(entry.Key)))
                .Sum(entry => entry.Value.Count(state => state != null));
        }

        private static AnimatorStateMachine Owner(AnimatorStateMachine machine, AnimatorState state)
        {
            if (machine == null) return null;
            if (machine.states.Any(child => child.state == state)) return machine;
            foreach (ChildAnimatorStateMachine child in machine.stateMachines)
            {
                AnimatorStateMachine found = Owner(child.stateMachine, state);
                if (found != null) return found;
            }
            return null;
        }

        /// <summary>Why a Move to path (relative to Assets/) can't be used, or null.</summary>
        internal static string TargetError(string relative)
        {
            string trimmed = (relative ?? "").Trim().Trim('/');
            if (trimmed.Length == 0) return "Enter a folder to move to.";
            if (trimmed.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || trimmed.IndexOfAny(new[] { ':', '*', '?', '"', '<', '>', '|', '\\' }) >= 0)
                return "The folder name has characters that can't be used in a path.";
            if (trimmed.Split('/').Any(part => part.Trim().Length == 0 || part == "." || part == ".."))
                return "Each folder in the path needs a name (no empty, \".\" or \"..\" parts).";
            return null;
        }

        /// <summary>
        /// Moves every unused asset under Assets/relative, keeping its path inside the scanned folder. Returns one line
        /// per asset that could not be moved.
        /// </summary>
        internal static List<string> Move(Result result, string relative)
        {
            var errors = new List<string>();
            string target = AssetsRoot + relative.Trim().Trim('/');
            foreach (string path in result.Unused)
            {
                if (path.StartsWith(target + "/", StringComparison.Ordinal)) continue;
                string inside = path.Substring(result.Folder.Length).TrimStart('/');
                string destination = target + "/" + inside;
                string folder = Path.GetDirectoryName(destination).Replace('\\', '/');
                string error = EnsureFolder(folder);
                if (error == null)
                {
                    if (AssetDatabase.LoadMainAssetAtPath(destination) != null) destination = AssetDatabase.GenerateUniqueAssetPath(destination);
                    error = AssetDatabase.MoveAsset(path, destination);
                }
                if (!string.IsNullOrEmpty(error)) errors.Add(path + ": " + error);
            }
            return errors;
        }

        private static string EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return null;
            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            string error = EnsureFolder(parent);
            if (error != null) return error;
            string guid = AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
            return string.IsNullOrEmpty(guid) ? "could not create " + folder : null;
        }

        /// <summary>Moves every unused asset to the system trash. Returns the paths that could not be.</summary>
        internal static List<string> Trash(Result result)
        {
            var failed = new List<string>();
            AssetDatabase.MoveAssetsToTrash(result.Unused.ToArray(), failed);
            return failed;
        }
    }
}

// ============================================================================
// GLOSSARY: FindUnusedAssets
//   Title / UndoName         "Find Unused Assets": the menu entry, popup title and Undo group of the controller edits.
//   AssetsRoot / DefaultTarget  "Assets/" (hidden in the Move to field) / "unused/".
//   SkippedExtensions        .cs, .shader, .cginc, .hlsl, .asmdef, .asmref, .dll: never listed (nor anything under an Editor folder).
//   Result                   Folder, Unused (asset paths), UnreachedIn (clip path to controllers where it only sits in
//                            unreached states), StatesToRemove (per controller).
//   SelectedFolder()         The one selected Project folder, else null.
//   Scan(folder, progress)   Reads every project asset's direct dependencies (AssetDatabase.GetDependencies) and lists the
//                            folder's files nothing else references, or only the folder's controllers through unreached states.
//   UnreachedClips / Reach / Lead / Clips / Collect   A controller's states nothing leads to (not a default, no transition
//                            target; Any State only on a layer's root) and the clips only they play, synced motions and
//                            blend trees included.
//   RemoveUnreachedStates(result)  Clears synced override motions, removes the states, then runs Controller Cleaner's clean
//                            on only the sub-assets that removal left unused. One Undo group.
//   StatesToRemoveCount(result)  The states RemoveUnreachedStates would remove, for Move all's confirmation.
//   TargetError(relative)    Why a Move to path can't be used, or null.
//   Move(result, relative)   Moves each asset under Assets/relative, keeping its path inside the scanned folder (unique name
//                            on a clash). Asset moves can't be undone.
//   EnsureFolder(folder)     Creates missing folders.
//   Trash(result)            AssetDatabase.MoveAssetsToTrash. Can't be undone in Unity; recoverable from the system trash.
// ============================================================================
