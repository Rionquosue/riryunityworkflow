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
        /// what that tool can reach (outside the avatar, or outside Modular Avatar's relative root).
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
                if (underOwner && root.Rewrite == null) return AnimationUtility.CalculateTransformPath(target, root.Owner);
                return "/" + AnimationUtility.CalculateTransformPath(target, root.Avatar);
            }
            return underOwner ? AnimationUtility.CalculateTransformPath(target, root.Owner) : null;
        }

        /// <summary>
        /// Moves the bindings of every row with a chosen object that its tool can reach; one Undo group. Returns each change
        /// as "clip: old -> new" for the log; paths is how many rows were moved, clips the clips changed, which are saved.
        /// </summary>
        internal static List<string> Repair(IEnumerable<AnimationPathRepair.Broken> rows, out int paths, out List<AnimationClip> clips)
        {
            var changes = new List<string>();
            var movedRows = new HashSet<AnimationPathRepair.Broken>();
            var movedClips = new HashSet<AnimationClip>();
            paths = 0;
            clips = new List<AnimationClip>();
            List<AnimationPathRepair.Broken> chosen = rows.Where(r => PathTo(r.Root, r.Chosen) != null).ToList();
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
//                            null outside it, or outside the avatar.
//   Repair(rows, out paths, out clips)  Rows whose Chosen has a PathTo; one Undo group (Undo.RecordObjects on their clips); each clip's
//                            bindings on the row's path moved (AnimationBindingPaths.Rewrite), also ones that resolve; a binding already
//                            at the new path is replaced. Returns the changes for the log and how many paths and which clips (saved) they are.
// ============================================================================
