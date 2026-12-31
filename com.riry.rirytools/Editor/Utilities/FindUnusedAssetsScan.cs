using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Riry.RiryTools.Editor
{
    /// <summary>Find Unused Assets' scan: which files of a folder nothing uses, and the unreached controller states holding clips.</summary>
    internal static class FindUnusedAssetsScan
    {
        // Often used without a GUID reference, so never listed. Other such files (Resources, .compute, .lilblock) are.
        private static readonly string[] SkippedExtensions = { ".cs", ".shader", ".cginc", ".hlsl", ".asmdef", ".asmref", ".dll" };

        /// <summary>The selected folder in Assets, or null when the selection is not exactly one such folder.</summary>
        internal static string SelectedFolder()
        {
            string[] guids = Selection.assetGUIDs;
            if (guids == null || guids.Length != 1) return null;
            string path = AssetDatabase.GUIDToAssetPath(guids[0]);
            // A folder in Packages belongs to its package.
            bool own = path == "Assets" || path.StartsWith(FindUnusedAssets.AssetsRoot, StringComparison.Ordinal);
            return own && AssetDatabase.IsValidFolder(path) ? path : null;
        }

        /// <summary>
        /// The unsaved scenes, open prefab and number of unsaved assets, or null when everything is saved. prefabMode: the
        /// prefab open in Prefab Mode is one of them.
        /// </summary>
        internal static string Unsaved(out bool prefabMode)
        {
            var names = new List<string>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene.isDirty) names.Add("the scene " + (scene.name.Length > 0 ? scene.name : "Untitled"));
            }
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            prefabMode = stage != null && stage.scene.isDirty;
            if (prefabMode) names.Add("the prefab " + stage.prefabContentsRoot.name);
            int assets = Resources.FindObjectsOfTypeAll<Object>().Where(each => EditorUtility.IsPersistent(each) && EditorUtility.IsDirty(each))
                .Select(AssetDatabase.GetAssetPath).Where(path => path.StartsWith(FindUnusedAssets.AssetsRoot, StringComparison.Ordinal)).Distinct().Count();
            if (assets > 0) names.Add(assets + " asset(s)");
            return names.Count > 0 ? string.Join(", ", names) : null;
        }

        /// <summary>
        /// Scans folder. progress gets a message and 0..1 and returns true to cancel; Scan then returns null.
        /// </summary>
        internal static FindUnusedAssets.Result Scan(string folder, Func<string, float, bool> progress)
        {
            var result = new FindUnusedAssets.Result { Folder = folder };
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

            // Again with the unused files left out as users, until no more are found. What an unused scene or prefab uses still
            // counts as used: nothing references an avatar's own scene, and its files must not be listed for that.
            var unusedSoFar = new HashSet<string>();
            int before;
            do
            {
                before = unusedSoFar.Count;
                foreach (KeyValuePair<string, List<string>> entry in referrers)
                {
                    if (!unusedSoFar.Contains(entry.Key) && entry.Value.TrueForAll(referrer => Ignored(referrer, unusedSoFar) ||
                            OnlyUnreached(referrer, entry.Key, unreachedClips) != null))
                        unusedSoFar.Add(entry.Key);
                }
            }
            while (unusedSoFar.Count > before);

            foreach (KeyValuePair<string, List<string>> entry in referrers)
            {
                if (!unusedSoFar.Contains(entry.Key)) continue;
                var via = new List<AnimatorController>();
                foreach (string referrer in entry.Value)
                {
                    AnimatorController controller = Ignored(referrer, unusedSoFar) ? null : OnlyUnreached(referrer, entry.Key, unreachedClips);
                    if (controller != null) via.Add(controller);
                }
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
                        if (!result.ClipsOf.TryGetValue(state, out HashSet<string> held)) result.ClipsOf[state] = held = new HashSet<string>();
                        held.Add(entry.Key);
                    }
                }
            }
            result.Unused.Sort(StringComparer.OrdinalIgnoreCase);
            result.Guids.AddRange(result.Unused.Select(AssetDatabase.AssetPathToGUID));
            return result;
        }

        // An unused file doesn't make what it uses used, unless it is a scene or prefab.
        private static bool Ignored(string referrer, HashSet<string> unused)
        {
            return unused.Contains(referrer) && !referrer.EndsWith(".unity", StringComparison.OrdinalIgnoreCase) &&
                !referrer.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase);
        }

        // The controller at referrer when only its unreached states hold the clip, else null.
        private static AnimatorController OnlyUnreached(string referrer, string clip, Dictionary<AnimatorController, Dictionary<string, List<AnimatorState>>> unreachedClips)
        {
            if (!referrer.EndsWith(".controller", StringComparison.OrdinalIgnoreCase)) return null;
            var controller = AssetDatabase.LoadMainAssetAtPath(referrer) as AnimatorController;
            Dictionary<string, List<AnimatorState>> clips;
            return controller != null && unreachedClips.TryGetValue(controller, out clips) && clips.ContainsKey(clip) ? controller : null;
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
                Reach(layer.stateMachine, reached, states);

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
            if (found.Count > 0)
            {
                foreach (string clip in UsedElsewhere(controller, states.Where(state => !reached.Contains(state)))) found.Remove(clip);
            }
            return found;
        }

        // The clips anything in the controller's file references apart from its unreached states: behaviours, other
        // controllers in the file and blend trees no state plays.
        private static HashSet<string> UsedElsewhere(AnimatorController controller, IEnumerable<AnimatorState> unreached)
        {
            var clips = new HashSet<string>();
            var skipped = new HashSet<Object>(unreached);
            foreach (AnimatorState state in skipped.Cast<AnimatorState>().ToList())
            {
                AddTrees(state.motion, skipped);
                foreach (AnimatorControllerLayer layer in controller.layers)
                {
                    if (layer.syncedLayerIndex >= 0) AddTrees(layer.GetOverrideMotion(state), skipped);
                }
            }
            var visit = new Queue<Object>(AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(controller)).Where(each => each != null && !skipped.Contains(each)));
            while (visit.Count > 0)
            {
                Object item = visit.Dequeue();
                using (var serialized = new SerializedObject(item))
                {
                    foreach (SerializedProperty property in SerializedReferences.Each(serialized))
                    {
                        Object target = property.objectReferenceValue;
                        // A synced layer's motion for an unreached state goes with that state.
                        if (target == null || item == controller && IsSyncedMotionOf(serialized, property.propertyPath, skipped)) continue;
                        if (target is AnimationClip) clips.Add(AssetDatabase.GetAssetPath(target));
                        // A tree of an unreached state that something else plays too.
                        else if (target is BlendTree && skipped.Remove(target)) visit.Enqueue(target);
                    }
                }
            }
            return clips;
        }

        private static void AddTrees(Motion motion, HashSet<Object> trees)
        {
            var tree = motion as BlendTree;
            if (tree == null || !trees.Add(tree)) return;
            foreach (ChildMotion child in tree.children) AddTrees(child.motion, trees);
        }

        private static bool IsSyncedMotionOf(SerializedObject controller, string path, HashSet<Object> states)
        {
            const string motion = ".m_Motion";
            if (!path.EndsWith("]" + motion, StringComparison.Ordinal)) return false;
            SerializedProperty state = controller.FindProperty(path.Substring(0, path.Length - motion.Length) + ".m_State");
            return state != null && state.objectReferenceValue != null && states.Contains(state.objectReferenceValue);
        }

        // A state is reached when it is a state machine's default or any transition leads to it.
        private static void Reach(AnimatorStateMachine root, HashSet<AnimatorState> reached, List<AnimatorState> states)
        {
            foreach (AnimatorStateMachine machine in AnimatorGraph.Machines(root))
            {
                if (machine.defaultState != null) reached.Add(machine.defaultState);
                Lead(machine.entryTransitions, reached);
                // Unity only uses Any State transitions on a layer's own state machine.
                if (machine == root) Lead(machine.anyStateTransitions, reached);
                foreach (ChildAnimatorState child in machine.states)
                {
                    if (child.state == null) continue;
                    states.Add(child.state);
                    Lead(child.state.transitions, reached);
                }
                foreach (ChildAnimatorStateMachine child in machine.stateMachines)
                {
                    if (child.stateMachine != null) Lead(machine.GetStateMachineTransitions(child.stateMachine), reached);
                }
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
    }
}

// ============================================================================
// GLOSSARY: FindUnusedAssetsScan
//   SkippedExtensions        .cs, .shader, .cginc, .hlsl, .asmdef, .asmref, .dll: never listed (nor anything under an Editor folder).
//   SelectedFolder()         The one selected folder in Assets, else null.
//   Unsaved(out prefabMode)  Names the unsaved scenes, the open prefab and the number of unsaved assets, or null.
//   Scan(folder, progress)   Reads every project asset's direct dependencies (AssetDatabase.GetDependencies) and lists the
//                            folder's files nothing else references, or only the folder's controllers through unreached states; repeated
//                            with the unused files left out until no more are found.
//   Ignored / OnlyUnreached  An unused file (not a scene or prefab) no longer counts as a user / the controller when only its
//                            unreached states hold the clip.
//   UnreachedClips / Reach (AnimatorGraph) / Lead / Clips / Collect   A controller's states nothing leads to (not a default, no transition
//                            target; Any State only on a layer's root) and the clips only they play, synced motions and
//                            blend trees included.
//   UsedElsewhere / AddTrees / IsSyncedMotionOf  The clips the rest of the controller's file references (behaviours, other
//                            controllers, leftover trees): those aren't listed.
// ============================================================================
