using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

public class SolutionStep
{
    public int BlockId { get; }
    public int FromX { get; }
    public int FromY { get; }
    public int ToX { get; }
    public int ToY { get; }
    public bool ExitedBoard { get; }
    public int ExitId { get; }
    public int VisualExitSteps { get; }
    public IReadOnlyList<MoveStep> Path { get; }

    public SolutionStep(
        int blockId,
        int fromX,
        int fromY,
        int toX,
        int toY,
        bool exitedBoard,
        int exitId,
        int visualExitSteps,
        IReadOnlyList<MoveStep> path)
    {
        BlockId = blockId;
        FromX = fromX;
        FromY = fromY;
        ToX = toX;
        ToY = toY;
        ExitedBoard = exitedBoard;
        ExitId = exitId;
        VisualExitSteps = visualExitSteps;
        Path = path;
    }
}

public class SolveResult
{
    public bool Solved { get; }
    public bool IsOptimal { get; }
    public string ErrorReason { get; }
    public List<SolutionStep> Steps { get; }
    public int ExpandedStates { get; }
    public double ElapsedMs { get; }

    public SolveResult(bool solved, bool isOptimal, List<SolutionStep> steps, string errorReason, int expandedStates, double elapsedMs)
    {
        Solved = solved;
        IsOptimal = isOptimal;
        Steps = steps ?? new List<SolutionStep>();
        ErrorReason = errorReason;
        ExpandedStates = expandedStates;
        ElapsedMs = elapsedMs;
    }
}

public static class LevelSolver
{
    private const int ExitedPos = -1;

    private static readonly int[] DirDx = { 0, 0, -1, 1 };
    private static readonly int[] DirDy = { 1, -1, 0, 0 };
    private static readonly MoveDirection[] AllDirections =
    {
        MoveDirection.Up,
        MoveDirection.Down,
        MoveDirection.Left,
        MoveDirection.Right
    };

    private struct StaticBlock
    {
        public int Id;
        public BlockColor Color;
        public int Width;
        public int Height;
        public int[] CellDx;
        public int[] CellDy;
        public int[] LockIndices;
        public ulong LockMask;
        public int InitialPos;
    }

    private struct StaticExitStop
    {
        public GridEdge Edge;
        public int Position;
        public int Size;
    }

    private struct StaticExit
    {
        public int Id;
        public BlockColor Color;
        public int ColorBit;
        public StaticExitStop[] Stops;
        public bool IsGhost;
    }

    private struct SearchNode
    {
        public short[] Positions;
        public ulong AliveMask;
        public int MoveCount;
        public int RemainingCount;
        public int ParentIndex;
        public int LastMovedBlockIndex;
        public int ExitId;
        public int ToPos;
        public bool Exited;
        public ulong Hash;
    }

    private struct HeapEntry
    {
        public int NodeIndex;
        public int F;
        public int RemainingCount;
        public int TieDist;
    }

    private sealed class MinHeap
    {
        private HeapEntry[] _items;
        public int Count { get; private set; }

        public MinHeap(int capacity = 1024)
        {
            _items = new HeapEntry[Math.Max(16, capacity)];
        }

        public void Push(HeapEntry entry)
        {
            if (Count == _items.Length)
                Array.Resize(ref _items, _items.Length * 2);

            int idx = Count++;
            while (idx > 0)
            {
                int parent = (idx - 1) >> 1;
                if (!IsBetter(entry, _items[parent]))
                    break;

                _items[idx] = _items[parent];
                idx = parent;
            }

            _items[idx] = entry;
        }

        public HeapEntry Pop()
        {
            HeapEntry top = _items[0];
            HeapEntry last = _items[--Count];
            if (Count > 0)
            {
                int idx = 0;
                int half = Count >> 1;
                while (idx < half)
                {
                    int left = (idx << 1) + 1;
                    int right = left + 1;
                    int bestChild = (right < Count && IsBetter(_items[right], _items[left])) ? right : left;
                    if (!IsBetter(_items[bestChild], last))
                        break;

                    _items[idx] = _items[bestChild];
                    idx = bestChild;
                }
                _items[idx] = last;
            }
            return top;
        }

        private static bool IsBetter(HeapEntry a, HeapEntry b)
        {
            if (a.F != b.F)
                return a.F < b.F;
            if (a.RemainingCount != b.RemainingCount)
                return a.RemainingCount < b.RemainingCount;
            if (a.TieDist != b.TieDist)
                return a.TieDist < b.TieDist;
            return a.NodeIndex < b.NodeIndex;
        }
    }

