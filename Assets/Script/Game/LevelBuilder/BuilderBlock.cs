using System.Collections.Generic;
using UnityEngine;

public enum BuilderBlockShape
{
    OneByOne,
    TwoByOne,
    OneByTwo,
    TwoByTwo,
    LShape,
    TShape,
    Cross
}

public class BuilderBlock : MonoBehaviour
{
    public int BlockId = 1;
    public BlockColor Color = BlockColor.Red;
    public List<int> KeyBlockIds = new List<int>();
    public List<Vector2Int> Cells = new List<Vector2Int> { Vector2Int.zero };

    private void OnValidate()
    {
        if (KeyBlockIds == null)
            KeyBlockIds = new List<int>();
        for (int i = 0; i < KeyBlockIds.Count; i++)
            KeyBlockIds[i] = Mathf.Max(0, KeyBlockIds[i]);

        if (Cells == null || Cells.Count == 0)
            Cells = new List<Vector2Int> { Vector2Int.zero };

#if UNITY_EDITOR
        LevelBuilder builder = GetComponentInParent<LevelBuilder>();
        if (builder != null)
            builder.ScheduleRefreshVisuals();
#endif
    }

    public Vector2Int GetGridPosition(float cellSize)
    {
        float safe = Mathf.Max(0.01f, cellSize);
        return new Vector2Int(
            Mathf.RoundToInt(transform.localPosition.x / safe),
            Mathf.RoundToInt(transform.localPosition.y / safe));
    }

    public void SetGridPosition(int x, int y, float cellSize)
    {
        transform.localPosition = new Vector3(x * cellSize, y * cellSize, 0f);
    }

    public List<Vector2Int> GetLiveCellOffsets(float cellSize)
    {
        var offsets = new List<Vector2Int>(transform.childCount);
        for (int i = 0; i < transform.childCount; i++)
        {
            BuilderBlockCell childCell = transform.GetChild(i).GetComponent<BuilderBlockCell>();
            if (childCell != null)
                offsets.Add(childCell.GetGridOffset(cellSize));
        }

        return offsets.Count > 0 ? offsets : Cells;
    }

    public void SyncCellsFromChildren(float cellSize)
    {
        var synced = new List<Vector2Int>(transform.childCount);
        for (int i = 0; i < transform.childCount; i++)
        {
            BuilderBlockCell childCell = transform.GetChild(i).GetComponent<BuilderBlockCell>();
            if (childCell == null)
                continue;

            Vector2Int offset = childCell.GetGridOffset(cellSize);
            if (!synced.Contains(offset))
                synced.Add(offset);
        }

        if (synced.Count > 0)
            Cells = synced;
    }

    public bool TryAddAdjacentCell(float cellSize)
    {
        LevelBuilder builder = GetComponentInParent<LevelBuilder>();
        Vector2Int origin = GetGridPosition(cellSize);
        Vector2Int[] dirs = { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };

        float sumX = 0f;
        float sumY = 0f;
        for (int i = 0; i < Cells.Count; i++)
        {
            sumX += Cells[i].x;
            sumY += Cells[i].y;
        }
        Vector2 center = Cells.Count > 0 ? new Vector2(sumX / Cells.Count, sumY / Cells.Count) : Vector2.zero;

        bool found = false;
        Vector2Int best = default;
        float bestDistSq = float.MaxValue;

        for (int i = 0; i < Cells.Count; i++)
        {
            for (int d = 0; d < dirs.Length; d++)
            {
                Vector2Int candidate = Cells[i] + dirs[d];
                if (Cells.Contains(candidate))
                    continue;

                Vector2Int worldCell = origin + candidate;
                if (builder != null && (!builder.IsInsideGrid(worldCell) || builder.IsWorldCellOccupied(worldCell, this)))
                    continue;

                float distSq = (candidate - center).sqrMagnitude;
                if (distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    best = candidate;
                    found = true;
                }
            }
        }

        if (!found)
            return false;

        Cells.Add(best);
        return true;
    }

