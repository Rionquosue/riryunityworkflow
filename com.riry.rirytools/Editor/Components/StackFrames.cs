using System;
using System.Text.RegularExpressions;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Reads the lines of a Console stack trace: "Name.Space.Type:Method (args) (at path:12)" from Unity's own log calls and
    /// "Name.Space.Type.Method (args) (at path:12)" or "at Type.Method (args) [0x0] in path:12" from exceptions. Used by Script
    /// Load Guard and Find Null References.
    /// </summary>
    internal static class StackFrames
    {
        // The file and line: "(at path:line)", whose path can hold brackets, or "in path:line" and "in path:line 12".
        private static readonly Regex At = new Regex(@"(?:\(at (?<path>.+?):(?<line>\d+)\)| in (?<path>[^:]*(?::[\\/][^:]*)?):(?:line )?(?<line>\d+))\s*$",
            RegexOptions.CultureInvariant);
        // Generic arguments: "[System.Int32]", "`1", "`1<T>" after a name (not a lambda's "<Method>").
        private static readonly Regex Generic = new Regex(@"\[[^\[\]]*\]|`\d+(?:<[^<>]*>)?", RegexOptions.CultureInvariant);
        private static readonly Regex TypeName = new Regex(@"^[\w.+/]+$", RegexOptions.CultureInvariant);

        /// <summary>
        /// The frame's type without generic arguments; a lambda's or iterator's is the type it is written in, a nested one is
        /// "Outer+Inner" or "Outer/Inner". Null when the line is no frame.
        /// </summary>
        internal static string TypeOf(string line)
        {
            string head = line.Trim();
            if (head.StartsWith("at ", StringComparison.Ordinal)) head = head.Substring(3);
            int arguments = head.IndexOf('(');
            if (arguments <= 0) return null;
            head = head.Substring(0, arguments).Trim();
            for (string before = null; before != head;)
            {
                before = head;
                head = Generic.Replace(head, "");
            }
            // Compiler-made parts start with "<": "Type+<>c:<Method>b__0", "Type.<Method>b__0", "Type/<Method>d__1:MoveNext".
            int made = head.IndexOf('<');
            if (made > 0 && "+/.:".IndexOf(head[made - 1]) >= 0) head = head.Substring(0, made - 1);
            else
            {
                int split = head.IndexOf(':');
                if (split < 0) split = head.LastIndexOf('.');
                if (split <= 0) return null;
                head = head.Substring(0, split);
            }
            // A constructor's name starts with a dot of its own: "Type..ctor".
            head = head.TrimEnd('.', ':');
            return TypeName.IsMatch(head) ? head : null;
        }

        /// <summary>The frame's file, relative to the project when it is inside it, and line; false when it names none.</summary>
        internal static bool FileOf(string line, out string path, out int number)
        {
            Match match = At.Match(line);
            path = match.Groups["path"].Value.Replace('\\', '/');
            number = 0;
            if (!match.Success || !int.TryParse(match.Groups["line"].Value, out number)) return false;
            if (path.StartsWith("./", StringComparison.Ordinal)) path = path.Substring(2);
            string root = RiryToolsPaths.ProjectRoot.Replace('\\', '/').TrimEnd('/') + "/";
            if (path.StartsWith(root, StringComparison.OrdinalIgnoreCase)) path = path.Substring(root.Length);
            return path.Length > 0;
        }

        /// <summary>The line without its file, "Type.Method (args)".</summary>
        internal static string MethodOf(string line)
        {
            string head = line.Trim();
            if (head.StartsWith("at ", StringComparison.Ordinal)) head = head.Substring(3);
            int arguments = head.IndexOf('(');
            return (arguments > 0 ? head.Substring(0, arguments) : head).Trim();
        }
    }
}

// ============================================================================
// GLOSSARY: StackFrames
//   At / Generic / TypeName  The file and line at a frame's end; generic arguments; what a type's name may hold.
//   TypeOf(line)             The frame's type, without generic arguments; a lambda's is the type it is written in.
//   FileOf(line, out path, out number)  Its file (relative to the project when inside it) and line.
//   MethodOf(line)           "Type.Method" without arguments and file.
// ============================================================================
