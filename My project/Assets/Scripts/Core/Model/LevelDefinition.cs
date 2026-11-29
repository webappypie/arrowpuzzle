using System;
using System.Collections.Generic;

namespace ArrowPuzzle.Core.Model
{
    /// <summary>
    /// Serializable data-transfer object representing a single level in JSON.
    /// </summary>
    [Serializable]
    public sealed class LevelDefinition
    {
        public int id;
        public int chapter;
        public int width;
        public int height;
        public int parMoves;
        public float difficultyScore;
        public string fingerprint = string.Empty;
        public List<CellDefinition> cells = new List<CellDefinition>();

        public bool IsValidStructure(out string error)
        {
            if (width < 2 || width > 12 || height < 2 || height > 12)
            {
                error = $"Invalid board dimensions {width}x{height}.";
                return false;
            }

            if (cells == null || cells.Count == 0)
            {
                error = "Level has no cells.";
                return false;
            }

            var occupied = new HashSet<CellCoord>();
            int arrowCount = 0;
            var portalCounts = new Dictionary<string, int>(StringComparer.Ordinal);

            foreach (var cell in cells)
            {
                if (cell.x < 0 || cell.x >= width || cell.y < 0 || cell.y >= height)
                {
                    error = $"Cell ({cell.x},{cell.y}) is out of bounds {width}x{height}.";
                    return false;
                }

                var coord = new CellCoord(cell.x, cell.y);
                if (!occupied.Add(coord))
                {
                    error = $"Duplicate cell at {coord}.";
                    return false;
                }

                if (string.Equals(cell.type, "Arrow", StringComparison.OrdinalIgnoreCase))
                {
                    arrowCount++;
                    if (!Enum.TryParse<Direction>(cell.dir, true, out _))
                    {
                        error = $"Invalid arrow direction '{cell.dir}' at {coord}.";
                        return false;
                    }
                }
                else if (string.Equals(cell.type, "Portal", StringComparison.OrdinalIgnoreCase))
                {
                    if (string.IsNullOrEmpty(cell.tag))
                    {
                        error = $"Portal at {coord} is missing pair tag.";
                        return false;
                    }

                    portalCounts.TryGetValue(cell.tag, out int c);
                    portalCounts[cell.tag] = c + 1;
                }
                else if (!Enum.TryParse<MechanicType>(cell.type, true, out _))
                {
                    error = $"Unknown cell type '{cell.type}' at {coord}.";
                    return false;
                }
            }

            if (arrowCount == 0)
            {
                error = "Level must contain at least one arrow.";
                return false;
            }

            foreach (var kvp in portalCounts)
            {
                if (kvp.Value != 2)
                {
                    error = $"Portal pair '{kvp.Key}' has {kvp.Value} endpoints (must be exactly 2).";
                    return false;
                }
            }

            error = string.Empty;
            return true;
        }
    }

    [Serializable]
    public sealed class CellDefinition
    {
        public int x;
        public int y;
        public string type = "Arrow";
        public string dir = "Up";
        public int colorId;
        public string tag = string.Empty;
        public string lockTag = string.Empty;
    }
}
