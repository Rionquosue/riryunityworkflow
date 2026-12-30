using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>What a run did, and what needs a look; shown after the run and logged.</summary>
    internal sealed class AvatarMigratorRunReport
    {
        internal const string IdenticalTitle = "Already on the target with the same values, not copied:";

        internal int Copied;
        internal int CreatedObjects;
        internal int CopiedPrefabs;
        internal int PrefabsAlreadyThere;
        // "Possible issues with": things the user should investigate (prefab overrides, missing meshes, the upgrade).
        internal readonly List<string> PossibleIssues = new List<string>();
        internal readonly List<string> NotCopied = new List<string>();
        // Components not copied because the target already has one with every value the same.
        internal readonly List<string> Identical = new List<string>();
        internal readonly List<string> ReferencesCleared = new List<string>();
        internal readonly List<string> Failures = new List<string>();
        // Unpacked prefabs placed again as child prefabs (AvatarMigratorCopyRun.RepackPrefabs.cs).
        internal readonly List<string> Repacked = new List<string>();
        // Their instance roots, which the window ticks for Retarget animations.
        internal readonly List<GameObject> RepackedRoots = new List<GameObject>();
        // Feature 15: files written to disk, which Undo does not cover.
        internal readonly List<string> FilesCreated = new List<string>();
        // A dry run: everything was undone straight after, so the report says what Copy would do.
        internal bool DryRun;
        // A Retarget animations run: it copies no components, so its summary counts only the files.
        internal bool Retarget;

        internal string Summary
        {
            get
            {
                if (Retarget) return "Animations retargeted: " + FilesCreated.Count + " file" + (FilesCreated.Count == 1 ? "" : "s") + " created.";
                return (DryRun ? "Dry run, nothing was changed. Copy would do: " : "") + Copied + " component" + (Copied == 1 ? "" : "s") + " copied, " + CopiedPrefabs + " prefab" + (CopiedPrefabs == 1 ? "" : "s") +
                    " copied (" + PrefabsAlreadyThere + " already on the target), " + CreatedObjects + " object" + (CreatedObjects == 1 ? "" : "s") +
                    " created, " + Identical.Count + " identical component" + (Identical.Count == 1 ? "" : "s") + " skipped, " +
                    FilesCreated.Count + " file" + (FilesCreated.Count == 1 ? "" : "s") + " created.";
            }
        }

        internal string Text()
        {
            var text = new StringBuilder(Summary);
            Section(text, "Unpacked prefabs placed as child prefabs (changes kept as overrides):", Repacked);
            Section(text, "Possible issues with:", PossibleIssues);
            Section(text, "Not copied:", NotCopied);
            Section(text, IdenticalTitle, Identical);
            Section(text, "References set to none:", ReferencesCleared);
            Section(text, "Failed steps:", Failures);
            Section(text, "Files created (not covered by Undo):", FilesCreated);
            return text.ToString();
        }

        private static void Section(StringBuilder text, string title, List<string> lines)
        {
            if (lines.Count == 0) return;
            text.Append("\n\n").Append(title);
            foreach (string line in lines) text.Append("\n- ").Append(line);
        }
    }
}

// ============================================================================
// GLOSSARY: Avatar Migration Assistant report (AvatarMigratorRunReport.cs, window: Editor/UI/AvatarMigrator/AvatarMigratorWindow.cs)
// ============================================================================
//
// AvatarMigratorRunReport            Counts (Copied, CreatedObjects, CopiedPrefabs, PrefabsAlreadyThere) and lines:
//                            PossibleIssues ("Possible issues with:", to investigate), NotCopied, Identical (IdenticalTitle:
//                            the target already has it with every value the same), ReferencesCleared,
//                            Failures, Repacked (unpacked prefabs placed again as child prefabs) with RepackedRoots (their
//                            instance roots, ticked for Retarget animations), FilesCreated (feature 15: files on disk are
//                            not covered by Undo).
//   DryRun / Retarget        A dry run (everything undone; the summary starts "Dry run, nothing was changed. Copy would
//                            do:") / a Retarget animations run (copies no components; the summary is "Animations
//                            retargeted: n file(s) created.").
//   Summary / Text()         The one-line summary / the summary and each non-empty section, as logged.
// AvatarMigratorRunReportWindow      Open(report) (Editor/UI/AvatarMigrator/AvatarMigratorRunReportWindow.cs): logs Text(), then a
//                            utility window titled "<Title>: done" or ": dry run" with the summary and each section; Close.
//                            640 x 480 at the main window's centre, minSize 420 x 260.
