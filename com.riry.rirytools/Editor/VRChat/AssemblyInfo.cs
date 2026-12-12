using System.Runtime.CompilerServices;

// The Gesture Manager bridge implements the Menu Tools' radial preview (Editor/VRChat/MenuTool/GestureManager).
[assembly: InternalsVisibleTo("Riry.RiryTools.Editor.GestureManager")]
// FTEmulator (com.riry.ftemulator) finds Remap target's avatar parameters with the Menu Tools' scanner.
[assembly: InternalsVisibleTo("Riry.RiryTools.Editor.FTEmulator")]
