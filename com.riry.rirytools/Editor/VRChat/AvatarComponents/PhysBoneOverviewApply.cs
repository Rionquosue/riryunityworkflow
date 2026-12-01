using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>PhysBone and Contact Overview's removal: empty and duplicate entries in PhysBones' collider lists, as one Undo step.</summary>
    internal static class PhysBoneOverviewApply
    {
        /// <summary>
        /// Removes every empty collider entry, and every entry that repeats a collider earlier in the same list, from the
        /// given PhysBones; the first entry of each collider stays. One Undo group. Returns how many entries were removed.
        /// </summary>
        internal static int RemoveFlagged(IEnumerable<PhysBoneOverview.Bone> bones)
        {
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(PhysBoneOverview.UndoName);
            int removed = 0;
            foreach (PhysBoneOverview.Bone bone in bones)
            {
                if (bone.Component == null || bone.Empty + bone.Duplicates == 0) continue;
                // Through SerializedObject, so a prefab instance records the change as an override.
                var serialized = new SerializedObject(bone.Component);
                SerializedProperty list = serialized.FindProperty("colliders");
                if (list == null || !list.isArray) continue;
                var seen = new HashSet<Object>();
                for (int i = 0; i < list.arraySize;)
                {
                    SerializedProperty entry = list.GetArrayElementAtIndex(i);
                    Object collider = entry.objectReferenceValue;
                    if (collider != null && seen.Add(collider))
                    {
                        i++;
                        continue;
                    }
                    entry.objectReferenceValue = null;
                    list.DeleteArrayElementAtIndex(i);
                    removed++;
                }
                serialized.ApplyModifiedProperties();
            }
            Undo.CollapseUndoOperations(group);
            return removed;
        }
    }
}

// ============================================================================
// GLOSSARY: PhysBone and Contact Overview removal
// ============================================================================
//
// PhysBoneOverviewApply (this file)
//   RemoveFlagged(bones)     One Undo group: each PhysBone's "colliders" list through SerializedObject (prefab instances keep
//                            the change as an override); empty entries and later repeats of a collider removed, the first kept.
//                            Returns how many entries were removed.
// ============================================================================
