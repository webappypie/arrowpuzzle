using System.Collections.Generic;
using UnityEngine;

namespace ArrowPuzzle.Presentation
{
    /// <summary>
    /// Allocation-free vector stroke tessellator for arrow paths.
    ///  • Corners are true circular arcs, so a path reads as one continuous pen stroke.
    ///  • Every edge carries a 1–1.5 px alpha fringe, giving analytic anti-aliasing without MSAA.
    ///  • A soft "halo" mode reuses the fringe with a wide falloff for hints and selection glows.
    /// Coordinates are board-local units (1 unit = 1 cell).
    /// </summary>
    public static class StrokeMeshBuilder
    {
        private static readonly List<Vector3> V = new List<Vector3>(2048);
        private static readonly List<Color32> C = new List<Color32>(2048);
        private static readonly List<int> T = new List<int>(6144);
        private static readonly List<Vector2> Sub = new List<Vector2>(256);
        private static readonly List<Vector2> Poly = new List<Vector2>(32);

        /// <summary>Vertex colours are not colour-space converted by Unity; do it here for Linear projects.</summary>
        public static Color32 ToVertex(Color c)
        {
            if (QualitySettings.activeColorSpace == ColorSpace.Linear)
            {
                float a = c.a;
                c = c.linear;
                c.a = a;
            }
            return c;
        }

        public struct Style
        {
            public float HalfWidth;     // stroke half-width
            public float HeadLength;    // tip to base along the path
            public float HeadHalfWidth; // half of the arrowhead base
            public float Fringe;        // anti-alias / softness width in units
        }

        /// <summary>
        /// Converts grid centres into a smooth centreline: straight runs joined by circular arcs.
        /// The final point is the head centre; callers append the exit ray as needed.
        /// </summary>
        public const float TailExtension = 0.2f;

