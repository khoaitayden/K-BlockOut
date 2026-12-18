using System;
using System.Collections.Generic;

public class BoardState
{
    private readonly BlockData[,] _grid;
    private readonly List<BlockData> _blocks;
    private readonly List<ExitData> _exits;

    public string LevelName { get; }
    public int Width { get; }
    public int Height { get; }
    public float TimeLimitSeconds { get; }
    public bool HasTimeLimit => TimeLimitSeconds > 0f;
    public float RemainingTime { get; private set; }
    public float ElapsedTime { get; private set; }
    public GameStatus Status { get; private set; }

    public IReadOnlyList<BlockData> Blocks => _blocks;
    public IReadOnlyList<ExitData> Exits => _exits;

    public BoardState(LevelData levelData)
    {
        if (levelData == null)
            throw new ArgumentNullException(nameof(levelData));

        LevelName = levelData.LevelName ?? string.Empty;
        Width = levelData.Width;
        Height = levelData.Height;
        TimeLimitSeconds = levelData.TimeLimitSeconds;
        RemainingTime = HasTimeLimit ? levelData.TimeLimitSeconds : 0f;

        _grid = new BlockData[Width, Height];
        _exits = new List<ExitData>(levelData.Exits.Count);
        _blocks = new List<BlockData>(levelData.Blocks.Count);

        foreach (ExitData exit in levelData.Exits)
            _exits.Add(exit.Clone());

        foreach (BlockData block in levelData.Blocks)
        {
            BlockData copy = block.Clone();
            _blocks.Add(copy);
            SetBlockOnGrid(copy, copy);
        }

        Status = _blocks.Count == 0 ? GameStatus.Won : GameStatus.Playing;
    }

    public BoardState Clone()
    {
        var copy = new BoardState(new LevelData
        {
            LevelName = LevelName,
            Width = Width,
            Height = Height,
            TimeLimitSeconds = TimeLimitSeconds,
            Exits = _exits,
            Blocks = _blocks
        });

        copy.RemainingTime = RemainingTime;
        copy.ElapsedTime = ElapsedTime;
        copy.Status = Status;
        return copy;
    }

    public BlockData GetBlock(int blockId)
    {
        for (int i = 0; i < _blocks.Count; i++)
        {
            if (_blocks[i].Id == blockId)
                return _blocks[i];
        }
        return null;
    }

    public int GetBlockIdAt(int x, int y)
    {
        if (!IsInside(x, y) || _grid[x, y] == null)
            return -1;

        return _grid[x, y].Id;
    }

    public GameStatus TickTimer(float deltaTime)
    {
        if (Status != GameStatus.Playing)
            return Status;

        if (deltaTime > 0f)
            ElapsedTime += deltaTime;

        if (!HasTimeLimit)
            return Status;

        RemainingTime -= deltaTime;
        if (RemainingTime <= 0f)
        {
            RemainingTime = 0f;
            Status = GameStatus.Lost;
        }

        return Status;
    }

    public bool IsBlockLocked(int blockId)
    {
        return IsBlockLocked(GetBlock(blockId));
    }

    private bool IsBlockLocked(BlockData block)
    {
        if (block == null || block.KeyBlockIds == null || block.KeyBlockIds.Count == 0)
            return false;

        for (int i = 0; i < block.KeyBlockIds.Count; i++)
        {
            int keyId = block.KeyBlockIds[i];
            if (keyId > 0 && GetBlock(keyId) != null)
                return true;
        }

        return false;
    }

    public bool IsKeyBlock(int blockId)
    {
        if (blockId <= 0)
            return false;

        for (int i = 0; i < _blocks.Count; i++)
        {
            List<int> keys = _blocks[i].KeyBlockIds;
            if (keys != null && keys.Contains(blockId))
                return true;
        }
        return false;
    }

    public bool HasBlocksOfColor(BlockColor color)
    {
        for (int i = 0; i < _blocks.Count; i++)
        {
            if (_blocks[i].Color == color)
                return true;
        }
        return false;
    }

    public int GetMaxInsideSteps(int blockId, MoveDirection direction)
    {
        BlockData block = GetBlock(blockId);
        if (block == null || IsBlockLocked(block))
            return 0;

        return MeasureSlide(block, direction, out _, out _);
    }

    public bool CanExit(int blockId, MoveDirection direction)
    {
        BlockData block = GetBlock(blockId);
        if (block == null || IsBlockLocked(block))
            return false;

        MeasureSlide(block, direction, out ExitData exit, out _);
        return exit != null;
    }

    public bool AdvanceGhostExits()
    {
        if (Status != GameStatus.Playing)
            return false;

        bool anyMoved = false;
        for (int i = 0; i < _exits.Count; i++)
        {
            if (_exits[i].AdvanceGhostStep())
                anyMoved = true;
        }

        return anyMoved;
    }

