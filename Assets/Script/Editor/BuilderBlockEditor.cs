using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(BuilderBlock))]
public class BuilderBlockEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        var block = (BuilderBlock)target;
        LevelBuilder builder = block.GetComponentInParent<LevelBuilder>();
        float cellSize = builder != null ? builder.CellSize : 1f;

        if (builder != null)
        {
            System.Collections.Generic.List<int> validKeys = block.GetValidKeyBlockIds();
            if (validKeys.Count == 1)
                EditorGUILayout.HelpBox($"Locked until Key Block #{validKeys[0]} is dragged out.", MessageType.Info);
            else if (validKeys.Count > 1)
                EditorGUILayout.HelpBox($"Locked until all Key Blocks ({string.Join(", ", validKeys.ConvertAll(id => "#" + id))}) are dragged out.", MessageType.Info);

            var unlocksBlocks = new System.Collections.Generic.List<int>();
            foreach (BuilderBlock other in builder.GetComponentsInChildren<BuilderBlock>(false))
            {
                if (other != block && other.GetValidKeyBlockIds().Contains(block.BlockId))
                    unlocksBlocks.Add(other.BlockId);
            }
            if (unlocksBlocks.Count > 0)
                EditorGUILayout.HelpBox($"Acts as a Key for Block(s): {string.Join(", ", unlocksBlocks.ConvertAll(id => "#" + id))}.", MessageType.Info);

            if (!builder.ValidateBlocks(out string blockError))
                EditorGUILayout.HelpBox(blockError, MessageType.Error);
        }

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Edit Cells", EditorStyles.boldLabel);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("+ Cell"))
        {
            Undo.RecordObject(block, "Add Cell");
            if (block.TryAddAdjacentCell(cellSize))
            {
                EditorUtility.SetDirty(block);
                if (builder != null)
                    builder.RefreshVisuals();
                SceneView.RepaintAll();
            }
            else
            {
                Debug.LogWarning("No free adjacent cell found.");
            }
        }

        using (new EditorGUI.DisabledScope(block.Cells.Count <= 1))
        {
            if (GUILayout.Button("- Cell"))
            {
                Undo.RecordObject(block, "Remove Cell");
                if (block.TryRemoveLastCell())
                {
                    EditorUtility.SetDirty(block);
                    if (builder != null)
                        builder.RefreshVisuals();
                    SceneView.RepaintAll();
                }
            }
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("Shape Presets", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        DrawShapeButton(block, builder, "1x1", BuilderBlockShape.OneByOne);
        DrawShapeButton(block, builder, "2x1", BuilderBlockShape.TwoByOne);
        DrawShapeButton(block, builder, "1x2", BuilderBlockShape.OneByTwo);
        DrawShapeButton(block, builder, "2x2", BuilderBlockShape.TwoByTwo);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        DrawShapeButton(block, builder, "L", BuilderBlockShape.LShape);
        DrawShapeButton(block, builder, "T", BuilderBlockShape.TShape);
        DrawShapeButton(block, builder, "Cross", BuilderBlockShape.Cross);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(4);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Rotate 90° CW"))
        {
            Undo.RecordObject(block, "Rotate Builder Block");
            block.RotateClockwise();
            EditorUtility.SetDirty(block);
            if (builder != null)
                builder.RefreshVisuals();
            SceneView.RepaintAll();
        }

        if (GUILayout.Button("Normalize Cells"))
        {
            Undo.RecordObject(block, "Normalize Builder Block");
            block.NormalizeCells();
            EditorUtility.SetDirty(block);
            if (builder != null)
                builder.RefreshVisuals();
            SceneView.RepaintAll();
        }
        EditorGUILayout.EndHorizontal();
    }

    private static void DrawShapeButton(BuilderBlock block, LevelBuilder builder, string label, BuilderBlockShape shape)
    {
        if (GUILayout.Button(label))
        {
            Undo.RecordObject(block, $"Set Shape {label}");
            block.SetShape(shape);
            EditorUtility.SetDirty(block);
            if (builder != null)
                builder.RefreshVisuals();
            SceneView.RepaintAll();
        }
    }
}

[InitializeOnLoad]
public static class LevelBuilderSceneSnapper
{
    private static Transform _dragTarget;
    private static Vector3 _dragStartLocalPos;
    private static GridEdge _dragStartExitEdge;
    private static int _dragStartExitPos;

    static LevelBuilderSceneSnapper()
    {
        SceneView.duringSceneGui += OnSceneGUI;
    }

    private static void OnSceneGUI(SceneView sceneView)
    {
        if (Application.isPlaying)
            return;

        if (GUIUtility.hotControl != 0)
        {
            if (_dragTarget == null && Selection.activeTransform != null)
                BeginDrag(Selection.activeTransform);
            return;
        }

        if (_dragTarget != null)
        {
            FinishDrag(_dragTarget, _dragStartLocalPos);
            _dragTarget = null;
        }
    }

    private static void BeginDrag(Transform active)
    {
        LevelBuilder builder = active.GetComponentInParent<LevelBuilder>();
        if (builder == null)
            return;

        BuilderExit exit = active.GetComponent<BuilderExit>();
        if (exit != null)
        {
            _dragTarget = active;
            _dragStartLocalPos = active.localPosition;
            _dragStartExitEdge = exit.Edge;
            _dragStartExitPos = exit.Position;
            return;
        }

        if (active.GetComponent<BuilderBlock>() != null || active.GetComponent<BuilderBlockCell>() != null)
        {
            _dragTarget = active;
            _dragStartLocalPos = SnapLocalPos(active.localPosition, builder.CellSize);
        }
    }

    private static void FinishDrag(Transform target, Vector3 startLocalPos)
    {
        LevelBuilder builder = target.GetComponentInParent<LevelBuilder>();
        if (builder == null)
            return;

        BuilderExit exit = target.GetComponent<BuilderExit>();
        if (exit != null)
        {
            Undo.RecordObject(target, "Move Exit");
            Undo.RecordObject(exit, "Move Exit");

            if (!builder.TrySnapExitToPosition(exit, target.localPosition))
            {
                exit.Edge = _dragStartExitEdge;
                exit.Position = _dragStartExitPos;
                target.localPosition = startLocalPos;
                builder.RefreshVisuals();
            }

            EditorUtility.SetDirty(exit);
            return;
        }

        float cellSize = builder.CellSize;
        Vector3 snapped = SnapLocalPos(target.localPosition, cellSize);

        BuilderBlock movedBlock = target.GetComponent<BuilderBlock>();
        if (movedBlock != null)
        {
            Vector2Int origin = new Vector2Int(
                Mathf.RoundToInt(snapped.x / cellSize),
                Mathf.RoundToInt(snapped.y / cellSize));

            Undo.RecordObject(target, "Move Block");
            target.localPosition = builder.CanPlaceBlock(movedBlock, origin) ? snapped : startLocalPos;
            EditorUtility.SetDirty(movedBlock);
            return;
        }

        BuilderBlockCell cell = target.GetComponent<BuilderBlockCell>();
        if (cell != null)
        {
            BuilderBlock block = cell.transform.parent != null ? cell.transform.parent.GetComponent<BuilderBlock>() : null;
            if (block == null)
                return;

            Vector2Int offset = new Vector2Int(
                Mathf.RoundToInt(snapped.x / cellSize),
                Mathf.RoundToInt(snapped.y / cellSize));

            Undo.RecordObject(target, "Move Block Cell");
            Undo.RecordObject(block, "Move Block Cell");

            if (builder.CanPlaceCell(block, cell, offset))
            {
                target.localPosition = snapped;
                block.SyncCellsFromChildren(cellSize);
            }
            else
            {
                target.localPosition = startLocalPos;
            }

            EditorUtility.SetDirty(block);
        }
    }

    private static Vector3 SnapLocalPos(Vector3 localPos, float cellSize)
    {
        float safe = Mathf.Max(0.01f, cellSize);
        return new Vector3(
            Mathf.RoundToInt(localPos.x / safe) * safe,
            Mathf.RoundToInt(localPos.y / safe) * safe,
            0f);
    }
}
