using System.Collections.Generic;
using UnityEngine;

public class BoardView : MonoBehaviour
{
    [SerializeField] private GameObject _cellPrefab;
    [SerializeField] private GameObject _exitCellPrefab;
    [SerializeField] private GameObject _wallCellPrefab;
    [SerializeField] private ColorCatalog _colorCatalog;
    [SerializeField] private float _cellSize = 1f;

    public float CellSize => _cellSize;

    private readonly Dictionary<int, Transform> _blockRoots = new Dictionary<int, Transform>();

    public void Render(BoardState board)
    {
        Clear();

        if (board == null)
            return;

        SpawnBorder(board);
        SpawnBlocks(board.Blocks);
    }

    public void ApplyMove(MoveResult result)
    {
        if (!result.IsValid)
            return;

        if (!_blockRoots.TryGetValue(result.BlockId, out Transform blockRoot))
            return;

        if (result.ExitedBoard)
        {
            Destroy(blockRoot.gameObject);
            _blockRoots.Remove(result.BlockId);
        }
        else
        {
            blockRoot.localPosition = GridToLocal(result.ToX, result.ToY);
        }
    }

    public void Clear()
    {
        _blockRoots.Clear();

        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Destroy(transform.GetChild(i).gameObject);
        }
    }

    public Vector2Int WorldToGrid(Vector2 worldPos)
    {
        Vector3 local = transform.InverseTransformPoint(worldPos);
        return new Vector2Int(
            Mathf.RoundToInt(local.x / _cellSize),
            Mathf.RoundToInt(local.y / _cellSize));
    }

    public void SetBlockVisualOffset(int blockId, int gridX, int gridY, Vector2 worldOffset)
    {
        if (_blockRoots.TryGetValue(blockId, out Transform blockRoot))
            blockRoot.localPosition = GridToLocal(gridX, gridY) + transform.InverseTransformVector(worldOffset);
    }

    public Bounds GetWorldBounds(BoardState board)
    {
        if (board == null)
            return new Bounds(transform.position, Vector3.zero);

        Vector3 localCenter = new Vector3(
            (board.Width - 1) * 0.5f * _cellSize,
            (board.Height - 1) * 0.5f * _cellSize,
            0f);
        Vector3 worldCenter = transform.TransformPoint(localCenter);

        Vector3 lossyScale = transform.lossyScale;
        Vector3 worldSize = new Vector3(
            (board.Width + 2) * _cellSize * Mathf.Abs(lossyScale.x),
            (board.Height + 2) * _cellSize * Mathf.Abs(lossyScale.y),
            0f);

        return new Bounds(worldCenter, worldSize);
    }

    private void SpawnBorder(BoardState board)
    {
        for (int y = -1; y <= board.Height; y++)
        {
            for (int x = -1; x <= board.Width; x++)
            {
                bool isBorder = x == -1 || x == board.Width || y == -1 || y == board.Height;
                if (!isBorder)
                    continue;

                ExitData exit = FindExitAtBorderCell(board, x, y);
                if (exit != null)
                {
                    GameObject exitPrefab = _exitCellPrefab != null ? _exitCellPrefab : _cellPrefab;
                    SpawnCell(exitPrefab, transform, GridToLocal(x, y), GetUnityColor(exit.Color), 0, $"Exit_{exit.Id}_{x}_{y}");
                }
                else
                {
                    Color? wallTint = _colorCatalog != null ? _colorCatalog.WallColor : (Color?)null;
                    SpawnCell(_wallCellPrefab, transform, GridToLocal(x, y), wallTint, 0, $"Wall_{x}_{y}");
                }
            }
        }
    }

    private void SpawnBlocks(IReadOnlyList<BlockData> blocks)
    {
        for (int i = 0; i < blocks.Count; i++)
        {
            BlockData block = blocks[i];
            var blockRoot = new GameObject($"Block_{block.Id}").transform;
            blockRoot.SetParent(transform, false);
            blockRoot.localPosition = GridToLocal(block.X, block.Y);

            Color color = GetUnityColor(block.Color);
            for (int c = 0; c < block.Cells.Count; c++)
            {
                CellData cell = block.Cells[c];
                SpawnCell(_cellPrefab, blockRoot, GridToLocal(cell.X, cell.Y), color, 1, $"Cell_{c}");
            }

            _blockRoots[block.Id] = blockRoot;
        }
    }

    private void SpawnCell(GameObject prefab, Transform parent, Vector3 localPos, Color? tint, int sortingOrder, string name)
    {
        if (prefab == null)
            return;

        GameObject obj = Instantiate(prefab, parent);
        obj.name = name;
        obj.transform.localPosition = localPos;

        SpriteRenderer sr = obj.GetComponentInChildren<SpriteRenderer>();
        if (sr != null)
        {
            if (tint.HasValue)
                sr.color = tint.Value;
            sr.sortingOrder = sortingOrder;
        }
    }

    private ExitData FindExitAtBorderCell(BoardState board, int x, int y)
    {
        bool isCorner = (x == -1 || x == board.Width) && (y == -1 || y == board.Height);
        if (isCorner)
            return null;

        GridEdge edge;
        int pos;

        if (y == board.Height) { edge = GridEdge.Top; pos = x; }
        else if (y == -1) { edge = GridEdge.Bottom; pos = x; }
        else if (x == -1) { edge = GridEdge.Left; pos = y; }
        else { edge = GridEdge.Right; pos = y; }

        for (int i = 0; i < board.Exits.Count; i++)
        {
            ExitData exit = board.Exits[i];
            if (exit.Edge == edge && pos >= exit.Position && pos <= exit.EndPosition)
                return exit;
        }

        return null;
    }

    private Vector3 GridToLocal(int x, int y)
    {
        return new Vector3(x * _cellSize, y * _cellSize, 0f);
    }

    private Color GetUnityColor(BlockColor color)
    {
        return _colorCatalog != null ? _colorCatalog.GetColor(color) : Color.white;
    }
}
