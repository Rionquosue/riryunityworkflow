using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>The bone chain between a start and an end, for Train and Bezier: a warning when it is not one chain, else "n bones: a > b".</summary>
    internal static class ConstraintChainSummary
    {
        /// <summary>Fills bones from start to end and shows the summary; false (with the warning shown) when there is no chain.</summary>
        internal static bool Draw(Transform start, Transform end, List<Transform> bones)
        {
            string error;
            if (!ConstraintToolChains.TryCollectChain(start, end, bones, out error))
            {
                EditorGUILayout.HelpBox(error, MessageType.Warning);
                return false;
            }
            var names = new StringBuilder();
            for (int i = 0; i < bones.Count; i++)
            {
                if (i > 0) names.Append(" > ");
                names.Append(bones[i].name);
            }
            EditorGUILayout.LabelField(bones.Count + " bones: " + names, EditorStyles.wordWrappedMiniLabel);
            return true;
        }
    }
}

// ============================================================================
// GLOSSARY: ConstraintChainSummary
//   Draw(start, end, bones)  ConstraintToolChains.TryCollectChain; its error as a warning, or the bone count and names.
// ============================================================================
