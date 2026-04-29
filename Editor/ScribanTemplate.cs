using UnityEngine;

namespace ScribanGen
{
    /// <summary>
    /// Imported asset type for .sbn (or whatever extension you choose).
    /// Stores the template text and optional metadata.
    /// </summary>
    public class ScribanTemplate : ScriptableObject
    {
        [TextArea(10, 80)]
        [SerializeField] private string templateText;

        public string TemplateText => templateText;

        // Called by the importer
        internal void SetText(string text) => templateText = text;
    }
}
