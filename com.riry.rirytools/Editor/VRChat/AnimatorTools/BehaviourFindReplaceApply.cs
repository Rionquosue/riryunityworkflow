using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using static Riry.RiryTools.Editor.BehaviourFindReplace;

namespace Riry.RiryTools.Editor
{
    /// <summary>Find and Replace's Apply: writes the new strings into the found behaviours, as one undo step.</summary>
    internal static class BehaviourFindReplaceApply
    {
        // Play Audio paths take the repath object's path when one is set (not for a controller asset), Parameter Driver
        // names map when it is given (the window gives it only once the user has chosen it); every other found string becomes replace (when it is empty, Partial and Regex remove the matched text and Whole changes nothing; the
        // whole string, or for Partial and Regex only the matched text).
        // One undo step. Returns what changed.
        internal static List<Change> Apply(List<Hit> hits, string replace, GameObject repath, string map, bool asset, bool log = true)
        {
            // All worked out first: a regular expression that is too slow throws before anything is written.
            var stale = new List<string>();
            List<Change> planned = Plan(hits, replace, repath, map, asset, stale);
            if (stale.Count > 0)
                RiryLog.Warn(RiryLog.FindReplace, "Left " + stale.Count + " string(s) that changed since the search:\n" + string.Join("\n", stale));
            var made = new List<Change>();
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Find and Replace");
            foreach (IGrouping<StateMachineBehaviour, Change> behaviour in planned.GroupBy(c => c.Hit.Behaviour))
            {
                var serialized = new SerializedObject(behaviour.Key);
                foreach (Change change in behaviour)
                {
                    serialized.FindProperty(change.Hit.Property).stringValue = change.After;
                    made.Add(change);
                }
                serialized.ApplyModifiedProperties();
            }
            Undo.CollapseUndoOperations(group);
            foreach (AnimatorController controller in made.Select(c => c.Hit.Controller).Distinct())
            {
                EditorUtility.SetDirty(controller);
                AssetDatabase.SaveAssetIfDirty(controller);
            }
            if (log) RiryLog.Info(RiryLog.FindReplace, "Changed " + made.Count + " behaviour string(s) in " +
                made.Select(c => c.Hit.Controller).Distinct().Count() + " controller(s).");
            return made;
        }

        /// <summary>Whether Apply would change any of the hits (it writes nothing).</summary>
        internal static bool WouldChange(List<Hit> hits, string replace, GameObject repath, string map, bool asset)
        {
            return Plan(hits, replace, repath, map, asset).Count > 0;
        }

        // What Apply writes, writing nothing. Throws a RegexMatchTimeoutException when a regular expression takes too long.
        private static List<Change> Plan(List<Hit> hits, string replace, GameObject repath, string map, bool asset, List<string> stale = null)
        {
            var planned = new List<Change>();
            foreach (Hit hit in hits.Where(h => h.Behaviour != null))
            {
                SerializedProperty property = new SerializedObject(hit.Behaviour).FindProperty(hit.Property);
                if (property == null || property.propertyType != SerializedPropertyType.String) continue;
                // Changed since the search, or a driver row that took a removed one's place.
                if (property.stringValue != hit.Value)
                {
                    stale?.Add(hit.Label);
                    continue;
                }
                string after = NewValue(hit, property.stringValue, replace, asset ? null : repath, map);
                if (after != null && property.stringValue != after) planned.Add(new Change { Hit = hit, Before = property.stringValue, After = after });
            }
            return planned;
        }

        /// <summary>Whether a Play Audio path can name the object: it is the hit's root or under it.</summary>
        internal static bool Reaches(Hit hit, GameObject repath)
        {
            return hit.Root != null && (repath.transform == hit.Root || repath.transform.IsChildOf(hit.Root));
        }

        private static string NewValue(Hit hit, string value, string replace, GameObject repath, string map)
        {
            // An object the path can't reach changes nothing (the window says so), rather than writing Replace with.
            if (hit.Kind == Kind.PlayAudio && repath != null)
                return Reaches(hit, repath) ? AnimationUtility.CalculateTransformPath(repath.transform, hit.Root) : null;
            if (hit.Kind == Kind.Driver && !string.IsNullOrEmpty(map)) return map;
            return string.IsNullOrEmpty(replace) && hit.Match == BehaviourFindReplace.Match.Whole ? null : Replaced(hit, value, replace ?? "");
        }
    }
}

// ============================================================================
// GLOSSARY: Find and Replace Apply (window: Editor/VRChat/UI/AnimatorTools/BehaviourFindReplaceWindow.cs)
// ============================================================================
//
// BehaviourFindReplaceApply (this file)
//   Plan(hits, replace, repath, map, asset, stale)  The Changes Apply makes, writing nothing; a string that no longer reads
//                            what the search found is left (stale); throws when a regular expression
//                            takes too long.
//   Apply(hits, replace, repath, map, asset, log)  Writes the Plan into each hit's string property, one undo step "Find and
//                            Replace"; saves the controllers; logs "Changed n behaviour string(s) in n controller(s)."
//                            unless log is false. Returns the Changes made.
//   WouldChange(hits, replace, repath, map, asset)  Whether the Plan has any change (Apply to child
//                            prefab makes no files when it is false).
//   NewValue(hit, value, replace, repath, map)  Play Audio with repath (not for a controller asset): repath's path from the
//                            hit's root, or no change when it isn't under it (Reaches). Parameter Driver with map: map. Otherwise Replaced(...) with
//                            replace; null (no change) when replace is empty with Whole.
