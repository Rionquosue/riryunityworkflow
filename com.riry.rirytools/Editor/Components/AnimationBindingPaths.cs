using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// An animation clip's binding paths: listing them, and moving bindings to new paths. Used by Avatar Migration's
    /// Retarget animations and Animation Path Repair.
    /// </summary>
    internal static class AnimationBindingPaths
    {
        /// <summary>Every float and object-reference binding of the clip.</summary>
        internal static IEnumerable<EditorCurveBinding> Bindings(AnimationClip clip)
        {
            foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip)) yield return binding;
            foreach (EditorCurveBinding binding in AnimationUtility.GetObjectReferenceCurveBindings(clip)) yield return binding;
        }

        /// <summary>
        /// Moves the clip's bindings to the path newPath gives each (null or the same path leaves it as it is): the old
        /// bindings are removed and the new ones written with the same curves. Returns how many moved. The caller records Undo.
        /// </summary>
        internal static int Rewrite(AnimationClip clip, Func<EditorCurveBinding, string> newPath)
        {
            var floats = new List<KeyValuePair<EditorCurveBinding, AnimationCurve>>();
            var references = new List<KeyValuePair<EditorCurveBinding, ObjectReferenceKeyframe[]>>();
            var removeFloats = new List<EditorCurveBinding>();
            var removeReferences = new List<EditorCurveBinding>();
            foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
            {
                string rebuilt = newPath(binding);
                if (rebuilt == null || rebuilt == binding.path) continue;
                EditorCurveBinding moved = binding;
                moved.path = rebuilt;
                floats.Add(new KeyValuePair<EditorCurveBinding, AnimationCurve>(moved, AnimationUtility.GetEditorCurve(clip, binding)));
                removeFloats.Add(binding);
            }
            foreach (EditorCurveBinding binding in AnimationUtility.GetObjectReferenceCurveBindings(clip))
            {
                string rebuilt = newPath(binding);
                if (rebuilt == null || rebuilt == binding.path) continue;
                EditorCurveBinding moved = binding;
                moved.path = rebuilt;
                references.Add(new KeyValuePair<EditorCurveBinding, ObjectReferenceKeyframe[]>(moved, AnimationUtility.GetObjectReferenceCurve(clip, binding)));
                removeReferences.Add(binding);
            }
            int count = removeFloats.Count + removeReferences.Count;
            if (count == 0) return 0;
            foreach (EditorCurveBinding binding in removeFloats) AnimationUtility.SetEditorCurve(clip, binding, null);
            foreach (EditorCurveBinding binding in removeReferences) AnimationUtility.SetObjectReferenceCurve(clip, binding, null);
            foreach (KeyValuePair<EditorCurveBinding, AnimationCurve> curve in floats) AnimationUtility.SetEditorCurve(clip, curve.Key, curve.Value);
            foreach (KeyValuePair<EditorCurveBinding, ObjectReferenceKeyframe[]> curve in references)
                AnimationUtility.SetObjectReferenceCurve(clip, curve.Key, curve.Value);
            EditorUtility.SetDirty(clip);
            return count;
        }
    }
}

// ============================================================================
// GLOSSARY: animation binding paths
// ============================================================================
//
// AnimationBindingPaths (this file)
//   Bindings(clip)           Float curve bindings, then object-reference curve bindings.
//   Rewrite(clip, newPath)   Moves each binding newPath gives a different path to (null: left), removing the old binding
//                            and writing the same curve at the new path (a binding already there is replaced); SetDirty; returns how many moved. No Undo of its own.
// ============================================================================
