using System;
using UnityEngine;
using UnityEditor;
using System.IO;


namespace ScribanGen
{
    [CreateAssetMenu(menuName = "OTT Labs/ScribanGen/Template Binding", fileName = "NewScribanBinding")]
    public class ScribanTemplateBinding : ScriptableObject
    {
        [Header("Template")]
        public ScribanTemplate template; // .sbn imported asset

        [Header("Data Model")]
        public TextAsset jsonData; // optional; can be null

        [Header("Output")]
        [Tooltip("Folder under Assets/ where the generated .cs should be written.")]
        public DefaultAsset outputFolder;

        [Tooltip("Filename for the generated .cs (extension optional). Class name will match the filename (without extension).")]
        public string outputFileName = "GeneratedScript.cs";

        // Backward compatibility: older configs used a single outputAssetPath string
        [SerializeField, HideInInspector]
        private string outputAssetPathLegacy = "Assets/OT&T Labs/ScribanGen/Generated/GeneratedScript.cs";

        [Header("Options")]
        [Tooltip("If true, output is only written when changed (recommended).")]
        public bool writeOnlyIfChanged = true;

        /// <summary>Returns the full output asset path like "Assets/Folder/Foo.cs".</summary>
        public string GetOutputAssetPath()
        {
            string folderPath = "Assets";

            if (outputFolder != null)
            {
                var p = AssetDatabase.GetAssetPath(outputFolder);
                if (!string.IsNullOrEmpty(p) && AssetDatabase.IsValidFolder(p))
                    folderPath = p.Replace("\\", "/");
            }
            else if (!string.IsNullOrWhiteSpace(outputAssetPathLegacy) && outputAssetPathLegacy.StartsWith("Assets/"))
            {
                // Try to migrate from legacy path
                var legacyDir = Path.GetDirectoryName(outputAssetPathLegacy)?.Replace("\\", "/");
                if (!string.IsNullOrEmpty(legacyDir) && AssetDatabase.IsValidFolder(legacyDir))
                {
                    // If it's a folder, assign it (best effort)
                    outputFolder = AssetDatabase.LoadAssetAtPath<DefaultAsset>(legacyDir);
                    folderPath = legacyDir;
                }

                var legacyFile = Path.GetFileName(outputAssetPathLegacy);
                if (!string.IsNullOrEmpty(legacyFile))
                    outputFileName = legacyFile;
            }

            string fileName = string.IsNullOrWhiteSpace(outputFileName) ? "GeneratedScript.cs" : outputFileName.Trim();
            if (!fileName.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                fileName += ".cs";

            // Basic sanitization: avoid invalid path chars in filename
            foreach (var c in Path.GetInvalidFileNameChars())
                fileName = fileName.Replace(c, '_');

            return (folderPath.TrimEnd('/') + "/" + fileName).Replace("\\", "/");
        }

        private void OnValidate()
        {
            // Keep legacy field in sync so existing tools that still read it won't break,
            // and so diffs remain stable.
            outputAssetPathLegacy = GetOutputAssetPath();
        }
    }
}
