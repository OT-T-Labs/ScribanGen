#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ScribanGen
{
    public static class ScribanMenu
    {
        [MenuItem("OTT Labs/ScribanGen/Regenerate All Scripts", priority = 0)]
        public static void RegenerateAll()
        {
            var guids = AssetDatabase.FindAssets("t:ScribanTemplateAsset");
            int ok = 0, fail = 0;

            foreach (var g in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(g);
                var cfg = AssetDatabase.LoadAssetAtPath<ScribanTemplateBinding>(path);
                if (cfg == null) continue;

                if (ScribanGenerator.Generate(cfg, log: false)) ok++;
                else fail++;
            }

            AssetDatabase.Refresh();
            Debug.Log($"[ScribanGen] Regenerate All: ok={ok}, fail={fail}");
        }

        [MenuItem("Assets/Scriban Templates/Generate from Template Asset", true)]
        private static bool ValidateGenerateSelected()
            => Selection.activeObject is ScribanTemplateBinding;

        [MenuItem("Assets/Scriban Templates/Generate from Template Asset", priority = 1000)]
        private static void GenerateSelected()
        {
            var cfg = Selection.activeObject as ScribanTemplateBinding;
            if (cfg == null) return;

            ScribanGenerator.Generate(cfg, log: true);
            AssetDatabase.Refresh();
        }
    }
}
#endif
