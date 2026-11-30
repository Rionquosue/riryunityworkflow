using System.IO;
using UnityEditor;

namespace Riry.RiryTools.Editor
{
    /// <summary>Project folders: creates an asset folder and any missing parents.</summary>
    internal static class AssetFolders
    {
        /// <summary>Creates folder (an asset path such as "Assets/A/B") and missing parents; returns an error, or null.</summary>
        internal static string Ensure(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return null;
            string parent = Path.GetDirectoryName(folder);
            if (string.IsNullOrEmpty(parent)) return "could not create " + folder;
            parent = parent.Replace('\\', '/');
            string error = Ensure(parent);
            if (error != null) return error;
            string guid = AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
            return string.IsNullOrEmpty(guid) ? "could not create " + folder : null;
        }
    }
}

// ============================================================================
// GLOSSARY: AssetFolders
//   Ensure(folder)           Creates the folder and its missing parents (AssetDatabase.CreateFolder); an error or null.
//                            Used by Extract Animations, Menu Tools' new menu assets and Find Unused Assets.
// ============================================================================
