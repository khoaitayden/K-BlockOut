using UnityEngine;

[SelectionBase]
public class BuilderExit : MonoBehaviour
{
    public int ExitId = 1;
    public GridEdge Edge = GridEdge.Bottom;
    public BlockColor Color = BlockColor.Red;
    public int Position = 0;
    public int Size = 1;

    private void OnValidate()
    {
        if (Size < 1) Size = 1;
        if (Position < 0) Position = 0;

#if UNITY_EDITOR
        LevelBuilder builder = GetComponentInParent<LevelBuilder>();
        if (builder != null)
            builder.ScheduleRefreshVisuals();
#endif
    }

    public void SyncTransformToBoard(int width, int height, float cellSize)
    {
        float mid = Position + (Size - 1) * 0.5f;
        Vector3 target = Edge switch
        {
            GridEdge.Top => new Vector3(mid * cellSize, height * cellSize, 0f),
            GridEdge.Bottom => new Vector3(mid * cellSize, -1f * cellSize, 0f),
            GridEdge.Left => new Vector3(-1f * cellSize, mid * cellSize, 0f),
            GridEdge.Right => new Vector3(width * cellSize, mid * cellSize, 0f),
            _ => Vector3.zero
        };

        if ((transform.localPosition - target).sqrMagnitude > 0.00001f)
            transform.localPosition = target;
    }

    public ExitData ToExitData()
    {
        return new ExitData(ExitId, Edge, Color, Position, Size);
    }
}
