using System;
using System.Collections.Generic;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>What poses the avatar's bones toward the bound targets each frame (world space): Final IK's VRIK, or RiryTools' own solver.</summary>
    internal interface IFBTEmulationSolver : IDisposable
    {
        string Name { get; }

        void Solve(Dictionary<HumanBodyBones, Pose> targets);
    }

    /// <summary>
    /// RiryTools' own solver, used when Final IK is not installed (the Final IK Stub has no solver). After the frame's
    /// animation: the hips moved (and turned) to their target, or carried so the head lands on its target; the chest
    /// turned toward its target, or the upper body toward the head target; the head, hands and feet set to their targets;
    /// arms and legs bent with two-bone IK, elbows and knees toward their own trackers when bound, else toward where the
    /// animation had them.
    /// </summary>
    internal sealed class FBTEmulationSolver : IFBTEmulationSolver
    {
        private readonly Animator animator;

        internal FBTEmulationSolver(Animator animator)
        {
            this.animator = animator;
        }

        public string Name
        {
            get { return "RiryTools solver"; }
        }

        public void Dispose()
        {
        }

        public void Solve(Dictionary<HumanBodyBones, Pose> targets)
        {
            if (animator == null) return;
            Transform hips = Bone(HumanBodyBones.Hips);
            Transform head = Bone(HumanBodyBones.Head);
            if (hips == null) return;
            bool hasHead = targets.TryGetValue(HumanBodyBones.Head, out Pose headTarget) && head != null;

            if (targets.TryGetValue(HumanBodyBones.Hips, out Pose hipsTarget))
            {
                hips.SetPositionAndRotation(hipsTarget.position, hipsTarget.rotation);
            }
            else if (hasHead)
            {
                // Turned by the head's heading, then carried so the head lands on its target.
                float turn = Heading(headTarget.rotation) - Heading(head.rotation);
                hips.rotation = Quaternion.Euler(0f, turn, 0f) * hips.rotation;
                hips.position += headTarget.position - head.position;
            }

            Transform chest = Bone(HumanBodyBones.UpperChest) ?? Bone(HumanBodyBones.Chest) ?? Bone(HumanBodyBones.Spine);
            Transform spine = Bone(HumanBodyBones.Spine);
            if (targets.TryGetValue(HumanBodyBones.Chest, out Pose chestTarget) && chest != null)
            {
                if (spine != null && spine != chest) Aim(spine, chest.position, chestTarget.position);
                chest.rotation = chestTarget.rotation;
            }
            if (hasHead)
            {
                // The upper body leans so the head comes as close to its target as it can, half at the spine, half at the chest.
                if (spine != null && spine != chest) Aim(spine, head.position, Vector3.Lerp(head.position, headTarget.position, 0.5f));
                if (chest != null) Aim(chest, head.position, headTarget.position);
                head.rotation = headTarget.rotation;
            }

            Limb(targets, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
            Limb(targets, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
            Limb(targets, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot);
            Limb(targets, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot);
        }

        private Transform Bone(HumanBodyBones bone)
        {
            Transform found = animator.GetBoneTransform(bone);
            return found != null ? found : null;
        }

        private static float Heading(Quaternion rotation)
        {
            Vector3 forward = rotation * Vector3.forward;
            return Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
        }

        // Turns bone so the point it carries (from) moves toward to.
        private static void Aim(Transform bone, Vector3 from, Vector3 to)
        {
            Vector3 a = from - bone.position, b = to - bone.position;
            if (a.sqrMagnitude < 1e-8f || b.sqrMagnitude < 1e-8f) return;
            bone.rotation = Quaternion.FromToRotation(a, b) * bone.rotation;
        }

        // Two-bone IK for one limb: the end bone's target places it and sets its rotation; the middle bone's target (an
        // elbow or knee tracker) or the upper bone's sets which way the joint bends.
        private void Limb(Dictionary<HumanBodyBones, Pose> targets, HumanBodyBones upper, HumanBodyBones middle, HumanBodyBones end)
        {
            Transform a = Bone(upper), b = Bone(middle), c = Bone(end);
            if (a == null || b == null || c == null) return;
            bool hasEnd = targets.TryGetValue(end, out Pose endTarget);
            Vector3 hint = targets.TryGetValue(middle, out Pose middleTarget) ? middleTarget.position
                : targets.TryGetValue(upper, out Pose upperTarget) ? upperTarget.position : b.position;
            if (!hasEnd)
            {
                // Only a joint tracker: the limb swings toward it.
                if (hint != b.position) Aim(a, b.position, hint);
                return;
            }
            float upperLength = Vector3.Distance(a.position, b.position);
            float lowerLength = Vector3.Distance(b.position, c.position);
            if (upperLength < 1e-4f || lowerLength < 1e-4f) return;
            Vector3 toTarget = endTarget.position - a.position;
            float distance = Mathf.Clamp(toTarget.magnitude, Mathf.Abs(upperLength - lowerLength) + 1e-4f, upperLength + lowerLength - 1e-4f);
            Vector3 direction = toTarget.sqrMagnitude > 1e-8f ? toTarget.normalized : (b.position - a.position).normalized;
            Vector3 toHint = hint - a.position;
            Vector3 bend = toHint - Vector3.Dot(toHint, direction) * direction;
            if (bend.sqrMagnitude < 1e-8f)
            {
                Vector3 current = b.position - a.position;
                bend = current - Vector3.Dot(current, direction) * direction;
            }
            if (bend.sqrMagnitude < 1e-8f) bend = Vector3.Cross(direction, Vector3.right);
            bend.Normalize();
            float cos = Mathf.Clamp((upperLength * upperLength + distance * distance - lowerLength * lowerLength) / (2f * upperLength * distance), -1f, 1f);
            float sin = Mathf.Sqrt(1f - cos * cos);
            Vector3 joint = a.position + direction * (upperLength * cos) + bend * (upperLength * sin);
            Aim(a, b.position, joint);
            Aim(b, c.position, a.position + direction * distance);
            c.rotation = endTarget.rotation;
        }
    }
}

// ============================================================================
// GLOSSARY: FBT emulation solver
// ============================================================================
//
// IFBTEmulationSolver (this file)  Name; Solve(targets): world-space poses per HumanBodyBones, after the frame's
//                            animation; Dispose.
// FBTEmulationSolver (this file)  RiryTools' own solver, used without Final IK.
//   Solve(targets)           Hips: their target, else turned by the head's heading and carried so the head lands on its
//                            target. Chest: Spine aimed at the chest target, chest rotation set. Head: Spine aimed half way,
//                            the chest the rest, head rotation set. Then Limb for both arms and legs.
//   Limb(targets, upper, middle, end)  Two-bone IK: the end's target places and turns it; the bend points toward the middle
//                            bone's target (an elbow or knee tracker), else the upper bone's, else where the animation had
//                            the joint. A joint target alone swings the limb toward it.
