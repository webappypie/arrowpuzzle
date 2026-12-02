using System;
using System.Collections.Generic;

namespace ArrowPuzzle.Core.Model
{
    [Serializable]
    public struct GridPointDto
    {
        public int x;
        public int y;

        public GridPointDto(int x, int y)
        {
            this.x = x;
            this.y = y;
        }

        public CellCoord ToCoord() => new CellCoord(x, y);
        public static GridPointDto FromCoord(CellCoord c) => new GridPointDto(c.X, c.Y);
    }

    [Serializable]
    public sealed class ArrowPathDefinition
    {
        public int id;
        public int colorId;
        public string keyId = string.Empty;
        public string lockTag = string.Empty;
        public List<GridPointDto> points = new List<GridPointDto>();
    }

    /// <summary>
    /// Serializable data-transfer object representing a multi-path arrow maze level in JSON.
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
        public string silhouette = "Square";
        /// <summary>Player-facing difficulty label derived from measured challenge (see ChallengeMetrics).</summary>
        public string tier = string.Empty;
        public bool milestone;
        public string fingerprint = string.Empty;
        public List<GridPointDto> boardMask = new List<GridPointDto>();
        public List<ArrowPathDefinition> paths = new List<ArrowPathDefinition>();
        public List<CellDefinition> cells = new List<CellDefinition>();

        public bool IsValidStructure(out string error)
        {
            if (width < 2 || width > 34 || height < 2 || height > 48)
            {
                error = $"Invalid board dimensions {width}x{height}.";
                return false;
            }

            HashSet<CellCoord> maskSet = null;
            if (boardMask != null && boardMask.Count > 0)
            {
                maskSet = new HashSet<CellCoord>();
                foreach (var pt in boardMask)
                {
                    if (pt.x < 0 || pt.x >= width || pt.y < 0 || pt.y >= height)
                    {
                        error = $"Board mask cell ({pt.x},{pt.y}) is out of bounds {width}x{height}.";
                        return false;
                    }
                    maskSet.Add(pt.ToCoord());
                }
            }

            if (paths == null || paths.Count == 0)
            {
                error = "Level must contain at least one arrow path.";
                return false;
            }

            var occupied = new HashSet<CellCoord>();
            var usedIds = new HashSet<int>();

            foreach (var path in paths)
            {
                if (path == null)
                {
                    error = "Null arrow path in level.";
                    return false;
                }

                if (path.id <= 0 || !usedIds.Add(path.id))
                {
                    error = $"Invalid or duplicate path id {path.id}.";
                    return false;
                }

                if (path.points == null || path.points.Count < 2)
                {
                    error = $"Arrow path {path.id} must have at least 2 points.";
                    return false;
                }

                for (int i = 0; i < path.points.Count; i++)
                {
                    var pt = path.points[i];
                    if (pt.x < 0 || pt.x >= width || pt.y < 0 || pt.y >= height)
                    {
                        error = $"Path {path.id} point ({pt.x},{pt.y}) is out of bounds {width}x{height}.";
                        return false;
                    }

                    var coord = pt.ToCoord();
                    if (maskSet != null && !maskSet.Contains(coord))
                    {
                        error = $"Path {path.id} point {coord} is outside the board silhouette mask.";
                        return false;
                    }

                    if (!occupied.Add(coord))
                    {
                        error = $"Path {path.id} overlaps another cell at {coord}.";
                        return false;
                    }

                    if (i > 0)
                    {
                        var prev = path.points[i - 1];
                        int dist = Math.Abs(pt.x - prev.x) + Math.Abs(pt.y - prev.y);
                        if (dist != 1)
                        {
                            error = $"Path {path.id} has non-orthogonal step from ({prev.x},{prev.y}) to ({pt.x},{pt.y}).";
                            return false;
                        }
                    }
                }
            }

            if (cells != null)
            {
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
                        error = $"Static cell at {coord} overlaps an arrow path.";
                        return false;
                    }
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
        public string type = "Blocker";
        public string dir = "Up";
        public int colorId;
        public string tag = string.Empty;
        public string lockTag = string.Empty;
    }
}
