using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.Constraint.Components;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Constraint Train's changes: generated physics chains, the VRC Parent Constraints on the real chain (switched off, every
    /// source at 0, bones left at rest), and the Motion Time clip that drives them. Each is one Undo step. The tab
    /// (ConstraintTrainWindow) gathers the plan, asks before replacing and shows the status.
    /// </summary>
    internal static class ConstraintTrainApply
    {
        internal const string UndoName = "Constraint Train";

        internal static string GenerationError(List<Transform> realBones)
        {
            Transform start = realBones[0];
            if (EditorUtility.IsPersistent(start) || !start.gameObject.scene.IsValid())
                return "Use real bones from a scene or Prefab Mode, not a prefab asset.";
            if (start.parent == null)
                return "The real chain start needs a parent to hold the generated chains.";
            return null;
        }

        /// <summary>The chain named prefix + the first bone, found or made (one Undo step); status says which.</summary>
        internal static Transform GenerateChain(List<Transform> realBones, string prefix, bool endpoint, out string status)
        {
            Transform existing = ConstraintTrainChains.FindExisting(realBones, prefix);
            if (existing != null)
            {
                status = "Using the existing chain " + existing.name + ".";
                return existing;
            }
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(UndoName);
            Transform created = ConstraintToolChains.CreateChain(realBones, prefix, endpoint, UndoName);
            status = "Created " + created.name + " and its children.";
            return created;
        }

        private static Transform Target(ConstraintTrainPlan plan, int bone, int source)
        {
            int chain;
            int chainBone;
            ConstraintTrainPlanner.DescribeSource(bone, source, out chain, out chainBone);
            return chain < 0 ? plan.Starts[bone] : plan.Chains[chain][chainBone];
        }

        /// <summary>
        /// How many bones' VRC Parent Constraints SetUpConstraints would replace (sources are animated by index, so a
        /// constraint with sources is replaced, not extended), and the bones other constraints also move. -1 with error when
        /// it can't set up.
        /// </summary>
        internal static int ConstraintsToReplace(ConstraintTrainPlan plan, List<string> others, out string error)
        {
            error = null;
            int replace = 0;
            foreach (Transform bone in plan.Moving)
            {
                if (bone.GetComponents<VRCParentConstraint>().Length > 1)
                {
                    error = bone.name + " has more than one VRC Parent Constraint. Keep one, then set up again.";
                    return -1;
                }
                // Other constraints on the same bone fight over its pose.
                if (bone.GetComponents<VRCConstraintBase>().Length > bone.GetComponents<VRCParentConstraint>().Length ||
                    bone.GetComponent<UnityEngine.Animations.IConstraint>() != null)
                    others.Add(bone.name);
                VRCParentConstraint existing = bone.GetComponent<VRCParentConstraint>();
                if (existing == null || existing.Sources.Count == 0) continue;
                if (PrefabUtility.IsPartOfPrefabInstance(existing) &&
                    !PrefabUtility.IsAddedComponentOverride(existing))
                {
                    error = bone.name + " has a VRC Parent Constraint from its prefab. Remove its sources " +
                        "or the component manually, then set up again.";
                    return -1;
                }
                replace++;
            }
            return replace;
        }

        /// <summary>Sets up the constraints (one Undo step); returns the status line.</summary>
        internal static bool MatchesSetup(ConstraintTrainPlan plan)
        {
            int first = plan.Settings.UseStart ? 0 : 1;
            for (int bone = 0; bone < plan.Moving.Count; bone++)
            {
                var constraint = plan.Real[bone].GetComponent<VRCParentConstraint>();
                int count = ConstraintTrainPlanner.SourceCount(bone, plan.Settings.ChainCount) - first;
                if (constraint == null || constraint.Sources.Count != count) return false;
                for (int index = 0; index < count; index++)
                    if (constraint.Sources[index].SourceTransform != Target(plan, bone, index + first)) return false;
            }
            return true;
        }

        internal static string SetUpConstraints(ConstraintTrainPlan plan, List<string> others)
        {
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(UndoName);
            // The bones' pose before setup: their rest, kept on screen (the constraints start switched off at zero).
            List<Transform> moving = plan.Moving;
            var restPositions = moving.Select(b => b.localPosition).ToArray();
            var restRotations = moving.Select(b => b.localRotation).ToArray();
            for (int bone = 0; bone < moving.Count; bone++)
            {
                GameObject owner = plan.Real[bone].gameObject;
                VRCParentConstraint constraint = owner.GetComponent<VRCParentConstraint>();
                if (constraint != null && constraint.Sources.Count > 0)
                {
                    Undo.DestroyObjectImmediate(constraint);
                    constraint = null;
                }
                if (constraint == null) constraint = Undo.AddComponent<VRCParentConstraint>(owner);
                else Undo.RecordObject(constraint, UndoName);

                // Every source at zero influence; the clip sets the weights (and switches the constraint on) when it plays.
                // Without a start position, source 0 of the layout is left out.
                int first = plan.Settings.UseStart ? 0 : 1;
                var weights = new float[ConstraintTrainPlanner.SourceCount(bone, plan.Settings.ChainCount) - first];
                var targets = new Transform[weights.Length];
                for (int s = 0; s < weights.Length; s++) targets[s] = Target(plan, bone, s + first);
                ConstraintToolSources.AddSources(constraint, targets, weights);
                ConstraintToolSources.ApplyDefaults(constraint);
                constraint.IsActive = false;
                constraint.PositionAtRest = restPositions[bone];
                constraint.RotationAtRest = restRotations[bone].eulerAngles;
                PrefabUtility.RecordPrefabInstancePropertyModifications(constraint);
                EditorUtility.SetDirty(constraint);
            }
            // Back to rest: setting up may have moved them.
            for (int bone = 0; bone < moving.Count; bone++)
            {
                Transform transform = moving[bone];
                Undo.RecordObject(transform, UndoName);
                transform.localPosition = restPositions[bone];
                transform.localRotation = restRotations[bone];
                PrefabUtility.RecordPrefabInstancePropertyModifications(transform);
            }
            Undo.CollapseUndoOperations(group);
            string status = "Set up VRC Parent Constraints on " + moving.Count + " bones (switched off, all sources at 0, bones at rest).";
            if (others.Count > 0)
                status += " Other constraints on " + string.Join(", ", others) +
                    " also move these bones and may fight the train.";
            return status;
        }

        /// <summary>The default clip file name: the first bone's name + "_ConstraintTrain", safe for a file.</summary>
        internal static string ClipFileName(ConstraintTrainPlan plan)
        {
            string fileName = plan.Real[0].name + "_ConstraintTrain";
            foreach (char invalid in System.IO.Path.GetInvalidFileNameChars())
                fileName = fileName.Replace(invalid, '_');
            return fileName;
        }

        /// <summary>A new 60 fps clip at path with the train's curves.</summary>
        internal static AnimationClip CreateClip(ConstraintTrainPlan plan, string path)
        {
            var created = new AnimationClip { frameRate = 60 };
            WriteCurves(created, plan);
            AssetDatabase.CreateAsset(created, path);
            EditorUtility.SetDirty(created);
            AssetDatabase.SaveAssetIfDirty(created);
            return created;
        }

        /// <summary>Why the clip can't be rewritten (imported or read-only), or null.</summary>
        internal static string ClipError(AnimationClip clip)
        {
            if (!AssetDatabase.IsNativeAsset(clip) || ReadOnlyAsset.Reason(clip) != null)
                return "The assigned clip is imported or read-only. Clear the field to save a new clip.";
            return null;
        }

        /// <summary>Replaces every curve in clip with the train's (recorded for Undo) and saves it.</summary>
        internal static void ReplaceClip(AnimationClip clip, ConstraintTrainPlan plan)
        {
            Undo.RegisterCompleteObjectUndo(clip, UndoName);
            clip.ClearCurves();
            WriteCurves(clip, plan);
            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssetIfDirty(clip);
        }

        private static void WriteCurves(AnimationClip target, ConstraintTrainPlan plan)
        {
            var bindings = new List<EditorCurveBinding>();
            var curves = new List<AnimationCurve>();
            for (int bone = 0; bone < plan.Settings.BoneCount; bone++)
            {
                string path = AnimationUtility.CalculateTransformPath(plan.Real[bone], plan.Root);
                // The constraints are set up switched off: the clip switches them on.
                bindings.Add(EditorCurveBinding.FloatCurve(path, typeof(VRCParentConstraint), "IsActive"));
                curves.Add(AnimationCurve.Constant(0f, 1f, 1f));
                AnimationCurve[] boneCurves = ConstraintTrainPlanner.BuildCurves(plan.Settings, bone);
                // The last curve is the global weight, only animated without a start position (rest is weight 0).
                int global = boneCurves.Length - 1;
                int first = plan.Settings.UseStart ? 0 : 1;
                for (int s = first; s < global; s++)
                {
                    bindings.Add(EditorCurveBinding.FloatCurve(path, typeof(VRCParentConstraint),
                        ConstraintToolSources.SourceWeightProperty(s - first)));
                    curves.Add(boneCurves[s]);
                }
                if (!plan.Settings.UseStart)
                {
                    bindings.Add(EditorCurveBinding.FloatCurve(path, typeof(VRCParentConstraint), "GlobalWeight"));
                    curves.Add(boneCurves[global]);
                }
            }
            AnimationUtility.SetEditorCurves(target, bindings.ToArray(), curves.ToArray());
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(target);
            settings.loopTime = false;
            AnimationUtility.SetAnimationClipSettings(target, settings);
        }
    }
}

// ============================================================================
// GLOSSARY: ConstraintTrainApply
//   UndoName                 "Constraint Train": Undo group of every change.
//   GenerationError(realBones)  Why chains can't be generated beside the real chain, or null.
//   GenerateChain(...)       An existing prefix chain, or a new one (ConstraintToolChains.CreateChain).
//   Target(plan, bone, source)  The source's transform: a start position or a physics chain bone.
//   ConstraintsToReplace(plan, others, out error)  Constraints with sources to replace; bones with other constraints.
//   SetUpConstraints(plan, others)  VRC Parent Constraints on the moving bones, switched off at 0, bones back at rest.
//   ClipFileName / CreateClip / ClipError / ReplaceClip  The Motion Time clip: default name, new asset, read-only check, rewrite.
//   WriteCurves(clip, plan)  IsActive 1, each source weight (and GlobalWeight with no start position) per moving bone.
// ============================================================================
