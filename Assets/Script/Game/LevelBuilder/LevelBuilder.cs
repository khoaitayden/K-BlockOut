using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class LevelBuilder : MonoBehaviour
{
    private const string BackgroundRootName = "__BuilderBackground";
    private const string WallsRootName = "__BuilderWalls";
    private const string GhostPreviewsRootName = "__BuilderGhostPreviews";
    private const string CellVisualPrefix = "__Cell_";
    private const string BlockCellPrefix = "Cell_";

    [Header("Level Info")]
    [SerializeField] private string _levelName = "1";
    [SerializeField] private int _width = 4;
    [SerializeField] private int _height = 4;
    [SerializeField] private float _timeLimitSeconds = 60f;

    [Header("Builder Prefabs & Visuals")]
    [SerializeField] private GameObject _builderCellPrefab;
    [SerializeField] private GameObject _builderExitCellPrefab;
    [SerializeField] private GameObject _builderWallCellPrefab;
    [SerializeField] private GameObject _builderBackgroundCellPrefab;
    [SerializeField] private ColorCatalog _colorCatalog;
    [SerializeField] private float _cellSize = 1f;

    [Header("Key & Lock")]
    [SerializeField] private Sprite _keyIconSprite;
    [SerializeField] private Sprite _lockIconSprite;
    [SerializeField] private float _keyLockIconScale = 0.65f;

    [Header("Working JSON")]
    [SerializeField] private TextAsset _currentLevelJson;

    public string LevelName => _levelName;
    public float CellSize => _cellSize;
    public bool HasTimeLimit => _timeLimitSeconds > 0f;
    public bool HasBlocks => GetComponentInChildren<BuilderBlock>(false) != null;
    public TextAsset CurrentLevelJson
    {
        get => _currentLevelJson;
        set => _currentLevelJson = value;
    }

#if UNITY_EDITOR
    private bool _refreshQueued;

    public void ScheduleRefreshVisuals()
    {
        if (_refreshQueued || Application.isPlaying)
            return;

        _refreshQueued = true;
        EditorApplication.delayCall += () =>
        {
            _refreshQueued = false;
            if (this != null && !Application.isPlaying)
                RefreshVisuals();
        };
    }

    private void OnTransformChildrenChanged()
    {
        ScheduleRefreshVisuals();
    }
#endif

    private void Awake()
    {
        if (Application.isPlaying)
            SetPreviewVisible(false);
    }

    private void OnValidate()
    {
        _width = Mathf.Max(1, _width);
        _height = Mathf.Max(1, _height);
        _cellSize = Mathf.Max(0.1f, _cellSize);

#if UNITY_EDITOR
        ScheduleRefreshVisuals();
#endif
    }

    public bool IsInsideGrid(Vector2Int worldCell)
    {
        return worldCell.x >= 0 && worldCell.x < _width && worldCell.y >= 0 && worldCell.y < _height;
    }

    public bool IsWorldCellOccupied(Vector2Int worldCell, BuilderBlock ignoreBlock)
    {
        foreach (BuilderBlock block in GetComponentsInChildren<BuilderBlock>(false))
        {
            if (block == ignoreBlock)
                continue;

            Vector2Int origin = block.GetGridPosition(_cellSize);
            List<Vector2Int> offsets = block.GetLiveCellOffsets(_cellSize);
            for (int i = 0; i < offsets.Count; i++)
            {
                if (origin + offsets[i] == worldCell)
                    return true;
            }
        }

        return false;
    }

    public bool CanPlaceBlock(BuilderBlock block, Vector2Int candidateOrigin)
    {
        List<Vector2Int> offsets = block.GetLiveCellOffsets(_cellSize);
        for (int i = 0; i < offsets.Count; i++)
        {
            Vector2Int worldCell = candidateOrigin + offsets[i];
            if (!IsInsideGrid(worldCell) || IsWorldCellOccupied(worldCell, block))
                return false;
        }

        return true;
    }

    public bool CanPlaceCell(BuilderBlock block, BuilderBlockCell movingCell, Vector2Int candidateOffset)
    {
        Vector2Int worldCell = block.GetGridPosition(_cellSize) + candidateOffset;
        if (!IsInsideGrid(worldCell))
            return false;

        for (int i = 0; i < block.transform.childCount; i++)
        {
            BuilderBlockCell sibling = block.transform.GetChild(i).GetComponent<BuilderBlockCell>();
            if (sibling != null && sibling != movingCell && sibling.GetGridOffset(_cellSize) == candidateOffset)
                return false;
        }

        return !IsWorldCellOccupied(worldCell, block);
    }

    public bool TrySnapExitToPosition(BuilderExit exit, Vector3 localPos)
    {
        float safeSize = Mathf.Max(0.01f, _cellSize);
        Vector2 gridPos = new Vector2(localPos.x / safeSize, localPos.y / safeSize);

        GridEdge bestEdge = exit.Edge;
        int bestPos = exit.Position;
        float bestDistSq = float.MaxValue;
        bool found = false;

        GridEdge[] edges = { GridEdge.Top, GridEdge.Bottom, GridEdge.Left, GridEdge.Right };
        for (int i = 0; i < edges.Length; i++)
        {
            GridEdge edge = edges[i];
            int edgeLength = (edge == GridEdge.Top || edge == GridEdge.Bottom) ? _width : _height;
            if (exit.Size > edgeLength)
                continue;

            bool horizontal = edge == GridEdge.Top || edge == GridEdge.Bottom;
            float along = horizontal ? gridPos.x : gridPos.y;
            int rawPos = Mathf.RoundToInt(along - (exit.Size - 1) * 0.5f);
            int clampedPos = Mathf.Clamp(rawPos, 0, edgeLength - exit.Size);

            float snappedMid = clampedPos + (exit.Size - 1) * 0.5f;
            Vector2 snappedPoint = edge switch
            {
                GridEdge.Top => new Vector2(snappedMid, _height),
                GridEdge.Bottom => new Vector2(snappedMid, -1f),
                GridEdge.Left => new Vector2(-1f, snappedMid),
                GridEdge.Right => new Vector2(_width, snappedMid),
                _ => Vector2.zero
            };

            float distSq = (gridPos - snappedPoint).sqrMagnitude;
            if (distSq < bestDistSq)
            {
                bestDistSq = distSq;
                bestEdge = edge;
                bestPos = clampedPos;
                found = true;
            }
        }

        if (!found || IsExitOverlapping(exit, bestEdge, bestPos))
            return false;

        exit.Edge = bestEdge;
        exit.Position = bestPos;
        if (exit.GhostExit != null && exit.GhostExit.Count > 0)
            exit.GhostExit[0] = new GhostExitStep(bestEdge, bestPos, exit.Size);

        exit.name = $"Exit_{exit.ExitId}_{bestEdge}";
        RefreshVisuals();
        return true;
    }

    private bool IsExitOverlapping(BuilderExit movingExit, GridEdge edge, int pos)
    {
        foreach (BuilderExit other in GetComponentsInChildren<BuilderExit>(false))
        {
            if (other == movingExit)
                continue;

            if (LevelParser.ExitsOverlap(edge, pos, movingExit.Size, other.Edge, other.Position, other.Size))
                return true;

            if (!movingExit.IsGhostExit && other.IsGhostExit &&
                LevelParser.GhostStopsOverlapExit(other.GhostExit, edge, pos, movingExit.Size))
                return true;

            if (movingExit.IsGhostExit && !other.IsGhostExit)
            {
                for (int i = 1; i < movingExit.GhostExit.Count; i++)
                {
                    GhostExitStep step = movingExit.GhostExit[i];
                    if (LevelParser.ExitsOverlap(step.Edge, step.Position, step.Size, other.Edge, other.Position, other.Size))
                        return true;
                }
            }
        }

        return false;
    }

    public bool ValidateExits(out string error)
    {
        BuilderExit[] exits = GetComponentsInChildren<BuilderExit>(false);
        for (int i = 0; i < exits.Length; i++)
        {
            BuilderExit exit = exits[i];
            if (exit.IsGhostExit)
            {
                for (int s = 0; s < exit.GhostExit.Count; s++)
                {
                    GhostExitStep step = exit.GhostExit[s];
                    if (!IsExitStepInBounds(step.Edge, step.Position, step.Size))
                    {
                        error = $"Ghost Exit {exit.ExitId} step [{s}] ({step.Edge}) is out of bounds.";
                        return false;
                    }
                }
            }
            else if (!IsExitStepInBounds(exit.Edge, exit.Position, exit.Size))
            {
                error = $"Exit {exit.ExitId} ({exit.Edge}) is out of bounds.";
                return false;
            }

            for (int j = i + 1; j < exits.Length; j++)
            {
                BuilderExit other = exits[j];
                if (LevelParser.ExitsOverlap(exit.Edge, exit.Position, exit.Size, other.Edge, other.Position, other.Size))
                {
                    error = $"Exit {exit.ExitId} overlaps Exit {other.ExitId} on {exit.Edge}.";
                    return false;
                }

                if (exit.IsGhostExit && !other.IsGhostExit &&
                    LevelParser.GhostStopsOverlapExit(exit.GhostExit, other.Edge, other.Position, other.Size))
                {
                    error = $"Ghost Exit {exit.ExitId} overlaps normal Exit {other.ExitId} along its path.";
                    return false;
                }

                if (other.IsGhostExit && !exit.IsGhostExit &&
                    LevelParser.GhostStopsOverlapExit(other.GhostExit, exit.Edge, exit.Position, exit.Size))
                {
                    error = $"Ghost Exit {other.ExitId} overlaps normal Exit {exit.ExitId} along its path.";
                    return false;
                }
            }
        }

        error = null;
        return true;
    }

    private bool IsExitStepInBounds(GridEdge edge, int position, int size)
    {
        int edgeLength = (edge == GridEdge.Top || edge == GridEdge.Bottom) ? _width : _height;
        return size > 0 && position >= 0 && position + size <= edgeLength;
    }

    public bool ValidateBlocks(out string error)
    {
        BuilderBlock[] builderBlocks = GetComponentsInChildren<BuilderBlock>(false);
        var blocks = new List<BlockData>(builderBlocks.Length);
        for (int i = 0; i < builderBlocks.Length; i++)
            blocks.Add(builderBlocks[i].ToBlockData(_cellSize));

        return LevelParser.ValidateBlockLocks(blocks, out error);
    }

    public LevelData BuildLevelData()
    {
        var level = new LevelData
        {
            LevelName = _levelName,
            Width = _width,
            Height = _height,
            TimeLimitSeconds = _timeLimitSeconds
        };

        foreach (BuilderExit exit in GetComponentsInChildren<BuilderExit>(false))
            level.Exits.Add(exit.ToExitData());

        foreach (BuilderBlock block in GetComponentsInChildren<BuilderBlock>(false))
            level.Blocks.Add(block.ToBlockData(_cellSize));

        return LevelParser.FromDto(LevelParser.ToDto(level));
    }

    public string ExportToJson(bool prettyPrint = true)
    {
        return LevelParser.ToJson(BuildLevelData(), prettyPrint);
    }

    public void ImportFromJson(string json)
    {
        LevelData level = LevelParser.Parse(json);

        _levelName = level.LevelName;
        _width = level.Width;
        _height = level.Height;
        _timeLimitSeconds = level.TimeLimitSeconds;

        ClearChildren();

        foreach (ExitData exit in level.Exits)
            AddExit(exit.Id, exit.Edge, exit.Color, exit.Position, exit.Size, exit.GhostExits);

        foreach (BlockData block in level.Blocks)
        {
            var cells = new List<Vector2Int>(block.Cells.Count);
            foreach (CellData c in block.Cells)
                cells.Add(new Vector2Int(c.X, c.Y));

            AddBlock(block.Id, block.Color, block.X, block.Y, cells, block.KeyBlockIds);
        }

        RefreshVisuals();
    }

    public BuilderBlock AddBlock(int? id = null, BlockColor color = BlockColor.Red, int x = 0, int y = 0, List<Vector2Int> cells = null, List<int> keyBlockIds = null)
    {
        if (!id.HasValue && IsWorldCellOccupied(new Vector2Int(x, y), null))
            FindFirstEmptyCell(out x, out y);

        int nextId = id ?? NextBlockId();
        var go = new GameObject($"Block_{nextId}");
        go.transform.SetParent(transform, false);
        BuilderBlock block = go.AddComponent<BuilderBlock>();

        block.BlockId = nextId;
        block.Color = color;
        block.KeyBlockIds = keyBlockIds != null ? new List<int>(keyBlockIds) : new List<int>();
        if (cells != null && cells.Count > 0)
            block.Cells = cells;
        block.NormalizeCells();
        block.SetGridPosition(x, y, _cellSize);

        RefreshVisuals();
        return block;
    }

    public BuilderExit AddExit(
        int? id = null,
        GridEdge edge = GridEdge.Bottom,
        BlockColor color = BlockColor.Red,
        int position = 0,
        int size = 1,
        IReadOnlyList<GhostExitStep> ghostExits = null)
    {
        int nextId = id ?? NextExitId();
        GameObject go = InstantiateElement(_builderExitCellPrefab, $"Exit_{nextId}_{edge}");
        BuilderExit exit = go.GetComponent<BuilderExit>();
        if (exit == null)
            exit = go.AddComponent<BuilderExit>();

        exit.ExitId = nextId;
        exit.Edge = edge;
        exit.Color = color;
        exit.Position = position;
        exit.Size = size;
        exit.GhostExit = ghostExits != null ? new List<GhostExitStep>(ghostExits) : new List<GhostExitStep>();
        if (exit.GhostExit.Count > 0)
        {
            exit.Edge = exit.GhostExit[0].Edge;
            exit.Position = exit.GhostExit[0].Position;
            exit.Size = exit.GhostExit[0].Size;
        }
        exit.SyncTransformToBoard(_width, _height, _cellSize);

        RefreshVisuals();
        return exit;
    }

    public void ClearChildren()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
            DestroyChildObject(transform.GetChild(i).gameObject);
    }

    public void RefreshVisuals()
    {
        if (Application.isPlaying)
            return;

        BuilderExit[] exits = GetComponentsInChildren<BuilderExit>(false);
        RebuildBackground();
        RebuildWalls(exits);
        RebuildGhostPreviews(exits);
        RefreshExits(exits);
        RefreshBlocks();
    }

    public void SetPreviewVisible(bool visible)
    {
        Transform backgroundRoot = transform.Find(BackgroundRootName);
        if (backgroundRoot != null)
            backgroundRoot.gameObject.SetActive(visible);

        Transform wallsRoot = transform.Find(WallsRootName);
        if (wallsRoot != null)
            wallsRoot.gameObject.SetActive(visible);

        Transform ghostPreviewsRoot = transform.Find(GhostPreviewsRootName);
        if (ghostPreviewsRoot != null)
            ghostPreviewsRoot.gameObject.SetActive(visible);

        foreach (BuilderExit exit in GetComponentsInChildren<BuilderExit>(true))
            SetChildRenderersEnabled(exit.transform, visible);

        foreach (BuilderBlock block in GetComponentsInChildren<BuilderBlock>(true))
            SetChildRenderersEnabled(block.transform, visible);
    }

    private void RebuildBackground()
    {
        Transform backgroundRoot = transform.Find(BackgroundRootName);
        if (backgroundRoot == null)
        {
            backgroundRoot = new GameObject(BackgroundRootName).transform;
            backgroundRoot.SetParent(transform, false);
        }

        for (int i = backgroundRoot.childCount - 1; i >= 0; i--)
            DestroyChildObject(backgroundRoot.GetChild(i).gameObject);

        if (_builderBackgroundCellPrefab == null)
            return;

        for (int y = 0; y < _height; y++)
        {
            for (int x = 0; x < _width; x++)
            {
                GameObject bg = InstantiateElement(_builderBackgroundCellPrefab, $"Bg_{x}_{y}", backgroundRoot);
                bg.transform.localPosition = new Vector3(x * _cellSize, y * _cellSize, 0f);

                SpriteRenderer sr = bg.GetComponentInChildren<SpriteRenderer>();
                if (sr != null)
                {
                    BoardView.ApplyCellSize(sr, _cellSize);
                    sr.sortingOrder = -1;
                    sr.color = ColorCatalog.GetBoardCellColor(_colorCatalog, x, y);
                }
            }
        }
    }

    private void RebuildWalls(BuilderExit[] exits)
    {
        Transform wallsRoot = transform.Find(WallsRootName);
        if (wallsRoot == null)
        {
            wallsRoot = new GameObject(WallsRootName).transform;
            wallsRoot.SetParent(transform, false);
        }

        for (int i = wallsRoot.childCount - 1; i >= 0; i--)
            DestroyChildObject(wallsRoot.GetChild(i).gameObject);

        if (_builderWallCellPrefab == null)
            return;

        for (int y = -1; y <= _height; y++)
        {
            for (int x = -1; x <= _width; x++)
            {
                bool isBorder = x == -1 || x == _width || y == -1 || y == _height;
                if (!isBorder || HasExitAtBorderCell(exits, x, y))
                    continue;

                GameObject wall = InstantiateElement(_builderWallCellPrefab, $"Wall_{x}_{y}", wallsRoot);
                wall.transform.localPosition = new Vector3(x * _cellSize, y * _cellSize, 0f);

                if (_colorCatalog != null)
                {
                    SpriteRenderer sr = wall.GetComponentInChildren<SpriteRenderer>();
                    if (sr != null)
                        sr.color = _colorCatalog.WallColor;
                }
            }
        }
    }

    private void RebuildGhostPreviews(BuilderExit[] exits)
    {
        Transform previewsRoot = transform.Find(GhostPreviewsRootName);
        if (previewsRoot == null)
        {
            previewsRoot = new GameObject(GhostPreviewsRootName).transform;
            previewsRoot.SetParent(transform, false);
        }

        for (int i = previewsRoot.childCount - 1; i >= 0; i--)
            DestroyChildObject(previewsRoot.GetChild(i).gameObject);

        var occupiedCells = new HashSet<Vector2Int>();
        for (int i = 0; i < exits.Length; i++)
        {
            BuilderExit exit = exits[i];
            for (int s = 0; s < exit.Size; s++)
                occupiedCells.Add(BoardView.BorderCellToGrid(exit.Edge, exit.Position + s, _width, _height));
        }

        SpriteRenderer template = _builderExitCellPrefab != null
            ? _builderExitCellPrefab.GetComponentInChildren<SpriteRenderer>()
            : null;

        for (int i = 0; i < exits.Length; i++)
        {
            BuilderExit exit = exits[i];
            if (!exit.IsGhostExit)
                continue;

            Color previewColor = BoardView.GetGhostPreviewColor(_colorCatalog, exit.Color);
            for (int k = 0; k < exit.GhostExit.Count; k++)
            {
                GhostExitStep step = exit.GhostExit[k];
                for (int s = 0; s < step.Size; s++)
                {
                    Vector2Int cell = BoardView.BorderCellToGrid(step.Edge, step.Position + s, _width, _height);
                    if (!occupiedCells.Add(cell))
                        continue;

                    var previewGo = new GameObject($"GhostPreview_{exit.ExitId}_{cell.x}_{cell.y}");
                    previewGo.transform.SetParent(previewsRoot, false);
                    previewGo.transform.localPosition = new Vector3(cell.x * _cellSize, cell.y * _cellSize, 0f);
                    SpriteRenderer previewSr = previewGo.AddComponent<SpriteRenderer>();
                    ApplySpriteTemplate(previewSr, template, previewColor, 1);
                    BoardView.ApplyCellSize(previewSr, _cellSize);
                }
            }
        }
    }

    private void RefreshExits(BuilderExit[] exits)
    {
        var offsets = new List<Vector3>();
        foreach (BuilderExit exit in exits)
        {
            exit.SyncTransformToBoard(_width, _height, _cellSize);
            offsets.Clear();

            bool horizontal = exit.Edge == GridEdge.Top || exit.Edge == GridEdge.Bottom;
            float halfSpan = (exit.Size - 1) * 0.5f;
            for (int i = 0; i < exit.Size; i++)
            {
                float delta = (i - halfSpan) * _cellSize;
                offsets.Add(horizontal ? new Vector3(delta, 0f, 0f) : new Vector3(0f, delta, 0f));
            }

            SyncExitSprites(exit.transform, offsets, GetUnityColor(exit.Color));
        }
    }

    private void RefreshBlocks()
    {
        BuilderBlock[] blocks = GetComponentsInChildren<BuilderBlock>(false);
        var keyIds = new HashSet<int>();
        var pairColors = new Dictionary<int, Color>();

        int pairIndex = 0;
        for (int i = 0; i < blocks.Length; i++)
        {
            List<int> blockKeys = blocks[i].GetValidKeyBlockIds();
            for (int k = 0; k < blockKeys.Count; k++)
            {
                int keyId = blockKeys[k];
                keyIds.Add(keyId);
                if (!pairColors.ContainsKey(keyId))
                {
                    pairColors[keyId] = ColorCatalog.GetKeyLockColor(_colorCatalog, pairIndex);
                    pairIndex++;
                }
            }
        }

        for (int i = 0; i < blocks.Length; i++)
        {
            BuilderBlock block = blocks[i];
            Vector2Int pos = block.GetGridPosition(_cellSize);
            block.SetGridPosition(pos.x, pos.y, _cellSize);
            SyncBlockCellChildren(block, keyIds, pairColors);
        }
    }

    private void SyncBlockCellChildren(BuilderBlock block, HashSet<int> keyIds, Dictionary<int, Color> pairColors)
    {
        Color color = GetUnityColor(block.Color);

        var existing = new List<BuilderBlockCell>();
        for (int i = block.transform.childCount - 1; i >= 0; i--)
        {
            Transform child = block.transform.GetChild(i);
            if (child.name.StartsWith("__KeyIcon") || child.name.StartsWith("__LockIcon"))
            {
                DestroyChildObject(child.gameObject);
                continue;
            }

            BuilderBlockCell cellComp = child.GetComponent<BuilderBlockCell>();
            if (cellComp != null)
                existing.Add(cellComp);
        }

        existing.Reverse();

        for (int i = existing.Count - 1; i >= block.Cells.Count; i--)
        {
            DestroyChildObject(existing[i].gameObject);
            existing.RemoveAt(i);
        }

        while (existing.Count < block.Cells.Count)
        {
            GameObject go = InstantiateElement(_builderCellPrefab, $"{BlockCellPrefix}{existing.Count}", block.transform);
            BuilderBlockCell cellComp = go.GetComponent<BuilderBlockCell>();
            if (cellComp == null)
                cellComp = go.AddComponent<BuilderBlockCell>();

            existing.Add(cellComp);
        }

        SpriteRenderer template = _builderCellPrefab != null
            ? _builderCellPrefab.GetComponentInChildren<SpriteRenderer>()
            : null;

        for (int i = 0; i < block.Cells.Count; i++)
        {
            BuilderBlockCell cellComp = existing[i];
            cellComp.name = $"{BlockCellPrefix}{i}";
            cellComp.SetGridOffset(block.Cells[i], _cellSize);

            SpriteRenderer sr = cellComp.GetComponent<SpriteRenderer>();
            if (sr == null)
                sr = cellComp.gameObject.AddComponent<SpriteRenderer>();

            ApplySpriteTemplate(sr, template, color, 1);
            BoardView.ApplyCellSize(sr, _cellSize);
        }

        Vector2Int centerCell = BoardView.GetCenterCellOffset(block.Cells);
        Vector3 iconLocalPos = new Vector3(centerCell.x * _cellSize, centerCell.y * _cellSize, 0f);

        bool hasKey = keyIds.Contains(block.BlockId) && _keyIconSprite != null;
        List<int> lockKeys = block.GetValidKeyBlockIds();
        bool hasLocks = lockKeys.Count > 0 && _lockIconSprite != null;
        int totalIcons = (hasKey ? 1 : 0) + (hasLocks ? lockKeys.Count : 0);
        int slotIndex = 0;

        if (hasKey)
        {
            Color keyColor = pairColors.TryGetValue(block.BlockId, out Color c) ? c : Color.white;
            BoardView.GetLockIconSlot(slotIndex++, totalIcons, _cellSize, _keyLockIconScale, out Vector3 slotOffset, out float iconSize);
            SpawnBuilderBlockIcon(block.transform, iconLocalPos + slotOffset, _keyIconSprite, template, keyColor, "__KeyIcon", iconSize);
        }

        if (hasLocks)
        {
            for (int k = 0; k < lockKeys.Count; k++)
            {
                int keyId = lockKeys[k];
                Color lockColor = pairColors.TryGetValue(keyId, out Color c) ? c : Color.white;
                BoardView.GetLockIconSlot(slotIndex++, totalIcons, _cellSize, _keyLockIconScale, out Vector3 slotOffset, out float iconSize);
                SpawnBuilderBlockIcon(block.transform, iconLocalPos + slotOffset, _lockIconSprite, template, lockColor, $"__LockIcon_{keyId}", iconSize);
            }
        }
    }

    private void SpawnBuilderBlockIcon(Transform blockRoot, Vector3 localPos, Sprite sprite, SpriteRenderer template, Color tint, string name, float iconSize = -1f)
    {
        var iconGo = new GameObject(name);
        iconGo.transform.SetParent(blockRoot, false);
        iconGo.transform.localPosition = localPos;

        SpriteRenderer sr = iconGo.AddComponent<SpriteRenderer>();
        ApplySpriteTemplate(sr, template, tint, 3);
        sr.drawMode = SpriteDrawMode.Simple;
        sr.sprite = sprite;

        float targetSize = iconSize > 0f ? iconSize : _cellSize * Mathf.Max(0.1f, _keyLockIconScale);
        BoardView.ApplyCellSize(sr, new Vector2(targetSize, targetSize));
    }

    private void SyncExitSprites(Transform root, List<Vector3> localOffsets, Color color)
    {
        SpriteRenderer rootSr = root.GetComponent<SpriteRenderer>();
        if (rootSr != null)
            rootSr.enabled = false;

        SpriteRenderer template = _builderExitCellPrefab != null
            ? _builderExitCellPrefab.GetComponentInChildren<SpriteRenderer>()
            : rootSr;

        for (int i = root.childCount - 1; i >= 0; i--)
        {
            Transform child = root.GetChild(i);
            if (child.name.StartsWith(CellVisualPrefix))
                DestroyChildObject(child.gameObject);
        }

        for (int i = 0; i < localOffsets.Count; i++)
        {
            var cellGo = new GameObject($"{CellVisualPrefix}{i}");
            cellGo.transform.SetParent(root, false);
            cellGo.transform.localPosition = localOffsets[i];
            ApplySpriteTemplate(cellGo.AddComponent<SpriteRenderer>(), template, color, 0);
        }
    }

    private static void ApplySpriteTemplate(SpriteRenderer sr, SpriteRenderer template, Color color, int sortingOrder)
    {
        if (template != null)
        {
            sr.sprite = template.sprite;
            sr.sharedMaterial = template.sharedMaterial;
            sr.sortingLayerID = template.sortingLayerID;
            sr.drawMode = template.drawMode;
            sr.size = template.size;
        }
        sr.sortingOrder = sortingOrder;
        sr.color = color;
        sr.enabled = true;
    }

    private static void SetChildRenderersEnabled(Transform root, bool visible)
    {
        foreach (SpriteRenderer sr in root.GetComponentsInChildren<SpriteRenderer>(true))
            sr.enabled = sr.transform != root && visible;
    }

    private bool HasExitAtBorderCell(BuilderExit[] exits, int x, int y)
    {
        bool isCorner = (x == -1 || x == _width) && (y == -1 || y == _height);
        if (isCorner)
            return false;

        GridEdge edge;
        int pos;
        if (y == _height) { edge = GridEdge.Top; pos = x; }
        else if (y == -1) { edge = GridEdge.Bottom; pos = x; }
        else if (x == -1) { edge = GridEdge.Left; pos = y; }
        else { edge = GridEdge.Right; pos = y; }

        for (int i = 0; i < exits.Length; i++)
        {
            BuilderExit exit = exits[i];
            if (exit.Edge == edge && pos >= exit.Position && pos < exit.Position + exit.Size)
                return true;
        }

        return false;
    }

    private GameObject InstantiateElement(GameObject prefab, string name, Transform parent = null)
    {
        Transform targetParent = parent != null ? parent : transform;
        GameObject obj;
        if (prefab != null)
        {
#if UNITY_EDITOR
            obj = !Application.isPlaying
                ? (GameObject)PrefabUtility.InstantiatePrefab(prefab, targetParent)
                : Instantiate(prefab, targetParent);
#else
            obj = Instantiate(prefab, targetParent);
#endif
        }
        else
        {
            obj = new GameObject(name);
            obj.transform.SetParent(targetParent, false);
        }

        obj.name = name;
        return obj;
    }

    private static void DestroyChildObject(GameObject obj)
    {
        if (Application.isPlaying)
            Destroy(obj);
        else
            DestroyImmediate(obj);
    }

    private void FindFirstEmptyCell(out int emptyX, out int emptyY)
    {
        for (int y = 0; y < _height; y++)
        {
            for (int x = 0; x < _width; x++)
            {
                if (!IsWorldCellOccupied(new Vector2Int(x, y), null))
                {
                    emptyX = x;
                    emptyY = y;
                    return;
                }
            }
        }

        emptyX = 0;
        emptyY = 0;
    }

    private int NextBlockId()
    {
        int max = 0;
        foreach (BuilderBlock b in GetComponentsInChildren<BuilderBlock>(true))
            if (b.BlockId > max) max = b.BlockId;
        return max + 1;
    }

    private int NextExitId()
    {
        int max = 0;
        foreach (BuilderExit e in GetComponentsInChildren<BuilderExit>(true))
            if (e.ExitId > max) max = e.ExitId;
        return max + 1;
    }

    private void OnDrawGizmos()
    {
        if (Application.isPlaying)
            return;

        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(1f, 1f, 1f, 0.25f);
        for (int y = 0; y < _height; y++)
            for (int x = 0; x < _width; x++)
                Gizmos.DrawWireCube(new Vector3(x * _cellSize, y * _cellSize, 0f), new Vector3(_cellSize, _cellSize, 0.01f));
    }

    private Color GetUnityColor(BlockColor color)
    {
        return _colorCatalog != null ? _colorCatalog.GetColor(color) : Color.white;
    }
}
