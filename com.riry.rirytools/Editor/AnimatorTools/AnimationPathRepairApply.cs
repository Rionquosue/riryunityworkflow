using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>Animation Path Repair's repair: moves each broken path's bindings to its chosen object, as one Undo step.</summary>
    internal static class AnimationPathRepairApply
    {
        /// <summary>
        /// The path a binding needs to reach target, written the way the root's tool reads it; null when target is outside
        /// what that tool can reach (outside the avatar, outside Modular Avatar's relative root, changed by a Path Rewrite
        /// Rule, or hidden behind another object with the same path).
        /// </summary>
        internal static string PathTo(AnimationPathRepair.Root root, Transform target)
        {
            if (target == null || root.Avatar == null || root.Owner == null) return null;
            if (!(target == root.Avatar || target.IsChildOf(root.Avatar))) return null;
            bool underOwner = target == root.Owner || target.IsChildOf(root.Owner);
            if (root.Vrcfury)
            {
                // Relative to the Full Controller's object when there are no Path Rewrite Rules to change it; otherwise "/"
                // in front, which VRCFury reads from the avatar and the rules leave alone.
                // An empty path is the avatar with Root bindings always apply to avatar, so the object itself needs "/" too.
                string relative = underOwner && root.Rewrite == null ? AnimationUtility.CalculateTransformPath(target, root.Owner) : null;
                if (relative == null || relative.Length == 0 && root.RootBindingsApplyToAvatar && target != root.Avatar)
                    return Reaches("/" + AnimationUtility.CalculateTransformPath(target, root.Avatar));
                return Reaches(relative);
            }
            return underOwner ? Reaches(AnimationUtility.CalculateTransformPath(target, root.Owner)) : null;

            string Reaches(string path) => AnimationPathRepairScan.Reach(root, path, null, out _) == target ? path : null;
        }

        /// <summary>Whether Repair moves the row: its object can be reached, on another path, and has an animated component.</summary>
        internal static bool Ready(AnimationPathRepair.Broken row)
        {
            string path = PathTo(row.Root, row.Chosen);
            return path != null && path != row.Path && AnimationPathRepairScan.Useful(row.Chosen, row.Types);
        }

        /// <summary>
        /// Moves the bindings of every Ready row; one Undo group. Returns each change
        /// as "clip: old -> new" for the log; paths is how many rows were moved, clips the clips changed, which are saved.
        /// </summary>
        internal static List<string> Repair(IEnumerable<AnimationPathRepair.Broken> rows, out int paths, out List<AnimationClip> clips)
        {
            var changes = new List<string>();
            var movedRows = new HashSet<AnimationPathRepair.Broken>();
            var movedClips = new HashSet<AnimationClip>();
            paths = 0;
            clips = new List<AnimationClip>();
            List<AnimationPathRepair.Broken> chosen = rows.Where(Ready).ToList();
            if (chosen.Count == 0) return changes;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(AnimationPathRepair.UndoName);
            Undo.RecordObjects(chosen.SelectMany(r => r.Clips).Distinct().Cast<Object>().ToArray(), AnimationPathRepair.UndoName);
            foreach (AnimationPathRepair.Broken row in chosen)
            {
                string path = PathTo(row.Root, row.Chosen);
                foreach (AnimationClip clip in row.Clips)
                {
                    // Right by now (an object was renamed or added since the scan).
                    if (!AnimationBindingPaths.Bindings(clip).Any(b => b.path == row.Path && AnimationPathRepairScan.IsBroken(row.Roots[clip], b))) continue;
                    int moved = AnimationBindingPaths.Rewrite(clip, binding => binding.path == row.Path ? path : null);
                    if (moved == 0) continue;
                    movedRows.Add(row);
                    movedClips.Add(clip);
                    changes.Add(clip.name + ": " + row.Path + " -> " + path + " (" + moved + " binding(s))");
                }
            }
            Undo.CollapseUndoOperations(group);
            paths = movedRows.Count;
            clips = movedClips.ToList();
            foreach (AnimationClip clip in clips) AssetDatabase.SaveAssetIfDirty(clip);
            return changes;
        }
    }
}

// ============================================================================
// GLOSSARY: Animation Path Repair apply
// ============================================================================
//
// AnimationPathRepairApply (this file)
//   PathTo(root, target)     VRCFury: relative to the Full Controller's object when the target is under it and there are no
//                            Path Rewrite Rules, else "/" + the path from the avatar. Others: relative to the root's Owner;
//                            null outside it, outside the avatar, or when
//                            AnimationPathRepairScan.Reach doesn't get from that path to the target.
//   Ready(row)               Its Chosen has a PathTo other than the row's path, and at least one animated component.
//   Repair(rows, out paths, out clips)  Ready rows; one Undo group (Undo.RecordObjects on their clips); each clip's
//                            (skipped when its path is right by now, IsBroken)
//                            bindings on the row's path moved (AnimationBindingPaths.Rewrite), also ones that resolve; a binding already
//                            at the new path is replaced. Returns the changes for the log and how many paths and which clips (saved) they are.
// ============================================================================