    public static SolveResult Solve(LevelData level, CancellationToken cancellationToken = default, int maxExpandedStates = 300000)
    {
        var sw = Stopwatch.StartNew();

        if (level == null)
            return new SolveResult(false, false, null, "Level data is null.", 0, sw.Elapsed.TotalMilliseconds);

        if (level.Width <= 0 || level.Height <= 0)
            return new SolveResult(false, false, null, $"Invalid board size {level.Width}x{level.Height}.", 0, sw.Elapsed.TotalMilliseconds);

        if (level.Blocks == null || level.Blocks.Count == 0)
            return new SolveResult(true, true, new List<SolutionStep>(), null, 0, sw.Elapsed.TotalMilliseconds);

        if (!ValidateLevelForSolve(level, out string validationError))
            return new SolveResult(false, false, null, validationError, 0, sw.Elapsed.TotalMilliseconds);

        int width = level.Width;
        int height = level.Height;
        int cellCount = width * height;
        int blockCount = level.Blocks.Count;

        StaticBlock[] blocks = BuildStaticBlocks(level, width, height, out string blockError);
        if (blockError != null)
            return new SolveResult(false, false, null, blockError, 0, sw.Elapsed.TotalMilliseconds);

        StaticExit[] exits = BuildStaticExits(level);

        if (!CheckEveryBlockHasCompatibleExit(blocks, exits, out string compatError))
            return new SolveResult(false, false, null, compatError, 0, sw.Elapsed.TotalMilliseconds);

        int[] ghostExitIndices = CollectGhostExitIndices(exits);
        BuildZobristTables(blockCount, cellCount, exits, out ulong[,] zobristBlock, out ulong[][] zobristGhost);

        int exactBudget = Math.Min(maxExpandedStates, 60000);
        int totalExpanded = 0;

        // Phase 1: Exact admissible A* (w_R = 1, w_tie = 0). Guarantees shortest move count.
        SolveResult exact = RunSearch(
            width, height, cellCount, blockCount,
            blocks, exits, ghostExitIndices, zobristBlock, zobristGhost,
            weightRemaining: 1, weightTie: 0, maxExpanded: exactBudget,
            isOptimal: true, cancellationToken, sw, out int expanded1, out bool hitLimit1);
        totalExpanded += expanded1;
        if (exact.Solved || cancellationToken.IsCancellationRequested || !hitLimit1)
            return new SolveResult(exact.Solved, exact.IsOptimal, exact.Steps, exact.ErrorReason, totalExpanded, sw.Elapsed.TotalMilliseconds);

        // Phase 2: Tight Weighted A* fallback for large multi-block boards (e.g. 9x9, 21 blocks).
        SolveResult weighted = RunSearch(
            width, height, cellCount, blockCount,
            blocks, exits, ghostExitIndices, zobristBlock, zobristGhost,
            weightRemaining: 3, weightTie: 1, maxExpanded: maxExpandedStates,
            isOptimal: false, cancellationToken, sw, out int expanded2, out bool hitLimit2);
        totalExpanded += expanded2;
        if (weighted.Solved || cancellationToken.IsCancellationRequested || !hitLimit2)
            return new SolveResult(weighted.Solved, false, weighted.Steps, weighted.ErrorReason, totalExpanded, sw.Elapsed.TotalMilliseconds);

        // Phase 3: Stronger heuristic guidance fallback if Phase 2 hit limit.
        SolveResult fast = RunSearch(
            width, height, cellCount, blockCount,
            blocks, exits, ghostExitIndices, zobristBlock, zobristGhost,
            weightRemaining: 8, weightTie: 2, maxExpanded: maxExpandedStates,
            isOptimal: false, cancellationToken, sw, out int expanded3, out _);
        totalExpanded += expanded3;
        return new SolveResult(fast.Solved, false, fast.Steps, fast.ErrorReason, totalExpanded, sw.Elapsed.TotalMilliseconds);
    }

