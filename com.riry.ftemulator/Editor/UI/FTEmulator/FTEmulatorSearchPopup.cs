using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// A dropdown with fuzzy search: a search field over a list, best matches first (FuzzyMatch). Each item shows its
    /// label and, greyed, where it comes from. Picking one closes it and hands back the item's value.
    /// </summary>
    internal sealed class FTEmulatorSearchPopup : PopupWindowContent
    {
        internal sealed class Item
        {
            internal string Value;
            internal string Label;
            internal string Detail = "";
        }

        private const float Width = 320f, Height = 320f, LineHeight = 20f;
        private const int MaxShown = 500;
        private readonly List<Item> items;
        private readonly string selected;
        private readonly Action<string> picked;
        private readonly List<Item> shown = new List<Item>();
        private string search = "";
        private string shownFor;
        private Vector2 scroll;
        private bool focused;

        private FTEmulatorSearchPopup(List<Item> items, string selected, Action<string> picked)
        {
            this.items = items;
            this.selected = selected;
            this.picked = picked;
        }

        /// <summary>Opens below activator; picked gets the chosen item's Value.</summary>
        internal static void Show(Rect activator, List<Item> items, string selected, Action<string> picked)
        {
            PopupWindow.Show(activator, new FTEmulatorSearchPopup(items, selected, picked));
        }

        public override Vector2 GetWindowSize()
        {
            return new Vector2(Width, Height);
        }

        public override void OnGUI(Rect rect)
        {
            GUI.SetNextControlName("FTEmulatorSearch");
            search = EditorGUI.TextField(new Rect(rect.x + 4f, rect.y + 4f, rect.width - 8f, 18f), search, EditorStyles.toolbarSearchField);
            if (!focused)
            {
                EditorGUI.FocusTextInControl("FTEmulatorSearch");
                focused = true;
            }
            Filter();
            var list = new Rect(rect.x, rect.y + 26f, rect.width, rect.height - 26f);
            var content = new Rect(0f, 0f, list.width - 16f, Mathf.Max(LineHeight, shown.Count * LineHeight));
            scroll = GUI.BeginScrollView(list, scroll, content);
            for (int i = 0; i < shown.Count; i++)
            {
                Item item = shown[i];
                var line = new Rect(0f, i * LineHeight, content.width, LineHeight);
                if (item.Value == selected && Event.current.type == EventType.Repaint) EditorGUI.DrawRect(line, new Color(0.24f, 0.48f, 0.9f, 0.25f));
                if (GUI.Button(line, GUIContent.none, GUIStyle.none))
                {
                    picked(item.Value);
                    editorWindow.Close();
                    GUIUtility.ExitGUI();
                }
                EditorGUI.LabelField(new Rect(line.x + 4f, line.y, line.width * 0.62f, line.height), new GUIContent(item.Label, item.Label));
                EditorGUI.LabelField(new Rect(line.x + line.width * 0.62f, line.y, line.width * 0.38f - 4f, line.height), new GUIContent(item.Detail, item.Detail), EditorStyles.miniLabel);
            }
            if (shown.Count == 0) EditorGUI.LabelField(new Rect(4f, 0f, content.width, LineHeight), "Nothing matches.", EditorStyles.miniLabel);
            GUI.EndScrollView();
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Return && shown.Count > 0)
            {
                picked(shown[0].Value);
                editorWindow.Close();
                GUIUtility.ExitGUI();
            }
        }

        // The items in their own order while the search is empty; otherwise the best matches first.
        private void Filter()
        {
            if (shownFor == search) return;
            shownFor = search;
            shown.Clear();
            if (string.IsNullOrEmpty(search))
            {
                for (int i = 0; i < items.Count && i < MaxShown; i++) shown.Add(items[i]);
                return;
            }
            var byLabel = new Dictionary<string, List<Item>>(StringComparer.Ordinal);
            foreach (Item item in items)
            {
                if (!byLabel.TryGetValue(item.Label, out List<Item> same)) byLabel[item.Label] = same = new List<Item>();
                same.Add(item);
            }
            foreach (string label in FuzzyMatch.Ranked(byLabel.Keys, name => FuzzyMatch.Score(name, search), MaxShown))
                shown.AddRange(byLabel[label]);
        }
    }
}

// ============================================================================
// GLOSSARY: FTEmulator search popup
// ============================================================================
//
// FTEmulatorSearchPopup (this file)  The Remap target dropdown (PopupWindowContent, 320 x 320).
//   Item                     Value (handed back), Label, Detail (where it comes from, greyed).
//   Show(activator, items, selected, picked)  Opens below activator; the selected item is highlighted.
//   OnGUI                    The search field (focused on open), then the list; clicking an item, or Return for the first,
//                            calls picked and closes.
//   Filter                   Empty search: the items in order; else FuzzyMatch.Ranked by label (best first), at most 500.
