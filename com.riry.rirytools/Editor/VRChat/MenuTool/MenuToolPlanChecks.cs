namespace Riry.RiryTools.Editor
{
    /// <summary>The checks Add menu and Add New Control share before each picks its edit (MenuToolPlanner).</summary>
    internal static class MenuToolPlanChecks
    {
        /// <summary>
        /// A check for a new item named name in the move's To submenu: its destination and path, the name and parent
        /// (MenuToolPlanner.CheckNewItem). before labels the check ("New menu"), kind names the
        /// item in messages ("menu"). False when the name or parent is not usable.
        /// </summary>
        internal static bool NewItem(MenuToolEntry root, MenuToolPlannedMove move, string before, string kind, string name,
            out MenuToolMoveCheck check, out string parentName)
        {
            parentName = string.IsNullOrEmpty(move.To) ? "the root menu" : move.To;
            check = new MenuToolMoveCheck { Move = move, Before = before };
            check.Destination = root.Find(move.To ?? "");
            check.After = (string.IsNullOrEmpty(move.To) ? "" : move.To + "/") + name;
            return MenuToolPlanner.CheckNewItem(check, kind, name, parentName);
        }
    }
}

// ============================================================================
// GLOSSARY: MenuToolPlanChecks
//   NewItem(...)             Destination, After path, MenuToolPlanner.CheckNewItem.
// ============================================================================