    private static SolveResult RunSearch(
        int width,
        int height,
        int cellCount,
        int blockCount,
        StaticBlock[] blocks,
        StaticExit[] exits,
        int[] ghostExitIndices,
        ulong[,] zobristBlock,
        ulong[][] zobristGhost,
        int weightRemaining,
        int weightTie,
        int maxExpanded,
        bool isOptimal,
        CancellationToken cancellationToken,
        Stopwatch sw,
        out int expanded,
        out bool hitLimit)
    {
        hitLimit = false;
        var initialPositions = new short[blockCount];
        ulong initialAliveMask = 0;
        for (int i = 0; i < blockCount; i++)
        {
            initialPositions[i] = (short)blocks[i].InitialPos;
            if (i < 64)
                initialAliveMask |= 1UL << i;
        }

        ulong initialHash = ComputeStateHash(initialPositions, 0, blocks, exits, ghostExitIndices, zobristBlock, zobristGhost);
        int initialTie = ComputeTieDistance(initialPositions, 0, blocks, exits, width, height);

        var nodes = new List<SearchNode>(1024);
        var nextSameHash = new List<int>(1024);
        var hashBuckets = new Dictionary<ulong, int>(1024);
        var heap = new MinHeap(1024);

        nodes.Add(new SearchNode
        {
            Positions = initialPositions,
            AliveMask = initialAliveMask,
            MoveCount = 0,
            RemainingCount = blockCount,
            ParentIndex = -1,
            LastMovedBlockIndex = -1,
            ExitId = -1,
            ToPos = -1,
            Exited = false,
            Hash = initialHash
        });
        nextSameHash.Add(-1);
        hashBuckets[initialHash] = 0;
        heap.Push(new HeapEntry
        {
            NodeIndex = 0,
            F = blockCount * weightRemaining + initialTie * weightTie,
            RemainingCount = blockCount,
            TieDist = initialTie
        });

        int[] grid = new int[cellCount];
        int[] bfsQueue = new int[cellCount];
        int[] visitedStamp = new int[cellCount];
        int[] bfsParentPos = new int[cellCount];
        MoveDirection[] bfsParentDir = new MoveDirection[cellCount];
        int stampCounter = 0;

        expanded = 0;
        int goalNodeIndex = -1;

        while (heap.Count > 0)
        {
            if (cancellationToken.IsCancellationRequested)
                return new SolveResult(false, false, null, "Solve cancelled.", expanded, sw.Elapsed.TotalMilliseconds);

            if (expanded >= maxExpanded)
            {
                hitLimit = true;
                return new SolveResult(false, false, null, $"Reached search limit ({maxExpanded:N0} states).", expanded, sw.Elapsed.TotalMilliseconds);
            }

            HeapEntry entry = heap.Pop();
            int currentIdx = entry.NodeIndex;
            SearchNode current = nodes[currentIdx];

            if (current.RemainingCount == 0)
            {
                goalNodeIndex = currentIdx;
                break;
            }

            expanded++;

            // Populate occupancy grid for this state.
            Array.Fill(grid, -1);
            uint aliveColorMask = 0;
            for (int i = 0; i < blockCount; i++)
            {
                int pos = current.Positions[i];
                if (pos == ExitedPos)
                    continue;

                int bx = pos % width;
                int by = pos / width;
                StaticBlock b = blocks[i];
                aliveColorMask |= 1u << (int)b.Color;
                for (int c = 0; c < b.CellDx.Length; c++)
                    grid[(by + b.CellDy[c]) * width + (bx + b.CellDx[c])] = i;
            }

            bool hasActiveGhosts = false;
            for (int gIdx = 0; gIdx < ghostExitIndices.Length; gIdx++)
            {
                if ((aliveColorMask & (uint)exits[ghostExitIndices[gIdx]].ColorBit) != 0)
                {
                    hasActiveGhosts = true;
                    break;
                }
            }

            int nextMoveCount = current.MoveCount + 1;
            ulong currentBlockHash = ComputeBlockOnlyHash(current.Positions, zobristBlock);

            for (int i = 0; i < blockCount; i++)
            {
                int startPos = current.Positions[i];
                if (startPos == ExitedPos)
                    continue;

                if (!hasActiveGhosts && i == current.LastMovedBlockIndex)
                    continue;

                if (IsBlockLocked(i, current.Positions, current.AliveMask, blocks))
                    continue;

                StaticBlock block = blocks[i];
                stampCounter++;
                if (stampCounter == int.MaxValue)
                {
                    Array.Clear(visitedStamp, 0, visitedStamp.Length);
                    stampCounter = 1;
                }

                int qHead = 0;
                int qTail = 0;
                visitedStamp[startPos] = stampCounter;
                bfsQueue[qTail++] = startPos;

                bool exitQueuedForBlock = false;

                while (qHead < qTail)
                {
                    int curPos = bfsQueue[qHead++];
                    int cx = curPos % width;
                    int cy = curPos / width;

                    for (int d = 0; d < 4; d++)
                    {
                        int nx = cx + DirDx[d];
                        int ny = cy + DirDy[d];

                        if (CanPlaceInside(i, block, nx, ny, width, height, grid))
                        {
                            int nPos = ny * width + nx;
                            if (visitedStamp[nPos] != stampCounter)
                            {
                                visitedStamp[nPos] = stampCounter;
                                bfsQueue[qTail++] = nPos;

                                TryEnqueueSuccessor(
                                    currentIdx,
                                    current.Positions,
                                    current.AliveMask,
                                    current.RemainingCount,
                                    currentBlockHash,
                                    nextMoveCount,
                                    i,
                                    startPos,
                                    nPos,
                                    exited: false,
                                    exitId: -1,
                                    weightRemaining,
                                    weightTie,
                                    blocks,
                                    exits,
                                    ghostExitIndices,
                                    zobristBlock,
                                    zobristGhost,
                                    width,
                                    height,
                                    nodes,
                                    nextSameHash,
                                    hashBuckets,
                                    heap);
                            }
                        }
                        else if (!exitQueuedForBlock && TryFindExitFrom(i, block, cx, cy, d, current.MoveCount, width, height, grid, exits, out int matchedExitId))
                        {
                            exitQueuedForBlock = true;
                            TryEnqueueSuccessor(
                                currentIdx,
                                current.Positions,
                                current.AliveMask,
                                current.RemainingCount,
                                currentBlockHash,
                                nextMoveCount,
                                i,
                                startPos,
                                ExitedPos,
                                exited: true,
                                exitId: matchedExitId,
                                weightRemaining,
                                weightTie,
                                blocks,
                                exits,
                                ghostExitIndices,
                                zobristBlock,
                                zobristGhost,
                                width,
                                height,
                                nodes,
                                nextSameHash,
                                hashBuckets,
                                heap);
                        }
                    }
                }
            }
        }

        if (goalNodeIndex < 0)
            return new SolveResult(false, false, null, "No valid solution exists for this level.", expanded, sw.Elapsed.TotalMilliseconds);

        List<SolutionStep> solutionSteps = ReconstructSolution(
            goalNodeIndex,
            nodes,
            blocks,
            exits,
            width,
            height,
            grid,
            bfsQueue,
            visitedStamp,
            bfsParentPos,
            bfsParentDir);

        return new SolveResult(true, isOptimal, solutionSteps, null, expanded, sw.Elapsed.TotalMilliseconds);
    }

