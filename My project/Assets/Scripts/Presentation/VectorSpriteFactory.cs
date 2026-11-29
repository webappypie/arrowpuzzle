using System;
using UnityEngine;

namespace ArrowPuzzle.Presentation
{
    /// <summary>
    /// Generates anti-aliased SDF procedural 2D sprites for tiles, shadows, arrows,
    /// mechanic badges, and 9-sliced UI surfaces.
    /// </summary>
    public sealed class VectorSpriteFactory : IDisposable
    {
        public Sprite RoundedTile { get; }
        public Sprite SoftShadow { get; }
        public Sprite ArrowChevron { get; }
        public Sprite HintRing { get; }
        public Sprite TurnGlyph { get; }
        public Sprite PortalGlyph { get; }
        public Sprite BridgeGlyph { get; }
        public Sprite LockBadge { get; }
        public Sprite KeyBadge { get; }
        public Sprite UiCard9Slice { get; }
        public Sprite Circle { get; }

        public VectorSpriteFactory()
        {
            RoundedTile = CreateRoundedSquare(256, 56f, 0f, false);
            SoftShadow = CreateSoftShadow(256, 56f, 24f);
            ArrowChevron = CreateArrowChevron(256);
            HintRing = CreateRoundedRing(256, 58f, 10f);
            TurnGlyph = CreateTurnArc(192);
            PortalGlyph = CreatePortalRings(192);
            BridgeGlyph = CreateBridgeCrackGlyph(192);
            LockBadge = CreateLockIcon(96);
            KeyBadge = CreateKeyIcon(96);
            UiCard9Slice = CreateRoundedSquare(128, 28f, 28f, true);
            Circle = CreateCircle(64);
        }

