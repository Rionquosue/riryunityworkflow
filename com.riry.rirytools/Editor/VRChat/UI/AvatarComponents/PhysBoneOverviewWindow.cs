using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.SDKBase.Validation.Performance;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// General Tools > PhysBone and Contact Overview: the avatar, the SDK's counts for PC and Quest against their ranks, and
    /// every PhysBone, PhysBone Collider and Contact with Select. Scan: PhysBoneOverviewScan; removal: PhysBoneOverviewApply.
    /// </summary>
    internal sealed class PhysBoneOverviewWindow : RiryToolUndoWindow
    {
        private static GUIStyle Label(bool flagged)
        {
            if (!flagged) return EditorStyles.label;
            var style = new GUIStyle(EditorStyles.label);
            style.normal.textColor = EditorGUIUtility.isProSkin ? new Color(1f, 0.55f, 0.55f) : new Color(0.7f, 0f, 0f);
            return style;
        }
        private const float LabelPadding = 8f;

        [SerializeField] private GameObject avatar;
        [SerializeField] private Vector2 scroll;
        [SerializeField] private bool showBones = true;
        [SerializeField] private bool showColliders;
        [SerializeField] private bool showContacts;
        [NonSerialized] private PhysBoneOverview.Result result;

        /// <summary>The window with the selection's avatar (scanned at once), or empty when selected is null.</summary>
        internal static void Open(GameObject selected)
        {
            var window = ToolWindow.Open<PhysBoneOverviewWindow>(PhysBoneOverview.Title);
            window.minSize = new Vector2(440f, 400f);
            window.titleContent = new GUIContent(PhysBoneOverview.Title);
            window.avatar = null;
            window.result = null;
            Transform root = selected == null || EditorUtility.IsPersistent(selected) ? null : PhysBoneOverviewScan.AvatarOf(selected);
            if (root != null)
            {
                window.avatar = root.gameObject;
                window.Scan(true);
            }
            window.Show();
        }

        protected override void OnUndoRedo()
        {
            scanPending = result != null && avatar != null;
            Repaint();
        }

        private bool scanPending;

        private void OnGUI()
        {
            if (RiryToolGUI.Stopped()) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                result = null;
                EditorGUILayout.HelpBox("Exit Play Mode to scan without changing the PhysBone rest pose.", MessageType.Info);
                return;
            }
            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.HorizontalScope())
            {
                var picked = (GameObject)EditorGUILayout.ObjectField(new GUIContent("Avatar", "The avatar to look at (a scene object)."), avatar, typeof(GameObject), true);
                if (GUILayout.Button("Use selection", GUILayout.Width(100f)))
                {
                    Transform root = PhysBoneOverviewScan.AvatarOf(Selection.activeGameObject);
                    picked = root != null && !EditorUtility.IsPersistent(root) ? root.gameObject : null;
                }
                if (picked != avatar)
                {
                    Transform root = picked != null && !EditorUtility.IsPersistent(picked) ? PhysBoneOverviewScan.AvatarOf(picked) : null;
                    avatar = root != null ? root.gameObject : null;
                    result = null;
                }
            }
            if (avatar == null)
            {
                EditorGUILayout.HelpBox("No scene avatar found. Pick an avatar or one of its children in the Hierarchy, not a prefab asset.", MessageType.Info);
                return;
            }
            if (scanPending && result != null) Scan(false);
            if (GUILayout.Button(result == null ? "Scan" : "Rescan", GUILayout.Height(24f))) Scan(true);
            if (result == null) return;
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (PhysBoneOverview.Platform platform in result.Platforms) DrawPlatform(platform);
            DrawBones();
            DrawColliders();
            DrawContacts();
            EditorGUILayout.EndScrollView();
            int flagged = result.Flagged;
            using (new EditorGUI.DisabledScope(flagged == 0))
            {
                if (GUILayout.Button(new GUIContent("Remove empty and duplicate collider entries (" + flagged + ")",
                        "Empty entries and repeats of a collider already in the same PhysBone's list; the first entry of each collider stays."),
                        GUILayout.Height(28f)))
                {
                    Scan(false);
                    if (result == null || result.Flagged == 0) return;
                    int removed = PhysBoneOverviewApply.RemoveFlagged(result.Bones);
                    if (removed == 0) return;
                    RiryLog.Info(RiryLog.PhysBoneOverview, "Removed " + removed + " empty or duplicate collider entr" + (removed == 1 ? "y" : "ies") + " on " + avatar.name + ".");
                    Scan(false);
                }
            }
        }

        private static void DrawPlatform(PhysBoneOverview.Platform platform)
        {
            EditorGUILayout.LabelField(platform.Name, EditorStyles.boldLabel);
            // The labels are wider than the default label width ("PhysBone affected transforms"): sized to the longest.
            float labelWidth = EditorGUIUtility.labelWidth;
            foreach (PhysBoneOverview.Count count in platform.Counts)
                EditorGUIUtility.labelWidth = Mathf.Max(EditorGUIUtility.labelWidth, EditorStyles.label.CalcSize(new GUIContent(count.Label)).x + LabelPadding);
            foreach (PhysBoneOverview.Count count in platform.Counts)
            {
                string limits = "Excellent " + count.Limits[0] + ", Good " + count.Limits[1] + ", Medium " + count.Limits[2] + ", Poor " + count.Limits[3] +
                    "; more is Very Poor.";
                EditorGUILayout.LabelField(new GUIContent(count.Label, limits),
                    new GUIContent(count.Value + "  —  " + Rank(count.Rating), limits), Label(count.Rating == PerformanceRating.VeryPoor));
            }
            EditorGUIUtility.labelWidth = labelWidth;
            EditorGUILayout.Space(4f);
        }

        private static string Rank(PerformanceRating rating)
        {
            return rating == PerformanceRating.VeryPoor ? "Very Poor" : rating == PerformanceRating.None ? "Excellent" : rating.ToString();
        }

        private void DrawBones()
        {
            showBones = EditorGUILayout.Foldout(showBones, "PhysBones (" + result.Bones.Count + ")", true);
            if (!showBones) return;
            foreach (PhysBoneOverview.Bone bone in result.Bones.Where(b => b.Component != null))
            {
                string flags = (bone.Empty > 0 ? ", " + bone.Empty + " empty" : "") + (bone.Duplicates > 0 ? ", " + bone.Duplicates + " duplicate" : "");
                string root = bone.Root != null && bone.Root != bone.Component.transform ? " (root " + bone.Root.name + ")" : "";
                Row(bone.Component, bone.Component.gameObject.name + root + "  —  " + bone.Transforms + " transforms, " + bone.Colliders + " colliders, " +
                    bone.CollisionChecks + " checks" + flags + (bone.EditorOnly ? "  (EditorOnly, not counted)" : ""), flags.Length > 0);
            }
        }

        private void DrawColliders()
        {
            showColliders = EditorGUILayout.Foldout(showColliders, "PhysBone Colliders (" + result.Colliders.Count + ")", true);
            if (!showColliders) return;
            foreach (PhysBoneOverview.Collider collider in result.Colliders.Where(c => c.Component != null))
            {
                Row(collider.Component, collider.Component.gameObject.name + "  —  used by " + collider.UsedBy.Count + " PhysBone(s)" +
                    (collider.Counted ? "" : collider.EditorOnly ? "  (EditorOnly, not counted)" : "  (unused, not counted)"), false);
            }
        }

        private void DrawContacts()
        {
            showContacts = EditorGUILayout.Foldout(showContacts, "Contacts (" + result.Contacts.Count + ")", true);
            if (!showContacts) return;
            foreach (PhysBoneOverview.Contact contact in result.Contacts.Where(c => c.Component != null))
            {
                string kind = contact.Receiver ? "Receiver" + (contact.Parameter.Length > 0 ? ", " + contact.Parameter : "") : "Sender";
                Row(contact.Component, contact.Component.gameObject.name + "  —  " + kind + (contact.EditorOnly ? "  (EditorOnly, not counted)" : contact.LocalOnly ? "  (Local Only, not counted)" : ""), false);
            }
        }

        private static void Row(Component component, string text, bool flagged)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(new GUIContent(text, text + "\n" + HierarchyPath.Of(component.transform)), Label(flagged), GUILayout.MinWidth(0f));
                if (GUILayout.Button("Select", GUILayout.Width(60f)))
                {
                    Selection.activeObject = component.gameObject;
                    EditorGUIUtility.PingObject(component.gameObject);
                }
            }
        }

        // logged: a scan the user asked for writes its summary; the rescans after a removal or an Undo do not.
        private void Scan(bool logged)
        {
            scanPending = false;
            result = PhysBoneOverviewScan.Scan(avatar.transform);
            if (result == null) return;
            if (Event.current != null) GUI.FocusControl(null);
            if (!logged) return;
            RiryLog.Info(RiryLog.PhysBoneOverview, "Scanned " + avatar.name + ": " + result.Bones.Count + " PhysBone(s), " + result.Colliders.Count + " collider(s), " +
                result.Contacts.Count + " contact(s), " + result.Flagged + " empty or duplicate collider entr" + (result.Flagged == 1 ? "y" : "ies") + ".", avatar);
        }
    }
}

// ============================================================================
// GLOSSARY: PhysBone and Contact Overview window
// ============================================================================
//
// PhysBoneOverviewWindow (this file)
//   Open(selected)           The window; with a selection, its avatar, scanned at once. Hosted in the Main Menu's General Tools
//                            sub-tab (RiryToolsMainMenu.CreatePhysBoneOverview).
//   OnUndoRedo               Scans again after Undo or Redo when there was a result.
//   DrawPlatform             PC and Quest: each count, its rank (red when Very Poor), every rank's limit in the tooltip.
//   DrawBones / DrawColliders / DrawContacts  Foldout lists with Select; PhysBones with empty or duplicate collider entries in red.
//   Remove empty and duplicate collider entries  PhysBoneOverviewApply.RemoveFlagged, logged, then scanned again.
// ============================================================================
