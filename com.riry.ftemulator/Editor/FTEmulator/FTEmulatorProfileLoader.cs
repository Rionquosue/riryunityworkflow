using System;
using System.Collections.Generic;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Loads one kind of FTEmulator profile from its files: each read, checked for a duplicate id and added, with a file's
    /// problem collected instead of stopping the rest. The catalog keeps the parsers and its own checks.
    /// </summary>
    internal static class FTEmulatorProfileLoader
    {
        /// <summary>
        /// For each (file name, text): read(text), then a FormatException when find(id) already has one, else add. kind
        /// names the profile in the duplicate message ("hardware"); FormatExceptions become "file: message" in problems.
        /// </summary>
        internal static void Load<T>(IEnumerable<KeyValuePair<string, string>> files, Func<string, T> read, Func<T, string> id,
            Func<string, T> find, Action<T> add, string kind, List<string> problems) where T : class
        {
            foreach (KeyValuePair<string, string> file in files)
            {
                try
                {
                    T profile = read(file.Value);
                    if (find(id(profile)) != null) throw new FormatException("the id \"" + id(profile) + "\" is used by another " + kind + " profile");
                    add(profile);
                }
                catch (FormatException exception)
                {
                    problems.Add(file.Key + ": " + exception.Message);
                }
            }
        }
    }
}

// ============================================================================
// GLOSSARY: FTEmulatorProfileLoader
//   Load(files, read, id, find, add, kind, problems)  Reads each file's profile, rejects a duplicate id, adds it; problems
//                            get "file: message" for each FormatException.
// ============================================================================
