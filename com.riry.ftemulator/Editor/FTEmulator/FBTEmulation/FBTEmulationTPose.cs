using System.Collections.Generic;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// The avatar's own T pose: the rest pose its Humanoid rig was configured in (the skeleton saved in its Avatar asset),
    /// worked out for every human bone in avatar-root space without moving anything in the scene.
    /// </summary>
    internal static class FBTEmulationTPose
    {
        /// <summary>Each human bone's T-pose position and rotation in avatar-root space. False with the problem.</summary>
        internal static bool TryGet(Animator animator, out Dictionary<HumanBodyBones, Pose> poses, out string problem)
        {
            poses = new Dictionary<HumanBodyBones, Pose>();
            problem = null;
            SkeletonBone[] skeleton = animator.avatar.humanDescription.skeleton;
            if (skeleton == null || skeleton.Length == 0)
            {
                problem = "The avatar's rig has no saved T pose (its Avatar asset has no skeleton).";
                return false;
            }
            var rest = new Dictionary<string, SkeletonBone>();
            foreach (SkeletonBone bone in skeleton)
                if (!string.IsNullOrEmpty(bone.name) && !rest.ContainsKey(bone.name)) rest.Add(bone.name, bone);
            Transform root = animator.transform;
            for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
            {
                Transform transform = animator.GetBoneTransform((HumanBodyBones)i);
                if (transform == null) continue;
                if (!rest.ContainsKey(transform.name))
                {
                    problem = "The avatar's rig has no saved T pose for " + transform.name + ".";
                    return false;
                }
                // Down from the root: each parent's rest pose where the rig has one, else its pose in the scene.
                var chain = new List<Transform>();
                for (Transform at = transform; at != null && at != root; at = at.parent) chain.Add(at);
                Vector3 position = Vector3.zero;
                Quaternion rotation = Quaternion.identity;
                Vector3 scale = Vector3.one;
                for (int c = chain.Count - 1; c >= 0; c--)
                {
                    Transform link = chain[c];
                    Vector3 localPosition = link.localPosition;
                    Quaternion localRotation = link.localRotation;
                    Vector3 localScale = link.localScale;
                    if (rest.TryGetValue(link.name, out SkeletonBone saved))
                    {
                        localPosition = saved.position;
                        localRotation = saved.rotation;
                        localScale = saved.scale;
                    }
                    position += rotation * Vector3.Scale(scale, localPosition);
                    rotation *= localRotation;
                    scale = Vector3.Scale(scale, localScale);
                }
                poses[(HumanBodyBones)i] = new Pose(position, rotation);
            }
            return true;
        }
    }
}

// ============================================================================
// GLOSSARY: FBT emulation T pose
// ============================================================================
//
// FBTEmulationTPose (this file)
//   TryGet(animator, out poses, out problem)  Every human bone's pose in avatar-root space, chaining from the root each
//                            transform's rest pose in animator.avatar.humanDescription.skeleton (matched by name), or its
//                            scene pose when the rig has none for it. A human bone missing from the skeleton is a problem.
