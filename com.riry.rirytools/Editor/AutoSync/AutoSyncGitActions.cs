using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// What the Sync and Configuration menu entries do. The entries themselves are
    /// in Editor/UI/RiryToolsMenuBar.cs; the Configuration window is in Editor/UI/AutoSync/.
    /// </summary>
    internal static class AutoSyncGitActions
    {
        /// <summary>
        /// Turns Sync off, or on: asks for Git when it is missing, creates the
        /// repository from the Unity templates when there is none, and enables Git LFS.
        /// </summary>
        internal static void ToggleSync()
        {
            Guard(() =>
            {
                if (AutoSync.Enabled)
                {
                    AutoSync.Enabled = false;
                    RiryLog.Info(RiryLog.AutoSync, "Sync turned off.");
                    return;
                }
                GitState.RequireGit();
                string project = RiryToolsPaths.ProjectRoot;
                if (!GitState.RepositoryExists)
                {
                    if (GitState.EnclosingRepository != null && !EditorUtility.DisplayDialog("Sync",
                            "The project is inside the repository at " + GitState.EnclosingRepository + ". Sync needs the " +
                            "project folder itself to be the repository, so a separate one is created here; the outer " +
                            "repository will see this folder as an embedded repository.", "Create", "Cancel"))
                        return;
                    EnsureTemplates();
                    GitRunner.Run(project, null, 30000, "init").RequireSuccess("Creating the repository");
                    // Existing files are kept.
                    CopyTemplate(AutoSyncGitTemplates.DefaultName, AutoSyncGitTemplates.IgnoreExtension, false);
                    CopyTemplate(AutoSyncGitTemplates.DefaultName, AutoSyncGitTemplates.AttributesExtension, false);
                    GitState.Refresh(true);
                }
                try
                {
                    AutoSyncGitLfs.Enable(project);
                }
                catch (InvalidOperationException exception)
                {
                    // Commits work without LFS; it only matters for large files on a remote. The dialog says it, so no log.
                    EditorUtility.DisplayDialog("Sync", exception.Message + "\n\nSync is on without Git LFS.", "OK");
                }
                AutoSync.Enabled = true;
                RiryLog.Info(RiryLog.AutoSync, "Sync turned on.");
            });
        }

        internal static void OpenConfiguration()
        {
            Guard(() =>
            {
                GitState.RequireGit();
                AutoSyncGitConfigureWindow.Open();
            });
        }

        /// <summary>Creates the template folder with the Unity defaults when it has none, and says so.</summary>
        internal static void EnsureTemplates()
        {
            if (AutoSyncGitTemplates.EnsureDefaults())
                EditorUtility.DisplayDialog("AutoSync", "Created the Git templates folder with the Unity defaults:\n" +
                    AutoSyncGitTemplates.RootPath, "OK");
        }

        internal static string ProjectFile(string name)
        {
            return Path.Combine(RiryToolsPaths.ProjectRoot, name);
        }

        /// <summary>Copies a template into the project; an existing different file is replaced only when allowed and confirmed.</summary>
        internal static void CopyTemplate(string name, string extension, bool mayReplace)
        {
            string template = AutoSyncGitTemplates.PathFor(name, extension);
            if (!File.Exists(template)) return;
            string text = File.ReadAllText(template);
            if (File.Exists(ProjectFile(extension)))
            {
                if (File.ReadAllText(ProjectFile(extension)) == text)
                {
                    RiryLog.Info(RiryLog.AutoSync, "The project's " + extension + " already matches " + name + extension + ".");
                    return;
                }
                if (!mayReplace)
                {
                    RiryLog.Info(RiryLog.AutoSync, "Kept the project's existing " + extension + ".");
                    return;
                }
                if (!EditorUtility.DisplayDialog("Configuration", "Replace the project's " + extension + " with " +
                        name + extension + "?", "Replace", "Keep Current"))
                {
                    RiryLog.Info(RiryLog.AutoSync, "Kept the project's " + extension + "; it was not replaced with " + name + extension + ".");
                    return;
                }
            }
            if (File.Exists(ProjectFile(extension)))
            {
                string backup = ProjectFile(extension) + ".bak";
                for (int n = 1; File.Exists(backup); n++) backup = ProjectFile(extension) + ".bak." + n;
                File.Copy(ProjectFile(extension), backup);
                RiryLog.Info(RiryLog.AutoSync, "Backed up the current file to " + backup);
            }
            File.WriteAllText(ProjectFile(extension), text);
            RiryLog.Info(RiryLog.AutoSync, "Wrote the project's " + extension + " from " + name + extension + ". Ctrl+Z doesn't undo writing the file.");
        }

        /// <summary>Runs a menu action; a missing git is shown, a failed step shown and logged as an exception.</summary>
        internal static void Guard(Action action)
        {
            try
            {
                action();
            }
            catch (OperationCanceledException)
            {
            }
            catch (GitNotInstalledException exception)
            {
                // A setup state shown in the dialog; a stack trace would add nothing.
                if (EditorUtility.DisplayDialog("Git Not Installed", exception.Message, "Download Git", "Close"))
                    Application.OpenURL(GitNotInstalledException.DownloadUrl);
            }
            catch (Exception exception)
            {
                RiryLog.Exception(RiryLog.AutoSync, "A Git action failed", exception);
                EditorUtility.DisplayDialog("Git", exception.Message, "OK");
            }
        }
    }
}

// ============================================================================
// GLOSSARY: AutoSync actions
// ============================================================================
//
// AutoSyncGitActions
//   ToggleSync()            Turns Sync off, or on (asks for Git, creates the repository, enables Git LFS).
//   OpenConfiguration()     Opens Configuration (throws GitNotInstalledException without git).
//   EnsureTemplates()       Creates the template folder with the Unity defaults and says so.
//   CopyTemplate(name, extension, mayReplace)  Copies one template into the project.
//   ProjectFile(name)       The project's .gitignore or .gitattributes path.
//   Guard(action)           Runs an action; shows a missing git or a failure as a dialog.
