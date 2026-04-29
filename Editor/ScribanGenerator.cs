#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using Scriban;
using Scriban.Runtime;
using UnityEditor;
using UnityEngine;

namespace ScribanGen
{
    public static class ScribanGenerator
    {
        public static bool Generate(ScribanTemplateBinding cfg, bool log = true)
        {
            if (cfg == null)
            {
                if (log) Debug.LogError("[ScribanGen] Config is null.");
                return false;
            }

            if (cfg.template == null)
            {
                if (log) Debug.LogError("[ScribanGen] Template is not set.");
                return false;
            }

            var outAssetPath = cfg.GetOutputAssetPath();

            if (string.IsNullOrWhiteSpace(outAssetPath) || !outAssetPath.StartsWith("Assets/"))
            {
                if (log) Debug.LogError("[ScribanGen] Output folder must be under 'Assets/', and output filename must be set.");
                return false;
            }
// Enforce class name == output filename (without extension)
            // Example: Assets/Generated/FooBar.cs -> class_name = "FooBar"
            var classNameFromFile = Path.GetFileNameWithoutExtension(outAssetPath);

            var templateText = cfg.template.TemplateText ?? "";
            var parsed = Template.Parse(templateText);

            if (parsed.HasErrors)
            {
                var sb = new StringBuilder();
                sb.AppendLine("[ScribanGen] Template parse errors:");
                foreach (var e in parsed.Messages)
                    sb.AppendLine($"- {e}");
                Debug.LogError(sb.ToString());
                return false;
            }

            // Build model from JSON (optional)
            object model = new Dictionary<string, object>();
            if (cfg.jsonData != null && !string.IsNullOrWhiteSpace(cfg.jsonData.text))
            {
                try
                {
                    model = JsonUtil.ParseToPlainObject(cfg.jsonData.text);
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[ScribanGen] JSON parse failed: {ex.Message}");
                    return false;
                }
            }

            // Create a script object + optional helpers
            var scriptObject = new ScriptObject();

            // Add model members
            if (model is Dictionary<string, object> dict)
            {
                foreach (var kv in dict)
                    scriptObject[kv.Key] = kv.Value;
            }
            else
            {
                // If user passes a different shape, still expose it
                scriptObject["model"] = model;
            }

            // Force class_name to match the output filename (JSON should NOT provide class_name anymore)
            scriptObject["class_name"] = classNameFromFile;

            // Add helpers that are useful for C# generation
            AddBuiltInHelpers(scriptObject);

            var ctx = new TemplateContext();
            ctx.PushGlobal(scriptObject);

            string output;
            try
            {
                output = parsed.Render(ctx);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ScribanGen] Render failed: {ex.Message}\n{ex}");
                return false;
            }

            // Normalize line endings for stable diffs
            output = output.Replace("\r\n", "\n").Replace("\r", "\n");

            var absOutPath = ScribanPathUtil.AssetPathToAbsolute(outAssetPath);
            Directory.CreateDirectory(Path.GetDirectoryName(absOutPath)!);

            var wrote = ScribanFileUtil.WriteTextIfChanged(absOutPath, output, cfg.writeOnlyIfChanged);

            if (log)
            {
                if (wrote) Debug.Log($"[ScribanGen] Generated: {outAssetPath}");
                else Debug.Log($"[ScribanGen] No changes: {outAssetPath}");
            }

            // Import synchronously so MonoScript is more likely to be available immediately
            AssetDatabase.ImportAsset(outAssetPath, ImportAssetOptions.ForceSynchronousImport);

            // Create/Update UdonSharp Program Asset (delayed retries so MonoScript/UdonSharp types are ready)
            EnsureUdonSharpProgramAssetDelayed(outAssetPath, log);

            return true;
        }

        private static void AddBuiltInHelpers(ScriptObject so)
        {
            // Expose helpers under the "cs" global:
            // Usage in template: {{ cs.pascal_case "foo_bar" }}
            //                   {{ cs.sanitize_identifier "123-abc" }}
            so.SetValue("cs", new CsHelpers(), true);
        }

