using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// The Menu Tools' Change order popup: a submenu's controls in their slots, page by page when VRCFury pages them (slots
    /// 1-7 and a greyed slot 8 for Next), dragged into a new order across pages. Plan order hands the moves to the window,
    /// which plans them; nothing changes until Apply. Destructive Change order greys the controls that have no menu asset.
    /// </summary>
    internal sealed class MenuToolChangeOrderWindow : EditorWindow
    {
        internal const string Title = "Change order";
        internal const string DestructiveTitle = "Destructive Change order";
        private static readonly Vector2 Size = new Vector2(360f, 420f);

        [NonSerialized] private MenuToolEntry parent;
        [NonSerialized] private List<MenuToolEntry> order;
        [NonSerialized] private bool destructive;
        [NonSerialized] private bool paged;
        [NonSerialized] private Action<List<MenuToolPlannedMove>> plan;
        [NonSerialized] private ReorderableList list;
        private Vector2 scroll;

        /// <summary>Opens the popup for parent's children; plan gets the moves when the user plans the order.</summary>
        internal static void Open(MenuToolEntry parent, bool vrcfury, bool destructive, Action<List<MenuToolPlannedMove>> plan)
        {
            var window = CreateInstance<MenuToolChangeOrderWindow>();
            window.titleContent = new GUIContent(destructive ? DestructiveTitle : Title);
            window.parent = parent;
            window.order = new List<MenuToolEntry>(parent.Children);
            window.destructive = destructive;
            window.paged = MenuToolChangeOrder.Paged(parent.Children.Count, vrcfury);
            window.plan = plan;
            window.minSize = Size;
            window.ShowUtility();
        }

        private void OnGUI()
        {
            if (RiryToolGUI.Stopped()) return;
            if (parent == null || order == null)
            {
                Close();
                return;
            }
            if (list == null) list = MakeList();
            EditorGUILayout.LabelField(parent.Parent == null ? "Root menu" : MenuToolRichText.Plain(parent.Path), EditorStyles.boldLabel);
            if (destructive)
                EditorGUILayout.HelpBox("Reorders the menu assets themselves: everything that uses them changes. Greyed controls " +
                    "have no menu asset (VRCFury Toggles, Modular Avatar items) and keep their place among the others.", MessageType.Warning);
            using (var view = new EditorGUILayout.ScrollViewScope(scroll))
            {
                scroll = view.scrollPosition;
                list.DoLayoutList();
            }
            bool changed = false;
            for (int i = 0; i < order.Count; i++) changed |= order[i] != parent.Children[i];
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Cancel")) Close();
                using (new EditorGUI.DisabledScope(!changed))
                {
                    if (GUILayout.Button(new GUIContent("Plan order", "Adds the moves to the plan; Apply makes them.")))
                    {
                        List<MenuToolPlannedMove> moves = MenuToolChangeOrder.Moves(parent, order, destructive);
                        Close();
                        if (moves.Count > 0) plan(moves);
                    }
                }
            }
        }

        private ReorderableList MakeList()
        {
            var made = new ReorderableList(order, typeof(MenuToolEntry), true, false, false, false);
            float line = EditorGUIUtility.singleLineHeight + 2f;
            made.elementHeightCallback = index => line * (1 + (PageStarts(index) ? 1 : 0) + (NextAfter(index) ? 1 : 0));
            made.drawElementCallback = (rect, index, active, focused) =>
            {
                List<KeyValuePair<int, int>> slots = MenuToolChangeOrder.Slots(order.Count, paged);
                var row = new Rect(rect.x, rect.y + 1f, rect.width, EditorGUIUtility.singleLineHeight);
                if (PageStarts(index))
                {
                    EditorGUI.LabelField(row, "Page " + slots[index].Key, EditorStyles.miniBoldLabel);
                    row.y += line;
                }
                MenuToolEntry entry = order[index];
                using (new EditorGUI.DisabledScope(!MenuToolChangeOrder.CanMove(entry, destructive)))
                {
                    EditorGUI.LabelField(new Rect(row.x, row.y, 28f, row.height), slots[index].Value.ToString());
                    EditorGUI.LabelField(new Rect(row.x + 28f, row.y, row.width - 28f, row.height),
                        new GUIContent(MenuToolRichText.Plain(entry.Name), entry.Icon, entry.Origin.ToString()));
                }
                if (NextAfter(index))
                {
                    row.y += line;
                    using (new EditorGUI.DisabledScope(true))
                    {
                        EditorGUI.LabelField(new Rect(row.x, row.y, 28f, row.height), MenuToolScanner.MaxControls.ToString());
                        EditorGUI.LabelField(new Rect(row.x + 28f, row.y, row.width - 28f, row.height), "Next (made by VRCFury)");
                    }
                }
            };
            // A greyed control stays where it was: a drag of one is put back.
            made.onReorderCallbackWithDetails = (reordered, oldIndex, newIndex) =>
            {
                MenuToolEntry moved = order[newIndex];
                if (MenuToolChangeOrder.CanMove(moved, destructive)) return;
                order.RemoveAt(newIndex);
                order.Insert(oldIndex, moved);
            };
            return made;
        }

        private bool PageStarts(int index)
        {
            return paged && MenuToolChangeOrder.Slots(order.Count, true)[index].Value == 1;
        }

        // The last control of a full page: slot 8 below it is VRCFury's Next.
        private bool NextAfter(int index)
        {
            if (!paged || index + 1 >= order.Count) return false;
            List<KeyValuePair<int, int>> slots = MenuToolChangeOrder.Slots(order.Count, true);
            return slots[index + 1].Key != slots[index].Key;
        }
    }
}

// ============================================================================
// GLOSSARY: MenuToolChangeOrderWindow
//   Title / DestructiveTitle  "Change order" / "Destructive Change order": the popup's title and the radial menu's entries.
//   Open(parent, vrcfury, destructive, plan)  The popup (ShowUtility) for parent's controls, paged when VRCFury pages them.
//   OnGUI()                  The submenu's name, the destructive warning, the slots list, then Cancel and Plan order
//                            (MenuToolChangeOrder.Moves handed to plan).
//   MakeList()               ReorderableList: "Page n" above a page's slot 1, the slot number and the control, a greyed
//                            slot 8 "Next" after a full page; a drag of a greyed control is put back.
// ============================================================================
