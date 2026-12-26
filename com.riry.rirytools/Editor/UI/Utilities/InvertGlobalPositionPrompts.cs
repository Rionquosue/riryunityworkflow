using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// GameObject/RiryTools/Invert Global Position: mirrors the selected objects to the other side of their avatar
    /// (InvertGlobalPosition), then asks each time whether to move them under the mirrored bone, unpacking prefabs only
    /// after the same warning as Attach To. One undo step per run; the Hierarchy's right-click runs it once per
    /// selected object.
    /// </summary>
    internal static class InvertGlobalPositionPrompts
    {
        internal static void Run()
        {
            if (AnimationMode.InAnimationMode())
            {
                const string animating = "Turn off Record and Preview in the Animation window first.";
                RiryLog.Warn(RiryLog.InvertGlobalPosition, "Nothing mirrored: " + animating);
                EditorUtility.DisplayDialog(InvertGlobalPosition.UndoName, animating, "OK");
                return;
            }
            var leftOut = new List<string>();
            List<Transform> selected = InvertGlobalPosition.Targets(Selection.transforms, leftOut);
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(InvertGlobalPosition.UndoName);
            List<Transform> moved = InvertGlobalPosition.Mirror(selected);
            if (moved.Count == 0)
            {
                const string refused = "Select objects inside an avatar (under a VRC Avatar Descriptor or an Animator), not the avatar root itself.";
                RiryLog.Warn(RiryLog.InvertGlobalPosition, "Nothing mirrored: " + refused + LeftOut(leftOut));
                EditorUtility.DisplayDialog(InvertGlobalPosition.UndoName, refused + (leftOut.Count > 0 ? "\n\nLeft out:\n" + string.Join("\n", leftOut) : ""), "OK");
                return;
            }
            // Commit the recorded moves before the dialogs: a modal dialog otherwise drops them from the undo group, and
            // Ctrl+Z put the objects back under their old bone but left them mirrored.
            Undo.FlushUndoRecordObjects();
            // Objects held by a locked constraint jump back: named in the dialog and in the log.
            List<string> held = moved.Where(LockedConstraints.Hold).Select(each => each.name).ToList();
            // Objects under a left or right bone whose mirrored bone is not their parent already.
            var reparent = new List<KeyValuePair<Transform, Transform>>();
            foreach (Transform target in moved)
            {
                Transform bone = InvertGlobalPosition.MirroredBone(target);
                if (bone != null && target.parent != bone && !bone.IsChildOf(target)) reparent.Add(new KeyValuePair<Transform, Transform>(target, bone));
            }
            var targets = reparent.Select(p => p.Key).ToList();
            List<Transform> offered = targets.ToList();
            var under = new List<string>();
            if (reparent.Count > 0 && PrefabReparentPrompt.Ask("Move these under the bone on the other side?\n\n" +
                    string.Join("\n", reparent.Select(p => p.Key.name + " → " + p.Value.name)) +
                    "\n\nThey were mirrored across the avatar root, not from bone to bone: in a pose that isn't symmetric, or with the model " +
                    "turned under its root, they aren't in the same place relative to the other bone." +
                    (held.Count > 0 ? "\n\nHeld by a locked constraint, which moves them back:\n" + string.Join("\n", held) : ""), targets, "mirrored", names => string.Join("\n", names)))
            {
                reparent.RemoveAll(p => !targets.Contains(p.Key));
                foreach (KeyValuePair<Transform, Transform> pair in reparent)
                {
                    if (InvertGlobalPosition.MoveUnder(pair.Key, pair.Value)) under.Add(pair.Key.name + " under " + pair.Value.name);
                    else
                        RiryLog.Warn(RiryLog.InvertGlobalPosition, pair.Key.name + " was mirrored but not moved under " + pair.Value.name +
                            ": its prefab instance could not be unpacked.", pair.Key);
                }
            }
            Undo.CollapseUndoOperations(group);
            RiryLog.Info(RiryLog.InvertGlobalPosition, "Mirrored " + string.Join(", ", moved.Select(t => t.name)) + " to the other side of the avatar." +
                (under.Count > 0 ? " Moved " + string.Join(", ", under) + "." : "") +
                (offered.Count > under.Count ? " " + (offered.Count - under.Count) + " stayed under the old parent." : "") + LeftOut(leftOut));
            if (held.Count > 0)
                RiryLog.Warn(RiryLog.InvertGlobalPosition, "Held by a locked constraint, which moves them back: " + string.Join(", ", held) + ".");
        }

        private static string LeftOut(List<string> names)
        {
            return names.Count > 0 ? " Left out: " + string.Join(", ", names) + "." : "";
        }
    }
}

// ============================================================================
// GLOSSARY: InvertGlobalPositionPrompts
//   Run()                    The Hierarchy entry: InvertGlobalPosition.Mirror on InvertGlobalPosition.Targets of the selection,
//                            then, for objects under a left or right humanoid bone, "Move in hierarchy?" (Yes / No), the
//                            "Unpack prefabs?" warning for objects inside a prefab instance (Unpack / Skip these), and
//                            InvertGlobalPosition.MoveUnder. One undo step. Refused while the Animation window records or previews. Nothing to mirror: a dialog says what to select,
//                            and an empty undo step is left. One log line: mirrored, moved under a bone, stayed, left out; and a warning naming the
//                            objects a locked constraint moves back (LockedConstraints.Hold).
//   LeftOut(names)           The log line's " Left out: ..." part, or nothing.
// ============================================================================
