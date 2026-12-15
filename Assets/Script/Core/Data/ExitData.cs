using System;

[Serializable]
public class ExitData
{
    public int Id { get; set; }
    public GridEdge Edge { get; set; }
    public BlockColor Color { get; set; }

    public int Position { get; set; }
    public int Size { get; set; }

    public int EndPosition => Position + Size - 1;

    public ExitData() { }

    public ExitData(int id, GridEdge edge, BlockColor color, int position, int size)
    {
        Id = id;
        Edge = edge;
        Color = color;
        Position = position;
        Size = size;
    }

    public ExitData Clone()
    {
        return new ExitData(Id, Edge, Color, Position, Size);
    }

    public bool FitsSpan(int blockStart, int blockLength)
    {
        int blockEnd = blockStart + blockLength - 1;
        return blockStart >= Position && blockEnd <= EndPosition;
    }
}