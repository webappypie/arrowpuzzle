using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using ArrowPuzzle.Core.Model;

namespace ArrowPuzzle.Core.Solver
{
    /// <summary>
    /// Computes a canonical symmetry-invariant SHA-256 fingerprint across all 8 dihedral
    /// symmetries (4 rotations x 2 reflections) for multi-path arrow maze levels.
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

        private static (int x, int y) TransformPoint(int x, int y, int w, int h, int rotationsCW, bool flipX)
        {
            int curW = w;
            int curH = h;

            if (flipX)
            {
                x = curW - 1 - x;
            }

            for (int r = 0; r < rotationsCW; r++)
            {
                int nx = y;
                int ny = curW - 1 - x;
                x = nx;
                y = ny;
                int temp = curW;
                curW = curH;
                curH = temp;
            }

            return (x, y);
        }

        private static string SerializeTransform(LevelDefinition level, int rotationsCW, bool flipX)
        {
            int w = level.width;
            int h = level.height;

            int outW = (rotationsCW & 1) == 1 ? h : w;
            int outH = (rotationsCW & 1) == 1 ? w : h;

            var pathEntries = new List<string>(level.paths != null ? level.paths.Count : 0);
            if (level.paths != null)
            {
                foreach (var path in level.paths)
                {
                    var sb = new StringBuilder(path.points.Count * 6);
                    for (int i = 0; i < path.points.Count; i++)
                    {
                        var (tx, ty) = TransformPoint(path.points[i].x, path.points[i].y, w, h, rotationsCW, flipX);
                        if (i > 0) sb.Append('>');
                        sb.Append(tx).Append(',').Append(ty);
                    }
                    pathEntries.Add(sb.ToString());
                }
            }
            pathEntries.Sort(StringComparer.Ordinal);

            var maskEntries = new List<string>(level.boardMask != null ? level.boardMask.Count : 0);
            if (level.boardMask != null)
            {
                foreach (var pt in level.boardMask)
                {
                    var (tx, ty) = TransformPoint(pt.x, pt.y, w, h, rotationsCW, flipX);
                    maskEntries.Add($"{tx},{ty}");
                }
            }
            maskEntries.Sort(StringComparer.Ordinal);

            return $"{outW}x{outH}|M:{string.Join(";", maskEntries)}|P:{string.Join(";", pathEntries)}";
        }
    }
}
