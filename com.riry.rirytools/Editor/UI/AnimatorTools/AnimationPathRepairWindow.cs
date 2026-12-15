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
        [NonSerialized] private AnimationPathRepair.Result result;

        internal static void Open()
        {
            Show(null, null);
        }

        // The Hierarchy entry: the selection's avatar.
        internal static void OpenForSelection()
        {
            Transform root = AnimationPathRepairScan.AvatarOf(Selection.activeGameObject);
            Show(root != null ? root.gameObject : null, null);
        }

        // The Project entry: the selected clips and the clips in selected folders, against an avatar chosen in the window.
        internal static void OpenForSelectedClips()
        {
            Show(null, AnimationPathRepairScan.SelectedClips());
        }

        /// <summary>The Project entry's validator: a clip or a folder is selected.</summary>
        internal static bool ClipsOrFoldersSelected()
        {
            return Selection.objects.Any(o => o is AnimationClip || AssetDatabase.IsValidFolder(AssetDatabase.GetAssetPath(o)));
        }

        private static void Show(GameObject avatar, List<AnimationClip> chosen)
        {
            var window = GetWindow<AnimationPathRepairWindow>();
            window.titleContent = new GUIContent(AnimationPathRepair.Title);
            if (avatar != null) window.avatar = avatar;
            if (chosen != null) window.clips = chosen;
            window.result = null;
            window.Show();
            if (window.avatar != null) window.Scan(true);
        }

        protected override void OnUndoRedo()
        {
            if (result != null && avatar != null) Scan(false);
            Repaint();
        }

        private void OnGUI()
        {
            if (RiryToolGUI.Stopped()) return;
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
                    avatar = picked != null && !EditorUtility.IsPersistent(picked) ? picked : null;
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
                        clips.Clear();
                        result = null;
                    }
                }
            }
            else EditorGUILayout.LabelField("Clips: the avatar's controllers (descriptor, VRCFury, Modular Avatar)", EditorStyles.wordWrappedMiniLabel);
            if (avatar == null)
            {
                EditorGUILayout.HelpBox("Choose an avatar in the scene (Use selection takes the selected object's avatar).", MessageType.Info);
                return;
            }
            if (GUILayout.Button("Scan", GUILayout.Height(24f))) Scan(true);
            if (result == null) return;
            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField(result.Clips + " clip(s) checked, " + result.Broken.Count + " path(s) reach nothing", EditorStyles.boldLabel);
            if (result.ReadOnly.Count > 0)
                EditorGUILayout.HelpBox(result.ReadOnly.Count + " clip(s) inside models were not checked: they are read-only.", MessageType.None);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (AnimationPathRepair.Broken row in result.Broken) DrawRow(row);
            EditorGUILayout.EndScrollView();
            int ready = result.Broken.Count(r => AnimationPathRepairApply.PathTo(r.Root, r.Chosen) != null);
            using (new EditorGUI.DisabledScope(ready == 0))
            {
                if (GUILayout.Button("Repair " + ready + " path(s)", GUILayout.Height(28f))) Repair();
            }
        }

        private void DrawRow(AnimationPathRepair.Broken row)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                string path = row.Path.Length == 0 ? "(root)" : row.Path;
                EditorGUILayout.LabelField(new GUIContent(path + "  —  " + row.Clips.Count + " clip(s)",
                    string.Join("\n", row.Clips.Select(c => c.name))), EditorStyles.boldLabel, GUILayout.MinWidth(0f));
                // Both may be long; they are cut off rather than making the list scroll sideways.
                EditorGUILayout.LabelField(new GUIContent(row.Root.Label, row.Root.Label), EditorStyles.miniLabel, GUILayout.MinWidth(0f));
                var options = new List<string> { "Leave as is" };
                options.AddRange(row.Suggestions.Select(t => Relative(t, row.Root.Avatar)));
                int current = row.Chosen == null ? 0 : row.Suggestions.IndexOf(row.Chosen) + 1;
                if (current == 0 && row.Chosen != null) options.Add("Other: " + Relative(row.Chosen, row.Root.Avatar));
                int shown = current == 0 && row.Chosen != null ? options.Count - 1 : current;
                int chosen = EditorGUILayout.Popup(new GUIContent("Move to", "The closest existing objects, best first."), shown, options.ToArray());
                if (chosen != shown) row.Chosen = chosen == 0 ? null : chosen <= row.Suggestions.Count ? row.Suggestions[chosen - 1] : row.Chosen;
                var other = (Transform)EditorGUILayout.ObjectField(new GUIContent("Or pick", "Any object in the avatar."), null, typeof(Transform), true);
                if (other != null) row.Chosen = other;
                if (row.Chosen != null && AnimationPathRepairApply.PathTo(row.Root, row.Chosen) == null)
                    EditorGUILayout.HelpBox(row.Chosen.name + " is outside what " + row.Root.Label + " can reach; it is left as it is.", MessageType.Warning);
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
            GUI.FocusControl(null);
            if (!logged) return;
            RiryLog.Info(RiryLog.AnimationPathRepair, "Scanned " + avatar.name + ": " + result.Clips + " clip(s) checked, " + result.Broken.Count +
                " path(s) reach nothing" + (result.ReadOnly.Count > 0 ? ", " + result.ReadOnly.Count + " read-only clip(s) inside models not checked" : "") + ".", avatar);
        }

        private void Repair()
        {
            List<string> changes = AnimationPathRepairApply.Repair(result.Broken);
            if (changes.Count > 0) RiryLog.Info(RiryLog.AnimationPathRepair, "Moved " + changes.Count + " path(s):\n" + string.Join("\n", changes));
            else RiryLog.Info(RiryLog.AnimationPathRepair, "Repair moved no paths: no chosen target could be reached.");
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
//   OnUndoRedo               Scans again after Undo or Redo when there was a result.
//   DrawRow                  Path and clip count (clip names in the tooltip), the root's label, Move to (Leave as is, the
//                            suggestions, or the object picked in Or pick), a warning when the object is out of reach.
//   Repair                   AnimationPathRepairApply.Repair, logs the changes, scans again.
// ============================================================================
