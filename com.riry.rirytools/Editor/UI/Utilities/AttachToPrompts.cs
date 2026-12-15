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
        // The most names a dialog lists before "and n more".
        internal const int DialogNames = 10;

        /// <summary>Snaps, asks, and on Yes reparents; an object that is the bone or one of its parents is left out.</summary>
        internal static void Attach(IList<Transform> objects, Transform bone, string boneLabel)
        {
            List<Transform> targets = AttachTo.Targets(objects, bone);
            if (targets.Count == 0)
            {
                const string refused = "An object can't be attached to itself or to a bone below it.";
                RiryLog.Warn(RiryLog.AttachTo, "Nothing attached to " + bone.name + ": " + refused, bone);
                EditorUtility.DisplayDialog(AttachTo.UndoName, refused, "OK");
                return;
            }

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(AttachTo.UndoName + " " + boneLabel);
            AttachTo.Snap(targets, bone);
            // Commit the recorded snaps before the dialogs: a modal dialog otherwise drops them from the undo group.
            Undo.FlushUndoRecordObjects();

            bool move = PrefabReparentPrompt.Ask("Move " + Names(targets.Select(each => each.name)) + " under " + bone.name + "?",
                targets, "snapped", Names);
            if (move)
            {
                foreach (Transform target in AttachTo.Reparent(targets, bone))
                    RiryLog.Warn(RiryLog.AttachTo, target.name + " was snapped to " + bone.name + " but not moved under it: its prefab " +
                        "instance could not be unpacked (for example a variant's base in Prefab Mode).", target);
            }
            Undo.CollapseUndoOperations(group);
            RiryLog.Info(RiryLog.AttachTo, "Snapped " + Names(targets.Select(each => each.name)).Replace("\n", ", ") + " to " + bone.name +
                (move ? " and moved " + (targets.Count == 1 ? "it" : "them") + " under it." : "."), bone);
        }

        private static string Names(IEnumerable<string> names)
        {
            List<string> all = names.ToList();
            string shown = string.Join("\n", all.Take(DialogNames));
            return all.Count > DialogNames ? shown + "\nand " + (all.Count - DialogNames) + " more" : shown;
        }
    }
}

// ============================================================================
// GLOSSARY: AttachToPrompts
//   DialogNames              10: names a dialog lists before "and n more".
//   Attach(objects, bone, boneLabel)  AttachTo.Targets, Snap, PrefabReparentPrompt.Ask, then AttachTo.Reparent on Yes;
//                            one Undo group "Attach To <bone>"; logs what moved.
//   Names(names)             One per line, at most DialogNames.
// ============================================================================
