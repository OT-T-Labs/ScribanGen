#if UNITY_EDITOR
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace ScribanGen
{
    public static class ScribanTemplateCreateMenu
    {
        // Shows up in the Project window right-click menu under Create/...
        [MenuItem("Assets/Create/OTT Labs/ScribanGen/Scriban Template (.sbn)", priority = 10)]
        public static void CreateSbnTemplate()
        {
            var folder = GetSelectedFolderOrAssets();
            var defaultName = "NewTemplate.cs.sbn";

            // Ensure unique path
            var assetPath = AssetDatabase.GenerateUniqueAssetPath(Path.Combine(folder, defaultName).Replace("\\", "/"));

            // Basic starter content
            var starter = @"// Scriban template (.sbn)
// Generated output should be placed under Assets/Generated (recommended)

using UnityEngine;
using UdonSharp;

namespace {{ namespace }}
{
    public class {{ class_name }} : UdonSharpBehaviour
    {
        void Start()
        {
            // Example: {{ message }}
        }
    }
}
";

            // Write UTF-8 (no BOM) for stable diffs
            File.WriteAllText(assetPath, starter, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

            // Tell Unity to import it
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.Refresh();

            // Select the newly created asset
            var created = AssetDatabase.LoadMainAssetAtPath(assetPath);
            if (created != null)
            {
                Selection.activeObject = created;
                EditorGUIUtility.PingObject(created);
            }
        }

        private static string GetSelectedFolderOrAssets()
        {
            // If a folder is selected, use it.
            // If a file is selected, use its parent folder.
            // Otherwise use "Assets".
            var obj = Selection.activeObject;
            if (obj == null) return "Assets";

            var path = AssetDatabase.GetAssetPath(obj);
            if (string.IsNullOrEmpty(path)) return "Assets";

            if (AssetDatabase.IsValidFolder(path))
                return path;

            var dir = Path.GetDirectoryName(path);
            return string.IsNullOrEmpty(dir) ? "Assets" : dir.Replace("\\", "/");
        }
    }
}
#endif
