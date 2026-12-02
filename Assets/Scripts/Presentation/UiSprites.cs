using System;
using UnityEngine;

namespace ArrowPuzzle.Presentation
{
    /// <summary>
    /// Procedural, resolution-independent UI art: rounded panels, soft shadows and a cohesive
    /// line-icon set, rasterised once from signed distance functions with analytic anti-aliasing.
    /// All icons share one 2.25 px-at-48dp stroke weight and round caps for a consistent family.
    /// </summary>
    public sealed class UiSprites
    {
        public Sprite Rounded { get; private set; }     // 9-slice, radius 24
        public Sprite RoundedLarge { get; private set; } // 9-slice, radius 44
        public Sprite Pill { get; private set; }        // 9-slice, fully round ends
        public Sprite Shadow { get; private set; }      // 9-slice soft shadow
        public Sprite Circle { get; private set; }
        public Sprite SoftDot { get; private set; }

        public Sprite Back, Gear, Bulb, Restart, Heart, HeartEmpty, Star, StarEmpty, Lock, Check,
            Palette, Close, Play, Grid, Fit, ZoomIn, ZoomOut, Music, Sound, Vibrate, Home, Calendar, Trophy, Levels, Emblem;

        private const int IconSize = 128;

        public UiSprites()
        {
            Rounded = NineSlice(96, 24f, 0f);
            RoundedLarge = NineSlice(160, 44f, 0f);
            Pill = NineSlice(128, 63f, 0f);
            Shadow = NineSlice(160, 40f, 18f);
            Circle = Make(128, (x, y) => Fill(Len(x, y) - 60f));
            SoftDot = Make(64, (x, y) => Mathf.Clamp01(1f - Len(x, y) / 30f) * Mathf.Clamp01(1f - Len(x, y) / 30f));

            const float w = 6.2f; // stroke half-width in 128px space
            Back = Icon((x, y) => Min(Seg(x, y, -12, 0, 12, 26, w), Seg(x, y, -12, 0, 12, -26, w)));
            Close = Icon((x, y) => Min(Seg(x, y, -24, -24, 24, 24, w), Seg(x, y, -24, 24, 24, -24, w)));
            Check = Icon((x, y) => Min(Seg(x, y, -28, 0, -8, -20, w), Seg(x, y, -8, -20, 30, 22, w)));
            Play = Icon((x, y) => RoundTri(-(x - 4), y, 24f, 5f));
            Gear = Icon(GearSdf);
            Bulb = Icon((x, y) =>
            {
                float ring = Mathf.Abs(Len(x, y - 10) - 24f) - w;
                float cut = -(y + 8f); // cut the bottom of the ring
                float bulb = Mathf.Max(ring, -Mathf.Min(-cut, 0) + (y < -4 && Mathf.Abs(x) < 12 ? 100 : 0));
                bulb = ring;
                if (y < -8 && Mathf.Abs(x) < 14) bulb = Mathf.Max(bulb, 14f - Mathf.Abs(x));
                float neckL = Seg(x, y, -13, -8, -10, -24, w);
                float neckR = Seg(x, y, 13, -8, 10, -24, w);
                float base1 = Seg(x, y, -10, -32, 10, -32, w);
                float base2 = Seg(x, y, -6, -42, 6, -42, w);
                return Min(Min(bulb, neckL), Min(neckR, Min(base1, base2)));
            });
            Restart = Icon((x, y) =>
            {
                // Counter-clockwise arc with a gap at the upper right and a solid arrowhead into the gap.
                float r = Len(x, y);
                float ang = Mathf.Atan2(y, x) * Mathf.Rad2Deg;
                float arc = Mathf.Abs(r - 27f) - w;
                if (ang > 18f && ang < 74f) arc = Mathf.Min(Len(x - 27f * Mathf.Cos(74f * Mathf.Deg2Rad), y - 27f * Mathf.Sin(74f * Mathf.Deg2Rad)) - w, 99f);
                float th = 18f * Mathf.Deg2Rad;
                float px = 27f * Mathf.Cos(th), py = 27f * Mathf.Sin(th);
                float tx = -Mathf.Sin(th), ty = Mathf.Cos(th);   // travel direction (ccw)
                float nx = Mathf.Cos(th), ny = Mathf.Sin(th);    // radial
                float head = Tri(x, y, px + tx * 14f, py + ty * 14f, px - nx * 13f - tx * 4f, py - ny * 13f - ty * 4f, px + nx * 13f - tx * 4f, py + ny * 13f - ty * 4f) - 1f;
                return Min(arc, head);
            });
            Heart = Icon((x, y) => HeartSdf(x, y));
            HeartEmpty = Icon((x, y) => Mathf.Abs(HeartSdf(x, y) + 3.5f) - 5f);
            Star = Icon((x, y) => StarSdf(x, y) - 2f);
            StarEmpty = Icon((x, y) => Mathf.Abs(StarSdf(x, y) + 3f) - 5f);
            Lock = Icon((x, y) =>
            {
                float body = RoundBox(x, y + 12, 26, 20, 6);
                float shackle = Mathf.Abs(Len(x, y - 12) - 16f) - w;
                if (y < 12) shackle = Min(Seg(x, y, -16, 12, -16, 2, w), Seg(x, y, 16, 12, 16, 2, w));
                return Min(body, shackle);
            });
            Palette = Icon((x, y) =>
            {
                // Universal "appearance" glyph: ring with the left half filled.
                float ring = Mathf.Abs(Len(x, y) - 28f) - w;
                float half = Mathf.Max(Len(x, y) - 28f, x + 0.5f);
                return Min(ring, half);
            });
            Grid = Icon((x, y) =>
            {
                float d = 999f;
                for (int i = -1; i <= 1; i++)
                    for (int j = -1; j <= 1; j++)
                        d = Mathf.Min(d, Len(x - i * 22, y - j * 22) - 6.5f);
                return d;
            });
            Fit = Icon((x, y) =>
            {
                float d = 999f;
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sy = -1; sy <= 1; sy += 2)
                    {
                        d = Mathf.Min(d, Seg(x, y, sx * 30, sy * 30, sx * 30, sy * 12, w));
                        d = Mathf.Min(d, Seg(x, y, sx * 30, sy * 30, sx * 12, sy * 30, w));
                    }
                return d;
            });
            // Magnifier: open lens ring, rounded handle at 45°, and a centred + (zoom in) or − (zoom out),
            // all drawn with the shared stroke weight so it matches the other bar icons.
            ZoomIn = Icon((x, y) => Min(MagnifierSdf(x, y, w), Seg(x, y, -7, 0, -7, 18, w * 0.72f)));
            ZoomOut = Icon((x, y) => MagnifierSdf(x, y, w));
            Music = Icon((x, y) =>
            {
                float n1 = Len(x + 16, y + 22) - 10f;
                float n2 = Len(x - 20, y + 14) - 10f;
                float s1 = Seg(x, y, -7, -22, -7, 26, w);
                float s2 = Seg(x, y, 29, -14, 29, 34, w);
                float bar = Seg(x, y, -7, 26, 29, 34, w + 1.5f);
                return Min(Min(n1, n2), Min(Min(s1, s2), bar));
            });
            Sound = Icon((x, y) =>
            {
                float box = RoundBox(x + 22, y, 9, 11, 3);
                float cone = Mathf.Max(Mathf.Abs(y) - (x + 26) * 0.9f, Mathf.Max(x + 14, -(x + 4)));
                cone = Mathf.Max(Mathf.Abs(y) - (11f + (x + 14) * 1.2f), Mathf.Max(-(x + 14), x - 0));
                float w1 = Mathf.Abs(Len(x - 2, y) - 16f) - w;
                float w2 = Mathf.Abs(Len(x - 2, y) - 30f) - w;
                float wedge = Mathf.Abs(y) - (x - 2) * 0.9f;
                w1 = Mathf.Max(w1, wedge);
                w2 = Mathf.Max(w2, wedge);
                return Min(Min(box, cone), Min(w1, w2));
            });
            Vibrate = Icon((x, y) =>
            {
                float phone = Mathf.Abs(RoundBox(x, y, 14, 26, 5)) - w * 0.8f;
                float l1 = Seg(x, y, -28, -10, -28, 10, w);
                float r1 = Seg(x, y, 28, -10, 28, 10, w);
                return Min(phone, Min(l1, r1));
            });
            Home = Icon((x, y) =>
            {
                float roof = Min(Seg(x, y, -30, 2, 0, 30, w), Seg(x, y, 0, 30, 30, 2, w));
                float walls = Min(Seg(x, y, -22, 0, -22, -28, w), Seg(x, y, 22, 0, 22, -28, w));
                float floor = Seg(x, y, -22, -28, 22, -28, w);
                return Min(roof, Min(walls, floor));
            });
            Calendar = Icon((x, y) =>
            {
                float frame = Mathf.Abs(RoundBox(x, y + 4, 28, 26, 6)) - w * 0.85f;
                float bar = Seg(x, y, -26, 12, 26, 12, w * 0.85f);
                float p1 = Seg(x, y, -12, 30, -12, 38, w);
                float p2 = Seg(x, y, 12, 30, 12, 38, w);
                float dot = Len(x - 8, y + 8) - 6f;
                return Min(Min(frame, bar), Min(Min(p1, p2), dot));
            });
            Trophy = Icon((x, y) =>
            {
                // Solid cup: straight sides into a round bowl, ring handles, stem and foot.
                float bowl;
                if (y > 6f) bowl = Mathf.Max(Mathf.Abs(x) - 21f, Mathf.Abs(y - 19f) - 13f);
                else bowl = Len(x, y - 6f) - 21f;
                bowl = Mathf.Max(bowl, -(y + 15f));
                float handles = Mathf.Min(Mathf.Abs(Len(x - 23f, y - 18f) - 9f) - 3.2f, Mathf.Abs(Len(x + 23f, y - 18f) - 9f) - 3.2f);
                if (Mathf.Abs(x) < 23f) handles = 99f;
                float stem = Seg(x, y, 0, -14, 0, -26, 4.5f);
                float foot = RoundBox(x, y + 30f, 15f, 3.5f, 3f);
                return Min(Min(bowl, handles), Min(stem, foot));
            });
            Emblem = Make(256, (x, y) =>
            {
                // A single winding arrow: the game's signature mark.
                const float sw = 7.5f;
                float d = Seg(x, y, -42, -40, -42, 4, sw);
                d = Min(d, HalfArc(x, y, -21, 4, 21, true, sw));
                d = Min(d, Seg(x, y, 0, 4, 0, -14, sw));
                d = Min(d, HalfArc(x, y, 21, -14, 21, false, sw));
                d = Min(d, Seg(x, y, 42, -14, 42, 22, sw));
                d = Min(d, Tri(x, y, 42, 48, 27, 20, 57, 20) - 1.5f);
                return Fill(d * 2f);
            });
            Levels = Icon((x, y) =>
            {
                float d = 999f;
                for (int i = -1; i <= 1; i += 2)
                    for (int j = -1; j <= 1; j += 2)
                        d = Mathf.Min(d, Mathf.Abs(RoundBox(x - i * 15, y - j * 15, 10, 10, 4)) - w * 0.8f);
                return d;
            });
        }

