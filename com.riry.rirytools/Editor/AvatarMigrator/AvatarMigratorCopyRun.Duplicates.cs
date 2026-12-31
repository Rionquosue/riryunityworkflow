using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Feature 12: add, but skip a component the target already has. The dry run copies everything, with references
    /// re-pointed and values corrected, compares each added component with those the object already had, and undoes it all.
    /// Only one with every serialized value the same is a duplicate; any difference and it is copied. The copy then leaves
    /// the duplicates out, and references to them go to the component that was there.
    /// </summary>
    internal sealed partial class AvatarMigratorCopyRun
    {
        /// <summary>A component the target already had that an added one equals.</summary>
        private sealed class Match
        {
            internal Component Existing;
            // Where the two reference different components: the added one's (itself added by this run), and the existing one's.
            // They are the same only when those two are duplicates as well.
            internal readonly List<KeyValuePair<Component, Component>> References = new List<KeyValuePair<Component, Component>>();
        }

        // The duplicates, found by the dry run and left out by the copy: the source component's object, type and index there,
        // to the index of the target's own among its object's components of the type. No components are kept, since the
        // dry run's are gone once it is undone.
        private Dictionary<(Transform, Type, int), int> duplicates = new Dictionary<(Transform, Type, int), int>();
        // Whether FindDuplicates finished.
        private bool duplicatesFound;
        // Source component to the target's own, for each duplicate this run left out.
        private readonly Dictionary<Component, Component> kept = new Dictionary<Component, Component>();

        /// <summary>Lists the components this run added that the target already had. Changes nothing.</summary>
        private void FindDuplicates()
        {
            var added = new HashSet<Component>();
            foreach (Component component in made)
            {
                if (component != null) added.Add(component);
            }
            var sources = new Dictionary<Component, Component>();
            foreach (KeyValuePair<Component, Component> pair in copied)
            {
                if (pair.Value != null && added.Contains(pair.Value)) sources[pair.Value] = pair.Key;
            }

            var matches = new Dictionary<Component, List<Match>>();
            foreach (Component component in sources.Keys)
            {
                if (OncePerObject(component.GetType())) continue;
                var same = new List<Match>();
                foreach (Component existing in component.GetComponents(component.GetType()))
                {
                    if (existing.GetType() != component.GetType() || added.Contains(existing)) continue;
                    var match = new Match { Existing = existing };
                    if (SameValues(component, existing, added, match.References)) same.Add(match);
                }
                if (same.Count > 0) matches[component] = same;
            }

            // A match that rests on a referenced component that is not a duplicate is none itself, until none is left.
            bool dropped = true;
            while (dropped)
            {
                dropped = false;
                foreach (Component component in new List<Component>(matches.Keys))
                {
                    List<Match> same = matches[component];
                    if (same.RemoveAll(match => match.References.Exists(pair => !IsMatch(matches, pair.Key, pair.Value))) == 0) continue;
                    dropped = true;
                    if (same.Count == 0) matches.Remove(component);
                }
            }

            foreach (Component component in made)
            {
                List<Match> same;
                if (component == null || !matches.TryGetValue(component, out same)) continue;
                Component existing = same[0].Existing;
                duplicates[KeyOf(sources[component])] = IndexOf(existing);
                report.Identical.Add(Describe(existing));
            }
            duplicatesFound = true;
        }

        private static bool IsMatch(Dictionary<Component, List<Match>> matches, Component added, Component existing)
        {
            List<Match> same;
            return matches.TryGetValue(added, out same) && same.Exists(match => match.Existing == existing);
        }

        /// <summary>The target's own component, when the dry run found this source component to be a duplicate; else null.</summary>
        private Component AlreadyThere(Component source, GameObject target)
        {
            int index;
            if (duplicates.Count == 0 || !duplicates.TryGetValue(KeyOf(source), out index)) return null;
            Component[] there = target.GetComponents(source.GetType());
            return index < there.Length && there[index].GetType() == source.GetType() ? there[index] : null;
        }

        // The same in every run: a converted constraint counts among the components of the source object it stands for.
        private (Transform, Type, int) KeyOf(Component source)
        {
            return (OriginalTransform(source.transform), source.GetType(), IndexOf(source));
        }

        private static int IndexOf(Component component)
        {
            return Array.IndexOf(component.GetComponents(component.GetType()), component);
        }

        private int CopiedCount()
        {
            int count = 0;
            foreach (Component source in copied.Keys)
            {
                if (!kept.ContainsKey(source)) count++;
            }
            return count;
        }

        /// <summary>
        /// Whether every serialized value of the two is the same, but for Unity's own link fields. A reference to a component
        /// this run added, where the other has another component, is put in references for the caller to decide.
        /// </summary>
        private static bool SameValues(Component left, Component right, HashSet<Component> added, List<KeyValuePair<Component, Component>> references)
        {
            SerializedProperty one = new SerializedObject(left).GetIterator(), other = new SerializedObject(right).GetIterator();
            var walked = new HashSet<(long, long)>();
            bool enter = true;
            while (true)
            {
                bool more = one.Next(enter);
                if (more != other.Next(enter)) return false;
                if (!more) return true;
                enter = false;
                if (one.propertyPath != other.propertyPath || one.propertyType != other.propertyType) return false;
                if (one.depth == 0 && AvatarMigratorReferenceRemapper.LinkProperties.Contains(one.name)) continue;
                if (SerializedProperty.DataEquals(one, other)) continue;
                switch (one.propertyType)
                {
                    case SerializedPropertyType.ObjectReference:
                        var mine = one.objectReferenceValue as Component;
                        var theirs = other.objectReferenceValue as Component;
                        if (mine == null || theirs == null || !added.Contains(mine)) return false;
                        references.Add(new KeyValuePair<Component, Component>(mine, theirs));
                        break;
                    case SerializedPropertyType.ManagedReference:
                        // Their IDs may differ with the same contents, so the contents decide; each pair once, as they can form a loop.
                        if (one.managedReferenceFullTypename != other.managedReferenceFullTypename) return false;
                        enter = walked.Add((one.managedReferenceId, other.managedReferenceId));
                        break;
                    case SerializedPropertyType.Generic:
                        // A difference inside: found, or shown to be only such references, value by value.
                        enter = true;
                        break;
                    default:
                        return false;
                }
            }
        }
    }
}

// ============================================================================
// GLOSSARY: Avatar Migration Assistant duplicates (AvatarMigratorCopyRun.Duplicates.cs, window: Editor/UI/AvatarMigrator/AvatarMigratorWindow.cs)
// ============================================================================
//
// AvatarMigratorCopyRun (this part)
//   FindDuplicates()      Feature 12, dry run only, once values are final: each added component equal in every serialized
//                         value to one its object already had goes into duplicates and the report (Identical). Changes nothing.
//   Match / IsMatch       An existing component an added one equals, with the references that rest on other duplicates.
//   duplicates / duplicatesFound  Source object, type and index (KeyOf) to the existing component's index; handed to the
//                         copy by Execute. Whether the search finished.
//   AlreadyThere(source, target) / kept  The target's own component for a duplicate, else null; the ones left out by this run,
//                         which Resolve sends references to.
//   CopiedCount()         Copied components without those left out.
//   SameValues(left, right, added, references)  Every serialized value compared, inside lists and managed references too;
//                         one difference and they are not the same.
