using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Controller Cleaner's copies: a blend tree unused in the controller being cleaned may still be played by another
    /// controller. That controller gets its own copy inside its file and plays it instead, so the clean can remove the original.
    /// </summary>
    internal static class ControllerCleanerCopies
    {
        /// <summary>
        /// Copies each unused blend tree another controller plays into that controller and points it at the copy. Recorded
        /// for Undo in the caller's group; saves and logs the controllers it changed.
        /// </summary>
        internal static void Make(ControllerCleanerScan.Result result)
        {
            var lines = new List<string>();
            foreach (AnimatorController user in Users(result))
            {
                var copies = new Dictionary<BlendTree, BlendTree>();
                Visit(user, result, (owner, tree) =>
                {
                    BlendTree copy = Copy(tree, user, AssetDatabase.GetAssetPath(result.Controller), copies);
                    var state = owner as AnimatorState;
                    if (state != null)
                    {
                        Undo.RecordObject(state, "Controller Cleaner");
                        state.motion = copy;
                    }
                    // A synced layer's own motion is set by Visit.
                    else if (owner is BlendTree above) SetChildren(above, motion => motion == tree ? copy : motion);
                    EditorUtility.SetDirty(owner);
                    // A blend tree in a file of its own.
                    if (AssetDatabase.GetAssetPath(owner) != AssetDatabase.GetAssetPath(user)) AssetDatabase.SaveAssetIfDirty(owner);
                    return copy;
                });
                EditorUtility.SetDirty(user);
                AssetDatabase.SaveAssetIfDirty(user);
                lines.Add(AssetDatabase.GetAssetPath(user) + ": " + string.Join(", ", copies.Keys.Select(t => t.name)));
            }
            if (lines.Count > 0)
                RiryLog.Info(RiryLog.ControllerCleaner, "Copied blend trees of " + AssetDatabase.GetAssetPath(result.Controller) +
                    " into the controllers that use them:\n" + string.Join("\n", lines));
        }

        /// <summary>The question's lines naming the controllers that would get copies, or "" when there are none.</summary>
        internal static string Note(IEnumerable<ControllerCleanerScan.Result> results)
        {
            List<string> users = results.SelectMany(Users).Distinct().Select(user => user.name).ToList();
            return users.Count == 0 ? "" : "\n\nBlend trees that other controllers use are first copied into them: " +
                string.Join(", ", users.Take(10)) + (users.Count > 10 ? " and " + (users.Count - 10) + " more" : "") + ".";
        }

        // The other controllers in Assets that play one of the result's unused blend trees.
        private static List<AnimatorController> Users(ControllerCleanerScan.Result result)
        {
            var users = new List<AnimatorController>();
            if (!result.Unused.Any(item => item is BlendTree)) return users;
            string source = AssetDatabase.GetAssetPath(result.Controller);
            // Saved references from the asset database; loaded controllers too, whose references may not be saved yet.
            var paths = new HashSet<string>(AssetDatabase.FindAssets("t:AnimatorController", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => AssetDatabase.GetDependencies(path, false).Contains(source)));
            paths.UnionWith(Resources.FindObjectsOfTypeAll<AnimatorController>().Select(AssetDatabase.GetAssetPath).Where(path => path.StartsWith("Assets/", StringComparison.Ordinal)));
            paths.Remove(source);
            foreach (AnimatorController controller in paths.SelectMany(AssetDatabase.LoadAllAssetsAtPath).OfType<AnimatorController>())
            {
                bool uses = false;
                Visit(controller, result, (owner, tree) =>
                {
                    uses = true;
                    return tree;
                });
                if (uses) users.Add(controller);
            }
            return users;
        }

        private delegate BlendTree Replace(Object owner, BlendTree tree);

        // Each place the controller's layers play an unused blend tree of the result: a state, a blend tree above it, or a
        // synced layer's own motion (owner is then the controller), which is set to what replace returns.
        private static void Visit(AnimatorController controller, ControllerCleanerScan.Result result, Replace replace)
        {
            var unused = new HashSet<Object>(result.Unused);
            var seen = new HashSet<BlendTree>();
            AnimatorControllerLayer[] layers = controller.layers;
            bool changed = false;
            foreach (AnimatorControllerLayer layer in layers)
            {
                if (layer.stateMachine != null)
                {
                    foreach (AnimatorState state in AnimatorGraph.States(layer.stateMachine)) Motion(state, state.motion, unused, seen, replace);
                }
                AnimatorStateMachine synced = AnimatorGraph.SyncedMachine(layers, layer);
                if (synced == null) continue;
                foreach (AnimatorState state in AnimatorGraph.States(synced))
                {
                    var tree = layer.GetOverrideMotion(state) as BlendTree;
                    if (tree == null) continue;
                    if (!unused.Contains(tree))
                    {
                        Motion(controller, tree, unused, seen, replace);
                        continue;
                    }
                    BlendTree with = replace(controller, tree);
                    if (with == tree) continue;
                    layer.SetOverrideMotion(state, with);
                    changed = true;
                }
            }
            if (!changed) return;
            Undo.RecordObject(controller, "Controller Cleaner");
            controller.layers = layers;
        }

        // An unused tree is replaced whole; a tree that stays is searched for unused ones in it.
        private static void Motion(Object owner, Motion motion, HashSet<Object> unused, HashSet<BlendTree> seen, Replace replace)
        {
            var tree = motion as BlendTree;
            if (tree == null) return;
            if (unused.Contains(tree))
            {
                replace(owner, tree);
                return;
            }
            if (!seen.Add(tree)) return;
            foreach (ChildMotion child in tree.children) Motion(tree, child.motion, unused, seen, replace);
        }

        // The tree and the blend trees in it that are in the same file, copied into the user's file, each once.
        private static BlendTree Copy(BlendTree tree, AnimatorController user, string source, Dictionary<BlendTree, BlendTree> copies)
        {
            BlendTree copy;
            if (copies.TryGetValue(tree, out copy)) return copy;
            copy = new BlendTree();
            EditorUtility.CopySerialized(tree, copy);
            copies.Add(tree, copy);
            AssetDatabase.AddObjectToAsset(copy, user);
            Undo.RegisterCreatedObjectUndo(copy, "Controller Cleaner");
            SetChildren(copy, motion =>
            {
                var child = motion as BlendTree;
                return child != null && AssetDatabase.GetAssetPath(child) == source ? Copy(child, user, source, copies) : motion;
            });
            return copy;
        }

        // Only the motions are written: setting BlendTree.children works automatic thresholds out again.
        private static void SetChildren(BlendTree tree, Func<Motion, Motion> pick)
        {
            var serialized = new SerializedObject(tree);
            SerializedProperty children = serialized.FindProperty("m_Childs");
            for (int i = 0; i < children.arraySize; i++)
            {
                SerializedProperty motion = children.GetArrayElementAtIndex(i).FindPropertyRelative("m_Motion");
                motion.objectReferenceValue = pick(motion.objectReferenceValue as Motion);
            }
            serialized.ApplyModifiedProperties();
        }
    }
}

// ============================================================================
// GLOSSARY: Controller Cleaner copies (window: Editor/UI/AnimatorTools/ControllerCleanerWindow.cs)
// ============================================================================
//
// ControllerCleanerCopies (this file)
//   Make(result)             Copies each unused blend tree another controller plays into that controller, points it at the copy,
//                            saves it and logs it. ControllerCleanerClean calls it before it removes anything.
//   Note(results)            The Clean question's line naming the controllers that would get copies, or "".
//   Users(result)            The other controllers in Assets that play one of the result's unused blend trees.
//   Visit(controller, result, replace)  Each place the layers play one: a state, a blend tree above it, a synced layer's motion.
//   Motion(...)              Visit below one motion; an unused tree is replaced whole.
//   Copy(tree, user, source, copies)  The tree and the trees in it from the same file, each once.
//   SetChildren(tree, pick)  Writes the child motions only, so thresholds stay.
