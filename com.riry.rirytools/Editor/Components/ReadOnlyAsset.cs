using System.IO;
using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>Whether an asset can be changed in place. Used by Animation Path Repair, Controller Cleaner, Extract Animations, Find and Replace and the Constraint Train.</summary>
    internal static class ReadOnlyAsset
    {
        internal const string WriteProtected = "write-protected";

        /// <summary>
        /// Why the asset can't be changed, as the words after "is" ("inside an imported file", "in a package",
        /// "write-protected"), or null when it can. An object that isn't an asset can.
        /// </summary>
        internal static string Reason(Object asset)
        {
            string path = AssetDatabase.GetAssetPath(asset);
            if (path.Length == 0) return null;
            if (InPackage(path)) return "in a package";
            if (!AssetDatabase.IsNativeAsset(asset) || (asset.hideFlags & HideFlags.NotEditable) != 0) return "inside an imported file";
            string file = FileUtil.GetPhysicalPath(path);
            bool locked = File.Exists(file) && (File.GetAttributes(file) & FileAttributes.ReadOnly) != 0;
            return locked || !AssetDatabase.IsOpenForEdit(asset) ? WriteProtected : null;
        }

        /// <summary>Whether the path is in a package that isn't embedded in the project or taken from a local folder.</summary>
        internal static bool InPackage(string path)
        {
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(path);
            return package != null && package.source != UnityEditor.PackageManager.PackageSource.Embedded &&
                package.source != UnityEditor.PackageManager.PackageSource.Local;
        }
    }
}

// ============================================================================
// GLOSSARY: read-only assets
// ============================================================================
//
// ReadOnlyAsset (this file)
//   Reason(asset)            "in a package", "inside an imported file" (models, built-in assets), WriteProtected (the
//                            file's attribute or version control), or null when the asset can be changed.
//   InPackage(path)          In a package that is neither embedded nor from a local folder.
// ============================================================================
