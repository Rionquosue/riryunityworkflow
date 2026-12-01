using System;
using System.Collections.Generic;
using UnityEditor;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// A VRCFury component's features, read through SerializedObject so this assembly works without VRCFury. Used by
    /// Menu Tools, Find and Replace and Animation Path Repair.
    /// </summary>
    internal static class VrcfuryFeatures
    {
        // VRCFury's component, found by name.
        internal const string ComponentType = "VF.Model.VRCFury";

        /// <summary>A VRCFury component's features: its content, and the older config.features list.</summary>
        internal static IEnumerable<SerializedProperty> Of(SerializedObject serialized)
        {
            SerializedProperty content = serialized.FindProperty("content");
            if (content != null && !string.IsNullOrEmpty(content.managedReferenceFullTypename)) yield return content.Copy();
            SerializedProperty list = serialized.FindProperty("config.features");
            if (list == null || !list.isArray) yield break;
            for (int i = 0; i < list.arraySize; i++)
            {
                SerializedProperty element = list.GetArrayElementAtIndex(i);
                if (!string.IsNullOrEmpty(element.managedReferenceFullTypename)) yield return element.Copy();
            }
        }

        /// <summary>The feature's class name ("Toggle") from "assembly VF.Model.Feature.Toggle".</summary>
        internal static string Name(SerializedProperty feature)
        {
            string full = feature.managedReferenceFullTypename ?? "";
            int dot = full.LastIndexOf('.');
            int space = full.LastIndexOf(' ');
            return full.Substring(Math.Max(dot, space) + 1);
        }
    }
}

// ============================================================================
// GLOSSARY: VRCFury features
// ============================================================================
//
// VrcfuryFeatures (this file)
//   ComponentType            "VF.Model.VRCFury".
//   Of(serialized)           The component's content feature, then each config.features element (older components).
//   Name(feature)            The feature class's short name, from managedReferenceFullTypename.
// ============================================================================
