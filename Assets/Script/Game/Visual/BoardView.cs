using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class BoardView : MonoBehaviour
{
    [SerializeField] private GameObject _cellPrefab;
    [SerializeField] private GameObject _exitCellPrefab;
    [SerializeField] private GameObject _wallCellPrefab;
    [SerializeField] private GameObject _backgroundCellPrefab;
    [SerializeField] private ColorCatalog _colorCatalog;
    [SerializeField] private float _cellSize = 1f;
    [SerializeField] private float _blockOutlineThickness = 0.06f;
    [SerializeField] private float _boardOutlineThickness = 0.08f;
    [SerializeField] private float _wallInlineThickness = 0.06f;

    [Header("Ghost Exit Next Pulse")]
    [SerializeField] private float _ghostNextPulseSpeed = 3f;
    [SerializeField] private float _ghostNextPulseScale = 0.08f;
    [SerializeField] private float _ghostNextPulseAlpha = 0.2f;
    [SerializeField, Range(0f, 1f)] private float _ghostOverlapPeakAlpha = 0.85f;

    [Header("Key & Lock")]
    [SerializeField] private Sprite _keyIconSprite;
    [SerializeField] private Sprite _lockIconSprite;
    [SerializeField] private float _keyLockIconScale = 0.65f;

    public float CellSize => _cellSize;

    private static readonly Vector2Int[] CardinalDirs =
    {
        Vector2Int.up,
        Vector2Int.down,
        Vector2Int.left,
        Vector2Int.right
    };

    private struct PulseTarget
    {
        public Transform Transform;
        public Vector3 BaseScale;
        public SpriteRenderer Renderer;
        public Color BaseColor;
        public bool OverlapsActiveExit;
    }

    private struct BlockIconEntry
    {
        public bool IsKey;
        public int KeyBlockId;
        public GameObject IconObject;
        public Vector3 CenterPos;
    }

    private readonly Dictionary<int, Transform> _blockRoots = new Dictionary<int, Transform>();
    private readonly Dictionary<int, List<BlockIconEntry>> _blockIcons = new Dictionary<int, List<BlockIconEntry>>();
    private readonly Dictionary<Vector2Int, GameObject> _wallCells = new Dictionary<Vector2Int, GameObject>();
    private readonly List<PulseTarget> _nextGhostPreviews = new List<PulseTarget>();
    private Dictionary<int, Color> _cachedKeyLockColors;
    private Transform _exitsRoot;
    private Transform _wallInlineRoot;

    private void Update()
    {
        UpdateGhostPreviewPulse();
    }

    private void UpdateGhostPreviewPulse()
    {
        if (_nextGhostPreviews.Count == 0)
            return;

        float sin = Mathf.Sin(Time.time * _ghostNextPulseSpeed);
        float t = 0.5f + 0.5f * sin;
        float overlapT = Mathf.Clamp01(sin);
        float scaleMult = 1f + _ghostNextPulseScale * t;

        for (int i = 0; i < _nextGhostPreviews.Count; i++)
        {
            PulseTarget target = _nextGhostPreviews[i];
            if (target.Transform == null)
                continue;

            target.Transform.localScale = target.BaseScale * scaleMult;
            if (target.Renderer == null)
                continue;

            Color c = target.BaseColor;
            if (target.OverlapsActiveExit)
                c.a = _ghostOverlapPeakAlpha * overlapT;
            else if (_ghostNextPulseAlpha != 0f)
                c.a = Mathf.Clamp01(target.BaseColor.a + _ghostNextPulseAlpha * t);

            target.Renderer.color = c;
        }
    }

    public void Render(BoardState board, bool randomizeKeyLockColors = true, bool reuseKeyLockColors = false)
    {
        Clear();

        if (board == null)
            return;

        SpawnBackground(board);
        SpawnBorder(board);
        DrawBoardOutline(board);
        SpawnBlocks(board, randomizeKeyLockColors, reuseKeyLockColors);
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
            _blockIcons.Remove(result.BlockId);
        }
        else
        {
            blockRoot.localPosition = GridToLocal(result.ToX, result.ToY);
        }
    }

    public void RefreshBlockStates(BoardState board)
    {
        if (board == null || _blockIcons.Count == 0)
            return;

        var emptyIconBlockIds = new List<int>();
        foreach (var pair in _blockIcons)
        {
            List<BlockIconEntry> entries = pair.Value;
            int prevCount = entries.Count;

            for (int i = entries.Count - 1; i >= 0; i--)
            {
                if (entries[i].IsKey || board.GetBlock(entries[i].KeyBlockId) != null)
                    continue;

                if (entries[i].IconObject != null)
                    Destroy(entries[i].IconObject);
                entries.RemoveAt(i);
            }

            if (entries.Count == 0)
            {
                emptyIconBlockIds.Add(pair.Key);
            }
            else if (entries.Count != prevCount)
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    BlockIconEntry entry = entries[i];
                    if (entry.IconObject == null)
                        continue;

                    GetLockIconSlot(i, entries.Count, _cellSize, _keyLockIconScale, out Vector3 slotOffset, out float iconSize);
                    entry.IconObject.transform.localPosition = entry.CenterPos + slotOffset;
                    ApplyCellSize(entry.IconObject.GetComponent<SpriteRenderer>(), new Vector2(iconSize, iconSize));
                }
            }
        }

        for (int i = 0; i < emptyIconBlockIds.Count; i++)
            _blockIcons.Remove(emptyIconBlockIds[i]);
    }

    public void Clear()
    {
        _blockRoots.Clear();
        _blockIcons.Clear();
        _wallCells.Clear();
        _nextGhostPreviews.Clear();
        _exitsRoot = null;
        _wallInlineRoot = null;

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

        float outlineExtent = (_cellPrefab != null || _wallCellPrefab != null)
            ? Mathf.Max(0f, _boardOutlineThickness) * 2f
            : 0f;
        Vector3 lossyScale = transform.lossyScale;
        Vector3 worldSize = new Vector3(
            ((board.Width + 2) * _cellSize + outlineExtent) * Mathf.Abs(lossyScale.x),
            ((board.Height + 2) * _cellSize + outlineExtent) * Mathf.Abs(lossyScale.y),
            0f);

        return new Bounds(worldCenter, worldSize);
    }

    private void SpawnBackground(BoardState board)
    {
        if (_backgroundCellPrefab == null)
            return;

        var backgroundRoot = new GameObject("Background").transform;
        backgroundRoot.SetParent(transform, false);

        for (int y = 0; y < board.Height; y++)
        {
            for (int x = 0; x < board.Width; x++)
            {
                Color tint = ColorCatalog.GetBoardCellColor(_colorCatalog, x, y);
                SpawnCell(_backgroundCellPrefab, backgroundRoot, GridToLocal(x, y), tint, -1, $"Bg_{x}_{y}");
            }
        }
    }

    private void SpawnBorder(BoardState board)
    {
        Color? wallTint = _colorCatalog != null ? _colorCatalog.WallColor : (Color?)null;

        for (int y = -1; y <= board.Height; y++)
        {
            for (int x = -1; x <= board.Width; x++)
            {
                bool isBorder = x == -1 || x == board.Width || y == -1 || y == board.Height;
                if (!isBorder)
                    continue;

                GameObject wall = SpawnCell(_wallCellPrefab, transform, GridToLocal(x, y), wallTint, 0, $"Wall_{x}_{y}");
                bool isCorner = (x == -1 || x == board.Width) && (y == -1 || y == board.Height);
                if (!isCorner && wall != null)
                    _wallCells[new Vector2Int(x, y)] = wall;
            }
        }

        _exitsRoot = new GameObject("Exits").transform;
        _exitsRoot.SetParent(transform, false);
        RefreshExits(board);
    }

    private void DrawBoardOutline(BoardState board)
    {
        float thickness = Mathf.Max(0f, _boardOutlineThickness);
        GameObject outlinePrefab = GetOutlinePrefab();
        if (thickness <= 0f || outlinePrefab == null || board.Width <= 0 || board.Height <= 0)
            return;

        Color outlineColor = GetBoardOutlineColor();

        float boardWidth = (board.Width + 2) * _cellSize;
        float boardHeight = (board.Height + 2) * _cellSize;
        float centerX = (board.Width - 1) * 0.5f * _cellSize;
        float centerY = (board.Height - 1) * 0.5f * _cellSize;
        float halfSpanX = boardWidth * 0.5f + thickness * 0.5f;
        float halfSpanY = boardHeight * 0.5f + thickness * 0.5f;

        var outlineRoot = new GameObject("BoardOutline").transform;
        outlineRoot.SetParent(transform, false);

        Vector2 horizontalSize = new Vector2(boardWidth + thickness * 2f, thickness);
        Vector2 verticalSize = new Vector2(thickness, boardHeight);

        SpawnCell(outlinePrefab, outlineRoot, new Vector3(centerX, centerY + halfSpanY, 0f), horizontalSize, outlineColor, 2, "BoardOutline_Top");
        SpawnCell(outlinePrefab, outlineRoot, new Vector3(centerX, centerY - halfSpanY, 0f), horizontalSize, outlineColor, 2, "BoardOutline_Bottom");
        SpawnCell(outlinePrefab, outlineRoot, new Vector3(centerX - halfSpanX, centerY, 0f), verticalSize, outlineColor, 2, "BoardOutline_Left");
        SpawnCell(outlinePrefab, outlineRoot, new Vector3(centerX + halfSpanX, centerY, 0f), verticalSize, outlineColor, 2, "BoardOutline_Right");
    }

    private void DrawWallInline(BoardState board)
    {
        if (_wallInlineRoot != null)
        {
            for (int i = _wallInlineRoot.childCount - 1; i >= 0; i--)
                Destroy(_wallInlineRoot.GetChild(i).gameObject);
        }

        float thickness = Mathf.Clamp(_wallInlineThickness, 0f, _cellSize * 0.45f);
        GameObject outlinePrefab = GetOutlinePrefab();
        if (thickness <= 0f || outlinePrefab == null || board.Width <= 0 || board.Height <= 0)
            return;

        if (_wallInlineRoot == null)
        {
            _wallInlineRoot = new GameObject("WallInline").transform;
            _wallInlineRoot.SetParent(transform, false);
        }

        var occupiedWalls = new HashSet<Vector2Int>();
        for (int y = -1; y <= board.Height; y++)
        {
            for (int x = -1; x <= board.Width; x++)
            {
                bool isBorder = x == -1 || x == board.Width || y == -1 || y == board.Height;
                if (!isBorder)
                    continue;

                var pos = new Vector2Int(x, y);
                if (_wallCells.TryGetValue(pos, out GameObject wall))
                {
                    if (wall != null && wall.activeSelf)
                        occupiedWalls.Add(pos);
                }
                else
                {
                    occupiedWalls.Add(pos);
                }
            }
        }

        Color inlineColor = GetBoardOutlineColor();
        float edgeOffset = (_cellSize - thickness) * 0.5f;

        foreach (Vector2Int cell in occupiedWalls)
        {
            Vector3 center = GridToLocal(cell.x, cell.y);

            for (int d = 0; d < CardinalDirs.Length; d++)
            {
                Vector2Int dir = CardinalDirs[d];
                Vector2Int neighbor = cell + dir;

                if (neighbor.x < -1 || neighbor.x > board.Width || neighbor.y < -1 || neighbor.y > board.Height)
                    continue;

                if (occupiedWalls.Contains(neighbor))
                    continue;

                Vector2 size = dir.x == 0 ? new Vector2(_cellSize, thickness) : new Vector2(thickness, _cellSize);
                Vector3 offset = new Vector3(dir.x * edgeOffset, dir.y * edgeOffset, 0f);
                SpawnCell(outlinePrefab, _wallInlineRoot, center + offset, size, inlineColor, 2, $"WallInline_{cell.x}_{cell.y}_{d}");
            }

            for (int cy = -1; cy <= 1; cy += 2)
            {
                for (int cx = -1; cx <= 1; cx += 2)
                {
                    Vector2Int diag = new Vector2Int(cell.x + cx, cell.y + cy);
                    if (diag.x < 0 || diag.x >= board.Width || diag.y < 0 || diag.y >= board.Height)
                        continue;

                    if (occupiedWalls.Contains(new Vector2Int(cell.x + cx, cell.y)) &&
                        occupiedWalls.Contains(new Vector2Int(cell.x, cell.y + cy)) &&
                        !occupiedWalls.Contains(diag))
                    {
                        Vector3 offset = new Vector3(cx * edgeOffset, cy * edgeOffset, 0f);
                        SpawnCell(outlinePrefab, _wallInlineRoot, center + offset, new Vector2(thickness, thickness), inlineColor, 2, $"WallInlineCorner_{cell.x}_{cell.y}_{cx}_{cy}");
                    }
                }
            }
        }
    }

    private GameObject GetOutlinePrefab()
    {
        return _cellPrefab != null ? _cellPrefab : _wallCellPrefab;
    }

    private Color GetBoardOutlineColor()
    {
        return _colorCatalog != null
            ? _colorCatalog.BoardOutlineColor
            : new Color(0.024f, 0.024f, 0.031f, 1f);
    }

    public void RefreshExits(BoardState board)
    {
        if (board == null || _exitsRoot == null)
            return;

        _nextGhostPreviews.Clear();

        for (int i = _exitsRoot.childCount - 1; i >= 0; i--)
            Destroy(_exitsRoot.GetChild(i).gameObject);

        foreach (GameObject wall in _wallCells.Values)
            wall.SetActive(true);

        GameObject exitPrefab = _exitCellPrefab != null ? _exitCellPrefab : _cellPrefab;
        var activeCells = new HashSet<Vector2Int>();
        var previewCells = new HashSet<Vector2Int>();

        for (int i = 0; i < board.Exits.Count; i++)
        {
            ExitData exit = board.Exits[i];
            if (!board.HasBlocksOfColor(exit.Color))
                continue;

            Color exitColor = GetUnityColor(exit.Color);

            for (int s = 0; s < exit.Size; s++)
            {
                Vector2Int cell = BorderCellToGrid(exit.Edge, exit.Position + s, board.Width, board.Height);
                activeCells.Add(cell);

                if (_wallCells.TryGetValue(cell, out GameObject wall))
                    wall.SetActive(false);

                SpawnCell(exitPrefab, _exitsRoot, GridToLocal(cell.x, cell.y), exitColor, 0, $"Exit_{exit.Id}_{cell.x}_{cell.y}");
            }
        }

        // Spawn pulsing next-stop previews first so they can overlap active exits and take priority over later stops.
        for (int i = 0; i < board.Exits.Count; i++)
        {
            ExitData exit = board.Exits[i];
            if (!exit.IsGhostExit || !board.HasBlocksOfColor(exit.Color))
                continue;

            Color exitColor = GetUnityColor(exit.Color);
            Color previewColor = GetGhostPreviewColor(_colorCatalog, exit.Color);
            int nextIndex = (exit.GhostIndex + 1) % exit.GhostExits.Count;

            SpawnGhostPreviewStep(board, exitPrefab, exit.Id, exit.GhostExits[nextIndex], exitColor, previewColor, activeCells, previewCells, isNext: true);
        }

        for (int i = 0; i < board.Exits.Count; i++)
        {
            ExitData exit = board.Exits[i];
            if (!exit.IsGhostExit || !board.HasBlocksOfColor(exit.Color))
                continue;

            Color exitColor = GetUnityColor(exit.Color);
            Color previewColor = GetGhostPreviewColor(_colorCatalog, exit.Color);
            int nextIndex = (exit.GhostIndex + 1) % exit.GhostExits.Count;

            for (int k = 0; k < exit.GhostExits.Count; k++)
            {
                if (k == nextIndex)
                    continue;

                SpawnGhostPreviewStep(board, exitPrefab, exit.Id, exit.GhostExits[k], exitColor, previewColor, activeCells, previewCells, isNext: false);
            }
        }

        UpdateGhostPreviewPulse();
        DrawWallInline(board);
    }

    private void SpawnGhostPreviewStep(
        BoardState board,
        GameObject exitPrefab,
        int exitId,
        GhostExitStep step,
        Color exitColor,
        Color previewColor,
        HashSet<Vector2Int> activeCells,
        HashSet<Vector2Int> previewCells,
        bool isNext)
    {
        for (int s = 0; s < step.Size; s++)
        {
            Vector2Int cell = BorderCellToGrid(step.Edge, step.Position + s, board.Width, board.Height);
            bool overlapsActiveExit = activeCells.Contains(cell);
            if (!isNext && overlapsActiveExit)
                continue;

            if (!previewCells.Add(cell))
                continue;

            Color baseColor = overlapsActiveExit ? exitColor : previewColor;
            GameObject preview = SpawnCell(exitPrefab, _exitsRoot, GridToLocal(cell.x, cell.y), baseColor, 1, $"GhostPreview_{exitId}_{cell.x}_{cell.y}");
            if (isNext && preview != null)
            {
                _nextGhostPreviews.Add(new PulseTarget
                {
                    Transform = preview.transform,
                    BaseScale = preview.transform.localScale,
                    Renderer = preview.GetComponentInChildren<SpriteRenderer>(),
                    BaseColor = baseColor,
                    OverlapsActiveExit = overlapsActiveExit
                });
            }
        }
    }

    private void SpawnBlocks(BoardState board, bool randomizeKeyLockColors, bool reuseKeyLockColors)
    {
        IReadOnlyList<BlockData> blocks = board.Blocks;
        Dictionary<int, Color> pairColors;
        if (reuseKeyLockColors && _cachedKeyLockColors != null)
        {
            pairColors = _cachedKeyLockColors;
        }
        else
        {
            pairColors = BuildKeyLockPairColors(blocks, randomizeKeyLockColors);
            _cachedKeyLockColors = pairColors;
        }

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

            DrawBlockOutline(blockRoot, block.Cells);

            Vector2Int centerCell = GetCenterCellOffset(block.Cells);
            Vector3 iconPos = GridToLocal(centerCell.x, centerCell.y);

            bool hasKey = board.IsKeyBlock(block.Id) && _keyIconSprite != null;
            var remainingKeys = new List<int>();
            if (board.IsBlockLocked(block.Id) && _lockIconSprite != null)
            {
                for (int k = 0; k < block.KeyBlockIds.Count; k++)
                {
                    int keyId = block.KeyBlockIds[k];
                    if (keyId > 0 && board.GetBlock(keyId) != null)
                        remainingKeys.Add(keyId);
                }
            }

            int totalIcons = (hasKey ? 1 : 0) + remainingKeys.Count;
            if (totalIcons > 0)
            {
                var entries = new List<BlockIconEntry>(totalIcons);
                int slotIndex = 0;

                if (hasKey)
                {
                    Color keyColor = pairColors.TryGetValue(block.Id, out Color c) ? c : Color.white;
                    GetLockIconSlot(slotIndex++, totalIcons, _cellSize, _keyLockIconScale, out Vector3 slotOffset, out float iconSize);
                    GameObject keyIcon = SpawnCenterIcon(blockRoot, iconPos + slotOffset, _keyIconSprite, keyColor, "KeyIcon", iconSize);
                    if (keyIcon != null)
                    {
                        entries.Add(new BlockIconEntry
                        {
                            IsKey = true,
                            KeyBlockId = block.Id,
                            IconObject = keyIcon,
                            CenterPos = iconPos
                        });
                    }
                }

                for (int k = 0; k < remainingKeys.Count; k++)
                {
                    int keyId = remainingKeys[k];
                    Color lockColor = pairColors.TryGetValue(keyId, out Color c) ? c : Color.white;
                    GetLockIconSlot(slotIndex++, totalIcons, _cellSize, _keyLockIconScale, out Vector3 slotOffset, out float iconSize);
                    GameObject lockIcon = SpawnCenterIcon(blockRoot, iconPos + slotOffset, _lockIconSprite, lockColor, $"LockIcon_{keyId}", iconSize);
                    if (lockIcon != null)
                    {
                        entries.Add(new BlockIconEntry
                        {
                            IsKey = false,
                            KeyBlockId = keyId,
                            IconObject = lockIcon,
                            CenterPos = iconPos
                        });
                    }
                }

                if (entries.Count > 0)
                    _blockIcons[block.Id] = entries;
            }

            _blockRoots[block.Id] = blockRoot;
        }
    }

    private Dictionary<int, Color> BuildKeyLockPairColors(IReadOnlyList<BlockData> blocks, bool randomize)
    {
        var pairColors = new Dictionary<int, Color>();
        if (blocks == null)
            return pairColors;

        var available = new List<Color>();
        if (_colorCatalog != null && _colorCatalog.KeyLockColors != null)
            available.AddRange(_colorCatalog.KeyLockColors);
        if (available.Count == 0)
            available.Add(Color.white);

        int nextIndex = 0;
        for (int i = 0; i < blocks.Count; i++)
        {
            List<int> keyIds = blocks[i].KeyBlockIds;
            if (keyIds == null)
                continue;

            for (int k = 0; k < keyIds.Count; k++)
            {
                int keyId = keyIds[k];
                if (keyId <= 0 || pairColors.ContainsKey(keyId))
                    continue;

                if (randomize)
                {
                    if (available.Count == 0)
                        available.AddRange(_colorCatalog.KeyLockColors);
                    int pick = Random.Range(0, available.Count);
                    pairColors[keyId] = available[pick];
                    available.RemoveAt(pick);
                }
                else
                {
                    pairColors[keyId] = available[nextIndex % available.Count];
                    nextIndex++;
                }
            }
        }

        return pairColors;
    }

    private GameObject SpawnCenterIcon(Transform blockRoot, Vector3 localPos, Sprite sprite, Color tint, string name, float iconSize = -1f)
    {
        if (sprite == null)
            return null;

        var iconGo = new GameObject(name);
        iconGo.transform.SetParent(blockRoot, false);
        iconGo.transform.localPosition = localPos;

        SpriteRenderer sr = iconGo.AddComponent<SpriteRenderer>();
        SpriteRenderer template = _cellPrefab != null ? _cellPrefab.GetComponentInChildren<SpriteRenderer>() : null;
        if (template != null)
        {
            sr.sharedMaterial = template.sharedMaterial;
            sr.sortingLayerID = template.sortingLayerID;
        }

        sr.sprite = sprite;
        sr.color = tint;
        sr.sortingOrder = 3;

        float targetSize = iconSize > 0f ? iconSize : _cellSize * Mathf.Max(0.1f, _keyLockIconScale);
        ApplyCellSize(sr, new Vector2(targetSize, targetSize));
        return iconGo;
    }

    public static void GetLockIconSlot(
        int index,
        int count,
        float cellSize,
        float baseScale,
        out Vector3 localOffset,
        out float iconSize)
    {
        if (count <= 1)
        {
            localOffset = Vector3.zero;
            iconSize = cellSize * Mathf.Max(0.1f, baseScale);
            return;
        }

        int cols = count == 2 ? 2 : Mathf.CeilToInt(Mathf.Sqrt(count));
        int rows = Mathf.CeilToInt((float)count / cols);
        int row = index / cols;
        int col = index % cols;
        int itemsInRow = (row == rows - 1) ? (count - row * cols) : cols;

        float maxSpan = cellSize * 0.44f;
        float xSpacing = cols > 1 ? maxSpan / (cols - 1) : 0f;
        float ySpacing = rows > 1 ? maxSpan / (rows - 1) : 0f;
        float offsetX = (col - (itemsInRow - 1) * 0.5f) * xSpacing;
        float offsetY = ((rows - 1) * 0.5f - row) * ySpacing;
        localOffset = new Vector3(offsetX, offsetY, 0f);

        float maxGridSize = 0.78f / Mathf.Max(cols, rows);
        float scaleFactor = count == 2 ? 0.62f : 1.1f / Mathf.Max(cols, rows);
        iconSize = cellSize * Mathf.Clamp(baseScale * scaleFactor, 0.1f, maxGridSize);
    }

    public static Vector2Int GetCenterCellOffset(IReadOnlyList<CellData> cells)
    {
        if (cells == null || cells.Count == 0)
            return Vector2Int.zero;

        float sumX = 0f;
        float sumY = 0f;
        for (int i = 0; i < cells.Count; i++)
        {
            sumX += cells[i].X;
            sumY += cells[i].Y;
        }

        float avgX = sumX / cells.Count;
        float avgY = sumY / cells.Count;

        Vector2Int best = new Vector2Int(cells[0].X, cells[0].Y);
        float bestDistSq = float.MaxValue;
        for (int i = 0; i < cells.Count; i++)
        {
            float dx = cells[i].X - avgX;
            float dy = cells[i].Y - avgY;
            float distSq = dx * dx + dy * dy;
            if (distSq < bestDistSq - 0.0001f)
            {
                bestDistSq = distSq;
                best = new Vector2Int(cells[i].X, cells[i].Y);
            }
        }

        return best;
    }

    public static Vector2Int GetCenterCellOffset(IReadOnlyList<Vector2Int> cells)
    {
        if (cells == null || cells.Count == 0)
            return Vector2Int.zero;

        var converted = new List<CellData>(cells.Count);
        for (int i = 0; i < cells.Count; i++)
            converted.Add(new CellData(cells[i].x, cells[i].y));

        return GetCenterCellOffset(converted);
    }

    private void DrawBlockOutline(Transform blockRoot, IReadOnlyList<CellData> cells)
    {
        float thickness = Mathf.Clamp(_blockOutlineThickness, 0f, _cellSize * 0.45f);
        if (thickness <= 0f || _cellPrefab == null || cells == null || cells.Count == 0)
            return;

        if (blockRoot.GetComponent<SortingGroup>() == null)
            blockRoot.gameObject.AddComponent<SortingGroup>().sortingOrder = 1;

        var occupied = new HashSet<Vector2Int>();
        for (int i = 0; i < cells.Count; i++)
            occupied.Add(new Vector2Int(cells[i].X, cells[i].Y));

        Color outlineColor = _colorCatalog != null
            ? _colorCatalog.BlockOutlineColor
            : new Color(0.024f, 0.024f, 0.031f, 1f);
        float edgeOffset = (_cellSize - thickness) * 0.5f;

        var outlineRoot = new GameObject("Outline").transform;
        outlineRoot.SetParent(blockRoot, false);

        foreach (Vector2Int cell in occupied)
        {
            Vector3 center = GridToLocal(cell.x, cell.y);

            for (int d = 0; d < CardinalDirs.Length; d++)
            {
                Vector2Int dir = CardinalDirs[d];
                if (occupied.Contains(cell + dir))
                    continue;

                Vector2 size = dir.x == 0 ? new Vector2(_cellSize, thickness) : new Vector2(thickness, _cellSize);
                Vector3 offset = new Vector3(dir.x * edgeOffset, dir.y * edgeOffset, 0f);
                SpawnCell(_cellPrefab, outlineRoot, center + offset, size, outlineColor, 2, $"Edge_{cell.x}_{cell.y}_{d}");
            }

            for (int cy = -1; cy <= 1; cy += 2)
            {
                for (int cx = -1; cx <= 1; cx += 2)
                {
                    if (occupied.Contains(new Vector2Int(cell.x + cx, cell.y)) &&
                        occupied.Contains(new Vector2Int(cell.x, cell.y + cy)) &&
                        !occupied.Contains(new Vector2Int(cell.x + cx, cell.y + cy)))
                    {
                        Vector3 offset = new Vector3(cx * edgeOffset, cy * edgeOffset, 0f);
                        SpawnCell(_cellPrefab, outlineRoot, center + offset, new Vector2(thickness, thickness), outlineColor, 2, $"Corner_{cell.x}_{cell.y}_{cx}_{cy}");
                    }
                }
            }
        }
    }

    private GameObject SpawnCell(GameObject prefab, Transform parent, Vector3 localPos, Color? tint, int sortingOrder, string name)
    {
        return SpawnCell(prefab, parent, localPos, new Vector2(_cellSize, _cellSize), tint, sortingOrder, name);
    }

    private GameObject SpawnCell(GameObject prefab, Transform parent, Vector3 localPos, Vector2 worldSize, Color? tint, int sortingOrder, string name)
    {
        if (prefab == null)
            return null;

        GameObject obj = Instantiate(prefab, parent);
        obj.name = name;
        obj.transform.localPosition = localPos;

        SpriteRenderer sr = obj.GetComponentInChildren<SpriteRenderer>();
        if (sr != null)
        {
            ApplyCellSize(sr, worldSize);
            if (tint.HasValue)
                sr.color = tint.Value;
            sr.sortingOrder = sortingOrder;
        }

        return obj;
    }

    public static void ApplyCellSize(SpriteRenderer sr, float cellSize)
    {
        ApplyCellSize(sr, new Vector2(cellSize, cellSize));
    }

    public static void ApplyCellSize(SpriteRenderer sr, Vector2 worldSize)
    {
        if (sr == null)
            return;

        if (sr.drawMode != SpriteDrawMode.Simple)
        {
            sr.size = worldSize;
            return;
        }

        if (sr.sprite == null)
            return;

        Vector2 spriteSize = sr.sprite.bounds.size;
        if (spriteSize.x > 0f && spriteSize.y > 0f)
        {
            sr.transform.localScale = new Vector3(
                worldSize.x / spriteSize.x,
                worldSize.y / spriteSize.y,
                1f);
        }
    }

    public static Vector2Int BorderCellToGrid(GridEdge edge, int pos, int width, int height)
    {
        return edge switch
        {
            GridEdge.Top => new Vector2Int(pos, height),
            GridEdge.Bottom => new Vector2Int(pos, -1),
            GridEdge.Left => new Vector2Int(-1, pos),
            GridEdge.Right => new Vector2Int(width, pos),
            _ => Vector2Int.zero
        };
    }

    public static Color GetGhostPreviewColor(ColorCatalog catalog, BlockColor blockColor)
    {
        Color exitColor = catalog != null ? catalog.GetColor(blockColor) : Color.white;
        Color wallColor = catalog != null ? catalog.WallColor : new Color(0.25f, 0.25f, 0.30f, 1f);
        Color blended = Color.Lerp(wallColor, exitColor, 0.5f);
        blended.a = 0.5f;
        return blended;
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
