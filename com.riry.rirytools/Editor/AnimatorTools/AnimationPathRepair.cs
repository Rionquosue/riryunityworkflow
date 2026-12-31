using System;
using System.Collections.Generic;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Animator Tools > Animation Path Repair: finds animation binding paths that no longer reach an object on the avatar
    /// (AnimationPathRepairScan), suggests the closest existing object, and moves the bindings there
    /// (AnimationPathRepairApply). Window: Editor/UI/AnimatorTools/AnimationPathRepairWindow.cs.
    /// </summary>
    internal static class AnimationPathRepair
    {
        internal const string Title = "Animation Path Repair";
        internal const string UndoName = "Repair animation paths";

        /// <summary>Where a controller's paths start, the way the tool that merges it reads them.</summary>
        internal sealed class Root
        {
            internal string Label = "";
            internal Transform Avatar;
            // Where relative paths start: the avatar (descriptor layers, chosen clips, MA Absolute), the Full Controller's
            // object or Root object override (VRCFury), or MA's relative path root.
            internal Transform Owner;
            // The VRCFury component, for its Path Rewrite Rules; null for the others.
            internal Component Source;
            // VRCFury: a path not found from Owner is tried from each parent up to the avatar; "/" in front starts at the avatar.
            internal bool Vrcfury;
            // VRCFury's Root bindings always apply to avatar: an empty path is the avatar.
            internal bool RootBindingsApplyToAvatar;
            // VRCFury's Path Rewrite Rules, applied before the path is looked up: null when a rule deletes the binding.
            internal Func<string, string> Rewrite;
        }

        /// <summary>One path that reaches nothing, with the clips that use it and where to move it.</summary>
        internal sealed class Broken
        {
            internal string Path = "";
            internal Root Root;
            internal readonly List<AnimationClip> Clips = new List<AnimationClip>();
            // Every root of each of those clips, to look the path up again before it is moved.
            internal readonly Dictionary<AnimationClip, List<Root>> Roots = new Dictionary<AnimationClip, List<Root>>();
            // The component types its bindings animate (GameObject for m_IsActive).
            internal readonly HashSet<Type> Types = new HashSet<Type>();
            // Set when the path reaches an object, but without these animated components ("Skinned Mesh Renderer").
            internal string Missing;
            // Closest existing objects, best first.
            internal readonly List<Transform> Suggestions = new List<Transform>();
            // Where Repair moves it (set by the window); null leaves it as it is.
            internal Transform Chosen;
        }

        internal sealed class Result
        {
            internal readonly List<Broken> Broken = new List<Broken>();
            internal int Clips;
            // Clips that can't be changed, not checked, with the reason (ReadOnlyAsset.Reason).
            internal readonly Dictionary<AnimationClip, string> ReadOnly = new Dictionary<AnimationClip, string>();
        }
    }
}

// ============================================================================
// GLOSSARY: Animation Path Repair
// Scan in AnimationPathRepairScan.cs, repair in AnimationPathRepairApply.cs, window in Editor/UI/AnimatorTools/AnimationPathRepairWindow.cs.
// ============================================================================
//
// AnimationPathRepair (this file)
//   Title / UndoName         "Animation Path Repair" (menus, window, log) / "Repair animation paths" (the Undo entry).
//   Root                     Where a controller's paths start: Avatar, Owner, Vrcfury (search up from Owner to Avatar; "/"
//                            starts at Avatar), Source (the VRCFury component), RootBindingsApplyToAvatar, Rewrite (VRCFury's Path Rewrite Rules; null deletes).
//   Broken                   Path, Root, Clips, Roots (all roots per clip), Types (animated component types), Missing (what the object there lacks), Suggestions (best first), Chosen.
//   Result                   Broken, Clips (checked), ReadOnly (clips that can't be changed and why, not checked).
// ============================================================================
