using System.Collections.Generic;
using System.Text;

namespace Riry.RiryTools.Editor
{
    /// <summary>Command-line arguments for Process.Start: Better FBX, Git, AutoSync's Git LFS query and FTEmulator's ffmpeg.</summary>
    internal static class ProcessArguments
    {
        /// <summary>Quotes arguments so Windows (CommandLineToArgvW rules) and Mono split them back exactly, except on Linux and macOS an apostrophe or backslash in an argument without spaces.</summary>
        internal static string Join(IEnumerable<string> arguments)
        {
            var line = new StringBuilder();
            foreach (string argument in arguments)
            {
                if (line.Length > 0) line.Append(' ');
                line.Append(Quote(argument ?? ""));
            }
            return line.ToString();
        }

        internal static string Quote(string argument)
        {
            if (argument.Length > 0 && argument.IndexOfAny(new[] { ' ', '\t', '\n', '\v', '"' }) < 0) return argument;
            var quoted = new StringBuilder("\"");
            int backslashes = 0;
            foreach (char character in argument)
            {
                if (character == '\\')
                {
                    backslashes++;
                    continue;
                }
                // Backslashes before a quote are doubled, then the quote is escaped.
                quoted.Append('\\', character == '"' ? backslashes * 2 + 1 : backslashes);
                backslashes = 0;
                quoted.Append(character);
            }
            // Backslashes before the closing quote are doubled.
            quoted.Append('\\', backslashes * 2).Append('"');
            return quoted.ToString();
        }
    }
}

// ============================================================================
// GLOSSARY: ProcessArguments
//   Join(arguments)          Each argument quoted as needed, joined with spaces.
//   Quote(argument)          Unchanged when it has no space, tab, newline or quote; else quoted so Windows (CommandLineToArgvW)
//                            and Mono split it back exactly (backslashes before a quote doubled).
// ============================================================================
