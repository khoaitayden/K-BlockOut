using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(LevelTester))]
public class LevelTesterEditor : Editor
{
    private SerializedProperty _useTimerProp;
    private SerializedProperty _stepDurationProp;

    private void OnEnable()
    {
        _useTimerProp = serializedObject.FindProperty("_useTimer");
        _stepDurationProp = serializedObject.FindProperty("_stepDuration");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        DrawPropertiesExcluding(serializedObject, "_useTimer", "_stepDuration");

        var tester = (LevelTester)target;

        EditorGUILayout.Space(6);
        EditorGUI.BeginChangeCheck();
        bool newUseTimer = EditorGUILayout.Toggle("Use Timer", _useTimerProp.boolValue);
        if (EditorGUI.EndChangeCheck())
        {
            _useTimerProp.boolValue = newUseTimer;
            serializedObject.ApplyModifiedProperties();

            if (Application.isPlaying)
                tester.SetUseTimer(newUseTimer);
        }
        else
        {
            serializedObject.ApplyModifiedProperties();
        }

        EditorGUILayout.Space(8);
        EditorGUILayout.BeginVertical("box");
        EditorGUILayout.LabelField("Level Tester Runner", EditorStyles.boldLabel);

        serializedObject.Update();
        EditorGUI.BeginChangeCheck();
        float newStepDuration = Mathf.Max(0.01f, EditorGUILayout.FloatField("Step Duration (s)", _stepDurationProp.floatValue));
        if (EditorGUI.EndChangeCheck())
        {
            _stepDurationProp.floatValue = newStepDuration;
            serializedObject.ApplyModifiedProperties();
            tester.StepDuration = newStepDuration;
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

            EditorGUILayout.Space(4);

            string stepProgress = tester.HasSolution
                ? $"Step {tester.CurrentStepIndex} / {tester.TotalSteps}"
                : "Step 0 / 0";
            EditorGUILayout.LabelField("Status", tester.RunnerStatus);
            EditorGUILayout.LabelField("Progress", stepProgress);

            EditorGUILayout.Space(4);
            using (new EditorGUI.DisabledScope(tester.IsSolving))
            {
                if (GUILayout.Button(tester.IsSolving ? "Solving..." : "Find Shortest Solution"))
                    tester.SolveShortestPath();
            }

            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(tester.IsSolving || !tester.HasSolution || tester.CurrentStepIndex <= 0))
            {
                if (GUILayout.Button("Back"))
                    tester.StepBack();
            }

            using (new EditorGUI.DisabledScope(tester.IsSolving || (tester.HasSolution && tester.TotalSteps == 0)))
            {
                string playLabel = tester.IsPlaying ? "Pause" : "Play";
                if (GUILayout.Button(playLabel))
                    tester.TogglePlay();
            }

            using (new EditorGUI.DisabledScope(tester.IsSolving || (tester.HasSolution && tester.CurrentStepIndex >= tester.TotalSteps)))
            {
                if (GUILayout.Button("Forward"))
                    tester.StepForward();
            }
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndVertical();

        if (Application.isPlaying && (tester.IsSolving || tester.IsPlaying))
            Repaint();
    }
}
