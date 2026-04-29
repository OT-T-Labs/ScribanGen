#if UNITY_EDITOR
using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using System.IO;

namespace ScribanGen
{
    public static class UdonSharpProgramAssetUtil
    {
        /// <summary>
        /// Ensures a UdonSharp Program Asset (.asset) exists for a given C# script path and is linked to it.
        /// Returns the created/updated program asset (as UnityEngine.Object) or null if UdonSharp isn't present.
        /// </summary>
        public static UnityEngine.Object EnsureProgramAssetForCs(string csAssetPath, bool log = true)
        {
            if (string.IsNullOrEmpty(csAssetPath) || !csAssetPath.StartsWith("Assets/") || !csAssetPath.EndsWith(".cs"))
            {
                if (log) Debug.LogError($"[ScribanGen] Invalid C# asset path: {csAssetPath}");
                return null;
            }

            // Load MonoScript for the generated .cs
            var monoScript = AssetDatabase.LoadAssetAtPath<MonoScript>(csAssetPath);
            if (monoScript == null)
            {
                if (log) Debug.LogWarning($"[ScribanGen] Could not load MonoScript for: {csAssetPath} (did Unity import it yet?)");
                return null;
            }

            // Find UdonSharpProgramAsset type (namespace differs across versions)
            var programAssetType =
                FindType("UdonSharpEditor.UdonSharpProgramAsset") ??
                FindType("UdonSharp.UdonSharpProgramAsset");

            if (programAssetType == null)
            {
                if (log) Debug.LogWarning("[ScribanGen] UdonSharpProgramAsset type not found. Is UdonSharp installed?");
                return null;
            }

            // Program asset path: same name next to .cs, but .asset
            var programAssetPath = Path.ChangeExtension(csAssetPath, ".asset");

            // Load existing program asset if it exists
            var existing = AssetDatabase.LoadAssetAtPath(programAssetPath, programAssetType);

            UnityEngine.Object programAssetObj = existing;
            if (programAssetObj == null)
            {
                // Create new ScriptableObject instance
                var created = ScriptableObject.CreateInstance(programAssetType);
                if (created == null)
                {
                    if (log) Debug.LogError("[ScribanGen] Failed to CreateInstance(UdonSharpProgramAsset).");
                    return null;
                }

                // Create the .asset on disk
                AssetDatabase.CreateAsset(created, programAssetPath);
                programAssetObj = created;

                if (log) Debug.Log($"[ScribanGen] Created U# Program Asset: {programAssetPath}");
            }

            // Link it to the source C# script via 'sourceCsScript' (seen in the wild / common API)
            if (!TrySetSourceCsScript(programAssetObj, monoScript))
            {
                if (log)
                {
                    Debug.LogWarning(
                        "[ScribanGen] Could not set sourceCsScript on the U# Program Asset. " +
                        "Your UdonSharp version may use a different field/property name."
                    );
                }
            }
            else
            {
                EditorUtility.SetDirty(programAssetObj);
                AssetDatabase.SaveAssets();
                if (log) Debug.Log($"[ScribanGen] Linked U# Program Asset to: {csAssetPath}");
            }

            return programAssetObj;
        }

        /// <summary>Optionally trigger a compile of all U# programs (if the API exists).</summary>
        public static void TryCompileAllUdonSharp(bool log = true)
        {
            // In some versions this method lives on UdonSharpProgramAsset (per stack traces)
            var programAssetType =
                FindType("UdonSharp.UdonSharpProgramAsset") ??
                FindType("UdonSharpEditor.UdonSharpProgramAsset");

            if (programAssetType == null) return;

            // Look for: public static void CompileAllCsPrograms(bool, bool)
            var mi = programAssetType.GetMethod(
                "CompileAllCsPrograms",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
                binder: null,
                types: new[] { typeof(bool), typeof(bool) },
                modifiers: null
            );

            if (mi == null) return;

            try
            {
                // Common meaning (varies by version): (forceCompile, showProgress)
                mi.Invoke(null, new object[] { false, true });
                if (log) Debug.Log("[ScribanGen] Triggered UdonSharp CompileAllCsPrograms().");
            }
            catch (Exception ex)
            {
                if (log) Debug.LogWarning($"[ScribanGen] Failed to invoke CompileAllCsPrograms: {ex.Message}");
            }
        }

        private static bool TrySetSourceCsScript(UnityEngine.Object programAssetObj, MonoScript monoScript)
        {
            var t = programAssetObj.GetType();

            // Try field first: sourceCsScript
            var f = t.GetField("sourceCsScript", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (f != null && f.FieldType == typeof(MonoScript))
            {
                f.SetValue(programAssetObj, monoScript);
                return true;
            }

            // Try property: sourceCsScript
            var p = t.GetProperty("sourceCsScript", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (p != null && p.PropertyType == typeof(MonoScript) && p.CanWrite)
            {
                p.SetValue(programAssetObj, monoScript);
                return true;
            }

            // Fallback: SerializedObject (handles private [SerializeField])
            try
            {
                var so = new SerializedObject(programAssetObj);
                var sp = so.FindProperty("sourceCsScript");
                if (sp != null)
                {
                    sp.objectReferenceValue = monoScript;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    return true;
                }
            }
            catch { /* ignored */ }

            return false;
        }

        private static Type FindType(string fullName)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    var t = asm.GetType(fullName, throwOnError: false);
                    if (t != null) return t;
                }
                catch { /* ignore broken assemblies */ }
            }
            return null;
        }
    }
}
#endif
