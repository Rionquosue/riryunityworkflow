using System;
using System.Text;
using System.Text.RegularExpressions;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// The Unity YAML document ("--- !u!&lt;class&gt; &amp;&lt;file id&gt;") a byte offset in an asset file is in. Shared by the
    /// inactive-reference filter and the reference locations of GUID Tools.
    /// </summary>
    internal static class GuidToolYamlDocument
    {
        internal static readonly Regex Header = new Regex(@"^--- !u!(\d+) &(-?\d+)");

        /// <summary>Where the line of the nearest document header at or before offset starts, or -1 when there is none.</summary>
        internal static int HeaderStart(byte[] bytes, int offset)
        {
            int at = Math.Min(offset, bytes.Length);
            while (true)
            {
                int lineStart = at;
                while (lineStart > 0 && bytes[lineStart - 1] != (byte)'\n') lineStart--;
                if (lineStart + 3 <= bytes.Length && bytes[lineStart] == (byte)'-' && bytes[lineStart + 1] == (byte)'-' &&
                    bytes[lineStart + 2] == (byte)'-')
                    return lineStart;
                if (lineStart == 0) return -1;
                at = lineStart - 1;
            }
        }

        /// <summary>The class ID and file ID of the document the offset is in; false when there is no header or it doesn't parse.</summary>
        internal static bool At(byte[] bytes, int offset, out int classId, out long fileId)
        {
            classId = 0;
            fileId = 0;
            int start = HeaderStart(bytes, offset);
            if (start < 0) return false;
            int end = start;
            while (end < bytes.Length && bytes[end] != (byte)'\n') end++;
            Match match = Header.Match(Encoding.ASCII.GetString(bytes, start, end - start));
            return match.Success && int.TryParse(match.Groups[1].Value, out classId) && long.TryParse(match.Groups[2].Value, out fileId);
        }
    }
}

// ============================================================================
// GLOSSARY: GuidToolYamlDocument
//   Header                   "--- !u!<class> &<file id>".
//   HeaderStart(bytes, offset)  The start of the nearest "---" line at or before the offset's line, or -1.
//   At(bytes, offset, ...)   That header's class ID and file ID.
// ============================================================================