        public class CsHelpers
        {
            public string SanitizeIdentifier(string input)
            {
                if (string.IsNullOrEmpty(input)) return "_";
                var sb = new StringBuilder(input.Length);

                // First char: letter or underscore
                char c0 = input[0];
                if (!(char.IsLetter(c0) || c0 == '_')) sb.Append('_');
                else sb.Append(c0);

                for (int i = 1; i < input.Length; i++)
                {
                    var c = input[i];
                    sb.Append(char.IsLetterOrDigit(c) || c == '_' ? c : '_');
                }
                return sb.ToString();
            }

            public string PascalCase(string input)
            {
                if (string.IsNullOrWhiteSpace(input)) return input ?? "";
                var parts = input.Split(new[] { '_', '-', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                var sb = new StringBuilder();
                foreach (var p in parts)
                {
                    if (p.Length == 0) continue;
                    sb.Append(char.ToUpperInvariant(p[0]));
                    if (p.Length > 1) sb.Append(p.Substring(1));
                }
                return sb.ToString();
            }
        }

        // -------------------------
        // UdonSharp integration
        // -------------------------

        private static void EnsureUdonSharpProgramAssetDelayed(string generatedScriptAssetPath, bool log)
        {
            // We retry a few times because:
            // - Unity may not load the MonoScript immediately after ImportAsset
            // - UdonSharp editor assembly/types may not be ready in the same tick
            const int maxTries = 60;
            int triesLeft = maxTries;

            void Tick()
            {
                triesLeft--;

                // Check if UdonSharp installed/loaded (namespace varies by version)
                var programAssetType =
                    FindType("UdonSharpEditor.UdonSharpProgramAsset") ??
                    FindType("UdonSharp.UdonSharpProgramAsset");

                if (programAssetType == null)
                {
                    if (triesLeft <= 0 && log)
                        Debug.LogWarning("[ScribanGen] UdonSharpProgramAsset type not found. Is UdonSharp installed?");
                    if (triesLeft <= 0) EditorApplication.update -= Tick;
                    return;
                }

                // Is the script visible as a MonoScript yet?
                var monoScript = AssetDatabase.LoadAssetAtPath<MonoScript>(generatedScriptAssetPath);
                if (monoScript == null)
                {
                    if (triesLeft <= 0)
                    {
                        if (log) Debug.LogWarning($"[ScribanGen] MonoScript not ready after {maxTries} tries: {generatedScriptAssetPath}");
                        EditorApplication.update -= Tick;
                    }
                    return;
                }

                // Try to create/update the program asset now.
                bool ok = EnsureUdonSharpProgramAssetNow(monoScript, generatedScriptAssetPath, programAssetType, log);
                if (ok || triesLeft <= 0)
                {
                    EditorApplication.update -= Tick;
                }
            }

            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        private static bool EnsureUdonSharpProgramAssetNow(MonoScript monoScript, string generatedScriptAssetPath, Type programAssetType, bool log)
        {
            try
            {
                // Program asset name matches filename:
                // Assets/Generated/FooBar.cs -> Assets/Generated/FooBar.asset
                string folder = Path.GetDirectoryName(generatedScriptAssetPath)!.Replace('\\', '/');
                string scriptName = Path.GetFileNameWithoutExtension(generatedScriptAssetPath);
                string programAssetPath = $"{folder}/{scriptName}.asset";

                UnityEngine.Object programAssetObj = AssetDatabase.LoadAssetAtPath(programAssetPath, programAssetType);
                bool created = false;

                if (programAssetObj == null)
                {
                    var instance = ScriptableObject.CreateInstance(programAssetType);
                    AssetDatabase.CreateAsset(instance, programAssetPath);
                    programAssetObj = instance;
                    created = true;

                    AssetDatabase.ImportAsset(programAssetPath, ImportAssetOptions.ForceSynchronousImport);
                }

                // Link the program asset to the source script
                bool setOk = SetSourceScriptOnProgramAsset(programAssetObj, monoScript);

                if (!setOk)
                {
                    if (log) Debug.LogWarning(
                        $"[ScribanGen] UdonSharp Program Asset created/loaded, but couldn't set source script. " +
                        $"UdonSharp API may have changed. Asset: {programAssetPath}");
                    return false;
                }

                EditorUtility.SetDirty(programAssetObj);
                AssetDatabase.SaveAssets();
                AssetDatabase.ImportAsset(programAssetPath, ImportAssetOptions.ForceUpdate);

                // Best-effort refresh/compile
                TryInvokeUdonSharpRefresh(programAssetObj);

                if (log)
                {
                    if (created) Debug.Log($"[ScribanGen] Created UdonSharp Program Asset: {programAssetPath}");
                    else Debug.Log($"[ScribanGen] Updated UdonSharp Program Asset: {programAssetPath}");
                }

                return true;
            }
            catch (Exception ex)
            {
                if (log) Debug.LogWarning($"[ScribanGen] UdonSharp Program Asset creation failed: {ex.Message}\n{ex}");
                return false;
            }
        }

        private static Type? FindType(string fullName)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type? t = null;
                try { t = asm.GetType(fullName, throwOnError: false); }
                catch { /* ignore */ }
                if (t != null) return t;
            }
            return null;
        }

