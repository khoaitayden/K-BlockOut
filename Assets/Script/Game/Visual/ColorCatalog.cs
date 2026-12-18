using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "ColorCatalog", menuName = "K-BlockOut/Color Catalog")]
public class ColorCatalog : ScriptableObject
{
    [Serializable]
    public struct ColorEntry
    {
        public BlockColor blockColor;
        public Color color;
    }

    [SerializeField] private Color _defaultColor = Color.white;
    [SerializeField] private Color _wallColor = new Color(0.25f, 0.25f, 0.30f, 1f);
    [SerializeField] private Color _blockOutlineColor = new Color(0.024f, 0.024f, 0.031f, 1f);
    [SerializeField] private Color _boardOutlineColor = new Color(0.024f, 0.024f, 0.031f, 1f);

    [Header("Board Background")]
    [SerializeField] private Color _boardCellColorA = new Color(0.18f, 0.20f, 0.25f, 1f);
    [SerializeField] private Color _boardCellColorB = new Color(0.24f, 0.26f, 0.32f, 1f);

    [Header("Key & Lock Colors")]
    [SerializeField] private List<Color> _keyLockColors = new List<Color>
    {
        Color.white,
        new Color(1f, 0.85f, 0.25f, 1f),
        new Color(0.45f, 0.90f, 1f, 1f),
        new Color(1f, 0.55f, 0.85f, 1f)
    };

    [SerializeField] private List<ColorEntry> _colors = new List<ColorEntry>
    {
        new ColorEntry { blockColor = BlockColor.Red, color = new Color(0.90f, 0.25f, 0.25f, 1f) },
        new ColorEntry { blockColor = BlockColor.Blue, color = new Color(0.25f, 0.50f, 0.95f, 1f) },
        new ColorEntry { blockColor = BlockColor.Green, color = new Color(0.25f, 0.80f, 0.35f, 1f) },
        new ColorEntry { blockColor = BlockColor.Yellow, color = new Color(0.95f, 0.80f, 0.20f, 1f) },
        new ColorEntry { blockColor = BlockColor.Purple, color = new Color(0.65f, 0.30f, 0.85f, 1f) },
        new ColorEntry { blockColor = BlockColor.Orange, color = new Color(0.95f, 0.50f, 0.15f, 1f) },
        new ColorEntry { blockColor = BlockColor.Pink, color = new Color(0.98f, 0.45f, 0.72f, 1f) },
        new ColorEntry { blockColor = BlockColor.White, color = Color.white },
        new ColorEntry { blockColor = BlockColor.Magenta, color = Color.magenta },
    };

    public Color WallColor => _wallColor;
    public Color BlockOutlineColor => _blockOutlineColor;
    public Color BoardOutlineColor => _boardOutlineColor;
    public Color BoardCellColorA => _boardCellColorA;
    public Color BoardCellColorB => _boardCellColorB;
    public IReadOnlyList<Color> KeyLockColors => _keyLockColors;

    public static Color GetKeyLockColor(ColorCatalog catalog, int index)
    {
        if (catalog != null && catalog._keyLockColors != null && catalog._keyLockColors.Count > 0)
            return catalog._keyLockColors[Mathf.Abs(index) % catalog._keyLockColors.Count];

        return Color.white;
    }

    public static Color GetRandomKeyLockColor(ColorCatalog catalog)
    {
        if (catalog != null && catalog._keyLockColors != null && catalog._keyLockColors.Count > 0)
            return catalog._keyLockColors[UnityEngine.Random.Range(0, catalog._keyLockColors.Count)];

        return Color.white;
    }

    public Color GetBoardCellColor(int x, int y)
    {
        return ((x + y) & 1) == 0 ? _boardCellColorA : _boardCellColorB;
    }

    public static Color GetBoardCellColor(ColorCatalog catalog, int x, int y)
    {
        if (catalog != null)
            return catalog.GetBoardCellColor(x, y);

        return ((x + y) & 1) == 0
            ? new Color(0.18f, 0.20f, 0.25f, 1f)
            : new Color(0.24f, 0.26f, 0.32f, 1f);
    }

    public Color GetColor(BlockColor blockColor)
    {
        for (int i = 0; i < _colors.Count; i++)
        {
            if (_colors[i].blockColor == blockColor)
                return _colors[i].color;
        }

        return _defaultColor;
    }
}