    private static void TryEnqueueSuccessor(
        int parentIdx,
        short[] parentPositions,
        ulong parentAliveMask,
        int parentRemaining,
        ulong parentBlockHash,
        int nextMoveCount,
        int blockIdx,
        int fromPos,
        int toPos,
        bool exited,
        int exitId,
        int weightRemaining,
        int weightTie,
        StaticBlock[] blocks,
        StaticExit[] exits,
        int[] ghostExitIndices,
        ulong[,] zobristBlock,
        ulong[][] zobristGhost,
        int width,
        int height,
        List<SearchNode> nodes,
        List<int> nextSameHash,
        Dictionary<ulong, int> hashBuckets,
        MinHeap heap)
    {
        var newPositions = (short[])parentPositions.Clone();
        newPositions[blockIdx] = (short)toPos;

        ulong newAliveMask = parentAliveMask;
        int newRemaining = parentRemaining;
        if (exited)
        {
            if (blockIdx < 64)
                newAliveMask &= ~(1UL << blockIdx);
            newRemaining--;
        }

        ulong newBlockHash = parentBlockHash ^ zobristBlock[blockIdx, fromPos];
        if (!exited)
            newBlockHash ^= zobristBlock[blockIdx, toPos];

        uint activeColorMask = 0;
        for (int i = 0; i < blocks.Length; i++)
        {
            if (newPositions[i] != ExitedPos)
                activeColorMask |= 1u << (int)blocks[i].Color;
        }

        ulong ghostHash = 0;
        for (int g = 0; g < ghostExitIndices.Length; g++)
        {
            int eIdx = ghostExitIndices[g];
            StaticExit ex = exits[eIdx];
            if ((activeColorMask & (uint)ex.ColorBit) == 0)
                continue;

            int phase = nextMoveCount % ex.Stops.Length;
            ghostHash ^= zobristGhost[eIdx][phase];
        }

        ulong totalHash = newBlockHash ^ ghostHash;

        if (hashBuckets.TryGetValue(totalHash, out int existingIdx))
        {
            int cursor = existingIdx;
            while (cursor != -1)
            {
                if (StatesEqual(nodes[cursor], newPositions, nextMoveCount, activeColorMask, exits, ghostExitIndices))
                    return;
                cursor = nextSameHash[cursor];
            }
        }

        int newNodeIndex = nodes.Count;
        nodes.Add(new SearchNode
        {
            Positions = newPositions,
            AliveMask = newAliveMask,
            MoveCount = nextMoveCount,
            RemainingCount = newRemaining,
            ParentIndex = parentIdx,
            LastMovedBlockIndex = exited ? -1 : blockIdx,
            ExitId = exitId,
            ToPos = toPos,
            Exited = exited,
            Hash = totalHash
        });

        int prevHead = hashBuckets.TryGetValue(totalHash, out int head) ? head : -1;
        nextSameHash.Add(prevHead);
        hashBuckets[totalHash] = newNodeIndex;

        int tieDist = newRemaining == 0
            ? 0
            : ComputeTieDistance(newPositions, nextMoveCount, blocks, exits, width, height);

        heap.Push(new HeapEntry
        {
            NodeIndex = newNodeIndex,
            F = nextMoveCount + newRemaining * weightRemaining + tieDist * weightTie,
            RemainingCount = newRemaining,
            TieDist = tieDist
        });
    }

    private static bool StatesEqual(
        SearchNode existing,
        short[] candidatePositions,
        int candidateMoveCount,
        uint activeColorMask,
        StaticExit[] exits,
        int[] ghostExitIndices)
    {
        short[] existingPos = existing.Positions;
        for (int i = 0; i < existingPos.Length; i++)
        {
            if (existingPos[i] != candidatePositions[i])
                return false;
        }

        for (int g = 0; g < ghostExitIndices.Length; g++)
        {
            StaticExit ex = exits[ghostExitIndices[g]];
            if ((activeColorMask & (uint)ex.ColorBit) == 0)
                continue;

            int len = ex.Stops.Length;
            if ((existing.MoveCount % len) != (candidateMoveCount % len))
                return false;
        }

        return true;
    }