        private static bool SetSourceScriptOnProgramAsset(UnityEngine.Object programAssetObj, MonoScript monoScript)
        {
            var t = programAssetObj.GetType();

            // Common field names
            var field =
                t.GetField("sourceCsScript", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) ??
                t.GetField("SourceCsScript", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) ??
                t.GetField("sourceScript", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) ??
                t.GetField("SourceScript", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

            if (field != null)
            {
                if (field.FieldType == typeof(MonoScript) || typeof(UnityEngine.Object).IsAssignableFrom(field.FieldType))
                {
                    field.SetValue(programAssetObj, monoScript);
                    return true;
                }
            }

            // Common property names
            var prop =
                t.GetProperty("sourceCsScript", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) ??
                t.GetProperty("SourceCsScript", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) ??
                t.GetProperty("sourceScript", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) ??
                t.GetProperty("SourceScript", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

            if (prop != null && prop.CanWrite)
            {
                if (prop.PropertyType == typeof(MonoScript) || typeof(UnityEngine.Object).IsAssignableFrom(prop.PropertyType))
                {
                    prop.SetValue(programAssetObj, monoScript);
                    return true;
                }
            }

            // Serialized fallback (private [SerializeField])
            try
            {
                var so = new SerializedObject(programAssetObj);
                var sp = so.FindProperty("sourceCsScript") ?? so.FindProperty("sourceScript");
                if (sp != null && sp.propertyType == SerializedPropertyType.ObjectReference)
                {
                    sp.objectReferenceValue = monoScript;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    return true;
                }
            }
            catch
            {
                // ignore
            }

            return false;
        }

        private static void TryInvokeUdonSharpRefresh(UnityEngine.Object programAssetObj)
        {
            var utilType =
                FindType("UdonSharpEditor.UdonSharpEditorUtility") ??
                FindType("UdonSharpEditor.UdonSharpCompiler") ??
                FindType("UdonSharpEditor.UdonSharpProgramAsset");

            if (utilType == null) return;

            var methods = new[]
            {
                "RefreshProgramAsset",
                "CompileProgramAsset",
                "CompileAllCsPrograms",
                "CompileAllScripts",
                "CompileAll"
            };

            foreach (var name in methods)
            {
                var m = utilType.GetMethod(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (m == null) continue;

                try
                {
                    var ps = m.GetParameters();
                    if (ps.Length == 1 && ps[0].ParameterType.IsInstanceOfType(programAssetObj))
                    {
                        m.Invoke(null, new object[] { programAssetObj });
                    }
                    else if (ps.Length == 2 && ps[0].ParameterType == typeof(bool) && ps[1].ParameterType == typeof(bool))
                    {
                        // CompileAllCsPrograms(bool forceCompile, bool showProgress)
                        m.Invoke(null, new object[] { false, true });
                    }
                    else if (ps.Length == 0)
                    {
                        m.Invoke(null, null);
                    }
                }
                catch
                {
                    // ignore
                }

                break;
            }
        }
    }
}
#endif
