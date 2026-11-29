using System;
using System.Collections.Generic;
using ArrowPuzzle.Core.Model;
using UnityEngine;

namespace ArrowPuzzle.Services.Levels
{
    [Serializable]
    public sealed class LevelBundleDto
    {
        public List<LevelDefinition> levels = new List<LevelDefinition>();
    }

    public interface ILevelRepository
    {
        int TotalLevels { get; }
        LevelDefinition GetLevel(int levelId);
        IReadOnlyList<LevelDefinition> GetChapterLevels(int chapter);
    }

    /// <summary>
    /// Loads levels from Resources/Levels/levels_bundle.json with a built-in 10-level
    /// vertical slice fallback when the full 520-level bundle is not yet generated.
    /// </summary>
    public sealed class JsonLevelRepository : ILevelRepository
    {
        private readonly List<LevelDefinition> _levels = new List<LevelDefinition>();
        private readonly Dictionary<int, LevelDefinition> _byId = new Dictionary<int, LevelDefinition>();

        public int TotalLevels => _levels.Count;

        public JsonLevelRepository(string resourcePath = "Levels/levels_bundle")
        {
            var asset = Resources.Load<TextAsset>(resourcePath);
            if (asset != null && !string.IsNullOrWhiteSpace(asset.text))
            {
                var dto = JsonUtility.FromJson<LevelBundleDto>(asset.text);
                if (dto != null && dto.levels != null && dto.levels.Count > 0)
                {
                    SetLevels(dto.levels);
                    return;
                }
            }

            SetLevels(BuildVerticalSliceLevels());
        }

        private void SetLevels(List<LevelDefinition> list)
        {
            _levels.Clear();
            _byId.Clear();
            _levels.AddRange(list);
            _levels.Sort((a, b) => a.id.CompareTo(b.id));
            foreach (var lvl in _levels)
            {
                _byId[lvl.id] = lvl;
            }
        }

        public LevelDefinition GetLevel(int levelId)
        {
            if (_byId.TryGetValue(levelId, out var level)) return level;
            return _levels.Count > 0 ? _levels[0] : null;
        }

        public IReadOnlyList<LevelDefinition> GetChapterLevels(int chapter)
        {
            var result = new List<LevelDefinition>();
            for (int i = 0; i < _levels.Count; i++)
            {
                if (_levels[i].chapter == chapter) result.Add(_levels[i]);
            }
            return result;
        }

