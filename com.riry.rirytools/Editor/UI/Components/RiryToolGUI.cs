using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>Shared IMGUI helpers.</summary>
    internal static class RiryToolGUI
    {
        /// <summary>
        /// Stop all tool scripts: while it is on, a window draws only this notice. True when it drew it (the window then
        /// draws nothing else).
        /// </summary>
        internal static bool Stopped()
        {
            if (!StopAllToolScripts.Active) return false;
            EditorGUILayout.LabelField("RiryTools is stopped (" + StopAllToolScripts.DisplayName +
                "). Turn it off in Tools > RiryTools > Debug Tools.", new GUIStyle(EditorStyles.helpBox) { wordWrap = true });
            return true;
        }

        /// <summary>For a UI Toolkit window's CreateGUI: the same notice as its only content; true while stopped.</summary>
        internal static bool Stopped(UnityEngine.UIElements.VisualElement root)
        {
            if (!StopAllToolScripts.Active) return false;
            root.Add(new UnityEngine.UIElements.IMGUIContainer(() => Stopped()));
            return true;
        }

        private static GUIStyle linkRow;
        private static readonly int LinkRowHash = "RiryToolGUI.LinkRow".GetHashCode();

        /// <summary>
        /// A link as wide as the layout: long text wraps, Tab reaches it, and Enter or Space clicks it. True when clicked.
        /// </summary>
        internal static bool LinkRow(GUIContent content)
        {
            if (linkRow == null) linkRow = new GUIStyle(EditorStyles.linkLabel) { wordWrap = true, stretchWidth = true };
            Rect rect = GUILayoutUtility.GetRect(content, linkRow, GUILayout.ExpandWidth(true));
            int id = GUIUtility.GetControlID(LinkRowHash, FocusType.Keyboard, rect);
            EditorGUIUtility.AddCursorRect(rect, MouseCursor.Link);
            Event current = Event.current;
            bool focused = GUIUtility.keyboardControl == id;
            switch (current.GetTypeForControl(id))
            {
                case EventType.MouseDown:
                    if (current.button != 0 || !rect.Contains(current.mousePosition)) break;
                    GUIUtility.hotControl = GUIUtility.keyboardControl = id;
                    current.Use();
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl != id) break;
                    GUIUtility.hotControl = 0;
                    current.Use();
                    return rect.Contains(current.mousePosition);
                case EventType.KeyDown:
                    if (!focused || current.keyCode != KeyCode.Return && current.keyCode != KeyCode.KeypadEnter && current.keyCode != KeyCode.Space) break;
                    current.Use();
                    return true;
                case EventType.Repaint:
                    // The row with the keyboard focus is shaded.
                    if (focused) EditorGUI.DrawRect(rect, new Color(0.5f, 0.5f, 0.5f, 0.25f));
                    linkRow.Draw(rect, content, id);
                    break;
            }
            return false;
        }

        /// <summary>The end of text that fits width, with "…" in front when it was cut.</summary>
        internal static string FitFromStart(string text, float width, GUIStyle style)
        {
            if (style.CalcSize(new GUIContent(text)).x <= width) return text;
            int low = 0, high = text.Length;
            while (low < high)
            {
                int mid = (low + high) / 2;
                if (style.CalcSize(new GUIContent("\u2026" + text.Substring(mid))).x <= width) high = mid;
                else low = mid + 1;
            }
            return "\u2026" + text.Substring(low);
        }

        /// <summary>A label as wide as the layout, cut from the start when it is too long; the tooltip shows all of it.</summary>
        internal static void CutLabel(string text, string tooltip, GUIStyle style)
        {
            Rect rect = GUILayoutUtility.GetRect(GUIContent.none, style, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint) GUI.Label(rect, new GUIContent(FitFromStart(text, rect.width, style), tooltip), style);
        }

        /// <summary>
        /// Call after an action that can open a dialog or file panel from a window's OnGUI. A modal
        /// window repaints other windows while it is open, which leaves this window's layout groups
        /// out of step; this ends the current draw (GUIUtility.ExitGUI) so the window starts a
        /// fresh one, instead of logging layout errors and drawing that frame wrongly. Does nothing
        /// outside OnGUI, so it is safe on paths also reached from menus or delayed calls.
        /// Never call it inside a try that catches Exception: ExitGUI works by throwing.
        /// </summary>
        internal static void ExitAfterModal()
        {
            // Event.current is only set while a GUI event is being handled (GUIUtility.guiDepth is internal).
            if (Event.current != null) GUIUtility.ExitGUI();
        }

        /// <summary>
        /// For a window setting drawn as field = Set(this, name, field, EditorGUILayout.X(..., field)):
        /// when the control changed the value, records the owner for Undo first (while it still holds
        /// the old value), then returns the new value to assign. Unchanged, it returns the current value.
        /// </summary>
        internal static T Set<T>(Object owner, string undoName, T current, T edited)
        {
            if (EqualityComparer<T>.Default.Equals(current, edited)) return current;
            if (owner != null) Undo.RecordObject(owner, undoName);
            return edited;
        }

        /// <summary>
        /// Runs each on every item behind a cancellable progress bar that shows the item's label; Cancel stops before
        /// the next item. The bar is cleared when done, cancelled or failed. False when it was cancelled.
        /// </summary>
        internal static bool ProgressEach<T>(string title, IList<T> items, System.Func<T, string> label, System.Action<T> each)
        {
            try
            {
                for (int i = 0; i < items.Count; i++)
                {
                    if (EditorUtility.DisplayCancelableProgressBar(title, label(items[i]), (float)i / items.Count)) return false;
                    each(items[i]);
                }
                return true;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }
    }
}

// ============================================================================
// GLOSSARY: shared IMGUI helpers
// ============================================================================
//
// RiryToolGUI.Stopped()     Draws the Stop all tool scripts notice and returns true while it is on; the window then draws
//                           nothing else. Stopped(root) does the same in a UI Toolkit window's CreateGUI.
// RiryToolGUI.LinkRow(content)  A link that wraps over the width of its layout, with keyboard focus (Tab, then Enter or
//                           Space); true when clicked.
// RiryToolGUI.FitFromStart(text, width, style)  The end of text that fits width, with "…" in front when cut (binary search).
// RiryToolGUI.CutLabel(text, tooltip, style)  A label over the width of its layout, cut with FitFromStart.
// RiryToolGUI.ProgressEach(title, items, label, each)  Runs each on every item behind a cancellable progress bar; false when
//                           cancelled.
// RiryToolGUI.Set(owner, name, current, edited)  A window setting's new value, after recording the owner for Undo when it
//                           changed, so Ctrl+Z puts the setting back.
// RiryToolGUI.ExitAfterModal()  After a dialog or file panel opened from OnGUI: GUIUtility.ExitGUI when inside OnGUI
//                           (Event.current is set), so the draw restarts cleanly; nothing elsewhere.
