using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// The "Move in hierarchy?" question and, on Yes, the "Unpack prefabs?" warning for objects inside a prefab instance.
    /// Shared by Attach To and Invert Global Position.
    /// </summary>
    internal static class PrefabReparentPrompt
    {
        /// <summary>
        /// Asks question (the dialog adds that global values stay); false on No. On Yes, objects in targets that need an
        /// unpack are unpacked (Unpack) or taken out of targets (Skip these, which leaves them skipEffect where they are).
        /// list formats the names a dialog shows.
        /// </summary>
        internal static bool Ask(string question, List<Transform> targets, string skipEffect, Func<IEnumerable<string>, string> list)
        {
            if (!EditorUtility.DisplayDialog("Move in hierarchy?",
                    question + "\n\nTheir global position, rotation and scale stay the same; their local values change. " +
                    "A rotated object can be distorted under an unevenly scaled bone.", "Yes", "No"))
                return false;
            List<Transform> locked = targets.Where(AttachTo.NeedsUnpack).ToList();
            if (locked.Count == 0) return true;
            bool unpack = EditorUtility.DisplayDialog("Unpack prefabs?",
                "Moving these in the hierarchy unpacks the prefab they are part of:\n\n" +
                list(locked.Select(each => each.name + " (in " + PrefabUtility.GetOutermostPrefabInstanceRoot(each.gameObject).name + ")")) +
                "\n\nSkip these leaves them " + skipEffect + " where they are.", "Unpack", "Skip these");
            if (unpack)
            {
                foreach (Transform target in locked) AttachTo.Unpack(target);
            }
            else targets.RemoveAll(locked.Contains);
            return true;
        }
    }
}

// ============================================================================
// GLOSSARY: PrefabReparentPrompt
//   Ask(question, targets, skipEffect, list)  "Move in hierarchy?" (Yes / No), then "Unpack prefabs?" (Unpack / Skip these) for
//                            targets inside a prefab instance (AttachTo.NeedsUnpack); Unpack runs AttachTo.Unpack, Skip
//                            removes them from targets. False on No.
// ============================================================================
