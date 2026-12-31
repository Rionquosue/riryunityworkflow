using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// A material's shader as the cleaners see it: none when Unity stands in its error shader, and whether that shader has a
    /// property. Shared by Material Cleaner and the GUID inactive-reference filter; each keeps its own reader.
    /// </summary>
    internal static class MaterialShaderProperties
    {
        private const string ErrorShader = "Hidden/InternalErrorShader";

        /// <summary>The material's shader, or null when it is missing (Unity's error shader stands in for it).</summary>
        internal static Shader ShaderOf(Material material)
        {
#if UNITY_2022_1_OR_NEWER
            while (material != null && material.parent != null) material = material.parent;
#endif
            if (material == null || material.shader == null) return null;
            Shader shader = material.shader;
            if (string.IsNullOrEmpty(shader.name) || shader.name == ErrorShader) return null;
            return shader.GetPropertyCount() == 0 && UnityEditor.ShaderUtil.ShaderHasError(shader) ? null : shader;
        }

        /// <summary>Whether the shader has a property of that name.</summary>
        internal static bool Has(Shader shader, string name)
        {
            return shader.FindPropertyIndex(name) >= 0;
        }
    }
}

// ============================================================================
// GLOSSARY: MaterialShaderProperties
//   ErrorShader              "Hidden/InternalErrorShader": what a material with a missing shader shows.
//   ShaderOf(material)       The shader, or null when missing.
//   Has(shader, name)        Shader.FindPropertyIndex(name) >= 0.
// ============================================================================