    public MoveResult TryMove(int blockId, MoveDirection direction, int requestedSteps = 1)
    {
        if (Status != GameStatus.Playing)
            return MoveResult.Invalid(blockId, direction, MoveFailureReason.GameAlreadyEnded, Status);

        BlockData block = GetBlock(blockId);
        if (block == null)
            return MoveResult.Invalid(blockId, direction, MoveFailureReason.BlockNotFound, Status);

        if (IsBlockLocked(block))
            return MoveResult.Invalid(blockId, direction, MoveFailureReason.BlockedByLock, Status);

        if (requestedSteps <= 0)
            return MoveResult.Invalid(blockId, direction, MoveFailureReason.ZeroSteps, Status);

        int fromX = block.X;
        int fromY = block.Y;
        GetStep(direction, out int dx, out int dy);

        int maxInside = MeasureSlide(block, direction, out ExitData exit, out MoveFailureReason failReason);

        if (requestedSteps > maxInside && exit != null)
        {
            SetBlockOnGrid(block, null);
            _blocks.Remove(block);

            if (_blocks.Count == 0)
                Status = GameStatus.Won;

            int stepsOut = maxInside + 1;
            return MoveResult.Success(
                blockId, direction, stepsOut,
                fromX, fromY,
                fromX + dx * stepsOut, fromY + dy * stepsOut,
                Status, exitedBoard: true, exitId: exit.Id);
        }

        if (maxInside == 0)
            return MoveResult.Invalid(blockId, direction, failReason, Status);

        int actualSteps = Math.Min(requestedSteps, maxInside);
        SetBlockOnGrid(block, null);
        block.X += dx * actualSteps;
        block.Y += dy * actualSteps;
        SetBlockOnGrid(block, block);

        return MoveResult.Success(blockId, direction, actualSteps, fromX, fromY, block.X, block.Y, Status);
    }

    private int MeasureSlide(BlockData block, MoveDirection direction, out ExitData exit, out MoveFailureReason failReason)
    {
        GetStep(direction, out int dx, out int dy);
        ExitData matchedExit = null;
        int maxInside = 0;

        for (int step = 1; ; step++)
        {
            bool allInside = true;
            bool anyInside = false;

            for (int i = 0; i < block.Cells.Count; i++)
            {
                int nx = block.X + block.Cells[i].X + dx * step;
                int ny = block.Y + block.Cells[i].Y + dy * step;

                if (!IsInside(nx, ny))
                {
                    allInside = false;
                    continue;
                }

                anyInside = true;
                if (_grid[nx, ny] != null && _grid[nx, ny] != block)
                {
                    exit = null;
                    failReason = MoveFailureReason.BlockedByBlock;
                    return maxInside;
                }
            }

            if (allInside)
            {
                maxInside = step;
                continue;
            }

            if (matchedExit == null)
            {
                matchedExit = FindMatchingExit(block, direction, out failReason);
                if (matchedExit == null)
                {
                    exit = null;
                    return maxInside;
                }
            }

            if (!anyInside)
            {
                exit = matchedExit;
                failReason = MoveFailureReason.None;
                return maxInside;
            }
        }
    }

    private ExitData FindMatchingExit(BlockData block, MoveDirection direction, out MoveFailureReason failReason)
    {
        GridEdge targetEdge = (GridEdge)direction;
        bool vertical = direction == MoveDirection.Up || direction == MoveDirection.Down;
        int spanStart = vertical ? block.X : block.Y;
        int spanLength = vertical ? block.Width : block.Height;
        int spanEnd = spanStart + spanLength - 1;

        failReason = MoveFailureReason.BlockedByWall;

        for (int i = 0; i < _exits.Count; i++)
        {
            ExitData exit = _exits[i];
            if (exit.Edge != targetEdge)
                continue;

            bool overlaps = spanStart <= exit.EndPosition && spanEnd >= exit.Position;
            if (!overlaps)
                continue;

            if (exit.FitsSpan(spanStart, spanLength))
            {
                if (exit.Color == block.Color)
                {
                    failReason = MoveFailureReason.None;
                    return exit;
                }

                failReason = MoveFailureReason.WrongExitColor;
            }
            else if (exit.Color == block.Color && failReason == MoveFailureReason.BlockedByWall)
            {
                failReason = MoveFailureReason.ExitTooSmall;
            }
        }

        return null;
    }

    private void SetBlockOnGrid(BlockData block, BlockData value)
    {
        for (int i = 0; i < block.Cells.Count; i++)
        {
            int wx = block.X + block.Cells[i].X;
            int wy = block.Y + block.Cells[i].Y;
            _grid[wx, wy] = value;
        }
    }

    private bool IsInside(int x, int y)
    {
        return x >= 0 && x < Width && y >= 0 && y < Height;
    }

    private static void GetStep(MoveDirection direction, out int dx, out int dy)
    {
        dx = direction == MoveDirection.Right ? 1 : direction == MoveDirection.Left ? -1 : 0;
        dy = direction == MoveDirection.Up ? 1 : direction == MoveDirection.Down ? -1 : 0;
    }
}
