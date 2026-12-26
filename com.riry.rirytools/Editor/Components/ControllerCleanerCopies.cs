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
    /// controller, or be part of a blend tree stored in another file. That file gets its own copy and plays it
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
            List<string> users = Users(new[] { result });
            // Checked before anything is changed: without its copy, such a file would lose the blend tree.
            foreach (string file in users)
            {
                string readOnly = ReadOnlyAsset.Reason(AssetDatabase.LoadMainAssetAtPath(file));
                if (readOnly != null) throw new InvalidOperationException(file + " plays its blend trees, but is " + readOnly + ".");
            }
            foreach (string file in users)
            {
                var copies = new Dictionary<BlendTree, BlendTree>();
                Visit(file, new HashSet<Object>(result.Unused), (owner, tree) =>
                {
                    BlendTree copy = Copy(tree, file, source, copies);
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
                Object main = AssetDatabase.LoadMainAssetAtPath(file);
                EditorUtility.SetDirty(main);
                AssetDatabase.SaveAssetIfDirty(main);
                result.Changed.Add(file);
                lines.Add(file + ": " + string.Join(", ", copies.Keys.Select(t => t.name)));
            }
            if (lines.Count > 0)
                RiryLog.Info(RiryLog.ControllerCleaner, "Copied blend trees of " + source + " into the files that use them:\n" + string.Join("\n", lines));
        }

        /// <summary>The question's lines naming the files that would get copies, or "" when there are none.</summary>
        internal static string Note(ICollection<ControllerCleanerScan.Result> results)
        {
            List<string> users = Users(results);
            return users.Count == 0 ? "" : "\n\nBlend trees that other files use are first copied into them:\n" +
                string.Join("\n", users.Take(10)) + (users.Count > 10 ? "\nand " + (users.Count - 10) + " more" : "");
        }

        // The other files in Assets whose controllers or blend trees play one of the results' unused blend trees. Each is read
        // once, however many results there are.
        private static List<string> Users(ICollection<ControllerCleanerScan.Result> results)
        {
            var users = new List<string>();
            var unused = new HashSet<Object>(results.SelectMany(r => r.Unused).Where(item => item is BlendTree));
            if (unused.Count == 0) return users;
            var sources = new HashSet<string>(unused.Select(AssetDatabase.GetAssetPath));
            // Saved references from the asset database; loaded files too, whose references may not be saved yet.
            // The search leaves out files whose blend trees are all hidden, so what the found files play is added.
            string[] found = new[] { "t:AnimatorController", "t:BlendTree" }.SelectMany(filter => AssetDatabase.FindAssets(filter, new[] { "Assets" }))
                .Distinct().Select(AssetDatabase.GUIDToAssetPath).ToArray();
            var paths = new HashSet<string>(found.Union(AssetDatabase.GetDependencies(found, true)).Where(path =>
                path.StartsWith("Assets/", StringComparison.Ordinal) && AssetDatabase.GetDependencies(path, false).Any(sources.Contains)));
            paths.UnionWith(Resources.FindObjectsOfTypeAll<AnimatorController>().Cast<Object>().Concat(Resources.FindObjectsOfTypeAll<BlendTree>())
                .Select(AssetDatabase.GetAssetPath).Where(path => path.StartsWith("Assets/", StringComparison.Ordinal)));
            foreach (string path in paths)
            {
                bool uses = false;
                Visit(path, unused, (owner, tree) =>
                {
                    uses = true;
                    return tree;
                });
                if (uses) users.Add(path);
            }
            return users;
        }

        private delegate BlendTree Replace(Object owner, BlendTree tree);

        // Each place the file plays an unused blend tree of another file, which is set to what replace returns: any blend
        // tree in the file, reached or not, a state in a controller's layers, or a synced layer's own motion (owner is then
        // the controller).
        private static void Visit(string file, HashSet<Object> unused, Replace replace)
        {
            foreach (Object item in AssetDatabase.LoadAllAssetsAtPath(file))
            {
                if (item is BlendTree tree)
                {
                    foreach (BlendTree child in tree.children.Select(c => c.motion).OfType<BlendTree>().Distinct())
                    {
                        if (Played(child, file, unused)) replace(tree, child);
                    }
                }
                else if (item is AnimatorController controller) Layers(controller, file, unused, replace);
            }
        }

        private static void Layers(AnimatorController controller, string file, HashSet<Object> unused, Replace replace)
        {
            AnimatorControllerLayer[] layers = controller.layers;
            bool changed = false;
            foreach (AnimatorControllerLayer layer in layers)
            {
                if (layer.stateMachine != null)
                {
                    foreach (AnimatorState state in AnimatorGraph.States(layer.stateMachine))
                    {
                        if (Played(state.motion, file, unused)) replace(state, (BlendTree)state.motion);
                    }
                }
                AnimatorStateMachine synced = AnimatorGraph.SyncedMachine(layers, layer);
                if (synced == null) continue;
                foreach (AnimatorState state in AnimatorGraph.States(synced))
                {
                    Motion motion = layer.GetOverrideMotion(state);
                    if (!Played(motion, file, unused)) continue;
                    BlendTree with = replace(controller, (BlendTree)motion);
                    if (with == motion) continue;
                    layer.SetOverrideMotion(state, with);
                    changed = true;
                }
            }
            if (!changed) return;
            Undo.RecordObject(controller, UndoName);
            controller.layers = layers;
        }

        private static bool Played(Motion motion, string file, HashSet<Object> unused)
        {
            return motion is BlendTree && unused.Contains(motion) && AssetDatabase.GetAssetPath(motion) != file;
        }

        // The tree and the blend trees in it that are in the same file, copied into file, each once.
        private static BlendTree Copy(BlendTree tree, string file, string source, Dictionary<BlendTree, BlendTree> copies)
        {
            BlendTree copy;
            if (copies.TryGetValue(tree, out copy)) return copy;
            copy = new BlendTree();
            EditorUtility.CopySerialized(tree, copy);
            // Hidden in the Project window like the original.
            copy.hideFlags = tree.hideFlags;
            copies.Add(tree, copy);
            AssetDatabase.AddObjectToAsset(copy, file);
            Undo.RegisterCreatedObjectUndo(copy, UndoName);
            SetChildren(copy, motion =>
            {
                var child = motion as BlendTree;
                return child != null && AssetDatabase.GetAssetPath(child) == source ? Copy(child, file, source, copies) : motion;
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
//                            and logs it; throws when such a file is read-only. ControllerCleanerClean calls it before it removes anything.
//   Note(results)            The Clean question's lines naming the files that would get copies, or "".
//   Users(results)           The other files in Assets whose controllers or blend trees play one of them.
//   Visit(file, unused, replace)  Each place a file plays one: its blend trees, reached or not, and its controllers' layers.
//   Layers(...)              Visit for one controller: its states and its synced layers' own motions.
//   Played(motion, file, unused)  Whether the motion is an unused blend tree of another file.
//   Copy(tree, file, source, copies)  The tree and the trees in it from the same file, each once.
//   SetChildren(tree, pick)  Writes the child motions only, so thresholds stay.
//   UndoName                 "Controller Cleaner".
