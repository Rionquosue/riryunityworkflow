using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.PhysBone.Components;
using VRC.SDKBase.Validation.Performance;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// General Tools > PhysBone and Contact Overview: every VRC PhysBone, PhysBone Collider and Contact on an avatar, the
    /// SDK's counts against its performance ranks (PhysBoneOverviewScan), and removing empty and duplicate entries from
    /// PhysBones' collider lists (PhysBoneOverviewApply). Window: Editor/VRChat/UI/AvatarComponents/PhysBoneOverviewWindow.cs.
    /// </summary>
    internal static class PhysBoneOverview
    {
        internal const string Title = RiryLog.PhysBoneOverview;
        internal const string UndoName = "Remove empty and duplicate collider entries";

        /// <summary>One of the SDK's counts on one platform, with its rank and the most each rank allows.</summary>
        internal sealed class Count
        {
            internal string Label = "";
            internal int Value;
            internal PerformanceRating Rating;
            // The most Excellent, Good, Medium and Poor allow, in that order.
            internal int[] Limits = new int[4];
        }

        internal sealed class Platform
        {
            internal string Name = "";
            internal readonly List<Count> Counts = new List<Count>();
        }

        internal sealed class Bone
        {
            internal VRCPhysBone Component;
            internal Transform Root;
            // As the SDK counts them: affected transforms (with end bones), colliders set, and collision checks.
            internal int Transforms;
            internal int Colliders;
            internal int CollisionChecks;
            // Collider list entries that are empty, and entries that repeat a collider already in the list.
            internal int Empty;
            internal int Duplicates;
            // Tagged EditorOnly (or under an EditorOnly object): the SDK leaves it out of the counts.
            internal bool EditorOnly;
        }

        internal sealed class Collider
        {
            internal bool Counted;
            internal VRCPhysBoneColliderBase Component;
            internal readonly List<VRCPhysBone> UsedBy = new List<VRCPhysBone>();
            internal bool EditorOnly;
        }

        internal sealed class Contact
        {
            internal bool LocalOnly;
            internal ContactBase Component;
            internal bool Receiver;
            internal string Parameter = "";
            internal bool EditorOnly;
        }

        internal sealed class Result
        {
            internal Transform Avatar;
            internal readonly List<Platform> Platforms = new List<Platform>();
            internal readonly List<Bone> Bones = new List<Bone>();
            internal readonly List<Collider> Colliders = new List<Collider>();
            internal readonly List<Contact> Contacts = new List<Contact>();

            /// <summary>Empty and duplicate collider entries over every PhysBone.</summary>
            internal int Flagged
            {
                get { return Bones.Sum(b => b.Empty + b.Duplicates); }
            }
        }
    }
}

// ============================================================================
// GLOSSARY: PhysBone and Contact Overview
// Scan in PhysBoneOverviewScan.cs, removal in PhysBoneOverviewApply.cs, window in Editor/VRChat/UI/AvatarComponents/PhysBoneOverviewWindow.cs.
// ============================================================================
//
// PhysBoneOverview (this file)
//   Title / UndoName         RiryLog.PhysBoneOverview / "Remove empty and duplicate collider entries".
//   Count                    Label, Value, Rating (the SDK's PerformanceRating), Limits (Excellent, Good, Medium, Poor).
//   Platform                 Name (PC, Quest) and its Counts.
//   Bone                     A VRC PhysBone: Root, Transforms, Colliders, CollisionChecks (as the SDK counts them), Empty and
//                            Duplicates (collider list entries), EditorOnly (left out by the SDK).
//   Collider / Contact       A PhysBone Collider and the PhysBones using it; a Contact Sender or Receiver (with its Parameter).
//   Result                   Avatar, Platforms, Bones, Colliders, Contacts; Flagged (empty and duplicate entries).
// ============================================================================
