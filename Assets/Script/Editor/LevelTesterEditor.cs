using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(LevelTester))]
public class LevelTesterEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        DrawPropertiesExcluding(serializedObject, "_useTimer");

        SerializedProperty useTimerProp = serializedObject.FindProperty("_useTimer");
        var tester = (LevelTester)target;

        EditorGUILayout.Space(6);
        EditorGUI.BeginChangeCheck();
        bool newUseTimer = EditorGUILayout.Toggle("Use Timer", useTimerProp.boolValue);
        if (EditorGUI.EndChangeCheck())
        {
            useTimerProp.boolValue = newUseTimer;
            serializedObject.ApplyModifiedProperties();

            if (Application.isPlaying)
                tester.SetUseTimer(newUseTimer);
        }
        else
        {
            serializedObject.ApplyModifiedProperties();
        }

        EditorGUILayout.Space(4);
        using (new EditorGUI.DisabledScope(!Application.isPlaying))
        {
            if (GUILayout.Button("Restart Test"))
                tester.StartTest();
        }
    }
}
