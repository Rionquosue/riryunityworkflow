using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using static Riry.RiryTools.Editor.BehaviourFindReplace;
using Object = UnityEngine.Object;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// The Find and Replace window (logic in Editor/VRChat/AnimatorTools/BehaviourFindReplace.cs). Animator Tools > Find and Replace: finds the strings of state behaviours (case-insensitive, FuzzyMatch "contains" or a regular expression)
    /// in an avatar's controllers (its playable layers, VRCFury Full Controllers and Modular Avatar Merge Animators, as the
    /// Menu Tools' scan finds them) or one animator controller, and replaces the whole string, the searched text or the regex matches on Apply, as one undo step.
    /// VRC Animator Play Audio paths can be repathed to a scene object (relative to the avatar, or to a VRCFury Full
    /// Controller's root object), and VRC Avatar Parameter Driver names mapped to one of the controller's parameters.
    /// </summary>
    internal sealed class BehaviourFindReplaceWindow : RiryToolUndoWindow
    {

        [SerializeField] private Object source;
        [SerializeField] private string search = "";
        [SerializeField] private string replace = "";
        [SerializeField] private BehaviourFindReplace.Match match = BehaviourFindReplace.Match.Whole;
        // Why the search can't run (empty, or not a valid Regex pattern), shown until the next Search.
        [NonSerialized] private string patternError;
        [SerializeField] private GameObject repath;
        [SerializeField] private string map = "";
        // Set when the user types in Map to parameter or picks a suggestion; cleared when Search fills it in. Until then a
        // driver takes Replace with, so the filled-in name (often the searched one) never overrides it.
        [SerializeField] private bool mapChosen;
        [SerializeField] private Vector2 foundScroll;
        [SerializeField] private Vector2 changedScroll;
        [NonSerialized] private List<Hit> hits = new List<Hit>();
        [NonSerialized] private List<Change> changes = new List<Change>();
        // Strings the regular expression took too long on in the last search.
        [NonSerialized] private readonly List<string> slow = new List<string>();
        [NonSerialized] private bool searched;
        [NonSerialized] private List<string> driverParameters = new List<string>();

        internal static EditorWindow CreateHosted()
        {
            return CreateInstance<BehaviourFindReplaceWindow>();
        }

        /// <summary>The popup (the open one when there is one), with the right-clicked object or controller as the source.</summary>
        internal static void OpenPopup(Object with)
        {
            var window = ToolWindow.Open<BehaviourFindReplaceWindow>("Find and Replace", true);
            window.minSize = new Vector2(460f, 420f);
            if (!Usable(with) || with == window.source) return;
            window.source = with;
            window.searched = false;
            window.hits.Clear();
        }

        private static bool Usable(Object value)
        {
            return value is GameObject || ControllerCleanerSources.Base(value) != null;
        }

        // The controllers Apply changed, saved again after Undo and Redo.
        [SerializeField] private List<AnimatorController> written = new List<AnimatorController>();

        protected override void OnUndoRedo()
        {
            foreach (AnimatorController controller in written.Where(c => c != null))
            {
                if (!AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(controller)).Any(item => item != null && EditorUtility.IsDirty(item))) continue;
                EditorUtility.SetDirty(controller);
                AssetDatabase.SaveAssetIfDirty(controller);
            }
            changes.RemoveAll(change => change.Hit.Behaviour == null ||
                new SerializedObject(change.Hit.Behaviour).FindProperty(change.Hit.Property)?.stringValue != change.After);
            if (searched) Search();
            Repaint();
        }

        private void OnHierarchyChange()
        {
            Repaint();
        }

        private void OnGUI()
        {
            if (RiryToolGUI.Stopped()) return;
            // The source was deleted, or its scene closed: Apply must not work from its list.
            if (Event.current.type == EventType.Layout && source == null && hits.Count > 0)
            {
                searched = false;
                hits.Clear();
            }
            EditorGUILayout.Space(4f);
            Object chosen = EditorGUILayout.ObjectField(new GUIContent("Source", "An avatar or an object in one (its playable layers, VRCFury Full Controllers and Modular Avatar Merge Animators), or an animator controller (of an override controller, the one below it)."),
                source, typeof(Object), true);
            if (chosen != source && (chosen == null || Usable(chosen)))
            {
                source = chosen;
                searched = false;
                hits.Clear();
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                string typed = EditorGUILayout.TextField("Search", search);
                if (typed != search)
                {
                    // The list belongs to the last search.
                    search = typed;
                    searched = false;
                    hits.Clear();
                }
                if (GUILayout.Button("Search", GUILayout.Width(70f))) Search(true);
            }
            EditorGUI.BeginChangeCheck();
            match = (BehaviourFindReplace.Match)EditorGUILayout.Popup(new GUIContent("Match",
                "Whole string: finds strings containing the search and replaces the whole string. Partial: replaces only the " +
                "searched text. Regex: finds and replaces with a regular expression ($1 and so on work in Replace with). All ignore case."),
                (int)match, new[] { new GUIContent("Whole string"), new GUIContent("Partial"), new GUIContent("Regex") });
            if (EditorGUI.EndChangeCheck())
            {
                searched = false;
                hits.Clear();
                patternError = null;
            }
            if (patternError != null) EditorGUILayout.HelpBox(patternError, MessageType.Warning);
            using (new EditorGUILayout.HorizontalScope())
            {
                replace = EditorGUILayout.TextField("Replace with", replace);
                using (new EditorGUI.DisabledScope(!searched || hits.Count == 0))
                {
                    if (GUILayout.Button(new GUIContent("Apply", "Replaces each found string (the whole string, or only the matched text for Partial and Regex), as one undo step."), GUILayout.Width(70f))) TryApply();
                }
            }

            if (searched && hits.Count > 0 && match == BehaviourFindReplace.Match.Whole && string.IsNullOrEmpty(replace) && repath == null && string.IsNullOrEmpty(ChosenMap))
                EditorGUILayout.LabelField("Replace with is empty: Apply changes nothing. Partial or Regex removes the found text.", EditorStyles.wordWrappedMiniLabel);

            if (searched && source is GameObject && hits.Any(h => h.Kind == Kind.PlayAudio))
            {
                repath = (GameObject)EditorGUILayout.ObjectField("Repath to scene object:", repath, typeof(GameObject), true);
                if (repath != null && hits.Any(h => h.Kind == Kind.PlayAudio && !BehaviourFindReplaceApply.Reaches(h, repath)))
                    EditorGUILayout.HelpBox(repath.name + " isn't under the avatar (or, for VRCFury, the Full Controller's root object) of some of these; their paths stay as they are.",
                        MessageType.Warning);
            }
            if (searched && hits.Any(h => h.Kind == Kind.Driver)) DrawMap();

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Found components" + (searched ? " (" + hits.Count + ")" : ""), EditorStyles.boldLabel);
            foundScroll = EditorGUILayout.BeginScrollView(foundScroll, EditorStyles.helpBox, GUILayout.MinHeight(120f), GUILayout.ExpandHeight(true));
            if (searched && slow.Count > 0)
                EditorGUILayout.HelpBox(slow.Count + " string(s) are left out: the regular expression took too long on them (named in the Console).", MessageType.Warning);
            if (searched && hits.Count == 0) EditorGUILayout.LabelField("Nothing found.", EditorStyles.miniLabel);
            foreach (Hit hit in hits)
            {
                if (RiryToolGUI.LinkRow(new GUIContent(hit.Label + "  =  " + hit.Value))) BehaviourFindReplace.Reveal(hit);
            }
            EditorGUILayout.EndScrollView();

            EditorGUILayout.LabelField("Changed components", EditorStyles.boldLabel);
            changedScroll = EditorGUILayout.BeginScrollView(changedScroll, EditorStyles.helpBox, GUILayout.MinHeight(120f), GUILayout.ExpandHeight(true));
            foreach (Change change in changes)
            {
                if (RiryToolGUI.LinkRow(new GUIContent(change.Hit.Label + "  :  " + change.Before + "  →  " + change.After))) BehaviourFindReplace.Reveal(change.Hit);
            }
            EditorGUILayout.EndScrollView();
        }

        // Map to parameter: typed text, with the controllers' parameters that match it below while it names none.
        private void DrawMap()
        {
            string typed = EditorGUILayout.TextField("Map to parameter:", map);
            if (typed != map)
            {
                map = typed;
                mapChosen = true;
            }
            if (!mapChosen)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(EditorGUIUtility.labelWidth);
                    EditorGUILayout.LabelField("Filled in from the search; drivers take Replace with until you change it.", EditorStyles.wordWrappedMiniLabel);
                }
            }
            if (driverParameters.Contains(map)) return;
            foreach (string name in Ranked(map).Take(6))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(EditorGUIUtility.labelWidth);
                    if (GUILayout.Button(name, EditorStyles.miniButtonLeft))
                    {
                        map = name;
                        mapChosen = true;
                        GUI.FocusControl(null);
                    }
                }
            }
        }

        private IEnumerable<string> Ranked(string typed)
        {
            return driverParameters.Select(name => new { name, score = FuzzyMatch.Score(name, typed ?? "") })
                .Where(p => p.score > 0).OrderByDescending(p => p.score).ThenBy(p => p.name.Length).ThenBy(p => p.name, StringComparer.Ordinal)
                .Select(p => p.name);
        }


        // logged: a search the user asked for writes its result; the searches again after Apply do not.
        private void Search(bool logged = false)
        {
            patternError = match == BehaviourFindReplace.Match.Regex ? BehaviourFindReplace.PatternError(search) : null;
            if (string.IsNullOrEmpty(search)) patternError = "Search is empty; type the text to find.";
            else if (patternError != null) patternError = "Not a valid regular expression: " + patternError;
            if (patternError != null)
            {
                searched = false;
                hits.Clear();
                if (logged) RiryLog.Warn(RiryLog.FindReplace, "Search not run: " + patternError);
                return;
            }
            searched = true;
            slow.Clear();
            hits = BehaviourFindReplace.Find(source, search ?? "", match, slow);
            if (logged && slow.Count > 0)
                RiryLog.Warn(RiryLog.FindReplace, "The regular expression took too long on " + slow.Count + " string(s), which are left out:\n" + string.Join("\n", slow));
            driverParameters = hits.Where(h => h.Kind == Kind.Driver).Select(h => h.Controller).Distinct()
                .SelectMany(c => c.parameters.Select(p => p.name)).Distinct().ToList();
            // A new search starts with its own suggestion; the searches after Apply and undo keep the choice.
            if (logged) mapChosen = false;
            if (driverParameters.Count > 0 && (logged || !driverParameters.Contains(map)))
            {
                map = Ranked(search).FirstOrDefault() ?? "";
                mapChosen = false;
            }
            GUI.FocusControl(null);
            if (logged) RiryLog.Info(RiryLog.FindReplace, "Searched for \"" + (search ?? "") + "\" (" + match + "): " + hits.Count + " string(s) in " +
                hits.Select(h => h.Controller).Distinct().Count() + " controller(s).");
        }

        private void TryApply()
        {
            try
            {
                Apply();
            }
            catch (System.Text.RegularExpressions.RegexMatchTimeoutException exception)
            {
                RiryLog.Exception(RiryLog.FindReplace, "Nothing was changed: the regular expression took too long on a string", exception);
                EditorUtility.DisplayDialog("Find and Replace", "Nothing was changed: the regular expression took too long on a string.", "OK");
            }
        }

        // Apply: a prefab's controllers offer Apply to main prefab (change them) or Apply to child prefab (change copies used
        // by a Prefab Variant); otherwise shared controllers are warned about first. Users are found by
        // BehaviourFindReplaceUsers, the child prefab made by BehaviourFindReplaceChildPrefab.
        private void Apply()
        {
            bool asset = !(source is GameObject);
            List<AnimatorController> controllers = hits.Select(h => h.Controller).Distinct().ToList();
            var users = new List<string>();
            foreach (AnimatorController controller in controllers)
                users.AddRange(BehaviourFindReplaceUsers.Of(controller).Select(user => controller.name + ": " + user));
            List<string> others = BehaviourFindReplaceUsers.InOpenScenes(controllers, source as GameObject);
            List<string> packaged = controllers.Select(AssetDatabase.GetAssetPath).Where(path => path.StartsWith("Packages/", StringComparison.Ordinal)).ToList();
            string usedBy = (packaged.Count > 0 ? "\n\nIn packages, whose updates overwrite the change:\n" + Listed(packaged) : "") +
                (users.Count > 0 ? "\n\nUsed by:\n" + Listed(users) : "") +
                (others.Count > 0 ? "\n\nAlso used in the open scenes by:\n" + Listed(others) : "");
            List<string> prefabs = hits.Select(BehaviourFindReplaceChildPrefab.MainPrefabOf).Where(p => p != null).Distinct().ToList();

            if (prefabs.Count > 0)
            {
                int choice = EditorUtility.DisplayDialogComplex("Find and Replace",
                    "The controllers belong to " + Listed(prefabs) + "." + usedBy +
                    "\n\nApply to main prefab changes the controllers. Apply to child prefab copies them and makes a child prefab next to " +
                    "each prefab that uses the copies.", "Apply to main prefab", "Cancel", "Apply to child prefab");
                if (choice == 1)
                {
                    RiryLog.Info(RiryLog.FindReplace, "Apply cancelled; nothing was changed.");
                    return;
                }
                if (choice == 2)
                {
                    ApplyToChild(prefabs, asset);
                    return;
                }
            }
            else if ((users.Count > 1 || packaged.Count > 0 || others.Count > 0 && source is GameObject) && !EditorUtility.DisplayDialog("Find and Replace",
                         "These controllers are shared; the change applies to everything that uses them." + usedBy, "Apply", "Cancel"))
            {
                RiryLog.Info(RiryLog.FindReplace, "Apply cancelled; nothing was changed.");
                return;
            }

            List<Change> made = BehaviourFindReplaceApply.Apply(Writable(hits), replace, repath, ChosenMap, asset);
            if (made.Count == 0) return;
            Remember(made);
            Search();
        }

        private void Remember(List<Change> made)
        {
            changes = made;
            written = written.Union(made.Select(c => c.Hit.Controller)).ToList();
        }

        // Without the hits in write-protected controllers, which are named in the log.
        private static List<Hit> Writable(List<Hit> hits)
        {
            List<AnimatorController> locked = hits.Select(h => h.Controller).Distinct().Where(c => ReadOnlyAsset.Reason(c) == ReadOnlyAsset.WriteProtected).ToList();
            if (locked.Count == 0) return hits;
            RiryLog.Warn(RiryLog.FindReplace, "Left " + locked.Count + " write-protected controller(s) as they are: " +
                string.Join(", ", locked.Select(AssetDatabase.GetAssetPath)) + ".");
            return hits.Where(h => !locked.Contains(h.Controller)).ToList();
        }

        private void ApplyToChild(List<string> prefabs, bool asset)
        {
            // The copies and the child prefab are files Ctrl+Z can't remove: not made for a replace that changes nothing.
            if (!BehaviourFindReplaceApply.WouldChange(hits, replace, repath, ChosenMap, asset))
            {
                RiryLog.Info(RiryLog.FindReplace, "Nothing to change, so no child prefab was made: the found strings already read what Apply would " +
                    "write" + (mapChosen ? " (a Parameter Driver name takes Map to parameter, \"" + map + "\")" : "") + ".");
                return;
            }
            var made = new List<Change>();
            var results = new List<BehaviourFindReplaceChildPrefab.Result>();
            // Each prefab's Apply makes its own group; collapsed below, so one Ctrl+Z puts back every string this click changed.
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            try
            {
                foreach (string main in prefabs)
                {
                    List<Hit> inPrefab = hits.Where(h => BehaviourFindReplaceChildPrefab.MainPrefabOf(h) == main).ToList();
                    BehaviourFindReplaceChildPrefab.Result result = BehaviourFindReplaceChildPrefab.Make(main, inPrefab.Select(h => h.Controller));
                    results.Add(result);
                    made.AddRange(BehaviourFindReplaceApply.Apply(BehaviourFindReplaceChildPrefab.Remap(inPrefab, result.Copies), replace, repath, ChosenMap, asset, false));
                }
                List<Hit> rest = hits.Where(h => BehaviourFindReplaceChildPrefab.MainPrefabOf(h) == null && !h.Overridden).ToList();
                // Copying the controller below an override controller would not reach the child prefab.
                List<string> overridden = hits.Where(h => h.Overridden).Select(h => h.Controller.name).Distinct().ToList();
                if (overridden.Count > 0)
                    RiryLog.Warn(RiryLog.FindReplace, "Left as they are, since an override controller uses them: " + string.Join(", ", overridden) +
                        ". Apply to main prefab changes them.");
                if (rest.Count > 0) made.AddRange(BehaviourFindReplaceApply.Apply(Writable(rest), replace, repath, ChosenMap, asset, false));
            }
            catch (Exception exception)
            {
                RiryLog.Exception(RiryLog.FindReplace, "Apply to child prefab failed" +
                    (results.Count > 0 ? "; files already made: " + string.Join(", ", results.SelectMany(r => r.Created)) : ""), exception);
                EditorUtility.DisplayDialog("Find and Replace", "Apply to child prefab failed: " + exception.Message, "OK");
                return;
            }
            finally
            {
                Undo.CollapseUndoOperations(group);
            }
            // The files made are not removed by Ctrl+Z, so the log lists them.
            RiryLog.Info(RiryLog.FindReplace, "Changed " + made.Count + " behaviour string(s). Made " +
                string.Join(", ", results.SelectMany(r => r.Created)) + " (Ctrl+Z does not remove these files).");
            Remember(made);

            if (EditorUtility.DisplayDialog("Find and Replace", "Would you like to update the active scene with the new prefab?", "Yes", "No"))
            {
                int swapped = 0;
                var skipped = new List<string>();
                // One group for all prefabs; each swap's own group is collapsed into it.
                Undo.IncrementCurrentGroup();
                int swaps = Undo.GetCurrentGroup();
                foreach (BehaviourFindReplaceChildPrefab.Result result in results)
                    swapped += BehaviourFindReplaceChildPrefab.SwapInActiveScene(result.MainPath, result.VariantPath, skipped);
                Undo.CollapseUndoOperations(swaps);
                RiryLog.Info(RiryLog.FindReplace, "Swapped " + swapped + " instance(s) in the active scene for the child prefab, keeping their overrides" +
                    (skipped.Count > 0 ? "; left " + skipped.Count + " nested in another prefab instance: " + string.Join(", ", skipped) : "") + ".");
            }
            else RiryLog.Info(RiryLog.FindReplace, "The active scene's instances were left on the main prefab.");
            Search();
        }

        // Map to parameter as Apply uses it: only once the user has chosen it.
        private string ChosenMap => mapChosen ? map : null;

        private static string Listed(List<string> items)
        {
            return string.Join("\n", items.Take(10)) + (items.Count > 10 ? "\nand " + (items.Count - 10) + " more" : "");
        }
    }
}

