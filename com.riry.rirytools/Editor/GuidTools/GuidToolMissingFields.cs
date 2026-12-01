using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// The missing asset GUIDs an asset file on disk holds, by YAML document and field name: "renderer: {fileID: 0}" holds
    /// none, "material: {fileID: 2100000, guid: <gone>}" holds one. Lets the save guard tell a reference to a missing asset
    /// from a reference to a missing scene object, which look the same once loaded.
    /// </summary>
    internal sealed class GuidToolMissingFields
    {
        private static readonly Regex KeyLine = new Regex(@"^(\s*)(- )?([A-Za-z_][\w]*):");
        private static readonly Regex PropertyPathLine = new Regex(@"^\s*(?:- )?propertyPath: (\S+)");
        private static readonly Regex ArrayElement = new Regex(@"\.Array\.data\[\d+\]");

        // Document file ID to field name to the missing GUID found there (the first, when there are several).
        private readonly Dictionary<long, Dictionary<string, string>> documents = new Dictionary<long, Dictionary<string, string>>();

        /// <summary>The file's missing GUIDs by document and field; empty when the file is missing or binary.</summary>
        internal static GuidToolMissingFields Read(string assetPath)
        {
            var result = new GuidToolMissingFields();
            string fullPath = Path.Combine(RiryToolsPaths.ProjectRoot, assetPath);
            if (!File.Exists(fullPath) || !GuidToolRegenerate.LooksLikeText(fullPath, new byte[4096])) return result;
            byte[] bytes = File.ReadAllBytes(fullPath);
            string text = Encoding.UTF8.GetString(bytes);
            foreach (KeyValuePair<long, string> reference in GuidToolReferenceRepair.FindGuidReferences(bytes))
            {
                if (!GuidToolReferenceRepair.IsMissing(reference.Value)) continue;
                int offset = (int)Math.Min(reference.Key, bytes.Length);
                if (!GuidToolYamlDocument.At(bytes, offset, out int classId, out long fileId)) continue;
                string field = FieldAt(text, Encoding.UTF8.GetCharCount(bytes, 0, offset));
                if (field == null) continue;
                if (!result.documents.TryGetValue(fileId, out Dictionary<string, string> fields))
                    result.documents[fileId] = fields = new Dictionary<string, string>(StringComparer.Ordinal);
                if (!fields.ContainsKey(field)) fields[field] = reference.Value;
            }
            return result;
        }

        /// <summary>The missing GUID under the field in that document (any document when fileId is null), or null.</summary>
        internal string Find(long? fileId, string field)
        {
            if (fileId != null)
                return documents.TryGetValue(fileId.Value, out Dictionary<string, string> fields) && fields.TryGetValue(field, out string guid) ? guid : null;
            foreach (Dictionary<string, string> each in documents.Values)
            {
                if (each.TryGetValue(field, out string guid)) return guid;
            }
            return null;
        }

        /// <summary>
        /// The field a property path ends in, as the file names it: "content.actions.Array.data[2].renderer2" is
        /// "renderer2", "m_Materials.Array.data[0]" is "m_Materials".
        /// </summary>
        internal static string FieldKey(string propertyPath)
        {
            string[] parts = ArrayElement.Replace(propertyPath, "").Split('.');
            return parts[parts.Length - 1];
        }

        // The field name of the line holding the character at index: the line's key ("material: {...}"), the key a list item
        // sits under ("m_Materials:" above "- {...}"), or, for a prefab instance's override ("objectReference: {...}"), the
        // field its propertyPath ends in.
        private static string FieldAt(string text, int index)
        {
            int start = text.LastIndexOf('\n', Math.Max(0, Math.Min(index, text.Length) - 1)) + 1;
            int end = text.IndexOf('\n', start);
            string line = (end < 0 ? text.Substring(start) : text.Substring(start, end - start)).TrimEnd('\r');
            Match key = KeyLine.Match(line);
            if (key.Success && key.Groups[3].Value != "objectReference") return key.Groups[3].Value;
            int indent = line.Length - line.TrimStart().Length;
            for (int lineEnd = start - 1; lineEnd > 0;)
            {
                int lineStart = text.LastIndexOf('\n', lineEnd - 1) + 1;
                string above = text.Substring(lineStart, lineEnd - lineStart).TrimEnd('\r');
                if (above.StartsWith("---", StringComparison.Ordinal)) return null;
                Match path = PropertyPathLine.Match(above);
                if (key.Success && path.Success) return FieldKey(path.Groups[1].Value);
                // Unity writes a list's items at its key's indent: "m_Materials:" then "- {...}" below it.
                Match parent = KeyLine.Match(above);
                if (!key.Success && parent.Success && parent.Groups[1].Value.Length <= indent && above.TrimEnd().EndsWith(":", StringComparison.Ordinal))
                    return parent.Groups[3].Value;
                lineEnd = lineStart - 1;
            }
            return null;
        }
    }
}

// ============================================================================
// GLOSSARY: GuidToolMissingFields
// ============================================================================
//
// GuidToolMissingFields (this file)
//   Read(assetPath)          Every missing GUID in the file on disk (FindGuidReferences, IsMissing), by its YAML document
//                            (GuidToolYamlDocument.At) and field (FieldAt); empty for a missing or binary file.
//   Find(fileId, field)      The missing GUID under the field in that document, or in any document when fileId is null.
//   FieldKey(propertyPath)   The last field of a property path with array elements dropped.
//   FieldAt(text, index)     The line's key; for a list item the key above it; for a prefab override's objectReference
//                            the field its propertyPath ends in.
// ============================================================================
