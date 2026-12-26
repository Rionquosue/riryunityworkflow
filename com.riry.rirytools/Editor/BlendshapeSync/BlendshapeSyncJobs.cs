using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Blendshape Sync jobs: each job is one BlendshapeSyncJob (a master and its
    /// children), kept running unseen, so it keeps syncing after its popup closes. Jobs
    /// are saved per scene, for this user, in UserSettings/RiryTools/BlendshapeSync/
    /// &lt;scene GUID&gt;.json and come back when the scene opens. Jobs of an unsaved
    /// scene last until it closes; those of Prefab Mode stay after it. The list is in the Main Menu's
    /// Blendshape Sync tab and the popup in Editor/UI/BlendshapeSync/BlendshapeSyncJobWindow.cs.
    /// </summary>
    [InitializeOnLoad]
    internal static class BlendshapeSyncJobs
    {
        [Serializable]
        private sealed class SavedJobs
        {
            public List<BlendshapeSyncJob.SavedJob> Jobs = new List<BlendshapeSyncJob.SavedJob>();
        }

        static BlendshapeSyncJobs()
        {
            if (StopAllToolScripts.Active) return;
            EditorSceneManager.sceneOpened += (scene, mode) => Load(scene);
            EditorSceneManager.sceneClosing += (scene, removing) => Close(scene);
            EditorSceneManager.sceneSaved += scene => Save(scene);
            EditorApplication.quitting += SaveAll;
            AssemblyReloadEvents.beforeAssemblyReload += SaveAll;
            // After a start the open scenes' jobs are loaded; after a script reload they are still running.
            EditorApplication.delayCall += () =>
            {
                for (int i = 0; i < SceneManager.sceneCount; i++) Load(SceneManager.GetSceneAt(i));
            };
        }

        /// <summary>Every job, oldest first.</summary>
        internal static List<BlendshapeSyncJob> All()
        {
            var jobs = new List<BlendshapeSyncJob>();
            foreach (BlendshapeSyncJob window in Resources.FindObjectsOfTypeAll<BlendshapeSyncJob>())
            {
                // Jobs are numbered from 1.
                if ((window.hideFlags & HideFlags.DontSave) != 0 && window.JobNumber > 0) jobs.Add(window);
            }
            jobs.Sort((left, right) => left.JobNumber.CompareTo(right.JobNumber));
            return jobs;
        }

        /// <summary>A new, empty job (Add Job); master, when given, is its master if it can be one.</summary>
        internal static BlendshapeSyncJob Create(SkinnedMeshRenderer master = null)
        {
            int number = 0;
            foreach (BlendshapeSyncJob job in All()) number = Math.Max(number, job.JobNumber);
            var created = ScriptableObject.CreateInstance<BlendshapeSyncJob>();
            created.hideFlags = HideFlags.HideAndDontSave;
            created.JobNumber = number + 1;
            if (master != null) created.UseMaster(master);
            return created;
        }

        /// <summary>Add Job: Create, logged (loading saved jobs creates them without a line each).</summary>
        internal static BlendshapeSyncJob Add(SkinnedMeshRenderer master = null)
        {
            BlendshapeSyncJob added = Create(master);
            RiryLog.Info(RiryLog.BlendshapeSync, "Job " + added.JobNumber + " added" + (added.Master != null ? " with master " + added.Master.name : "") + ".",
                added.Master);
            return added;
        }

        internal static void Remove(BlendshapeSyncJob job)
        {
            // Ctrl+Z can't bring a job back, so its removal is logged with what went with it.
            RiryLog.Info(RiryLog.BlendshapeSync, "Job " + job.JobNumber + " (" + job.DisplayName + ") removed" +
                (job.HasOriginals ? "; its original weights went with it" : "") + ". The renderers' current weights stay.", job.Master);
            UnityEngine.Object.DestroyImmediate(job);
            RefreshPlans();
            SaveAll();
        }

        private const double SaveDelay = 1.0;
        private static double saveAt = -1.0;

        /// <summary>Saves once no edit has come for SaveDelay seconds: a drag or typing makes one write, not one per event.</summary>
        internal static void RefreshPlans()
        {
            foreach (var job in All()) job.InvalidatePlan();
        }

        internal static void SaveSoon()
        {
            if (saveAt < 0.0) EditorApplication.update += SaveWhenDue;
            saveAt = EditorApplication.timeSinceStartup + SaveDelay;
        }

        private static void SaveWhenDue()
        {
            if (EditorApplication.timeSinceStartup < saveAt) return;
            EditorApplication.update -= SaveWhenDue;
            saveAt = -1.0;
            SaveAll();
        }

        /// <summary>Saves the jobs of every open scene.</summary>
        internal static void SaveAll()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++) Save(SceneManager.GetSceneAt(i));
        }

        private static string FileFor(Scene scene)
        {
            return RiryToolsPaths.SceneSettings("BlendshapeSync", scene.path);
        }

        private static void Save(Scene scene)
        {
            string file = FileFor(scene);
            if (file == null || !scene.isLoaded) return;
            var saved = new SavedJobs();
            foreach (BlendshapeSyncJob job in All())
            {
                if (job.Master != null && job.Master.gameObject.scene == scene) saved.Jobs.Add(job.Save());
            }
            // Saved jobs whose master is not found (not restored on load) are written back, never dropped.
            // A file that cannot be read is left as it is rather than replaced.
            SavedJobs earlier = Read(file);
            if (earlier == null && File.Exists(file)) return;
            if (earlier != null && earlier.Jobs != null)
                saved.Jobs.AddRange(earlier.Jobs.FindAll(job => job != null && SceneObjectId.Find<SkinnedMeshRenderer>(job.Master) == null));
            try
            {
                if (saved.Jobs.Count == 0)
                {
                    if (File.Exists(file)) File.Delete(file);
                    return;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(file, JsonUtility.ToJson(saved, true), new UTF8Encoding(false));
            }
            catch (Exception exception)
            {
                // Once per file and problem, however often saving is tried.
                if (unsaved.Add(file + "\n" + exception.Message))
                    RiryLog.Warn(RiryLog.BlendshapeSync, "Could not save the jobs of " + scene.path + " to " + file + ": " + exception.Message,
                        AssetDatabase.LoadMainAssetAtPath(scene.path));
            }
        }

        private static void Load(Scene scene)
        {
            string file = FileFor(scene);
            if (file == null || !scene.isLoaded || !File.Exists(file)) return;
            SavedJobs saved = Read(file);
            if (saved == null || saved.Jobs == null) return;
            List<BlendshapeSyncJob> running = All();
            int missingJobs = 0, missingChildren = 0;
            foreach (BlendshapeSyncJob.SavedJob job in saved.Jobs)
            {
                if (job == null) continue;
                SkinnedMeshRenderer master = SceneObjectId.Find<SkinnedMeshRenderer>(job.Master);
                if (master == null)
                {
                    missingJobs++;
                    continue;
                }
                // A job already running (after a script reload) is not loaded twice.
                if (running.Exists(other => other.Master == master)) continue;
                BlendshapeSyncJob created = Create();
                missingChildren += created.Load(job, master);
                running.Add(created);
            }
            if (missingJobs + missingChildren > 0)
                RiryLog.Warn(RiryLog.BlendshapeSync, "In " + scene.path + ", " + missingJobs + " saved job(s) whose master and " +
                    missingChildren + " child renderer(s) were not found, so they were not restored. They stay saved in " + file +
                    " and come back once the objects are found again.", AssetDatabase.LoadMainAssetAtPath(scene.path));
        }

        private static readonly HashSet<string> unreadable = new HashSet<string>(StringComparer.Ordinal);
        private static readonly HashSet<string> unsaved = new HashSet<string>(StringComparer.Ordinal);

        // The saved jobs in the file, or null when it is missing or unreadable (reported once per file and problem).
        private static SavedJobs Read(string file)
        {
            if (!File.Exists(file)) return null;
            try
            {
                string json = File.ReadAllText(file);
                if (string.IsNullOrWhiteSpace(json)) return new SavedJobs();
                return JsonUtility.FromJson<SavedJobs>(json) ?? throw new InvalidDataException("Invalid job list.");
            }
            catch (Exception exception)
            {
                if (unreadable.Add(file + "\n" + exception.Message))
                    RiryLog.Warn(RiryLog.BlendshapeSync, "Could not read " + file + "; it is left as it is and not saved over: " + exception.Message);
                return null;
            }
        }

        // A closing scene's jobs are saved, then end with it.
        private static void Close(Scene scene)
        {
            Save(scene);
            foreach (BlendshapeSyncJob job in All())
            {
                if (job.Master != null && job.Master.gameObject.scene == scene) UnityEngine.Object.DestroyImmediate(job);
            }
        }
    }
}

// ============================================================================
// GLOSSARY: Blendshape Sync jobs
// The Tools > RiryTools > General Tools > Blendshape Sync entry (Add Job) is in Editor/UI/RiryToolsMenuBar.cs.
// ============================================================================
//
// BlendshapeSyncJobs (this file)
//   All() / Create(master) / Add(master) / Remove(job)  The jobs: BlendshapeSyncJob objects kept running unseen (HideAndDontSave);
//                                the popup (Add Job, Edit) is BlendshapeSyncJobWindow.
//   SaveSoon()                   Popup edits: SaveAll once no edit came for SaveDelay (1 s), not on every GUI event.
//   SaveAll() / Load(scene)      UserSettings/RiryTools/BlendshapeSync/<scene GUID>.json, one file per scene;
//                                loaded when the scene opens, saved when it is saved or closes, at a script
//                                reload and on quit. A closing scene's jobs end with it.
//   Save(scene) keeps saved jobs whose master is not found (Read), and never replaces a file it cannot read. Load warns
//   once about jobs and children it could not restore.
