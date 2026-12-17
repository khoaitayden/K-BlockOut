using System.Collections.Generic;

public struct MoveStep
{
    public MoveDirection Direction;
    public int Steps;

    public MoveStep(MoveDirection direction, int steps)
    {
        Direction = direction;
        Steps = steps;
    }
}

public class SnapTarget
{
    public int X { get; }
    public int Y { get; }
    public bool IsExit { get; }
    public List<MoveStep> Path { get; }

    public SnapTarget(int x, int y, bool isExit, List<MoveStep> path)
    {
        X = x;
        Y = y;
        IsExit = isExit;
        Path = path;
    }
}

public static class MathGrid
{
    private static readonly MoveDirection[] AllDirections =
    {
        MoveDirection.Up,
        MoveDirection.Down,
        MoveDirection.Left,
        MoveDirection.Right
    };

    public static List<SnapTarget> GetReachableTargets(BoardState board, int blockId)
    {
        var targets = new List<SnapTarget>();
        if (board == null)
            return targets;

        BlockData block = board.GetBlock(blockId);
        if (block == null)
            return targets;

        var start = new SnapTarget(block.X, block.Y, false, new List<MoveStep>());
        targets.Add(start);
        if (board.IsBlockLocked(blockId))
            return targets;

        bool[,] visited = new bool[board.Width, board.Height];
        var queue = new Queue<SnapTarget>();

        visited[block.X, block.Y] = true;
        queue.Enqueue(start);

        while (queue.Count > 0)
        {
            SnapTarget current = queue.Dequeue();

            for (int i = 0; i < AllDirections.Length; i++)
            {
                MoveDirection dir = AllDirections[i];
                GetStep(dir, out int dx, out int dy);
                int nx = current.X + dx;
                int ny = current.Y + dy;

                if (CanPlaceInside(board, block, nx, ny))
                {
                    if (!visited[nx, ny])
                    {
                        visited[nx, ny] = true;
                        var next = new SnapTarget(nx, ny, false, AppendStep(current.Path, dir));
                        queue.Enqueue(next);
                        targets.Add(next);
                    }
                }
                else if (CanExitFrom(board, block, current.X, current.Y, dir))
                {
                    targets.Add(new SnapTarget(nx, ny, true, AppendStep(current.Path, dir)));
                }
            }
        }

        return targets;
    }

    public static SnapTarget FindClosestTarget(List<SnapTarget> targets, float floatGridX, float floatGridY)
    {
        if (targets == null || targets.Count == 0)
            return null;

        SnapTarget best = targets[0];
        float bestDistSq = DistanceSq(best, floatGridX, floatGridY);

        for (int i = 1; i < targets.Count; i++)
        {
            SnapTarget candidate = targets[i];
            float distSq = DistanceSq(candidate, floatGridX, floatGridY);
            if (distSq < bestDistSq)
            {
                bestDistSq = distSq;
                best = candidate;
            }
        }

        return best;
    }

    private static float DistanceSq(SnapTarget target, float x, float y)
    {
        float dx = target.X - x;
        float dy = target.Y - y;
        return dx * dx + dy * dy;
    }

    private static bool CanPlaceInside(BoardState board, BlockData block, int targetX, int targetY)
    {
        for (int i = 0; i < block.Cells.Count; i++)
        {
            int wx = targetX + block.Cells[i].X;
            int wy = targetY + block.Cells[i].Y;

            if (wx < 0 || wx >= board.Width || wy < 0 || wy >= board.Height)
                return false;

            int occupant = board.GetBlockIdAt(wx, wy);
            if (occupant != -1 && occupant != block.Id)
                return false;
        }

        return true;
    }

    private static bool CanExitFrom(BoardState board, BlockData block, int x, int y, MoveDirection dir)
    {
        if (!HasMatchingExit(board, block, x, y, dir))
            return false;

        GetStep(dir, out int dx, out int dy);
        for (int step = 1; ; step++)
        {
            bool anyInside = false;

            for (int i = 0; i < block.Cells.Count; i++)
            {
                int nx = x + block.Cells[i].X + dx * step;
                int ny = y + block.Cells[i].Y + dy * step;

                if (nx < 0 || nx >= board.Width || ny < 0 || ny >= board.Height)
                    continue;

                anyInside = true;
                int occupant = board.GetBlockIdAt(nx, ny);
                if (occupant != -1 && occupant != block.Id)
                    return false;
            }

            if (!anyInside)
                return true;
        }
    }

    private static bool HasMatchingExit(BoardState board, BlockData block, int x, int y, MoveDirection dir)
    {
        GridEdge edge = (GridEdge)dir;
        bool vertical = dir == MoveDirection.Up || dir == MoveDirection.Down;
        int spanStart = vertical ? x : y;
        int spanLength = vertical ? block.Width : block.Height;

        for (int i = 0; i < board.Exits.Count; i++)
        {
            ExitData exit = board.Exits[i];
            if (exit.Edge == edge && exit.Color == block.Color && exit.FitsSpan(spanStart, spanLength))
                return true;
        }

        return false;
    }

    private static List<MoveStep> AppendStep(List<MoveStep> path, MoveDirection dir)
    {
        var copy = new List<MoveStep>(path);
        if (copy.Count > 0 && copy[copy.Count - 1].Direction == dir)
        {
            MoveStep last = copy[copy.Count - 1];
            copy[copy.Count - 1] = new MoveStep(dir, last.Steps + 1);
        }
        else
        {
            copy.Add(new MoveStep(dir, 1));
        }

        return copy;
    }

    private static void GetStep(MoveDirection dir, out int dx, out int dy)
    {
        dx = dir == MoveDirection.Right ? 1 : dir == MoveDirection.Left ? -1 : 0;
        dy = dir == MoveDirection.Up ? 1 : dir == MoveDirection.Down ? -1 : 0;
    }
}
