using System.Collections.Generic;
using System.Linq;
using UnityEditor.Animations;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>Controller Cleaner's controllers to scan: those the open scenes use, or every one in the project's Assets.</summary>
    internal static class ControllerCleanerSources
    {
        /// <summary>
        /// Every animator controller a component in the open scenes references (Animators, avatar layers, VRCFury, Modular
        /// Avatar and any other), with an override controller's base, each once. Controllers in packages are left out.
        /// </summary>
        internal static List<AnimatorController> InOpenScenes()
        {
            return ReferencedAssets.InOpenScenes(Base);
        }

        /// <summary>The controller itself, or an override controller's base; null for anything else.</summary>
        internal static AnimatorController Base(Object value)
        {
            for (int depth = 0; value is AnimatorOverrideController overrides && depth < 16; depth++) value = overrides.runtimeAnimatorController;
            return value as AnimatorController;
        }

        /// <summary>
        /// The controllers of a selected object: the one of the Animator on it or its nearest parent with one, else those in
        /// its avatar's layers.
        /// </summary>
        internal static List<AnimatorController> Of(GameObject selected)
        {
            var found = new List<AnimatorController>();
            if (selected == null) return found;
            Animator animator = selected.GetComponentInParent<Animator>(true);
            AnimatorController own = animator != null ? Base(animator.runtimeAnimatorController) : null;
            if (own != null) found.Add(own);
            Transform avatar = own == null ? AvatarRoot.Of(selected.transform) : null;
            System.Type type = avatar != null ? RiryToolsTypes.Named(AvatarRoot.DescriptorType) : null;
            Component descriptor = type != null ? avatar.GetComponent(type) : null;
            if (descriptor != null) found.AddRange(ReferencedAssets.Of(descriptor, Base).Distinct());
            return found;
        }

        /// <summary>Every animator controller in Assets, also several in one file.</summary>
        internal static List<AnimatorController> InProject()
        {
            return ReferencedAssets.InProject<AnimatorController>("t:AnimatorController");
        }
    }
}

// ============================================================================
// GLOSSARY: Controller Cleaner sources (window: Editor/UI/AnimatorTools/ControllerCleanerWindow.cs)
// ============================================================================
//
// ControllerCleanerSources (this file)
//   InOpenScenes()           The controllers components in the open scenes reference, an override controller's base included.
//   Base(value)              A controller, or an override controller's base.
//   Of(selected)             The controller of the Animator on the object or above it, else those in its avatar's layers.
//   InProject()              Every animator controller in Assets, also several in one file.
