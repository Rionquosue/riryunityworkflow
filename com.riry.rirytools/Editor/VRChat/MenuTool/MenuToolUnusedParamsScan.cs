using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using Object = UnityEngine.Object;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Find Unused Params' scan, on a Menu Tools scan (MenuToolScan): a name is used when a menu control uses it or a layer of
    /// any controller the avatar uses reads or drives it (conditions, blend trees, state parameters, Parameter Drivers,
    /// Animator Play Audio), or a VRCFury Toggle has it as its global parameter.
    /// Read-only.
    /// </summary>
    internal static class MenuToolUnusedParamsScan
    {
        private const string MaMergeAnimatorType = "nadena.dev.modular_avatar.core.ModularAvatarMergeAnimator";
        private const string MaParametersType = "nadena.dev.modular_avatar.core.ModularAvatarParameters";

        internal static MenuToolUnusedParams.Result Find(MenuToolScan scan)
        {
            var result = new MenuToolUnusedParams.Result();
            if (scan.Avatar == null) return result;
            var used = new HashSet<string>(scan.Params.Values.Where(p => p.UsedBy.Count > 0).Select(p => p.Name), StringComparer.Ordinal);
            used.UnionWith(scan.ToggleGlobals);
            foreach (MenuToolControllerUsage usage in scan.Controllers)
            {
                foreach (MenuToolLayerUsage layer in usage.Layers) used.UnionWith(layer.Parameters);
            }
#if !RIRYTOOLS_MENUTOOL_MA
            // Menu Tools does not read Modular Avatar yet: its Merge Animators' parameters count as used under their own names,
            // and its renames are not followed.
            foreach (Component component in scan.Avatar.GetComponentsInChildren<Component>(true).Where(c => c != null))
            {
                string type = component.GetType().FullName;
                if (type == MaMergeAnimatorType && MenuToolScanner.Field(component, "animator") is AnimatorController merged)
                    used.UnionWith(merged.parameters.Select(p => p.name));
                if (type == MaMergeAnimatorType || type == MaParametersType)
                {
                    const string note = "Modular Avatar is on this avatar: its renamed parameters are not followed, so check a listed parameter before removing it.";
                    if (!result.Notes.Contains(note)) result.Notes.Add(note);
                }
            }
#endif
            VRCExpressionParameters asset = scan.Avatar.customExpressions ? scan.Avatar.expressionParameters : null;
            if (asset != null)
            {
                List<string> sharing = Object.FindObjectsOfType<VRCAvatarDescriptor>(true)
                    .Where(other => other != scan.Avatar && other.customExpressions && other.expressionParameters == asset).Select(other => other.name).ToList();
                if (sharing.Count > 0)
                    result.Notes.Add(asset.name + " is also used by " + string.Join(", ", sharing) + ": a parameter listed here may be used there.");
                foreach (VRCExpressionParameters.Parameter parameter in asset.parameters ?? new VRCExpressionParameters.Parameter[0])
                {
                    if (parameter == null || string.IsNullOrEmpty(parameter.name) || used.Contains(parameter.name)) continue;
                    result.Expressions.Add(new MenuToolUnusedParams.Expression { Asset = asset, Parameter = parameter });
                }
            }
            // Only declared by entries listed above: unused with them, so one Remove all takes both.
            var dropped = new HashSet<string>(result.Expressions.Select(e => e.Parameter.name)
                .Where(name => scan.Param(name) != null && scan.Param(name).Sources.All(source => source == asset)), StringComparer.Ordinal);
            AnimatorParameters(scan, used, dropped, result);
            return result;
        }

        // Per controller (once, however many times the avatar uses it): parameters no use of it needs, and type mismatches.
        private static void AnimatorParameters(MenuToolScan scan, HashSet<string> used, HashSet<string> dropped, MenuToolUnusedParams.Result result)
        {
            foreach (IGrouping<AnimatorController, MenuToolControllerUsage> group in scan.Controllers.Where(u => u.Controller is AnimatorController)
                         .GroupBy(u => (AnimatorController)u.Controller))
            {
                AnimatorController controller = group.Key;
                string label = string.Join(", ", group.Select(u => u.Name).Distinct());
                foreach (AnimatorControllerParameter parameter in controller.parameters)
                {
                    if (MenuToolScanner.BuiltIn.Contains(parameter.name)) continue;
                    bool needed = false;
                    foreach (MenuToolControllerUsage usage in group)
                    {
                        string final = usage.Rename != null ? usage.Rename(parameter.name) : parameter.name;
                        MenuToolParamEntry declared = scan.Param(final);
                        if (used.Contains(final) || (declared != null && declared.Declared && !dropped.Contains(final))) needed = true;
                        VRCExpressionParameters.ValueType? type = ExpressionType(parameter.type);
                        if (declared != null && declared.Declared && (type == null || !declared.DeclaredTypes.Contains(type.Value)) &&
                            !result.Mismatches.Any(m => m.Controller == controller && m.Name == final))
                        {
                            result.Mismatches.Add(new MenuToolUnusedParams.Mismatch
                            {
                                Name = final, Declared = string.Join(" / ", declared.DeclaredTypes), Animator = parameter.type, Label = usage.Name, Controller = controller
                            });
                        }
                    }
                    if (needed) continue;
                    MenuToolControllerUsage first = group.First();
                    result.Animator.Add(new MenuToolUnusedParams.AnimatorParameter
                    {
                        Controller = controller, Name = parameter.name, Final = first.Rename != null ? first.Rename(parameter.name) : parameter.name,
                        Type = parameter.type, Label = label
                    });
                }
            }
        }

        // The Expression Parameter type an animator type matches; a Trigger matches none.
        private static VRCExpressionParameters.ValueType? ExpressionType(AnimatorControllerParameterType type)
        {
            switch (type)
            {
                case AnimatorControllerParameterType.Bool: return VRCExpressionParameters.ValueType.Bool;
                case AnimatorControllerParameterType.Int: return VRCExpressionParameters.ValueType.Int;
                case AnimatorControllerParameterType.Float: return VRCExpressionParameters.ValueType.Float;
                default: return null;
            }
        }
    }
}

// ============================================================================
// GLOSSARY: Find Unused Params scan
// ============================================================================
//
// MenuToolUnusedParamsScan (this file)
//   Find(scan)               Used: parameters a menu control uses, and every layer parameter of scan.Controllers, VRCFury Toggles' global parameters (names on the
//                            avatar). Without RIRYTOOLS_MENUTOOL_MA, Modular Avatar Merge Animators' parameters also count as
//                            used, with a note that its renames are not followed. Expressions: entries of the descriptor's
//                            Expression Parameters (Customize Expressions on) whose name is not used; a note names the other
//                            avatars in the open scenes that use the same asset.
//   AnimatorParameters       Per controller: a parameter (VRChat's own skipped) is unused when, for every use of the controller,
//                            its name on the avatar is neither used nor declared (an Expression Parameter listed as unused itself
//                            doesn't count: dropped); Mismatches: declared with no matching type.
//   ExpressionType           Bool, Int, Float to their Expression Parameter type; Trigger to none.
// ============================================================================
