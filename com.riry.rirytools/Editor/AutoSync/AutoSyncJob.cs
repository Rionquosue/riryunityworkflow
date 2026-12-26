using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// One Sync pass: commits each save to the checked-out branch, staging only the
    /// saved scenes and prefabs and their .meta files, then pushes to the chosen
    /// remote. Other staged changes stay staged and out of the commit. Uses no
    /// Unity API, so it runs on a worker thread.
    /// </summary>
    internal sealed class AutoSyncJob
    {
        private const int TimeoutMs = 120000;
        // Long enough to sign in through the credential manager's window.
        private const int PushTimeoutMs = 600000;

        internal sealed class Save
        {
            internal readonly string Title;
            internal readonly List<string> Paths = new List<string>();

            internal Save(string title)
            {
                Title = title;
            }
        }

        /// <summary>A push not made because unpushed commits hold files over 100 MiB.</summary>
        internal sealed class Held
        {
            internal string Remote;
            internal string Url;
            internal List<string> Files;
        }

        /// <summary>What a pass did, for the Console line the main thread writes (AutoSync.Report).</summary>
        internal sealed class Outcome
        {
            internal readonly List<string> Committed = new List<string>();
            /// <summary>"remote/branch" when pushed, else null.</summary>
            internal string PushedTo;
            /// <summary>Committed on a detached HEAD, so not pushed.</summary>
            internal bool Detached;
            internal Held Held;
            /// <summary>"fast-forwarded" or "rebased" when the branch took the remote's new commits first, else null.</summary>
            internal string Updated;
            /// <summary>The branch the commits were moved to when rebasing onto the remote hit a conflict, else null.</summary>
            internal string ConflictBranch;
            /// <summary>The branch the conflict branch was made from.</summary>
            internal string ConflictFrom;
        }

        internal string ProjectRoot;
        internal List<Save> Saves;
        internal bool Push;
        // The commit title: {time} is the save's time, {files} the saved files' names, {branch} the checked-out branch.
        internal string TitleTemplate = "{time}";
        // The remote chosen in Configuration, or null without remotes.
        internal string Remote;

        private readonly Dictionary<string, string> environment = new Dictionary<string, string>();

        /// <summary>Commits every save, then pushes when enabled. Returns what it did. Throws on failure.</summary>
        internal int CompletedSaves { get; private set; }

        internal Outcome Execute()
        {
            Open();
            var outcome = new Outcome();
            string branch = Run("symbolic-ref", "-q", "--short", "HEAD").Output.Trim();
            foreach (Save save in Saves)
            {
                string title = Title(save, branch.Length > 0 ? branch : "detached HEAD");
                if (Commit(save, title)) outcome.Committed.Add(title);
                CompletedSaves++;
            }
            if (Push && outcome.Committed.Count > 0 && Remote != null) PushBranch(outcome);
            return outcome;
        }

        private void Open()
        {
            string[] location = GitState.Location(ProjectRoot);
            if (location == null)
                throw new InvalidOperationException("The project folder is not a Git repository. Turn Sync off and on to create one.");
            // The repository is always the whole project folder, never a folder above it.
            if (location[1].Length > 0)
                throw new InvalidOperationException("The Git repository must be the project folder itself (" + ProjectRoot +
                    "), but the project is inside the repository at " + location[0] + ".");
            // Paths are added literally, so names with * or [ are not patterns.
            environment["GIT_LITERAL_PATHSPECS"] = "1";
            // A repository without an identity still gets commits.
            if (Run("config", "user.name").Output.Trim().Length == 0)
                environment["GIT_AUTHOR_NAME"] = environment["GIT_COMMITTER_NAME"] = "RiryTools AutoSync";
            if (Run("config", "user.email").Output.Trim().Length == 0)
                environment["GIT_AUTHOR_EMAIL"] = environment["GIT_COMMITTER_EMAIL"] = "autosync@localhost";
        }

        /// <summary>The commit title from the template, on one line.</summary>
        private string Title(Save save, string branch)
        {
            var names = new List<string>();
            foreach (string path in save.Paths)
            {
                string name = Path.GetFileName(path);
                if (!names.Contains(name)) names.Add(name);
            }
            string title = (TitleTemplate ?? "{time}").Replace("{time}", save.Title).Replace("{files}", string.Join(", ", names)).Replace("{branch}", branch)
                .Replace("\r", " ").Replace("\n", " ").Trim();
            return title.Length > 0 ? title : save.Title;
        }

        /// <summary>Commits one save with the title. Returns false when the saved files did not change.</summary>
        private bool Commit(Save save, string title)
        {
            var paths = new List<string>();
            foreach (string path in save.Paths)
            {
                paths.Add(path);
                paths.Add(path + ".meta");
            }
            // Tracked files and untracked files that are not ignored; deleted files drop out.
            var list = new List<string> { "ls-files", "-z", "--cached", "--others", "--exclude-standard", "--" };
            list.AddRange(paths);
            var files = new List<string>();
            foreach (string file in Run(list.ToArray()).RequireSuccess("Listing the saved files").Split('\0'))
            {
                if (file.Length > 0 && !files.Contains(file) && File.Exists(Path.Combine(ProjectRoot, file))) files.Add(file);
            }
            if (files.Count == 0) return false;

            var add = new List<string> { "add", "--" };
            add.AddRange(files);
            Run(add.ToArray()).RequireSuccess("Staging the saved files");
            var diff = new List<string> { "diff", "--cached", "--quiet", "--" };
            diff.AddRange(files);
            if (Run(diff.ToArray()).Succeeded) return false;

            // With paths, git commit takes only those paths, whatever else is staged.
            var commit = new List<string> { "commit", "--quiet", "-m", title, "--" };
            commit.AddRange(files);
            Run(commit.ToArray()).RequireSuccess("Committing " + title);
            return true;
        }

        /// <summary>
        /// Pushes the checked-out branch to the chosen remote, setting the upstream
        /// when the branch has none. Over HTTP(S), commits holding files over 100 MiB
        /// are not pushed, since a Cloudflare proxy rejects them. On a detached HEAD
        /// nothing is pushed. Git asks its credential manager for any sign-in.
        /// </summary>
        private void PushBranch(Outcome outcome)
        {
            string branch = Run("symbolic-ref", "-q", "--short", "HEAD").Output.Trim();
            if (branch.Length == 0)
            {
                outcome.Detached = true;
                return;
            }
            string url = AutoSyncGitRemotes.Url(ProjectRoot, Remote);
            if (AutoSyncGitRemotes.IsHttps(url))
            {
                List<string> large = AutoSyncGitLargeFiles.Unpushed(ProjectRoot, Remote);
                if (large.Count > 0)
                {
                    outcome.Held = new Held { Remote = Remote, Url = url, Files = large };
                    return;
                }
            }
            branch = TakeRemoteCommits(branch, outcome);
            var push = new List<string> { "push", "--quiet" };
            if (!Run("rev-parse", "-q", "--verify", "@{upstream}").Succeeded) push.Add("--set-upstream");
            push.Add(Remote);
            push.Add(branch);
            GitRunner.Run(ProjectRoot, environment, PushTimeoutMs, push.ToArray()).RequireSuccess("Pushing " + branch + " to " + Remote);
            outcome.PushedTo = Remote + "/" + branch;
        }

        /// <summary>
        /// When the remote branch has commits this one lacks: fast-forwards to them, or rebases the local commits onto them
        /// (other changed files are stashed and put back). If the rebase conflicts it is aborted, so nothing is lost, and the
        /// commits move to a new branch, autosync-conflict-&lt;time&gt;, which is checked out (the files stay as they are) and
        /// pushed instead, for the user to merge by hand. Returns the branch to push.
        /// </summary>
        private string TakeRemoteCommits(string branch, Outcome outcome)
        {
            GitRunner.Run(ProjectRoot, environment, PushTimeoutMs, "fetch", "--quiet", Remote, branch);
            string remoteRef = "refs/remotes/" + Remote + "/" + branch;
            if (!Run("rev-parse", "-q", "--verify", remoteRef).Succeeded) return branch;
            if (Run("merge-base", "--is-ancestor", remoteRef, "HEAD").Succeeded) return branch;
            bool fastForward = Run("merge-base", "--is-ancestor", "HEAD", remoteRef).Succeeded;
            if (Run("-c", "rebase.autoStash=true", "rebase", "--quiet", remoteRef).Succeeded)
            {
                outcome.Updated = fastForward ? "fast-forwarded" : "rebased";
                return branch;
            }
            Run("rebase", "--abort");
            string conflict = "autosync-conflict-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
            Run("checkout", "--quiet", "-b", conflict).RequireSuccess("Moving the commits to " + conflict + " after a conflict with " + Remote + "/" + branch);
            outcome.ConflictBranch = conflict;
            outcome.ConflictFrom = branch;
            return conflict;
        }

        private GitRunner.Result Run(params string[] arguments)
        {
            // Objects and refs reach the disk before git reports success, so a
            // power loss right after a commit keeps it (Git 2.36+; older Git ignores this).
            var all = new List<string> { "-c", "core.fsync=committed" };
            all.AddRange(arguments);
            return GitRunner.Run(ProjectRoot, environment, TimeoutMs, all.ToArray());
        }
    }
}
