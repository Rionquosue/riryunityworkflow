using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Find scripts that reference this (Hierarchy right-click): the components in the same avatar whose fields point at the
    /// object or one of its components, such as a constraint's source or a joint's connected body. The popup is
    /// UI/Utilities/FindReferencingScriptsWindow.cs.
    /// </summary>
    internal static class FindReferencingScripts
    {
        internal const string Title = "Find scripts that reference this";

        internal sealed class Result
        {
            internal Component Source;
            // The component's type; with its number when the object has several of that type, and VRCFury's feature.
            internal string SourceName;
            // The field as the Inspector names it, such as "Sources [0] > Source Transform".
            internal string Field;
            internal Object Target;
        }

        /// <summary>
        /// Every field, in the components under the object's avatar root (AvatarRoot.Of; the top of its
        /// hierarchy when it is in no avatar), that points at the object or one of its components. A component's own
        /// GameObject and Transform hierarchy links are not counted.
        /// </summary>
        internal static List<Result> Find(GameObject target)
        {
            var results = new List<Result>();
            if (target == null) return results;
            Transform root = RootOf(target);
            var targets = new HashSet<Object> { target };
            foreach (Component component in target.GetComponents<Component>())
            {
                if (component != null) targets.Add(component);
            }
            foreach (Component component in root.GetComponentsInChildren<Component>(true))
            {
                // Missing scripts are null; a Transform's references are its parent and children.
                if (component == null || component is Transform) continue;
                using (var serialized = new SerializedObject(component))
                {
                    foreach (SerializedProperty property in SerializedReferences.Each(serialized))
                    {
                        // The component's own link to its object; a script may use the same name deeper down.
                        if (property.propertyPath == "m_GameObject") continue;
                        Object value = property.objectReferenceValue;
                        if (value == null || !targets.Contains(value)) continue;
                        results.Add(new Result { Source = component, SourceName = NameOf(component, serialized), Field = FieldName(property.propertyPath), Target = value });
                    }
                }
            }
            return results;
        }

        /// <summary>Where Find searches: the object's avatar, or the top of its hierarchy when it is in none.</summary>
        internal static Transform RootOf(GameObject target)
        {
            Transform root = AvatarRoot.Of(target.transform);
            return root != null ? root : target.transform.root;
        }

        private static string NameOf(Component component, SerializedObject serialized)
        {
            string name = component.GetType().Name;
            if (component.GetType().FullName == VrcfuryFeatures.ComponentType)
            {
                string features = string.Join(", ", VrcfuryFeatures.Of(serialized).Select(VrcfuryFeatures.Name).Where(each => !string.IsNullOrEmpty(each)));
                if (features.Length > 0) name += " " + features;
            }
            Component[] same = component.GetComponents(component.GetType()).Where(each => each != null && each.GetType() == component.GetType()).ToArray();
            return same.Length > 1 ? name + " #" + (System.Array.IndexOf(same, component) + 1) : name;
        }

        private static string FieldName(string path)
        {
            return string.Join(" > ", path.Replace(".Array.data[", "[").Split('.').Select(part =>
            {
                int index = part.IndexOf('[');
                return index < 0 ? ObjectNames.NicifyVariableName(part) : ObjectNames.NicifyVariableName(part.Substring(0, index)) + " " + part.Substring(index);
            }));
        }
    }
}

// ============================================================================
// GLOSSARY: FindReferencingScripts
//   Title                    "Find scripts that reference this": the menu entry, popup title and log name.
//   Result                   Source (the component holding the field), SourceName (NameOf), Field (FieldName), Target
//                            (the object or component it points at).
//   RootOf(target)           Where Find searches: the avatar root, or the top of the hierarchy.
//   NameOf(component, serialized)  The type, VRCFury's feature names, and "#2" when the object has several of the type.
//   FieldName(path)          "Sources.Array.data[0].SourceTransform" as "Sources [0] > Source Transform".
//   Find(target)             Walks every serialized object reference of every component under the avatar root (or the top of
//                            the hierarchy), skipping Transforms and each component's own m_GameObject. Never returns when
//                            [SerializeReference] data loops (bug 303).
// ============================================================================