        public static void BuildCenterline(IReadOnlyList<Vector2> cells, float radius, List<Vector2> output, int arcSegments = 8)
        {
            output.Clear();
            int n = cells.Count;
            if (n == 0) return;
            // Tails reach a little past their cell centre so packed boards read as continuous ink.
            Vector2 back = n > 1 ? (cells[0] - cells[1]).normalized : Vector2.zero;
            output.Add(cells[0] + back * TailExtension);
            for (int i = 1; i < n - 1; i++)
            {
                Vector2 a = cells[i - 1], b = cells[i], c = cells[i + 1];
                Vector2 dIn = (b - a).normalized, dOut = (c - b).normalized;
                if (Vector2.Dot(dIn, dOut) > 0.999f)
                {
                    continue; // straight through, no vertex needed
                }

                float r = Mathf.Min(radius, 0.5f);
                Vector2 p0 = b - dIn * r;
                Vector2 p1 = b + dOut * r;
                // Circle centre for a 90° turn: offset from p0 along the inward normal.
                float cross = dIn.x * dOut.y - dIn.y * dOut.x;
                Vector2 normal = cross > 0 ? new Vector2(-dIn.y, dIn.x) : new Vector2(dIn.y, -dIn.x);
                Vector2 centre = p0 + normal * r;
                float a0 = Mathf.Atan2(p0.y - centre.y, p0.x - centre.x);
                float a1 = Mathf.Atan2(p1.y - centre.y, p1.x - centre.x);
                float delta = Mathf.DeltaAngle(a0 * Mathf.Rad2Deg, a1 * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                for (int s = 0; s <= arcSegments; s++)
                {
                    float ang = a0 + delta * s / arcSegments;
                    output.Add(centre + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r);
                }
            }
            output.Add(cells[n - 1]);
        }

        public static float Length(IReadOnlyList<Vector2> pts)
        {
            float len = 0f;
            for (int i = 1; i < pts.Count; i++) len += Vector2.Distance(pts[i - 1], pts[i]);
            return len;
        }

        /// <summary>Extracts the slice [from, to] (arc length) of a polyline.</summary>
        public static void Slice(IReadOnlyList<Vector2> track, float from, float to, List<Vector2> output)
        {
            output.Clear();
            if (track.Count < 2 || to <= from) return;
            float acc = 0f;
            bool started = false;
            for (int i = 1; i < track.Count; i++)
            {
                Vector2 a = track[i - 1], b = track[i];
                float seg = Vector2.Distance(a, b);
                if (seg < 1e-5f) continue;
                float s0 = acc, s1 = acc + seg;
                if (!started && s1 >= from)
                {
                    output.Add(Vector2.LerpUnclamped(a, b, Mathf.Clamp01((from - s0) / seg)));
                    started = true;
                }
                if (started)
                {
                    if (s1 >= to)
                    {
                        output.Add(Vector2.LerpUnclamped(a, b, Mathf.Clamp01((to - s0) / seg)));
                        return;
                    }
                    output.Add(b);
                }
                acc = s1;
            }
        }

        /// <summary>
        /// Builds a complete arrow (round tail cap, body, arrowhead) along a centreline whose last
        /// point is where the arrowhead base sits; the tip extends <see cref="Style.HeadLength"/> beyond it.
        /// </summary>
        public static void BuildArrow(Mesh mesh, IReadOnlyList<Vector2> centreline, Style st, Color color)
        {
            Begin();
            AppendArrow(centreline, st, color);
            End(mesh);
        }

        public static void Begin()
        {
            V.Clear();
            C.Clear();
            T.Clear();
        }

        public static void End(Mesh mesh)
        {
            mesh.Clear();
            mesh.SetVertices(V);
            mesh.SetColors(C);
            mesh.SetTriangles(T, 0);
            mesh.RecalculateBounds();
        }

        public static void AppendArrow(IReadOnlyList<Vector2> centreline, Style st, Color color)
        {
            int n = centreline.Count;
            if (n < 2) return;

            Vector2 end = centreline[n - 1];
            Vector2 dir = Vector2.zero;
            for (int i = n - 2; i >= 0 && dir.sqrMagnitude < 1e-8f; i--) dir = end - centreline[i];
            if (dir.sqrMagnitude < 1e-8f) return;
            dir.Normalize();

            Color32 solid = ToVertex(color);
            Color32 clear = solid;
            clear.a = 0;

            // Body stops slightly inside the arrowhead so the join is seamless.
            float total = Length(centreline);
            float bodyLen = Mathf.Max(0.001f, total + st.HeadLength * 0.4f);
            Sub.Clear();
            for (int i = 0; i < n; i++) Sub.Add(centreline[i]);
            Sub[n - 1] = end + dir * (st.HeadLength * 0.4f); // tuck the body end well inside the solid head
            if (bodyLen > 0.002f) AppendRibbon(Sub, st.HalfWidth, st.Fringe, solid, clear);

            Vector2 tailOut = centreline[0] - centreline[1];
            if (tailOut.sqrMagnitude > 1e-8f) AppendCap(centreline[0], tailOut.normalized, st.HalfWidth, st.Fringe, solid, clear);

            // Arrowhead: crisp triangle with a gently swept base.
            Vector2 nrm = new Vector2(-dir.y, dir.x);
            Vector2 tip = end + dir * st.HeadLength;
            Vector2 baseC = end;
            Poly.Clear();
            Poly.Add(tip);
            Poly.Add(baseC + nrm * st.HeadHalfWidth - dir * st.HeadLength * 0.06f);
            Poly.Add(baseC + dir * st.HeadLength * 0.16f);
            Poly.Add(baseC - nrm * st.HeadHalfWidth - dir * st.HeadLength * 0.06f);
            AppendPolygon(Poly, st.Fringe, solid, clear);
        }

        /// <summary>Soft halo under an arrow (selection, hint): one feathered capsule, no overlaps.</summary>
        public static void AppendHalo(IReadOnlyList<Vector2> centreline, Style st, float extra, Color color)
        {
            if (centreline.Count < 2) return;
            Color32 solid = ToVertex(color);
            Color32 clear = solid;
            clear.a = 0;
            int n = centreline.Count;
            Vector2 end = centreline[n - 1];
            Vector2 dir = (end - centreline[n - 2]).normalized;
            Sub.Clear();
            for (int i = 0; i < n; i++) Sub.Add(centreline[i]);
            Sub[n - 1] = end + dir * st.HeadLength * 0.7f;
            float hw = st.HalfWidth + extra * 0.25f;
            AppendRibbon(Sub, hw, extra, solid, clear);
            AppendCap(Sub[0], (Sub[0] - Sub[1]).normalized, hw, extra, solid, clear);
            AppendCap(Sub[n - 1], dir, hw, extra, solid, clear);
        }

        /// <summary>Half-disc cap facing <paramref name="outward"/>, abutting a ribbon end exactly.</summary>
        private static void AppendCap(Vector2 c, Vector2 outward, float r, float fringe, Color32 solid, Color32 clear)
        {
            const int seg = 12;
            int c0 = V.Count;
            V.Add(c);
            C.Add(solid);
            float baseAng = Mathf.Atan2(outward.y, outward.x) - Mathf.PI * 0.5f;
            for (int i = 0; i <= seg; i++)
            {
                float a = baseAng + Mathf.PI * i / seg;
                Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                V.Add(c + d * r); C.Add(solid);
                V.Add(c + d * (r + fringe)); C.Add(clear);
            }
            for (int i = 0; i < seg; i++)
            {
                int ii = c0 + 1 + i * 2, io = ii + 1, ji = ii + 2, jo = ii + 3;
                T.Add(c0); T.Add(ii); T.Add(ji);
                T.Add(ii); T.Add(io); T.Add(ji);
                T.Add(ji); T.Add(io); T.Add(jo);
            }
        }

        /// <summary>Plain feathered polyline (no caps), e.g. for rings.</summary>
        public static void AppendPolyline(IReadOnlyList<Vector2> pts, float halfWidth, float fringe, Color color)
        {
            if (pts.Count < 2) return;
            Color32 solid = ToVertex(color);
            Color32 clear = solid;
            clear.a = 0;
            Sub.Clear();
            for (int i = 0; i < pts.Count; i++) Sub.Add(pts[i]);
            AppendRibbon(Sub, halfWidth, fringe, solid, clear);
        }

        public static void AppendDisc(Vector2 centre, float radius, float fringe, Color color, int segments)
        {
            Color32 solid = ToVertex(color);
            Color32 clear = solid;
            clear.a = 0;
            AppendDiscRaw(centre, radius, fringe, solid, clear, segments);
        }

        private static void AppendDiscRaw(Vector2 centre, float radius, float fringe, Color32 solid, Color32 clear, int segments)
        {
            int c0 = V.Count;
            V.Add(centre);
            C.Add(solid);
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                V.Add(centre + d * radius);
                C.Add(solid);
                V.Add(centre + d * (radius + fringe));
                C.Add(clear);
            }
            for (int i = 0; i < segments; i++)
            {
                int j = (i + 1) % segments;
                int ii = c0 + 1 + i * 2, io = ii + 1;
                int ji = c0 + 1 + j * 2, jo = ji + 1;
                T.Add(c0); T.Add(ji); T.Add(ii);
                T.Add(ii); T.Add(ji); T.Add(jo);
                T.Add(ii); T.Add(jo); T.Add(io);
            }
        }

