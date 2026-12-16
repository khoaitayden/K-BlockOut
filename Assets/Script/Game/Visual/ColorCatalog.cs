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
    [SerializeField] private List<ColorEntry> _colors = new List<ColorEntry>
    {
        new ColorEntry { blockColor = BlockColor.Red, color = new Color(0.90f, 0.25f, 0.25f, 1f) },
        new ColorEntry { blockColor = BlockColor.Blue, color = new Color(0.25f, 0.50f, 0.95f, 1f) },
        new ColorEntry { blockColor = BlockColor.Green, color = new Color(0.25f, 0.80f, 0.35f, 1f) },
        new ColorEntry { blockColor = BlockColor.Yellow, color = new Color(0.95f, 0.80f, 0.20f, 1f) },
        new ColorEntry { blockColor = BlockColor.Purple, color = new Color(0.65f, 0.30f, 0.85f, 1f) },
        new ColorEntry { blockColor = BlockColor.Orange, color = new Color(0.95f, 0.50f, 0.15f, 1f) }
    };

    public Color WallColor => _wallColor;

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
