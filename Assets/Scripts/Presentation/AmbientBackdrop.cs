using System.Collections.Generic;
using UnityEngine;

namespace ArrowPuzzle.Presentation
{
    /// <summary>
    /// Theme atmosphere behind everything: a paper gradient plus a few very soft glows that drift
    /// slowly, and per-theme signature effects (sparkles, aurora wash). Deliberately quiet — it must
    /// never compete with the arrows. One mesh, rebuilt at ~30 Hz, zero per-frame allocations.
    /// </summary>
    public sealed class AmbientBackdrop : MonoBehaviour
    {
        private Camera _cam;
        private ThemePalette _theme;
        private Mesh _mesh;
        private MeshRenderer _mr;
        private bool _reducedMotion;
        private float _nextBuild;
        private float _celebrate; // 0..1 brief brightening after milestones

        private readonly List<Vector3> _v = new List<Vector3>(1024);
        private readonly List<Color32> _c = new List<Color32>(1024);
        private readonly List<int> _t = new List<int>(3072);

        private static readonly Vector2[] Sparkles = BuildSparkles();

        public void Initialize(Camera cam, ThemePalette theme, bool reducedMotion)
        {
            _cam = cam;
            _theme = theme;
            _reducedMotion = reducedMotion;
            _mesh = new Mesh { name = "Ambient" };
            _mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _mr = gameObject.AddComponent<MeshRenderer>();
            _mr.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
            _mr.sortingOrder = -100;
            Rebuild();
        }

        public void ApplyTheme(ThemePalette theme)
        {
            _theme = theme;
            Rebuild();
        }

        public void SetReducedMotion(bool on) => _reducedMotion = on;

        /// <summary>Brief bloom of the glows used by milestone celebrations.</summary>
        public void Celebrate() => _celebrate = 1f;

        private void LateUpdate()
        {
            if (_cam == null) return;
            transform.position = new Vector3(_cam.transform.position.x, _cam.transform.position.y, 5f);
            if (_celebrate > 0f) _celebrate = Mathf.Max(0f, _celebrate - Time.unscaledDeltaTime * 0.5f);
            if (Time.unscaledTime >= _nextBuild)
            {
                _nextBuild = Time.unscaledTime + (_reducedMotion ? 1f : 1f / 30f);
                Rebuild();
            }
        }

        private void Rebuild()
        {
            if (_mesh == null || _theme == null || _cam == null) return;
            float h = _cam.orthographicSize * 2f + 0.5f;
            float w = h * Mathf.Max(0.3f, _cam.aspect) + 0.5f;
            float t = _reducedMotion ? 0f : Time.unscaledTime;
            _v.Clear();
            _c.Clear();
            _t.Clear();

            // Paper gradient: a touch brighter at the top, like a page under a lamp.
            const int rows = 8;
            for (int r = 0; r <= rows; r++)
            {
                float k = r / (float)rows;
                Color col = Color.Lerp(_theme.Background, _theme.BackgroundTop, k * k);
                Color32 c32 = StrokeMeshBuilder.ToVertex(col);
                _v.Add(new Vector3(-w * 0.5f, (k - 0.5f) * h, 0));
                _v.Add(new Vector3(w * 0.5f, (k - 0.5f) * h, 0));
                _c.Add(c32);
                _c.Add(c32);
                if (r > 0)
                {
                    int b = r * 2;
                    _t.Add(b - 2); _t.Add(b); _t.Add(b - 1);
                    _t.Add(b - 1); _t.Add(b); _t.Add(b + 1);
                }
            }

            float boost = 1f + _celebrate * 1.8f;
            var glows = _theme.Glows;
            for (int i = 0; i < glows.Length; i++)
            {
                // Lissajous drift: very slow, never synchronised.
                float sp = 0.035f + i * 0.013f;
                Vector2 centre = new Vector2(
                    Mathf.Sin(t * sp + i * 2.1f) * w * 0.32f,
                    Mathf.Cos(t * sp * 0.8f + i * 1.3f) * h * 0.30f + (i - 1) * h * 0.18f);
                float radius = Mathf.Max(w, h) * (0.34f + 0.05f * Mathf.Sin(t * 0.07f + i));
                Color c = glows[i];
                c.a = Mathf.Clamp01(c.a * 0.16f * boost);
                Blob(centre, radius, c);
            }

            if (_theme.Effect == AmbientEffect.Aurora)
            {
                for (int band = 0; band < 2; band++)
                {
                    Color c = glows.Length > band ? glows[band] : _theme.Accent;
                    c.a = 0.13f * boost;
                    AuroraBand(w, h, t, band, c);
                }
            }
            else if (_theme.Effect == AmbientEffect.Sparkle)
            {
                Color c = _theme.IsDark ? new Color(1f, 0.95f, 0.85f, 1f) : _theme.Accent;
                for (int i = 0; i < Sparkles.Length; i++)
                {
                    float phase = Mathf.Sin(t * (0.35f + (i % 5) * 0.09f) + i * 1.7f);
                    float a = Mathf.Clamp01(phase) * (_theme.IsDark ? 0.55f : 0.35f) * boost;
                    if (a < 0.02f) continue;
                    var p = new Vector2(Sparkles[i].x * w * 0.5f, Sparkles[i].y * h * 0.5f);
                    Color sc = c;
                    sc.a = a;
                    Blob(p, h * 0.006f * (1f + phase * 0.5f), sc, 10);
                }
            }

            _mesh.Clear();
            _mesh.SetVertices(_v);
            _mesh.SetColors(_c);
            _mesh.SetTriangles(_t, 0);
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 10000f);
        }

