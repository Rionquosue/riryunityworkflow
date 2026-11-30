using System;
using System.Collections.Generic;
using UnityEditor;
using Object = UnityEngine.Object;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Avatar Migration's reference rewrite: every object reference of a component (Unity's own links left alone) passed
    /// through a caller-supplied resolution, and the changes applied once. Used for re-pointing copied components at the
    /// target avatar and for redirecting references to dropped duplicates.
    /// </summary>
    internal static class AvatarMigratorReferenceRemapper
    {
        /// <summary>Unity's own links, never re-pointed or compared.</summary>
        internal static readonly HashSet<string> LinkProperties = new HashSet<string>(StringComparer.Ordinal)
        {
            "m_Script", "m_GameObject", "m_PrefabInstance", "m_PrefabAsset", "m_CorrespondingSourceObject", "m_PrefabInternal",
            "m_PrefabParentObject", "m_Father", "m_Children", "m_ObjectHideFlags", "m_EditorHideFlags", "m_EditorClassIdentifier"
        };

        /// <summary>
        /// Sets each reference to resolve(value) when that differs, then applies. changed(property path, old, new) is called
        /// for each change. Returns whether anything changed.
        /// </summary>
        internal static bool Remap(Object component, Func<Object, Object> resolve, Action<string, Object, Object> changed = null)
        {
            var serialized = new SerializedObject(component);
            bool any = false;
            foreach (SerializedProperty property in SerializedReferences.Each(serialized, LinkProperties))
            {
                Object value = property.objectReferenceValue;
                Object resolved = resolve(value);
                if (resolved == value) continue;
                property.objectReferenceValue = resolved;
                any = true;
                if (changed != null) changed(property.propertyPath, value, resolved);
            }
            if (any) serialized.ApplyModifiedProperties();
            return any;
        }
    }
}

// ============================================================================
// GLOSSARY: AvatarMigratorReferenceRemapper
//   LinkProperties           Unity's link fields (script, object, prefab, parent and children, flags): never remapped.
//   Remap(component, resolve, changed)  SerializedReferences.Each minus LinkProperties; set where resolve gives another object;
//                            one ApplyModifiedProperties.
// ============================================================================