        // ── Raster helpers ───────────────────────────────────────────────────────────
        private static float Fill(float d) => Mathf.Clamp01(0.5f - d);
        private static float MagnifierSdf(float x, float y, float w)
        {
            const float cx = -7f, cy = 9f, r = 27f;
            float lens = Mathf.Abs(Len(x - cx, y - cy) - r) - w;
            float a = r * 0.7071f + w * 0.6f;
            float handle = Seg(x, y, cx + a, cy - a, 33f, -31f, w + 2.2f);
            float minus = Seg(x, y, cx - 9f, cy, cx + 9f, cy, w * 0.72f);
            return Min(Min(lens, handle), minus);
        }

        private static float Len(float x, float y) => Mathf.Sqrt(x * x + y * y);
        private static float Min(float a, float b) => a < b ? a : b;

        private static float Seg(float px, float py, float ax, float ay, float bx, float by, float r)
        {
            float pax = px - ax, pay = py - ay, bax = bx - ax, bay = by - ay;
            float h = Mathf.Clamp01((pax * bax + pay * bay) / (bax * bax + bay * bay));
            return Len(pax - bax * h, pay - bay * h) - r;
        }

        private static float HalfArc(float x, float y, float cx, float cy, float r, bool top, float w)
        {
            bool inside = top ? y >= cy : y <= cy;
            if (inside) return Mathf.Abs(Len(x - cx, y - cy) - r) - w;
            return Mathf.Min(Len(x - (cx - r), y - cy), Len(x - (cx + r), y - cy)) - w;
        }

