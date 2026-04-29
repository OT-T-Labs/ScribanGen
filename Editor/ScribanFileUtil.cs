#if UNITY_EDITOR
using System.IO;
using System.Text;

namespace ScribanGen
{
    public static class ScribanFileUtil
    {
        public static bool WriteTextIfChanged(string absolutePath, string text, bool onlyIfChanged)
        {
            var bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(text);

            if (onlyIfChanged && File.Exists(absolutePath))
            {
                var existing = File.ReadAllBytes(absolutePath);
                if (ByteArrayEqual(existing, bytes))
                    return false;
            }

            File.WriteAllBytes(absolutePath, bytes);
            return true;
        }

        private static bool ByteArrayEqual(byte[] a, byte[] b)
        {
            if (a == b) return true;
            if (a == null || b == null) return false;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i]) return false;
            return true;
        }
    }
}
#endif
