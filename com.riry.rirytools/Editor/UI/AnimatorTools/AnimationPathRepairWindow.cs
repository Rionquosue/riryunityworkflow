using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Animator Tools > Animation Path Repair: the avatar (and, from the Project window, the chosen clips), Scan, a row per
    /// path that reaches nothing with where to move it, and Repair. Scan: AnimationPathRepairScan; Repair: AnimationPathRepairApply.
    /// </summary>
    internal sealed class AnimationPathRepairWindow : RiryToolUndoWindow
    {
        [SerializeField] private GameObject avatar;
        // From the Project window: the clips to check against the avatar; empty checks the avatar's controllers.
        [SerializeField] private List<AnimationClip> clips = new List<AnimationClip>();
        [SerializeField] private Vector2 scroll;
        // The clips Repair changed, saved again after Undo and Redo.
        [SerializeField] private List<AnimationClip> repaired = new List<AnimationClip>();
        [SerializeField] private List<Choice> choices = new List<Choice>();
        [NonSerialized] private AnimationPathRepair.Result result;
        // AnimationPathRepairScan.State at the last scan.
        [NonSerialized] private int scanned;
        // Something that isn't in a scene was dropped into Avatar.
        [NonSerialized] private bool refused;
        // Opened from the Project window with a selection that has no clips.
        [NonSerialized] private bool noClips;

        // What the user chose for a path (Target null: Leave as is), used again after every new scan.
        [Serializable]
        private sealed class Choice
        {
            public Transform Owner;
            public string Path;
            public Transform Target;
        }

        internal static void Open()
        {
            Show(null, null);
        }

        // The Hierarchy entry: the selection's avatar.
        internal static void OpenForSelection()
        {
            Transform root = AnimationPathRepairScan.AvatarOf(Selection.activeGameObject);
            Show(root != null ? root.gameObject : null, new List<AnimationClip>());
        }

        // The Project entry: the selected clips and the clips in selected folders, against an avatar chosen in the window.
        internal static void OpenForSelectedClips()
        {
            List<AnimationClip> selected = AnimationPathRepairScan.SelectedClips();
            Show(null, selected).noClips = selected.Count == 0;
        }

        /// <summary>The Project entry's validator: a clip or a folder is selected.</summary>
        internal static bool ClipsOrFoldersSelected()
        {
            return Selection.objects.Any(o => o is AnimationClip || AssetDatabase.IsValidFolder(AssetDatabase.GetAssetPath(o)));
        }

        private static AnimationPathRepairWindow Show(GameObject avatar, List<AnimationClip> chosen)
        {
            var window = ToolWindow.Open<AnimationPathRepairWindow>(AnimationPathRepair.Title);
            window.titleContent = new GUIContent(AnimationPathRepair.Title);
            window.minSize = new Vector2(380f, 300f);
            if (avatar != null) window.avatar = avatar;
            if (chosen != null) window.clips = chosen;
            window.result = null;
            window.noClips = false;
            window.Show();
            if (window.avatar != null) window.Scan(true);
            return window;
        }

        protected override void OnUndoRedo()
        {
            foreach (AnimationClip clip in repaired.Where(c => c != null)) AssetDatabase.SaveAssetIfDirty(clip);
            if (avatar == null) result = null;
            if (result != null && AnimationPathRepairScan.State(avatar.transform, clips) != scanned) Scan(false);
            else if (result != null) ApplyChoices();
            Repaint();
        }

        private void OnHierarchyChange()
        {
            Repaint();
        }

        private void OnProjectChange()
        {
            Repaint();
        }

        // Whether an object or clip in the list was deleted since the scan.
        private bool Outdated()
        {
            return result.Broken.Any(row => row.Root.Owner == null || row.Clips.Any(c => c == null) || row.Suggestions.Any(t => t == null) ||
                !ReferenceEquals(row.Chosen, null) && row.Chosen == null);
        }

        private void OnGUI()
        {
            if (RiryToolGUI.Stopped()) return;
            if (Event.current.type == EventType.Layout && result != null && avatar != null && Outdated()) Scan(false);
            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.HorizontalScope())
            {
                var picked = (GameObject)EditorGUILayout.ObjectField(new GUIContent("Avatar", "The avatar the paths are checked on (a scene object)."),
                    avatar, typeof(GameObject), true);
                if (GUILayout.Button("Use selection", GUILayout.Width(100f)))
                {
                    Transform root = AnimationPathRepairScan.AvatarOf(Selection.activeGameObject);
                    if (root != null) picked = root.gameObject;
                }
                if (picked != avatar)
                {
                    Undo.RecordObject(this, "Change Animation Path Repair avatar");
                    refused = picked != null && EditorUtility.IsPersistent(picked);
                    avatar = refused ? null : picked;
                    choices.Clear();
                    result = null;
                }
            }
            if (clips.Count > 0)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(new GUIContent("Clips: " + clips.Count + " chosen in the Project window",
                        string.Join("\n", clips.Where(c => c != null).Select(c => c.name))), GUILayout.MinWidth(0f));
                    if (GUILayout.Button(new GUIContent("Clear", "Check the avatar's controllers instead."), GUILayout.Width(60f)))
                    {
                        Undo.RecordObject(this, "Clear Animation Path Repair clips");
                        clips.Clear();
                        result = null;
                    }
                }
            }
            else EditorGUILayout.LabelField("Clips: the avatar's controllers (descriptor, VRCFury Full Controllers, Modular Avatar Merge Animators)", EditorStyles.wordWrappedMiniLabel);
            if (noClips) EditorGUILayout.HelpBox("The selected items have no animation clips; the avatar's controllers are checked instead.", MessageType.Info);
            if (avatar == null)
            {
                if (refused) EditorGUILayout.HelpBox("That is a prefab in the project; choose an avatar in the scene.", MessageType.Warning);
                else EditorGUILayout.HelpBox("Choose an avatar in the scene (Use selection takes the selected object's avatar).", MessageType.Info);
                return;
            }
            if (GUILayout.Button("Scan", GUILayout.Height(24f))) Scan(true);
            if (result == null) return;
            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField(result.Clips + " clip(s) checked, " + result.Broken.Count + " path(s) reach nothing", EditorStyles.boldLabel);
            if (result.ReadOnly.Count > 0)
                EditorGUILayout.HelpBox(result.ReadOnly.Count + " clip(s) were not checked because they can't be changed: " +
                    ReadOnlyReasons() + ".", MessageType.None);
            EditorGUILayout.LabelField("Only objects and components are checked, not blendshapes, material slots or material properties.",
                EditorStyles.wordWrappedMiniLabel);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (AnimationPathRepair.Broken row in result.Broken) DrawRow(row);
            EditorGUILayout.EndScrollView();
            int ready = result.Broken.Count(AnimationPathRepairApply.Ready);
            using (new EditorGUI.DisabledScope(ready == 0))
            {
                if (GUILayout.Button("Repair " + ready + " path(s)", GUILayout.Height(28f))) Repair();
            }
        }

        // "2 in a package, 1 write-protected".
        private string ReadOnlyReasons()
        {
            return string.Join(", ", result.ReadOnly.GroupBy(c => c.Value).Select(g => g.Count() + " " + g.Key));
        }

        private void DrawRow(AnimationPathRepair.Broken row)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                string path = row.Path.Length == 0 ? "(root)" : row.Path;
                // Both may be long; they are cut at the front rather than making the list scroll sideways.
                RiryToolGUI.CutLabel(path + "  —  " + row.Clips.Count + " clip(s)",
                    path + "\n\n" + string.Join("\n", row.Clips.Select(c => c.name)), EditorStyles.boldLabel);
                RiryToolGUI.CutLabel(row.Root.Label, row.Root.Label, EditorStyles.miniLabel);
                if (row.Missing != null) EditorGUILayout.LabelField("The object is there, but has no " + row.Missing + ".", EditorStyles.wordWrappedMiniLabel);
                var options = new List<string> { "Leave as is" };
                options.AddRange(row.Suggestions.Select(t => Relative(t, row.Root.Avatar)));
                int current = row.Chosen == null ? 0 : row.Suggestions.IndexOf(row.Chosen) + 1;
                if (current == 0 && row.Chosen != null) options.Add("Other: " + Relative(row.Chosen, row.Root.Avatar));
                int shown = current == 0 && row.Chosen != null ? options.Count - 1 : current;
                int chosen = EditorGUILayout.Popup(new GUIContent("Move to", "Objects with the same or a similar name.\n\nNow: " + options[shown]),
                    shown, options.Select(o => o.Replace("/", "∕")).ToArray()); // U+2215: a "/" would open a submenu per object level
                if (chosen != shown) Choose(row, chosen == 0 ? null : chosen <= row.Suggestions.Count ? row.Suggestions[chosen - 1] : row.Chosen);
                var other = (Transform)EditorGUILayout.ObjectField(new GUIContent("Or pick", "An object in the avatar; it needs the component the clip animates."), null, typeof(Transform), true);
                if (other != null) Choose(row, other);
                if (row.Chosen == null) return;
                string lacks = AnimationPathRepairScan.MissingOn(row.Chosen, row.Types);
                if (AnimationPathRepairApply.PathTo(row.Root, row.Chosen) == null)
                    EditorGUILayout.HelpBox(row.Chosen.name + " is outside what " + row.Root.Label + " can reach; it is left as it is.", MessageType.Warning);
                else if (lacks != null)
                    EditorGUILayout.HelpBox(row.Chosen.name + " has no " + lacks + (AnimationPathRepairApply.Ready(row) ? "; those curves will still reach nothing."
                        : "; it is left as it is."), MessageType.Warning);
            }
        }

        private Choice ChoiceOf(AnimationPathRepair.Broken row)
        {
            return choices.Find(c => c.Owner == row.Root.Owner && c.Path == row.Path);
        }

        private void Choose(AnimationPathRepair.Broken row, Transform target)
        {
            Undo.RecordObject(this, "Choose Animation Path Repair target");
            Choice choice = ChoiceOf(row);
            if (choice == null) choices.Add(choice = new Choice { Owner = row.Root.Owner, Path = row.Path });
            choice.Target = target;
            row.Chosen = target;
        }

        // The user's choice per row, or the best suggestion.
        private void ApplyChoices()
        {
            foreach (AnimationPathRepair.Broken row in result.Broken)
            {
                Choice choice = ChoiceOf(row);
                row.Chosen = choice != null ? choice.Target : row.Suggestions.FirstOrDefault();
            }
        }

        private static string Relative(Transform target, Transform avatar)
        {
            return avatar != null && (target == avatar || target.IsChildOf(avatar))
                ? (target == avatar ? avatar.name : avatar.name + "/" + AnimationUtility.CalculateTransformPath(target, avatar))
                : HierarchyPath.Of(target);
        }

        // logged: a scan the user asked for writes its summary; the rescans after a repair or an Undo do not.
        private void Scan(bool logged)
        {
            Transform root = avatar.transform;
            result = clips.Count > 0 ? AnimationPathRepairScan.FromClips(clips, root) : AnimationPathRepairScan.FromAvatar(root);
            scanned = AnimationPathRepairScan.State(root, clips);
            ApplyChoices();
            // Rows Repair would move come first; the order stays while choices are edited.
            List<AnimationPathRepair.Broken> ordered = result.Broken.OrderBy(r => !AnimationPathRepairApply.Ready(r)).ToList();
            result.Broken.Clear();
            result.Broken.AddRange(ordered);
            GUI.FocusControl(null);
            if (!logged) return;
            RiryLog.Info(RiryLog.AnimationPathRepair, "Scanned " + avatar.name + ": " + result.Clips + " clip(s) checked, " + result.Broken.Count +
                " path(s) reach nothing" + (result.ReadOnly.Count > 0 ? ", " + result.ReadOnly.Count + " read-only clip(s) not checked (" + ReadOnlyReasons() + ")" : "") + ".", avatar);
        }

        private void Repair()
        {
            List<string> changes = AnimationPathRepairApply.Repair(result.Broken, out int paths, out List<AnimationClip> changed);
            repaired = repaired.Union(changed).ToList();
            if (changes.Count > 0) RiryLog.Info(RiryLog.AnimationPathRepair, "Moved " + paths + " path(s) in " + changed.Count + " clip(s):\n" + string.Join("\n", changes));
            else RiryLog.Info(RiryLog.AnimationPathRepair, "Repair moved no paths: the chosen paths are right by now, or their objects can't be reached.");
            Scan(false);
        }
    }
}

