using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Sync: while on, every scene or prefab save is committed to the checked-out
    /// branch, titled with the time of the save, and pushed when there is a remote.
    /// Off until the user turns it on; the setting is per user and per project (UserSettings).
    /// </summary>
    [InitializeOnLoad]
    internal static class AutoSync
    {
        private const string EnabledKey = "RiryTools.AutoSync.Enabled";
        private const string PendingKey = "RiryTools.AutoSync.Pending";
        private const string TimeFormat = "yyyy-MM-dd'T'HH:mm:sszzz";
        // The commit title, per user and project: {time}, {files} and {branch} are filled in for each commit.
        private const string TitleTemplateKey = "RiryTools.AutoSync.TitleTemplate";
        internal const string DefaultTitleTemplate = "{time}";
        // Remote URLs, one per line: the large-file notice was shown this session / turned off.
        private const string NoticeShownKey = "RiryTools.AutoSync.LargeFileNoticeShown";
        private const string NoticeOffKey = "RiryTools.AutoSync.LargeFileNoticeOff";

        // One save: the commit title and the saved files. Saves made in the same editor update are one save.
        private static readonly List<AutoSyncJob.Save> queue = new List<AutoSyncJob.Save>();
        private static AutoSyncJob.Save collecting;
        private static Task<AutoSyncJob.Outcome> worker;
        private static AutoSyncJob activeJob;
        private static double retryAt;
        private static List<AutoSyncJob.Save> running;
        private static string reported;

        static AutoSync()
        {
            if (StopAllToolScripts.Active) return;
            EditorSceneManager.sceneSaved += scene => Saved(scene.path);
            PrefabStage.prefabSaved += root =>
            {
                PrefabStage stage = PrefabStageUtility.GetPrefabStage(root);
                if (stage != null) Saved(stage.assetPath);
            };
            EditorApplication.update += Tick;
            EditorApplication.quitting += FlushOnQuit;
            // Saves not committed before a script reload are committed afterwards.
            AssemblyReloadEvents.beforeAssemblyReload += () =>
            {
                Wait();
                SessionState.SetString(PendingKey, Encode(Unfinished()));
            };
            queue.AddRange(Decode(SessionState.GetString(PendingKey, "")));
            SessionState.EraseString(PendingKey);
        }

        internal static bool Enabled
        {
            get { return EditorUserSettings.GetConfigValue(EnabledKey) == "1"; }
            set { EditorUserSettings.SetConfigValue(EnabledKey, value ? "1" : "0"); }
        }

        /// <summary>Queues a saved scene or prefab for the next commit.</summary>
        internal static void Saved(string assetPath)
        {
            if (!Enabled || string.IsNullOrEmpty(assetPath)) return;
            if (!assetPath.EndsWith(".unity", StringComparison.OrdinalIgnoreCase) &&
                !assetPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                return;
            Queue(assetPath);
        }

        /// <summary>Queues any file for the next commit, such as an Extract Animation settings file.</summary>
        internal static void Track(string path)
        {
            if (!Enabled || string.IsNullOrEmpty(path)) return;
            Queue(path);
        }

        private static void Queue(string assetPath)
        {
            if (collecting == null)
                collecting = new AutoSyncJob.Save(DateTimeOffset.Now.ToString(TimeFormat, CultureInfo.InvariantCulture));
            if (!collecting.Paths.Contains(assetPath)) collecting.Paths.Add(assetPath);
        }

        private static void Tick()
        {
            if (collecting != null)
            {
                queue.Add(collecting);
                collecting = null;
            }
            if (worker != null)
            {
                if (!worker.IsCompleted) return;
                Report(worker);
                worker = null;
                running = null;
            }
            if (queue.Count == 0 || EditorApplication.timeSinceStartup < retryAt) return;
            running = new List<AutoSyncJob.Save>(queue);
            try
            {
                activeJob = CreateJob(running, true);
                var job = activeJob;
                worker = Task.Run(() => job.Execute());
                queue.Clear();
            }
            catch (Exception error)
            {
                running = null;
                Retry(error);
            }
        }

        private static void Retry(Exception cause)
        {
            retryAt = EditorApplication.timeSinceStartup + 5;
            if (cause.Message != reported) RiryLog.Exception(RiryLog.AutoSync, "Sync failed", cause);
            reported = cause.Message;
        }

        private static void FlushOnQuit()
        {
            Wait();
            List<AutoSyncJob.Save> saves = Unfinished();
            if (saves.Count == 0) return;
            // Commit locally only; a push could hold the editor open. The next push sends these commits too.
            try
            {
                Describe(CreateJob(saves, false).Execute());
            }
            catch (Exception exception)
            {
                RiryLog.Exception(RiryLog.AutoSync, "Committing the last saves on quit failed", exception);
            }
        }

        /// <summary>
        /// Commits every pending save now, without pushing (the next push sends them),
        /// so a branch switch or history rewrite starts from a settled branch.
        /// </summary>
        internal static void CommitNow()
        {
            Wait();
            if (worker != null && !worker.IsCompleted)
                throw new InvalidOperationException("Sync is still committing; try again in a moment.");
            if (worker != null)
            {
                Report(worker);
                worker = null;
                running = null;
            }
            List<AutoSyncJob.Save> saves = Unfinished();
            queue.Clear();
            collecting = null;
            if (saves.Count == 0) return;
            AutoSyncJob job = null;
            try
            {
                job = CreateJob(saves, false);
                Describe(job.Execute());
            }
            catch
            {
                int completed = job?.CompletedSaves ?? 0;
                queue.InsertRange(0, saves.GetRange(completed, saves.Count - completed));
                throw;
            }
        }

        // A running pass has the index; give it a moment to finish.
        private static void Wait()
        {
            if (worker != null) Task.WaitAny(new[] { worker }, TimeSpan.FromSeconds(10));
        }

        // Saves not yet committed: the queue, the save being collected, and a pass that did not finish.
        private static List<AutoSyncJob.Save> Unfinished()
        {
            var saves = new List<AutoSyncJob.Save>();
            if (worker != null && running != null && (!worker.IsCompleted || worker.IsFaulted))
                saves.AddRange(running.GetRange(activeJob.CompletedSaves, running.Count - activeJob.CompletedSaves));
            saves.AddRange(queue);
            if (collecting != null) saves.Add(collecting);
            return saves;
        }

        /// <summary>The commit title template; {time} when none is set.</summary>
        internal static string TitleTemplate
        {
            get
            {
                string stored = EditorUserSettings.GetConfigValue(TitleTemplateKey);
                return string.IsNullOrWhiteSpace(stored) ? DefaultTitleTemplate : stored;
            }
            set { EditorUserSettings.SetConfigValue(TitleTemplateKey, string.IsNullOrWhiteSpace(value) ? null : value); }
        }

        private static AutoSyncJob CreateJob(List<AutoSyncJob.Save> saves, bool push)
        {
            string project = RiryToolsPaths.ProjectRoot;
            return new AutoSyncJob
            {
                ProjectRoot = project,
                Saves = saves,
                Push = push,
                TitleTemplate = TitleTemplate,
                Remote = AutoSyncGitRemotes.Selected(AutoSyncGitRemotes.Names(project))
            };
        }

        private static void Report(Task<AutoSyncJob.Outcome> finished)
        {
            if (!finished.IsFaulted)
            {
                reported = null;
                Describe(finished.Result);
                if (finished.Result.Held != null) LargeFileNotice(finished.Result.Held);
                // Files the remote's commits changed are imported.
                if (finished.Result.Updated != null) AssetDatabase.Refresh();
                if (finished.Result.ConflictBranch != null) AutoSyncConflictNotice.Show(finished.Result);
                return;
            }
            int completed = activeJob.CompletedSaves;
            if (running != null && completed < running.Count)
                queue.InsertRange(0, running.GetRange(completed, running.Count - completed));
            Retry(finished.Exception.GetBaseException());
        }

        // A repeating job: a pass that committed and pushed logs nothing. Only a pass that could not push says so.
        private static void Describe(AutoSyncJob.Outcome outcome)
        {
            if (outcome == null || outcome.Committed.Count == 0) return;
            string line = "Committed " + outcome.Committed.Count + " save(s) (" + string.Join(", ", outcome.Committed) + ")";
            if (outcome.PushedTo != null) return;
            if (outcome.Detached)
                RiryLog.Warn(RiryLog.AutoSync, line + " but did not push: HEAD is detached. Check out a branch to push them.");
            else if (outcome.Held != null) RiryLog.Warn(RiryLog.AutoSync, line + "; the push is held (files over 100 MiB).");
        }

        /// <summary>
        /// Says the push is held because of files over 100 MiB: once per remote per
        /// session, never again for a remote after Do Not Show Again.
        /// </summary>
        private static void LargeFileNotice(AutoSyncJob.Held held)
        {
            List<string> shown = Lines(SessionState.GetString(NoticeShownKey, ""));
            List<string> off = Lines(EditorUserSettings.GetConfigValue(NoticeOffKey));
            held.Url = AutoSyncGitRemotes.Redact(held.Url);
            if (shown.Contains(held.Url) || off.Contains(held.Url)) return;
            shown.Add(held.Url);
            SessionState.SetString(NoticeShownKey, string.Join("\n", shown));
            RiryLog.Warn(RiryLog.AutoSync, "Not pushing to " + held.Remote + " (" + held.Url + ") while unpushed commits hold " +
                held.Files.Count + " file(s) over 100 MiB:\n" + string.Join("\n", held.Files));
            int choice = EditorUtility.DisplayDialogComplex("Push Held",
                held.Files.Count + " file(s) over 100 MiB are in commits not yet pushed to " + held.Remote + " (" + held.Url +
                "). If the server is behind Cloudflare, the push will fail, so Sync commits without pushing until they are " +
                "removed.\n\n" + string.Join("\n", held.Files.GetRange(0, Math.Min(8, held.Files.Count))),
                "Fix Now", "Close", "Do Not Show Again");
            if (choice == 0) AutoSyncGitLargeFilesWindow.Open();
            if (choice == 2)
            {
                off.Add(held.Url);
                EditorUserSettings.SetConfigValue(NoticeOffKey, string.Join("\n", off));
            }
        }

        private static List<string> Lines(string text)
        {
            return new List<string>((text ?? "").Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries));
        }

        // Session state holds one save per line: the title, then each path, separated by tabs.
        private static string Encode(List<AutoSyncJob.Save> saves)
        {
            var lines = new List<string>();
            foreach (AutoSyncJob.Save save in saves) lines.Add(save.Title + "\t" + string.Join("\t", save.Paths));
            return string.Join("\n", lines);
        }

        private static List<AutoSyncJob.Save> Decode(string text)
        {
            var saves = new List<AutoSyncJob.Save>();
            foreach (string line in text.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] fields = line.Split('\t');
                var save = new AutoSyncJob.Save(fields[0]);
                for (int i = 1; i < fields.Length; i++) save.Paths.Add(fields[i]);
                saves.Add(save);
            }
            return saves;
        }
    }
}
