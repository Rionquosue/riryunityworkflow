using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// One model's Extract Animation settings, kept beside it in
    /// ".&lt;model&gt;_ani-extract.json~". Unity skips names that start with "." or end
    /// with "~", so the file gets no .meta. It exists only while the settings differ
    /// from the defaults (Worth), and is staged in Git when the project is a repository. The window is in
    /// Editor/UI/ImportPresets/ImportPresetExtractAnimationWindow.cs.
    /// </summary>
    [Serializable]
    internal sealed class ImportPresetAnimationExtraction
    {
        internal const string Suffix = "_ani-extract.json~";

        public string Destination = "";
        public bool AutoClean;
        // Automatic extraction cleans too; without it only the Extract button does.
        public bool SaveCleanSettings;
        public bool AutoExtract;
        public CleanAnimationKeys.Options CleanOptions = new CleanAnimationKeys.Options();
        public List<string> Whitelist = new List<string>();

        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        /// <summary>True when the settings differ from the defaults for the model, so they must be kept in the file.</summary>
        internal bool Worth(string modelPath)
        {
            return AutoExtract || AutoClean || SaveCleanSettings || Whitelist.Count > 0 ||
                Destination.Length > 0 && Destination != ImportPresetAnimations.AnimationsFolder(modelPath) ||
                JsonUtility.ToJson(CleanOptions) != JsonUtility.ToJson(new CleanAnimationKeys.Options());
        }

        /// <summary>".&lt;model name&gt;_ani-extract.json~" in the model's folder.</summary>
        internal static string PathFor(string modelPath)
        {
            return ImportPresetMarker.ParentFolder(modelPath) + "/." + Path.GetFileNameWithoutExtension(modelPath) + Suffix;
        }

        /// <summary>The settings file's text, or null when there is none or it can't be read.</summary>
        internal static string FileText(string modelPath)
        {
            string path = PathFor(modelPath);
            try
            {
                return File.Exists(path) ? File.ReadAllText(path) : null;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                return null;
            }
        }

        /// <summary>The model's saved settings, or null when it has none or they cannot be read.</summary>
        internal static ImportPresetAnimationExtraction Load(string modelPath)
        {
            string path = PathFor(modelPath);
            if (!File.Exists(path)) return null;
            try
            {
                var settings = JsonUtility.FromJson<ImportPresetAnimationExtraction>(File.ReadAllText(path));
                if (settings == null) return null;
                if (settings.Destination == null) settings.Destination = "";
                if (settings.CleanOptions == null) settings.CleanOptions = new CleanAnimationKeys.Options();
                if (settings.Whitelist == null) settings.Whitelist = new List<string>();
                return settings;
            }
            catch (Exception exception)
            {
                RiryLog.Warn(RiryLog.ImportPresets, "Extract Animation could not read " + path + ": " + exception.Message);
                return null;
            }
        }

        /// <summary>
        /// Writes the settings when there is something to keep, else removes the
        /// file, then stages the change in Git. Throws an IOException when the
        /// file is write-protected.
        /// </summary>
        internal static void Save(string modelPath, ImportPresetAnimationExtraction settings)
        {
            string path = PathFor(modelPath);
            bool existed = File.Exists(path);
            if (existed && (File.GetAttributes(path) & FileAttributes.ReadOnly) != 0) throw new IOException("The file is write-protected.");
            if (!settings.Worth(modelPath))
            {
                if (!existed) return;
                File.SetAttributes(path, FileAttributes.Normal);
                File.Delete(path);
                RiryLog.Info(RiryLog.ImportPresets, "Extract Animation removed " + path + ": every setting is the default again.");
                Stage(path, true);
                return;
            }

            string text = JsonUtility.ToJson(settings, true);
            if (existed && File.ReadAllText(path) == text) return;
            // A hidden file cannot be overwritten on Windows, so it is unhidden first.
            if (existed) File.SetAttributes(path, FileAttributes.Normal);
            File.WriteAllText(path, text, Utf8);
            if (Application.platform == RuntimePlatform.WindowsEditor)
                File.SetAttributes(path, File.GetAttributes(path) | FileAttributes.Hidden);
            RiryLog.Info(RiryLog.ImportPresets, "Extract Animation saved " + path + ".");
            Stage(path, false);
        }

        private static bool gitMissingReported;

        // git add (forced, so an ignore rule does not stop it); with Sync on, Sync also commits it.
        private static void Stage(string path, bool deleted)
        {
            try
            {
                if (!GitState.RepositoryExists) return;
                string project = RiryToolsPaths.ProjectRoot;
                var environment = new Dictionary<string, string> { { "GIT_LITERAL_PATHSPECS", "1" } };
                // A deleted file that was never tracked has nothing to stage.
                if (deleted && GitRunner.Run(project, environment, 10000, "ls-files", "--", path).Output.Trim().Length == 0)
                    return;
                GitRunner.Result result = GitRunner.Run(project, environment, 30000, "add", "--force", "--all", "--", path);
                if (!result.Succeeded) RiryLog.Warn(RiryLog.ImportPresets, "Extract Animation: " + result.Describe("Staging " + path));
                if (!deleted) AutoSync.Track(path);
            }
            catch (GitNotInstalledException)
            {
                // Said once per session: settings files then stay out of Git until it is installed.
                if (!gitMissingReported)
                {
                    gitMissingReported = true;
                    RiryLog.Warn(RiryLog.ImportPresets, "Git is not installed, so " + path + " (and any later extract settings file) " +
                        "was not staged in Git.");
                }
            }
        }
    }
}
