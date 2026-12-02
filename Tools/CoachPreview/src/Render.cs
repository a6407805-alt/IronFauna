using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>Tiny CPU rasterizer: perspective, z-buffer, back-face culling like Unity, PBR-ish shading, studio lights.</summary>
public sealed class Renderer3
{
    public sealed class Item { public Vector3[] v, n; public int[] t; public Vector3 albedo; public float metal, smooth; public bool emissive, twoSided; }
    public readonly List<Item> items = new List<Item>();

    static Vector3 Lin(Color c) => new Vector3(Mathf.Pow(c.r, 2.2f), Mathf.Pow(c.g, 2.2f), Mathf.Pow(c.b, 2.2f));

    public void Add(Transform root)
    {
        void Walk(Transform t)
        {
            var mf = t.gameObject.GetComponent<MeshFilter>();
            var mr = t.gameObject.GetComponent<MeshRenderer>();
            if (mf != null && mr != null && mf.sharedMesh != null)
            {
                var m = t.localToWorldMatrix;
                var mesh = mf.sharedMesh;
                var v = mesh.vertices; var n = mesh.normals;
                for (int i = 0; i < v.Length; i++) { v[i] = m.MultiplyPoint3x4(v[i]); n[i] = m.MultiplyVector(n[i]).normalized; }
                var mat = mr.sharedMaterial;
                items.Add(new Item
                {
                    v = v, n = n, t = mesh.triangles, albedo = Lin(mat.color),
                    metal = mat.floats.TryGetValue("_Metallic", out var mm) ? mm : 0f,
                    smooth = mat.floats.TryGetValue("_Smoothness", out var ss) ? ss : 0.5f,
                    emissive = mat.keywords.Contains("_EMISSION"),
                    twoSided = mat.floats.TryGetValue("_Cull", out var cu) && cu == 0f,
                });
            }
            foreach (var c in t.children) Walk(c);
        }
        Walk(root);
    }

    public void Render(string path, Vector3 cam, Vector3 target, float fovDeg, int W, int H)
    {
        var col = new Vector3[W * H];
        var zb = new float[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float g = 1f - y / (float)H;
                col[y * W + x] = new Vector3(0.012f, 0.014f, 0.018f) * 1f + new Vector3(0.03f, 0.035f, 0.045f) * g;
                zb[y * W + x] = float.MaxValue;
            }
        Vector3 f = (target - cam).normalized, r = Vector3.Cross(Vector3.up, f).normalized, u = Vector3.Cross(f, r);
        float focal = H * 0.5f / Mathf.Tan(fovDeg * 0.5f * Mathf.Deg2Rad);
        Vector3 keyDir = new Vector3(-0.5f, 0.75f, 0.45f).normalized, fillDir = new Vector3(0.7f, 0.25f, 0.5f).normalized, rimDir = new Vector3(0.3f, 0.5f, -0.8f).normalized;
        Vector3 keyC = new Vector3(2.6f, 2.45f, 2.2f), fillC = new Vector3(0.45f, 0.55f, 0.75f), rimC = new Vector3(1.2f, 1.6f, 2.2f);
        foreach (var it in items)
        {
            int nv = it.v.Length;
            var sx = new float[nv]; var sy = new float[nv]; var sz = new float[nv];
            for (int i = 0; i < nv; i++)
            {
                Vector3 d = it.v[i] - cam;
                float z = Vector3.Dot(d, f);
                sz[i] = z;
                sx[i] = W * 0.5f + Vector3.Dot(d, r) / z * focal;
                sy[i] = H * 0.5f - Vector3.Dot(d, u) / z * focal;
            }
            for (int k = 0; k < it.t.Length; k += 3)
            {
                int a = it.t[k], b = it.t[k + 1], c = it.t[k + 2];
                if (sz[a] < 0.05f || sz[b] < 0.05f || sz[c] < 0.05f) continue;
                Vector3 fn = Vector3.Cross(it.v[b] - it.v[a], it.v[c] - it.v[a]);
                bool back = Vector3.Dot(fn, cam - it.v[a]) < 0f;
                if (back && !it.twoSided) continue;
                float minx = Math.Max(0, (int)Math.Floor(Math.Min(sx[a], Math.Min(sx[b], sx[c]))));
                float maxx = Math.Min(W - 1, (int)Math.Ceiling(Math.Max(sx[a], Math.Max(sx[b], sx[c]))));
                float miny = Math.Max(0, (int)Math.Floor(Math.Min(sy[a], Math.Min(sy[b], sy[c]))));
                float maxy = Math.Min(H - 1, (int)Math.Ceiling(Math.Max(sy[a], Math.Max(sy[b], sy[c]))));
                float area = (sx[b] - sx[a]) * (sy[c] - sy[a]) - (sx[c] - sx[a]) * (sy[b] - sy[a]);
                if (Math.Abs(area) < 1e-9f) continue;
                for (int py = (int)miny; py <= maxy; py++)
                    for (int px = (int)minx; px <= maxx; px++)
                    {
                        float qx = px + 0.5f, qy = py + 0.5f;
                        float w0 = ((sx[b] - qx) * (sy[c] - qy) - (sx[c] - qx) * (sy[b] - qy)) / area;
                        float w1 = ((sx[c] - qx) * (sy[a] - qy) - (sx[a] - qx) * (sy[c] - qy)) / area;
                        float w2 = 1f - w0 - w1;
                        if (w0 < 0 || w1 < 0 || w2 < 0) continue;
                        float iz = w0 / sz[a] + w1 / sz[b] + w2 / sz[c];
                        float z = 1f / iz;
                        int idx = py * W + px;
                        if (z >= zb[idx]) continue;
                        zb[idx] = z;
                        Vector3 N = ((it.n[a] * (w0 / sz[a]) + it.n[b] * (w1 / sz[b]) + it.n[c] * (w2 / sz[c])) * z).normalized;
                        Vector3 P = (it.v[a] * (w0 / sz[a]) + it.v[b] * (w1 / sz[b]) + it.v[c] * (w2 / sz[c])) * z;
                        Vector3 V = (cam - P).normalized;
                        if (Vector3.Dot(N, V) < 0f) N = -N;
                        col[idx] = Shade(it, N, V, keyDir, fillDir, rimDir, keyC, fillC, rimC);
                    }
            }
        }
        var bytes = new byte[W * H * 3];
        for (int i = 0; i < W * H; i++)
        {
            Vector3 c = col[i];
            bytes[i * 3] = Tone(c.x); bytes[i * 3 + 1] = Tone(c.y); bytes[i * 3 + 2] = Tone(c.z);
        }
        File.WriteAllBytes(path, bytes);
    }

