using System.Collections.Generic;
using UnityEditor;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// The object reference fields of a serialized object, and the test for a reference to an object that is gone. Shared by
    /// GUID Tools, Find Null References, Find scripts that reference this, Material Cleaner, the referenced-asset sources and
    /// Avatar Migration; each keeps its own exclusions and decisions.
    /// </summary>
    internal static class SerializedReferences
    {
        /// <summary>The script link only.</summary>
        internal static readonly string[] Script = { "m_Script" };

        /// <summary>Links every component has to its script, object and prefab, not data the user set.</summary>
        internal static readonly string[] ObjectLinks = { "m_Script", "m_GameObject", "m_PrefabInstance", "m_PrefabAsset", "m_CorrespondingSourceObject" };

        /// <summary>
        /// Every property, all depths. [SerializeReference] data is entered once per object: data that points back at itself
        /// would otherwise go round for ever. The same iterator is returned each time, moved on (Copy() to keep one).
        /// </summary>
        internal static IEnumerable<SerializedProperty> Walk(SerializedObject serialized)
        {
            var entered = new HashSet<long>();
            SerializedProperty property = serialized.GetIterator();
            bool enter = true;
            while (property.Next(enter))
            {
                enter = property.propertyType != SerializedPropertyType.ManagedReference || entered.Add(property.managedReferenceId);
                yield return property;
            }
        }

        /// <summary>
        /// Each object reference property, all depths, skipping those whose name is in skip. The same iterator is returned
        /// each time, moved on: use it inside the loop (Copy() to keep one).
        /// </summary>
        internal static IEnumerable<SerializedProperty> Each(SerializedObject serialized, ICollection<string> skip = null)
        {
            foreach (SerializedProperty property in Walk(serialized))
            {
                if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                if (skip != null && skip.Contains(property.name)) continue;
                yield return property;
            }
        }

        /// <summary>A reference Unity can't load but still holds (the Inspector's "Missing"): it keeps an instance ID, no object.</summary>
        internal static bool IsMissing(SerializedProperty property)
        {
            return property.objectReferenceValue == null && property.objectReferenceInstanceIDValue != 0;
        }
    }
}

// ============================================================================
// GLOSSARY: SerializedReferences
//   Script / ObjectLinks     Property names to skip: m_Script / m_Script, m_GameObject and the prefab links.
//   Each(serialized, skip)   Every ObjectReference property , minus the skipped names.
//   Walk(serialized)         Every property, all depths; [SerializeReference] data that points back at itself is entered once.
//   IsMissing(property)      No object but a nonzero instance ID: a reference to something no longer there.
// ============================================================================
