using System;
using System.Collections.Generic;
using UnityEngine;

public static class LevelParser
{
    public static LevelData Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            throw new ArgumentException("Level JSON is empty.");

        LevelJsonDto dto = JsonUtility.FromJson<LevelJsonDto>(json);
        if (dto == null)
            throw new ArgumentException("Failed to deserialize level JSON.");

        return FromDto(dto);
    }

    public static LevelData FromDto(LevelJsonDto dto)
    {
        if (dto == null)
            throw new ArgumentNullException(nameof(dto));

        if (dto.width <= 0 || dto.height <= 0)
            throw new ArgumentException($"Invalid grid size {dto.width}x{dto.height}.");

        var level = new LevelData
        {
            LevelNumber = dto.levelNumber,
            Width = dto.width,
            Height = dto.height,
            TimeLimitSeconds = dto.timeLimitSeconds
        };

        ParseExits(dto, level);
        ParseBlocks(dto, level);

        return level;
    }

    public static LevelJsonDto ToDto(LevelData level)
    {
        if (level == null)
            throw new ArgumentNullException(nameof(level));

        var dto = new LevelJsonDto
        {
            levelNumber = level.LevelNumber,
            width = level.Width,
            height = level.Height,
            timeLimitSeconds = level.TimeLimitSeconds
        };

        foreach (ExitData exit in level.Exits)
        {
            var exitDto = new ExitJsonDto
            {
                exitId = exit.Id,
                edge = exit.Edge.ToString(),
                color = exit.Color.ToString(),
                position = exit.Position,
                size = exit.Size
            };

            if (exit.GhostExits != null && exit.GhostExits.Count > 0)
            {
                for (int i = 0; i < exit.GhostExits.Count; i++)
                {
                    GhostExitStep step = exit.GhostExits[i];
                    exitDto.ghostExit.Add(new GhostExitJsonDto
                    {
                        edge = step.Edge.ToString(),
                        position = step.Position,
                        size = step.Size
                    });
                }
            }

            dto.exits.Add(exitDto);
        }

        foreach (BlockData block in level.Blocks)
        {
            var blockDto = new BlockJsonDto
            {
                blockId = block.Id,
                color = block.Color.ToString(),
                keyBlockId = block.KeyBlockId,
                x = block.X,
                y = block.Y,
                width = block.Width,
                height = block.Height
            };

            foreach (CellData cell in block.Cells)
            {
                blockDto.cells.Add(new CellJsonDto { x = cell.X, y = cell.Y });
            }

            dto.blocks.Add(blockDto);
        }

        return dto;
    }

    public static string ToJson(LevelData level, bool prettyPrint = true)
    {
        LevelJsonDto dto = ToDto(level);
        return JsonUtility.ToJson(dto, prettyPrint);
    }

    private static void ParseExits(LevelJsonDto dto, LevelData level)
    {
        if (dto.exits == null)
            return;

        foreach (ExitJsonDto exitDto in dto.exits)
        {
            BlockColor color = ParseColor(exitDto.color);

            if (exitDto.ghostExit != null && exitDto.ghostExit.Count > 0)
            {
                var steps = new List<GhostExitStep>(exitDto.ghostExit.Count);
                for (int i = 0; i < exitDto.ghostExit.Count; i++)
                {
                    GhostExitJsonDto stepDto = exitDto.ghostExit[i];
                    GridEdge stepEdge = ParseEdge(stepDto.edge);
                    ValidateExitSpan(level, exitDto.exitId, stepEdge, stepDto.position, stepDto.size);
                    steps.Add(new GhostExitStep(stepEdge, stepDto.position, stepDto.size));
                }

                level.Exits.Add(new ExitData(
                    exitDto.exitId,
                    steps[0].Edge,
                    color,
                    steps[0].Position,
                    steps[0].Size,
                    steps));
            }
            else
            {
                GridEdge edge = ParseEdge(exitDto.edge);
                ValidateExitSpan(level, exitDto.exitId, edge, exitDto.position, exitDto.size);
                level.Exits.Add(new ExitData(exitDto.exitId, edge, color, exitDto.position, exitDto.size));
            }
        }

        ValidateExitOverlaps(level.Exits);
    }

    private static void ValidateExitSpan(LevelData level, int exitId, GridEdge edge, int position, int size)
    {
        int edgeLength = (edge == GridEdge.Top || edge == GridEdge.Bottom)
            ? level.Width
            : level.Height;

        if (size <= 0 || position < 0 || position + size > edgeLength)
        {
            throw new ArgumentException(
                $"Exit {exitId} ({edge}) span [{position}, {position + size - 1}] is out of bounds for length {edgeLength}.");
        }
    }

    private static void ValidateExitOverlaps(List<ExitData> exits)
    {
        for (int i = 0; i < exits.Count; i++)
        {
            ExitData a = exits[i];
            for (int j = i + 1; j < exits.Count; j++)
            {
                ExitData b = exits[j];

                if (ExitsOverlap(a.Edge, a.Position, a.Size, b.Edge, b.Position, b.Size))
                    throw new ArgumentException($"Exit {a.Id} overlaps Exit {b.Id} on {a.Edge}.");

                if (a.IsGhostExit && !b.IsGhostExit && GhostStopsOverlapExit(a.GhostExits, b.Edge, b.Position, b.Size))
                    throw new ArgumentException($"Ghost Exit {a.Id} overlaps normal Exit {b.Id} along its path.");

                if (b.IsGhostExit && !a.IsGhostExit && GhostStopsOverlapExit(b.GhostExits, a.Edge, a.Position, a.Size))
                    throw new ArgumentException($"Ghost Exit {b.Id} overlaps normal Exit {a.Id} along its path.");
            }
        }
    }

    public static bool GhostStopsOverlapExit(IReadOnlyList<GhostExitStep> ghostStops, GridEdge edge, int position, int size)
    {
        for (int i = 0; i < ghostStops.Count; i++)
        {
            GhostExitStep step = ghostStops[i];
            if (ExitsOverlap(step.Edge, step.Position, step.Size, edge, position, size))
                return true;
        }
        return false;
    }

    public static bool ExitsOverlap(GridEdge edgeA, int posA, int sizeA, GridEdge edgeB, int posB, int sizeB)
    {
        if (edgeA != edgeB)
            return false;

        int endA = posA + sizeA - 1;
        int endB = posB + sizeB - 1;
        return posA <= endB && endA >= posB;
    }

    private static void ParseBlocks(LevelJsonDto dto, LevelData level)
    {
        if (dto.blocks == null)
            return;

        bool[,] occupied = new bool[level.Width, level.Height];

        foreach (BlockJsonDto blockDto in dto.blocks)
        {
            BlockColor color = ParseColor(blockDto.color);
            BlockData block = CreateBlock(blockDto, color);

            foreach (CellData cell in block.Cells)
            {
                int worldX = block.X + cell.X;
                int worldY = block.Y + cell.Y;

                if (worldX < 0 || worldX >= level.Width || worldY < 0 || worldY >= level.Height)
                {
                    throw new ArgumentException(
                        $"Block {block.Id} cell ({worldX}, {worldY}) is outside {level.Width}x{level.Height} grid.");
                }

                if (occupied[worldX, worldY])
                {
                    throw new ArgumentException(
                        $"Block {block.Id} overlaps another block at ({worldX}, {worldY}).");
                }

                occupied[worldX, worldY] = true;
            }

            level.Blocks.Add(block);
        }

        if (!ValidateBlockLocks(level.Blocks, out string lockError))
            throw new ArgumentException(lockError);
    }

    public static bool ValidateBlockLocks(IReadOnlyList<BlockData> blocks, out string error)
    {
        error = null;
        if (blocks == null || blocks.Count == 0)
            return true;

        var byId = new Dictionary<int, BlockData>(blocks.Count);
        for (int i = 0; i < blocks.Count; i++)
        {
            BlockData b = blocks[i];
            if (!byId.ContainsKey(b.Id))
                byId.Add(b.Id, b);
        }

        for (int i = 0; i < blocks.Count; i++)
        {
            BlockData b = blocks[i];
            if (b.KeyBlockId <= 0)
                continue;

            if (b.KeyBlockId == b.Id)
            {
                error = $"Block {b.Id} cannot be locked by itself.";
                return false;
            }

            if (!byId.ContainsKey(b.KeyBlockId))
            {
                error = $"Block {b.Id} references missing Key Block {b.KeyBlockId}.";
                return false;
            }

            var visited = new HashSet<int> { b.Id };
            int currKeyId = b.KeyBlockId;
            while (currKeyId > 0 && byId.TryGetValue(currKeyId, out BlockData keyBlock))
            {
                if (!visited.Add(keyBlock.Id))
                {
                    error = $"Block {b.Id} has a circular lock dependency with Block {keyBlock.Id}.";
                    return false;
                }

                currKeyId = keyBlock.KeyBlockId;
            }
        }

        return true;
    }

    private static BlockData CreateBlock(BlockJsonDto dto, BlockColor color)
    {
        if (dto.cells != null && dto.cells.Count > 0)
        {
            var cells = new List<CellData>(dto.cells.Count);
            foreach (CellJsonDto cell in dto.cells)
            {
                cells.Add(new CellData(cell.x, cell.y));
            }

            return new BlockData(dto.blockId, color, dto.x, dto.y, cells, dto.keyBlockId);
        }

        if (dto.width > 0 && dto.height > 0)
            return new BlockData(dto.blockId, color, dto.x, dto.y, dto.width, dto.height, dto.keyBlockId);

        throw new ArgumentException($"Block {dto.blockId} must define either 'cells' or positive 'width'/'height'.");
    }

    private static GridEdge ParseEdge(string value)
    {
        GridEdge edge;
        if (!Enum.TryParse(value, true, out edge) || !Enum.IsDefined(typeof(GridEdge), edge))
            throw new ArgumentException($"Invalid edge: '{value}'.");

        return edge;
    }

    private static BlockColor ParseColor(string value)
    {
        BlockColor color;
        if (!Enum.TryParse(value, true, out color) || !Enum.IsDefined(typeof(BlockColor), color) || color == BlockColor.None)
            throw new ArgumentException($"Invalid color: '{value}'.");

        return color;
    }
}