    public bool TryRemoveLastCell()
    {
        if (Cells.Count <= 1)
            return false;

        Cells.RemoveAt(Cells.Count - 1);
        return true;
    }

    public void NormalizeCells()
    {
        if (Cells == null || Cells.Count == 0)
        {
            Cells = new List<Vector2Int> { Vector2Int.zero };
            return;
        }

        int minX = int.MaxValue;
        int minY = int.MaxValue;
        var unique = new List<Vector2Int>(Cells.Count);

        for (int i = 0; i < Cells.Count; i++)
        {
            Vector2Int c = Cells[i];
            if (!unique.Contains(c)) unique.Add(c);
            if (c.x < minX) minX = c.x;
            if (c.y < minY) minY = c.y;
        }

        Cells.Clear();
        for (int i = 0; i < unique.Count; i++)
            Cells.Add(new Vector2Int(unique[i].x - minX, unique[i].y - minY));
    }

    public void RotateClockwise()
    {
        if (Cells == null || Cells.Count == 0)
            return;

        for (int i = 0; i < Cells.Count; i++)
            Cells[i] = new Vector2Int(Cells[i].y, -Cells[i].x);

        NormalizeCells();
    }

    public void SetShape(BuilderBlockShape shape)
    {
        Cells = shape switch
        {
            BuilderBlockShape.OneByOne => new List<Vector2Int> { new Vector2Int(0, 0) },
            BuilderBlockShape.TwoByOne => new List<Vector2Int> { new Vector2Int(0, 0), new Vector2Int(1, 0) },
            BuilderBlockShape.OneByTwo => new List<Vector2Int> { new Vector2Int(0, 0), new Vector2Int(0, 1) },
            BuilderBlockShape.TwoByTwo => new List<Vector2Int>
            {
                new Vector2Int(0, 0), new Vector2Int(1, 0),
                new Vector2Int(0, 1), new Vector2Int(1, 1)
            },
            BuilderBlockShape.LShape => new List<Vector2Int>
            {
                new Vector2Int(0, 0), new Vector2Int(0, 1), new Vector2Int(1, 0)
            },
            BuilderBlockShape.TShape => new List<Vector2Int>
            {
                new Vector2Int(0, 1), new Vector2Int(1, 1), new Vector2Int(2, 1),
                new Vector2Int(1, 0)
            },
            BuilderBlockShape.Cross => new List<Vector2Int>
            {
                new Vector2Int(1, 0),
                new Vector2Int(0, 1), new Vector2Int(1, 1), new Vector2Int(2, 1),
                new Vector2Int(1, 2)
            },
            _ => new List<Vector2Int> { Vector2Int.zero }
        };
    }

    public List<int> GetValidKeyBlockIds(bool includeSelf = false)
    {
        var result = new List<int>();
        if (KeyBlockIds == null)
            return result;

        for (int i = 0; i < KeyBlockIds.Count; i++)
        {
            int keyId = KeyBlockIds[i];
            if (keyId <= 0 || (!includeSelf && keyId == BlockId) || result.Contains(keyId))
                continue;

            result.Add(keyId);
        }

        return result;
    }

    public BlockData ToBlockData(float cellSize)
    {
        SyncCellsFromChildren(cellSize);

        int minX = int.MaxValue;
        int minY = int.MaxValue;
        for (int i = 0; i < Cells.Count; i++)
        {
            if (Cells[i].x < minX) minX = Cells[i].x;
            if (Cells[i].y < minY) minY = Cells[i].y;
        }

        if (minX == int.MaxValue)
        {
            minX = 0;
            minY = 0;
        }

        Vector2Int pos = GetGridPosition(cellSize);
        var cellDataList = new List<CellData>(Cells.Count);
        for (int i = 0; i < Cells.Count; i++)
            cellDataList.Add(new CellData(Cells[i].x - minX, Cells[i].y - minY));

        return new BlockData(BlockId, Color, pos.x + minX, pos.y + minY, cellDataList, GetValidKeyBlockIds(includeSelf: true));
    }
}
