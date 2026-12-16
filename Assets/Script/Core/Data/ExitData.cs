using System;
using System.Collections.Generic;

[Serializable]
public struct GhostExitStep
{
    public GridEdge Edge;
    public int Position;
    public int Size;

    public GhostExitStep(GridEdge edge, int position, int size)
    {
        Edge = edge;
        Position = position;
        Size = size;
    }
}

[Serializable]
public class ExitData
{
    public int Id { get; set; }
    public GridEdge Edge { get; set; }
    public BlockColor Color { get; set; }

    public int Position { get; set; }
    public int Size { get; set; }

    public List<GhostExitStep> GhostExits { get; set; } = new List<GhostExitStep>();
    public int GhostIndex { get; set; }
    public int GhostDirection { get; set; } = 1;

    public int EndPosition => Position + Size - 1;
    public bool IsGhostExit => GhostExits != null && GhostExits.Count > 1;

    public ExitData() { }

    public ExitData(
        int id,
        GridEdge edge,
        BlockColor color,
        int position,
        int size,
        IEnumerable<GhostExitStep> ghostExits = null,
        int ghostIndex = 0,
        int ghostDirection = 1)
    {
        Id = id;
        Edge = edge;
        Color = color;
        Position = position;
        Size = size;

        if (ghostExits != null)
            GhostExits.AddRange(ghostExits);

        if (GhostExits.Count > 0)
        {
            GhostIndex = Math.Clamp(ghostIndex, 0, GhostExits.Count - 1);
            GhostDirection = ghostDirection < 0 ? -1 : 1;
            ApplyGhostStep(GhostExits[GhostIndex]);
        }
        else
        {
            GhostIndex = 0;
            GhostDirection = 1;
        }
    }

    public ExitData Clone()
    {
        return new ExitData(Id, Edge, Color, Position, Size, GhostExits, GhostIndex, GhostDirection);
    }

    public bool AdvanceGhostStep()
    {
        if (!IsGhostExit)
            return false;

        int next = GhostIndex + GhostDirection;
        if (next >= GhostExits.Count)
        {
            GhostDirection = -1;
            next = GhostExits.Count - 2;
        }
        else if (next < 0)
        {
            GhostDirection = 1;
            next = 1;
        }

        GhostIndex = next;
        ApplyGhostStep(GhostExits[GhostIndex]);
        return true;
    }

    public bool FitsSpan(int blockStart, int blockLength)
    {
        int blockEnd = blockStart + blockLength - 1;
        return blockStart >= Position && blockEnd <= EndPosition;
    }

    private void ApplyGhostStep(GhostExitStep step)
    {
        Edge = step.Edge;
        Position = step.Position;
        Size = step.Size;
    }
}