using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace Riry.RiryTools.Editor
{
    /// <summary>Find Unused Params' removal: Expression Parameters entries and controller parameters, as one Undo step.</summary>
    internal static class MenuToolUnusedParamsApply
    {
        /// <summary>Removes the given entries; one Undo group. Returns each removal as "where: name" for the log.</summary>
        internal static List<string> Remove(IEnumerable<MenuToolUnusedParams.Expression> expressions, IEnumerable<MenuToolUnusedParams.AnimatorParameter> parameters)
        {
            var removed = new List<string>();
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(MenuToolUnusedParams.UndoName);
            foreach (IGrouping<VRCExpressionParameters, MenuToolUnusedParams.Expression> asset in expressions.Where(e => e.Asset != null).GroupBy(e => e.Asset))
            {
                var drop = new HashSet<VRCExpressionParameters.Parameter>(asset.Select(e => e.Parameter));
                Undo.RecordObject(asset.Key, MenuToolUnusedParams.UndoName);
                asset.Key.parameters = (asset.Key.parameters ?? new VRCExpressionParameters.Parameter[0]).Where(p => !drop.Contains(p)).ToArray();
                EditorUtility.SetDirty(asset.Key);
                removed.AddRange(drop.Select(p => asset.Key.name + ": " + p.name));
            }
            foreach (IGrouping<AnimatorController, MenuToolUnusedParams.AnimatorParameter> controller in parameters.Where(p => p.Controller != null).GroupBy(p => p.Controller))
            {
                var drop = new HashSet<string>(controller.Select(p => p.Name));
                Undo.RecordObject(controller.Key, MenuToolUnusedParams.UndoName);
                controller.Key.parameters = controller.Key.parameters.Where(p => !drop.Contains(p.name)).ToArray();
                EditorUtility.SetDirty(controller.Key);
                removed.AddRange(drop.Select(name => controller.Key.name + ": " + name));
            }
            Undo.CollapseUndoOperations(group);
            return removed;
        }
    }
}

// ============================================================================
// GLOSSARY: Find Unused Params removal
// ============================================================================
//
// MenuToolUnusedParamsApply (this file)
//   Remove(expressions, parameters)  One Undo group: each Expression Parameters asset's parameters without the given entries,
//                            each controller's parameters without the given names (Undo.RecordObject, SetDirty). Returns
//                            "asset or controller: name" per removal for the log.
// ============================================================================
