using System;
using System.Collections.Generic;
using UnityEngine;

public class LevelManager : MonoBehaviour
{
    [SerializeField] private List<TextAsset> _levelJsons = new List<TextAsset>();

    public int LevelCount => _levelJsons.Count;
    public int CurrentLevelIndex { get; private set; }
    public bool HasNextLevel => CurrentLevelIndex + 1 < _levelJsons.Count;

    public LevelData LoadLevel(int index)
    {
        if (index < 0 || index >= _levelJsons.Count)
            throw new ArgumentOutOfRangeException(nameof(index), $"Level index {index} is out of range (0..{_levelJsons.Count - 1}).");

        TextAsset jsonAsset = _levelJsons[index];
        if (jsonAsset == null)
            throw new InvalidOperationException($"Level JSON at index {index} is not assigned in LevelManager.");

        CurrentLevelIndex = index;
        return LevelParser.Parse(jsonAsset.text);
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
