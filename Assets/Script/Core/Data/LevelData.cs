using System;
using System.Collections.Generic;

[Serializable]
public class LevelData
{
    public string LevelName { get; set; } = string.Empty;

    public int Width { get; set; }
    public int Height { get; set; }
    public float TimeLimitSeconds { get; set; }
    public bool HasTimeLimit => TimeLimitSeconds > 0f;

    public List<ExitData> Exits { get; set; } = new List<ExitData>();
    public List<BlockData> Blocks { get; set; } = new List<BlockData>();

    public LevelData Clone()
    {
        var copy = new LevelData
        {
            LevelName = LevelName,
            Width = Width,
            Height = Height,
            TimeLimitSeconds = TimeLimitSeconds,
            Exits = new List<ExitData>(Exits.Count),
            Blocks = new List<BlockData>(Blocks.Count)
        };

        foreach (var exit in Exits)
            copy.Exits.Add(exit.Clone());

        foreach (var block in Blocks)
            copy.Blocks.Add(block.Clone());

        return copy;
    }
}
