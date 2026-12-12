using System;
using System.Collections.Generic;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;
using Object = UnityEngine.Object;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// The avatar parameters Remap target can play into, found the way Menu Tools finds them (MenuToolScanner): the
    /// Expression Parameters, the parameters VRCFury and Modular Avatar declare, every controller's parameters under the
    /// names they have on the avatar (VRCFury Full Controller renames), and in Play Mode the parameters Gesture Manager has.
    /// </summary>
    internal static class FTEmulatorRemapTargets
    {
        internal sealed class Target
        {
            internal string Name;
            /// <summary>Where it comes from: Expression Parameters, VRCFury, Modular Avatar, the controller's name, Gesture Manager.</summary>
            internal string Origin;
        }

        internal static List<Target> Collect(GameObject avatar)
        {
            var found = new Dictionary<string, Target>(StringComparer.Ordinal);
            if (avatar == null) return new List<Target>();
            MenuToolScan scan = MenuToolScanner.Scan(avatar);
            foreach (MenuToolParamEntry entry in scan.Params.Values)
                Add(found, entry.Name, OriginOf(entry.Sources));
            foreach (MenuToolControllerUsage usage in scan.Controllers)
            {
                if (!(usage.Controller is AnimatorController controller)) continue;
                foreach (AnimatorControllerParameter parameter in controller.parameters)
                    Add(found, usage.Rename != null ? usage.Rename(parameter.name) : parameter.name, controller.name);
            }
            IReadOnlyList<FTEmulatorAvatarParameter> running = FTEmulator.OutputParameters;
            if (running != null)
                foreach (FTEmulatorAvatarParameter parameter in running) Add(found, parameter.Name, "Gesture Manager");
            var result = new List<Target>(found.Values);
            result.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            return result;
        }

        private static void Add(Dictionary<string, Target> found, string name, string origin)
        {
            if (string.IsNullOrEmpty(name) || found.ContainsKey(name)) return;
            found.Add(name, new Target { Name = name, Origin = origin });
        }

        private static string OriginOf(List<Object> sources)
        {
            foreach (Object source in sources)
            {
                if (source == null) continue;
                if (source is VRCExpressionParameters) return "Expression Parameters";
                string type = source.GetType().FullName ?? "";
                if (type.IndexOf("VRCFury", StringComparison.OrdinalIgnoreCase) >= 0) return "VRCFury";
                if (type.IndexOf("ModularAvatar", StringComparison.OrdinalIgnoreCase) >= 0) return "Modular Avatar";
                return source.GetType().Name;
            }
            return "Menu";
        }
    }
}

// ============================================================================
// GLOSSARY: FTEmulator remap targets
// ============================================================================
//
// FTEmulatorRemapTargets (this file)  What Remap target offers on the avatar side.
//   Target                   Name and Origin.
//   Collect(avatar)          MenuToolScanner.Scan: every Params entry (origin from its Sources: Expression Parameters,
//                            VRCFury, Modular Avatar, else the source's type), every used controller's parameters renamed
//                            as on the avatar (origin the controller's name); then FTEmulator.OutputParameters (Gesture
//                            Manager, Play Mode). First origin wins; sorted by name.
