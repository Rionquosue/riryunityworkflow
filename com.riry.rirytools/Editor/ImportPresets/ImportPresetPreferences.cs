using System;
using UnityEditor;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Import Presets preferences, kept for this user in every project in
    /// Documents/RiryTools/ImportPresets/preferences.yml. Tags: words that make a file
    /// type of their own (ImportPresetFolderRules) when a file name contains them, in any
    /// case. The file is created with the map names Substance Painter and similar
    /// programs export for PBR, metallic/roughness, specular/glossiness and Unity's
    /// metallic and specular smoothness, and is edited in Set Folder Import Presets.
    /// </summary>
    internal static class ImportPresetPreferences
    {
        internal const string FileName = "preferences.yml";

        internal static readonly string[] DefaultTags =
        {
            // Base color
            "basecolor", "basemap", "albedotransparency", "diffuse",
            // Metallic/roughness
            "metallic", "roughness",
            // Specular/glossiness
            "specular", "glossiness",
            // Unity metallic and specular smoothness
            "metallicsmoothness", "specularsmoothness", "smoothness", "maskmap",
            // Every workflow
            "normal", "height", "mixed_ao", "occlusion", "emissive", "emission", "opacity"
        };

        private static readonly Regex TagPattern = new Regex("^[a-z0-9_]+$", RegexOptions.CultureInvariant);
        private static readonly Regex Item = new Regex(@"^\s*-\s*(.*?)\s*$", RegexOptions.CultureInvariant);
        private static List<string> cached;
        private static DateTime cachedStamp;
        private static bool writeBlocked;

        internal static string FilePath
        {
            get { return Path.Combine(ImportPresetLibrary.RootPath, FileName); }
        }

        // Which name filters file types listen to (EditorPrefs, for this user in every project); the extension always counts.
        private const string UseTagsPref = "RiryTools.ImportPresets.UseTags";
        private const string UseEndingsPref = "RiryTools.ImportPresets.UseEndings";

        /// <summary>Whether a tag in a file's name makes a file type of its own.</summary>
        internal static bool UseTags
        {
            get { return EditorPrefs.GetBool(UseTagsPref, true); }
            set { EditorPrefs.SetBool(UseTagsPref, value); }
        }

        /// <summary>Whether a "_word" ending of a file's name makes a file type of its own.</summary>
        internal static bool UseEndings
        {
            get { return EditorPrefs.GetBool(UseEndingsPref, true); }
            set { EditorPrefs.SetBool(UseEndingsPref, value); }
        }

        /// <summary>The tags, lower case; the file is created with DefaultTags when it is missing.</summary>
        internal static List<string> Tags()
        {
            string path = FilePath;
            try
            {
                if (!File.Exists(path)) SaveTags(DefaultTags);
                DateTime stamp = File.GetLastWriteTimeUtc(path);
                if (cached != null && stamp == cachedStamp) return new List<string>(cached);
                var tags = new List<string>();
                bool inTags = false;
                foreach (string raw in File.ReadAllLines(path))
                {
                    string line = raw.Split('#')[0].TrimEnd();
                    if (line.Trim().Length == 0) continue;
                    if (!line.StartsWith(" ", StringComparison.Ordinal) && !line.StartsWith("-", StringComparison.Ordinal))
                    {
                        if (inTags || line.Trim() != "tags:") throw new InvalidDataException("Expected one tags list.");
                        inTags = true;
                        continue;
                    }
                    Match match = Item.Match(line);
                    if (!inTags || !match.Success) throw new InvalidDataException("Invalid tag list item.");
                    string tag = match.Groups[1].Value.Trim('"', '\'').ToLowerInvariant();
                    if (ValidateTag(tag) != null) throw new InvalidDataException("Invalid tag: " + tag);
                    if (!tags.Contains(tag)) tags.Add(tag);
                }
                if (!inTags) throw new InvalidDataException("Missing tags list.");
                cached = tags;
                writeBlocked = false;
                cachedStamp = stamp;
                return new List<string>(tags);
            }
            catch (Exception exception)
            {
                ImportPresetLibrary.ReportOnce("preferences:" + path, "Could not read " + path + ": " + exception.Message);
                if (exception is InvalidDataException)
                {
                    try
                    {
                        string backup = path + "." + Guid.NewGuid().ToString("N") + ".bak";
                        File.Copy(path, backup);
                        RiryLog.Warn(RiryLog.ImportPresets, "Kept damaged preferences at " + backup + ". Using default tags.");
                        SaveTags(DefaultTags);
                    }
                    catch (Exception backupError)
                    {
                        RiryLog.Exception(RiryLog.ImportPresets, "Could not back up damaged preferences", backupError);
                        writeBlocked = true;
                    }
                }
                else writeBlocked = true;
                return new List<string>(DefaultTags);
            }
        }

        internal static void SaveTags(IEnumerable<string> tags)
        {
            if (writeBlocked && File.Exists(FilePath)) throw new IOException("Read or back up the existing preferences before editing tags.");
            Directory.CreateDirectory(ImportPresetLibrary.RootPath);
            var text = new StringBuilder();
            text.Append("# RiryTools Import Presets preferences\n");
            text.Append("# tags: words that make a file type of their own in Set Folder Import Presets when a\n");
            text.Append("# file name contains them, in any case (letters, digits and _ only).\n");
            text.Append("tags:\n");
            foreach (string tag in tags) text.Append("  - ").Append(tag).Append('\n');
            File.WriteAllText(FilePath, text.ToString(), new UTF8Encoding(false));
            cached = null;
        }

        /// <summary>Why a tag cannot be used, or null.</summary>
        internal static string ValidateTag(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return "Enter a tag.";
            return TagPattern.IsMatch(tag) ? null : "A tag can hold only letters, digits and _.";
        }
    }
}

// ============================================================================
// GLOSSARY: Import Presets preferences
// ============================================================================
//
// ImportPresetPreferences (this file): Documents/RiryTools/ImportPresets/preferences.yml
//   Tags() (created with DefaultTags, the Substance Painter PBR map names), SaveTags(tags), ValidateTag(tag).