    private static List<SolutionStep> ReconstructSolution(
        int goalNodeIndex,
        List<SearchNode> nodes,
        StaticBlock[] blocks,
        StaticExit[] exits,
        int width,
        int height,
        int[] grid,
        int[] bfsQueue,
        int[] visitedStamp,
        int[] bfsParentPos,
        MoveDirection[] bfsParentDir)
    {
        var chain = new List<int>();
        int cur = goalNodeIndex;
        while (cur > 0)
        {
            chain.Add(cur);
            cur = nodes[cur].ParentIndex;
        }
        chain.Reverse();

        var steps = new List<SolutionStep>(chain.Count);
        int stampCounter = 0;
        Array.Clear(visitedStamp, 0, visitedStamp.Length);

        for (int stepIdx = 0; stepIdx < chain.Count; stepIdx++)
        {
            int nodeIdx = chain[stepIdx];
            SearchNode nextNode = nodes[nodeIdx];
            SearchNode prevNode = nodes[nextNode.ParentIndex];

            int movedIdx = -1;
            for (int i = 0; i < blocks.Length; i++)
            {
                if (prevNode.Positions[i] != nextNode.Positions[i])
                {
                    movedIdx = i;
                    break;
                }
            }

            StaticBlock block = blocks[movedIdx];
            int fromPos = prevNode.Positions[movedIdx];
            int fromX = fromPos % width;
            int fromY = fromPos / width;

            // Populate occupancy grid for prevNode.
            Array.Fill(grid, -1);
            for (int i = 0; i < blocks.Length; i++)
            {
                int pos = prevNode.Positions[i];
                if (pos == ExitedPos)
                    continue;

                int bx = pos % width;
                int by = pos / width;
                StaticBlock b = blocks[i];
                for (int c = 0; c < b.CellDx.Length; c++)
                    grid[(by + b.CellDy[c]) * width + (bx + b.CellDx[c])] = i;
            }

            stampCounter++;
            int qHead = 0;
            int qTail = 0;
            visitedStamp[fromPos] = stampCounter;
            bfsParentPos[fromPos] = -1;
            bfsQueue[qTail++] = fromPos;

            int finalInsidePos = -1;
            int exitDirIndex = -1;
            bool found = false;

            while (qHead < qTail && !found)
            {
                int curPos = bfsQueue[qHead++];
                int cx = curPos % width;
                int cy = curPos / width;

                for (int d = 0; d < 4; d++)
                {
                    int nx = cx + DirDx[d];
                    int ny = cy + DirDy[d];

                    if (CanPlaceInside(movedIdx, block, nx, ny, width, height, grid))
                    {
                        int nPos = ny * width + nx;
                        if (visitedStamp[nPos] != stampCounter)
                        {
                            visitedStamp[nPos] = stampCounter;
                            bfsParentPos[nPos] = curPos;
                            bfsParentDir[nPos] = AllDirections[d];
                            bfsQueue[qTail++] = nPos;

                            if (!nextNode.Exited && nPos == nextNode.ToPos)
                            {
                                finalInsidePos = nPos;
                                found = true;
                                break;
                            }
                        }
                    }
                    else if (nextNode.Exited &&
                             TryFindExitFrom(movedIdx, block, cx, cy, d, prevNode.MoveCount, width, height, grid, exits, out int matchedExitId) &&
                             matchedExitId == nextNode.ExitId)
                    {
                        finalInsidePos = curPos;
                        exitDirIndex = d;
                        found = true;
                        break;
                    }
                }
            }

            List<MoveStep> path = BuildMoveSteps(fromPos, finalInsidePos, bfsParentPos, bfsParentDir);
            int toX;
            int toY;
            int visualExitSteps = 0;

            if (nextNode.Exited)
            {
                MoveDirection exitDir = AllDirections[exitDirIndex];
                AppendSingleDirection(path, exitDir);

                int exitFromX = finalInsidePos % width;
                int exitFromY = finalInsidePos / width;
                toX = exitFromX + DirDx[exitDirIndex];
                toY = exitFromY + DirDy[exitDirIndex];

                visualExitSteps = exitDir switch
                {
                    MoveDirection.Left => exitFromX + block.Width,
                    MoveDirection.Right => width - exitFromX,
                    MoveDirection.Down => exitFromY + block.Height,
                    MoveDirection.Up => height - exitFromY,
                    _ => 1
                };
            }
            else
            {
                toX = finalInsidePos % width;
                toY = finalInsidePos / width;
            }

            steps.Add(new SolutionStep(
                block.Id,
                fromX,
                fromY,
                toX,
                toY,
                nextNode.Exited,
                nextNode.ExitId,
                visualExitSteps,
                path));
        }

        return steps;
    }

