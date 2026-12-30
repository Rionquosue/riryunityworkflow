using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Feature 5: after every copy step, each object reference in a copied component that
    /// points into the source avatar is pointed at the target. Every serialized property is
    /// walked (constraint sources and worldUpObject, joint connectedBody, SkinnedMeshRenderer
    /// bones, rootBone and probeAnchor, Avatar Descriptor eye bones, eyelid and viseme meshes
    /// and colliders are all among them). A GameObject goes to its match; a Component to its
    /// copy (or the target's own, for a duplicate that is not copied), else to the component of the same type at the same index on the match; anything
    /// that cannot be found is set to none and reported. Asset references and references to
    /// objects outside both avatars are left as they are.
    /// </summary>
    internal sealed partial class AvatarMigratorCopyRun
    {
        private IEnumerable<Component> Written()
        {
            var seen = new HashSet<Component>();
            foreach (Component component in copied.Values)
            {
                if (component != null && seen.Add(component)) yield return component;
            }
            foreach (Component component in made)
            {
                if (component != null && seen.Add(component)) yield return component;
            }
        }

        private void RepointReferences()
        {
            foreach (Component written in new List<Component>(Written()))
            {
                AvatarMigratorReferenceRemapper.Remap(written, value => value == null || !InSource(value) ? value : Resolve(value),
                    (path, value, resolved) =>
                    {
                        if (resolved == null)
                            report.ReferencesCleared.Add(Describe(written) + " > " + path + ": " + value.name + (value is Component ? ": the referenced component was not copied or matched." : ": the object was ignored or has no target match."));
                    });
            }
        }

        // Whether an object is in the source avatar (or the temporary constraint copy of it).
        private bool InSource(Object value)
        {
            if (alias.ContainsKey(value)) return true;
            Transform transform = value is GameObject ? ((GameObject)value).transform : value is Component ? ((Component)value).transform : null;
            return transform != null && (transform == sourceRoot || transform.IsChildOf(sourceRoot));
        }

        private Object Original(Object value)
        {
            Object original;
            return value != null && alias.TryGetValue(value, out original) ? original : value;
        }

        private Transform OriginalTransform(Transform transform)
        {
            return transform == null ? null : Original(transform) as Transform;
        }

        /// <summary>The target counterpart of a source GameObject or Component, or null.</summary>
        private Object Resolve(Object value)
        {
            Component copy;
            var asComponent = value as Component;
            if (asComponent != null && (copied.TryGetValue(asComponent, out copy) || kept.TryGetValue(asComponent, out copy))) return copy;
            value = Original(value);
            var gameObject = value as GameObject;
            if (gameObject != null)
            {
                Transform match = map.TargetOf(gameObject.transform);
                return match != null ? match.gameObject : null;
            }
            var component = value as Component;
            if (component == null) return value;
            if (copied.TryGetValue(component, out copy) || kept.TryGetValue(component, out copy)) return copy;
            Transform target = map.TargetOf(component.transform);
            if (target == null) return null;
            if (component is Transform) return target;
            Component[] same = component.GetComponents(component.GetType());
            Component[] there = target.GetComponents(component.GetType());
            int index = Array.IndexOf(same, component);
            return index >= 0 && index < there.Length ? there[index] : null;
        }
    }
}

// ============================================================================
// GLOSSARY: Avatar Migration Assistant references (AvatarMigratorCopyRun.RepointReferences.cs, window: Editor/UI/AvatarMigrator/AvatarMigratorWindow.cs)
// ============================================================================
//
// AvatarMigratorCopyRun (this part)
//   RepointReferences()   Every object reference of every written component (copied and made) that points into the
//                         source (InSource) is set to Resolve(value); none when it has no match (ReferencesCleared).
//   Resolve(value)        Its copy, or the target's own for a duplicate (kept); a GameObject's match; else the same type at the same index on the match.
//   Original / alias      Objects of the temporary constraint copy stand for the source objects they copy.
