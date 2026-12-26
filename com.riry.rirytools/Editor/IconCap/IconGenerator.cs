using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// An Icon Generator asset: source textures run through an effect stack (its own,
    /// or its Template's). Each output is named prefix + source name + suffix and saved
    /// beside the asset. Outputs are followed by GUID, so when a source is renamed its
    /// output is renamed to match, at the next Regenerate only.
    /// Edited in IconCap's Icon Generator rollout (Editor/UI/IconCap/IconCapWindow.UI.cs).
    /// </summary>
    public sealed class IconGenerator : ScriptableObject
    {
        [Serializable]
        internal sealed class Source
        {
            public Texture2D Texture;
            // The GUID of the output made from it.
            public string Output = "";
        }

        [SerializeField] internal List<Source> Sources = new List<Source>();
        [SerializeField] internal string Prefix = "";
        [SerializeField] internal string Suffix = "";
        [SerializeField] internal IconGenerator Template;
        [SerializeField] internal List<IconCapEffect> Effects = new List<IconCapEffect>();

        /// <summary>The effect stack used: the Template's (followed to the end), else its own.</summary>
        internal List<IconCapEffect> Stack
        {
            get
            {
                IconGenerator current = this;
                var seen = new HashSet<IconGenerator>();
                while (current.Template != null && seen.Add(current)) current = current.Template;
                return current.Effects;
            }
        }

        internal string OutputName(Texture2D source)
        {
            return IconCapFiles.PngName(Prefix + source.name + Suffix);
        }

        /// <summary>The source through the stack, at the source's size; a temporary image.</summary>
        internal RenderTexture Generate(Texture2D source, int index, int size = 0)
        {
            int width = size > 0 ? size : source.width;
            int height = size > 0 ? size : source.height;
            RenderTexture scaled = IconCapEffects.Temporary(width, height);
            try
            {
                Graphics.Blit(source, scaled);
                return IconCapEffects.Apply(scaled, Stack, index, width / (float)Mathf.Max(1, source.width));
            }
            finally
            {
                RenderTexture.ReleaseTemporary(scaled);
            }
        }

        /// <summary>
        /// Remakes every output beside the asset. An output whose name no longer matches its
        /// source (the source was renamed) is renamed first, so it keeps its GUID. Only this
        /// source's own output is ever written: a target that is any source texture, that two
        /// sources share, or that another file already holds is skipped and reported, and a
        /// failed rename skips the source. The Output links are recorded for Undo; the files are not.
        /// Each output is also marked (its importer's userData) with this generator and its source, so
        /// an Output link that Undo took back is found again from the file and the output is still remade.
        /// Returns the problems, one per line.
        /// </summary>
        internal string Regenerate()
        {
            string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(this)).Replace('\\', '/');
            var problems = new List<string>();
            var sourcePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Source source in Sources)
            {
                if (source != null && source.Texture != null) sourcePaths.Add(AssetDatabase.GetAssetPath(source.Texture));
            }
            int written = 0;
            var claimed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Undo.RecordObject(this, "Regenerate icons");
            try
            {
                for (int i = 0; i < Sources.Count; i++)
                {
                    Source source = Sources[i];
                    if (source == null || source.Texture == null) continue;
                    EditorUtility.DisplayProgressBar("Icon Generator", source.Texture.name, i / (float)Math.Max(1, Sources.Count));
                    string target = folder + "/" + OutputName(source.Texture);
                    if (sourcePaths.Contains(target))
                    {
                        problems.Add(source.Texture.name + ": the output " + target + " would replace a source texture; set a prefix or suffix.");
                        continue;
                    }
                    if (!claimed.Add(target))
                    {
                        problems.Add(source.Texture.name + ": another source's output is also " + target + "; rename one of the sources.");
                        continue;
                    }
                    string current = AssetDatabase.GUIDToAssetPath(source.Output);
                    string mark = OutputMark(source.Texture);
                    bool ownOutput = !string.IsNullOrEmpty(current) && File.Exists(current) &&
                        AssetImporter.GetAtPath(current)?.userData == mark;
                    if (!ownOutput) source.Output = "";
                    if (!ownOutput)
                    {
                        string marked = MarkedOutput(folder, mark);
                        if (marked != null)
                        {
                            current = marked;
                            ownOutput = true;
                            source.Output = AssetDatabase.AssetPathToGUID(marked);
                        }
                    }
                    string held = AssetDatabase.AssetPathToGUID(target);
                    bool targetTaken = File.Exists(target) && (!ownOutput || held != source.Output);
                    if (targetTaken)
                    {
                        problems.Add(source.Texture.name + ": " + target + " is another file, so it was not replaced.");
                        continue;
                    }
                    if (ownOutput && current != target)
                    {
                        string error = AssetDatabase.MoveAsset(current, target);
                        if (!string.IsNullOrEmpty(error))
                        {
                            problems.Add(source.Texture.name + ": could not rename " + current + ", so it was not remade: " + error);
                            continue;
                        }
                    }
                    RenderTexture image = Generate(source.Texture, i);
                    int outputSize = image.width;
                    Texture2D read = null;
                    try
                    {
                        read = IconCapEffects.Read(image);
                        File.WriteAllBytes(target, read.EncodeToPNG());
                    }
                    finally
                    {
                        RenderTexture.ReleaseTemporary(image);
                        if (read != null) DestroyImmediate(read);
                    }
                    IconCapFiles.ImportPng(target, outputSize);
                    written++;
                    source.Output = AssetDatabase.AssetPathToGUID(target);
                    AssetImporter importer = AssetImporter.GetAtPath(target);
                    if (importer != null && importer.userData != mark)
                    {
                        importer.userData = mark;
                        importer.SaveAndReimport();
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                EditorUtility.SetDirty(this);
                AssetDatabase.SaveAssetIfDirty(this);
            }
            RiryLog.Info(RiryLog.IconCap, "Regenerated " + written + " icon(s). Undo cannot restore PNG files.", this);
            return string.Join("\n", problems);
        }

        // What an output's importer userData holds: this generator and the source it was made from.
        private string OutputMark(Texture2D source)
        {
            return "RiryTools.IconGenerator " + AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(this)) + " " +
                AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(source));
        }

        // The PNG beside the asset carrying the mark; null when there is none.
        private static string MarkedOutput(string folder, string mark)
        {
            foreach (string file in Directory.GetFiles(folder, "*.png"))
            {
                string path = file.Replace('\\', '/');
                AssetImporter importer = AssetImporter.GetAtPath(path);
                if (importer != null && importer.userData == mark) return path;
            }
            return null;
        }
    }
}

// ============================================================================
// GLOSSARY: Icon Generator
// ============================================================================
//
// IconGenerator (this file): the asset, edited in IconCap's Icon Generator rollout (Editor/UI/IconCap/IconCapWindow.UI.cs)
//   Sources            Source textures, each with the GUID of its Output.
//   Prefix / Suffix    Output name: prefix + source name + suffix + .png, beside the asset.
//   Template           Another generator whose effect stack is used instead of Effects.
//   Effects / Stack    Its own effect stack / the one used (Template's, followed to the end).
//   Generate(source, index, size)  A source through the stack (temporary image); index cycles texture layers.
//   Regenerate()       Remakes every output; renames an output by its GUID when its source was renamed. Writes only a
//                      source's own output: skips (and reports) a target that is a source texture, that two sources
//                      share, or that another file holds, and a source whose rename failed. Output is recorded for Undo
//                      ("Regenerate icons"); the PNG files are not undoable.