    private static List<MoveStep> BuildMoveSteps(int startPos, int endPos, int[] parentPos, MoveDirection[] parentDir)
    {
        var dirs = new List<MoveDirection>();
        int cur = endPos;
        while (cur != startPos && cur >= 0)
        {
            dirs.Add(parentDir[cur]);
            cur = parentPos[cur];
        }
        dirs.Reverse();

        var path = new List<MoveStep>();
        for (int i = 0; i < dirs.Count; i++)
            AppendSingleDirection(path, dirs[i]);

        return path;
    }

    private static void AppendSingleDirection(List<MoveStep> path, MoveDirection dir)
    {
        if (path.Count > 0 && path[path.Count - 1].Direction == dir)
        {
            MoveStep last = path[path.Count - 1];
            path[path.Count - 1] = new MoveStep(dir, last.Steps + 1);
        }
        else
        {
            path.Add(new MoveStep(dir, 1));
        }
    }

    private static bool CanPlaceInside(
        int blockIdx,
        StaticBlock block,
        int targetX,
        int targetY,
        int width,
        int height,
        int[] grid)
    {
        for (int c = 0; c < block.CellDx.Length; c++)
        {
            int wx = targetX + block.CellDx[c];
            int wy = targetY + block.CellDy[c];

            if (wx < 0 || wx >= width || wy < 0 || wy >= height)
                return false;

            int occ = grid[wy * width + wx];
            if (occ != -1 && occ != blockIdx)
                return false;
        }
        return true;
    }

    private static bool TryFindExitFrom(
        int blockIdx,
        StaticBlock block,
        int x,
        int y,
        int dirIdx,
        int moveCount,
        int width,
        int height,
        int[] grid,
        StaticExit[] exits,
        out int matchedExitId)
    {
        GridEdge targetEdge = (GridEdge)dirIdx;
        bool vertical = dirIdx == 0 || dirIdx == 1;
        int spanStart = vertical ? x : y;
        int spanLen = vertical ? block.Width : block.Height;
        int spanEnd = spanStart + spanLen - 1;

        matchedExitId = -1;
        for (int e = 0; e < exits.Length; e++)
        {
            StaticExit exit = exits[e];
            if (exit.Color != block.Color)
                continue;

            StaticExitStop stop = exit.IsGhost
                ? exit.Stops[moveCount % exit.Stops.Length]
                : exit.Stops[0];

            if (stop.Edge == targetEdge && spanStart >= stop.Position && spanEnd <= stop.Position + stop.Size - 1)
            {
                matchedExitId = exit.Id;
                break;
            }
        }

        if (matchedExitId == -1)
            return false;

        int dx = DirDx[dirIdx];
        int dy = DirDy[dirIdx];

        for (int step = 1; ; step++)
        {
            bool anyInside = false;
            for (int c = 0; c < block.CellDx.Length; c++)
            {
                int wx = x + block.CellDx[c] + dx * step;
                int wy = y + block.CellDy[c] + dy * step;

                if (wx < 0 || wx >= width || wy < 0 || wy >= height)
                    continue;

                anyInside = true;
                int occ = grid[wy * width + wx];
                if (occ != -1 && occ != blockIdx)
                    return false;
            }

            if (!anyInside)
                return true;
        }
    }

    private static bool IsBlockLocked(int blockIdx, short[] positions, ulong aliveMask, StaticBlock[] blocks)
    {
        StaticBlock block = blocks[blockIdx];
        if (blocks.Length <= 64)
            return (aliveMask & block.LockMask) != 0;

        int[] lockIndices = block.LockIndices;
        for (int i = 0; i < lockIndices.Length; i++)
        {
            if (positions[lockIndices[i]] != ExitedPos)
                return true;
        }
        return false;
    }

    private static int ComputeTieDistance(
        short[] positions,
        int moveCount,
        StaticBlock[] blocks,
        StaticExit[] exits,
        int width,
        int height)
    {
        int sum = 0;
        for (int i = 0; i < blocks.Length; i++)
        {
            int pos = positions[i];
            if (pos == ExitedPos)
                continue;

            int bx = pos % width;
            int by = pos / width;
            StaticBlock block = blocks[i];
            int best = int.MaxValue;

            for (int e = 0; e < exits.Length; e++)
            {
                StaticExit ex = exits[e];
                if (ex.Color != block.Color)
                    continue;

                StaticExitStop stop = ex.IsGhost
                    ? ex.Stops[moveCount % ex.Stops.Length]
                    : ex.Stops[0];

                bool vertical = stop.Edge == GridEdge.Top || stop.Edge == GridEdge.Bottom;
                int spanLen = vertical ? block.Width : block.Height;
                if (stop.Size < spanLen)
                    continue;

                int targetX;
                int targetY;
                if (vertical)
                {
                    int minX = stop.Position;
                    int maxX = stop.Position + stop.Size - block.Width;
                    targetX = bx < minX ? minX : (bx > maxX ? maxX : bx);
                    targetY = stop.Edge == GridEdge.Top ? height - block.Height : 0;
                }
                else
                {
                    int minY = stop.Position;
                    int maxY = stop.Position + stop.Size - block.Height;
                    targetY = by < minY ? minY : (by > maxY ? maxY : by);
                    targetX = stop.Edge == GridEdge.Right ? width - block.Width : 0;
                }

                int dist = Math.Abs(bx - targetX) + Math.Abs(by - targetY);
                if (dist < best)
                    best = dist;
            }

            if (best < int.MaxValue)
                sum += best;
        }
        return sum;
    }

