using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// The popup for one Blendshape Sync job (Add Job, Edit): it draws the job (BlendshapeSyncWindow.Draw).
    /// Closing it keeps the job running (Editor/BlendshapeSync/BlendshapeSyncJobs.cs).
    /// </summary>
    internal sealed class BlendshapeSyncJobWindow : EditorWindow
    {
        [SerializeField] private BlendshapeSyncJob job;
        private Vector2 scroll;

        internal static void Open(BlendshapeSyncJob job)
        {
            // One popup per job: Edit on an open job brings its popup forward.
            foreach (BlendshapeSyncJobWindow open in Resources.FindObjectsOfTypeAll<BlendshapeSyncJobWindow>())
            {
                if (open.job != job) continue;
                open.Focus();
                return;
            }
            var window = CreateInstance<BlendshapeSyncJobWindow>();
            window.job = job;
            window.titleContent = new GUIContent("Blendshape Sync Job");
            window.minSize = new Vector2(440f, 320f);
            window.ShowUtility();
        }

        /// <summary>Add Job: a new job (with master as its master, when it can be one) in its popup.</summary>
        internal static void OpenNew(SkinnedMeshRenderer master = null)
        {
            Open(BlendshapeSyncJobs.Create(master));
        }

        private void OnGUI()
        {
            if (RiryToolGUI.Stopped()) return;
            if (job == null)
            {
                Close();
                return;
            }
            BlendshapeSyncWindow.Draw(job, this, ref scroll);
            if (GUI.changed) BlendshapeSyncJobs.SaveSoon();
        }

        private void OnInspectorUpdate()
        {
            if (StopAllToolScripts.Active) return;
            Repaint();
        }

        private void OnDestroy()
        {
            if (job != null) BlendshapeSyncJobs.SaveAll();
        }
    }
}

// ============================================================================
// GLOSSARY: Blendshape Sync job popup
// ============================================================================
//
// BlendshapeSyncJobWindow (this file): the job popup (Add Job: OpenNew; Edit: Open); draws the job; closing keeps the job.
