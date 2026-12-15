using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.Constraint.Components;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Constraint Tools' Bezier tab: rigs a bone chain to one cubic Bezier curve with VRC
    /// constraints. Generate fits the curve to the chain at rest and creates, as a sibling
    /// of the chain start, BezierRig_&lt;start&gt;: Anchor Start (P0) and Anchor End (P3),
    /// Handle Start (P1) and Handle End (P2), one Sample per node held on the curve by a
    /// VRC Position Constraint (sources P0..P3 at the Bernstein weights of its t), and with
    /// Twist on, one Twist helper per node blending the anchors' rotations. Each node aims
    /// at the next sample (the last at Handle End), taking its up from its Twist helper or
    /// the rig; Stretch also holds every node on its sample, Keep length only the first.
    /// The nodes are the chain's bones, or with Mechanism chain a Bezier_ copy of them that
    /// the bones follow by VRC Parent Constraints. Aim and up axes are taken from the rest
    /// pose, so no rotation changes at rest. This file holds the state and the actions; the
    /// drawing is in ConstraintBezierWindow.UI.cs. Shown in a tab of ConstraintToolWindow.
    /// </summary>
    internal sealed partial class ConstraintBezierWindow : RiryToolUndoWindow
    {
        private const string SettingsUndo = "Bezier settings";

        [SerializeField] private Transform chainStart;
        [SerializeField] private Transform chainEnd;
        [SerializeField] private bool handlesFollowAnchors = true;
        [SerializeField] private ConstraintBezierRig.Mode mode = ConstraintBezierRig.Mode.Stretch;
        [SerializeField] private ConstraintBezierRig.Target target = ConstraintBezierRig.Target.DeformBones;
        [SerializeField] private ConstraintBezierRig.Spacing spacing = ConstraintBezierRig.Spacing.Existing;
        [SerializeField] private bool twist = true;

        [NonSerialized] private string status;
        // Runs an action button and puts the status it sets in the Console too: the window's status line is gone once it
        // closes, so this traces what the tool did. (A status set again, even to the same text, is logged again.)
        private void Act(Action action)
        {
            ConstraintToolStatus.Act(action, () => status, value => status = value, "Bezier");
        }
        private Vector2 scroll;

        /// <summary>The active object becomes the chain start; the deepest selected object below it the end.</summary>
        internal void UseSelection(Transform active, Transform[] selected)
        {
            Transform end = ConstraintToolChains.DeepestSelectedBelow(active, selected);
            Undo.RecordObject(this, SettingsUndo);
            if (active != chainStart) chainEnd = null;
            chainStart = active;
            if (end != null) chainEnd = end;
            status = null;
            Repaint();
        }

        protected override void OnUndoRedo()
        {
            Repaint();
        }

        private ConstraintBezierRig.Options Options
        {
            get
            {
                return new ConstraintBezierRig.Options
                {
                    HandlesFollowAnchors = handlesFollowAnchors, Mode = mode, Target = target, Spacing = spacing, Twist = twist
                };
            }
        }

        private void Generate(List<Transform> bones)
        {
            status = ConstraintBezierRig.Generate(bones, Options);
        }

        /// <summary>After a confirmation listing what is found by name, removes the rig as one Undo step.</summary>
        private void RemoveRig(List<Transform> bones)
        {
            string error;
            ConstraintBezierRig.Removal removal = ConstraintBezierRig.PlanRemove(bones, out error);
            if (removal == null)
            {
                status = error;
                return;
            }
            // The rig is found by name, so the user sees what will go before anything is deleted.
            if (!EditorUtility.DisplayDialog("Remove Bezier rig", "Remove these objects beside " + bones[0].name + ":\n" +
                    string.Join("\n", removal.Names()) + "\n\nand " + removal.OnBones.Count + " constraint(s) on the bones whose sources are all inside them?" +
                    "\n\nThey are found by name. Ctrl+Z brings everything back.", "Remove", "Cancel"))
            {
                status = "Remove cancelled; nothing was changed.";
                return;
            }
            status = ConstraintBezierRig.Remove(removal);
        }
    }
}

// ============================================================================
// GLOSSARY: Bezier tab state and actions
// The full glossary of both window files is at the bottom of ConstraintBezierWindow.UI.cs; the rig is ConstraintBezierRig.
// ============================================================================
//
//   SettingsUndo               "Bezier settings" (RiryToolGUI.Set on every field).
//   Options                    The fields as ConstraintBezierRig.Options.
//   Generate(bones)            ConstraintBezierRig.Generate; its line as the status.
//   RemoveRig(bones)           ConstraintBezierRig.PlanRemove, a confirmation listing what was found by name, then Remove.
