using UnityEngine;

public class BuilderBlockCell : MonoBehaviour
{
    public Vector2Int GetGridOffset(float cellSize)
    {
        float safe = Mathf.Max(0.01f, cellSize);
        return new Vector2Int(
            Mathf.RoundToInt(transform.localPosition.x / safe),
            Mathf.RoundToInt(transform.localPosition.y / safe));
    }

    public void SetGridOffset(Vector2Int offset, float cellSize)
    {
        transform.localPosition = new Vector3(offset.x * cellSize, offset.y * cellSize, 0f);
    }
}
