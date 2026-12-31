using System.Collections.Generic;
using System.Linq;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Change order: the slots a submenu's controls take (paged as VRCFury pages them: 7 controls and a Next submenu per
    /// full page), and the planned moves that give a chosen order. Change order plans ordinary moves (a VRCFury Reorder
    /// Menu Item, or the control moved in its menu asset); Destructive Change order reorders the menu assets themselves
    /// (a native menu or the menu a VRCFury Full Controller adds), so controls with no menu asset can't be moved by it.
    /// </summary>
    internal static class MenuToolChangeOrder
    {
        /// <summary>Whether a submenu with count controls is split into pages ("Next" submenus): VRCFury does it past 8.</summary>
        internal static bool Paged(int count, bool vrcfury)
        {
            return vrcfury && count > MenuToolScanner.MaxControls;
        }

        /// <summary>
        /// Page (1-based) and slot (1-based) of each of count controls, as the radial preview pages them: a page that has 7
        /// and more than one control left gets slot 8 as Next.
        /// </summary>
        internal static List<KeyValuePair<int, int>> Slots(int count, bool paged)
        {
            var slots = new List<KeyValuePair<int, int>>();
            int page = 1, slot = 0;
            for (int i = 0; i < count; i++)
            {
                if (paged && slot == MenuToolScanner.MaxControls - 1 && count - i > 1)
                {
                    page++;
                    slot = 0;
                }
                slot++;
                slots.Add(new KeyValuePair<int, int>(page, slot));
            }
            return slots;
        }

        /// <summary>Whether the plan can move this control within its submenu (pagination's own Next pages can't move).</summary>
        internal static bool CanMove(MenuToolEntry entry, bool destructive)
        {
            if (entry == null || entry.Generated) return false;
            if (!destructive) return true;
            // Destructive: only a control in a menu asset (native, or a VRCFury Full Controller's); Modular Avatar is left out.
#if RIRYTOOLS_MENUTOOL_MA
            if (entry.Origin == MenuToolOrigin.ModularAvatar) return false;
#endif
            return entry.OwnerMenu != null;
        }

        /// <summary>
        /// The planned moves (in order) that turn parent's children into order. Each puts a control in its final place,
        /// front to back; a control that can't move is never moved, so one in its way that can is sent to the end first and
        /// placed when its turn comes.
        /// </summary>
        internal static List<MenuToolPlannedMove> Moves(MenuToolEntry parent, IList<MenuToolEntry> order, bool destructive)
        {
            var moves = new List<MenuToolPlannedMove>();
            var current = new List<MenuToolEntry>(parent.Children);
            if (current.Count != order.Count) return moves;
            for (int k = 0; k < order.Count; k++)
            {
                // Each control is sent to the end at most once, so this ends.
                int guard = order.Count * 2;
                while (current[k] != order[k] && guard-- > 0)
                {
                    MenuToolEntry want = order[k];
                    if (CanMove(want, destructive))
                    {
                        moves.Add(Move(want, current, parent, k, destructive));
                        current.Remove(want);
                        current.Insert(k, want);
                    }
                    else
                    {
                        MenuToolEntry blocking = current[k];
                        if (!CanMove(blocking, destructive)) return new List<MenuToolPlannedMove>();
                        moves.Add(Move(blocking, current, parent, -1, destructive));
                        current.Remove(blocking);
                        current.Add(blocking);
                    }
                }
            }
            return moves;
        }

        // current: the order the moves before this one give, which numbers entries of the same name.
        private static MenuToolPlannedMove Move(MenuToolEntry entry, List<MenuToolEntry> current, MenuToolEntry parent, int index, bool destructive)
        {
            int occurrence = current.TakeWhile(child => child != entry).Count(child => child.Name == entry.Name);
            string from = (parent.Path.Length == 0 ? "" : parent.Path + "/") + MenuToolEntry.Part(entry.Name, occurrence);
            return new MenuToolPlannedMove { From = from, To = parent.Path, Index = index, Destructive = destructive };
        }
    }
}

// ============================================================================
// GLOSSARY: MenuToolChangeOrder
//   Paged(count, vrcfury)    Over 8 controls with VRCFury: pages of 7 and a Next submenu.
//   Slots(count, paged)      (page, slot) per control, as MenuToolPreviewMenus pages them.
//   CanMove(entry, destructive)  Not a pagination page; destructive also needs a menu asset (not Modular Avatar).
//   Moves(parent, order, destructive)  Same-submenu planned moves, front to back, giving the chosen order.
// ============================================================================
