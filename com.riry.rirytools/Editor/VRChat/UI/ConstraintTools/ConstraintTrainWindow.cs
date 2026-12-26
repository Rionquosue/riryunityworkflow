using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.Constraint.Components;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Constraint Tools' Train tab: sets up VRC Parent Constraints on a real bone chain and
    /// builds a Motion Time clip that moves the chain onto physics chains as a staggered train.
    /// This file holds the state and the actions; everything drawn in the tab is in
    /// ConstraintTrainWindow.UI.cs. The window and its Open methods are in
    /// ConstraintToolWindow.cs, and the menu entries in RiryToolsVRChatMenus.cs.
    /// </summary>
    internal sealed partial class ConstraintTrainWindow : RiryToolUndoWindow
    {
        private const string SettingsUndo = "Constraint Train settings";

        [SerializeField] private Transform avatarRoot;
        [SerializeField] private Transform realStart;
        [SerializeField] private Transform realEnd;
        [SerializeField] private int chainCount = 2;
        // The start position: one object every bone is constrained to before the train reaches it (no Rest chain: rest is the
        // constraints switched off).
        [SerializeField] private Transform startPosition;
        // StartNone: each bone stays at rest until the train reaches it. StartAll: startPosition for every bone.
        // StartPerBone: boneStarts, one per moving bone.
        internal const int StartNone = 0, StartAll = 1, StartPerBone = 2;
        internal static readonly string[] StartModes = { "None", "All", "Per bone" };
        [SerializeField] private int startMode = StartAll;
        [SerializeField] private Transform[] boneStarts = new Transform[0];
        [SerializeField] private Transform[] chainStarts = new Transform[ConstraintTrainPlanner.MaxChains];
        [SerializeField] private bool addEndpoints = true;
        [SerializeField] private float trainEnd = 0.5f;
        [SerializeField] private AnimationCurve stepCurve = AnimationCurve.Linear(0, 0, 1, 1);
        [SerializeField] private AnimationCurve blendCurve = AnimationCurve.Linear(0, 0, 1, 1);
        [SerializeField] private float[] chainEnds = ConstraintTrainPlanner.DefaultChainEnds(0.5f, 2);
        [SerializeField] private AnimationClip clip;

        [NonSerialized] private string status;
        // Runs an action button and puts the status it sets in the Console too: the window's status line is gone once it
        // closes, so this traces what the tool did. (A status set again, even to the same text, is logged again.)
        private void Act(Action action)
        {
            ConstraintToolStatus.Act(action, () => status, value => status = value, "Train");
        }

        private T Act<T>(Func<T> action)
        {
            T result = default(T);
            Act(() => { result = action(); });
            return result;
        }
        private Vector2 scroll;

        /// <summary>
        /// The active object becomes the chain start; another selected object below
        /// it becomes the end (the deepest one when several are).
        /// </summary>
        internal void UseSelection(Transform active, Transform[] selected)
        {
            Transform end = ConstraintToolChains.DeepestSelectedBelow(active, selected);
            // One Undo step, so a later Ctrl+Z of another setting does not bring back the old chain fields.
            Undo.RecordObject(this, SettingsUndo);
            if (active != realStart)
            {
                // Chains and the avatar root found for the previous start do not apply to a new one.
                avatarRoot = null;
                startPosition = null;
                boneStarts = new Transform[0];
                chainStarts = new Transform[ConstraintTrainPlanner.MaxChains];
                realEnd = null;
            }
            realStart = active;
            if (end != null) realEnd = end;
            Repaint();
        }

        protected override void OnUndoRedo()
        {
            Repaint();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            minSize = new Vector2(420, 480);
            if (chainStarts == null || chainStarts.Length != ConstraintTrainPlanner.MaxChains)
            {
                var resized = new Transform[ConstraintTrainPlanner.MaxChains];
                if (chainStarts != null)
                    Array.Copy(chainStarts, resized, Mathf.Min(chainStarts.Length, resized.Length));
                chainStarts = resized;
            }
            if (boneStarts == null) boneStarts = new Transform[0];
            if (stepCurve == null) stepCurve = AnimationCurve.Linear(0, 0, 1, 1);
            if (blendCurve == null) blendCurve = AnimationCurve.Linear(0, 0, 1, 1);
            if (chainEnds == null || chainEnds.Length != ConstraintTrainPlanner.MaxChains - 1)
                chainEnds = ConstraintTrainPlanner.DefaultChainEnds(trainEnd, chainCount);
        }

        private void SaveToPrefab()
        {
            ConstraintTrainPrefabs.Changes changes = ConstraintTrainPrefabs.Collect(realStart, realEnd, new HashSet<Transform>(chainStarts.Take(chainCount)), component => component is VRCParentConstraint);
            if (changes == null) return;
            try
            {
                if (!changes.Immutable)
                {
                    if (changes.Count == 0)
                    {
                        status = "There are no generated chains or constraint changes to save.";
                        return;
                    }
                    if (!EditorUtility.DisplayDialog("Constraint Train", "Apply " + changes.AddedChains.Count + " chain(s), " +
                            changes.AddedConstraints.Count + " new constraint(s) and " + changes.ChangedConstraints.Count +
                            " changed constraint(s) to " + changes.AssetPath + "?\n\nOn: " + ConstraintTrainPrefabs.Describe(changes) +
                            "\n\nEvery instance of that prefab gets them. Other overrides on the avatar are left as they are.",
                            "Apply", "Cancel"))
                        return;
                    ConstraintTrainPrefabs.ApplyToSource(changes, ConstraintTrainApply.UndoName);
                    status = "Saved the changes to " + changes.AssetPath + ".";
                    return;
                }

                string path = ConstraintTrainPrefabs.RootPrefabPath(changes.AssetPath);
                if (AssetDatabase.LoadMainAssetAtPath(path) != null)
                {
                    int choice = EditorUtility.DisplayDialogComplex("Constraint Train", path + " already exists.",
                        "Replace It", "Cancel", "Save a New Copy");
                    if (choice == 1) return;
                    if (choice == 2) path = AssetDatabase.GenerateUniqueAssetPath(path);
                }
                ConstraintTrainPrefabs.SaveAsRootVariant(changes, path);
                status = "Saved to " + path + " and connected " + changes.InstanceRoot.name + " to it. Save the scene to keep the link.";
            }
            catch (Exception exception)
            {
                RiryLog.Exception(RiryLog.ConstraintTool, "Train: saving to the prefab failed", exception, realStart);
                status = "Saving to the prefab failed: " + exception.Message;
            }
        }

        private ConstraintTrainPlanner.Settings CurrentSettings(int boneCount)
        {
            return new ConstraintTrainPlanner.Settings
            {
                BoneCount = boneCount,
                ChainCount = chainCount,
                TrainEnd = trainEnd,
                ChainEnds = chainEnds,
                StepCurve = stepCurve,
                BlendCurve = blendCurve,
                UseStart = startMode != StartNone
            };
        }

        private void GenerateMissing(List<Transform> realBones)
        {
            // One Undo step for every chain made, and the slots they fill.
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            try
            {
                // Each slot is recorded after its chain is made (Generate starts a group) and before it is set.
                for (int c = 0; c < chainCount; c++)
                {
                    if (chainStarts[c] != null) continue;
                    Transform made = ConstraintTrainApply.GenerateChain(realBones, ConstraintTrainChains.ChainPrefix(c), addEndpoints, out status);
                    Undo.RecordObject(this, SettingsUndo);
                    chainStarts[c] = made;
                }
                status = "All chains are assigned.";
            }
            finally
            {
                Undo.SetCurrentGroupName(ConstraintTrainApply.UndoName);
                Undo.CollapseUndoOperations(group);
            }
        }

        private bool TryGather(out ConstraintTrainPlan plan, out string error)
        {
            plan = new ConstraintTrainPlan();
            if (!ConstraintToolChains.TryCollectChain(realStart, realEnd, plan.Real, out error)) return false;
            error = ConstraintTrainApply.GenerationError(plan.Real);
            if (error != null) return false;
            if (avatarRoot == null)
            {
                error = "Assign the avatar root.";
                return false;
            }
            foreach (Transform bone in plan.Real)
            {
                if (bone == avatarRoot || !bone.IsChildOf(avatarRoot))
                {
                    error = "Every real bone must be below the avatar root.";
                    return false;
                }
                error = ConstraintTrainChains.AnimationPathError(bone, avatarRoot);
                if (error != null) return false;
            }

            plan.Root = avatarRoot;
            plan.Settings = CurrentSettings(plan.Real.Count - 1);
            error = ConstraintTrainPlanner.Validate(plan.Settings);
            if (error != null) return false;

            for (int bone = 0; bone < plan.Settings.BoneCount && startMode != StartNone; bone++)
            {
                bool oneForAll = startMode == StartAll;
                Transform start = oneForAll ? startPosition : bone < boneStarts.Length ? boneStarts[bone] : null;
                string label = oneForAll ? "Start position" : "Start position for " + plan.Real[bone].name;
                if (start == null)
                {
                    error = "Assign the " + (oneForAll ? "start position" : "start position for " + plan.Real[bone].name) +
                        ", or set Start position to None.";
                    return false;
                }
                // As for chain targets: not inside the constrained chain, and inside the avatar root.
                if (start.IsChildOf(plan.Real[0]))
                {
                    error = label + ": it must not be inside the real bone chain.";
                    return false;
                }
                if (!start.IsChildOf(plan.Root))
                {
                    error = label + ": it must be inside the avatar root.";
                    return false;
                }
                plan.Starts.Add(start);
            }
            for (int c = 0; c < chainCount; c++)
            {
                var chain = new List<Transform>();
                if (!TryFollowTargets("Physics chain " + (c + 1), chainStarts[c], plan, chain, out error))
                    return false;
                plan.Chains.Add(chain);
            }

            var all = new List<List<Transform>>(plan.Chains);
            // Bones may share a start position, but not with a physics chain.
            if (plan.Starts.Count > 0) all.Add(plan.Starts.Distinct().ToList());
            Transform shared = ConstraintTrainChains.FindSharedTarget(all);
            if (shared != null)
            {
                error = "'" + shared.name + "' is used by more than one target chain. Each chain needs its own bones.";
                return false;
            }
            return true;
        }

        private static bool TryFollowTargets(string label, Transform start, ConstraintTrainPlan plan, List<Transform> chain,
            out string error)
        {
            if (!ConstraintTrainChains.TryFollowChain(start, plan.Real, chain, out error))
            {
                error = label + ": " + error;
                return false;
            }
            foreach (Transform target in chain)
            {
                // A target inside the constrained chain would follow its own constraint.
                if (target.IsChildOf(plan.Real[0]))
                {
                    error = label + ": targets must not be inside the real bone chain.";
                    return false;
                }
                // VRChat removes constraint sources outside the avatar on upload.
                if (!target.IsChildOf(plan.Root))
                {
                    error = label + ": targets must be inside the avatar root.";
                    return false;
                }
            }
            return true;
        }

        // The UI's Generate button for one slot: the chain, with its status line.
        private Transform Generate(List<Transform> realBones, string prefix, bool endpoint)
        {
            Transform made = ConstraintTrainApply.GenerateChain(realBones, prefix, endpoint, out status);
            if (made != null) RiryLog.Info(RiryLog.ConstraintTool, "Generated chain " + HierarchyPath.Of(made), made);
            return made;
        }

        private void SetUpConstraints()
        {
            ConstraintTrainPlan plan;
            string error;
            if (!TryGather(out plan, out error))
            {
                status = error;
                return;
            }
            var others = new List<string>();
            int replace = ConstraintTrainApply.ConstraintsToReplace(plan, others, out error);
            if (error != null)
            {
                status = error;
                return;
            }
            if (replace > 0 && !EditorUtility.DisplayDialog("Constraint Train",
                    "Replace the VRC Parent Constraint on " + replace + " bone(s)? Their current sources " +
                    "are discarded.", "Replace", "Cancel"))
                return;
            status = ConstraintTrainApply.SetUpConstraints(plan, others);
        }

        private void BuildAnimation()
        {
            ConstraintTrainPlan plan;
            string error;
            if (!TryGather(out plan, out error))
            {
                status = error;
                return;
            }

            if (!ConstraintTrainApply.MatchesSetup(plan))
            {
                status = "The assigned chains or start positions differ from the constraints. Run Set up constraints again before building.";
                return;
            }
            if (clip == null)
            {
                string path = EditorUtility.SaveFilePanelInProject("Save Constraint Train Clip",
                    ConstraintTrainApply.ClipFileName(plan), "anim", "Choose where to save the clip.", AssetDatabase.IsValidFolder(RiryToolsProjectFolder.AssetPath) ? RiryToolsProjectFolder.AssetPath : "Assets");
                if (string.IsNullOrEmpty(path)) return;
                AnimationClip created = ConstraintTrainApply.CreateClip(plan, path);
                Undo.RecordObject(this, SettingsUndo);
                clip = created;
            }
            else
            {
                error = ConstraintTrainApply.ClipError(clip);
                if (error != null)
                {
                    status = error;
                    return;
                }
                if (!EditorUtility.DisplayDialog("Constraint Train",
                        "Replace every curve in '" + clip.name + "'?", "Replace", "Cancel"))
                    return;
                ConstraintTrainApply.ReplaceClip(clip, plan);
            }
            status = "Built " + AssetDatabase.GetAssetPath(clip) + ". Drive it with Motion Time.";
            RiryLog.Info(RiryLog.ConstraintTool, status, clip);
        }
    }
}
