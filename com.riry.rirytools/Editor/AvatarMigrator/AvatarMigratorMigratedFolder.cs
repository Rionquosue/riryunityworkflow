using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Feature 10: every file the tool creates goes into one root folder inside Assets,
    /// picked by the user and saved with the settings, at the original path with the leading
    /// "Assets/" removed (files from Packages/ go to root/Packages/...). Missing folders are
    /// created, and an existing file is never overwritten. Picking the folder is AvatarMigratorFolderPrompt.
    /// </summary>
    internal static class AvatarMigratorMigratedFolder
    {
        /// <summary>A new, unique asset path for a copy of the asset at assetPath, with its folders made.</summary>
        internal static string Destination(string root, string assetPath, string extension = null)
        {
            string relative = assetPath.StartsWith("Assets/", StringComparison.Ordinal) ? assetPath.Substring("Assets/".Length) : assetPath;
            string prefix = root.TrimEnd('/') + "/";
            if (assetPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                relative = assetPath.Substring(prefix.Length);
            if (extension != null) relative = Path.ChangeExtension(relative, extension);
            string destination = (root.TrimEnd('/') + "/" + relative).Replace('\\', '/');
            MakeFolder(Path.GetDirectoryName(destination).Replace('\\', '/'));
            return AssetDatabase.GenerateUniqueAssetPath(destination);
        }

        private static void MakeFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder) || AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            MakeFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}

// ============================================================================
// GLOSSARY: Avatar Migration Assistant migrated folder (AvatarMigratorMigratedFolder.cs, window: Editor/UI/AvatarMigrator/AvatarMigratorWindow.cs)
// ============================================================================
//
// AvatarMigratorMigratedFolder (this file)
//   Destination(root, path, extension)  root + the path without "Assets/" (Packages/... kept), folders made with
//                             AssetDatabase.CreateFolder, AssetDatabase.GenerateUniqueAssetPath so nothing is overwritten.
