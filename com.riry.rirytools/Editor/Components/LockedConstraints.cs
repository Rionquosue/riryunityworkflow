using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Finds the active, locked constraint that holds an object, so that a tool that moves it can say that it will jump back.
    /// Unity's constraints and VRChat's (by type name, so this assembly works without the VRChat SDK).
    /// </summary>
    internal static class LockedConstraints
    {
        internal const string VrcNamespace = "VRC.SDK3.Dynamics.Constraint.Components";

        /// <summary>True when an active, locked constraint moves target.</summary>
        internal static bool Hold(Transform target)
        {
            foreach (Component component in target.GetComponents<Component>())
            {
                if (component == null || component is Behaviour behaviour && !behaviour.enabled) continue;
                if (component is IConstraint constraint)
                {
                    if (constraint.constraintActive && constraint.locked) return true;
                    continue;
                }
                if (component.GetType().Namespace != VrcNamespace) continue;
                using (var serialized = new SerializedObject(component))
                {
                    SerializedProperty other = serialized.FindProperty("TargetTransform");
                    // A constraint with another target moves that object, not the one it is on.
                    if (other != null && other.objectReferenceValue != null && other.objectReferenceValue != target) continue;
                    if (IsTrue(serialized, "IsActive") && IsTrue(serialized, "Locked")) return true;
                }
            }
            return false;
        }

        private static bool IsTrue(SerializedObject serialized, string field)
        {
            SerializedProperty property = serialized.FindProperty(field);
            return property != null && property.propertyType == SerializedPropertyType.Boolean && property.boolValue;
        }
    }
}

// ============================================================================
// GLOSSARY: LockedConstraints
//   VrcNamespace             The namespace of VRChat's constraint components, matched by name.
//   Hold(target)             True when an enabled, active and locked Unity or VRChat constraint on target moves it. One on
//                            another object that targets it (TargetTransform) isn't looked for.
//   IsTrue(serialized, field)  A serialized bool field that exists and is on.
// ============================================================================
