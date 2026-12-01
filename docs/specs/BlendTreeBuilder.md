# Blend Tree Builder: spec

Status: draft for the owner's review. Nothing here is built yet. The open questions at the end need answers before work starts.

## 1. Purpose

Builds blend trees in an animator controller without the Animator window's manual setup. It has two modes:

1. **1D blend tree**: a float parameter and a list of clips become a 1D blend tree, with thresholds set for the user.
2. **Merge toggles**: toggle layers (one bool or float parameter switching an "off" and an "on" state) are merged into one layer with a Direct blend tree. Each toggle becomes a child of that tree, driven by its own parameter. This cuts the layer count, and with it the per-layer cost VRChat pays in the FX controller.

## 2. Overlap with VRCFury (confirm before building mode 2)

VRCFury's **Direct Tree Optimizer** component already does mode 2 for the FX controller at build time (`Editor-Avatars/Service/LayerToTreeService.cs`): it "will automatically convert all non-conflicting toggle layers into a single direct blend tree layer". VRCFury's own Toggles are built as direct blend tree children too.

The difference:

- VRCFury does the merge on its build copy.
- This tool would change the controller asset itself, so it also helps avatars that don't use VRCFury, and the result can be read and edited in the Animator window.

Ideas for the owner (see question 1):

1. Build both modes.
2. Build mode 1 only. Point VRCFury users to the Direct Tree Optimizer.
3. Build both, and have mode 2 say that the avatar has VRCFury (found by type name, as Menu Tools does) and that the Direct Tree Optimizer does this at build time.

## 3. Where

- Feature code: `Editor/AnimatorTools/BlendTreeBuilder.cs` holds `Title`, `UndoName` and the result types.
    - `BlendTreeBuilderScan.cs`: eligibility and reasons. Read-only.
    - `BlendTreeBuilderApply.cs`: builds the trees.
- Window: `Editor/UI/AnimatorTools/BlendTreeBuilderWindow.cs`.
- No VRChat SDK is needed: everything is `UnityEditor.Animations`. VRChat parameter names (the built-in list) are read the way Menu Tools reads them, by name.
- Menus:
    - Tools > RiryTools > Animator Tools > Blend Tree Builder (2075).
    - The Main Menu's Animator Tools sub-tab "Blend Tree Builder".
    - Project right-click on an Animator Controller: Animator Tools > Blend Tree Builder (2014), with that controller filled in.
- Shared code reused, not copied:
    - `Components/AnimatorGraph`: the state machine walks.
    - `Components/AnimationBindingPaths`: clip bindings.
    - `Components/FuzzyMatch`: parameter picker search.

## 4. Mode 1: 1D blend tree

### Inputs

| Field | Notes |
| :--- | :--- |
| Controller | Animator Controller asset (Project right-click fills it). |
| Target | "New layer" (name field, added at the bottom with weight 1), or an existing layer and state whose motion is replaced. |
| Parameter | Popup of the controller's Float parameters, plus "New float parameter" with a name field. Int and Bool are not offered: a 1D tree blends on a float. |
| Clips | Reorderable list of clips (drag clips or a folder in). Each row has a threshold field. |
| Thresholds | "Even 0 to 1" (default), "Even 0 to n-1" (one step per clip, for an int-like float), or "Manual" (the row fields). |
| Write Defaults | For a new state: On / Off, defaulting to what most states in the controller use. |

### Behaviour

- Builds a `BlendTree` (`BlendTreeType.Simple1D`, `blendParameter` = the parameter, `useAutomaticThresholds` false) as a sub-asset of the controller, with one child per clip at its threshold.
- Clips stay where they are. Nothing is copied.
- When the target state already has a blend tree, the user is asked: replace it (the old tree stays in the controller until Controller Cleaner removes it), or Cancel.
- Thresholds must rise down the list. Build stays disabled, with a message under the list, until they do.

## 5. Mode 2: Merge toggles

### Eligible layers

These rules follow VRCFury's `LayerToTreeService`, so the tool merges what VRCFury would and refuses what it would. A layer is eligible only when all of these hold:

