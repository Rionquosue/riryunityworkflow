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
        // The most names a dialog lists before "and n more".
        internal const int DialogNames = 10;

        /// <summary>One name per line, at most DialogNames, so a dialog never grows taller than the screen.</summary>
        internal static string Names(IEnumerable<string> names)
        {
            List<string> all = names.ToList();
            string shown = string.Join("\n", all.Take(DialogNames));
            return all.Count > DialogNames ? shown + "\nand " + (all.Count - DialogNames) + " more" : shown;
        }

        /// <summary>
        /// Asks question (the dialog adds that global values stay); false on No. On Yes, objects in targets that need an
        /// unpack are unpacked (Unpack) or taken out of targets (Skip these, which leaves them skipEffect where they are).
        /// </summary>
        internal static bool Ask(string question, List<Transform> targets, string skipEffect)
        {
            if (!EditorUtility.DisplayDialog("Move in hierarchy?",
                    question + "\n\nTheir global position, rotation and scale stay the same; their local values change. " +
                    "A rotated object can be distorted under an unevenly scaled bone.", "Yes", "No"))
                return false;
            List<Transform> locked = targets.Where(AttachTo.NeedsUnpack).ToList();
            if (locked.Count == 0) return true;
            var stage = UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage();
            bool losesBase = stage != null && locked.Any(target =>
                PrefabUtility.GetOutermostPrefabInstanceRoot(target.gameObject) == stage.prefabContentsRoot);
            bool unpack = EditorUtility.DisplayDialog("Unpack prefabs?",
                "Moving these in the hierarchy unpacks the prefab they are part of:\n\n" +
                Names(locked.Select(each => each.name + " (in " + PrefabUtility.GetOutermostPrefabInstanceRoot(each.gameObject).name + ")")) +
                (losesBase ? "\n\nUnpacking this variant removes its base prefab from the prefab file. Auto Save may save this immediately." : "") +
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
//   DialogNames              10: names a dialog lists before "and n more".
//   Names(names)             One per line, at most DialogNames.
//   Ask(question, targets, skipEffect)  "Move in hierarchy?" (Yes / No), then "Unpack prefabs?" (Unpack / Skip these) for
//                            targets inside a prefab instance (AttachTo.NeedsUnpack); Unpack runs AttachTo.Unpack, Skip
//                            removes them from targets. False on No.
// ============================================================================