        private static List<LevelDefinition> BuildVerticalSliceLevels()
        {
            return new List<LevelDefinition>
            {
                // Level 1: Gentle 4x4 3-arrow chain
                new LevelDefinition
                {
                    id = 1, chapter = 1, width = 4, height = 4, parMoves = 3, difficultyScore = 10f,
                    cells =
                    {
                        new CellDefinition { x = 0, y = 2, type = "Arrow", dir = "Right", colorId = 0 },
                        new CellDefinition { x = 3, y = 2, type = "Arrow", dir = "Down", colorId = 1 },
                        new CellDefinition { x = 3, y = 0, type = "Arrow", dir = "Right", colorId = 2 }
                    }
                },
                // Level 2: 4x4 4-arrow pinwheel
                new LevelDefinition
                {
                    id = 2, chapter = 1, width = 4, height = 4, parMoves = 4, difficultyScore = 14f,
                    cells =
                    {
                        new CellDefinition { x = 1, y = 3, type = "Arrow", dir = "Right", colorId = 0 },
                        new CellDefinition { x = 3, y = 3, type = "Arrow", dir = "Up", colorId = 1 },
                        new CellDefinition { x = 1, y = 1, type = "Arrow", dir = "Up", colorId = 2 },
                        new CellDefinition { x = 0, y = 1, type = "Arrow", dir = "Right", colorId = 3 }
                    }
                },
                // Level 3: 5x5 with Blocker corridor
                new LevelDefinition
                {
                    id = 3, chapter = 1, width = 5, height = 5, parMoves = 5, difficultyScore = 18f,
                    cells =
                    {
                        new CellDefinition { x = 2, y = 2, type = "Blocker" },
                        new CellDefinition { x = 0, y = 2, type = "Arrow", dir = "Up", colorId = 0 },
                        new CellDefinition { x = 0, y = 4, type = "Arrow", dir = "Right", colorId = 1 },
                        new CellDefinition { x = 3, y = 4, type = "Arrow", dir = "Up", colorId = 2 },
                        new CellDefinition { x = 4, y = 1, type = "Arrow", dir = "Left", colorId = 3 },
                        new CellDefinition { x = 1, y = 1, type = "Arrow", dir = "Down", colorId = 4 }
                    }
                },
                // Level 4: TurnCW introduction
                new LevelDefinition
                {
                    id = 4, chapter = 1, width = 5, height = 5, parMoves = 4, difficultyScore = 22f,
                    cells =
                    {
                        new CellDefinition { x = 0, y = 2, type = "Arrow", dir = "Right", colorId = 0 },
                        new CellDefinition { x = 2, y = 2, type = "TurnCW" },
                        new CellDefinition { x = 4, y = 2, type = "Blocker" },
                        new CellDefinition { x = 2, y = 0, type = "Arrow", dir = "Right", colorId = 1 },
                        new CellDefinition { x = 1, y = 4, type = "Arrow", dir = "Up", colorId = 2 },
                        new CellDefinition { x = 4, y = 4, type = "Arrow", dir = "Left", colorId = 3 }
                    }
                },
                // Level 5: Lock & Key introduction
                new LevelDefinition
                {
                    id = 5, chapter = 1, width = 5, height = 5, parMoves = 4, difficultyScore = 25f,
                    cells =
                    {
                        new CellDefinition { x = 0, y = 1, type = "Arrow", dir = "Left", colorId = 2, tag = "K1" },
                        new CellDefinition { x = 2, y = 3, type = "Arrow", dir = "Up", colorId = 0, lockTag = "K1" },
                        new CellDefinition { x = 2, y = 1, type = "Arrow", dir = "Up", colorId = 1 },
                        new CellDefinition { x = 4, y = 3, type = "Arrow", dir = "Left", colorId = 3 }
                    }
                },
                // Level 6: Fragile Bridge introduction
                new LevelDefinition
                {
                    id = 6, chapter = 1, width = 5, height = 5, parMoves = 4, difficultyScore = 28f,
                    cells =
                    {
                        new CellDefinition { x = 2, y = 2, type = "FragileBridge" },
                        new CellDefinition { x = 2, y = 0, type = "Arrow", dir = "Up", colorId = 0 },
                        new CellDefinition { x = 2, y = 4, type = "Arrow", dir = "Right", colorId = 1 },
                        new CellDefinition { x = 0, y = 3, type = "Arrow", dir = "Right", colorId = 2 },
                        new CellDefinition { x = 4, y = 1, type = "Arrow", dir = "Down", colorId = 3 }
                    }
                },
                // Level 7: Portal Pair introduction
                new LevelDefinition
                {
                    id = 7, chapter = 1, width = 5, height = 5, parMoves = 4, difficultyScore = 30f,
                    cells =
                    {
                        new CellDefinition { x = 2, y = 0, type = "Portal", tag = "A" },
                        new CellDefinition { x = 2, y = 4, type = "Portal", tag = "A" },
                        new CellDefinition { x = 0, y = 0, type = "Arrow", dir = "Right", colorId = 3 },
                        new CellDefinition { x = 4, y = 4, type = "Arrow", dir = "Up", colorId = 1 },
                        new CellDefinition { x = 4, y = 0, type = "Blocker" },
                        new CellDefinition { x = 1, y = 2, type = "Arrow", dir = "Left", colorId = 0 },
                        new CellDefinition { x = 3, y = 2, type = "Arrow", dir = "Right", colorId = 4 }
                    }
                },
                // Level 8: 6x6 multi-chain
                new LevelDefinition
                {
                    id = 8, chapter = 1, width = 6, height = 6, parMoves = 6, difficultyScore = 34f,
                    cells =
                    {
                        new CellDefinition { x = 0, y = 3, type = "Arrow", dir = "Right", colorId = 0 },
                        new CellDefinition { x = 2, y = 3, type = "Arrow", dir = "Down", colorId = 1 },
                        new CellDefinition { x = 2, y = 1, type = "Arrow", dir = "Right", colorId = 2 },
                        new CellDefinition { x = 4, y = 1, type = "Arrow", dir = "Up", colorId = 3 },
                        new CellDefinition { x = 4, y = 4, type = "Arrow", dir = "Left", colorId = 4 },
                        new CellDefinition { x = 1, y = 4, type = "Arrow", dir = "Up", colorId = 0 }
                    }
                },
                // Level 9: 6x6 TurnCCW + Blocker
                new LevelDefinition
                {
                    id = 9, chapter = 1, width = 6, height = 6, parMoves = 5, difficultyScore = 38f,
                    cells =
                    {
                        new CellDefinition { x = 1, y = 1, type = "Arrow", dir = "Right", colorId = 0 },
                        new CellDefinition { x = 4, y = 1, type = "TurnCCW" },
                        new CellDefinition { x = 5, y = 1, type = "Blocker" },
                        new CellDefinition { x = 4, y = 4, type = "Arrow", dir = "Right", colorId = 1 },
                        new CellDefinition { x = 2, y = 4, type = "Arrow", dir = "Down", colorId = 2 },
                        new CellDefinition { x = 2, y = 2, type = "Arrow", dir = "Left", colorId = 3 },
                        new CellDefinition { x = 0, y = 5, type = "Arrow", dir = "Up", colorId = 4 }
                    }
                },
                // Level 10: Vertical Slice Finale (Lock + TurnCW + Portal)
                new LevelDefinition
                {
                    id = 10, chapter = 1, width = 6, height = 6, parMoves = 6, difficultyScore = 44f,
                    cells =
                    {
                        new CellDefinition { x = 1, y = 0, type = "Arrow", dir = "Up", colorId = 2, tag = "K1" },
                        new CellDefinition { x = 1, y = 3, type = "TurnCW" },
                        new CellDefinition { x = 4, y = 3, type = "Arrow", dir = "Down", colorId = 1 },
                        new CellDefinition { x = 4, y = 1, type = "Arrow", dir = "Right", colorId = 3 },
                        new CellDefinition { x = 2, y = 5, type = "Arrow", dir = "Up", colorId = 0, lockTag = "K1" },
                        new CellDefinition { x = 0, y = 4, type = "Arrow", dir = "Left", colorId = 4 },
                        new CellDefinition { x = 5, y = 5, type = "Arrow", dir = "Right", colorId = 1 }
                    }
                }
            };
        }
    }
}
