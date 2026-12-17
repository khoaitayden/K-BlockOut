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
            LevelName = dto.levelName ?? string.Empty,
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
            levelName = level.LevelName ?? string.Empty,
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
            var keyIds = new List<int>();
            if (block.KeyBlockIds != null)
            {
                for (int i = 0; i < block.KeyBlockIds.Count; i++)
                {
                    int keyId = block.KeyBlockIds[i];
                    if (keyId > 0 && !keyIds.Contains(keyId))
                        keyIds.Add(keyId);
                }
            }

            var blockDto = new BlockJsonDto
            {
                blockId = block.Id,
                color = block.Color.ToString(),
                keyBlockId = keyIds.Count == 1 ? keyIds[0] : 0,
                keyBlockIds = keyIds,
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

        var visitState = new Dictionary<int, int>(byId.Count);
        for (int i = 0; i < blocks.Count; i++)
        {
            BlockData b = blocks[i];
            if (b.KeyBlockIds == null || b.KeyBlockIds.Count == 0)
                continue;

            for (int k = 0; k < b.KeyBlockIds.Count; k++)
            {
                int keyId = b.KeyBlockIds[k];
                if (keyId <= 0)
                    continue;

                if (keyId == b.Id)
                {
                    error = $"Block {b.Id} cannot be locked by itself.";
                    return false;
                }

                if (!byId.ContainsKey(keyId))
                {
                    error = $"Block {b.Id} references missing Key Block {keyId}.";
                    return false;
                }
            }
        }

        for (int i = 0; i < blocks.Count; i++)
        {
            if (HasLockCycle(blocks[i].Id, byId, visitState, out int cycleNodeId))
            {
                error = $"Block {blocks[i].Id} has a circular lock dependency involving Block {cycleNodeId}.";
                return false;
            }
        }

        return true;
    }

    private static bool HasLockCycle(
        int blockId,
        Dictionary<int, BlockData> byId,
        Dictionary<int, int> visitState,
        out int cycleNodeId)
    {
        cycleNodeId = 0;
        if (visitState.TryGetValue(blockId, out int state))
        {
            if (state == 1)
            {
                cycleNodeId = blockId;
                return true;
            }
            return false;
        }

        if (!byId.TryGetValue(blockId, out BlockData block))
            return false;

        visitState[blockId] = 1;

        if (block.KeyBlockIds != null)
        {
            for (int i = 0; i < block.KeyBlockIds.Count; i++)
            {
                int keyId = block.KeyBlockIds[i];
                if (keyId <= 0)
                    continue;

                if (HasLockCycle(keyId, byId, visitState, out cycleNodeId))
                    return true;
            }
        }

        visitState[blockId] = 2;
        return false;
    }

    private static BlockData CreateBlock(BlockJsonDto dto, BlockColor color)
    {
        List<int> keyIds = ExtractKeyBlockIds(dto);

        if (dto.cells != null && dto.cells.Count > 0)
        {
            var cells = new List<CellData>(dto.cells.Count);
            foreach (CellJsonDto cell in dto.cells)
            {
                cells.Add(new CellData(cell.x, cell.y));
            }

            return new BlockData(dto.blockId, color, dto.x, dto.y, cells, keyIds);
        }

        if (dto.width > 0 && dto.height > 0)
            return new BlockData(dto.blockId, color, dto.x, dto.y, dto.width, dto.height, keyIds);

        throw new ArgumentException($"Block {dto.blockId} must define either 'cells' or positive 'width'/'height'.");
    }

    private static List<int> ExtractKeyBlockIds(BlockJsonDto dto)
    {
        var keyIds = new List<int>();
        if (dto.keyBlockIds != null && dto.keyBlockIds.Count > 0)
        {
            for (int i = 0; i < dto.keyBlockIds.Count; i++)
            {
                int id = dto.keyBlockIds[i];
                if (id > 0 && !keyIds.Contains(id))
                    keyIds.Add(id);
            }
            return keyIds;
        }

        if (dto.keyBlockId > 0)
            keyIds.Add(dto.keyBlockId);

        return keyIds;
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
