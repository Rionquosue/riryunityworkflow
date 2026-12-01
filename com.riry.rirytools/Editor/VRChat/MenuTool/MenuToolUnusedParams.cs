using System.Collections.Generic;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Menu Tools > Find Unused Params: Expression Parameters no menu control or animator uses, animator parameters nothing
    /// reads, drives or declares (MenuToolUnusedParamsScan), removed on request as one Undo step (MenuToolUnusedParamsApply);
    /// and parameters whose animator type differs from their Expression Parameter type, listed only. Drawn in Menu Tools'
    /// Find Unused Params tab (Editor/VRChat/UI/MenuTool/MenuToolWindow.cs).
    /// </summary>
    internal static class MenuToolUnusedParams
    {
        internal const string Title = "Find Unused Params";
        internal const string UndoName = "Remove unused parameters";

        /// <summary>An entry of the avatar's Expression Parameters asset.</summary>
        internal sealed class Expression
        {
            internal VRCExpressionParameters Asset;
            internal VRCExpressionParameters.Parameter Parameter;
        }

        /// <summary>A parameter of an animator controller the avatar uses.</summary>
        internal sealed class AnimatorParameter
        {
            internal AnimatorController Controller;
            // The controller's own name, and the name it has on the avatar (VRCFury renames).
            internal string Name = "";
            internal string Final = "";
            internal AnimatorControllerParameterType Type;
            internal string Label = "";
        }

        /// <summary>A controller parameter whose type is not its Expression Parameter's (VRChat converts the value).</summary>
        internal sealed class Mismatch
        {
            internal string Name = "";
            internal string Declared = "";
            internal AnimatorControllerParameterType Animator;
            internal string Label = "";
            internal Object Controller;
        }

        internal sealed class Result
        {
            internal readonly List<Expression> Expressions = new List<Expression>();
            internal readonly List<AnimatorParameter> Animator = new List<AnimatorParameter>();
            internal readonly List<Mismatch> Mismatches = new List<Mismatch>();
            // What the scan could not read, so a parameter listed may still be used.
            internal readonly List<string> Notes = new List<string>();
        }
    }
}

// ============================================================================
// GLOSSARY: Find Unused Params
// Scan in MenuToolUnusedParamsScan.cs, removal in MenuToolUnusedParamsApply.cs, drawn by MenuToolWindow (its Find Unused Params tab).
// ============================================================================
//
// MenuToolUnusedParams (this file)
//   Title / UndoName         "Find Unused Params" (the tab) / "Remove unused parameters" (the Undo entry).
//   Expression               Asset and Parameter: an entry of the descriptor's Expression Parameters.
//   AnimatorParameter        Controller, Name (the controller's), Final (the avatar's), Type, Label (where it is used).
//   Mismatch                 Name, Declared (the Expression Parameter's types), Animator (the controller's type), Label, Controller.
//   Result                   Expressions, Animator, Mismatches, Notes.
// ============================================================================
