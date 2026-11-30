using UnityEditor;

namespace Riry.RiryTools.Editor
{
    /// <summary>The progress bar shown while Blender exports a Better FBX source (ImportPresetBetterFBX.Export's progress).</summary>
    internal static class ImportPresetExportProgress
    {
        internal const string Title = "Better FBX export";

        /// <summary>Shows the message at done (0..1); true when the user cancels.</summary>
        internal static bool Show(string message, float done)
        {
            return EditorUtility.DisplayCancelableProgressBar(Title, message, done);
        }

        internal static void Clear()
        {
            EditorUtility.ClearProgressBar();
        }
    }
}

// ============================================================================
// GLOSSARY: ImportPresetExportProgress
//   Title                    "Better FBX export".
//   Show(message, done) / Clear()  The cancellable progress bar / takes it down.
// ============================================================================
