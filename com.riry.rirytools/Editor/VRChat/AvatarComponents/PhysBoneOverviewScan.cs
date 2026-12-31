using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.Contact.Components;
using VRC.SDK3.Dynamics.PhysBone.Components;
using VRC.SDKBase.Validation.Performance;
using VRC.SDKBase.Validation.Performance.Stats;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// PhysBone and Contact Overview's scan: the SDK's own performance counts (AvatarPerformance.CalculatePerformanceStats)
    /// and rank limits for PC and Quest, and each PhysBone, PhysBone Collider and Contact on the avatar. Read-only, apart from
    /// the SDK building each PhysBone's bone list, as its own scan does. In Play Mode that also replaces the stored rest pose.
    /// </summary>
    internal static class PhysBoneOverviewScan
    {
        private const string EditorOnlyTag = "EditorOnly";

        private static readonly (string Label, AvatarPerformanceCategory Category)[] Categories =
        {
            ("PhysBone components", AvatarPerformanceCategory.PhysBoneComponentCount),
            ("PhysBone affected transforms", AvatarPerformanceCategory.PhysBoneTransformCount),
            ("PhysBone colliders", AvatarPerformanceCategory.PhysBoneColliderCount),
            ("PhysBone collision checks", AvatarPerformanceCategory.PhysBoneCollisionCheckCount),
            ("Contacts", AvatarPerformanceCategory.ContactCount)
        };

        private static readonly PerformanceRating[] Ranks = { PerformanceRating.Excellent, PerformanceRating.Good, PerformanceRating.Medium, PerformanceRating.Poor };

        /// <summary>The avatar root of a selected object (AvatarRoot.Of), or null.</summary>
        internal static Transform AvatarOf(GameObject selected)
        {
            return selected != null ? AvatarRoot.Of(selected.transform) : null;
        }

        internal static PhysBoneOverview.Result Scan(Transform avatar)
        {
            if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) return null;
            var result = new PhysBoneOverview.Result { Avatar = avatar };
            // The SDK loads its rank tables on entering Play Mode; load them here too (Resources.Load, nothing else).
            AvatarPerformanceStats.Initialize();
            result.Platforms.Add(Platform("PC", avatar, false));
            result.Platforms.Add(Platform("Quest", avatar, true));
            var colliders = new Dictionary<VRCPhysBoneColliderBase, PhysBoneOverview.Collider>();
            foreach (VRCPhysBoneColliderBase collider in avatar.GetComponentsInChildren<VRCPhysBoneColliderBase>(true))
            {
                var entry = new PhysBoneOverview.Collider { Component = collider, EditorOnly = EditorOnly(collider.transform) };
                entry.Counted = collider.isGlobalCollider && !entry.EditorOnly;
                colliders[collider] = entry;
                result.Colliders.Add(entry);
            }
            foreach (VRCPhysBone physBone in avatar.GetComponentsInChildren<VRCPhysBone>(true))
            {
                PhysBoneOverview.Bone bone = Bone(physBone);
                result.Bones.Add(bone);
                foreach (VRCPhysBoneColliderBase collider in (physBone.colliders ?? new List<VRCPhysBoneColliderBase>()).Where(c => c != null).Distinct())
                {
                    if (!colliders.TryGetValue(collider, out PhysBoneOverview.Collider entry))
                    {
                        entry = new PhysBoneOverview.Collider { Component = collider, EditorOnly = EditorOnly(collider.transform) };
                        colliders.Add(collider, entry);
                        result.Colliders.Add(entry);
                    }
                    entry.UsedBy.Add(physBone);
                    entry.Counted |= !bone.EditorOnly;
                }
            }
            foreach (ContactBase contact in avatar.GetComponentsInChildren<ContactBase>(true))
            {
                var receiver = contact as VRCContactReceiver;
                result.Contacts.Add(new PhysBoneOverview.Contact
                {
                    Component = contact, Receiver = receiver != null, Parameter = receiver != null ? receiver.parameter ?? "" : "",
                    LocalOnly = contact.localOnly, EditorOnly = EditorOnly(contact.transform)
                });
            }
            return result;
        }

        // The SDK's counts for one platform, each with its rating and every rank's limit.
        private static PhysBoneOverview.Platform Platform(string name, Transform avatar, bool mobile)
        {
            var stats = new AvatarPerformanceStats(mobile);
            AvatarPerformance.CalculatePerformanceStats(avatar.name, avatar.gameObject, stats, mobile);
            var platform = new PhysBoneOverview.Platform { Name = name };
            AvatarPerformanceStats.PhysBoneStats physBones = stats.physBone.GetValueOrDefault();
            int[] values = { physBones.componentCount, physBones.transformCount, physBones.colliderCount, physBones.collisionCheckCount, stats.contactCount.GetValueOrDefault() };
            for (int i = 0; i < Categories.Length; i++)
            {
                var count = new PhysBoneOverview.Count
                {
                    Label = Categories[i].Label, Value = values[i], Rating = stats.GetPerformanceRatingForCategory(Categories[i].Category)
                };
                for (int rank = 0; rank < Ranks.Length; rank++)
                {
                    AvatarPerformanceStatsLevel level = AvatarPerformanceStats.GetStatLevelForRating(Ranks[rank], mobile);
                    count.Limits[rank] = i == 4 ? level.contactCount : Limit(level.physBone, i);
                }
                platform.Counts.Add(count);
            }
            return platform;
        }

        private static int Limit(AvatarPerformanceStats.PhysBoneStats level, int index)
        {
            switch (index)
            {
                case 0: return level.componentCount;
                case 1: return level.transformCount;
                case 2: return level.colliderCount;
                default: return level.collisionCheckCount;
            }
        }

        // One PhysBone counted the way the SDK's scanner counts it: its bones (InitTransforms), the colliders set, and a
        // check per collider for each bone that moves (one child, several children unless Multi Child Type is Ignore, or an
        // end bone when an Endpoint Position is set).
        private static PhysBoneOverview.Bone Bone(VRCPhysBone physBone)
        {
            var bone = new PhysBoneOverview.Bone
            {
                Component = physBone, Root = physBone.GetRootTransform(), EditorOnly = EditorOnly(physBone.transform)
            };
            physBone.InitTransforms(true);
            bone.Transforms = physBone.bones.Count;
            var seen = new HashSet<VRCPhysBoneColliderBase>();
            foreach (VRCPhysBoneColliderBase collider in physBone.colliders ?? new List<VRCPhysBoneColliderBase>())
            {
                if (collider == null) bone.Empty++;
                else if (!seen.Add(collider)) bone.Duplicates++;
                if (collider != null) bone.Colliders++;
            }
            if (bone.Colliders == 0) return bone;
            bool endpoint = physBone.endpointPosition != Vector3.zero;
            foreach (VRCPhysBoneBase.Bone each in physBone.bones)
            {
                if (each.childCount == 1 || (each.childCount > 1 && physBone.multiChildType != VRCPhysBoneBase.MultiChildType.Ignore) || (each.isEndBone && endpoint))
                    bone.CollisionChecks += bone.Colliders;
            }
            return bone;
        }

        private static bool EditorOnly(Transform transform)
        {
            for (Transform each = transform; each != null; each = each.parent)
            {
                if (each.CompareTag(EditorOnlyTag)) return true;
            }
            return false;
        }
    }
}

// ============================================================================
// GLOSSARY: PhysBone and Contact Overview scan
// ============================================================================
//
// PhysBoneOverviewScan (this file)
//   AvatarOf(selected)       AvatarRoot.Of the selected object.
//   Scan(avatar)             AvatarPerformanceStats.Initialize (the SDK's rank tables), Platform for PC and Quest; every
//                            VRCPhysBoneColliderBase, VRCPhysBone (Bone; the colliders it uses get it in UsedBy) and ContactBase
//                            (receivers with their parameter) under the avatar, inactive ones included.
//   Platform(name, avatar, mobile)  AvatarPerformance.CalculatePerformanceStats; per category (Categories) the value,
//                            GetPerformanceRatingForCategory, and GetStatLevelForRating's limit for each rank (Ranks).
//   Bone(physBone)           InitTransforms(true) and bones.Count; colliders set (empty and repeated entries counted apart);
//                            collision checks as the SDK's scanner: per collider, each bone with one child, several children
//                            unless Multi Child Type is Ignore, or an end bone with an Endpoint Position.
//   EditorOnly(transform)    The object or a parent is tagged EditorOnly.
// ============================================================================
