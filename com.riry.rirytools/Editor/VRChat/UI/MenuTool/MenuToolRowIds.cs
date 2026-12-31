using System.Collections.Generic;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Row ids for Menu Tools' trees, made from what a row shows instead of its number, so rows stay open and selected when
    /// others are added or removed.
    /// </summary>
    internal sealed class MenuToolRowIds
    {
        private readonly HashSet<int> used = new HashSet<int> { 0 };

        /// <summary>The same id for the same key; the next free one when this tree already has a row with that key.</summary>
        internal int Of(string key)
        {
            int id = Animator.StringToHash(key) & int.MaxValue;
            while (!used.Add(id)) id = (id + 1) & int.MaxValue;
            return id;
        }

        /// <summary>A menu entry's id: its path and the source it comes from.</summary>
        internal int Of(MenuToolEntry entry)
        {
            return Of(entry.Path + "\n" + entry.Origin + "\n" + (entry.Source != null ? entry.Source.name : ""));
        }
    }
}

// ============================================================================
// GLOSSARY: MenuToolRowIds
//   Of(key) / Of(entry)      A stable id from the key's hash, or from an entry's path, origin and source name; 0 is the root's.
// ============================================================================
