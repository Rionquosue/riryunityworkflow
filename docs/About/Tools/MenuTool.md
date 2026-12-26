# Menu Tools

## 1. Where to find it

| Access | Location | Item |
| --- | --- | --- |
| Menu bar | RiryTools > Menu Tools | |
| Right Click (hierarchy) | RiryTools > Menu Tools | the selected avatar as target |
| Main Menu | Menu Tools | Parameter budget, Menu manager, Find Unused Params |

## 2. Brief description

Shows an avatar's assembled expression menu and parameters, traced to their sources, and plans changes to the menu.

## 3. What the tool can be used for

- Seeing the menu the avatar will have once VRCFury has built it, and where each control comes from.
- Checking the synced parameter budget, with and without VRCFury's compression.
- Moving, renaming, deleting and adding menu items, and assigning icons, from one place.

## 4. How the tool behaves

- Traces expression menu controls and parameters to their sources: the avatar descriptor and VRCFury (Modular Avatar is not read for now). VRCFury's menu rules (Move, Reorder, Set Icon, SPS, Security Lock, Override Menu Settings) are applied, except for these differences: an item placed by a Move rule is shown last in its menu (VRCFury sorts native controls first), the SPS menu's entries have their older names, and a Security Lock no Toggle uses is shown although VRCFury builds no menu for it.
- **Parameter budget** compares synced parameter cost with and without VRCFury's Parameter Compressor, estimated; for exact numbers, build a VRCFury test copy.
- **Menu manager** previews the assembled radial menu in Edit Mode with Gesture Manager's radial, and a list of every entry.
- Planned changes: moves (drag, or **Move to…**), Destructive Move, new menus and controls, **Assign Menu Icon**, **Rename Menu Entry** (radial right-click or triple-click in the list), **Delete Menu Entry** (radial right-click or Delete key) and **Move to… > <NULL>** (a VRCFury Move Menu Item to a blank path). Nothing changes until Apply; the plan is saved per avatar.
- **Change order…** (radial right-click) opens the submenu the control is in, or the page shown, as numbered slots. When VRCFury pages it (over 8 controls), each page shows slots 1-7 and a greyed slot 8 for VRCFury's Next; controls can be dragged across pages. **Plan order** plans the moves: a VRCFury Reorder Menu Item for VRCFury controls, the control moved within its menu asset for native ones. Dragging rows in the menu list still plans single moves as before.
- **Destructive Change order…** reorders the menu assets themselves: native menus and the menu a VRCFury Full Controller adds. Controls with no menu asset (VRCFury Toggles) are greyed and keep their place among the others; Modular Avatar items are left out for now.
- **Apply** makes each change through the system owning the control, as one undo step: menu assets are edited in place, VRCFury items get VRCFury rules, and VRCFury paths inside a moved or renamed submenu follow it.
- The radial's parameter writes and submenu can be replayed when Gesture Manager starts Play Mode.
- Rich text tags in control names (such as `<b>` or `<color=#DDDDDD>`) are left out where Menu Tools shows a name (the menu list, Move to…, the path bar, the plan, Last clicked, the same-name box and the Parameter budget); renaming (triple-click, or Rename Menu Entry) shows and edits the name with its tags.
- **Menu manager** warns, under the radial, in boxes collapsed until opened: controls sharing a name in one submenu, each linking to the menu asset or prefab it comes from (click to select it in the Project window), and icons over 256 px, which the VRChat SDK won't upload. **Apply menu_icon** sets those icons' max size to 256 with the `menu_icon` import preset (made in the Import Presets folder the first time). It changes import settings, so it asks first; Ctrl+Z can't undo it. Assign Menu Icon also warns when the picked icon is over 256 px.
- **Rescan** rebuilds the scan, preview and radial.
- **Find Unused Params** (needs an avatar descriptor) lists the Expression Parameters no menu control uses and no layer of a controller the avatar uses reads or drives (conditions, blend trees, state parameters, Parameter Drivers). It doesn't see parameters used only by a synced layer's own motions and behaviours, an Animator Override Controller's layers, Animator Play Audio, or a VRCFury Toggle's global parameters without a menu path, so check those before Remove all. It also lists animator parameters nothing reads, drives or declares (VRChat's own parameters are skipped). Each has Select and Remove; **Remove all unused** removes every one; each click is one Ctrl+Z and is logged under "Menu Tools". A warning names other avatars in the open scenes that use the same Expression Parameters. Parameters whose animator type differs from the Expression Parameter's are listed only (VRChat converts the value). Parameters VRCFury and Modular Avatar declare on components are not listed; with Modular Avatar on the avatar, a warning says its renames are not followed. In the Main Menu it is drawn in place, like the Parameter budget.

## 5. Flow chart

```mermaid
flowchart TD
    A[Pick avatar] --> B[Scan: descriptor menu and parameters, VRCFury features and rules]
    B --> C[Assembled menu and parameter budget]
    C --> D[Plan changes: move, change order, rename, delete, NULL, icon, add]
    D --> E[Preview planned layout in the radial]
    E --> F{Apply}
    F --> G[Per change: menu asset edit or VRCFury rule]
    G --> H[Repath VRCFury paths in moved or renamed submenus]
    H --> I[Rescan and verify, one undo step]
```

## 6. References

- The owner's Menu Tools specification (`Menu-Tool.md`).
- VRCFury (reference only): the Parameter Compressor (`Editor-Avatars/Service/Compressor/ParameterCompressorService.cs`), followed for the compressed budget; its menu path and Full Controller rewrite rules; Move / Reorder Menu Item and Set Icon behaviour.
- Gesture Manager 3.9.9: its radial menu, called by reflection, for the preview.
- Modular Avatar: menu installers and items, read by type name (currently off).
