using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace Riry.RiryTools.Editor
{
    /// <summary>Which authoring system a menu entry or parameter comes from.</summary>
    internal enum MenuToolOrigin
    {
        Native,
        VRCFury,
#if RIRYTOOLS_MENUTOOL_MA
        ModularAvatar
#endif
    }

    /// <summary>
    /// One control of the assembled expression menu, or a submenu. The assembled menu is what the avatar would show once
    /// built: the descriptor's menu, plus what Modular Avatar and VRCFury add, after VRCFury's own move, reorder and icon
    /// rules. Built by MenuToolScanner; nothing in it is saved.
    /// </summary>
    /// <summary>Controls sharing a name in one submenu: a label ("path: \"name\" (count)") and the menu assets or prefab
    /// assets they come from, for selecting in the Project window.</summary>
    internal sealed class MenuToolDuplicate
    {
        internal string Label = "";
        internal readonly List<Object> Assets = new List<Object>();
    }

    internal sealed class MenuToolEntry
    {
        internal string Name = "";
        internal VRCExpressionsMenu.Control.ControlType Type = VRCExpressionsMenu.Control.ControlType.SubMenu;
        internal Texture2D Icon;
        internal string Parameter = "";
        internal float Value = 1f;
        internal string[] SubParameters = new string[0];
        internal VRCExpressionsMenu.Control.Label[] Labels = new VRCExpressionsMenu.Control.Label[0];
        internal List<MenuToolEntry> Children = new List<MenuToolEntry>();
        internal MenuToolEntry Parent;

        internal MenuToolOrigin Origin;
        // The component or asset that contributes it, for "select the source".
        internal Object Source;
        // The content block it belongs to: the base avatar, an installed prefab, or a feature's object.
        internal string Block = "";
        // VRCFury entries and their parameters are worked out from VRCFury's settings, not built: names may differ.
        internal bool Estimated;
        // Added by pagination (VRCFury's "Next" pages), not by any source.
        internal bool Generated;
        // A submenu the plan adds (Add menu), made on Apply by this edit (NewMenuAsset or NewMaItem, Ambiguous until
        // chosen); null for everything the sources already hold.
        internal MenuToolMoveEdit? Added;

        // Where it lives, for edits. Native: the menu asset holding the control and its index there.
        internal VRCExpressionsMenu OwnerMenu;
        internal int OwnerIndex = -1;
        // A native submenu's own menu asset (also for submenus whose items come from an asset through MA or VRCFury).
        internal VRCExpressionsMenu SubMenuAsset;
#if RIRYTOOLS_MENUTOOL_MA
        // Modular Avatar: the menu item component, and the installer that installs it (on it or an ancestor).
        internal Component MaItem;
        internal Component MaInstaller;
        // Modular Avatar: the object whose children are this submenu's items (MenuSource Children).
        internal GameObject MaChildrenSource;
#endif
        // VRCFury: the component, and the path the feature gives before any move rule.
        internal Component VrcfComponent;
        internal string VrcfPath;

        internal bool IsSubMenu
        {
            get { return Type == VRCExpressionsMenu.Control.ControlType.SubMenu; }
        }

        /// <summary>The path in the assembled menu, submenu names joined by "/" (the root is "").</summary>
        internal string Path
        {
            get
            {
                if (Parent == null) return "";
                string parent = Parent.Path;
                return parent.Length == 0 ? Part(Name, Occurrence) : parent + "/" + Part(Name, Occurrence);
            }
        }

        /// <summary>How many entries before it in its submenu have the same name.</summary>
        internal int Occurrence
        {
            get { return Parent == null ? 0 : Parent.Children.TakeWhile(child => child != this).Count(child => child.Name == Name); }
        }

        // The end of a path part for the second and later entries of one name, as VRCFury writes them for submenus.
        private const string Duplicate = ".dup.";

        /// <summary>A path part: the name, a slash inside it written "\/" as in VRCFury's paths, then ".dup.N" for the Nth
        /// further entry of that name.</summary>
        internal static string Part(string name, int occurrence)
        {
            return MenuToolVrcfuryMenu.Escape(name) + (occurrence > 0 ? Duplicate + occurrence : "");
        }

        /// <summary>The name and occurrence a path part (slashes as they are) stands for.</summary>
        internal static string NameOf(string part, out int occurrence)
        {
            occurrence = 0;
            int at = part.LastIndexOf(Duplicate, System.StringComparison.Ordinal);
            return at >= 0 && int.TryParse(part.Substring(at + Duplicate.Length), out occurrence) ? part.Substring(0, at) : part;
        }

        internal IEnumerable<MenuToolEntry> Descendants()
        {
            foreach (MenuToolEntry child in Children)
            {
                yield return child;
                foreach (MenuToolEntry below in child.Descendants()) yield return below;
            }
        }

        /// <summary>The parameters it writes: its own and its puppet's sub-parameters, without empty names.</summary>
        internal IEnumerable<string> Parameters()
        {
            if (!string.IsNullOrEmpty(Parameter)) yield return Parameter;
            foreach (string sub in SubParameters)
            {
                if (!string.IsNullOrEmpty(sub)) yield return sub;
            }
        }

        internal void Add(MenuToolEntry child, int index = -1)
        {
            if (child.Parent != null) child.Parent.Children.Remove(child);
            child.Parent = this;
            if (index < 0 || index > Children.Count) Children.Add(child);
            else Children.Insert(index, child);
        }

        /// <summary>A copy of this entry and everything under it, with no parent.</summary>
        internal MenuToolEntry Clone()
        {
            var copy = (MenuToolEntry)MemberwiseClone();
            // MemberwiseClone shares the list: give the copy its own.
            copy.Children = new List<MenuToolEntry>();
            copy.Parent = null;
            foreach (MenuToolEntry child in Children) copy.Add(child.Clone());
            return copy;
        }

        /// <summary>The direct child submenu or control with this name, or null.</summary>
        internal MenuToolEntry Child(string name)
        {
            return Children.FirstOrDefault(child => child.Name == name);
        }

        /// <summary>The entry at a path under this one ("" is this one), or null.</summary>
        internal MenuToolEntry Find(string path)
        {
            if (string.IsNullOrEmpty(path)) return this;
            MenuToolEntry at = this;
            foreach (string part in MenuToolVrcfuryMenu.Split(path))
            {
                MenuToolEntry exact = at.Child(part);
                if (exact == null)
                {
                    string name = NameOf(part, out int occurrence);
                    exact = at.Children.Where(child => child.Name == name).ElementAtOrDefault(occurrence);
                }
                at = exact;
                if (at == null) return null;
            }
            return at;
        }
    }

    /// <summary>One expression parameter of the assembled avatar, counted once however many blocks declare it.</summary>
    internal sealed class MenuToolParamEntry
    {
        internal string Name = "";
        internal VRCExpressionParameters.ValueType Type;
        internal bool Synced = true;
        internal bool Saved;
        internal float Default;
        internal bool Estimated;
        // Declared in the expression parameters (or by MA / VRCFury as such); false for names only menus or animators use.
        internal bool Declared;
        // An Int's or Float's synced width in bits (the VRChat SDK's GetBitWidthByType: 2 to 8; 8 unless set), and whether
        // its network representation is flipped (SDK 3.10.6 and later).
        internal int Width = 8;
        internal bool Flipped;
        internal readonly List<string> Blocks = new List<string>();
        internal readonly HashSet<VRCExpressionParameters.ValueType> DeclaredTypes = new HashSet<VRCExpressionParameters.ValueType>();
        internal readonly List<MenuToolEntry> UsedBy = new List<MenuToolEntry>();
        internal readonly List<Object> Sources = new List<Object>();

        internal bool TypeConflict
        {
            get { return DeclaredTypes.Count > 1; }
        }

        /// <summary>Synced bits: one for a Bool, Width (8 unless set narrower) for an Int or Float, none when not synced.</summary>
        internal int Bits
        {
            get { return !Synced ? 0 : Cost; }
        }

        /// <summary>Its bits when synced (VRCFury's TypeCost).</summary>
        internal int Cost
        {
            get { return Type == VRCExpressionParameters.ValueType.Bool ? 1 : Width; }
        }

        /// <summary>A Bool, or an 8-bit, unflipped Int or Float: what VRCFury's compressor can carry (HasStandardNetworkEncoding).</summary>
        internal bool StandardEncoding
        {
            get { return Type == VRCExpressionParameters.ValueType.Bool || (Width == 8 && !Flipped); }
        }
    }

    /// <summary>The parameters one animator layer reads or drives.</summary>
    internal sealed class MenuToolLayerUsage
    {
        internal string Name = "";
        internal readonly List<string> Parameters = new List<string>();
    }

    /// <summary>An animator controller the avatar uses (descriptor layer, VRCFury Full Controller, MA Merge Animator).</summary>
    internal sealed class MenuToolControllerUsage
    {
        internal string Name = "";
        internal Object Controller;
        internal Object Source;
        internal readonly List<MenuToolLayerUsage> Layers = new List<MenuToolLayerUsage>();
        // Parameters a VRChat Parameter Driver in it changes with Add: VRCFury's compressor leaves them out unless it is
        // also compressing two- and four-axis puppets.
        internal readonly HashSet<string> AddDriven = new HashSet<string>();
        // The controller's own parameter name to the name it has on the avatar (VRCFury's Full Controller renames); null
        // when the names stay.
        internal System.Func<string, string> Rename;
    }

    /// <summary>One VRCFury Set Icon, Move Menu Item or Reorder Menu Item rule, applied in VRCFury's order after the features.</summary>
    internal sealed class MenuToolVrcfuryMenuRule
    {
        internal string Kind = "";
        internal Component Component;
        internal string Path = "";
        internal string To = "";
        internal int Position;
        internal Texture2D Icon;
    }

    /// <summary>Everything one scan found: the assembled menu, its parameters, controllers and notes.</summary>
    internal sealed class MenuToolScan
    {
        internal GameObject Target;
        internal VRCAvatarDescriptor Avatar;
        // No avatar descriptor above the target: its contributions only, and placement and cost depend on the host.
        internal bool Standalone;
        internal MenuToolEntry Root = new MenuToolEntry { Name = "" };
        internal readonly Dictionary<string, MenuToolParamEntry> Params = new Dictionary<string, MenuToolParamEntry>();
        internal readonly List<string> Blocks = new List<string>();
        internal readonly List<MenuToolControllerUsage> Controllers = new List<MenuToolControllerUsage>();
        // Global parameters VRCFury Toggles drive, also those without a menu item.
        internal readonly HashSet<string> ToggleGlobals = new HashSet<string>();
        // Unsupported generators, missing references and other things worth knowing, each once.
        internal readonly List<string> Notes = new List<string>();
        // Submenus holding more than one control of the same name, with the assets the controls come from.
        internal readonly List<MenuToolDuplicate> Duplicates = new List<MenuToolDuplicate>();
        // Icons bigger than the 256 px the SDK allows (MenuToolIconPreset.MaxSize), each once.
        internal readonly List<Texture2D> LargeIcons = new List<Texture2D>();
        internal bool VrcfuryInstalled;
        // The avatar has a VRCFury component, so VRCFury runs on it and pages menus over 8 controls.
        internal bool VrcfuryPages;
#if RIRYTOOLS_MENUTOOL_MA
        internal bool ModularAvatarInstalled;
#endif
        // VRCFury's Override Menu Settings: the name and icon of its "Next" pages.
        internal string NextText = "Next";
        internal Texture2D NextIcon;

        internal void Note(string text)
        {
            if (!Notes.Contains(text)) Notes.Add(text);
        }

        internal MenuToolParamEntry Param(string name)
        {
            MenuToolParamEntry entry;
            return name != null && Params.TryGetValue(name, out entry) ? entry : null;
        }

        /// <summary>Whether an object is inside the target (the scan's filter); everything is, for an avatar root target.</summary>
        internal bool InFilter(Object source)
        {
            if (Target == null) return true;
            if (Avatar != null && Target == Avatar.gameObject) return true;
            var component = source as Component;
            var gameObject = component != null ? component.gameObject : source as GameObject;
            return gameObject != null && (gameObject.transform == Target.transform || gameObject.transform.IsChildOf(Target.transform));
        }
    }
}

