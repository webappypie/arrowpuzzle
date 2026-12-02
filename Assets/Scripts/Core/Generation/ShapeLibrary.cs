using System;
using System.Collections.Generic;

namespace ArrowPuzzle.Core.Generation
{
    /// <summary>
    /// Pure-math board silhouettes. Each shape is evaluated on normalised cell-centre
    /// coordinates (u, v) in [-1, 1] (v up) so any shape can be rasterised at any size.
    /// </summary>
    public static class ShapeLibrary
    {
        public static readonly string[] All =
        {
            "Square", "Rectangle", "Circle", "Diamond", "Triangle", "Heart", "Cross", "Hexagon",
            "Star", "Ring", "Spiral", "Octagon", "Hourglass", "Arch", "Droplet", "Leaf",
            "Crescent", "Clover", "Butterfly", "Steps", "Frame", "Wave", "Shield", "Bloom",
            "Mushroom", "Tree", "Arrow", "Bell"
        };

        public static bool[,] Build(string shape, int width, int height, int seed = 0)
        {
            var mask = new bool[width, height];
            Func<double, double, bool> f = Resolve(shape, seed);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    double u = width == 1 ? 0 : (x + 0.5) / width * 2.0 - 1.0;
                    double v = height == 1 ? 0 : (y + 0.5) / height * 2.0 - 1.0;
                    mask[x, y] = f(u, v);
                }
            }
            return mask;
        }

        public static int Count(bool[,] mask)
        {
            int n = 0;
            foreach (bool b in mask) if (b) n++;
            return n;
        }

        private static Func<double, double, bool> Resolve(string shape, int seed)
        {
            switch (shape)
            {
                case "Square":
                case "Rectangle":
                    return (u, v) => true;
                case "Circle":
                    return (u, v) => u * u + v * v <= 1.02;
                case "Diamond":
                    return (u, v) => Math.Abs(u) + Math.Abs(v) <= 1.08;
                case "Triangle":
                    // Apex up
                    return (u, v) => Math.Abs(u) <= (1.0 - v) * 0.5 + 0.06;
                case "Heart":
                    return (u, v) =>
                    {
                        double x = u * 1.22, y = v * 1.25 + 0.18;
                        double a = x * x + y * y - 1.0;
                        return a * a * a - x * x * y * y * y <= 0.0;
                    };
                case "Cross":
                    return (u, v) => Math.Abs(u) <= 0.36 || Math.Abs(v) <= 0.36;
                case "Hexagon":
                    return (u, v) => Math.Abs(v) <= 0.98 && Math.Abs(u) * 0.866 + Math.Abs(v) * 0.5 <= 0.9;
                case "Octagon":
                    return (u, v) => Math.Abs(u) + Math.Abs(v) <= 1.45;
                case "Star":
                    return (u, v) =>
                    {
                        double r = Math.Sqrt(u * u + v * v);
                        double a = Math.Atan2(v, u) - Math.PI / 2;
                        double k = Math.Cos(5 * a);
                        double lim = 0.62 + 0.40 * Math.Pow((k + 1) * 0.5, 2.2);
                        return r <= lim;
                    };
                case "Ring":
                    return (u, v) => { double r = u * u + v * v; return r <= 1.02 && r >= 0.16; };
                case "Frame":
                    return (u, v) => !(Math.Abs(u) < 0.42 && Math.Abs(v) < 0.42);
                case "Spiral":
                    return (u, v) =>
                    {
                        double r = Math.Sqrt(u * u + v * v);
                        if (r > 1.02) return false;
                        if (r < 0.18) return true;
                        double a = Math.Atan2(v, u);
                        // Archimedean gap that winds inward; cells near the gap are removed.
                        double t = (r - (a + Math.PI) / (2 * Math.PI) * 0.33) / 0.33;
                        double frac = t - Math.Floor(t);
                        return frac > 0.16;
                    };
                case "Hourglass":
                    return (u, v) => Math.Abs(u) <= Math.Abs(v) * 0.85 + 0.28;
                case "Arch":
                    return (u, v) =>
                    {
                        if (v < 0.1) return Math.Abs(u) >= 0.32 || v < -0.85;
                        double r = Math.Sqrt(u * u + (v - 0.1) * (v - 0.1) * 1.4);
                        return r <= 1.0 && r >= 0.34;
                    };
                case "Droplet":
                    return (u, v) =>
                    {
                        double y = v + 0.3;
                        if (y < 0) return u * u + y * y * 1.4 <= 0.62;
                        return Math.Abs(u) <= 0.79 * Math.Max(0, 1 - y / 1.32);
                    };
                case "Leaf":
                    return (u, v) =>
                    {
                        double x = (u + v) * 0.7071, y = (v - u) * 0.7071;
                        return x * x / 1.15 + y * y / 0.34 <= 1.0;
                    };
                case "Crescent":
                    return (u, v) => u * u + v * v <= 1.02 && (u - 0.42) * (u - 0.42) + (v - 0.18) * (v - 0.18) > 0.52;
                case "Clover":
                    return (u, v) =>
                    {
                        double r = Math.Sqrt(u * u + v * v);
                        double a = Math.Atan2(v, u);
                        return r <= 0.55 + 0.47 * Math.Abs(Math.Cos(2 * a));
                    };
                case "Bloom":
                    return (u, v) =>
                    {
                        double r = Math.Sqrt(u * u + v * v);
                        double a = Math.Atan2(v, u);
                        return r <= 0.74 + 0.28 * Math.Cos(6 * a) || r < 0.5;
                    };
                case "Butterfly":
                    return (u, v) =>
                    {
                        double x = Math.Abs(u);
                        if (x < 0.1) return Math.Abs(v) < 0.8;
                        double top = (x - 0.55) * (x - 0.55) / 0.22 + (v - 0.34) * (v - 0.34) / 0.42;
                        double bot = (x - 0.45) * (x - 0.45) / 0.18 + (v + 0.45) * (v + 0.45) / 0.26;
                        return top <= 1.0 || bot <= 1.0;
                    };
                case "Steps":
                    return (u, v) =>
                    {
                        int su = (int)Math.Floor((u + 1) * 2.0);
                        int sv = (int)Math.Floor((v + 1) * 2.0);
                        return su + sv <= 4 || (su >= 3 && sv <= 1);
                    };
                case "Wave":
                    return (u, v) =>
                    {
                        double c = 0.42 * Math.Sin(u * Math.PI * 1.25);
                        return Math.Abs(v - c) <= 0.55;
                    };
                case "Shield":
                    return (u, v) =>
                    {
                        if (v > 0.1) return Math.Abs(u) <= 0.98;
                        return Math.Abs(u) <= 0.98 * Math.Sqrt(Math.Max(0, 1 - (v - 0.1) * (v - 0.1) / 1.25));
                    };
                case "Mushroom":
                    return (u, v) =>
                    {
                        if (v >= -0.32) return u * u + (v - 0.02) * (v - 0.02) / 0.95 <= 0.99;
                        return Math.Abs(u) <= 0.4;
                    };
                case "Tree":
                    return (u, v) =>
                    {
                        if (v >= -0.6) return u * u / 0.95 + (v - 0.16) * (v - 0.16) / 0.62 <= 1.0;
                        return Math.Abs(u) <= 0.26;
                    };
                case "Arrow":
                    return (u, v) =>
                    {
                        if (v >= -0.25) return Math.Abs(u) <= (1.0 - v) / 1.22;
                        return Math.Abs(u) <= 0.42;
                    };
                case "Bell":
                    return (u, v) =>
                    {
                        if (v < -0.72) return Math.Abs(u) <= 0.98;
                        double half = 0.3 + 0.68 * Math.Pow(Math.Max(0, (0.98 - v) / 1.7), 1.3);
                        return Math.Abs(u) <= half && v <= 0.98;
                    };
                default:
                    return (u, v) => true;
            }
        }
    }
}