        private static float Tri(float px, float py, float ax, float ay, float bx, float by, float cx, float cy)
        {
            float e0 = Edge(px, py, ax, ay, bx, by), e1 = Edge(px, py, bx, by, cx, cy), e2 = Edge(px, py, cx, cy, ax, ay);
            float d = Mathf.Min(Mathf.Min(Seg(px, py, ax, ay, bx, by, 0), Seg(px, py, bx, by, cx, cy, 0)), Seg(px, py, cx, cy, ax, ay, 0));
            bool inside = (e0 >= 0 && e1 >= 0 && e2 >= 0) || (e0 <= 0 && e1 <= 0 && e2 <= 0);
            return inside ? -d : d;
        }

        private static float Edge(float px, float py, float ax, float ay, float bx, float by) => (bx - ax) * (py - ay) - (by - ay) * (px - ax);

        private static float RoundBox(float x, float y, float hx, float hy, float r)
        {
            float qx = Mathf.Abs(x) - hx + r, qy = Mathf.Abs(y) - hy + r;
            return Len(Mathf.Max(qx, 0), Mathf.Max(qy, 0)) + Mathf.Min(Mathf.Max(qx, qy), 0) - r;
        }

        private static float RoundTri(float x, float y, float r, float round)
        {
            // Equilateral triangle pointing right.
            float k = Mathf.Sqrt(3f);
            float px = y, py = -x;
            px = Mathf.Abs(px) - r;
            py = py + r / k;
            if (px + k * py > 0f)
            {
                float nx = (px - k * py) / 2f, ny = (-k * px - py) / 2f;
                px = nx; py = ny;
            }
            px -= Mathf.Clamp(px, -2f * r, 0f);
            return -Len(px, py) * Mathf.Sign(py) - round;
        }