1. Weight 1, no Sync (not synced to or from another layer), and no IK pass needed.
2. Two states (an optional empty entry-only state is allowed): "off" and "on". Every transition between them, from Any State or from Entry, has one condition on the same parameter, and those conditions are opposite (If / IfNot, Greater / Less against the same threshold).
3. No State Machine Behaviours (Parameter Drivers would stop running), and no sub-state machines.
4. Transition duration 0 and no exit time. A direct tree switches at once; fades would be lost. Smoothing is question 4.
5. Motions are clips (or empty), and each clip is static: every curve holds one value. A clip that moves over time would play differently as a tree child, so it is refused. VRCFury refuses the same unless motion time is used.
6. No property is animated by another layer in the same controller that comes later. A later layer wins over the tree, so merging would change the result. This matches VRCFury's "only fail if the other layer has higher priority".
7. The parameter is a Bool or a Float. An Int is refused.

The scan lists every layer with a check box and, when a layer is not eligible, the rule it breaks (for example "State conditions do not use the same parameter").

### Output

- One new layer, named "Merged toggles" (name field), with weight 1. It holds one state with Write Defaults **On**, which VRChat's direct blend trees need to return properties to their defaults. The state's motion is a Direct `BlendTree`.
- For each merged toggle, a child of the direct tree:
    - a 1D tree on the toggle's parameter, with the off clip at 0 and the on clip at 1;
    - an empty off state uses an empty child at 0, which with Write Defaults On returns the properties to their defaults;
    - the child's `directBlendParameter` is the weight parameter.
- Weight parameter: a Float named "RiryTools/One" (name field), default 1, never written. It is added to the controller when it isn't there.
- Bool toggle parameters: a direct tree reads floats, so the controller's parameter changes from Bool to Float.
    - VRChat converts an Expression Parameter of type Bool to the animator's Float.
    - Every condition on that parameter in the rest of the controller is rewritten: If becomes Greater 0.5, IfNot becomes Less 0.5.
    - The scan lists those conditions before Build. See question 3.
- Where the layer goes: at the position of the first merged layer, so it keeps that layer's priority over the layers after it. The merged layers are removed. See question 2.

## 6. Undo, safety and logging

- One click is one Ctrl+Z. Each Build is one Undo group (`Undo.RegisterCreatedObjectUndo` for the new trees and states, `Undo.RecordObject` on the controller and on changed transitions).
- Assets in `Packages/`, and controllers inside a read-only package, are refused with a message.
- Build logs to the Console through `RiryLog` under "Blend Tree Builder":
    - the layers merged and the trees made;
    - parameters whose type changed;
    - conditions rewritten.
- The feature code shows no dialogs, windows or progress bars. Questions (replace an existing tree) are callbacks the window answers.

## 7. Docs updated with the code

- `docs/variables.md`: menu paths, priorities and default names.
- `docs/ui-languagespec.md`, `docs/filestructure.md` and `docs/classes_and_components.md`.
- `docs/menustructure.md`: Animator Tools rows.
- `docs/About/Tools/BlendTreeBuilder.md`, `Tools.md` and the CHANGELOG.

## 8. Tests in Unity

1. Mode 1:
    1. With 3 clips and "Even 0 to 1", build into a new layer. Drag the float in the Animator window: each clip shows at 0, 0.5 and 1.
    2. Ctrl+Z: the layer, tree and new parameter are all gone.
2. Mode 2, on an FX controller with three toggle layers (two on bools, one on a float) and one layer that isn't a toggle:
    1. The scan marks the three toggles eligible and the other layer not, with its reason.
    2. Build. In Play Mode, or with Gesture Manager, each toggle still turns its object on and off.
    3. The layer count dropped by two.
    4. Ctrl+Z restores the original layers and parameter types.
3. Mode 2 with a later layer animating the same property: that toggle is refused with the rule 6 reason.

## 9. Open questions

1. VRCFury overlap: build both modes, mode 1 only, or both with the VRCFury notice (section 2)?
2. Merge in place (the toggle layers are removed from the controller asset), or write the result to a copy of the controller next to it ("<name> (merged).controller") and leave the original as it is?
3. Bool to Float: rewrite the other layers' conditions on those parameters (section 5), or refuse to merge a toggle whose bool is used as a condition anywhere else?
4. Smoothing: should a merged toggle keep a fade (needs a separate smoothing layer or a smoothed parameter, as VRCFury's smoothing does), or switch at once, which is how the merged tree behaves without it?
5. Mode 1 and Int parameters: also offer an Int parameter, with the tool adding a float copy that a Parameter Driver keeps in step? This adds a layer, so the proposed default is no.