// ============================================================================
// GLOSSARY: Animation Path Repair window
// ============================================================================
//
// AnimationPathRepairWindow (this file)
//   avatar / clips           The avatar (a scene object) and, from the Project window, the clips checked against it (empty:
//                            the avatar's controllers). Clear goes back to the controllers.
//   Open / OpenForSelection / OpenForSelectedClips  Menu bar; Hierarchy (the selection's avatar, scanned at once); Project
//                            (the selected clips and the clips in selected folders).
//   ClipsOrFoldersSelected   The Project entry's validator.
//   refused                  A prefab was dropped into Avatar: the window says so.
//   noClips                  The Project selection had no clips: the window says so.
//   Scan(logged)             Scans, puts the rows Repair would move first, and logs the summary when the user asked for it.
//   OnUndoRedo               Saves the repaired clips and after Undo or Redo, when there was a result, scans
//                            again if the avatar or a clip changed (scanned), else only puts the choices back.
//   OnHierarchyChange / OnProjectChange / Outdated  Redraw; a deleted object or clip in the list starts a new scan first.
//   ReadOnlyReasons()        How many clips weren't checked, per reason.
//   DrawRow                  Path and clip count (clip names in the tooltip), the root's label, Move to (Leave as is, the
//                            suggestions, or the object picked in Or pick), what the object at the path lacks, a warning when
//                            the chosen object is out of reach or lacks an animated component.
//   repaired                 The clips Repair changed, saved again by OnUndoRedo.
//   Choice / choices         What was chosen per path and Owner (null Target: Leave as is); emptied with a new avatar.
//   ChoiceOf / Choose / ApplyChoices  Finds a row's choice; stores one; puts them (or the best suggestion) in the rows.
//   Repair                   AnimationPathRepairApply.Repair, logs the changes, scans again.
// ============================================================================
