using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Invert Global Position (Hierarchy right-click): moves objects to the other side of their avatar, mirrored across the
    /// avatar root's left/right axis through its position, with their rotation mirrored the same way, so a pen in the right
    /// hand ends up in the same place relative to the left hand (in a symmetric pose). Also finds the mirrored humanoid bone to move them under
    /// (the prompts are in UI/Utilities/InvertGlobalPositionPrompts.cs).
    /// </summary>
    internal static class InvertGlobalPosition
    {
        internal const string UndoName = "Invert Global Position";

        /// <summary>
        /// The scene objects of a selection to mirror, top level only. The rest are named in leftOut with the reason: an avatar
        /// root (taken out first, so objects selected with it stay), an object outside an avatar, a skinned mesh, which
        /// follows its bones, and a humanoid bone or an object with one below it.
        /// </summary>
        internal static List<Transform> Targets(IEnumerable<Transform> selection, List<string> leftOut)
        {
            var kept = new List<Transform>();
            foreach (Transform each in selection)
            {
                if (each == null || EditorUtility.IsPersistent(each)) continue;
                Transform root = AvatarRoot.Of(each);
                string reason = root == null ? "not inside an avatar"
                    : root == each ? "the avatar root"
                    : IsOnlySkinnedMesh(each) ? "a skinned mesh, which follows its bones"
                    : HoldsBone(each, root) ? "a bone, or has one below it"
                    : null;
                if (reason == null) kept.Add(each);
                else leftOut.Add(each.name + " (" + reason + ")");
            }
            return kept.Where(each => !kept.Any(other => other != each && each.IsChildOf(other))).ToList();
        }

        // Moving a humanoid bone, or an object above one, would break the skeleton.
        private static bool HoldsBone(Transform target, Transform root)
        {
            return Bones(root.GetComponent<Animator>()).Keys.Any(bone => bone.IsChildOf(target));
        }

        // Each humanoid bone's Transform; empty when the avatar is not humanoid.
        private static Dictionary<Transform, HumanBodyBones> Bones(Animator animator)
        {
            var bones = new Dictionary<Transform, HumanBodyBones>();
            if (animator == null || !animator.isHuman) return bones;
            foreach (HumanBodyBones bone in Enum.GetValues(typeof(HumanBodyBones)))
            {
                if (bone == HumanBodyBones.LastBone) continue;
                Transform found = animator.GetBoneTransform(bone);
                if (found != null && !bones.ContainsKey(found)) bones[found] = bone;
            }
            return bones;
        }

        private static bool IsOnlySkinnedMesh(Transform target)
        {
            var renderer = target.GetComponent<SkinnedMeshRenderer>();
            return renderer != null && target.childCount == 0 && renderer.bones.Any(bone => bone != null);
        }

        /// <summary>
        /// Mirrors each object that has an avatar root (and is not that root) across the root's left/right axis, as part of
        /// the current undo group. Returns the objects moved; the rest are left as they are.
        /// </summary>
        internal static List<Transform> Mirror(IEnumerable<Transform> objects)
        {
            var moved = new List<Transform>();
            foreach (Transform target in objects)
            {
                Transform root = target != null ? AvatarRoot.Of(target) : null;
                if (root == null || root == target) continue;
                // RecordObject misses a RectTransform's anchored position.
                if (target is RectTransform) Undo.RegisterCompleteObjectUndo(target, UndoName);
                else Undo.RecordObject(target, UndoName);
                // Reflected in the plane through the root with the normal root.right, so an uneven scale above the root doesn't matter.
                Vector3 normal = root.right;
                Vector3 position = target.position - 2f * Vector3.Dot(target.position - root.position, normal) * normal;
                // The rotation in the root's space, reflected across its left/right plane: x stays, y and z change sign.
                Quaternion rotation = Quaternion.Inverse(root.rotation) * target.rotation;
                rotation = new Quaternion(rotation.x, -rotation.y, -rotation.z, rotation.w);
                target.SetPositionAndRotation(position, root.rotation * rotation);
                moved.Add(target);
            }
            return moved;
        }

        /// <summary>
        /// The bone on the other side for an object under a left or right humanoid bone (its nearest such parent): Right Hand
        /// for one under Left Hand. Null when the avatar is not humanoid, the object is under no sided bone, or the other side
        /// has no bone.
        /// </summary>
        internal static Transform MirroredBone(Transform target)
        {
            Transform root = AvatarRoot.Of(target);
            Animator animator = root != null ? root.GetComponent<Animator>() : null;
            Dictionary<Transform, HumanBodyBones> bones = Bones(animator);
            for (Transform each = target.parent; each != null && each != root; each = each.parent)
            {
                if (!bones.TryGetValue(each, out HumanBodyBones bone)) continue;
                string name = bone.ToString();
                string other = name.StartsWith("Left", StringComparison.Ordinal) ? "Right" + name.Substring(4)
                    : name.StartsWith("Right", StringComparison.Ordinal) ? "Left" + name.Substring(5) : null;
                if (other == null) continue;
                return animator.GetBoneTransform((HumanBodyBones)Enum.Parse(typeof(HumanBodyBones), other));
            }
            return null;
        }

        /// <summary>Moves the object under the bone, keeping its global position, rotation and scale. False when it is inside a
        /// prefab instance (unpack it first with AttachTo.Unpack).</summary>
        internal static bool MoveUnder(Transform target, Transform bone)
        {
            if (target.parent == bone) return true;
            if (AttachTo.NeedsUnpack(target)) return false;
            Undo.SetTransformParent(target, bone, UndoName);
            return true;
        }
    }
}

// ============================================================================
// GLOSSARY: InvertGlobalPosition
//   UndoName                 "Invert Global Position": the undo step and the dialogs' title.
//   Targets(selection, leftOut)  What to mirror: the selection's scene objects, top level only, without avatar roots, objects
//                            outside an avatar, skinned meshes without children (IsOnlySkinnedMesh) and humanoid bones or
//                            objects with one below them (HoldsBone); leftOut names those.
//   Bones(animator)          Each humanoid bone's Transform; empty when not humanoid.
//   Mirror(objects)          Position reflected in the plane through the avatar root with the normal root.right; rotation reflected the
//                            same way (in the root's space, x kept, y and z negated). Objects without a root, or the root itself,
//                            are skipped. Records undo; the caller groups it.
//   MirroredBone(target)     The nearest Left/Right humanoid bone above the object, swapped to the other side (humanoid only).
//                            Reads only the avatar root's own Animator.
//   MoveUnder(target, bone)  Undo.SetTransformParent keeping the global pose; false inside a prefab instance (AttachTo.NeedsUnpack).
// ============================================================================
