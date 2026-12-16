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

    private static void ParseExits(LevelJsonDto dto, LevelData level)
    {
        if (dto.exits == null)
            return;

        foreach (ExitJsonDto exitDto in dto.exits)
        {
            GridEdge edge = ParseEdge(exitDto.edge);
            BlockColor color = ParseColor(exitDto.color);

            int edgeLength = (edge == GridEdge.Top || edge == GridEdge.Bottom)
                ? level.Width
                : level.Height;

            if (exitDto.size <= 0 || exitDto.position < 0 || exitDto.position + exitDto.size > edgeLength)
            {
                throw new ArgumentException(
                    $"Exit {exitDto.exitId} ({edge}) span [{exitDto.position}, {exitDto.position + exitDto.size - 1}] is out of bounds for length {edgeLength}.");
            }

            level.Exits.Add(new ExitData(exitDto.exitId, edge, color, exitDto.position, exitDto.size));
        }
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

            return new BlockData(dto.blockId, color, dto.x, dto.y, cells);
        }

        if (dto.width > 0 && dto.height > 0)
            return new BlockData(dto.blockId, color, dto.x, dto.y, dto.width, dto.height);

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
