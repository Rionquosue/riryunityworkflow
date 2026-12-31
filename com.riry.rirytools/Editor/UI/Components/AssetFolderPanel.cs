using System.IO;
using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>Asks for a folder inside Assets with the folder panel. Used by the Avatar Migration Assistant and Extract Animations.</summary>
    internal static class AssetFolderPanel
    {
        /// <summary>
        /// The folder picked, as "Assets/...", or null when cancelled. panelTitle is the folder panel's title, tool the
        /// title of the question asked when the folder is outside Assets.
        /// </summary>
        internal static string Choose(string panelTitle, string tool, string current)
        {
            while (true)
            {
                string start = string.IsNullOrEmpty(current) ? Application.dataPath : Path.Combine(RiryToolsPaths.ProjectRoot, current);
                string picked = EditorUtility.OpenFolderPanel(panelTitle, start, "");
                if (string.IsNullOrEmpty(picked)) return null;
                string asset = IconCapFiles.AssetPath(picked);
                if (asset != null) return asset;
                if (!EditorUtility.DisplayDialog(tool, "Pick a folder inside Assets.", "Pick again", "Cancel")) return null;
            }
        }
    }
}

// ============================================================================
// GLOSSARY: AssetFolderPanel
//   Choose(panelTitle, tool, current)  OpenFolderPanel starting at current; only a folder inside Assets is taken ("Pick
//                            again" otherwise).
// ============================================================================
