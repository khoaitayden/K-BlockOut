using System;
using System.Collections.Generic;

[Serializable]
public class LevelJsonDto
{
    public string levelName;

    public int width;
    public int height;
    public float timeLimitSeconds;

    public List<ExitJsonDto> exits = new List<ExitJsonDto>();
    public List<BlockJsonDto> blocks = new List<BlockJsonDto>();
}

[Serializable]
public class GhostExitJsonDto
{
    public string edge;
    public int position;
    public int size;
}

[Serializable]
public class ExitJsonDto
{
    public int exitId;
    public string edge;
    public string color;
    public int position;
    public int size;
    public List<GhostExitJsonDto> ghostExit = new List<GhostExitJsonDto>();
}

[Serializable]
public class CellJsonDto
{
    public int x;
    public int y;
}

[Serializable]
public class BlockJsonDto
{
    public int blockId;
    public string color;
    public int keyBlockId;
    public List<int> keyBlockIds = new List<int>();
    public int x;
    public int y;
    //Bottom left

    public int width;
    public int height;
    public List<CellJsonDto> cells = new List<CellJsonDto>();
}
