using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Controller Cleaner's clean: gives other files their own copy of the unused blend trees they play
    /// (ControllerCleanerCopies), removes a scan's unused sub-assets from the controller file, then the transition slots
    /// left empty, and saves it. Everything is recorded for Undo, so the caller's undo group is undone with one Ctrl+Z; the
    /// window then saves the restored controller (Refresh).
    /// </summary>
    internal static class ControllerCleanerClean
    {
        /// <summary>
        /// Cleans each result as one Undo step and logs what was removed; one that fails is logged by its path and the
        /// others go on. after is added to the log line (" after the GUID repair").
        /// </summary>
        internal static void All(IEnumerable<ControllerCleanerScan.Result> results, string after = "")
        {
            var lines = new List<string>();
            var failed = new List<string>();
            var skipped = new List<string>();
            int count = 0;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Controller Cleaner");
            foreach (ControllerCleanerScan.Result result in results)
            {
                string path = AssetDatabase.GetAssetPath(result.Controller);
                string readOnly = ReadOnlyAsset.Reason(result.Controller);
                if (readOnly != null)
                {
                    skipped.Add(path + " (" + readOnly + ")");
                    continue;
                }
                try
                {
                    List<string> removed = Clean(result);
                    count += removed.Count;
                    lines.Add(path + ": " + ControllerCleanerScan.Short(removed, 50, ", "));
                }
                catch (System.Exception exception)
                {
                    failed.Add(path);
                    RiryLog.Exception(RiryLog.ControllerCleaner, "Could not clean " + path, exception, result.Controller);
                }
            }
            Undo.CollapseUndoOperations(group);
            if (lines.Count > 0)
                RiryLog.Info(RiryLog.ControllerCleaner, "Removed " + count + " unused sub-asset(s) from " + lines.Count + " controller(s)" + after + ":\n" +
                    string.Join("\n", lines));
            if (skipped.Count > 0)
                RiryLog.Warn(RiryLog.ControllerCleaner, "Skipped " + skipped.Count + " controller(s) that can't be changed:\n" + string.Join("\n", skipped));
            if (failed.Count > 0)
                RiryLog.Warn(RiryLog.ControllerCleaner, failed.Count + " controller(s) could not be cleaned:\n" + string.Join("\n", failed));
        }

        /// <summary>Returns ControllerCleanerScan.Names of what it removed.</summary>
        internal static List<string> Clean(ControllerCleanerScan.Result result)
        {
            // An earlier clean may have put copies into this controller's unused blend trees since the scan: they go with them.
            var trees = result.Unused.OfType<BlendTree>().ToList();
            for (int i = 0; i < trees.Count; i++)
                trees.AddRange(trees[i] == null ? new BlendTree[0] : trees[i].children.Select(c => c.motion).OfType<BlendTree>().Except(trees).ToArray());
            if (trees.Count > 0)
                result.Unused.AddRange(ControllerCleanerScan.Scan(result.Controller).Unused.Where(item => item is BlendTree && trees.Contains(item)).Except(result.Unused).ToList());
            ControllerCleanerCopies.Make(result);
            // The controller and the objects whose transition lists change below, recorded before anything is destroyed.
            List<Object> losing = Losing(result);
            Undo.RegisterCompleteObjectUndo(losing.Append(result.Controller).ToArray(), "Controller Cleaner");
            List<string> removed = ControllerCleanerScan.Names(result);
            foreach (Object item in result.Unused)
            {
                if (item != null) Undo.DestroyObjectImmediate(item);
            }
            DropEmptyTransitions(losing);
            EditorUtility.SetDirty(result.Controller);
            AssetDatabase.SaveAssetIfDirty(result.Controller);
            result.Changed.Add(AssetDatabase.GetAssetPath(result.Controller));
            result.Unused.Clear();
            return removed;
        }

        /// <summary>After an Undo or Redo: saves the files a clean changed, when they changed again, and scans the controller again.</summary>
        internal static void Refresh(ControllerCleanerScan.Result result)
        {
            foreach (string file in result.Changed)
            {
                Object main = AssetDatabase.LoadMainAssetAtPath(file);
                if (main == null || !AssetDatabase.LoadAllAssetsAtPath(file).Any(item => item != null && EditorUtility.IsDirty(item))) continue;
                EditorUtility.SetDirty(main);
                AssetDatabase.SaveAssetIfDirty(main);
            }
            Rescan(result);
        }

        /// <summary>Finds the controller's unused sub-assets again.</summary>
        internal static void Rescan(ControllerCleanerScan.Result result)
        {
            result.Unused.Clear();
            if (result.Controller != null) result.Unused.AddRange(ControllerCleanerScan.Scan(result.Controller).Unused);
        }

        // The state machines and states the layers still reach whose transition lists hold an empty slot, or a transition
        // that is about to be removed.
        private static List<Object> Losing(ControllerCleanerScan.Result result)
        {
            var unused = new HashSet<Object>(result.Unused);
            bool Lost(AnimatorTransitionBase transition) => transition == null || unused.Contains(transition);
            var losing = new HashSet<Object>();
            foreach (AnimatorControllerLayer layer in result.Controller.layers)
            {
                if (layer.stateMachine == null) continue;
                foreach (AnimatorStateMachine machine in AnimatorGraph.Machines(layer.stateMachine))
                {
                    if (machine.entryTransitions.Any(Lost) || machine.anyStateTransitions.Any(Lost) ||
                        machine.stateMachines.Any(c => c.stateMachine != null && machine.GetStateMachineTransitions(c.stateMachine).Any(Lost)))
                        losing.Add(machine);
                    foreach (ChildAnimatorState child in machine.states)
                    {
                        if (child.state != null && child.state.transitions.Any(Lost)) losing.Add(child.state);
                    }
                }
            }
            return losing.ToList();
        }

        // Rewrites the lists that hold an empty slot, and no others: writing a list adds an entry to the file even when it is empty.
        private static void DropEmptyTransitions(IEnumerable<Object> losing)
        {
            foreach (Object item in losing)
            {
                if (item is AnimatorState state)
                {
                    if (state.transitions.Any(t => t == null)) state.transitions = state.transitions.Where(t => t != null).ToArray();
                }
                else if (item is AnimatorStateMachine machine)
                {
                    if (machine.entryTransitions.Any(t => t == null)) machine.entryTransitions = machine.entryTransitions.Where(t => t != null).ToArray();
                    if (machine.anyStateTransitions.Any(t => t == null)) machine.anyStateTransitions = machine.anyStateTransitions.Where(t => t != null).ToArray();
                    foreach (ChildAnimatorStateMachine child in machine.stateMachines)
                    {
                        if (child.stateMachine == null) continue;
                        AnimatorTransition[] transitions = machine.GetStateMachineTransitions(child.stateMachine);
                        if (transitions.Any(t => t == null)) machine.SetStateMachineTransitions(child.stateMachine, transitions.Where(t => t != null).ToArray());
                    }
                }
                EditorUtility.SetDirty(item);
            }
        }
    }
}

// ============================================================================
// GLOSSARY: Controller Cleaner clean (window: Editor/UI/AnimatorTools/ControllerCleanerWindow.cs)
// ============================================================================
//
// ControllerCleanerClean (this file)
//   All(results, after)      Clean on each in one Undo group, with the log line; one that is read-only
//                            (ReadOnlyAsset) or fails is logged and the rest go on.
//                            Used by the window and GUID Tools' offer.
//   Clean(result)            Adds copies made in the unused trees since the scan, copies blend trees other files play into
//                            them (ControllerCleanerCopies), records the objects whose transition lists change (Losing) for Undo, removes the unused ones, drops the empty transition slots and
//                            saves the controller. Returns the Names of what it removed.
//   Refresh(result) / Rescan(result)  After Undo or Redo: saves the Changed files that changed again, and scans again / only
//                            scans again.
//   Losing(result)           The reached state machines and states whose transition lists have an empty slot or lose one.
//   DropEmptyTransitions(losing)  Rewrites their lists that hold an empty slot, without it.