    private static bool ValidateLevelForSolve(LevelData level, out string error)
    {
        if (!LevelParser.ValidateBlockLocks(level.Blocks, out error))
            return false;

        for (int i = 0; i < level.Exits.Count; i++)
        {
            ExitData a = level.Exits[i];
            if (a.IsGhostExit)
            {
                for (int s = 0; s < a.GhostExits.Count; s++)
                {
                    GhostExitStep step = a.GhostExits[s];
                    if (!IsExitStepInBounds(level, step.Edge, step.Position, step.Size))
                    {
                        error = $"Ghost Exit {a.Id} step [{s}] ({step.Edge}) is out of bounds.";
                        return false;
                    }
                }
            }
            else if (!IsExitStepInBounds(level, a.Edge, a.Position, a.Size))
            {
                error = $"Exit {a.Id} ({a.Edge}) is out of bounds.";
                return false;
            }

            for (int j = i + 1; j < level.Exits.Count; j++)
            {
                ExitData b = level.Exits[j];
                if (LevelParser.ExitsOverlap(a.Edge, a.Position, a.Size, b.Edge, b.Position, b.Size))
                {
                    error = $"Exit {a.Id} overlaps Exit {b.Id} on {a.Edge}.";
                    return false;
                }

                if (a.IsGhostExit && !b.IsGhostExit &&
                    LevelParser.GhostStopsOverlapExit(a.GhostExits, b.Edge, b.Position, b.Size))
                {
                    error = $"Ghost Exit {a.Id} overlaps normal Exit {b.Id} along its path.";
                    return false;
                }

                if (b.IsGhostExit && !a.IsGhostExit &&
                    LevelParser.GhostStopsOverlapExit(b.GhostExits, a.Edge, a.Position, a.Size))
                {
                    error = $"Ghost Exit {b.Id} overlaps normal Exit {a.Id} along its path.";
                    return false;
                }
            }
        }

        error = null;
        return true;
    }

    private static bool IsExitStepInBounds(LevelData level, GridEdge edge, int position, int size)
    {
        int edgeLength = (edge == GridEdge.Top || edge == GridEdge.Bottom) ? level.Width : level.Height;
        return size > 0 && position >= 0 && position + size <= edgeLength;
    }

    private static StaticBlock[] BuildStaticBlocks(LevelData level, int width, int height, out string error)
    {
        int count = level.Blocks.Count;
        var idToIndex = new Dictionary<int, int>(count);
        for (int i = 0; i < count; i++)
        {
            int id = level.Blocks[i].Id;
            if (idToIndex.ContainsKey(id))
            {
                error = $"Duplicate Block ID {id}.";
                return null;
            }
            idToIndex[id] = i;
        }

        bool[] occupied = new bool[width * height];
        var result = new StaticBlock[count];

        for (int i = 0; i < count; i++)
        {
            BlockData src = level.Blocks[i];
            if (src.Cells == null || src.Cells.Count == 0)
            {
                error = $"Block {src.Id} has no cells.";
                return null;
            }

            if (src.X < 0 || src.Y < 0 || src.X + src.Width > width || src.Y + src.Height > height)
            {
                error = $"Block {src.Id} is outside the {width}x{height} board.";
                return null;
            }

            int[] cellDx = new int[src.Cells.Count];
            int[] cellDy = new int[src.Cells.Count];
            for (int c = 0; c < src.Cells.Count; c++)
            {
                cellDx[c] = src.Cells[c].X;
                cellDy[c] = src.Cells[c].Y;
                int wx = src.X + cellDx[c];
                int wy = src.Y + cellDy[c];
                if (wx < 0 || wx >= width || wy < 0 || wy >= height)
                {
                    error = $"Block {src.Id} cell ({wx}, {wy}) is outside the board.";
                    return null;
                }

                int flat = wy * width + wx;
                if (occupied[flat])
                {
                    error = $"Block {src.Id} overlaps another block at ({wx}, {wy}).";
                    return null;
                }
                occupied[flat] = true;
            }

            var lockIndicesList = new List<int>();
            ulong lockMask = 0;
            if (src.KeyBlockIds != null)
            {
                for (int k = 0; k < src.KeyBlockIds.Count; k++)
                {
                    int keyId = src.KeyBlockIds[k];
                    if (keyId > 0 && idToIndex.TryGetValue(keyId, out int keyIdx))
                    {
                        if (!lockIndicesList.Contains(keyIdx))
                            lockIndicesList.Add(keyIdx);
                        if (keyIdx < 64)
                            lockMask |= 1UL << keyIdx;
                    }
                }
            }

            result[i] = new StaticBlock
            {
                Id = src.Id,
                Color = src.Color,
                Width = src.Width,
                Height = src.Height,
                CellDx = cellDx,
                CellDy = cellDy,
                LockIndices = lockIndicesList.ToArray(),
                LockMask = lockMask,
                InitialPos = src.Y * width + src.X
            };
        }

        error = null;
        return result;
    }