// ============================================================================
// GLOSSARY: Find and Replace window (logic: Editor/VRChat/AnimatorTools/BehaviourFindReplace*.cs; menu entries:
// Editor/VRChat/UI/RiryToolsVRChatMenus.cs)
// ============================================================================
//
// BehaviourFindReplaceWindow (this file)
//   CreateHosted() / OpenPopup(with)  The Main Menu's Animator Tools > Find and Replace tab / the Tools, Assets and
//                       Hierarchy menu entries (a utility window, reused while open, min 460 x 420, source set when usable).
//   Usable(value)       A GameObject, an AnimatorController or an override controller can be the source.
//   [SerializeField]    source, search, replace, match, repath, map, mapChosen, foundScroll, changedScroll.
//   map / mapChosen     Map to parameter. Search fills map with the best-ranked driver parameter for the search (often
//                       the searched name) and clears mapChosen; typing or picking a suggestion sets it. ChosenMap is
//                       map only while mapChosen, else null, so until then a Parameter Driver takes Replace with.
//   written / Remember(made) / OnUndoRedo()  The controllers Apply changed; saved again after Undo and Redo,
//                       which also search again and drop the changes that were undone.
//   OnHierarchyChange()  Redraws; OnGUI empties the list when the source is gone.
//   OnGUI()             Source, Search / Replace with / Match, Search and Apply, the Play Audio repath field, Map
//                       to parameter (DrawMap), then the Found and Changed lists (links reveal the behaviour).
//   DrawMap() / Ranked(typed)  The Map field, a hint while it is still filled in from the search, and up to 6
//                       FuzzyMatch-ranked parameter suggestions while it names none.
//   Search(logged)      Finds hits (BehaviourFindReplace.Find), driverParameters, and fills map; logged when the user
//                       clicked Search; an empty Search or a bad Regex
//                       logs "Search not run" and shows why (patternError).
//   TryApply()          Apply; a regular expression that takes too long is logged and nothing is written.
//   Apply()             Prefab controllers: Apply to main prefab / Cancel / Apply to child prefab; shared or packaged
//                       controllers warn first; then BehaviourFindReplaceApply.Apply, one undo step.
//   Writable(hits)      Without the hits in write-protected controllers (logged).
//   ApplyToChild(prefabs, asset)  Nothing made when WouldChange is false; otherwise copies the controllers, makes the
//                       Prefab Variants (BehaviourFindReplaceChildPrefab), applies to the copies in one undo group,
//                       logs the files made, and offers to swap the active scene's instances.
//   ChosenMap / Listed(items)  See map / mapChosen; up to 10 lines, then "and n more".
