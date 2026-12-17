using System;
using System.Collections.Generic;

[Serializable]
public class BlockData
{
    public int Id { get; set; }
    public BlockColor Color { get; set; }
    public List<int> KeyBlockIds { get; set; } = new List<int>();
    public int X { get; set; }
    public int Y { get; set; }

    public int Width { get; set; }
    public int Height { get; set; }
    
    public List<CellData> Cells { get; set; } = new List<CellData>();

    public int Right => X + Width - 1;
    public int Top => Y + Height - 1;

    public BlockData() { }

    public BlockData(int id, BlockColor color, int x, int y, int width, int height, IEnumerable<int> keyBlockIds = null)
    {
        Id = id;
        Color = color;
        SetKeyBlockIds(keyBlockIds);
        X = x;
        Y = y;
        Width = width;
        Height = height;

        Cells = new List<CellData>(width * height);
        for (int dy = 0; dy < height; dy++)
        {
            for (int dx = 0; dx < width; dx++)
            {
                Cells.Add(new CellData(dx, dy));
            }
        }
    }

    public BlockData(int id, BlockColor color, int x, int y, IEnumerable<CellData> cells, IEnumerable<int> keyBlockIds = null)
    {
        Id = id;
        Color = color;
        SetKeyBlockIds(keyBlockIds);
        X = x;
        Y = y;
        SetCells(cells);
    }

    public void SetKeyBlockIds(IEnumerable<int> keyBlockIds)
    {
        KeyBlockIds = new List<int>();
        if (keyBlockIds == null)
            return;

        foreach (int keyId in keyBlockIds)
        {
            if (keyId > 0 && !KeyBlockIds.Contains(keyId))
                KeyBlockIds.Add(keyId);
        }
    }

    public void SetCells(IEnumerable<CellData> cells)
    {
        Cells = new List<CellData>();
        if (cells == null)
        {
            Width = 0;
            Height = 0;
            return;
        }

        int minX = int.MaxValue;
        int minY = int.MaxValue;
        int maxX = int.MinValue;
        int maxY = int.MinValue;

        foreach (var cell in cells)
        {
            if (cell.X < minX) minX = cell.X;
            if (cell.Y < minY) minY = cell.Y;
            if (cell.X > maxX) maxX = cell.X;
            if (cell.Y > maxY) maxY = cell.Y;
            Cells.Add(cell);
        }

        if (Cells.Count == 0)
        {
            Width = 0;
            Height = 0;
            return;
        }

        if (minX != 0 || minY != 0)
        {
            X += minX;
            Y += minY;
            for (int i = 0; i < Cells.Count; i++)
            {
                Cells[i] = new CellData(Cells[i].X - minX, Cells[i].Y - minY);
            }
        }

        Width = maxX - minX + 1;
        Height = maxY - minY + 1;
    }

    public BlockData Clone()
    {
        var copy = new BlockData
        {
            Id = Id,
            Color = Color,
            KeyBlockIds = KeyBlockIds != null ? new List<int>(KeyBlockIds) : new List<int>(),
            X = X,
            Y = Y,
            Width = Width,
            Height = Height,
            Cells = new List<CellData>(Cells)
        };
        return copy;
    }

    public bool IsCellOccupied(int cellX, int cellY)
    {
        int localX = cellX - X;
        int localY = cellY - Y;

        for (int i = 0; i < Cells.Count; i++)
        {
            if (Cells[i].X == localX && Cells[i].Y == localY)
                return true;
        }

        return false;
    }
}