using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using P = IronFauna.Core.IronFaunaPalette;

namespace IronFauna.Menu.Lobby
{
    /// <summary>
    /// Smooth procedural geometry for the coach figures: lofted superellipse bodies (torso, limbs, shoes), deformed
    /// ellipsoids (head, ears, eyes), open domes (hair, hats), curved bands (belts, collars, visors) and tubes along a
    /// path (fingers, straps, stripes, cables). Normals are smooth with welded seams; meshes are cached by key.
    /// </summary>
    internal static class CoachMesh
    {
        public struct Ring
        {
            public Vector3 c;
            public float a, b, n;
            public Ring(Vector3 c, float a, float b, float n = 2f) { this.c = c; this.a = a; this.b = b; this.n = n; }
        }

        private static readonly Dictionary<string, Mesh> Cache = new Dictionary<string, Mesh>();

        public static Mesh Cached(string key, Func<Mesh> make)
        {
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            m = make();
            m.name = "Coach_" + key;
            m.hideFlags = HideFlags.DontSave;
            Cache[key] = m;
            return m;
        }

        private static Vector2 Super(float ang, float a, float b, float n)
        {
            float c = Mathf.Cos(ang), s = Mathf.Sin(ang);
            float e = 2f / Mathf.Max(0.5f, n);
            return new Vector2(a * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), e), b * Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), e));
        }

        /// <summary>
        /// Rings stacked along Y (ring plane XZ: a = X radius, b = Z radius) or along Z (ring plane XY: a = X, b = Y).
        /// </summary>
        public static Mesh Loft(IList<Ring> rings, int seg, bool alongZ, bool capStart, bool capEnd, Func<Vector3, Vector3> deform = null)
        {
            int R = rings.Count, cols = seg + 1;
            var v = new List<Vector3>(R * cols + 2);
            var uv = new List<Vector2>(R * cols + 2);
            var t = new List<int>(R * seg * 6 + seg * 6);
            float len = 0f;
            var acc = new float[R];
            for (int i = 1; i < R; i++) { len += Vector3.Distance(rings[i].c, rings[i - 1].c); acc[i] = len; }
            for (int i = 0; i < R; i++)
            {
                var r = rings[i];
                for (int j = 0; j < cols; j++)
                {
                    float ang = j / (float)seg * Mathf.PI * 2f;
                    Vector2 p = Super(ang, r.a, r.b, r.n);
                    Vector3 pos = alongZ ? r.c + new Vector3(p.x, p.y, 0f) : r.c + new Vector3(p.x, 0f, p.y);
                    v.Add(deform != null ? deform(pos) : pos);
                    uv.Add(new Vector2(j / (float)seg, len > 0f ? acc[i] / len : 0f));
                }
            }
            for (int i = 0; i < R - 1; i++)
                for (int j = 0; j < seg; j++)
                {
                    int a = i * cols + j, b = (i + 1) * cols + j, c = a + 1, d = b + 1;
                    t.Add(a); t.Add(b); t.Add(c);
                    t.Add(c); t.Add(b); t.Add(d);
                }
            if (capStart)
            {
                int cs = v.Count;
                v.Add(deform != null ? deform(rings[0].c) : rings[0].c); uv.Add(new Vector2(0.5f, 0f));
                for (int j = 0; j < seg; j++) { t.Add(cs); t.Add(j); t.Add(j + 1); }
            }
            if (capEnd)
            {
                int ce = v.Count, L = (R - 1) * cols;
                v.Add(deform != null ? deform(rings[R - 1].c) : rings[R - 1].c); uv.Add(new Vector2(0.5f, 1f));
                for (int j = 0; j < seg; j++) { t.Add(ce); t.Add(L + j + 1); t.Add(L + j); }
            }
            var m = Build(v, uv, t);
            // outward check on a middle side vertex
            int mi = (R / 2) * cols + seg / 4;
            Vector3 center = rings[R / 2].c;
            Orient(m, mi, center);
            WeldSeam(m, R, cols);
            m.RecalculateTangents();
            return m;
        }

        /// <summary>Keys: (axis position, a, b, offset). Offset moves the ring along Z (Y-lofts) or Y (Z-lofts). Catmull-Rom smoothed.</summary>
        public static List<Ring> Profile(Vector4[] k, int per, float n, float dx = 0f, bool alongZ = false, float grow = 0f)
        {
            var list = new List<Ring>();
            for (int i = 0; i < k.Length - 1; i++)
            {
                Vector4 p0 = k[Mathf.Max(0, i - 1)], p1 = k[i], p2 = k[i + 1], p3 = k[Mathf.Min(k.Length - 1, i + 2)];
                int steps = i == k.Length - 2 ? per + 1 : per;
                for (int s = 0; s < steps; s++)
                {
                    float u = s / (float)per;
                    Vector4 q = CatmullRom(p0, p1, p2, p3, u);
                    q.x = Mathf.Lerp(p1.x, p2.x, u);   // keep the axis monotonic
                    Vector3 c = alongZ ? new Vector3(dx, q.w, q.x) : new Vector3(dx, q.x, q.w);
                    list.Add(new Ring(c, Mathf.Max(0.0005f, q.y + grow), Mathf.Max(0.0005f, q.z + grow), n));
                }
            }
            return list;
        }

        private static Vector4 CatmullRom(Vector4 p0, Vector4 p1, Vector4 p2, Vector4 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        public static Mesh Ellipsoid(Vector3 r, int lat, int lon, Func<Vector3, Vector3> deform = null)
        {
            var rings = new List<Ring>();
            for (int i = 0; i <= lat; i++)
            {
                float th = Mathf.Lerp(0.03f, Mathf.PI - 0.03f, i / (float)lat);
                rings.Add(new Ring(new Vector3(0f, -r.y * Mathf.Cos(th), 0f), r.x * Mathf.Sin(th), r.z * Mathf.Sin(th)));
            }
            return Loft(rings, lon, false, true, true, deform);
        }

        /// <summary>Open dome over +Y (hair, hat crowns). thetaMax(phi): how far down it reaches; phi 0 = front (+Z), PI = back.</summary>
        public static Mesh Dome(Vector3 r, Func<float, float> thetaMaxDeg, int lat, int lon, float lip, float yScaleBottom = 1f)
        {
            int cols = lon + 1;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            int rows = lat + 1 + (lip > 0f ? 1 : 0);
            for (int k = 0; k < rows; k++)
            {
                for (int j = 0; j < cols; j++)
                {
                    float phi = j / (float)lon * Mathf.PI * 2f;
                    float thMax = thetaMaxDeg(phi) * Mathf.Deg2Rad;
                    bool isLip = k > lat;
                    float th = thMax * Mathf.Min(k, lat) / lat;
                    float sx = Mathf.Sin(th) * Mathf.Sin(phi), sz = Mathf.Sin(th) * Mathf.Cos(phi), sy = Mathf.Cos(th);
                    float yk = sy < 0f ? sy * yScaleBottom : sy;
                    Vector3 p = new Vector3(r.x * sx, r.y * yk, r.z * sz);
                    if (isLip) p = new Vector3(p.x * (1f - lip), p.y + lip * r.y * 0.25f, p.z * (1f - lip));
                    v.Add(p);
                    uv.Add(new Vector2(j / (float)lon, k / (float)lat));
                }
            }
            for (int k = 0; k < rows - 1; k++)
                for (int j = 0; j < lon; j++)
                {
                    int a = k * cols + j, b = (k + 1) * cols + j, c = a + 1, d = b + 1;
                    t.Add(a); t.Add(b); t.Add(c);
                    t.Add(c); t.Add(b); t.Add(d);
                }
            var m = Build(v, uv, t);
            Orient(m, (lat / 2) * cols + lon / 4, Vector3.zero);
            WeldSeam(m, rows, cols);
            m.RecalculateTangents();
            return m;
        }

        /// <summary>A curved slab around the Y axis (belts, cuffs, collars, visors). phi 0 = front (+Z).</summary>
        public static Mesh Band(float ra, float rb, float y0, float y1, float phi0, float phi1, int seg, float thick, float flare = 0f, float n = 2f)
        {
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            bool full = Mathf.Abs(phi1 - phi0) >= Mathf.PI * 2f - 0.001f;
            Vector3 P(float phi, float y, bool outer)
            {
                float k = outer ? 1f : 1f - thick / Mathf.Max(0.001f, Mathf.Min(ra, rb));
                float f = 1f + flare * Mathf.InverseLerp(y1, y0, y);
                Vector2 q = Super(Mathf.PI * 0.5f - phi, ra * k * f, rb * k * f, n);   // x = sin(phi), z = cos(phi), superellipse
                return new Vector3(q.x, y, q.y);
            }
            void Strip(Func<int, Vector3> A, Func<int, Vector3> B, Vector3 refDir, bool radialOut)
            {
                int start = v.Count;
                for (int j = 0; j <= seg; j++)
                {
                    v.Add(A(j)); v.Add(B(j));
                    uv.Add(new Vector2(j / (float)seg, 0f)); uv.Add(new Vector2(j / (float)seg, 1f));
                }
                // decide winding from the first quad
                Vector3 a0 = v[start], b0 = v[start + 1], a1 = v[start + 2];
                Vector3 sn = Vector3.Cross(b0 - a0, a1 - a0);
                Vector3 want = radialOut ? new Vector3(a0.x, 0f, a0.z) : refDir;
                bool flip = Vector3.Dot(sn, want) < 0f;
                for (int j = 0; j < seg; j++)
                {
                    int a = start + j * 2, b = a + 1, c = a + 2, d = a + 3;
                    if (!flip) { t.Add(a); t.Add(b); t.Add(c); t.Add(c); t.Add(b); t.Add(d); }
                    else { t.Add(a); t.Add(c); t.Add(b); t.Add(c); t.Add(d); t.Add(b); }
                }
            }
            float Ph(int j) => Mathf.Lerp(phi0, phi1, j / (float)seg);
            Strip(j => P(Ph(j), y0, true), j => P(Ph(j), y1, true), Vector3.zero, true);                       // outer
            Strip(j => P(Ph(j), y0, false), j => P(Ph(j), y1, false), Vector3.zero, true);                     // inner (flip below)
            for (int i = t.Count - seg * 6; i < t.Count; i += 3) { int tmp = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = tmp; }
            Strip(j => P(Ph(j), y1, false), j => P(Ph(j), y1, true), Vector3.up, false);                      // top
            Strip(j => P(Ph(j), y0, false), j => P(Ph(j), y0, true), Vector3.down, false);                    // bottom
            if (!full)
            {
                foreach (float ph in new[] { phi0, phi1 })
                {
                    int s = v.Count;
                    v.Add(P(ph, y0, false)); v.Add(P(ph, y0, true)); v.Add(P(ph, y1, true)); v.Add(P(ph, y1, false));
                    for (int q = 0; q < 4; q++) uv.Add(Vector2.zero);
                    Vector3 tang = new Vector3(Mathf.Cos(ph), 0f, -Mathf.Sin(ph)) * (ph == phi0 ? -1f : 1f) * Mathf.Sign(phi1 - phi0);
                    Vector3 cn = Vector3.Cross(v[s + 1] - v[s], v[s + 3] - v[s]);
                    if (Vector3.Dot(cn, tang) >= 0f) { t.Add(s); t.Add(s + 1); t.Add(s + 2); t.Add(s); t.Add(s + 2); t.Add(s + 3); }
                    else { t.Add(s); t.Add(s + 2); t.Add(s + 1); t.Add(s); t.Add(s + 3); t.Add(s + 2); }
                }
            }
            var m = Build(v, uv, t);
            m.RecalculateTangents();
            return m;
        }

        /// <summary>Tube along a path (parallel-transport frames), radius r0 -> r1, rounded ends.</summary>
        public static Mesh Tube(IList<Vector3> path, float r0, float r1, int seg, float squash = 1f, Vector3 hint = default)
        {
            var pts = Smooth(path, 4);
            int R = pts.Count, cols = seg + 1;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            Vector3 prevN = Vector3.zero;
            var centers = new List<Vector3>();
            for (int i = 0; i < R; i++)
            {
                Vector3 tan = (i < R - 1 ? pts[i + 1] - pts[i] : pts[i] - pts[i - 1]).normalized;
                if (i > 0 && i < R - 1) tan = (pts[i + 1] - pts[i - 1]).normalized;
                Vector3 n;
                if (i > 0) n = Vector3.ProjectOnPlane(prevN, tan).normalized;
                else if (hint.sqrMagnitude > 0f && Vector3.ProjectOnPlane(hint, tan).sqrMagnitude > 1e-6f) n = Vector3.ProjectOnPlane(hint, tan).normalized;   // flat side faces the hint (straps on a body)
                else n = Vector3.Cross(tan, Mathf.Abs(tan.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                if (n.sqrMagnitude < 1e-6f) n = Vector3.Cross(tan, Vector3.right).normalized;
                prevN = n;
                Vector3 b = Vector3.Cross(tan, n);
                float r = Mathf.Lerp(r0, r1, i / (float)(R - 1));
                centers.Add(pts[i]);
                for (int j = 0; j < cols; j++)
                {
                    float a = j / (float)seg * Mathf.PI * 2f;
                    v.Add(pts[i] + (n * Mathf.Cos(a) * squash + b * Mathf.Sin(a)) * r);
                    uv.Add(new Vector2(j / (float)seg, i / (float)(R - 1)));
                }
            }
            for (int i = 0; i < R - 1; i++)
                for (int j = 0; j < seg; j++)
                {
                    int a = i * cols + j, b = (i + 1) * cols + j, c = a + 1, d = b + 1;
                    t.Add(a); t.Add(b); t.Add(c);
                    t.Add(c); t.Add(b); t.Add(d);
                }
            int cs = v.Count;
            v.Add(pts[0] - (pts[1] - pts[0]).normalized * r0 * 0.6f); uv.Add(Vector2.zero);
            for (int j = 0; j < seg; j++) { t.Add(cs); t.Add(j); t.Add(j + 1); }
            int ce = v.Count, L = (R - 1) * cols;
            v.Add(pts[R - 1] + (pts[R - 1] - pts[R - 2]).normalized * r1 * 0.6f); uv.Add(Vector2.one);
            for (int j = 0; j < seg; j++) { t.Add(ce); t.Add(L + j + 1); t.Add(L + j); }
            var m = Build(v, uv, t);
            Orient(m, (R / 2) * cols + seg / 4, centers[R / 2]);
            WeldSeam(m, R, cols);
            m.RecalculateTangents();
            return m;
        }

        /// <summary>Box with rounded (quarter-round) edges and corners, with UVs and tangents.</summary>
        public static Mesh RoundBox(Vector3 s, float bevel)
        {
            float hx = s.x * 0.5f, hy = s.y * 0.5f, hz = s.z * 0.5f;
            float b = Mathf.Max(0.0004f, Mathf.Min(bevel, Mathf.Min(hx, Mathf.Min(hy, hz)) * 0.9f));
            const float n = 7f;
            var rings = new List<Ring>
            {
                new Ring(new Vector3(0f, -hy, 0f), hx - b, hz - b, n),
                new Ring(new Vector3(0f, -hy + 0.29f * b, 0f), hx - 0.29f * b, hz - 0.29f * b, n),
                new Ring(new Vector3(0f, -hy + b, 0f), hx, hz, n),
                new Ring(new Vector3(0f, hy - b, 0f), hx, hz, n),
                new Ring(new Vector3(0f, hy - 0.29f * b, 0f), hx - 0.29f * b, hz - 0.29f * b, n),
                new Ring(new Vector3(0f, hy, 0f), hx - b, hz - b, n),
            };
            return Loft(rings, 24, false, true, true);
        }

        private static List<Vector3> Smooth(IList<Vector3> path, int per)
        {
            var o = new List<Vector3>();
            if (path.Count < 3) { o.AddRange(path); return o; }
            for (int i = 0; i < path.Count - 1; i++)
            {
                Vector3 p0 = path[Mathf.Max(0, i - 1)], p1 = path[i], p2 = path[i + 1], p3 = path[Mathf.Min(path.Count - 1, i + 2)];
                for (int s = 0; s < per; s++)
                {
                    float u = s / (float)per, u2 = u * u, u3 = u2 * u;
                    o.Add(0.5f * (2f * p1 + (-p0 + p2) * u + (2f * p0 - 5f * p1 + 4f * p2 - p3) * u2 + (-p0 + 3f * p1 - 3f * p2 + p3) * u3));
                }
            }
            o.Add(path[path.Count - 1]);
            return o;
        }

        private static Mesh Build(List<Vector3> v, List<Vector2> uv, List<int> t)
        {
            var m = new Mesh();
            if (v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Flips every triangle if the sample vertex's normal points inward.</summary>
        private static void Orient(Mesh m, int sample, Vector3 center)
        {
            var n = m.normals;
            var v = m.vertices;
            if (sample < 0 || sample >= v.Length) return;
            if (Vector3.Dot(n[sample], v[sample] - center) >= 0f) return;
            var t = m.triangles;
            for (int i = 0; i < t.Length; i += 3) { int tmp = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = tmp; }
            m.triangles = t;
            m.RecalculateNormals();
        }

        private static void WeldSeam(Mesh m, int rows, int cols)
        {
            var n = m.normals;
            for (int i = 0; i < rows; i++)
            {
                int a = i * cols, b = i * cols + cols - 1;
                if (b >= n.Length) break;
                Vector3 avg = (n[a] + n[b]).normalized;
                n[a] = avg; n[b] = avg;
            }
            m.normals = n;
        }
    }

    /// <summary>PBR materials for the coaches: generated weave / knit / denim / leather / skin / hair textures with normal maps.</summary>
    internal static class CoachMats
    {
        public enum Fab { Cotton, Knit, Denim, Leather, Satin, Nylon, Rubber, Skin, Hair, Metal, Gold, Chrome, Plastic, Lens, Glow, Eye, Canvas, Copper }

        private static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();
        private static readonly Dictionary<Fab, Texture2D[]> Tex = new Dictionary<Fab, Texture2D[]>();
        private static Shader _lit;

        public static Material Get(Fab f, Color c, bool twoSided = false)
        {
            string key = f + "_" + ColorUtility.ToHtmlStringRGB(c) + (twoSided ? "_2s" : "");
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            if (_lit == null) _lit = Shader.Find("Universal Render Pipeline/Lit");
            if (_lit == null && GraphicsSettings.currentRenderPipeline != null && GraphicsSettings.currentRenderPipeline.defaultMaterial != null)
                _lit = GraphicsSettings.currentRenderPipeline.defaultMaterial.shader;   // builds: the pipeline's default Lit
            m = new Material(_lit != null ? _lit : Shader.Find("Standard")) { name = "Coach_" + key, hideFlags = HideFlags.DontSave };
            float metal = 0f, smooth = 0.2f, bump = 0f;
            Vector2 tiling = new Vector2(6f, 6f);
            switch (f)
            {
                case Fab.Cotton: smooth = 0.16f; bump = 0.55f; break;
                case Fab.Canvas: smooth = 0.14f; bump = 0.8f; tiling = new Vector2(8f, 8f); break;
                case Fab.Knit: smooth = 0.10f; bump = 1.0f; tiling = new Vector2(10f, 8f); break;
                case Fab.Denim: smooth = 0.18f; bump = 0.9f; tiling = new Vector2(9f, 9f); break;
                case Fab.Leather: smooth = 0.52f; bump = 0.45f; tiling = new Vector2(5f, 5f); break;
                case Fab.Satin: smooth = 0.74f; bump = 0.18f; tiling = new Vector2(12f, 12f); break;
                case Fab.Nylon: smooth = 0.46f; bump = 0.3f; tiling = new Vector2(10f, 10f); break;
                case Fab.Rubber: smooth = 0.24f; bump = 0.4f; break;
                case Fab.Skin: smooth = 0.36f; bump = 0.22f; tiling = new Vector2(3f, 3f); break;
                case Fab.Hair: smooth = 0.42f; bump = 0.9f; tiling = new Vector2(10f, 1.5f); break;
                case Fab.Metal: metal = 0.85f; smooth = 0.55f; break;
                case Fab.Gold: metal = 1f; smooth = 0.8f; break;
                case Fab.Chrome: metal = 1f; smooth = 0.92f; break;
                case Fab.Copper: metal = 1f; smooth = 0.62f; break;
                case Fab.Plastic: smooth = 0.62f; break;
                case Fab.Lens: metal = 0.7f; smooth = 0.96f; break;
                case Fab.Eye: smooth = 0.92f; break;
                case Fab.Glow: smooth = 0.6f; break;
            }
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            var tex = Textures(f);
            if (tex != null)
            {
                m.SetTexture("_BaseMap", tex[0]);
                m.mainTexture = tex[0];
                m.SetTextureScale("_BaseMap", tiling);
                if (bump > 0f && m.HasProperty("_BumpMap"))
                {
                    m.SetTexture("_BumpMap", tex[1]);
                    m.SetFloat("_BumpScale", bump);
                    m.EnableKeyword("_NORMALMAP");
                }
            }
            if (f == Fab.Glow)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", c * 2.6f);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            if (twoSided && m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            Cache[key] = m;
            return m;
        }

        private static float Hash(int x, int y, int s)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + s * 982451653;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0x7fffffff) / (float)0x7fffffff;
            }
        }

        private static float Noise(float u, float v, int cells, int s)
        {
            float x = u * cells, y = v * cells;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            float a = Hash(x0 % cells, y0 % cells, s), b = Hash((x0 + 1) % cells, y0 % cells, s);
            float c = Hash(x0 % cells, (y0 + 1) % cells, s), d = Hash((x0 + 1) % cells, (y0 + 1) % cells, s);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        private static float Height(Fab f, float u, float v)
        {
            const float Tau = Mathf.PI * 2f;
            switch (f)
            {
                case Fab.Cotton:
                case Fab.Satin:
                case Fab.Nylon:
                    return 0.5f + 0.22f * Mathf.Sin(Tau * u * 24f) * Mathf.Sin(Tau * v * 24f) + 0.12f * Noise(u, v, 32, 1);
                case Fab.Canvas:
                    return 0.5f + 0.3f * Mathf.Abs(Mathf.Sin(Tau * u * 16f)) * 0.5f + 0.3f * Mathf.Abs(Mathf.Sin(Tau * v * 16f)) * 0.5f + 0.1f * Noise(u, v, 32, 2);
                case Fab.Knit:
                {
                    float rib = Mathf.Abs(Mathf.Sin(Mathf.PI * u * 12f));
                    float stitch = 0.5f + 0.5f * Mathf.Sin(Tau * (v * 24f + rib * 0.5f));
                    return 0.25f + 0.55f * rib * (0.75f + 0.25f * stitch) + 0.08f * Noise(u, v, 32, 3);
                }
                case Fab.Denim:
                    return 0.5f + 0.35f * (Mathf.Repeat((u + v) * 22f, 1f) - 0.5f) + 0.15f * Noise(u, v, 64, 4);
                case Fab.Leather:
                    return 0.45f * Noise(u, v, 16, 5) + 0.35f * Noise(u, v, 48, 6) + 0.2f * Noise(u, v, 96, 7);
                case Fab.Rubber:
                    return 0.5f + 0.3f * Mathf.Sign(Mathf.Sin(Tau * v * 20f)) * 0.5f;
                case Fab.Skin:
                    return 0.6f * Noise(u, v, 64, 8) + 0.4f * Noise(u, v, 24, 9);
                case Fab.Hair:
                    return 0.6f * Noise(u * 1f, v * 0.06f, 96, 10) + 0.4f * Noise(u, v * 0.2f, 48, 11);
                default:
                    return 0.5f;
            }
        }

        private static Texture2D[] Textures(Fab f)
        {
            switch (f)
            {
                case Fab.Metal: case Fab.Gold: case Fab.Chrome: case Fab.Copper: case Fab.Plastic: case Fab.Lens: case Fab.Glow: case Fab.Eye:
                    return null;
            }
            if (Tex.TryGetValue(f, out var cached)) return cached;
            const int S = 128;
            var h = new float[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                    h[y * S + x] = Height(f, (x + 0.5f) / S, (y + 0.5f) / S);
            var alb = new Color32[S * S];
            var nrm = new Color32[S * S];
            float strength = f == Fab.Skin ? 2f : 5f;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float hc = h[y * S + x];
                    float g = Mathf.Clamp01(0.82f + 0.22f * hc);
                    if (f == Fab.Skin) g = Mathf.Clamp01(0.9f + 0.1f * hc);
                    if (f == Fab.Denim) g = Mathf.Clamp01(0.7f + 0.4f * hc);
                    if (f == Fab.Hair) g = Mathf.Clamp01(0.7f + 0.45f * hc);
                    byte gb = (byte)(g * 255f);
                    alb[y * S + x] = new Color32(gb, gb, gb, 255);
                    float dx = h[y * S + (x + 1) % S] - h[y * S + (x - 1 + S) % S];
                    float dy = h[((y + 1) % S) * S + x] - h[((y - 1 + S) % S) * S + x];
                    Vector3 n = new Vector3(-dx * strength, -dy * strength, 1f).normalized;
                    nrm[y * S + x] = new Color32((byte)((n.x * 0.5f + 0.5f) * 255f), (byte)((n.y * 0.5f + 0.5f) * 255f), (byte)((n.z * 0.5f + 0.5f) * 255f), 255);
                }
            var a = new Texture2D(S, S, TextureFormat.RGBA32, true) { name = "CoachAlb_" + f, wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.DontSave };
            a.SetPixels32(alb); a.Apply(true, true);
            var n2 = new Texture2D(S, S, TextureFormat.RGBA32, true, true) { name = "CoachNrm_" + f, wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.DontSave };
            n2.SetPixels32(nrm); n2.Apply(true, true);
            var pair = new[] { a, n2 };
            Tex[f] = pair;
            return pair;
        }

        /// <summary>Soft round sprite for the legendary aura particles.</summary>
        private static Material _spark;
        public static Material Spark()
        {
            if (_spark != null) return _spark;
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh == null) return null;
            const int S = 32;
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = (x + 0.5f) / S * 2f - 1f, dy = (y + 0.5f) / S * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    px[y * S + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
                }
            var t = new Texture2D(S, S, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
            t.SetPixels32(px); t.Apply();
            _spark = new Material(sh) { hideFlags = HideFlags.DontSave };
            _spark.SetFloat("_Surface", 1f);
            _spark.SetFloat("_Blend", 2f);
            _spark.SetOverrideTag("RenderType", "Transparent");
            _spark.renderQueue = (int)RenderQueue.Transparent;
            _spark.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            _spark.SetInt("_DstBlend", (int)BlendMode.One);
            _spark.SetInt("_ZWrite", 0);
            _spark.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _spark.EnableKeyword("_BLENDMODE_ADD");
            _spark.SetTexture("_BaseMap", t);
            _spark.mainTexture = t;
            return _spark;
        }
    }
}
