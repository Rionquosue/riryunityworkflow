using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Material Cleaner's scan and clean: a material's texture, float and color entries (m_SavedProperties m_TexEnvs,
    /// m_Floats, m_Colors) its current shader does not have, left from a shader it used before, with the references they hold. A material whose shader is missing is
    /// left alone. Clean is undone with Ctrl+Z.
    /// </summary>
    internal static class MaterialCleaner
    {
        internal const string Title = "Material Cleaner";

        internal sealed class Result
        {
            internal Material Material;
            internal Shader Shader;
            // The texture, float and color entries the shader does not have, as "name (kind)".
            internal readonly List<string> Stale = new List<string>();
            // Texture slots whose texture's GUID no longer exists in the project, by slot name.
            internal readonly List<string> Unavailable = new List<string>();
            internal readonly List<string> Broken = new List<string>();
        }

        // The saved property lists cleaned, with the word shown after each name.
        private static readonly string[] Lists = { "m_SavedProperties.m_TexEnvs", "m_SavedProperties.m_Floats", "m_SavedProperties.m_Colors", "m_SavedProperties.m_Ints" };
        private static readonly string[] Kinds = { "texture", "float", "color", "integer" };

        internal static Result Scan(Material material)
        {
            var result = new Result { Material = material };
            if (material == null) return result;
            using (var serialized = new SerializedObject(material))
            {
                SerializedProperty textures = serialized.FindProperty(Lists[0]);
                for (int i = 0; textures != null && i < textures.arraySize; i++)
                {
                    SerializedProperty slot = textures.GetArrayElementAtIndex(i);
                    if (!MissingTexture(slot, out bool hasFile)) continue;
                    string name = slot.FindPropertyRelative("first")?.stringValue;
                    (hasFile ? result.Unavailable : result.Broken).Add(name);
                }
            }
            Shader shader = result.Shader = MaterialShaderProperties.ShaderOf(material);
            if (shader == null) return result;
            using (var serialized = new SerializedObject(material))
            {
                for (int list = 0; list < Lists.Length; list++)
                {
                    SerializedProperty slots = serialized.FindProperty(Lists[list]);
                    for (int i = 0; slots != null && i < slots.arraySize; i++)
                    {
                        string name = slots.GetArrayElementAtIndex(i).FindPropertyRelative("first")?.stringValue;
                        if (!string.IsNullOrEmpty(name) && !MaterialShaderProperties.Has(shader, name)) result.Stale.Add(name + " (" + Kinds[list] + ")");
                    }
                }
            }
            return result;
        }

        /// <summary>Removes the stale texture, float and color entries (recorded for Undo); returns them as "name (kind)".</summary>
        private static void Refresh(Result result)
        {
            Result current = Scan(result.Material);
            result.Stale.Clear();
            result.Shader = current.Shader;
            result.Stale.AddRange(current.Stale);
            result.Broken.Clear();
            result.Broken.AddRange(current.Broken);
            result.Unavailable.Clear();
            result.Unavailable.AddRange(current.Unavailable);
        }

        internal static List<string> Clean(Result result)
        {
            var removed = new List<string>();
            Shader shader = MaterialShaderProperties.ShaderOf(result.Material);
            if (shader == null) return removed;
            using (var serialized = new SerializedObject(result.Material))
            {
                for (int list = 0; list < Lists.Length; list++)
                {
                    SerializedProperty slots = serialized.FindProperty(Lists[list]);
                    var fromList = new List<string>();
                    for (int i = slots != null ? slots.arraySize - 1 : -1; i >= 0; i--)
                    {
                        string name = slots.GetArrayElementAtIndex(i).FindPropertyRelative("first")?.stringValue;
                        if (string.IsNullOrEmpty(name) || MaterialShaderProperties.Has(shader, name)) continue;
                        slots.DeleteArrayElementAtIndex(i);
                        fromList.Add(name + " (" + Kinds[list] + ")");
                    }
                    fromList.Reverse();
                    removed.AddRange(fromList);
                }
                serialized.ApplyModifiedProperties();
            }
            result.Stale.Clear();
            if (removed.Count > 0)
            {
                // Written now, so file readers (the GUID reference checker) see the change; Ctrl+Z still restores it.
                EditorUtility.SetDirty(result.Material);
                AssetDatabase.SaveAssetIfDirty(result.Material);
            }
            Refresh(result);
            return removed;
        }

        /// <summary>Clears the texture of each broken slot to None (recorded for Undo); returns the slot names.</summary>
        internal static List<string> CleanBroken(Result result)
        {
            var cleared = new List<string>();
            if (result.Material == null) return cleared;
            using (var serialized = new SerializedObject(result.Material))
            {
                SerializedProperty textures = serialized.FindProperty(Lists[0]);
                for (int i = 0; textures != null && i < textures.arraySize; i++)
                {
                    SerializedProperty slot = textures.GetArrayElementAtIndex(i);
                    if (!MissingTexture(slot, out bool hasFile) || hasFile) continue;
                    slot.FindPropertyRelative("second.m_Texture").objectReferenceValue = null;
                    cleared.Add(slot.FindPropertyRelative("first")?.stringValue);
                }
                serialized.ApplyModifiedProperties();
            }
            result.Broken.Clear();
            if (cleared.Count > 0)
            {
                // Written now, so file readers (the GUID reference checker) see the change; Ctrl+Z still restores it.
                EditorUtility.SetDirty(result.Material);
                AssetDatabase.SaveAssetIfDirty(result.Material);
            }
            Refresh(result);
            return cleared;
        }

        // A texture reference Unity can't load but still holds (shown as Missing): deleted, or its import failed.
        private static bool MissingTexture(SerializedProperty slot, out bool hasFile)
        {
            SerializedProperty texture = slot.FindPropertyRelative("second.m_Texture");
            hasFile = true;
            if (texture == null || !SerializedReferences.IsMissing(texture)) return false;
            string guid = GlobalObjectId.GetGlobalObjectIdSlow(texture.objectReferenceInstanceIDValue).assetGUID.ToString();
            // Never clear an unresolved pointer unless we can prove its file is missing.
            if (!string.IsNullOrEmpty(guid) && guid.Trim('0').Length != 0)
                hasFile = !string.IsNullOrEmpty(AssetDatabase.GUIDToAssetPath(guid));
            return true;
        }
    }
}

// ============================================================================
// GLOSSARY: Material Cleaner
// ============================================================================
//
// MaterialCleaner (this file)
//   Title                    "Material Cleaner": window title, progress bar and Undo name.
//   Result                   A material and its Stale texture, float and color entries (that the shader does not have), as "name (kind)".
//   Scan(material)           The stale entries; none when the shader is missing.
//   Clean(result)            Deletes them (SerializedObject, so Ctrl+Z undoes it) and saves the material; returns the entries removed.
//   Result.Broken            Texture slots whose texture can't be loaded (deleted, or its import failed); scanned even when the shader is missing.
//   CleanBroken(result)      Sets those textures to None, keeping the slots (Ctrl+Z undoes it), and saves the material; returns the slot names.
//   IsBroken(slot)           objectReferenceValue null with a nonzero instance ID: a reference Unity shows as Missing.