        private static void AppendRibbon(List<Vector2> pts, float hw, float fringe, Color32 solid, Color32 clear)
        {
            int n = pts.Count;
            int start = V.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 t;
                if (i == 0) t = pts[1] - pts[0];
                else if (i == n - 1) t = pts[n - 1] - pts[n - 2];
                else t = (pts[i + 1] - pts[i]).normalized + (pts[i] - pts[i - 1]).normalized;
                if (t.sqrMagnitude < 1e-10f) t = Vector2.right;
                t.Normalize();
                Vector2 nn = new Vector2(-t.y, t.x);

                // Miter compensation keeps width constant through arcs.
                float miter = 1f;
                if (i > 0 && i < n - 1)
                {
                    Vector2 segN = (pts[i] - pts[i - 1]);
                    if (segN.sqrMagnitude > 1e-10f)
                    {
                        segN.Normalize();
                        float cos = Vector2.Dot(new Vector2(-segN.y, segN.x), nn);
                        miter = 1f / Mathf.Max(0.5f, cos);
                    }
                }

                Vector2 p = pts[i];
                V.Add(p + nn * (hw + fringe) * miter); C.Add(clear);
                V.Add(p + nn * hw * miter); C.Add(solid);
                V.Add(p - nn * hw * miter); C.Add(solid);
                V.Add(p - nn * (hw + fringe) * miter); C.Add(clear);
            }
            for (int i = 1; i < n; i++)
            {
                int a = start + (i - 1) * 4, b = start + i * 4;
                for (int k = 0; k < 3; k++)
                {
                    T.Add(a + k); T.Add(b + k); T.Add(a + k + 1);
                    T.Add(a + k + 1); T.Add(b + k); T.Add(b + k + 1);
                }
            }
        }

        /// <summary>Filled polygon (fan from first vertex; fine for the convex/near-convex head) with fringe.</summary>
        private static void AppendPolygon(List<Vector2> poly, float fringe, Color32 solid, Color32 clear)
        {
            int n = poly.Count;
            int start = V.Count;
            Vector2 centroid = Vector2.zero;
            for (int i = 0; i < n; i++) centroid += poly[i];
            centroid /= n;

            for (int i = 0; i < n; i++)
            {
                Vector2 prev = poly[(i + n - 1) % n], cur = poly[i], next = poly[(i + 1) % n];
                Vector2 e0 = (cur - prev).normalized, e1 = (next - cur).normalized;
                Vector2 n0 = new Vector2(e0.y, -e0.x), n1 = new Vector2(e1.y, -e1.x);
                // Make normals point outward regardless of winding.
                if (Vector2.Dot(n0, cur - centroid) < 0) { n0 = -n0; n1 = -n1; }
                Vector2 bis = (n0 + n1);
                if (bis.sqrMagnitude < 1e-8f) bis = n0;
                bis.Normalize();
                float cos = Mathf.Max(0.35f, Vector2.Dot(bis, n0));
                V.Add(cur); C.Add(solid);
                V.Add(cur + bis * (fringe / cos)); C.Add(clear);
            }

            int c = V.Count;
            V.Add(centroid); C.Add(solid);
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                int ci = start + i * 2, cj = start + j * 2;
                T.Add(c); T.Add(ci); T.Add(cj);
                T.Add(ci); T.Add(ci + 1); T.Add(cj);
                T.Add(cj); T.Add(ci + 1); T.Add(cj + 1);
            }
        }
    }
}