    static byte Tone(float x)
    {
        x = Math.Max(0f, x);
        float a = (x * (2.51f * x + 0.03f)) / (x * (2.43f * x + 0.59f) + 0.14f);
        return (byte)Math.Round(Math.Pow(Mathf.Clamp01(a), 1 / 2.2) * 255);
    }

    static Vector3 Mul(Vector3 a, Vector3 b) => new Vector3(a.x * b.x, a.y * b.y, a.z * b.z);

    static Vector3 Shade(Item it, Vector3 N, Vector3 V, Vector3 k, Vector3 fl, Vector3 rm, Vector3 kc, Vector3 fc, Vector3 rc)
    {
        if (it.emissive) return it.albedo * 2.2f;
        Vector3 spec0 = Vector3.Lerp(new Vector3(0.04f, 0.04f, 0.04f), it.albedo, it.metal);
        Vector3 diff = it.albedo * (1f - it.metal);
        float shin = Mathf.Pow(2f, 1f + it.smooth * 10f);
        Vector3 c = Vector3.zero;
        foreach (var (L, C) in new[] { (k, kc), (fl, fc), (rm, rc) })
        {
            float nl = Math.Max(0f, Vector3.Dot(N, L));
            Vector3 Hh = (L + V).normalized;
            float s = Mathf.Pow(Math.Max(0f, Vector3.Dot(N, Hh)), shin) * (shin + 8f) / 25f;
            c += Mul(diff * nl + spec0 * s * nl, C) * 0.33f;
        }
        // ambient sky + environment reflection (studio: bright top softbox, dark floor)
        float up = N.y * 0.5f + 0.5f;
        c += Mul(diff, new Vector3(0.05f, 0.055f, 0.065f) * (0.4f + up));
        Vector3 R = (N * (2f * Vector3.Dot(N, V)) - V).normalized;
        float env = 0.04f + 0.9f * Mathf.Pow(Mathf.Clamp01(R.y * 0.5f + 0.5f), 3f) + 0.5f * Mathf.Pow(Mathf.Clamp01(-R.x * 0.7f + R.y * 0.3f), 8f);
        c += spec0 * env * (0.25f + it.smooth * 0.75f);
        return c;
    }
}
