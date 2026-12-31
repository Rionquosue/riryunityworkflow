using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Attach To's questions: snaps the objects to a bone (AttachTo), asks "Move in hierarchy?" with the "Unpack prefabs?"
    /// warning (PrefabReparentPrompt), and reparents them on Yes. One Undo step.
    /// </summary>
    internal static class AttachToPrompts
    {
        /// <summary>Snaps, asks, and on Yes reparents; an object that is the bone or one of its parents is left out.</summary>
        internal static void Attach(IList<Transform> objects, Transform bone, string boneLabel)
        {
            if (bone == null || !AttachToAvatarTracker.SameStage(bone.gameObject, objects))
            {
                RiryLog.Warn(RiryLog.AttachTo, "Cannot attach objects across different stages.");
                return;
            }
            List<Transform> targets = AttachTo.Targets(objects, bone);
            if (targets.Count == 0)
            {
                const string refused = "An object can't be attached to itself or to a bone below it.";
                RiryLog.Warn(RiryLog.AttachTo, "Nothing attached to " + bone.name + ": " + refused, bone);
                EditorUtility.DisplayDialog(AttachTo.UndoName, refused, "OK");
                return;
            }

            var constrained = targets.Where(item => item.GetComponents<Component>().Any(component =>
                component is UnityEngine.Animations.IConstraint constraint && constraint.constraintActive &&
                constraint.weight > 0f && (!(component is Behaviour behaviour) || behaviour.isActiveAndEnabled)))
                .Select(item => item.name).ToList();
            if (constrained.Count > 0)
            {
                string warning = "Active constraints may undo the snap or prevent Undo from restoring the position:\n" +
                    string.Join("\n", constrained);
                RiryLog.Warn(RiryLog.AttachTo, warning);
                if (!EditorUtility.DisplayDialog(AttachTo.UndoName, warning, "Continue", "Cancel")) return;
            }
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(AttachTo.UndoName + " " + boneLabel);
            AttachTo.Snap(targets, bone);
            // Commit the recorded snaps before the dialogs: a modal dialog otherwise drops them from the undo group.
            Undo.FlushUndoRecordObjects();

            var moving = targets.Where(each => each.parent != bone).ToList();
            var requested = moving.ToList();
            bool move = moving.Count > 0 && PrefabReparentPrompt.Ask(
                "Move " + (moving.Count == 1 ? "this object" : "these objects") + " under " + bone.name + "?\n\n" +
                PrefabReparentPrompt.Names(moving.Select(each => each.name)), moving, "snapped");
            if (move)
            {
                foreach (Transform target in AttachTo.Reparent(moving, bone))
                    RiryLog.Warn(RiryLog.AttachTo, target.name + " was snapped to " + bone.name + " but not moved under it: its prefab " +
                        "instance could not be unpacked (for example a variant's base in Prefab Mode).", target);
            }
            Undo.CollapseUndoOperations(group);
            var moved = requested.Where(item => item.parent == bone).Select(item => item.name).ToList();
            var skipped = requested.Where(item => item.parent != bone).Select(item => item.name).ToList();
            RiryLog.Info(RiryLog.AttachTo, (constrained.Count > 0 ? "Requested snap of " : "Snapped ") + string.Join(", ", targets.Select(item => item.name)) + " to " + bone.name + "." +
                (moved.Count > 0 ? " Moved under it: " + string.Join(", ", moved) + "." : "") +
                (skipped.Count > 0 ? " Skipped reparenting: " + string.Join(", ", skipped) + "." : ""), bone);
        }
    }
}

// ============================================================================
// GLOSSARY: AttachToPrompts
//   Attach(objects, bone, boneLabel)  AttachTo.Targets, Snap, PrefabReparentPrompt.Ask, then AttachTo.Reparent on Yes;
//                            one Undo group "Attach To <bone>"; logs what moved.
// ============================================================================
