using System;
using System.Collections.Generic;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Matches blendshape names between two meshes: manual links first, then whole names (case-insensitive unless exact).
    /// Shared by Blendshape Sync and Avatar Migration's blendshape copy.
    /// </summary>
    internal static class BlendshapeNameMatch
    {
        /// <summary>A manual link: the name on the source (master) and the name on the destination (child).</summary>
        [Serializable]
        internal sealed class ManualLink
        {
            public string Source = "";
            public string Destination = "";
        }

        /// <summary>A source blendshape index and the destination index it writes.</summary>
        internal struct IndexLink
        {
            public int Source;
            public int Destination;
            public IndexLink(int source, int destination)
            {
                Source = source;
                Destination = destination;
            }
        }

        internal static bool TryBuildLinks(string[] sources, string[] destinations,
            List<ManualLink> manual, bool exact, List<IndexLink> links,
            out string error, out bool collision)
        {
            links.Clear();
            error = null;
            collision = false;
            HashSet<int> overriddenSources = new HashSet<int>();
            HashSet<int> claimedDestinations = new HashSet<int>();
            if (manual != null)
            {
                foreach (ManualLink link in manual)
                {
                    if (link == null || IsBlank(link)) continue;
                    if (string.IsNullOrEmpty(link.Source) || string.IsNullOrEmpty(link.Destination))
                    {
                        error = "Complete both Source and Destination for each manual link.";
                        return false;
                    }
                    int source = FindUnique(sources, link.Source, exact);
                    int destination = FindUnique(destinations, link.Destination, exact);
                    if (source == -2 || destination == -2)
                    {
                        collision = !exact;
                        error = "Multiple names match manual link '" + link.Source + "' -> '" +
                            link.Destination + "'. Turn on Case-sensitive and use exact names.";
                        return false;
                    }
                    if (source < 0 || destination < 0)
                    {
                        error = "Manual link not found: '" + link.Source + "' -> '" +
                            link.Destination + "'. Check the names on both meshes.";
                        return false;
                    }
                    if (!claimedDestinations.Add(destination))
                    {
                        error = "More than one manual link writes destination '" +
                            destinations[destination] + "'. Remove the conflicting link.";
                        return false;
                    }
                    overriddenSources.Add(source);
                    links.Add(new IndexLink(source, destination));
                }
            }
            for (int i = 0; i < sources.Length; i++)
            {
                if (overriddenSources.Contains(i)) continue;
                int destination = FindUnique(destinations, sources[i], exact);
                if (destination == -1) continue;
                if (destination >= 0 && claimedDestinations.Contains(destination)) continue;
                if (destination == -2 || FindUnique(sources, sources[i], exact) == -2)
                {
                    collision = !exact;
                    error = "Multiple names match source '" + sources[i] +
                        "'. Turn on Case-sensitive and use exact names.";
                    return false;
                }
                claimedDestinations.Add(destination);
                links.Add(new IndexLink(i, destination));
            }
            return true;
        }

        private static int FindUnique(string[] names, string name, bool exact)
        {
            // Whole-name literal comparison: never a pattern, substring or prefix search.
            StringComparison comparison = exact
                ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            int match = -1;
            for (int i = 0; i < names.Length; i++)
            {
                if (!string.Equals(names[i], name, comparison)) continue;
                if (match >= 0) return -2;
                match = i;
            }
            return match;
        }

        internal static bool IsBlank(ManualLink link)
        {
            return string.IsNullOrEmpty(link.Source) && string.IsNullOrEmpty(link.Destination);
        }
    }
}

// ============================================================================
// GLOSSARY: BlendshapeNameMatch
//   ManualLink / IndexLink   A by-name link (Source, Destination) / the matched indices.
//   TryBuildLinks(sources, destinations, manual, exact, links, out error, out collision)  Manual links first, then every
//                            source name found once on the destination; collision when names clash ignoring case.
//   FindUnique(names, name, exact)  The one index with that whole name, -1 for none, -2 for several.
//   IsBlank(link)            A manual link row with neither name set.
// ============================================================================
