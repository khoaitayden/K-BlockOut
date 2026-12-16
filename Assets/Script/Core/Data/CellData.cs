using System;

[Serializable]
public struct CellData :
{
    public int X { get; set; }
    public int Y { get; set; }

    public CellData(int x, int y)
    {
        X = x;
        Y = y;
    }
}
