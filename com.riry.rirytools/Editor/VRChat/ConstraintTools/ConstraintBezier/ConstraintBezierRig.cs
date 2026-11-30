using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.Constraint.Components;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Constraint Tools' Bezier rig: rigs a bone chain to one cubic Bezier curve with VRC constraints, and removes it.
    /// Generate fits the curve to the chain at rest and creates, as a sibling of the chain start, BezierRig_&lt;start&gt;:
    /// Anchor Start (P0) and Anchor End (P3), Handle Start (P1) and Handle End (P2), one Sample per node held on the curve
    /// by a VRC Position Constraint (sources P0..P3 at the Bernstein weights of its t), and with Twist on, one Twist helper
    /// per node blending the anchors' rotations. Each node aims at the next sample (the last at Handle End), taking its up
    /// from its Twist helper or the rig; Stretch also holds every node on its sample, Keep length only the first. The nodes
    /// are the chain's bones, or with Mechanism chain a Bezier_ copy of them that the bones follow by VRC Parent
    /// Constraints. Aim and up axes are taken from the rest pose, so no rotation changes at rest. The tab is
    /// ConstraintBezierWindow.
    /// </summary>
    internal static class ConstraintBezierRig
    {
        internal enum Mode { Stretch, KeepLength }
        internal enum Target { DeformBones, MechanismChain }
        internal enum Spacing { Existing, Even }

        internal const string UndoName = "Bezier rig";
        internal const string RigPrefix = "BezierRig_";
        internal const string MechanismPrefix = "Bezier_";
        // Shorter than this, a direction cannot be aimed along.
        private const float MinAimDistance = 1e-5f;

        /// <summary>The tab's choices for Generate.</summary>
        internal sealed class Options
        {
            internal bool HandlesFollowAnchors = true;
            internal Mode Mode = Mode.Stretch;
            internal Target Target = Target.DeformBones;
            internal Spacing Spacing = Spacing.Existing;
            internal bool Twist = true;
        }

        /// <summary>Why the chain cannot be rigged, or null.</summary>
        internal static string ChainError(List<Transform> bones)
        {
            if (bones.Count < 2) return "The chain needs at least two bones.";
            Transform start = bones[0];
            if (EditorUtility.IsPersistent(start) || !start.gameObject.scene.IsValid())
                return "Use bones from a scene or Prefab Mode, not a prefab asset.";
            if (start.parent == null) return "The chain start needs a parent to hold the rig.";
            float length = 0f;
            for (int i = 1; i < bones.Count; i++) length += Vector3.Distance(bones[i - 1].position, bones[i].position);
            if (length < MinAimDistance) return "The chain has no length.";
            return null;
        }

        internal static List<Vector3> RestPositions(List<Transform> bones)
        {
            var positions = new List<Vector3>(bones.Count);
            foreach (Transform bone in bones) positions.Add(bone.position);
            return positions;
        }

        /// <summary>An exact child-name lookup ('/' in a name is not a path here).</summary>
        private static Transform FindSibling(Transform start, string name)
        {
            Transform parent = start.parent;
            if (parent == null) return null;
            for (int i = 0; i < parent.childCount; i++)
            {
                if (parent.GetChild(i).name == name) return parent.GetChild(i);
            }
            return null;
        }

        internal static Transform FindRig(Transform start)
        {
            return start != null ? FindSibling(start, RigPrefix + start.name) : null;
        }

        internal static Transform FindMechanism(Transform start)
        {
            return start != null ? FindSibling(start, MechanismPrefix + start.name) : null;
        }

        /// <summary>Constraints Generate adds for these options, by kind.</summary>
        internal static int PlannedConstraints(Options options, int nodes)
        {
            int count = nodes;                                    // samples
            if (options.Twist) count += nodes;                            // twist helpers
            count += options.Mode == Mode.Stretch ? nodes : 1;            // node positions
            count += nodes;                                       // node aims
            if (options.Target == Target.MechanismChain) count += nodes;  // bones follow the mechanism
            return count;
        }

        /// <summary>Fits the curve and builds the rig as one Undo step; returns the status line (an error, or what was made).</summary>
        internal static string Generate(List<Transform> bones, Options options)
        {
            string error = ChainError(bones);
            if (error == null && FindRig(bones[0]) != null) error = "This chain already has " + RigPrefix + bones[0].name + ". Remove the rig first.";
            if (error == null && options.Target == Target.MechanismChain && FindMechanism(bones[0]) != null)
                error = MechanismPrefix + bones[0].name + " already exists. Remove the rig first.";
            if (error != null) return error;

            ConstraintBezierCurve.Fit fit = ConstraintBezierCurve.FitTo(RestPositions(bones), options.Spacing == Spacing.Even);
            int count = bones.Count;
            var others = new List<string>();
            foreach (Transform bone in bones)
            {
                if (bone.GetComponent<VRCConstraintBase>() != null || bone.GetComponent<UnityEngine.Animations.IConstraint>() != null)
                    others.Add(bone.name);
            }

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(UndoName);
            try
            {
                Transform start = bones[0];
                int layer = start.gameObject.layer;
                Transform rig = CreateEmpty(RigPrefix + start.name, start.parent, layer);
                rig.localPosition = start.localPosition;

                Transform anchorStart = CreateEmpty("Anchor Start", rig, layer);
                anchorStart.position = fit.Controls[0];
                Transform anchorEnd = CreateEmpty("Anchor End", rig, layer);
                anchorEnd.position = fit.Controls[3];
                Transform handleStart = CreateEmpty("Handle Start", options.HandlesFollowAnchors ? anchorStart : rig, layer);
                handleStart.position = fit.Controls[1];
                Transform handleEnd = CreateEmpty("Handle End", options.HandlesFollowAnchors ? anchorEnd : rig, layer);
                handleEnd.position = fit.Controls[2];
                Transform[] controls = { anchorStart, handleStart, handleEnd, anchorEnd };

                // Samples: each held on the curve at its node's t.
                Transform samplesFolder = CreateEmpty("Samples", rig, layer);
                var samples = new Transform[count];
                var weights = new float[4];
                for (int i = 0; i < count; i++)
                {
                    samples[i] = CreateEmpty("Sample " + (i + 1).ToString("00"), samplesFolder, layer);
                    samples[i].position = fit.Points[i];
                    ConstraintBezierCurve.Weights(fit.T[i], weights);
                    var position = Undo.AddComponent<VRCPositionConstraint>(samples[i].gameObject);
                    Finish(position, controls, weights);
                }

                // Twist helpers: the anchors' rotations blended at t; at rest both match the rig.
                Transform[] upFrom = new Transform[count];
                if (options.Twist)
                {
                    Transform twistFolder = CreateEmpty("Twist", rig, layer);
                    for (int i = 0; i < count; i++)
                    {
                        Transform helper = CreateEmpty("Twist " + (i + 1).ToString("00"), twistFolder, layer);
                        helper.position = fit.Points[i];
                        var rotation = Undo.AddComponent<VRCRotationConstraint>(helper.gameObject);
                        Finish(rotation, new[] { anchorStart, anchorEnd }, new[] { 1f - fit.T[i], fit.T[i] });
                        upFrom[i] = helper;
                    }
                }
                else
                {
                    for (int i = 0; i < count; i++) upFrom[i] = rig;
                }

                // The nodes: the bones, or a mechanism chain the bones then follow.
                List<Transform> nodes = bones;
                if (options.Target == Target.MechanismChain)
                {
                    Transform first = ConstraintToolChains.CreateChain(bones, MechanismPrefix, false, UndoName);
                    nodes = new List<Transform> { first };
                    while (nodes.Count < count) nodes.Add(nodes[nodes.Count - 1].GetChild(0));
                    for (int i = 0; i < count; i++)
                    {
                        var parent = Undo.AddComponent<VRCParentConstraint>(bones[i].gameObject);
                        Finish(parent, new[] { nodes[i] }, new[] { 1f });
                    }
                }

                int skipped = 0;
                for (int i = 0; i < count; i++)
                {
                    Transform node = nodes[i];
                    // Where the node is at rest once rigged: on its sample with Stretch, where it is now otherwise.
                    Vector3 restPosition = options.Mode == Mode.Stretch ? fit.Points[i] : node.position;
                    if (options.Mode == Mode.Stretch || i == 0)
                    {
                        var position = Undo.AddComponent<VRCPositionConstraint>(node.gameObject);
                        Finish(position, new[] { samples[i] }, new[] { 1f });
                    }
                    // Each node aims at the next sample; the last one at Handle End, which gives the curve's end direction.
                    Transform aimAt = i < count - 1 ? samples[i + 1] : handleEnd;
                    Vector3 aimPoint = i < count - 1 ? fit.Points[i + 1] : fit.Controls[2];
                    if (i == count - 1 && Vector3.Distance(aimPoint, restPosition) < MinAimDistance)
                    {
                        aimAt = samples[count - 2];
                        aimPoint = fit.Points[count - 2];
                    }
                    Vector3 direction = aimPoint - restPosition;
                    if (direction.magnitude < MinAimDistance)
                    {
                        skipped++;
                        continue;
                    }
                    AddAim(node, aimAt, direction.normalized, upFrom[i]);
                }

                string status = "Rigged " + count + " bones to " + rig.name + ": " + Report(bones) + ".";
                if (skipped > 0) status += " " + skipped + " node(s) had no direction to aim along and were left unaimed.";
                if (others.Count > 0)
                    status += " Other constraints on " + string.Join(", ", others) + " also move these bones and may fight the rig.";
                return status;
            }
            finally
            {
                Undo.CollapseUndoOperations(group);
            }
        }

        private static Transform CreateEmpty(string name, Transform parent, int layer)
        {
            return ConstraintToolObjects.CreateEmpty(name, parent, layer, UndoName);
        }

        /// <summary>Sources at these weights with no offsets, then the settings every rig constraint shares.</summary>
        private static void Finish(VRCConstraintBase constraint, Transform[] sources, float[] weights)
        {
            ConstraintToolSources.AddSources(constraint, sources, weights);
            ConstraintToolSources.ApplyDefaults(constraint);
            constraint.FreezeToWorld = false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(constraint);
            EditorUtility.SetDirty(constraint);
        }

        /// <summary>
        /// Aims the node along direction (world, at rest). The aim and up axes are the node's own
        /// rest axes, and the world up is its rest up in upFrom's space, so at rest the aim
        /// gives back the node's current rotation exactly, with no offsets.
        /// </summary>
        private static void AddAim(Transform node, Transform aimAt, Vector3 direction, Transform upFrom)
        {
            Quaternion rest = node.rotation;
            // The node's own axis furthest from the aim, made square to it.
            Vector3 up = Vector3.zero;
            float best = float.MaxValue;
            foreach (Vector3 axis in new[] { rest * Vector3.right, rest * Vector3.up, rest * Vector3.forward })
            {
                float along = Mathf.Abs(Vector3.Dot(axis, direction));
                if (along >= best) continue;
                best = along;
                up = axis;
            }
            up = Vector3.ProjectOnPlane(up, direction).normalized;
            // upFrom is the rig or a Twist helper; both have the rig's rotation at rest.
            Quaternion upRest = upFrom.rotation;

            var aim = Undo.AddComponent<VRCAimConstraint>(node.gameObject);
            aim.AimAxis = Quaternion.Inverse(rest) * direction;
            aim.UpAxis = Quaternion.Inverse(rest) * up;
            aim.WorldUp = VRCConstraintBase.WorldUpType.ObjectRotationUp;
            aim.WorldUpTransform = upFrom;
            aim.WorldUpVector = Quaternion.Inverse(upRest) * up;
            aim.AffectsRotationX = true;
            aim.AffectsRotationY = true;
            aim.AffectsRotationZ = true;
            aim.RotationAtRest = Vector3.zero;
            aim.RotationOffset = Vector3.zero;
            Finish(aim, new[] { aimAt }, new[] { 1f });
        }

        /// <summary>The rig's objects: BezierRig_ and Bezier_ of this chain, those that exist.</summary>
        internal static List<Transform> RigRoots(Transform start)
        {
            var roots = new List<Transform>();
            Transform rig = FindRig(start);
            Transform mechanism = FindMechanism(start);
            if (rig != null) roots.Add(rig);
            if (mechanism != null) roots.Add(mechanism);
            return roots;
        }

        private static bool InRig(Transform transform, List<Transform> roots)
        {
            if (transform == null) return false;
            foreach (Transform root in roots)
            {
                if (transform.IsChildOf(root)) return true;
            }
            return false;
        }

        /// <summary>
        /// A constraint on a chain bone that Generate added: every source, and its world up object,
        /// is inside the rig. Constraints of the user's own are never matched.
        /// </summary>
        private static bool IsRigConstraint(VRCConstraintBase constraint, List<Transform> roots)
        {
            var sources = constraint.Sources;
            if (sources.Count == 0) return false;
            for (int s = 0; s < sources.Count; s++)
            {
                if (!InRig(sources[s].SourceTransform, roots)) return false;
            }
            var aim = constraint as VRCAimConstraint;
            return aim == null || aim.WorldUpTransform == null || InRig(aim.WorldUpTransform, roots);
        }

        /// <summary>Every constraint of this chain's rig: inside BezierRig_ and Bezier_, and Generate's on the bones.</summary>
        private static List<VRCConstraintBase> RigConstraints(List<Transform> bones)
        {
            var found = new List<VRCConstraintBase>();
            List<Transform> roots = RigRoots(bones[0]);
            if (roots.Count == 0) return found;
            foreach (Transform root in roots) found.AddRange(root.GetComponentsInChildren<VRCConstraintBase>(true));
            foreach (Transform bone in bones)
            {
                foreach (VRCConstraintBase constraint in bone.GetComponents<VRCConstraintBase>())
                {
                    if (IsRigConstraint(constraint, roots)) found.Add(constraint);
                }
            }
            return found;
        }

        /// <summary>"N constraints, depth D" for the chain's rig as it is in the scene.</summary>
        internal static string Report(List<Transform> bones)
        {
            List<VRCConstraintBase> constraints = RigConstraints(bones);
            var depths = new Dictionary<VRCConstraintBase, int>();
            int deepest = 0;
            foreach (VRCConstraintBase constraint in constraints) deepest = Mathf.Max(deepest, Depth(constraint, depths, 0));
            return constraints.Count + " constraints, depth " + deepest;
        }

        /// <summary>
        /// The longest run of constraints that wait on each other, ending at this one. A constraint waits
        /// on every constraint that moves one of its sources, its world up object or its own object's
        /// parents, or any of their parents.
        /// </summary>
        private static int Depth(VRCConstraintBase constraint, Dictionary<VRCConstraintBase, int> depths, int guard)
        {
            int known;
            if (depths.TryGetValue(constraint, out known)) return known;
            // A loop or a very deep rig stops counting here instead of overflowing.
            if (guard > 256) return 1;
            depths[constraint] = 1;
            var inputs = new List<Transform>();
            var sources = constraint.Sources;
            for (int s = 0; s < sources.Count; s++) inputs.Add(sources[s].SourceTransform);
            var aim = constraint as VRCAimConstraint;
            if (aim != null) inputs.Add(aim.WorldUpTransform);
            Transform own = constraint.TargetTransform != null ? constraint.TargetTransform : constraint.transform;
            inputs.Add(own.parent);
            int depth = 1;
            foreach (Transform input in inputs)
            {
                for (Transform current = input; current != null; current = current.parent)
                {
                    foreach (VRCConstraintBase other in current.GetComponents<VRCConstraintBase>())
                    {
                        if (other == constraint) continue;
                        depth = Mathf.Max(depth, Depth(other, depths, guard + 1) + 1);
                    }
                }
            }
            depths[constraint] = depth;
            return depth;
        }

        /// <summary>What Remove takes away: BezierRig_ and Bezier_ of the chain and the rig's constraints on the bones.</summary>
        internal sealed class Removal
        {
            internal readonly List<Transform> Roots = new List<Transform>();
            internal readonly List<VRCConstraintBase> OnBones = new List<VRCConstraintBase>();

            /// <summary>Each root with its child count, for the confirmation.</summary>
            internal List<string> Names()
            {
                var names = new List<string>();
                foreach (Transform root in Roots) names.Add(root.name + " (with " + (root.GetComponentsInChildren<Transform>(true).Length - 1) + " child object(s))");
                return names;
            }
        }

        /// <summary>The chain's rig to remove, or null with why it can't be (no rig, or parts saved in the prefab).</summary>
        internal static Removal PlanRemove(List<Transform> bones, out string error)
        {
            error = null;
            var removal = new Removal();
            removal.Roots.AddRange(RigRoots(bones[0]));
            List<Transform> roots = removal.Roots;
            if (roots.Count == 0)
            {
                error = "This chain has no Bezier rig.";
                return null;
            }
            // Objects saved in the prefab itself cannot be removed from an instance.
            var locked = new List<string>();
            foreach (Transform root in roots)
            {
                if (PrefabUtility.IsPartOfPrefabInstance(root) && !PrefabUtility.IsAddedGameObjectOverride(root.gameObject))
                    locked.Add(root.name);
            }
            foreach (Transform bone in bones)
            {
                foreach (VRCConstraintBase constraint in bone.GetComponents<VRCConstraintBase>())
                {
                    if (!IsRigConstraint(constraint, roots)) continue;
                    if (PrefabUtility.IsPartOfPrefabInstance(constraint) && !PrefabUtility.IsAddedComponentOverride(constraint))
                        locked.Add(bone.name + "'s " + constraint.GetType().Name);
                    else removal.OnBones.Add(constraint);
                }
            }
            if (locked.Count > 0)
            {
                // A count and the first few names, so a long chain cannot grow the status box over the tab.
                const int Shown = 5;
                error = locked.Count + " part(s) of the rig are saved in the prefab (" +
                    string.Join(", ", locked.GetRange(0, Math.Min(Shown, locked.Count))) +
                    (locked.Count > Shown ? " and " + (locked.Count - Shown) + " more" : "") + "). Remove the rig in Prefab Mode.";
                return null;
            }
            return removal;
        }

        /// <summary>Removes what PlanRemove found as one Undo step; returns the status line.</summary>
        internal static string Remove(Removal removal)
        {
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Remove " + UndoName);
            try
            {
                foreach (VRCConstraintBase constraint in removal.OnBones) Undo.DestroyObjectImmediate(constraint);
                foreach (Transform root in removal.Roots) Undo.DestroyObjectImmediate(root.gameObject);
            }
            finally
            {
                Undo.CollapseUndoOperations(group);
            }
            return "Removed the Bezier rig: " + removal.Roots.Count + " object(s) and " + removal.OnBones.Count + " constraint(s) on the bones.";
        }
    }
}

// ============================================================================
// GLOSSARY: ConstraintBezierRig
//   Mode / Target / Spacing  Stretch or KeepLength; DeformBones or MechanismChain; Existing or Even.
//   UndoName / RigPrefix / MechanismPrefix / MinAimDistance  "Bezier rig"; "BezierRig_"; "Bezier_"; 1e-5 (shorter can't be aimed along).
//   Options                  The tab's choices (handles follow anchors, mode, target, spacing, twist).
//   ChainError / FindRig / FindMechanism / RestPositions / PlannedConstraints  Checks and lookups for the tab.
//   Generate(bones, options) Fits the curve (ConstraintBezierCurve.FitTo) and builds BezierRig_<start>, one Undo step; the status.
//   RigRoots / RigConstraints / Report / Depth  The rig in the scene and its constraint count and depth.
//   Removal / PlanRemove / Remove  What would be removed (or why not), then removing it as one Undo step.
// ============================================================================
