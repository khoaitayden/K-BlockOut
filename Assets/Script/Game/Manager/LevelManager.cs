using System;
using System.Collections.Generic;
using UnityEngine;

public class LevelManager : MonoBehaviour
{
    [Serializable]
    private class LevelNameDto
    {
        public string levelName;
    }

    [SerializeField] private List<TextAsset> _levelJsons = new List<TextAsset>();

    public int LevelCount => _levelJsons.Count;
    public int CurrentLevelIndex { get; private set; }
    public string CurrentLevelName { get; private set; } = string.Empty;
    public bool HasNextLevel => CurrentLevelIndex + 1 < _levelJsons.Count;

    public LevelData LoadLevel(int index)
    {
        if (index < 0 || index >= _levelJsons.Count)
            throw new ArgumentOutOfRangeException(nameof(index), $"Level index {index} is out of range (0..{_levelJsons.Count - 1}).");

        TextAsset jsonAsset = _levelJsons[index];
        if (jsonAsset == null)
            throw new InvalidOperationException($"Level JSON at index {index} is not assigned in LevelManager.");

        LevelData level = LevelParser.Parse(jsonAsset.text);
        if (string.IsNullOrWhiteSpace(level.LevelName))
            level.LevelName = jsonAsset.name;

        CurrentLevelIndex = index;
        CurrentLevelName = level.LevelName;
        return level;
    }

    public int FindLevelIndex(string levelName)
    {
        if (string.IsNullOrWhiteSpace(levelName))
            return -1;

        string target = levelName.Trim();
        for (int i = 0; i < _levelJsons.Count; i++)
        {
            TextAsset asset = _levelJsons[i];
            if (asset == null)
                continue;

            LevelNameDto dto = JsonUtility.FromJson<LevelNameDto>(asset.text);
            string candidate = (dto != null && !string.IsNullOrWhiteSpace(dto.levelName))
                ? dto.levelName.Trim()
                : asset.name;

            if (string.Equals(candidate, target, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(asset.name, target, StringComparison.OrdinalIgnoreCase))
                return i;
        }

        return -1;
    }

    public LevelData LoadLevel(string levelName)
    {
        int index = FindLevelIndex(levelName);
        if (index < 0)
            throw new ArgumentException($"Level '{levelName}' was not found in LevelManager.", nameof(levelName));

        return LoadLevel(index);
    }

    public LevelData LoadCurrentLevel()
    {
        return LoadLevel(CurrentLevelIndex);
    }

    public LevelData LoadNextLevel()
    {
        return LoadLevel(CurrentLevelIndex + 1);
    }
}
