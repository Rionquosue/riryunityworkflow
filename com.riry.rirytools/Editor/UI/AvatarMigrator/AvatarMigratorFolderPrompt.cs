using UnityEditor;

namespace Riry.RiryTools.Editor
{
    /// <summary>Asks for the Avatar Migration Assistant's migrated-files folder (AvatarMigratorMigratedFolder).</summary>
    internal static class AvatarMigratorFolderPrompt
    {
        /// <summary>A valid root folder, asking for one when none is set; false when the user cancels.</summary>
        internal static bool Ensure(AvatarMigratorSettings settings)
        {
            if (!string.IsNullOrEmpty(settings.MigratedFolder) && AssetDatabase.IsValidFolder(settings.MigratedFolder)) return true;
            string chosen = Choose(settings.MigratedFolder);
            if (chosen == null) return false;
            settings.MigratedFolder = chosen;
            settings.Save();
            return true;
        }

        /// <summary>A folder inside Assets picked with the folder panel, as "Assets/...", or null.</summary>
        internal static string Choose(string current)
        {
            return AssetFolderPanel.Choose("Folder for migrated files", AvatarMigratorWindow.Title, current);
        }
    }
}

// ============================================================================
// GLOSSARY: AvatarMigratorFolderPrompt
//   Ensure(settings)          settings.MigratedFolder, asked for (Choose) when it is not a folder; saved with the settings.
//   Choose(current)           AssetFolderPanel.Choose with this tool's titles.
// ============================================================================