// ============================================================================
// GLOSSARY: Menu Tools model
// ============================================================================
//
// MenuToolOrigin                 Native (the descriptor's menu and parameter assets), VRCFury or ModularAvatar.
// MenuToolEntry                  A control or submenu of the assembled menu: Name, Type, Icon, Parameter, Value, SubParameters,
//                            Labels, Children/Parent; Origin, Source (to select), Block (content block), Estimated (worked out
//                            from VRCFury settings), Generated (a VRCFury "Next" page), Added (a submenu the plan adds, with
//                            the edit that makes it on Apply; planned layout only). Ownership for edits: OwnerMenu/OwnerIndex
//                            (native control), SubMenuAsset, MaItem/MaInstaller/MaChildrenSource, VrcfComponent/VrcfPath.
//   Path / Find / Child      "A/B/C" path in the assembled menu; lookups by path or name. The second entry of one name in a
//                            submenu is "B.dup.1" (Occurrence, Part, NameOf).
//   Parameters()             Parameter and sub-parameters, non-empty.
//   Clone()                  Deep copy for the planned layout.
// MenuToolParamEntry                 One parameter, counted once: Type, Synced, Saved, Default, Estimated, Declared, Width and Flipped
//                            (SDK 3.10.6 bit widths), Blocks, DeclaredTypes (TypeConflict when more than one), UsedBy (menu
//                            entries), Sources, Cost (1 Bool, Width Int/Float), Bits (Cost when synced, else 0),
//                            StandardEncoding (what VRCFury's compressor can carry).
// MenuToolControllerUsage / MenuToolLayerUsage  An animator controller and, per layer, the parameters it reads or drives; AddDriven, the
//                            parameters its Parameter Drivers change with Add; Rename, its names to the avatar's (null: kept).
// MenuToolVrcfuryMenuRule            A VRCFury SetIcon / MoveMenuItem / ReorderMenuItem rule (Kind, Component, Path, To, Position,
//                            Icon), applied by MenuToolVrcfuryMenu in VRCFury's order.
// MenuToolScan                   The scan: Target, Avatar, Standalone, Root, Params, Blocks, Controllers, ToggleGlobals, Notes, VrcfuryInstalled, VrcfuryPages,
//                            ModularAvatarInstalled; InFilter(source).
