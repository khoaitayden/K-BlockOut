using System.Collections.Generic;
using UnityEngine;

public class BoardView : MonoBehaviour
{
    [SerializeField] private GameObject _cellPrefab;
    [SerializeField] private GameObject _wallCellPrefab;
    [SerializeField] private ColorCatalog _colorCatalog;
    [SerializeField] private float _cellSize = 1f;

    private readonly Dictionary<int, Transform> _blockRoots = new Dictionary<int, Transform>();

    public void Render(BoardState board)
    {
        Clear();

        if (board == null)
            return;

        SpawnBorder(board);
        SpawnBlocks(board.Blocks);
        CenterCamera(board.Width, board.Height);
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
                    SpawnCell(_cellPrefab, transform, GridToLocal(x, y), GetUnityColor(exit.Color), 0, $"Exit_{exit.Id}_{x}_{y}");
                }
                else
                {
                    SpawnCell(_wallCellPrefab, transform, GridToLocal(x, y), null, 0, $"Wall_{x}_{y}");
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

    private void CenterCamera(int width, int height)
    {
        Camera cam = Camera.main;
        if (cam == null || !cam.orthographic)
            return;

        Vector3 localCenter = new Vector3((width - 1) * 0.5f * _cellSize, (height - 1) * 0.5f * _cellSize, 0f);
        Vector3 worldCenter = transform.TransformPoint(localCenter);
        cam.transform.position = new Vector3(worldCenter.x, worldCenter.y, cam.transform.position.z);

        float verticalSize = (height + 2) * _cellSize * 0.5f + 0.5f;
        float horizontalSize = ((width + 2) * _cellSize * 0.5f + 0.5f) / Mathf.Max(cam.aspect, 0.01f);
        cam.orthographicSize = Mathf.Max(verticalSize, horizontalSize);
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
