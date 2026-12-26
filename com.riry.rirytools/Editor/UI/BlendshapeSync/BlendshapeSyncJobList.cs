using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>The Main Menu's General Tools > Blendshape Sync sub-tab: the running jobs, and Add Job.</summary>
    internal static class BlendshapeSyncJobList
    {
        // The window width a job's row fits on one line in: its fixed widths (495), spacing and padding, plus a buffer.
        private const float WideRow = 570f;

        internal static void Draw()
        {
            string paused = BlendshapeSyncJob.GetPauseReason();
            if (paused != null) EditorGUILayout.HelpBox("Paused: " + paused, MessageType.Info);
            List<BlendshapeSyncJob> jobs = BlendshapeSyncJobs.All();
            if (jobs.Count == 0)
                EditorGUILayout.HelpBox("No Blendshape Sync jobs. Add Job sets a master mesh and the meshes that follow it.",
                    MessageType.Info);
            foreach (BlendshapeSyncJob job in jobs)
            {
                // Narrower than the row needs (a docked window can be any size): the name on one line
                // and the buttons on the next, instead of cutting off Remove.
                bool wide = EditorGUIUtility.currentViewWidth >= WideRow;
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                using (new EditorGUILayout.HorizontalScope())
                {
                    string name = job.DisplayName;
                    EditorGUILayout.LabelField(new GUIContent(name, job.Problem), GUILayout.MinWidth(120f));
                    if (!wide)
                    {
                        EditorGUILayout.EndHorizontal();
                        EditorGUILayout.BeginHorizontal();
                        GUILayout.FlexibleSpace();
                    }
                    bool auto = GUILayout.Toggle(job.Auto, new GUIContent("Auto", "Sync automatically."), GUILayout.Width(50f));
                    if (auto != job.Auto)
                    {
                        Undo.RecordObject(job, BlendshapeSyncJob.SettingsUndo);
                        job.Auto = auto;
                        BlendshapeSyncJobs.SaveAll();
                    }
                    using (new EditorGUI.DisabledScope(paused != null))
                        if (GUILayout.Button("Sync Now", GUILayout.Width(80f))) job.RunSync();
                    if (GUILayout.Button("Edit", GUILayout.Width(50f))) BlendshapeSyncJobWindow.Open(job);
                    if (EditorGUIUtility.currentViewWidth < 450f)
                    {
                        EditorGUILayout.EndHorizontal();
                        EditorGUILayout.BeginHorizontal();
                        GUILayout.FlexibleSpace();
                    }
                    using (new EditorGUI.DisabledScope(paused != null || !job.HasOriginals))
                    {
                        if (GUILayout.Button("Set All to Original", GUILayout.Width(130f))) job.RunRestore();
                    }
                    if (GUILayout.Button("Remove", GUILayout.Width(65f)))
                    {
                        // Ctrl+Z can't bring a job back, and its original weights go with it.
                        if (EditorUtility.DisplayDialog("Blendshape Sync", "Remove job " + job.JobNumber + " (" + name + ")?" +
                                (job.HasOriginals ? "\n\nIts original weights (Set All to Original) are lost with it." : "") +
                                "\n\nCtrl+Z can't bring the job back. The renderers' current weights stay.", "Remove", "Cancel"))
                            BlendshapeSyncJobs.Remove(job);
                        GUIUtility.ExitGUI();
                    }
                }
            }
            EditorGUILayout.Space(4f);
            if (GUILayout.Button("Add Job", GUILayout.Height(24f))) BlendshapeSyncJobWindow.OpenNew();
        }
    }
}

// ============================================================================
// GLOSSARY: Blendshape Sync job list (Main Menu tab)
// ============================================================================
//
// BlendshapeSyncJobList (this file): the Main Menu tab: one row per job (master > children, Auto, Sync Now,
//   Edit, Set All to Original, Remove (asks first: not undoable, its originals go with it)), then Add Job. Below WideRow
//   (570) window width the buttons go on a second line.
