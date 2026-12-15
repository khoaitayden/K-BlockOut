using System;

[Serializable]
public class BlockData
{
    public int Id { get; set; }
    public BlockColor Color { get; set; }
    public int X { get; set; }
    public int Y { get; set; }

    public int Width { get; set; }
    public int Height { get; set; }

    public int Right => X + Width - 1;
    public int Top => Y + Height - 1;

    public BlockData() { }

    public BlockData(int id, BlockColor color, int x, int y, int width, int height)
    {
        Id = id;
        Color = color;
        X = x;
        Y = y;
        Width = width;
        Height = height;
    }

    public BlockData Clone()
    {
        return new BlockData(Id, Color, X, Y, Width, Height);
    }

    public bool IsCellOccupied(int cellX, int cellY)
    {
        return cellX >= X && cellX <= Right &&
                cellY >= Y && cellY <= Top;
    }
}