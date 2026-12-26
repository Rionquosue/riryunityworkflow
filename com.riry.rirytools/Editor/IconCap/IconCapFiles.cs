using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// IconCap's files: PNGs in the export folder, each export folder's hidden
    /// .iconcap.json of jobs, the OLD_&lt;n&gt; folders a job's Run moves replaced icons
    /// into, and the capture presets in Documents/RiryTools/iconcap presets.
    /// </summary>
    internal static class IconCapFiles
    {
        internal const string JobFileName = ".iconcap.json";
        internal const string OldFolderPrefix = "OLD_";
        internal const string PresetFolderName = "iconcap presets";
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        /// <summary>A folder as typed (project-relative or full) as a full path.</summary>
        internal static string FullPath(string folder)
        {
            if (string.IsNullOrEmpty(folder)) folder = "Assets";
            string path = Path.GetFullPath(Path.IsPathRooted(folder) ? folder : Path.Combine(RiryToolsPaths.ProjectRoot, folder));
            return path == Path.GetPathRoot(path) ? path : path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }

        /// <summary>A full path as "Assets/..." when it is inside Assets, else null.</summary>
        internal static string AssetPath(string fullPath)
        {
            string assets = Path.GetFullPath(Application.dataPath);
            string full = Path.GetFullPath(fullPath);
            if (full == assets) return "Assets";
            if (!full.StartsWith(assets + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return null;
            return "Assets/" + full.Substring(assets.Length + 1).Replace('\\', '/');
        }

        /// <summary>A folder as it is shown and kept: project-relative when inside the project.</summary>
        internal static string DisplayFolder(string fullPath)
        {
            string root = Path.GetFullPath(RiryToolsPaths.ProjectRoot);
            string full = Path.GetFullPath(fullPath);
            if (full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                return full.Substring(root.Length + 1).Replace('\\', '/');
            return full;
        }

        /// <summary>
        /// Writes the image as a PNG. One inside Assets is imported and highlighted in the
        /// Project window; its .meta, and so its GUID, stays when it is overwritten.
        /// </summary>
        internal static void ImportPng(string asset, int size)
        {
            AssetDatabase.ImportAsset(asset, ImportAssetOptions.ForceUpdate);
            if (!(AssetImporter.GetAtPath(asset) is TextureImporter importer)) return;
            if (importer.alphaIsTransparency && importer.maxTextureSize >= size) return;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = Mathf.Max(importer.maxTextureSize, Mathf.NextPowerOfTwo(size));
            importer.SaveAndReimport();
        }

        internal static void WritePng(Texture2D image, string fullPath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
            File.WriteAllBytes(fullPath, image.EncodeToPNG());
            string asset = AssetPath(fullPath);
            if (asset == null) return;
            ImportPng(asset, Mathf.Max(image.width, image.height));
            EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<Texture2D>(asset));
        }

        /// <summary>A file name that is safe on every system, ending in .png.</summary>
        internal static string PngName(string name)
        {
            if (string.IsNullOrEmpty(name)) name = "Icon";
            name = SafeName(name);
            return name.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? name : name + ".png";
        }

        // ---- Jobs ---------------------------------------------------------------

        internal static string JobFilePath(string folderFullPath)
        {
            return Path.Combine(folderFullPath, JobFileName);
        }

        /// <summary>The folder's jobs; empty when it has none.</summary>
        internal static IconCapJobFile ReadJobs(string folderFullPath)
        {
            string path = JobFilePath(folderFullPath);
            try
            {
                if (File.Exists(path)) return JsonUtility.FromJson<IconCapJobFile>(File.ReadAllText(path)) ?? new IconCapJobFile();
            }
            catch (Exception exception)
            {
                // The files are read again on every focus and project change: one warning per file version and problem.
                WarnOnce(path + "|" + File.GetLastWriteTimeUtc(path).Ticks + "|" + exception.Message,
                    "Could not read " + path + ": " + exception.Message);
            }
            return new IconCapJobFile();
        }

        /// <summary>Writes the folder's .iconcap.json, hidden on Windows.</summary>
        internal static void WriteJobs(string folderFullPath, IconCapJobFile jobs)
        {
            Directory.CreateDirectory(folderFullPath);
            string path = JobFilePath(folderFullPath);
            if (File.Exists(path))
            {
                try
                {
                    string json = File.ReadAllText(path);
                    var previous = JsonUtility.FromJson<IconCapJobFile>(json);
                    if (previous?.Jobs == null || previous.Jobs.Exists(job => job?.Entries == null) ||
                        !System.Text.RegularExpressions.Regex.IsMatch(json, "\"Jobs\"\\s*:\\s*\\["))
                        throw new InvalidDataException("Invalid job list.");
                }
                catch (Exception error)
                {
                    RiryLog.Exception(RiryLog.IconCap, "Refusing to overwrite unreadable jobs at " + path, error);
                    throw new InvalidDataException("Repair the damaged job file before saving: " + path, error);
                }
            }
            // A hidden file cannot be overwritten on Windows, so it is unhidden first.
            if (File.Exists(path)) File.SetAttributes(path, FileAttributes.Normal);
            string pending = path + "." + Guid.NewGuid().ToString("N");
            File.WriteAllText(pending, JsonUtility.ToJson(jobs, true), Utf8);
            if (File.Exists(path)) File.Replace(pending, path, null);
            else File.Move(pending, path);
            if (Application.platform == RuntimePlatform.WindowsEditor)
                File.SetAttributes(path, File.GetAttributes(path) | FileAttributes.Hidden);
        }

        private static readonly HashSet<string> warned = new HashSet<string>(StringComparer.Ordinal);

        private static void WarnOnce(string key, string message)
        {
            if (warned.Add(key)) RiryLog.Warn(RiryLog.IconCap, message);
        }

        /// <summary>Every folder with a .iconcap.json: those under Assets, and extra (the export folder).</summary>
        internal static List<string> JobFolders(string extraFullPath)
        {
            var folders = new List<string>();
            try
            {
                foreach (string file in Directory.GetFiles(Application.dataPath, JobFileName, SearchOption.AllDirectories))
                    folders.Add(Path.GetFullPath(Path.GetDirectoryName(file)));
            }
            catch (Exception exception)
            {
                WarnOnce("search|" + exception.Message, "Could not search Assets for jobs: " + exception.Message);
            }
            if (!string.IsNullOrEmpty(extraFullPath) && File.Exists(JobFilePath(extraFullPath)))
            {
                string extra = Path.GetFullPath(extraFullPath);
                if (!folders.Exists(folder => string.Equals(folder, extra, StringComparison.OrdinalIgnoreCase))) folders.Add(extra);
            }
            folders.Sort(StringComparer.OrdinalIgnoreCase);
            return folders;
        }

        /// <summary>A new, numbered OLD_&lt;n&gt; folder path in the export folder (not yet created).</summary>
        internal static string NextOldFolder(string folderFullPath)
        {
            int number = 1;
            while (Directory.Exists(Path.Combine(folderFullPath, OldFolderPrefix + number))) number++;
            return Path.Combine(folderFullPath, OldFolderPrefix + number);
        }

        /// <summary>
        /// Run: remakes each icon of the job. The files being replaced are first moved
        /// into a new OLD_&lt;n&gt; folder; their .meta files stay, so each new image keeps
        /// the original GUID and every reference follows it, and the moved copies are
        /// imported as new assets with new GUIDs. Returns the problems, one per line.
        /// </summary>
        internal static string Run(string folderFullPath, IconCapJob job)
        {
            var problems = new StringBuilder();
            var images = new List<KeyValuePair<string, Texture2D>>();
            try
            {
                for (int i = 0; i < job.Entries.Count; i++)
                {
                    IconCapEntry entry = job.Entries[i];
                    EditorUtility.DisplayProgressBar("IconCap", "Rendering " + entry.FileName, i / (float)Math.Max(1, job.Entries.Count));
                    string problem;
                    List<Renderer> targets = IconCapRenderer.Targets(entry.Objects, out problem);
                    if (targets == null)
                    {
                        problems.AppendLine(entry.FileName + ": " + problem);
                        continue;
                    }
                    RenderTexture image = IconCapRenderer.Render(entry.Settings, targets, entry.Settings.Size, entry.HasTextureIndex ? entry.TextureIndex : i);
                    try { images.Add(new KeyValuePair<string, Texture2D>(entry.FileName, IconCapEffects.Read(image))); }
                    finally { RenderTexture.ReleaseTemporary(image); }
                }

                if (problems.Length > 0) return "No icons replaced. " + problems;
                string oldFolder = NextOldFolder(folderFullPath);
                int moved = CommitImages(folderFullPath, images, oldFolder);
                RiryLog.Info(RiryLog.IconCap, "Ran job " + job.Name + ": wrote " + images.Count + " icon(s) to " + folderFullPath +
                    (moved > 0 ? "; moved the " + moved + " it replaced to " + oldFolder + " (the new icons keep their GUIDs)" : "") +
                    ". Ctrl+Z doesn't undo writing the files.");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                foreach (KeyValuePair<string, Texture2D> image in images) UnityEngine.Object.DestroyImmediate(image.Value);
            }
            return problems.ToString().TrimEnd();
        }

        internal static int CommitImages(string folder, List<KeyValuePair<string, Texture2D>> images, string backup)
        {
            Directory.CreateDirectory(folder);
            string staging = Path.Combine(folder, ".iconcap-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(staging);
            var originals = new List<string>();
            var installed = new List<string>();
            try
            {
                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var image in images)
                {
                    if (PngName(image.Key) != image.Key || !names.Add(image.Key))
                        throw new InvalidDataException("Invalid or duplicate output: " + image.Key);
                    File.WriteAllBytes(Path.Combine(staging, image.Key), image.Value.EncodeToPNG());
                }
                foreach (var image in images)
                {
                    string target = Path.Combine(folder, image.Key);
                    if (File.Exists(target))
                    {
                        Directory.CreateDirectory(backup);
                        File.Move(target, Path.Combine(backup, image.Key));
                        originals.Add(image.Key);
                    }
                    File.Move(Path.Combine(staging, image.Key), target);
                    installed.Add(target);
                }
                foreach (var image in images)
                {
                    string asset = AssetPath(Path.Combine(folder, image.Key));
                    if (asset != null) ImportPng(asset, Mathf.Max(image.Value.width, image.Value.height));
                }
                return originals.Count;
            }
            catch (Exception failure)
            {
                RiryLog.Exception(RiryLog.IconCap, "Job failed in " + folder + ". Rolling back " + installed.Count + " outputs.", failure);
                foreach (string target in installed)
                {
                    try { File.Delete(target); }
                    catch (Exception error) { RiryLog.Exception(RiryLog.IconCap, "Rollback failed for " + target, error); }
                }
                foreach (string name in originals)
                {
                    try { File.Move(Path.Combine(backup, name), Path.Combine(folder, name)); }
                    catch (Exception error) { RiryLog.Exception(RiryLog.IconCap, "Recover " + name + " from " + backup, error); }
                }
                if (AssetPath(folder) != null) AssetDatabase.Refresh();
                throw;
            }
            finally
            {
                Directory.Delete(staging, true);
            }
        }

        // ---- Presets ------------------------------------------------------------

        internal static string PresetFolder
        {
            get { return RiryToolsPaths.Documents(PresetFolderName); }
        }

        /// <summary>The saved presets' names, sorted.</summary>
        internal static List<string> PresetNames()
        {
            var names = new List<string>();
            if (!Directory.Exists(PresetFolder)) return names;
            foreach (string file in Directory.GetFiles(PresetFolder, "*.json")) names.Add(Path.GetFileNameWithoutExtension(file));
            names.Sort(StringComparer.OrdinalIgnoreCase);
            return names;
        }

        /// <summary>The name of the saved preset whose file this name would write, or null when there is none.</summary>
        internal static string ExistingPreset(string name)
        {
            string path = Path.Combine(PresetFolder, SafeName(name) + ".json");
            return File.Exists(path) ? Path.GetFileNameWithoutExtension(path) : null;
        }

        /// <summary>The job's icons that exist now in the folder, so Run would replace them.</summary>
        internal static List<string> ExistingIcons(string folderFullPath, IconCapJob job)
        {
            var existing = new List<string>();
            foreach (IconCapEntry entry in job.Entries)
            {
                if (File.Exists(Path.Combine(folderFullPath, entry.FileName))) existing.Add(entry.FileName);
            }
            return existing;
        }

        internal static void SavePreset(string name, IconCapSettings settings)
        {
            Directory.CreateDirectory(PresetFolder);
            File.WriteAllText(Path.Combine(PresetFolder, SafeName(name) + ".json"), JsonUtility.ToJson(settings, true), Utf8);
        }

        internal static IconCapSettings LoadPreset(string name)
        {
            string path = Path.Combine(PresetFolder, SafeName(name) + ".json");
            try
            {
                return File.Exists(path) ? JsonUtility.FromJson<IconCapSettings>(File.ReadAllText(path)) : null;
            }
            catch (Exception exception)
            {
                RiryLog.Warn(RiryLog.IconCap, "Could not read the preset " + path + ": " + exception.Message);
                return null;
            }
        }

        private static string SafeName(string name)
        {
            foreach (char invalid in Path.GetInvalidFileNameChars()) name = name.Replace(invalid, '_');
            foreach (char invalid in "<>:\"/\\|?*") name = name.Replace(invalid, '_');
            for (int n = 0; n < 32; n++) name = name.Replace((char)n, '_');
            name = name.Trim().Trim('.');
            if (name.Length == 0) return "Icon";
            if (System.Text.RegularExpressions.Regex.IsMatch(name, @"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(\.|$)",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase)) name = "_" + name;
            return name;
        }
    }
}

// ============================================================================
// GLOSSARY: IconCap files
// ============================================================================
//
// IconCapFiles (this file)
//   FullPath / AssetPath / DisplayFolder  Export folder as typed, as a full path, as "Assets/...", as shown.
//   WritePng(image, path)        PNG; inside Assets it is imported and pinged (highlighted) in the Project window.
//   PngName(name)                A safe file name ending in .png.
//   JobFileName (.iconcap.json)  One per export folder: IconCapJobFile (Editor/IconCap/IconCapData.cs); hidden on Windows.
//   ReadJobs / WriteJobs / JobFolders(extra)  Read, write; every folder with one under Assets, plus extra. Read and search
//                                problems are warned once each (WarnOnce; a read problem again once the file changes).
//   Run(folder, job)             Renders every entry (logs what it wrote and moved), moves the files being replaced into a new OLD_<n> (.meta files
//                                stay, so the GUIDs stay at the original paths), writes the new PNGs, refreshes.
//   NextOldFolder / OldFolderPrefix (OLD_)  The next free OLD_<n> in the export folder.
//   PresetFolder                 Documents/RiryTools/iconcap presets: <name>.json, an IconCapSettings each.
//   PresetNames / SavePreset / LoadPreset
//   ExistingPreset(name)         The saved preset a name would overwrite (names that sanitize alike share a file); the
//                                window asks before replacing it.
//   ExistingIcons(folder, job)   The job's images in the folder now; the window lists them and asks before Run.
