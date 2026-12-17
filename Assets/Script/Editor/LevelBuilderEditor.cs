using System;
using System.IO;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(LevelBuilder))]
public class LevelBuilderEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var builder = (LevelBuilder)target;

        if (!builder.HasTimeLimit)
            EditorGUILayout.HelpBox("No time limit (Time Limit Seconds <= 0).", MessageType.Info);

        if (!builder.ValidateExits(out string exitError))
            EditorGUILayout.HelpBox(exitError, MessageType.Error);

        if (!builder.ValidateBlocks(out string blockError))
            EditorGUILayout.HelpBox(blockError, MessageType.Error);

        EditorGUILayout.Space(8);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Add Block"))
        {
            Undo.RegisterFullObjectHierarchyUndo(builder.gameObject, "Add Block");
            Selection.activeGameObject = builder.AddBlock().gameObject;
        }
        if (GUILayout.Button("Add Exit"))
        {
            Undo.RegisterFullObjectHierarchyUndo(builder.gameObject, "Add Exit");
            Selection.activeGameObject = builder.AddExit().gameObject;
        }
        if (GUILayout.Button("Clear"))
        {
            Undo.RegisterFullObjectHierarchyUndo(builder.gameObject, "Clear Builder");
            builder.ClearChildren();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("New Level"))
            SaveAsNew(builder, true);

        using (new EditorGUI.DisabledScope(builder.CurrentLevelJson == null))
        {
            if (GUILayout.Button("Load"))
                RunAction(() =>
                {
                    Undo.RegisterFullObjectHierarchyUndo(builder.gameObject, "Load Level");
                    builder.ImportFromJson(builder.CurrentLevelJson.text);
                    EditorUtility.SetDirty(builder);
                }, "Load Failed");
        }

        if (GUILayout.Button("Import Level"))
            ImportFromFile(builder);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Export New"))
            SaveAsNew(builder, false);

        using (new EditorGUI.DisabledScope(builder.CurrentLevelJson == null))
        {
            if (GUILayout.Button("Save"))
            {
                string path = AssetDatabase.GetAssetPath(builder.CurrentLevelJson);
                if (!string.IsNullOrEmpty(path))
                    RunAction(() => WriteJsonAsset(builder, path), "Save Failed");
            }
        }
        EditorGUILayout.EndHorizontal();
    }

    private static void SaveAsNew(LevelBuilder builder, bool clearFirst)
    {
        string fallbackName = string.IsNullOrWhiteSpace(builder.LevelName)
            ? "Level"
            : $"Level_{builder.LevelName.Trim()}";
        string defaultName = !clearFirst && builder.CurrentLevelJson != null
            ? builder.CurrentLevelJson.name
            : fallbackName;

        string assetPath = EditorUtility.SaveFilePanelInProject(
            clearFirst ? "New Level JSON" : "Export New Level JSON",
            defaultName,
            "json",
            "Choose JSON file path",
            "Assets/Resources");

        if (string.IsNullOrEmpty(assetPath))
            return;

        RunAction(() =>
        {
            if (clearFirst)
            {
                Undo.RegisterFullObjectHierarchyUndo(builder.gameObject, "New Level");
                builder.ClearChildren();
            }
            WriteJsonAsset(builder, assetPath);
        }, clearFirst ? "New Level Failed" : "Export Failed");
    }

    private static void ImportFromFile(LevelBuilder builder)
    {
        string path = EditorUtility.OpenFilePanel("Import Level JSON", "Assets/Resources", "json");
        if (string.IsNullOrEmpty(path))
            return;

        RunAction(() =>
        {
            Undo.RegisterFullObjectHierarchyUndo(builder.gameObject, "Import Level");
            builder.ImportFromJson(File.ReadAllText(path));

            string projectPath = ToProjectRelativePath(path);
            builder.CurrentLevelJson = string.IsNullOrEmpty(projectPath)
                ? null
                : AssetDatabase.LoadAssetAtPath<TextAsset>(projectPath);

            EditorUtility.SetDirty(builder);
        }, "Import Failed");
    }

    private static void WriteJsonAsset(LevelBuilder builder, string assetPath)
    {
        string json = builder.ExportToJson(true);
        string fullPath = Path.GetFullPath(assetPath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
        File.WriteAllText(fullPath, json + "\n");

        AssetDatabase.Refresh();
        builder.CurrentLevelJson = AssetDatabase.LoadAssetAtPath<TextAsset>(assetPath);
        EditorUtility.SetDirty(builder);
    }

    private static string ToProjectRelativePath(string fullPath)
    {
        string file = Path.GetFullPath(fullPath).Replace('\\', '/');
        string assets = Path.GetFullPath(Application.dataPath).Replace('\\', '/');
        return file.StartsWith(assets, StringComparison.OrdinalIgnoreCase)
            ? "Assets" + file.Substring(assets.Length)
            : null;
    }

    private static void RunAction(Action action, string errorTitle)
    {
        try
        {
            action();
            SceneView.RepaintAll();
        }
        catch (Exception ex)
        {
            EditorUtility.DisplayDialog(errorTitle, ex.Message, "OK");
        }
    }
}
