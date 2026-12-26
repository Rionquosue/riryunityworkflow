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
    /// restored controller is written to its file on the next save.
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
            int count = 0;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Controller Cleaner");
            foreach (ControllerCleanerScan.Result result in results)
            {
                string path = AssetDatabase.GetAssetPath(result.Controller);
                try
                {
                    List<string> removed = Clean(result);
                    count += removed.Count;
                    lines.Add(path + ": " + string.Join(", ", removed));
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
            if (failed.Count > 0)
                RiryLog.Warn(RiryLog.ControllerCleaner, failed.Count + " controller(s) could not be cleaned:\n" + string.Join("\n", failed));
        }

        /// <summary>Returns "name (Type)" for each sub-asset removed.</summary>
        internal static List<string> Clean(ControllerCleanerScan.Result result)
        {
            var removed = new List<string>();
            // An earlier clean may have put copies into this controller's unused blend trees since the scan: they go with them.
            var trees = result.Unused.OfType<BlendTree>().ToList();
            for (int i = 0; i < trees.Count; i++)
                trees.AddRange(trees[i] == null ? new BlendTree[0] : trees[i].children.Select(c => c.motion).OfType<BlendTree>().Except(trees).ToArray());
            if (trees.Count > 0)
                result.Unused.AddRange(ControllerCleanerScan.Scan(result.Controller).Unused.Where(item => item is BlendTree && trees.Contains(item)).Except(result.Unused).ToList());
            ControllerCleanerCopies.Make(result);
            // The used objects whose transition lists change below, recorded before anything is destroyed.
            Undo.RegisterCompleteObjectUndo(UsedObjects(result).ToArray(), "Controller Cleaner");
            foreach (Object item in result.Unused)
            {
                if (item == null) continue;
                removed.Add(item.name + " (" + item.GetType().Name + ")");
                Undo.DestroyObjectImmediate(item);
            }
            foreach (AnimatorControllerLayer layer in result.Controller.layers)
            {
                if (layer.stateMachine != null) DropEmptyTransitions(layer.stateMachine);
            }
            EditorUtility.SetDirty(result.Controller);
            AssetDatabase.SaveAssetIfDirty(result.Controller);
            result.Unused.Clear();
            return removed;
        }

        // The controller and every state machine and state its layers still reach.
        private static List<Object> UsedObjects(ControllerCleanerScan.Result result)
        {
            var used = new List<Object> { result.Controller };
            foreach (AnimatorControllerLayer layer in result.Controller.layers) AddMachine(layer.stateMachine, used, result.Unused);
            return used;
        }

        private static void AddMachine(AnimatorStateMachine machine, List<Object> used, ICollection<Object> unused)
        {
            if (machine == null || unused.Contains(machine) || used.Contains(machine)) return;
            used.Add(machine);
            foreach (ChildAnimatorState child in machine.states)
            {
                if (child.state != null && !unused.Contains(child.state)) used.Add(child.state);
            }
            foreach (ChildAnimatorStateMachine child in machine.stateMachines) AddMachine(child.stateMachine, used, unused);
        }

        private static void DropEmptyTransitions(AnimatorStateMachine root)
        {
            foreach (AnimatorStateMachine machine in AnimatorGraph.Machines(root))
            {
                machine.entryTransitions = machine.entryTransitions.Where(t => t != null).ToArray();
                machine.anyStateTransitions = machine.anyStateTransitions.Where(t => t != null).ToArray();
                foreach (ChildAnimatorState child in machine.states)
                {
                    if (child.state == null) continue;
                    child.state.transitions = child.state.transitions.Where(t => t != null).ToArray();
                    EditorUtility.SetDirty(child.state);
                }
                foreach (ChildAnimatorStateMachine child in machine.stateMachines)
                {
                    if (child.stateMachine == null) continue;
                    machine.SetStateMachineTransitions(child.stateMachine, machine.GetStateMachineTransitions(child.stateMachine).Where(t => t != null).ToArray());
                }
                EditorUtility.SetDirty(machine);
            }
        }
    }
}

// ============================================================================
// GLOSSARY: Controller Cleaner clean (window: Editor/UI/AnimatorTools/ControllerCleanerWindow.cs)
// ============================================================================
//
// ControllerCleanerClean (this file)
//   All(results, after)      Clean on each in one Undo group, with the log line; a failed one is logged and the rest go on.
//                            Used by the window and GUID Tools' offer.
//   Clean(result)            Adds copies made in the unused trees since the scan, copies blend trees other files play into
//                            them (ControllerCleanerCopies), records the used objects for Undo, removes the unused ones, drops the empty transition slots and
//                            saves the controller. Returns "name (Type)" per sub-asset removed.
//   UsedObjects(result) / AddMachine(...)  The controller and every state machine and state its layers still reach.
//   DropEmptyTransitions(root)  Rewrites the transition lists under a state machine without their empty slots.
