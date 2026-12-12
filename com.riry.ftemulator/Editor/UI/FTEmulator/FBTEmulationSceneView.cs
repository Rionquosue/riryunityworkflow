using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Draws each device of FBT emulation's body track in the Scene view as a small octahedron at its pose: each of the six
    /// poles has its own colour (X red, Y green, Z blue), the - pole a darker shade of the + pole, and each face blends its
    /// three poles' colours, so one shape shows position and orientation together. Drawn while a track is read and
    /// FTEmulator has an avatar.
    /// </summary>
    [InitializeOnLoad]
    internal static class FBTEmulationSceneView
    {
        // Half the octahedron's width, in metres at the avatar's scale.
        private const float Size = 0.05f;

        private static readonly Color PlusX = new Color(1f, 0.25f, 0.25f), MinusX = new Color(0.45f, 0.08f, 0.08f);
        private static readonly Color PlusY = new Color(0.3f, 1f, 0.3f), MinusY = new Color(0.1f, 0.4f, 0.1f);
        private static readonly Color PlusZ = new Color(0.3f, 0.5f, 1f), MinusZ = new Color(0.08f, 0.15f, 0.45f);

        private static Material material;

        static FBTEmulationSceneView()
        {
            SceneView.duringSceneGui += Draw;
        }

        private static void Draw(SceneView view)
        {
            if (Event.current.type != EventType.Repaint || StopAllToolScripts.Active) return;
            FBTEmulationTrack track = FBTEmulation.Track;
            if (track == null || !FTEmulatorAvatarFinder.HasChoice) return;
            GameObject avatar = FTEmulatorAvatarFinder.Find();
            if (avatar == null) return;
            if (material == null)
            {
                Shader shader = Shader.Find("Hidden/Internal-Colored");
                if (shader == null) return;
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                material.SetInt("_ZTest", (int)CompareFunction.LessEqual);
                material.SetInt("_Cull", (int)CullMode.Off);
                material.SetInt("_ZWrite", 1);
            }
            float size = Size * Mathf.Abs(avatar.transform.lossyScale.x);
            material.SetPass(0);
            for (int i = 0; i < track.Devices.Count; i++)
            {
                if (!FBTEmulation.DevicePose(avatar, i, out Vector3 position, out Quaternion rotation)) continue;
                GL.PushMatrix();
                GL.MultMatrix(Matrix4x4.TRS(position, rotation, Vector3.one * size));
                GL.Begin(GL.TRIANGLES);
                // Eight faces, one per octant, each joining one pole of every axis.
                for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    GL.Color(x > 0 ? PlusX : MinusX);
                    GL.Vertex3(x, 0f, 0f);
                    GL.Color(y > 0 ? PlusY : MinusY);
                    GL.Vertex3(0f, y, 0f);
                    GL.Color(z > 0 ? PlusZ : MinusZ);
                    GL.Vertex3(0f, 0f, z);
                }
                GL.End();
                GL.PopMatrix();
            }
        }
    }
}

// ============================================================================
// GLOSSARY: FBT emulation Scene view
// ============================================================================
//
// FBTEmulationSceneView (this file)  SceneView.duringSceneGui, on Repaint, while FBTEmulation.Track is read and FTEmulator
//                            has an avatar (not while Stop all tool scripts is on).
//   Draw                     For each device FBTEmulation.DevicePose: an octahedron Size (0.05 m × the avatar root's scale)
//                            from centre to pole, drawn with GL (Hidden/Internal-Colored, depth-tested, both sides). Poles
//                            +X red / -X dark red, +Y green / -Y dark green, +Z blue / -Z dark blue; each face blends its
//                            three poles' colours.
