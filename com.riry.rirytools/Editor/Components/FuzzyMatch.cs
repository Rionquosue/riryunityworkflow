using System;
using System.Collections.Generic;

namespace Riry.RiryTools.Editor
{
    /// <summary>Ranks how well a name matches typed text; used by Animation Path Repair, Clean Animation Keys, Find and Replace, GUID Tools and Import Presets.</summary>
    internal static class FuzzyMatch
    {
        /// <summary>3 when the name starts with the text, 2 when it contains it, 1 when it holds its letters in order, else 0.</summary>
        internal static int Score(string name, string typed)
        {
            int index = name.IndexOf(typed, StringComparison.OrdinalIgnoreCase);
            if (index == 0) return 3;
            if (index > 0) return 2;
            int position = 0;
            foreach (char letter in typed)
            {
                position = name.IndexOf(letter.ToString(), position, StringComparison.OrdinalIgnoreCase);
                if (position < 0) return 0;
                position++;
            }
            return 1;
        }

        /// <summary>
        /// The items scoring at least minimum, best first, ties by name (case-insensitive), at most limit of them. The caller
        /// supplies the score, so its own filters and bonuses stay with it.
        /// </summary>
        internal static List<string> Ranked(IEnumerable<string> items, Func<string, int> score, int limit, int minimum = 1)
        {
            var scored = new List<KeyValuePair<int, string>>();
            foreach (string item in items)
            {
                int value = score(item);
                if (value >= minimum) scored.Add(new KeyValuePair<int, string>(value, item));
            }
            scored.Sort((left, right) => left.Key != right.Key
                ? right.Key.CompareTo(left.Key)
                : string.Compare(left.Value, right.Value, StringComparison.OrdinalIgnoreCase));
            var result = new List<string>();
            for (int i = 0; i < scored.Count && i < limit; i++) result.Add(scored[i].Value);
            return result;
        }
    }
}
