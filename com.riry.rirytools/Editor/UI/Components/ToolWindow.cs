using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>Opens a tool's own window. The Main Menu keeps hidden copies of some windows, which GetWindow would take over.</summary>
    internal static class ToolWindow
    {
        /// <summary>The tool's open window, brought to the front, or a new one; never the Main Menu's copy.</summary>
        internal static T Open<T>(string title, bool utility = false) where T : EditorWindow
        {
            T window = null;
            foreach (T open in Resources.FindObjectsOfTypeAll<T>())
            {
                if ((open.hideFlags & HideFlags.HideAndDontSave) != HideFlags.HideAndDontSave) window = open;
            }
            if (window == null)
            {
                window = ScriptableObject.CreateInstance<T>();
                window.titleContent = new GUIContent(title);
                if (utility) window.ShowUtility();
                else window.Show();
            }
            window.titleContent = new GUIContent(title);
            window.Focus();
            return window;
        }
    }
}

// ============================================================================
// GLOSSARY: ToolWindow
//   Open(title, utility)     The open window of that type, focused, or a new one (utility: a floating one); skips the Main
//                            Menu's copies (hideFlags HideAndDontSave).
// ============================================================================
