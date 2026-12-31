using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// The avatar an object belongs to: the nearest parent (or the object) with a VRC Avatar Descriptor, else the nearest
    /// with an Animator. Used by Invert Global Position, Find scripts that reference this, Menu Tools, Avatar Migration,
    /// Animation Path Repair and PhysBone and Contact Overview.
    /// </summary>
    internal static class AvatarRoot
    {
        // Found by name so this assembly works without the VRChat SDK.
        internal const string DescriptorType = "VRC.SDK3.Avatars.Components.VRCAvatarDescriptor";

        /// <summary>The avatar root of target, or null when there is neither a descriptor nor an Animator above it.</summary>
        internal static Transform Of(Transform target)
        {
            for (Transform each = target; each != null; each = each.parent)
            {
                foreach (Component component in each.GetComponents<Component>())
                {
                    if (component != null && component.GetType().FullName == DescriptorType) return each;
                }
            }
            Animator animator = target.GetComponentInParent<Animator>(true);
            return animator != null ? animator.transform : null;
        }
    }
}

// ============================================================================
// GLOSSARY: AvatarRoot
//   DescriptorType           VRCAvatarDescriptor's full name, matched by name.
//   Of(target)               Nearest parent (or itself) with a VRC Avatar Descriptor, else the nearest with an Animator.
// ============================================================================
