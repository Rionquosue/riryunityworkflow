using UnityEditor;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Blendshape Sync's drawing: one job in its popup (BlendshapeSyncWindow.UI.cs), and the case-sensitivity question a
    /// job asks when names clash ignoring case. The jobs themselves are BlendshapeSyncJob (Editor/BlendshapeSync/).
    /// </summary>
    [InitializeOnLoad]
    internal static partial class BlendshapeSyncWindow
    {
        static BlendshapeSyncWindow()
        {
            BlendshapeSyncJob.AskCaseSensitive = AskCaseSensitive;
        }

        private static bool AskCaseSensitive(string problem)
        {
            return EditorUtility.DisplayDialog("Blendshape Sync",
                "Several blendshape names match when case is ignored. Match names case-sensitively?\n\n" +
                problem, "Case-sensitive", "Keep Ignoring Case");
        }
    }
}

// ============================================================================
// GLOSSARY: Blendshape Sync window
// BlendshapeSyncWindow is a static drawing class: UI/BlendshapeSync/BlendshapeSyncWindow(.UI).cs.
// ============================================================================
//
// BlendshapeSyncWindow (this part)
//   static constructor         Hands AskCaseSensitive to BlendshapeSyncJob.AskCaseSensitive at load.
//   AskCaseSensitive(problem)  "Case-sensitive" / "Keep Ignoring Case" dialog; true for case-sensitive.
