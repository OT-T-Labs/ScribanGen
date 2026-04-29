#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace ScribanGen
{
    [CustomEditor(typeof(ScribanTemplate))]
    public class ScribanTemplateEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            var t = (ScribanTemplate)target;

            EditorGUILayout.LabelField("Scriban Template", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "This asset is imported from a .sbn file. It will be overwritten on reimport.\n" +
                "Edit the .sbn file directly (or enable 'Open' and edit in your editor).",
                MessageType.Info);

            EditorGUILayout.Space();

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.TextArea(t.TemplateText, GUILayout.MinHeight(200));
            }

            EditorGUILayout.Space();
            if (GUILayout.Button("Open Source File"))
            {
                var path = AssetDatabase.GetAssetPath(t);
                // This is the .sbn file path
                EditorUtility.RevealInFinder(path);
            }
        }
    }
}
#endif
