using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Draws one Blendshape Sync job (BlendshapeSyncJob) inside the job popup (BlendshapeSyncJobWindow); the job holds
    /// the state and runs the passes. A glossary is at the bottom.
    /// </summary>
    internal static partial class BlendshapeSyncWindow
    {
        /// <summary>Draws one job in host (the job popup); scroll is the host's scroll position.</summary>
        internal static void Draw(BlendshapeSyncJob job, EditorWindow host, ref Vector2 scroll)
        {
            if (RiryToolGUI.Stopped()) return;
            string paused = BlendshapeSyncJob.GetPauseReason();
            if (!string.IsNullOrEmpty(paused))
                EditorGUILayout.HelpBox("Paused: " + paused, MessageType.Info);

            using (new EditorGUI.DisabledScope(!string.IsNullOrEmpty(paused) || job.Busy))
            {
                scroll = EditorGUILayout.BeginScrollView(scroll);
                EditorGUI.BeginChangeCheck();
                // Blank keeps the default name, shown in grey.
                string typed = EditorGUILayout.TextField(new GUIContent("Job name", "Blank uses the default: the master and its child count."), job.JobName);
                if (string.IsNullOrEmpty(typed) && Event.current.type == EventType.Repaint)
                {
                    Rect field = GUILayoutUtility.GetLastRect();
                    field.xMin += EditorGUIUtility.labelWidth + 2f;
                    EditorGUI.LabelField(field, job.DisplayName, EditorStyles.centeredGreyMiniLabel);
                }
                if (typed != job.JobName)
                {
                    Undo.RecordObject(job, BlendshapeSyncJob.SettingsUndo);
                    job.JobName = typed;
                }
                SkinnedMeshRenderer selected = (SkinnedMeshRenderer)EditorGUILayout.ObjectField(
                    "Master", job.MasterRenderer, typeof(SkinnedMeshRenderer), true);
                if (selected != job.MasterRenderer && Assign(job, host, selected, -1))
                {
                    Undo.RecordObject(job, BlendshapeSyncJob.SettingsUndo);
                    job.MasterRenderer = selected;
                    job.CaptureOriginal(selected);
                }
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Children", EditorStyles.boldLabel);
                job.EnsureChildRow();
                int removeChild = -1;
                // Render the current rows; add a new empty row after this layout.
                List<BlendshapeSyncJob.ChildEntry> children = job.Children;
                int rowCount = children.Count;
                for (int i = 0; i < rowCount; i++)
                {
                    BlendshapeSyncJob.ChildEntry child = children[i];
                    using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                    {
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            selected = (SkinnedMeshRenderer)EditorGUILayout.ObjectField(
                                "Child " + (i + 1), child.Renderer, typeof(SkinnedMeshRenderer), true);
                            if (selected != child.Renderer && Assign(job, host, selected, i))
                            {
                                Undo.RecordObject(job, BlendshapeSyncJob.SettingsUndo);
                                child.Renderer = selected;
                                job.CaptureOriginal(selected);
                            }
                            if (GUILayout.Button("Remove", GUILayout.Width(65))) removeChild = i;
                        }
                        child.Expanded = EditorGUILayout.Foldout(child.Expanded, "Manual link", true);
                        if (child.Expanded) DrawManualLinks(job, child);
                    }
                }
                if (removeChild >= 0)
                {
                    Undo.RecordObject(job, BlendshapeSyncJob.SettingsUndo);
                    children.RemoveAt(removeChild);
                }
                job.EnsureChildRow();
                if (EditorGUI.EndChangeCheck() || removeChild >= 0) BlendshapeSyncJobs.RefreshPlans();
                EditorGUILayout.EndScrollView();

                using (new EditorGUILayout.HorizontalScope())
                {
                    bool automatic = EditorGUILayout.ToggleLeft("Run automatically", job.Auto);
                    if (automatic != job.Auto)
                    {
                        Undo.RecordObject(job, BlendshapeSyncJob.SettingsUndo);
                        job.Auto = automatic;
                    }
                    bool exact = GUILayout.Toggle(job.CaseSensitive,
                        new GUIContent("Case-sensitive", "Match blendshape names exactly, including case."),
                        "Button", GUILayout.Width(100));
                    if (exact != job.CaseSensitive)
                    {
                        Undo.RecordObject(job, BlendshapeSyncJob.SettingsUndo);
                        job.CaseSensitive = exact;
                        job.InvalidatePlan();
                    }
                }
                EditorGUILayout.LabelField(job.CaseSensitive
                    ? "Exact name matching, including case."
                    : "Literal name matching, ignoring case.", EditorStyles.miniLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Sync Now")) job.SyncNow();
                    using (new EditorGUI.DisabledScope(!job.HasOriginals))
                    {
                        if (GUILayout.Button("Set All to Original")) job.RestoreOriginals();
                    }
                }
            }
            if (!string.IsNullOrEmpty(job.Problem))
                EditorGUILayout.HelpBox(job.Problem, MessageType.Warning);
            EditorGUILayout.HelpBox(job.Result ?? "Assign meshes to begin.", MessageType.Info);
            EditorGUILayout.LabelField(
                "Original values belong to the job and are lost when it is removed.", EditorStyles.wordWrappedMiniLabel);
        }

        // CanAssign, with its refusal shown as a notification in host.
        private static bool Assign(BlendshapeSyncJob job, EditorWindow host, SkinnedMeshRenderer renderer, int childIndex)
        {
            if (job.CanAssign(renderer, childIndex)) return true;
            if (host != null && !string.IsNullOrEmpty(job.LastRefusal)) host.ShowNotification(new GUIContent(job.LastRefusal));
            job.LastRefusal = null;
            return false;
        }

        private static void DrawManualLinks(BlendshapeSyncJob job, BlendshapeSyncJob.ChildEntry child)
        {
            if (child.Links == null) child.Links = new List<BlendshapeNameMatch.ManualLink>();
            BlendshapeSyncJob.EnsureLinkRow(child);
            int remove = -1;
            float fieldWidth = Mathf.Max(40f, (EditorGUIUtility.currentViewWidth - 108f) / 2f);
            for (int i = 0; i < child.Links.Count; i++)
            {
                BlendshapeNameMatch.ManualLink link = child.Links[i];
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUILayout.VerticalScope(GUILayout.Width(fieldWidth)))
                    {
                        EditorGUILayout.LabelField(new GUIContent("Source", "Name on the master."),
                            EditorStyles.miniLabel, GUILayout.MinWidth(0f));
                        link.Source = RiryToolGUI.Set(job, BlendshapeSyncJob.SettingsUndo, link.Source, EditorGUILayout.DelayedTextField(link.Source, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true)));
                    }
                    using (new EditorGUILayout.VerticalScope(GUILayout.Width(fieldWidth)))
                    {
                        EditorGUILayout.LabelField(new GUIContent("Destination", "Name on this child."),
                            EditorStyles.miniLabel, GUILayout.MinWidth(0f));
                        link.Destination = RiryToolGUI.Set(job, BlendshapeSyncJob.SettingsUndo, link.Destination, EditorGUILayout.DelayedTextField(link.Destination, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true)));
                    }
                    if (GUILayout.Button("X", GUILayout.Width(22))) remove = i;
                }
            }
            if (remove >= 0)
            {
                Undo.RecordObject(job, BlendshapeSyncJob.SettingsUndo);
                child.Links.RemoveAt(remove);
                job.InvalidatePlan();
            }
            BlendshapeSyncJob.EnsureLinkRow(child);
        }
    }
}

// ============================================================================
// GLOSSARY: Blendshape Sync window: drawing
// BlendshapeSyncWindow is a static drawing class: UI/BlendshapeSync/BlendshapeSyncWindow(.UI).cs.
// ============================================================================
//
// BlendshapeSyncWindow (this part)
//   Draw(job, host, scroll)    Job name, Master field, child rows, toggles, buttons and messages; edits are recorded on
//                              the job for Undo.
//   Assign(job, host, renderer, index)  BlendshapeSyncJob.CanAssign; a refusal becomes host's notification.
//   DrawManualLinks(job, child) Source/Destination rows for one child.
