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
            List<Transform> selected = AttachTo.Selected();
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(InvertGlobalPosition.UndoName);
            List<Transform> moved = InvertGlobalPosition.Mirror(selected);
            if (moved.Count == 0)
            {
                const string refused = "Select objects inside an avatar (under a VRC Avatar Descriptor or an Animator), not the avatar root itself.";
                RiryLog.Warn(RiryLog.InvertGlobalPosition, "Nothing mirrored: " + refused);
                EditorUtility.DisplayDialog(InvertGlobalPosition.UndoName, refused, "OK");
                return;
            }
            // Commit the recorded moves before the dialogs: a modal dialog otherwise drops them from the undo group, and
            // Ctrl+Z put the objects back under their old bone but left them mirrored.
            Undo.FlushUndoRecordObjects();
            // Objects under a left or right bone whose mirrored bone is not their parent already.
            var reparent = new List<KeyValuePair<Transform, Transform>>();
            foreach (Transform target in moved)
            {
                Transform bone = InvertGlobalPosition.MirroredBone(target);
                if (bone != null && target.parent != bone && !bone.IsChildOf(target)) reparent.Add(new KeyValuePair<Transform, Transform>(target, bone));
            }
            var targets = reparent.Select(p => p.Key).ToList();
            if (reparent.Count > 0 && PrefabReparentPrompt.Ask("Move these under the bone on the other side?\n\n" +
                    string.Join("\n", reparent.Select(p => p.Key.name + " → " + p.Value.name)) +
                    "\n\nThey were mirrored across the avatar root, not from bone to bone: in a pose that isn't symmetric, or with the model " +
                    "turned under its root, they aren't in the same place relative to the other bone.", targets, "mirrored", names => string.Join("\n", names)))
            {
                reparent.RemoveAll(p => !targets.Contains(p.Key));
                foreach (KeyValuePair<Transform, Transform> pair in reparent)
                {
                    if (!InvertGlobalPosition.MoveUnder(pair.Key, pair.Value))
                        RiryLog.Warn(RiryLog.InvertGlobalPosition, pair.Key.name + " was mirrored but not moved under " + pair.Value.name +
                            ": its prefab instance could not be unpacked.", pair.Key);
                }
            }
            Undo.CollapseUndoOperations(group);
            RiryLog.Info(RiryLog.InvertGlobalPosition, "Mirrored " + string.Join(", ", moved.Select(t => t.name)) + " to the other side of the avatar.");
        }
    }
}

// ============================================================================
// GLOSSARY: InvertGlobalPositionPrompts
//   Run()                    The Hierarchy entry: InvertGlobalPosition.Mirror on the top-level selection (AttachTo.Selected),
//                            then, for objects under a left or right humanoid bone, "Move in hierarchy?" (Yes / No), the
//                            "Unpack prefabs?" warning for objects inside a prefab instance (Unpack / Skip these), and
//                            InvertGlobalPosition.MoveUnder. One undo step. Nothing to mirror: a dialog says what to select,
//                            and an empty undo step is left.
// ============================================================================