    private static StaticExit[] BuildStaticExits(LevelData level)
    {
        var result = new StaticExit[level.Exits.Count];
        for (int i = 0; i < level.Exits.Count; i++)
        {
            ExitData src = level.Exits[i];
            StaticExitStop[] stops;
            if (src.GhostExits != null && src.GhostExits.Count > 1)
            {
                stops = new StaticExitStop[src.GhostExits.Count];
                for (int s = 0; s < src.GhostExits.Count; s++)
                {
                    stops[s] = new StaticExitStop
                    {
                        Edge = src.GhostExits[s].Edge,
                        Position = src.GhostExits[s].Position,
                        Size = src.GhostExits[s].Size
                    };
                }
            }
            else
            {
                stops = new[]
                {
                    new StaticExitStop
                    {
                        Edge = src.Edge,
                        Position = src.Position,
                        Size = src.Size
                    }
                };
            }

            result[i] = new StaticExit
            {
                Id = src.Id,
                Color = src.Color,
                ColorBit = 1 << (int)src.Color,
                Stops = stops,
                IsGhost = stops.Length > 1
            };
        }
        return result;
    }

    private static bool CheckEveryBlockHasCompatibleExit(StaticBlock[] blocks, StaticExit[] exits, out string error)
    {
        for (int i = 0; i < blocks.Length; i++)
        {
            StaticBlock block = blocks[i];
            bool found = false;

            for (int e = 0; e < exits.Length && !found; e++)
            {
                StaticExit exit = exits[e];
                if (exit.Color != block.Color)
                    continue;

                for (int s = 0; s < exit.Stops.Length; s++)
                {
                    StaticExitStop stop = exit.Stops[s];
                    int needed = (stop.Edge == GridEdge.Top || stop.Edge == GridEdge.Bottom) ? block.Width : block.Height;
                    if (stop.Size >= needed)
                    {
                        found = true;
                        break;
                    }
                }
            }

            if (!found)
            {
                error = $"Unsolvable: Block #{block.Id} ({block.Color}, {block.Width}x{block.Height}) has no fitting exit of matching color.";
                return false;
            }
        }

        error = null;
        return true;
    }

    private static int[] CollectGhostExitIndices(StaticExit[] exits)
    {
        var list = new List<int>();
        for (int i = 0; i < exits.Length; i++)
        {
            if (exits[i].IsGhost)
                list.Add(i);
        }
        return list.ToArray();
    }

    private static void BuildZobristTables(
        int blockCount,
        int cellCount,
        StaticExit[] exits,
        out ulong[,] zobristBlock,
        out ulong[][] zobristGhost)
    {
        ulong seed = 0x9E3779B97F4A7C15UL;
        zobristBlock = new ulong[blockCount, cellCount];
        for (int i = 0; i < blockCount; i++)
        {
            for (int p = 0; p < cellCount; p++)
                zobristBlock[i, p] = SplitMix64(ref seed);
        }

        zobristGhost = new ulong[exits.Length][];
        for (int e = 0; e < exits.Length; e++)
        {
            if (!exits[e].IsGhost)
                continue;

            int len = exits[e].Stops.Length;
            zobristGhost[e] = new ulong[len];
            for (int s = 0; s < len; s++)
                zobristGhost[e][s] = SplitMix64(ref seed);
        }
    }

    private static ulong ComputeBlockOnlyHash(short[] positions, ulong[,] zobristBlock)
    {
        ulong h = 0;
        for (int i = 0; i < positions.Length; i++)
        {
            int pos = positions[i];
            if (pos != ExitedPos)
                h ^= zobristBlock[i, pos];
        }
        return h;
    }

    private static ulong ComputeStateHash(
        short[] positions,
        int moveCount,
        StaticBlock[] blocks,
        StaticExit[] exits,
        int[] ghostExitIndices,
        ulong[,] zobristBlock,
        ulong[][] zobristGhost)
    {
        ulong h = ComputeBlockOnlyHash(positions, zobristBlock);
        uint activeColorMask = 0;
        for (int i = 0; i < blocks.Length; i++)
        {
            if (positions[i] != ExitedPos)
                activeColorMask |= 1u << (int)blocks[i].Color;
        }

        for (int g = 0; g < ghostExitIndices.Length; g++)
        {
            int eIdx = ghostExitIndices[g];
            StaticExit ex = exits[eIdx];
            if ((activeColorMask & (uint)ex.ColorBit) == 0)
                continue;

            h ^= zobristGhost[eIdx][moveCount % ex.Stops.Length];
        }

        return h;
    }

    private static ulong SplitMix64(ref ulong state)
    {
        state += 0x9E3779B97F4A7C15UL;
        ulong z = state;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }
}
