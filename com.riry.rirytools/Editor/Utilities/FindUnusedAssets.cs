using System.Collections.Generic;
using System.Linq;
using UnityEditor.Animations;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Find Unused Assets: the files in a folder (recursively) that no saved asset references by GUID (Project Settings aren't
    /// seen), plus the clips
    /// of that folder's animator controllers that only sit in states nothing transitions to. The scan is FindUnusedAssetsScan,
    /// the move, trash and controller edits FindUnusedAssetsApply; this holds their names and result.
    /// </summary>
    internal static class FindUnusedAssets
    {
        internal const string Title = "Find Unused Assets";
        internal const string AssetsRoot = "Assets/";
        // Under AssetsRoot.
        internal const string DefaultTarget = "unused/";
        internal const string UndoName = "Find Unused Assets";

        internal sealed class Result
        {
            internal string Folder;
            // The GUIDs of Unused, in its order: another file at the same path is another file.
            internal readonly List<string> Guids = new List<string>();
            // Asset paths, sorted.
            internal readonly List<string> Unused = new List<string>();
            // Clip path to the controllers where it only sits in unreached states.
            internal readonly Dictionary<string, List<AnimatorController>> UnreachedIn = new Dictionary<string, List<AnimatorController>>();
            // The listed clips each of those states holds.
            internal readonly Dictionary<AnimatorState, HashSet<string>> ClipsOf = new Dictionary<AnimatorState, HashSet<string>>();
            // The unreached states taken out before the clips go.
            internal readonly Dictionary<AnimatorController, List<AnimatorState>> StatesToRemove = new Dictionary<AnimatorController, List<AnimatorState>>();

            /// <summary>Whether both list the same files and would remove the same states.</summary>
            internal bool SameAs(Result other)
            {
                return Guids.SequenceEqual(other.Guids) &&
                    new HashSet<AnimatorState>(StatesToRemove.Values.SelectMany(states => states)).SetEquals(other.StatesToRemove.Values.SelectMany(states => states));
            }
        }
    }
}

// ============================================================================
// GLOSSARY: FindUnusedAssets
//   Title / UndoName         "Find Unused Assets": the menu entry, popup title and Undo group of the controller edits.
//   AssetsRoot / DefaultTarget  "Assets/" (hidden in the Move to field) / "unused/".
//   Result                   Folder, Unused (asset paths) and their Guids, SameAs (the same files and states), UnreachedIn (clip path to controllers where it only sits in
//                            unreached states), StatesToRemove (per controller), ClipsOf
//                            (the listed clips each of those states holds).
// ============================================================================
