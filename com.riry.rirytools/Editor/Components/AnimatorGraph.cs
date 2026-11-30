using System;
using System.Collections.Generic;
using UnityEditor.Animations;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Walks an animator state machine: its sub-state machines and states in a fixed order, each machine once. Shared by
    /// Controller Cleaner, Find and Replace, Menu Tools, Avatar Migration and Find Unused Assets; each keeps its own visitor.
    /// </summary>
    internal static class AnimatorGraph
    {
        /// <summary>
        /// Visits root and every sub-state machine below it depth first (a machine, then each child in order), each once.
        /// path is the machines from root down to the visited one, root first; the visitor gets a fresh list each time.
        /// </summary>
        internal static void Walk(AnimatorStateMachine root, Action<AnimatorStateMachine, List<AnimatorStateMachine>> visit)
        {
            Walk(root, new List<AnimatorStateMachine> { root }, visit, new HashSet<AnimatorStateMachine>());
        }

        private static void Walk(AnimatorStateMachine machine, List<AnimatorStateMachine> path,
            Action<AnimatorStateMachine, List<AnimatorStateMachine>> visit, HashSet<AnimatorStateMachine> seen)
        {
            if (machine == null || !seen.Add(machine)) return;
            visit(machine, path);
            foreach (ChildAnimatorStateMachine child in machine.stateMachines)
            {
                if (child.stateMachine != null) Walk(child.stateMachine, new List<AnimatorStateMachine>(path) { child.stateMachine }, visit, seen);
            }
        }

        /// <summary>root and every sub-state machine below it, in Walk's order.</summary>
        internal static List<AnimatorStateMachine> Machines(AnimatorStateMachine root)
        {
            var machines = new List<AnimatorStateMachine>();
            Walk(root, (machine, path) => machines.Add(machine));
            return machines;
        }

        /// <summary>Every state in root and its sub-state machines: each machine's own states, in Walk's order.</summary>
        internal static IEnumerable<AnimatorState> States(AnimatorStateMachine root)
        {
            foreach (AnimatorStateMachine machine in Machines(root))
            {
                foreach (ChildAnimatorState child in machine.states)
                {
                    if (child.state != null) yield return child.state;
                }
            }
        }

        /// <summary>The state machine under root that holds state directly, or null.</summary>
        internal static AnimatorStateMachine OwnerOf(AnimatorStateMachine root, AnimatorState state)
        {
            foreach (AnimatorStateMachine machine in Machines(root))
            {
                foreach (ChildAnimatorState child in machine.states)
                {
                    if (child.state == state) return machine;
                }
            }
            return null;
        }

        /// <summary>The state machine a synced layer reuses (its source layer's), or null for a layer that is not synced.</summary>
        internal static AnimatorStateMachine SyncedMachine(AnimatorControllerLayer[] layers, AnimatorControllerLayer layer)
        {
            int index = layer.syncedLayerIndex;
            return index >= 0 && index < layers.Length ? layers[index].stateMachine : null;
        }
    }
}

// ============================================================================
// GLOSSARY: AnimatorGraph
//   Walk(root, visit)        Depth first over root and its sub-state machines, each once (cycle guard), with the path from root.
//   Machines(root)           Walk's machines as a list.
//   States(root)             Each machine's non-null states, in Walk's order.
//   OwnerOf(root, state)     The machine whose states include state.
//   SyncedMachine(layers, layer)  A synced layer's source state machine, or null.
// ============================================================================
