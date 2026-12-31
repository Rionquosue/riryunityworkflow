using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Refresh Scripts: closes every open RiryTools window, imports changed files (so scripts edited outside Unity, or with
    /// Auto Refresh off, are compiled), reloads the script domain, then reopens those windows at their old positions
    /// with fresh state, so a reworked window shows its new layout without restarting Unity. Docked windows reopen
    /// floating at the same spot. Unity 2022.3 has no menu item for a domain reload.
    /// </summary>
    [InitializeOnLoad]
    internal static class RefreshScripts
    {
        // The name on the Tools menu entry and the Main Menu's button.
        internal const string DisplayName = "Refresh Scripts";
        private const string Key = "RiryTools.RefreshScripts.Reopen";

        [Serializable]
        private sealed class Reopen
        {
            public List<string> Types = new List<string>();
            public List<Rect> Positions = new List<Rect>();
            // Each window's title and minimum size: set by its Open(), which reopening does not call.
            public List<string> Titles = new List<string>();
            public List<Vector2> MinSizes = new List<Vector2>();
        }

        static RefreshScripts()
        {
            if (StopAllToolScripts.Active) return;
            if (SessionState.GetString(Key, "").Length == 0) return;
            // The list stays saved until the reopen runs: a further reload before the next editor update (an import that
            // recompiles, or an editor that is not updating) drops this delayCall, and the next domain schedules it again.
            EditorApplication.delayCall += ReopenSaved;
        }

        private static void ReopenSaved()
        {
            string json = SessionState.GetString(Key, "");
            if (json.Length == 0) return;
            SessionState.EraseString(Key);
            ReopenWindows(json);
        }

        internal static void Run()
        {
            var reopen = new Reopen();
            foreach (EditorWindow window in OpenWindows())
            {
                reopen.Types.Add(window.GetType().AssemblyQualifiedName);
                reopen.Positions.Add(window.position);
                reopen.Titles.Add(window.titleContent.text);
                reopen.MinSizes.Add(window.minSize);
                window.Close();
            }
            // Also with no windows, so the completion is logged after the reload.
            SessionState.SetString(Key, JsonUtility.ToJson(reopen));
            RiryLog.Info(RiryLog.RefreshScripts, "Reloading scripts" + (reopen.Types.Count > 0 ? "; closed " + reopen.Types.Count +
                " RiryTools window(s) to reopen after the reload." : "."));
            AssetDatabase.Refresh();
            EditorUtility.RequestScriptReload();
        }

        // RiryTools windows shown on screen. Windows hosted unseen in the Main Menu have no host view and are skipped:
        // the Main Menu makes them again.
        private static List<EditorWindow> OpenWindows()
        {
            FieldInfo parent = typeof(EditorWindow).GetField("m_Parent", BindingFlags.Instance | BindingFlags.NonPublic);
            return Resources.FindObjectsOfTypeAll<EditorWindow>()
                .Where(w => w != null && w.GetType().Namespace != null && w.GetType().Namespace.StartsWith("Riry.RiryTools", StringComparison.Ordinal))
                .Where(w => parent == null || parent.GetValue(w) != null)
                .ToList();
        }

        private static void ReopenWindows(string json)
        {
            Reopen reopen;
            try { reopen = JsonUtility.FromJson<Reopen>(json); }
            catch (ArgumentException exception)
            {
                RiryLog.Warn(RiryLog.RefreshScripts, "Scripts reloaded; the windows closed before it could not be reopened: " + exception.Message);
                return;
            }
            var skipped = new List<string>();
            int reopened = 0;
            for (int i = 0; i < reopen.Types.Count; i++)
            {
                Type type = Type.GetType(reopen.Types[i], false);
                if (type == null || !typeof(EditorWindow).IsAssignableFrom(type) || type.IsAbstract)
                {
                    // A window class renamed or removed by the change that was reloaded.
                    skipped.Add(i < reopen.Titles.Count ? reopen.Titles[i] : reopen.Types[i]);
                    continue;
                }
                var window = (EditorWindow)ScriptableObject.CreateInstance(type);
                if (i < reopen.Titles.Count) window.titleContent = new GUIContent(reopen.Titles[i]);
                if (i < reopen.MinSizes.Count) window.minSize = reopen.MinSizes[i];
                window.Show();
                if (i < reopen.Positions.Count) window.position = reopen.Positions[i];
                reopened++;
            }
            RiryLog.Info(RiryLog.RefreshScripts, "Scripts reloaded" + (reopened > 0 ? "; reopened " + reopened + " window(s)." : "."));
            if (skipped.Count > 0)
                RiryLog.Warn(RiryLog.RefreshScripts, "Not reopened (the window's class no longer exists): " + string.Join(", ", skipped));
        }
    }
}

// ============================================================================
// GLOSSARY: Refresh Scripts
// The menu entry, Tools > RiryTools > Debug Tools > Refresh Scripts, is in Editor/UI/RiryToolsMenuBar.cs; the Main Menu's Debug Tools tab
// has the same button. Both use DisplayName and call Run().
// ============================================================================
//
// RefreshScripts (this file)
//   DisplayName          "Refresh Scripts": the menu entry's and the Main Menu button's name.
//   Key                  SessionState RiryTools.RefreshScripts.Reopen: the windows to reopen after the reload (Reopen as JSON).
//   Reopen               Types (assembly-qualified names), Positions, Titles and MinSizes of the windows that were open.
//   Run()                Records and closes the open RiryTools windows, imports changed files (AssetDatabase.Refresh) and
//                        requests a script reload.
//   OpenWindows()        RiryTools windows shown on screen (namespace Riry.RiryTools); windows hosted unseen in the Main
//                        Menu have no host view (m_Parent) and are skipped.
//   RefreshScripts()     [InitializeOnLoad] After the reload, unless Stop all tool scripts is on, has ReopenSaved reopen
//                        the recorded windows (ReopenWindows) on the next editor update; the list is kept until then. A window whose type no longer exists (renamed or removed) is skipped.