        private static readonly float[] RingR = { 0.28f, 0.55f, 0.78f, 1f };
        private static readonly float[] RingA = { 0.86f, 0.55f, 0.22f, 0f };

        /// <summary>Radial soft disc with a smooth (approximately Gaussian) falloff, free of banding.</summary>
        private void Blob(Vector2 centre, float radius, Color col, int seg = 28)
        {
            Color32 solid = StrokeMeshBuilder.ToVertex(col);
            int c0 = _v.Count;
            _v.Add(centre);
            _c.Add(solid);
            for (int ring = 0; ring < RingR.Length; ring++)
            {
                Color32 rc = solid;
                rc.a = (byte)(solid.a * RingA[ring]);
                for (int i = 0; i < seg; i++)
                {
                    float a = i * Mathf.PI * 2f / seg;
                    _v.Add(centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius * RingR[ring]);
                    _c.Add(rc);
                }
            }
            for (int i = 0; i < seg; i++)
            {
                int j = (i + 1) % seg;
                _t.Add(c0); _t.Add(c0 + 1 + j); _t.Add(c0 + 1 + i);
            }
            for (int ring = 1; ring < RingR.Length; ring++)
            {
                int inner = c0 + 1 + (ring - 1) * seg, outer = c0 + 1 + ring * seg;
                for (int i = 0; i < seg; i++)
                {
                    int j = (i + 1) % seg;
                    _t.Add(inner + i); _t.Add(inner + j); _t.Add(outer + i);
                    _t.Add(outer + i); _t.Add(inner + j); _t.Add(outer + j);
                }
            }
        }

        /// <summary>A soft undulating ribbon of light across the upper sky.</summary>
        private void AuroraBand(float w, float h, float t, int band, Color col)
        {
            Color32 solid = StrokeMeshBuilder.ToVertex(col);
            Color32 clear = solid;
            clear.a = 0;
            const int seg = 40;
            int start = _v.Count;
            float baseY = h * (0.26f - band * 0.12f);
            float thick = h * (0.07f + band * 0.02f);
            for (int i = 0; i <= seg; i++)
            {
                float u = i / (float)seg;
                float x = (u - 0.5f) * w;
                float y = baseY + Mathf.Sin(u * 5.2f + t * 0.12f + band * 1.7f) * h * 0.035f;
                float th = thick * (0.6f + 0.4f * Mathf.Sin(u * 3.1f - t * 0.09f + band));
                _v.Add(new Vector3(x, y + th, 0)); _c.Add(clear);
                _v.Add(new Vector3(x, y, 0)); _c.Add(solid);
                _v.Add(new Vector3(x, y - th * 1.6f, 0)); _c.Add(clear);
            }
            for (int i = 0; i < seg; i++)
            {
                int a = start + i * 3, b = a + 3;
                for (int k = 0; k < 2; k++)
                {
                    _t.Add(a + k); _t.Add(b + k); _t.Add(a + k + 1);
                    _t.Add(a + k + 1); _t.Add(b + k); _t.Add(b + k + 1);
                }
            }
        }

        private static Vector2[] BuildSparkles()
        {
            var rng = new System.Random(5);
            var pts = new Vector2[22];
            for (int i = 0; i < pts.Length; i++)
                pts[i] = new Vector2((float)(rng.NextDouble() * 2 - 1) * 0.92f, (float)(rng.NextDouble() * 2 - 1) * 0.92f);
            return pts;
        }
    }
}