        private static float HeartSdf(float x, float y)
        {
            // Two circles + a rotated square, unioned smoothly.
            float c1 = Len(x + 14, y - 10) - 19f;
            float c2 = Len(x - 14, y - 10) - 19f;
            float rx = (x + y) * 0.7071f, ry = (y - x) * 0.7071f;
            float sq = RoundBox(rx, ry + 9f, 20f, 20f, 3f);
            if (y > 12) sq = 99;
            return Mathf.Min(Mathf.Min(c1, c2), sq);
        }

        private static float StarSdf(float x, float y)
        {
            float a = Mathf.Atan2(x, y);
            float r = Len(x, y);
            float seg = Mathf.PI * 2f / 5f;
            float m = Mathf.Repeat(a + seg * 0.5f, seg) - seg * 0.5f;
            float px = Mathf.Cos(m) * r, py = Mathf.Abs(Mathf.Sin(m) * r);
            // Edge from outer tip (34,0) to inner vertex (14 at 36°)
            float ix = 15f * Mathf.Cos(seg * 0.5f), iy = 15f * Mathf.Sin(seg * 0.5f);
            float ex = 34f - ix, ey = -iy;
            float qx = px - ix, qy = py - iy;
            float cross = ex * qy - ey * qx;
            float h = Mathf.Clamp01((qx * ex + qy * ey) / (ex * ex + ey * ey));
            float d = Len(qx - ex * h, qy - ey * h);
            return cross > 0 ? d : -d;
        }

        private static float GearSdf(float x, float y)
        {
            float r = Len(x, y);
            float a = Mathf.Atan2(y, x);
            float teeth = Mathf.Clamp(Mathf.Cos(a * 8f) * 3.2f, -1f, 1f);
            float outerR = 27f + teeth * 4.5f;
            float ring = Mathf.Max(r - outerR, 12f - r);
            return ring - 1f;
        }

        private static Sprite Icon(Func<float, float, float> sdf, float ox = 0f, float oy = 0f)
        {
            // Icons are authored in a ±40 box; scale up so they fill the 128 canvas with a small margin.
            const float k = 0.72f;
            return Make(IconSize, (x, y) => Fill(sdf(x * k + ox, y * k + oy) / k));
        }

        private static Sprite Make(int size, Func<float, float, float> alpha)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 2
            };
            var px = new Color32[size * size];
            float half = size * 0.5f;
            float scale = 128f / size;
            for (int j = 0; j < size; j++)
            {
                for (int i = 0; i < size; i++)
                {
                    float x = (i + 0.5f - half) * scale;
                    float y = (j + 0.5f - half) * scale;
                    byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha(x, y)) * 255f);
                    px[j * size + i] = new Color32(255, 255, 255, a);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite NineSlice(int size, float radius, float blur)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color32[size * size];
            float half = size * 0.5f;
            float inner = half - blur - 1f;
            for (int j = 0; j < size; j++)
            {
                for (int i = 0; i < size; i++)
                {
                    float x = i + 0.5f - half, y = j + 0.5f - half;
                    float d = RoundBox(x, y, inner, inner, Mathf.Min(radius, inner));
                    float a = blur > 0f ? Mathf.Clamp01(0.5f - d / (blur * 2f)) : Fill(d);
                    if (blur > 0f) a = a * a * (3f - 2f * a);
                    px[j * size + i] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            float border = Mathf.Min(half - 1f, radius + blur + 2f);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }
    }
}
