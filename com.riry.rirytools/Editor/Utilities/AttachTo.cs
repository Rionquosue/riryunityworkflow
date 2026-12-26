using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>Where Attach To found an avatar's bones.</summary>
    internal enum AttachToSource
    {
        None,
        // The Animator's humanoid bones.
        Humanoid,
        // The bones named in the Avatar's human description, when the Animator finds none of its bones.
        AvatarBoneMap,
        // Transform names, when there is no Avatar or it names no bones.
        NameMatching
    }

    /// <summary>
    /// Attach To: snaps the selected objects to the global position of one of an avatar's
    /// bones (rotation and scale are left alone) and can reparent them to the bone, keeping
    /// their global position, rotation and scale. The questions are AttachToPrompts.
    /// </summary>
    internal static class AttachTo
    {
        internal const string UndoName = "Attach To";
        // The bones listed before any are added by hand.
        internal static readonly HumanBodyBones[] CommonBones =
        {
            HumanBodyBones.Head,
            HumanBodyBones.Chest,
            HumanBodyBones.Hips,
            HumanBodyBones.LeftHand,
            HumanBodyBones.RightHand,
            HumanBodyBones.LeftFoot,
            HumanBodyBones.RightFoot,
            HumanBodyBones.LeftUpperLeg,
            HumanBodyBones.RightUpperLeg
        };
        // Bones added with Add bone, by HumanBodyBones name, comma separated.
        internal const string AddedBonesKey = "RiryTools.AttachTo.AddedBones";

        /// <summary>The common bones, then the ones added with Add bone.</summary>
        internal static List<HumanBodyBones> ListedBones()
        {
            var bones = new List<HumanBodyBones>(CommonBones);
            foreach (string name in EditorPrefs.GetString(AddedBonesKey, "").Split(','))
            {
                HumanBodyBones bone;
                if (System.Enum.TryParse(name, out bone) && bone != HumanBodyBones.LastBone && !bones.Contains(bone)) bones.Add(bone);
            }
            return bones;
        }

        internal static void AddBone(HumanBodyBones bone)
        {
            List<HumanBodyBones> added = ListedBones().Skip(CommonBones.Length).ToList();
            if (CommonBones.Contains(bone) || added.Contains(bone)) return;
            added.Add(bone);
            EditorPrefs.SetString(AddedBonesKey, string.Join(",", added.Select(each => each.ToString())));
            RiryLog.Info(RiryLog.AttachTo, "Added " + Label(bone) + " to the bone list, for every project on this computer. " +
                "Ctrl+Z doesn't undo this; Remove beside it does.");
        }

        internal static void RemoveBone(HumanBodyBones bone)
        {
            List<HumanBodyBones> added = ListedBones().Skip(CommonBones.Length).Where(each => each != bone).ToList();
            EditorPrefs.SetString(AddedBonesKey, string.Join(",", added.Select(each => each.ToString())));
            RiryLog.Info(RiryLog.AttachTo, "Removed " + Label(bone) + " from the bone list. Ctrl+Z doesn't undo this; Add bone puts it back.");
        }

        internal static bool IsAdded(HumanBodyBones bone)
        {
            return !CommonBones.Contains(bone) && ListedBones().Contains(bone);
        }

        internal static string Label(HumanBodyBones bone)
        {
            return ObjectNames.NicifyVariableName(bone.ToString());
        }

        /// <summary>The selected scene objects, top level only.</summary>
        internal static List<Transform> Selected()
        {
            return Selection.GetTransforms(SelectionMode.TopLevel).Where(each => each != null && !EditorUtility.IsPersistent(each)).ToList();
        }

        /// <summary>The objects that can attach to bone: not the bone itself or one of its parents.</summary>
        internal static List<Transform> Targets(IList<Transform> objects, Transform bone)
        {
            return objects.Where(each => each != null && !bone.IsChildOf(each)).ToList();
        }

        /// <summary>Moves the objects to the bone's global position (recorded for Undo; rotation and scale stay).</summary>
        internal static void Snap(IEnumerable<Transform> targets, Transform bone)
        {
            foreach (Transform target in targets)
            {
                if (target is RectTransform) Undo.RegisterCompleteObjectUndo(target, UndoName);
                else Undo.RecordObject(target, UndoName);
                target.position = bone.position;
            }
        }

        /// <summary>
        /// Reparents the objects to bone, keeping their global position, rotation and scale (Undo.SetTransformParent). Returns
        /// those that are still inside a prefab instance and so were not moved.
        /// </summary>
        internal static List<Transform> Reparent(IEnumerable<Transform> targets, Transform bone)
        {
            var notMoved = new List<Transform>();
            foreach (Transform target in targets)
            {
                if (target.parent == bone) continue;
                if (!NeedsUnpack(target)) Undo.SetTransformParent(target, bone, UndoName);
                else notMoved.Add(target);
            }
            return notMoved;
        }

        /// <summary>True when the object is inside a prefab instance and is not its outermost root, so it can't be reparented.</summary>
        internal static bool NeedsUnpack(Transform target)
        {
            GameObject gameObject = target.gameObject;
            return PrefabUtility.IsPartOfPrefabInstance(gameObject) && PrefabUtility.GetOutermostPrefabInstanceRoot(gameObject) != gameObject;
        }

        /// <summary>Unpacks the outermost prefab instance around the object, one level at a time, until it can be reparented.</summary>
        internal static void Unpack(Transform target)
        {
            GameObject last = null;
            while (target != null && NeedsUnpack(target))
            {
                GameObject root = PrefabUtility.GetOutermostPrefabInstanceRoot(target.gameObject);
                // A root that did not unpack (one Unity can't unpack, such as a variant's base in Prefab Mode).
                if (root == null || root == last) return;
                last = root;
                PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.OutermostRoot, InteractionMode.UserAction);
            }
        }
    }
}

// ============================================================================
// GLOSSARY: Attach To
// Attach To (a Utilities tool): the popup is Editor/UI/Utilities/AttachToWindow.cs; the Hierarchy entry is in Editor/UI/RiryToolsRightClickMenu.cs.
// ============================================================================
//
// AttachToSource            Where the bones came from: Humanoid, AvatarBoneMap (the Avatar's human description), NameMatching.
// AttachTo                  The action.
//   UndoName                "Attach To": the Undo group, named "Attach To <bone>".
//   CommonBones             Head, Chest, Hips, both hands, both feet, both upper legs: listed before any added bone.
//   AddedBonesKey           EditorPrefs "RiryTools.AttachTo.AddedBones": bones added with Add bone, comma separated.
//   ListedBones / AddBone   The common bones then the added ones / remembers one more.
//   RemoveBone / IsAdded    Forgets an added bone / true for a bone added with Add bone (never a common one).
//   Label                   A bone's display name ("Left Upper Leg").
//   Selected                The selected scene objects, top level only.
//   Targets                 The objects minus the bone and its parents.
//   Snap / Reparent         To the bone's global position / under the bone keeping global values; Reparent returns those
//                           still inside a prefab instance. The prompts are in UI/Utilities/AttachToPrompts.cs.
//   NeedsUnpack / Unpack    Inside a prefab instance and not its outermost root / unpacks outermost roots until it is not.