        private static Sprite CreateRoundedSquare(int size, float radius, float border, bool nineSlice)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            float half = (size - 1) * 0.5f;
            float innerHalf = size * 0.5f - radius - 2f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x - half) - innerHalf);
                    float dy = Mathf.Max(0f, Mathf.Abs(y - half) - innerHalf);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) - radius;
                    float alpha = Mathf.Clamp01(0.5f - dist);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            tex.Apply();
            var borders = nineSlice ? new Vector4(border, border, border, border) : Vector4.zero;
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size, 0, SpriteMeshType.FullRect, borders);
        }

        private static Sprite CreateSoftShadow(int size, float radius, float blur)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            float half = (size - 1) * 0.5f;
            float innerHalf = size * 0.5f - radius - blur;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x - half) - innerHalf);
                    float dy = Mathf.Max(0f, Mathf.Abs(y - half) - innerHalf);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) - radius;
                    float t = Mathf.Clamp01(1f - dist / blur);
                    float alpha = t * t * (3f - 2f * t);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static Sprite CreateRoundedRing(int size, float radius, float thickness)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            float half = (size - 1) * 0.5f;
            float innerHalf = size * 0.5f - radius - thickness;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x - half) - innerHalf);
                    float dy = Mathf.Max(0f, Mathf.Abs(y - half) - innerHalf);
                    float dist = Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - radius) - thickness * 0.5f;
                    float alpha = Mathf.Clamp01(0.5f - dist);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static Sprite CreateArrowChevron(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            const float stroke = 0.135f;
            Vector2 p0 = new Vector2(0f, -0.52f);
            Vector2 p1 = new Vector2(0f, 0.44f);
            Vector2 tip = new Vector2(0f, 0.54f);
            Vector2 leftWing = new Vector2(-0.42f, 0.12f);
            Vector2 rightWing = new Vector2(0.42f, 0.12f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2((x / (float)(size - 1)) * 2f - 1f, (y / (float)(size - 1)) * 2f - 1f);
                    float dShaft = DistToSegment(p, p0, p1);
                    float dLeft = DistToSegment(p, tip, leftWing);
                    float dRight = DistToSegment(p, tip, rightWing);
                    float d = Mathf.Min(dShaft, Mathf.Min(dLeft, dRight)) - stroke;
                    float alpha = Mathf.Clamp01(0.5f - d * (size * 0.5f));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static Sprite CreateTurnArc(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            const float stroke = 0.12f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2((x / (float)(size - 1)) * 2f - 1f, (y / (float)(size - 1)) * 2f - 1f);
                    // 270-degree circular arc centered at origin, radius 0.46, gap on bottom-left
                    float r = p.magnitude;
                    float angle = Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg; // -180..180
                    bool inArc = angle > -45f || angle < -135f;
                    float dArc = inArc ? Mathf.Abs(r - 0.46f) : 10f;
                    // Arrowhead at angle = -45 deg (0.325, -0.325) pointing CW
                    Vector2 tip = new Vector2(0.325f, -0.325f);
                    float dHead1 = DistToSegment(p, tip, tip + new Vector2(-0.18f, -0.02f));
                    float dHead2 = DistToSegment(p, tip, tip + new Vector2(0.02f, 0.18f));
                    float d = Mathf.Min(dArc, Mathf.Min(dHead1, dHead2)) - stroke;
                    float alpha = Mathf.Clamp01(0.5f - d * (size * 0.5f));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static Sprite CreatePortalRings(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2((x / (float)(size - 1)) * 2f - 1f, (y / (float)(size - 1)) * 2f - 1f);
                    float r = p.magnitude;
                    float dOuter = Mathf.Abs(r - 0.56f) - 0.085f;
                    float dInner = Mathf.Abs(r - 0.28f) - 0.065f;
                    float d = Mathf.Min(dOuter, dInner);
                    float alpha = Mathf.Clamp01(0.5f - d * (size * 0.5f));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static Sprite CreateLockIcon(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2((x / (float)(size - 1)) * 2f - 1f, (y / (float)(size - 1)) * 2f - 1f);
                    // Body rectangle [-0.45, 0.45] x [-0.55, 0.05]
                    float bx = Mathf.Max(0f, Mathf.Abs(p.x) - 0.36f);
                    float by = Mathf.Max(0f, Mathf.Abs(p.y + 0.25f) - 0.24f);
                    float dBody = Mathf.Sqrt(bx * bx + by * by) - 0.10f;
                    // Shackle arc centered at (0, 0.08) radius 0.26
                    float shackleR = (p - new Vector2(0f, 0.08f)).magnitude;
                    float dShackle = p.y >= 0.05f ? Mathf.Abs(shackleR - 0.26f) - 0.075f : 10f;
                    float d = Mathf.Min(dBody, dShackle);
                    float alpha = Mathf.Clamp01(0.5f - d * (size * 0.5f));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static Sprite CreateKeyIcon(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2((x / (float)(size - 1)) * 2f - 1f, (y / (float)(size - 1)) * 2f - 1f);
                    float dRing = Mathf.Abs((p - new Vector2(-0.28f, 0f)).magnitude - 0.24f) - 0.09f;
                    float dStem = DistToSegment(p, new Vector2(-0.04f, 0f), new Vector2(0.54f, 0f)) - 0.09f;
                    float dTooth1 = DistToSegment(p, new Vector2(0.32f, 0f), new Vector2(0.32f, -0.22f)) - 0.08f;
                    float dTooth2 = DistToSegment(p, new Vector2(0.50f, 0f), new Vector2(0.50f, -0.26f)) - 0.08f;
                    float d = Mathf.Min(Mathf.Min(dRing, dStem), Mathf.Min(dTooth1, dTooth2));
                    float alpha = Mathf.Clamp01(0.5f - d * (size * 0.5f));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static Sprite CreateBridgeCrackGlyph(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2((x / (float)(size - 1)) * 2f - 1f, (y / (float)(size - 1)) * 2f - 1f);
                    // Crisp 3-plank bridge / fracture motif
                    float d1 = DistToSegment(p, new Vector2(-0.52f, 0.34f), new Vector2(0.52f, 0.34f)) - 0.08f;
                    float d2 = DistToSegment(p, new Vector2(-0.52f, 0.0f), new Vector2(-0.08f, 0.04f)) - 0.08f;
                    float d3 = DistToSegment(p, new Vector2(0.08f, -0.04f), new Vector2(0.52f, 0.0f)) - 0.08f;
                    float d4 = DistToSegment(p, new Vector2(-0.52f, -0.34f), new Vector2(0.52f, -0.34f)) - 0.08f;
                    float d = Mathf.Min(Mathf.Min(d1, d2), Mathf.Min(d3, d4));
                    float alpha = Mathf.Clamp01(0.5f - d * (size * 0.5f));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static Sprite CreateCircle(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            float half = (size - 1) * 0.5f;
            float r = size * 0.5f - 2f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), new Vector2(half, half)) - r;
                    float alpha = Mathf.Clamp01(0.5f - dist);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 pa = p - a;
            Vector2 ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(0.0001f, Vector2.Dot(ba, ba)));
            return (pa - ba * h).magnitude;
        }

        public void Dispose()
        {
            DestroySprite(RoundedTile);
            DestroySprite(SoftShadow);
            DestroySprite(ArrowChevron);
            DestroySprite(HintRing);
            DestroySprite(TurnGlyph);
            DestroySprite(PortalGlyph);
            DestroySprite(BridgeGlyph);
            DestroySprite(LockBadge);
            DestroySprite(KeyBadge);
            DestroySprite(UiCard9Slice);
            DestroySprite(Circle);
        }

        private static void DestroySprite(Sprite s)
        {
            if (s == null) return;
            if (s.texture != null) UnityEngine.Object.Destroy(s.texture);
            UnityEngine.Object.Destroy(s);
        }
    }
}
