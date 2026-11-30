using System;
using System.Collections.Generic;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Import Presets' starting picks: the presets folders' ImportPreset.md files already hold, turned into Picks. Shared by
    /// the folder window and the quick (multi-folder) window; each keeps its own layout.
    /// </summary>
    internal static class ImportPresetSelection
    {
        /// <summary>
        /// Adds a Pick for each of the rules' file types not already in picks (matched by label, case-insensitive). Returns the
        /// first added rule's configuration, or null.
        /// </summary>
        internal static string Add(ImportPresetMarker.Rules rules, List<ImportPresetFolderRules.Pick> picks)
        {
            string configuration = null;
            foreach (ImportPresetMarker.TypeRule rule in rules.TypeRules)
            {
                if (picks.Exists(pick => string.Equals(pick.Label, rule.Label, StringComparison.OrdinalIgnoreCase))) continue;
                picks.Add(new ImportPresetFolderRules.Pick { Label = rule.Label, Configuration = rule.Configuration, Preset = rule.Preset });
                if (configuration == null) configuration = rule.Configuration;
            }
            return configuration;
        }

        /// <summary>The picks of every folder's ImportPreset.md, the first folder's winning per file type, and the first configuration.</summary>
        internal static List<ImportPresetFolderRules.Pick> FromFolders(IEnumerable<string> folders, out string configuration)
        {
            var picks = new List<ImportPresetFolderRules.Pick>();
            configuration = null;
            foreach (string folder in folders)
            {
                string first = Add(ImportPresetFolderRules.Read(folder), picks);
                if (configuration == null) configuration = first;
            }
            return picks;
        }
    }
}

// ============================================================================
// GLOSSARY: ImportPresetSelection
//   Add(rules, picks)        A Pick per file type not yet picked; the first configuration added.
//   FromFolders(folders, out configuration)  Add over each folder's rules (ImportPresetFolderRules.Read).
// ============================================================================
