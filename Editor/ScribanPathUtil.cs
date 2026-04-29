#if UNITY_EDITOR
using System.IO;
using UnityEngine;

namespace ScribanGen
{
    public static class ScribanPathUtil
    {
        public static string AssetPathToAbsolute(string assetPath)
        {
            // Application.dataPath = <project>/Assets
            var projectRoot = Path.GetDirectoryName(Application.dataPath)!;
            return Path.GetFullPath(Path.Combine(projectRoot, assetPath));
        }
    }
}
#endif
