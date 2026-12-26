using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Controller Cleaner's scan: the sub-assets of a controller (state machines, states, transitions, behaviours, blend
    /// trees) that nothing in its layers reaches any more. They build up as the controller is edited and only bloat it.
    /// A synced layer's own motions and behaviours count as used.
    /// </summary>
    internal static class ControllerCleanerScan
    {
        internal sealed class Result
        {
            internal AnimatorController Controller;
            internal readonly List<Object> Unused = new List<Object>();
        }

        internal static Result Scan(AnimatorController controller)
        {
            var result = new Result { Controller = controller };
            var used = new HashSet<Object>();
            AnimatorControllerLayer[] layers = controller.layers;
            foreach (AnimatorControllerLayer layer in layers)
            {
                if (layer.stateMachine != null) Layer(layer.stateMachine, used);
                // A synced layer reuses another layer's states with its own motions and behaviours.
                AnimatorStateMachine synced = AnimatorGraph.SyncedMachine(layers, layer);
                if (synced == null) continue;
                foreach (AnimatorState state in AnimatorGraph.States(synced))
                {
                    Tree(layer.GetOverrideMotion(state) as BlendTree, used);
                    foreach (StateMachineBehaviour behaviour in layer.GetOverrideBehaviours(state)) used.Add(behaviour);
                }
            }
            foreach (Object item in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(controller)))
            {
                if (item != null && Scanned(item) && !used.Contains(item)) result.Unused.Add(item);
            }
            return result;
        }

        /// <summary>The unused sub-assets as "name (Type)", a transition as "from -> to (Type)".</summary>
        internal static List<string> Names(Result result)
        {
            var from = new Dictionary<Object, string>();
            if (result.Unused.Any(item => item is AnimatorTransitionBase))
            {
                foreach (Object item in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(result.Controller)))
                {
                    if (item is AnimatorState state) Name(state.transitions, state.name);
                    if (!(item is AnimatorStateMachine machine)) continue;
                    Name(machine.anyStateTransitions, "Any State");
                    Name(machine.entryTransitions, "Entry");
                    foreach (ChildAnimatorStateMachine child in machine.stateMachines)
                    {
                        if (child.stateMachine != null) Name(machine.GetStateMachineTransitions(child.stateMachine), child.stateMachine.name);
                    }
                }
            }
            return result.Unused.Where(item => item != null).Select(item => Label(item) + " (" + item.GetType().Name + ")").ToList();

            void Name(IEnumerable<AnimatorTransitionBase> transitions, string source)
            {
                foreach (AnimatorTransitionBase transition in transitions)
                    if (transition != null) from[transition] = source;
            }

            string Label(Object item)
            {
                if (!(item is AnimatorTransitionBase transition)) return item.name;
                string to = transition.destinationState != null ? transition.destinationState.name
                    : transition.destinationStateMachine != null ? transition.destinationStateMachine.name : transition.isExit ? "Exit" : "nothing";
                return (from.TryGetValue(transition, out string source) ? source : "nothing") + " -> " + to;
            }
        }

        /// <summary>The first names, joined with separator, then "and n more".</summary>
        internal static string Short(List<string> names, int limit, string separator)
        {
            return string.Join(separator, names.Take(limit)) + (names.Count > limit ? separator + "and " + (names.Count - limit) + " more" : "");
        }

        private static bool Scanned(Object item)
        {
            return item is AnimatorStateMachine || item is AnimatorState || item is AnimatorTransitionBase || item is StateMachineBehaviour || item is BlendTree;
        }

        private static void Layer(AnimatorStateMachine root, HashSet<Object> used)
        {
            foreach (AnimatorStateMachine machine in AnimatorGraph.Machines(root))
            {
                used.Add(machine);
                foreach (StateMachineBehaviour behaviour in machine.behaviours) used.Add(behaviour);
                foreach (ChildAnimatorState child in machine.states)
                {
                    AnimatorState state = child.state;
                    if (state == null) continue;
                    used.Add(state);
                    Tree(state.motion as BlendTree, used);
                    Transitions(state.transitions, used);
                    foreach (StateMachineBehaviour behaviour in state.behaviours) used.Add(behaviour);
                }
                Transitions(machine.entryTransitions, used);
                // Unity only uses Any State transitions on a layer's own state machine.
                if (machine == root) Transitions(machine.anyStateTransitions, used);
                foreach (ChildAnimatorStateMachine child in machine.stateMachines)
                {
                    if (child.stateMachine != null) Transitions(machine.GetStateMachineTransitions(child.stateMachine), used);
                }
            }
        }

        // A transition counts while it still leads somewhere.
        private static void Transitions(IEnumerable<AnimatorTransitionBase> transitions, HashSet<Object> used)
        {
            foreach (AnimatorTransitionBase transition in transitions)
            {
                if (transition != null && (transition.destinationState != null || transition.destinationStateMachine != null || transition.isExit))
                    used.Add(transition);
            }
        }

        private static void Tree(BlendTree tree, HashSet<Object> used)
        {
            if (tree == null || !used.Add(tree)) return;
            foreach (ChildMotion child in tree.children) Tree(child.motion as BlendTree, used);
        }
    }
}

// ============================================================================
// GLOSSARY: Controller Cleaner scan (window: Editor/UI/AnimatorTools/ControllerCleanerWindow.cs)
// ============================================================================
//
// ControllerCleanerScan (this file)
//   Result                   Controller and its Unused sub-assets.
//   Scan(controller)         Marks what the controller's layers reach (synced layers' own motions and behaviours too); the
//                            other parts of the file that Scanned accepts are unused.
//   Names(result)            "name (Type)" per unused sub-asset; a transition as "from -> to (Type)".
//   Short(names, limit, separator)  The first names, then "and n more".
//   Scanned(item)            State machines, states, transitions, behaviours and blend trees.
//   Layer(root, used)        Marks everything under a layer's state machine.
//   Transitions(transitions, used)  Marks those that still have a destination or lead to Exit.
//   Tree(tree, used)         Marks a blend tree and the blend trees in it.
