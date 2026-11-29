using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using ArrowPuzzle.Core.Model;

namespace ArrowPuzzle.Core.Solver
{
    /// <summary>
    /// Computes a canonical symmetry-invariant SHA-256 fingerprint across all 8 dihedral
    /// symmetries (4 rotations x 2 reflections) to detect duplicate puzzle layouts.
    /// </summary>
    public static class PatternHasher
    {
        public static string ComputeCanonicalHash(LevelDefinition level)
        {
            if (level == null) throw new ArgumentNullException(nameof(level));

            string best = null;

            for (int reflect = 0; reflect < 2; reflect++)
            {
                for (int rot = 0; rot < 4; rot++)
                {
                    string serialized = SerializeTransform(level, rot, reflect == 1);
                    if (best == null || string.CompareOrdinal(serialized, best) < 0)
                    {
                        best = serialized;
                    }
                }
            }

            using var sha = SHA256.Create();
            byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(best));
            var hex = new StringBuilder(bytes.Length * 2);
            for (int i = 0; i < bytes.Length; i++)
            {
                hex.Append(bytes[i].ToString("x2"));
            }
            return hex.ToString();
        }

        private static string SerializeTransform(LevelDefinition level, int rotationsCW, bool flipX)
        {
            int w = level.width;
            int h = level.height;

            // After 90 or 270 deg rotation, width and height swap
            int outW = (rotationsCW & 1) == 1 ? h : w;
            int outH = (rotationsCW & 1) == 1 ? w : h;

            var entries = new List<string>(level.cells.Count);

            foreach (var cell in level.cells)
            {
                int x = cell.x;
                int y = cell.y;
                int curW = w;
                int curH = h;

                bool hasDir = Enum.TryParse<Direction>(cell.dir, true, out var dir);

                if (flipX)
                {
                    x = curW - 1 - x;
                    if (hasDir) dir = dir.FlipHorizontal();
                }

                for (int r = 0; r < rotationsCW; r++)
                {
                    // 90 deg CW: (x, y) -> (y, curW - 1 - x)
                    int nx = y;
                    int ny = curW - 1 - x;
                    x = nx;
                    y = ny;
                    int temp = curW;
                    curW = curH;
                    curH = temp;

                    if (hasDir) dir = dir.RotateCW();
                }

                //Note: reflection reverses CW <-> CCW turn gates!
                string typeStr = cell.type;
                if (flipX)
                {
                    if (string.Equals(typeStr, "TurnCW", StringComparison.OrdinalIgnoreCase))
                        typeStr = "TurnCCW";
                    else if (string.Equals(typeStr, "TurnCCW", StringComparison.OrdinalIgnoreCase))
                        typeStr = "TurnCW";
                }

                string dirPart = string.Equals(typeStr, "Arrow", StringComparison.OrdinalIgnoreCase)
                    ? dir.ToString()
                    : "-";
                string tagPart = string.IsNullOrEmpty(cell.tag) ? "" : cell.tag;
                string lockPart = string.IsNullOrEmpty(cell.lockTag) ? "" : cell.lockTag;

                entries.Add($"{x},{y}:{typeStr}:{dirPart}:{tagPart}:{lockPart}");
            }

            entries.Sort(StringComparer.Ordinal);
            return $"{outW}x{outH}|{string.Join(";", entries)}";
        }
    }
}
