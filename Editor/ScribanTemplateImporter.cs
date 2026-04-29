#if UNITY_EDITOR
using System.IO;
using System.Text;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace ScribanGen
{
    // Change extension to whatever you want: "sbn", "scriban", "scribantemplate", etc.
    [ScriptedImporter(1, new[] { "sbn" })]
    public class ScribanTemplateImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext ctx)
        {
            var absPath = Path.GetFullPath(ctx.assetPath);

            // Read file text as UTF-8 (no BOM)
            var text = File.ReadAllText(absPath, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

            // Create your custom asset object
            var asset = ScriptableObject.CreateInstance<ScribanTemplate>();
            asset.name = Path.GetFileNameWithoutExtension(ctx.assetPath);
            asset.SetText(text);

            // Register as the main imported object
            ctx.AddObjectToAsset("ScribanTemplate", asset);
            ctx.SetMainObject(asset);
        }
    }
}
#endif
