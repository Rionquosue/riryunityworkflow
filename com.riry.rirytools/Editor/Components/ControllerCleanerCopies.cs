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
    /// controller, or be part of a blend tree in a file of its own. That file (the user) gets its own copy and plays it
    /// instead, so the clean can remove the original.
    /// </summary>
    internal static class ControllerCleanerCopies
    {
        private const string UndoName = "Controller Cleaner";

        /// <summary>
        /// Copies each unused blend tree another file plays into that file and points it at the copy. Recorded for Undo in
        /// the caller's group; saves the files it changed and logs them.
        /// </summary>
        internal static void Make(ControllerCleanerScan.Result result)
        {
            var lines = new List<string>();
            string source = AssetDatabase.GetAssetPath(result.Controller);
            foreach (Object user in Users(new[] { result }))
            {
                var copies = new Dictionary<BlendTree, BlendTree>();
                Visit(user, new HashSet<Object>(result.Unused), (owner, tree) =>
                {
                    BlendTree copy = Copy(tree, user, source, copies);
                    if (owner is AnimatorState state)
                    {
                        Undo.RecordObject(state, UndoName);
                        state.motion = copy;
                    }
                    // A synced layer's own motion is set by Visit.
                    else if (owner is BlendTree above) SetChildren(above, motion => motion == tree ? copy : motion);
                    EditorUtility.SetDirty(owner);
                    return copy;
                });
                EditorUtility.SetDirty(user);
                AssetDatabase.SaveAssetIfDirty(user);
                lines.Add(AssetDatabase.GetAssetPath(user) + ": " + string.Join(", ", copies.Keys.Select(t => t.name)));
            }
            if (lines.Count > 0)
                RiryLog.Info(RiryLog.ControllerCleaner, "Copied blend trees of " + source + " into the files that use them:\n" + string.Join("\n", lines));
        }

        /// <summary>The question's lines naming the files that would get copies, or "" when there are none.</summary>
        internal static string Note(ICollection<ControllerCleanerScan.Result> results)
        {
            List<string> users = Users(results).Select(AssetDatabase.GetAssetPath).Distinct().ToList();
            return users.Count == 0 ? "" : "\n\nBlend trees that other files use are first copied into them:\n" +
                string.Join("\n", users.Take(10)) + (users.Count > 10 ? "\nand " + (users.Count - 10) + " more" : "");
        }

        // The other controllers in Assets, and the blend trees there in files of their own, that play one of the results'
        // unused blend trees. Each is read once, however many results there are.
        private static List<Object> Users(ICollection<ControllerCleanerScan.Result> results)
        {
            var users = new List<Object>();
            var unused = new HashSet<Object>(results.SelectMany(r => r.Unused).Where(item => item is BlendTree));
            if (unused.Count == 0) return users;
            var sources = new HashSet<string>(unused.Select(AssetDatabase.GetAssetPath));
            // Saved references from the asset database; loaded files too, whose references may not be saved yet.
            var paths = new HashSet<string>(new[] { "t:AnimatorController", "t:BlendTree" }.SelectMany(filter => AssetDatabase.FindAssets(filter, new[] { "Assets" }))
                .Distinct().Select(AssetDatabase.GUIDToAssetPath).Where(path => AssetDatabase.GetDependencies(path, false).Any(sources.Contains)));
            paths.UnionWith(Resources.FindObjectsOfTypeAll<AnimatorController>().Cast<Object>().Concat(Resources.FindObjectsOfTypeAll<BlendTree>())
                .Select(AssetDatabase.GetAssetPath).Where(path => path.StartsWith("Assets/", StringComparison.Ordinal)));
            foreach (string path in paths)
            {
                IEnumerable<Object> inFile = AssetDatabase.LoadAllAssetsAtPath(path).Where(item => item is AnimatorController);
                if (AssetDatabase.LoadMainAssetAtPath(path) is BlendTree alone) inFile = inFile.Append(alone);
                foreach (Object user in inFile)
                {
                    bool uses = false;
                    Visit(user, unused, (owner, tree) =>
                    {
                        uses = true;
                        return tree;
                    });
                    if (uses) users.Add(user);
                }
            }
            return users;
        }

        private delegate BlendTree Replace(Object owner, BlendTree tree);

        // Each place the user plays an unused blend tree of another file: for a controller a state, a blend tree above it, or a
        // synced layer's own motion (owner is then the controller), which is set to what replace returns; for a blend tree
        // the trees in it. Trees in a third file are left to that file.
        private static void Visit(Object user, HashSet<Object> unused, Replace replace)
        {
            string file = AssetDatabase.GetAssetPath(user);
            var seen = new HashSet<BlendTree>();
            if (user is BlendTree alone)
            {
                Motion(null, alone, file, unused, seen, replace);
                return;
            }
            var controller = (AnimatorController)user;
            AnimatorControllerLayer[] layers = controller.layers;
            bool changed = false;
            foreach (AnimatorControllerLayer layer in layers)
            {
                if (layer.stateMachine != null)
                {
                    foreach (AnimatorState state in AnimatorGraph.States(layer.stateMachine)) Motion(state, state.motion, file, unused, seen, replace);
                }
                AnimatorStateMachine synced = AnimatorGraph.SyncedMachine(layers, layer);
                if (synced == null) continue;
                foreach (AnimatorState state in AnimatorGraph.States(synced))
                {
                    var tree = layer.GetOverrideMotion(state) as BlendTree;
                    if (tree == null) continue;
                    if (!unused.Contains(tree) || AssetDatabase.GetAssetPath(tree) == file)
                    {
                        Motion(controller, tree, file, unused, seen, replace);
                        continue;
                    }
                    BlendTree with = replace(controller, tree);
                    if (with == tree) continue;
                    layer.SetOverrideMotion(state, with);
                    changed = true;
                }
            }
            if (!changed) return;
            Undo.RecordObject(controller, UndoName);
            controller.layers = layers;
        }

        // An unused tree of another file is replaced whole; the user's own trees are searched for such trees in them.
        private static void Motion(Object owner, Motion motion, string file, HashSet<Object> unused, HashSet<BlendTree> seen, Replace replace)
        {
            var tree = motion as BlendTree;
            if (tree == null) return;
            if (AssetDatabase.GetAssetPath(tree) != file)
            {
                if (unused.Contains(tree)) replace(owner, tree);
                return;
            }
            if (!seen.Add(tree)) return;
            foreach (ChildMotion child in tree.children) Motion(tree, child.motion, file, unused, seen, replace);
        }

        // The tree and the blend trees in it that are in the same file, copied into the user's file, each once.
        private static BlendTree Copy(BlendTree tree, Object user, string source, Dictionary<BlendTree, BlendTree> copies)
        {
            BlendTree copy;
            if (copies.TryGetValue(tree, out copy)) return copy;
            copy = new BlendTree();
            EditorUtility.CopySerialized(tree, copy);
            // Hidden in the Project window like the original.
            copy.hideFlags = tree.hideFlags;
            copies.Add(tree, copy);
            AssetDatabase.AddObjectToAsset(copy, user);
            Undo.RegisterCreatedObjectUndo(copy, UndoName);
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
//   Make(result)             Copies each unused blend tree another file plays into that file, points it at the copy, saves it
//                            and logs it. ControllerCleanerClean calls it before it removes anything.
//   Note(results)            The Clean question's lines naming the files that would get copies, or "".
//   Users(results)           The other controllers in Assets, and blend trees in files of their own, that play one of them.
//   Visit(user, unused, replace)  Each place a user plays one: a state, a blend tree above it, a synced layer's motion.
//   Motion(...)              Visit below one motion, within the user's file; an unused tree is replaced whole.
//   Copy(tree, user, source, copies)  The tree and the trees in it from the same file, each once.
//   SetChildren(tree, pick)  Writes the child motions only, so thresholds stay.
//   UndoName                 "Controller Cleaner".
