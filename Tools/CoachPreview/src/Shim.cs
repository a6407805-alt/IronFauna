// Minimal CPU-side stand-in for the UnityEngine types the coach figure code uses, so it can run outside Unity
// and export what it builds as OBJ for an offline preview render.
using System;
using System.Collections.Generic;

namespace UnityEngine.Rendering
{
    public enum IndexFormat { UInt16, UInt32 }
    public enum RenderQueue { Transparent = 3000 }
    public enum BlendMode { Zero, One, SrcAlpha = 5 }
    public class RenderPipelineAsset { public UnityEngine.Material defaultMaterial; }
    public static class GraphicsSettings { public static RenderPipelineAsset currentRenderPipeline => null; }
}

namespace UnityEngine
{
    public enum HideFlags { None = 0, DontSave = 52 }
    public enum TextureFormat { RGBA32 }
    public enum TextureWrapMode { Repeat, Clamp }
    public enum MaterialGlobalIlluminationFlags { None, RealtimeEmissive }
    public enum ParticleSystemSimulationSpace { Local, World }
    public enum ParticleSystemShapeType { Cone, Circle }
    public enum ParticleSystemStopBehavior { StopEmittingAndClear }

    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero => new Vector2(0, 0);
        public static Vector2 one => new Vector2(1, 1);
    }

    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 zero => new Vector3(0, 0, 0);
        public static Vector3 one => new Vector3(1, 1, 1);
        public static Vector3 up => new Vector3(0, 1, 0);
        public static Vector3 down => new Vector3(0, -1, 0);
        public static Vector3 forward => new Vector3(0, 0, 1);
        public static Vector3 back => new Vector3(0, 0, -1);
        public static Vector3 right => new Vector3(1, 0, 0);
        public static Vector3 left => new Vector3(-1, 0, 0);
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator -(Vector3 a) => new Vector3(-a.x, -a.y, -a.z);
        public static Vector3 operator *(Vector3 a, float d) => new Vector3(a.x * d, a.y * d, a.z * d);
        public static Vector3 operator *(float d, Vector3 a) => new Vector3(a.x * d, a.y * d, a.z * d);
        public static Vector3 operator /(Vector3 a, float d) => new Vector3(a.x / d, a.y / d, a.z / d);
        public float sqrMagnitude => x * x + y * y + z * z;
        public float magnitude => (float)Math.Sqrt(sqrMagnitude);
        public Vector3 normalized { get { float m = magnitude; return m > 1e-9f ? this / m : zero; } }
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static Vector3 Cross(Vector3 a, Vector3 b) => new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        public static float Distance(Vector3 a, Vector3 b) => (a - b).magnitude;
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) { t = Mathf.Clamp01(t); return a + (b - a) * t; }
        public static Vector3 ProjectOnPlane(Vector3 v, Vector3 n) { float s = n.sqrMagnitude; return s < 1e-12f ? v : v - n * (Dot(v, n) / s); }
        public static Vector3 Scale(Vector3 a, Vector3 b) => new Vector3(a.x * b.x, a.y * b.y, a.z * b.z);
        public override string ToString() => $"({x:0.000}, {y:0.000}, {z:0.000})";
    }

    public struct Vector4
    {
        public float x, y, z, w;
        public Vector4(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Vector4 operator +(Vector4 a, Vector4 b) => new Vector4(a.x + b.x, a.y + b.y, a.z + b.z, a.w + b.w);
        public static Vector4 operator -(Vector4 a, Vector4 b) => new Vector4(a.x - b.x, a.y - b.y, a.z - b.z, a.w - b.w);
        public static Vector4 operator -(Vector4 a) => new Vector4(-a.x, -a.y, -a.z, -a.w);
        public static Vector4 operator *(Vector4 a, float d) => new Vector4(a.x * d, a.y * d, a.z * d, a.w * d);
        public static Vector4 operator *(float d, Vector4 a) => a * d;
        public static Vector4 Lerp(Vector4 a, Vector4 b, float t) { t = Mathf.Clamp01(t); return a + (b - a) * t; }
    }

    public struct Quaternion
    {
        public float x, y, z, w;
        public Quaternion(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Quaternion identity => new Quaternion(0, 0, 0, 1);
        public static Quaternion AngleAxis(float deg, Vector3 axis)
        {
            axis = axis.normalized; float h = deg * Mathf.Deg2Rad * 0.5f, s = (float)Math.Sin(h);
            return new Quaternion(axis.x * s, axis.y * s, axis.z * s, (float)Math.Cos(h));
        }
        // Unity: Z first, then X, then Y (applied to the vector in that order) => q = Y * X * Z
        public static Quaternion Euler(float ex, float ey, float ez) => AngleAxis(ey, Vector3.up) * AngleAxis(ex, Vector3.right) * AngleAxis(ez, Vector3.forward);
        public static Quaternion Euler(Vector3 e) => Euler(e.x, e.y, e.z);
        public static Quaternion operator *(Quaternion a, Quaternion b) => new Quaternion(
            a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y,
            a.w * b.y - a.x * b.z + a.y * b.w + a.z * b.x,
            a.w * b.z + a.x * b.y - a.y * b.x + a.z * b.w,
            a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z);
        public static Vector3 operator *(Quaternion q, Vector3 v)
        {
            Vector3 u = new Vector3(q.x, q.y, q.z);
            Vector3 t = 2f * Vector3.Cross(u, v);
            return v + q.w * t + Vector3.Cross(u, t);
        }
        public static Quaternion LookRotation(Vector3 fwd) => LookRotation(fwd, Vector3.up);
        public static Quaternion LookRotation(Vector3 fwd, Vector3 up)
        {
            Vector3 f = fwd.normalized;
            Vector3 r = Vector3.Cross(up, f);
            if (r.sqrMagnitude < 1e-10f) r = Vector3.Cross(Mathf.Abs(f.y) < 0.9f ? Vector3.up : Vector3.right, f);
            r = r.normalized;
            Vector3 u = Vector3.Cross(f, r);
            float m00 = r.x, m01 = u.x, m02 = f.x, m10 = r.y, m11 = u.y, m12 = f.y, m20 = r.z, m21 = u.z, m22 = f.z;
            float tr = m00 + m11 + m22;
            Quaternion q;
            if (tr > 0) { float s = (float)Math.Sqrt(tr + 1) * 2; q = new Quaternion((m21 - m12) / s, (m02 - m20) / s, (m10 - m01) / s, 0.25f * s); }
            else if (m00 > m11 && m00 > m22) { float s = (float)Math.Sqrt(1 + m00 - m11 - m22) * 2; q = new Quaternion(0.25f * s, (m01 + m10) / s, (m02 + m20) / s, (m21 - m12) / s); }
            else if (m11 > m22) { float s = (float)Math.Sqrt(1 + m11 - m00 - m22) * 2; q = new Quaternion((m01 + m10) / s, 0.25f * s, (m12 + m21) / s, (m02 - m20) / s); }
            else { float s = (float)Math.Sqrt(1 + m22 - m00 - m11) * 2; q = new Quaternion((m02 + m20) / s, (m12 + m21) / s, 0.25f * s, (m10 - m01) / s); }
            return q;
        }
    }

    public struct Matrix4x4
    {
        public Quaternion r; public Vector3 t, s; public bool composite; public float[] m;
        public static Matrix4x4 TRS(Vector3 t, Quaternion r, Vector3 s)
        {
            var M = new Matrix4x4 { m = new float[16] };
            Vector3 ax = r * new Vector3(s.x, 0, 0), ay = r * new Vector3(0, s.y, 0), az = r * new Vector3(0, 0, s.z);
            M.m[0] = ax.x; M.m[1] = ay.x; M.m[2] = az.x; M.m[3] = t.x;
            M.m[4] = ax.y; M.m[5] = ay.y; M.m[6] = az.y; M.m[7] = t.y;
            M.m[8] = ax.z; M.m[9] = ay.z; M.m[10] = az.z; M.m[11] = t.z;
            M.m[15] = 1;
            return M;
        }
        public static Matrix4x4 identity => TRS(Vector3.zero, Quaternion.identity, Vector3.one);
        public static Matrix4x4 operator *(Matrix4x4 a, Matrix4x4 b)
        {
            var M = new Matrix4x4 { m = new float[16] };
            for (int i = 0; i < 4; i++) for (int j = 0; j < 4; j++) { float v = 0; for (int k = 0; k < 4; k++) v += a.m[i * 4 + k] * b.m[k * 4 + j]; M.m[i * 4 + j] = v; }
            return M;
        }
        public Vector3 MultiplyPoint3x4(Vector3 p) => new Vector3(m[0] * p.x + m[1] * p.y + m[2] * p.z + m[3], m[4] * p.x + m[5] * p.y + m[6] * p.z + m[7], m[8] * p.x + m[9] * p.y + m[10] * p.z + m[11]);
        public Vector3 MultiplyVector(Vector3 p) => new Vector3(m[0] * p.x + m[1] * p.y + m[2] * p.z, m[4] * p.x + m[5] * p.y + m[6] * p.z, m[8] * p.x + m[9] * p.y + m[10] * p.z);
    }

    public static class Mathf
    {
        public const float PI = (float)Math.PI, Deg2Rad = PI / 180f, Rad2Deg = 180f / PI;
        public static float Sin(float f) => (float)Math.Sin(f);
        public static float Cos(float f) => (float)Math.Cos(f);
        public static float Atan2(float y, float x) => (float)Math.Atan2(y, x);
        public static float Tan(float f) => (float)Math.Tan(f);
        public static float Pow(float a, float b) => (float)Math.Pow(a, b);
        public static float Sqrt(float a) => (float)Math.Sqrt(a);
        public static float Exp(float a) => (float)Math.Exp(a);
        public static float Abs(float a) => Math.Abs(a);
        public static int Abs(int a) => Math.Abs(a);
        public static float Sign(float a) => a >= 0f ? 1f : -1f;
        public static float Min(float a, float b) => a < b ? a : b;
        public static float Max(float a, float b) => a > b ? a : b;
        public static int Min(int a, int b) => a < b ? a : b;
        public static int Max(int a, int b) => a > b ? a : b;
        public static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;
        public static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v;
        public static float Clamp01(float v) => Clamp(v, 0f, 1f);
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float InverseLerp(float a, float b, float v) => a != b ? Clamp01((v - a) / (b - a)) : 0f;
        public static float Repeat(float t, float l) => Clamp(t - (float)Math.Floor(t / l) * l, 0f, l);
        public static int FloorToInt(float f) => (int)Math.Floor(f);
        public static int RoundToInt(float f) => (int)Math.Round(f);
        public static float Round(float f) => (float)Math.Round(f);
        public static float MoveTowards(float c, float t, float d) => Math.Abs(t - c) <= d ? t : c + Math.Sign(t - c) * d;
    }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color Lerp(Color x, Color y, float t) { t = Mathf.Clamp01(t); return new Color(x.r + (y.r - x.r) * t, x.g + (y.g - x.g) * t, x.b + (y.b - x.b) * t, x.a + (y.a - x.a) * t); }
        public static Color operator *(Color c, float f) => new Color(c.r * f, c.g * f, c.b * f, c.a * f);
        public static Color white => new Color(1, 1, 1);
        public static Color black => new Color(0, 0, 0);
        public static Color clear => new Color(0, 0, 0, 0);
        public static implicit operator Color(Color32 c) => new Color(c.r / 255f, c.g / 255f, c.b / 255f, c.a / 255f);
    }

    public struct Color32
    {
        public byte r, g, b, a;
        public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static implicit operator Color32(Color c) => new Color32((byte)(Mathf.Clamp01(c.r) * 255), (byte)(Mathf.Clamp01(c.g) * 255), (byte)(Mathf.Clamp01(c.b) * 255), (byte)(Mathf.Clamp01(c.a) * 255));
    }

    public static class ColorUtility
    {
        public static string ToHtmlStringRGB(Color c) { Color32 k = c; return $"{k.r:X2}{k.g:X2}{k.b:X2}"; }
    }

    public class Object
    {
        public string name;
        public HideFlags hideFlags;
        public static void Destroy(Object o) { }
        public static void DestroyImmediate(Object o) { }
        public static implicit operator bool(Object o) => o != null;
    }

    public class Texture : Object { public TextureWrapMode wrapMode; }
    public class Texture2D : Texture
    {
        public Texture2D(int w, int h, TextureFormat f, bool mips, bool linear = false) { }
        public void SetPixels32(Color32[] px) { }
        public void Apply(bool mips = true, bool readOnly = false) { }
    }

    public class Shader : Object { public static Shader Find(string n) => n.Contains("Particles") ? null : new Shader { name = n }; }

    public class Material : Object
    {
        public Color color;
        public Texture mainTexture;
        public int renderQueue;
        public MaterialGlobalIlluminationFlags globalIlluminationFlags;
        public Shader shader;
        public readonly Dictionary<string, float> floats = new Dictionary<string, float>();
        public readonly Dictionary<string, Color> colors = new Dictionary<string, Color>();
        public readonly HashSet<string> keywords = new HashSet<string>();
        public Material(Shader s) { }
        public bool HasProperty(string n) => true;
        public void SetColor(string n, Color c) { colors[n] = c; }
        public void SetFloat(string n, float v) { floats[n] = v; }
        public void SetInt(string n, int v) { floats[n] = v; }
        public void SetTexture(string n, Texture t) { }
        public void SetTextureScale(string n, Vector2 s) { }
        public void EnableKeyword(string k) { keywords.Add(k); }
        public void SetOverrideTag(string a, string b) { }
    }

    public struct CombineInstance { public Mesh mesh; public Matrix4x4 transform; }

    public class Mesh : Object
    {
        public Rendering.IndexFormat indexFormat;
        private Vector3[] _v = new Vector3[0], _n = new Vector3[0];
        private Vector2[] _uv = new Vector2[0];
        private int[] _t = new int[0];
        public Vector3[] vertices { get => (Vector3[])_v.Clone(); set => _v = (Vector3[])value.Clone(); }
        public Vector3[] normals { get => (Vector3[])_n.Clone(); set => _n = (Vector3[])value.Clone(); }
        public int[] triangles { get => (int[])_t.Clone(); set => _t = (int[])value.Clone(); }
        public Vector2[] uv => _uv;
        public int vertexCount => _v.Length;
        public void SetVertices(List<Vector3> v) { _v = v.ToArray(); }
        public void SetUVs(int ch, List<Vector2> uv) { _uv = uv.ToArray(); }
        public void SetTriangles(List<int> t, int sub) { _t = t.ToArray(); }
        public void RecalculateBounds() { }
        public void RecalculateTangents() { }
        public void RecalculateNormals()
        {
            var n = new Vector3[_v.Length];
            for (int i = 0; i < _t.Length; i += 3)
            {
                Vector3 f = Vector3.Cross(_v[_t[i + 1]] - _v[_t[i]], _v[_t[i + 2]] - _v[_t[i]]);
                n[_t[i]] += f; n[_t[i + 1]] += f; n[_t[i + 2]] += f;
            }
            for (int i = 0; i < n.Length; i++) n[i] = n[i].normalized;
            _n = n;
        }
        public void CombineMeshes(CombineInstance[] cs, bool merge, bool useMatrices)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>(); var uv = new List<Vector2>();
            foreach (var c in cs)
            {
                int b = v.Count;
                var mv = c.mesh._v; var mn = c.mesh._n;
                for (int i = 0; i < mv.Length; i++)
                {
                    v.Add(c.transform.MultiplyPoint3x4(mv[i]));
                    n.Add(i < mn.Length ? c.transform.MultiplyVector(mn[i]).normalized : Vector3.up);
                    uv.Add(i < c.mesh._uv.Length ? c.mesh._uv[i] : Vector2.zero);
                }
                foreach (int k in c.mesh._t) t.Add(b + k);
            }
            _v = v.ToArray(); _n = n.ToArray(); _t = t.ToArray(); _uv = uv.ToArray();
        }
    }

    public class Component : Object
    {
        public GameObject gameObject;
        public Transform transform => gameObject.transform;
        public T GetComponent<T>() where T : Component => gameObject.GetComponent<T>();
    }

    public class Behaviour : Component { public bool enabled = true; }
    public class MonoBehaviour : Behaviour { }

    public class Transform : Component
    {
        public Transform parent;
        public readonly List<Transform> children = new List<Transform>();
        public Vector3 localPosition = Vector3.zero, localScale = Vector3.one;
        public Quaternion localRotation = Quaternion.identity;
        public void SetParent(Transform p, bool worldStays)
        {
            parent?.children.Remove(this);
            parent = p;
            p?.children.Add(this);
        }
        public Matrix4x4 localToWorldMatrix => parent == null ? Matrix4x4.TRS(localPosition, localRotation, localScale) : parent.localToWorldMatrix * Matrix4x4.TRS(localPosition, localRotation, localScale);
    }

    public class GameObject : Object
    {
        private readonly List<Component> _c = new List<Component>();
        public Transform transform { get; }
        public GameObject(string n = "GameObject") { name = n; transform = new Transform { gameObject = this, name = n }; _c.Add(transform); }
        public T AddComponent<T>() where T : Component, new() { var c = new T { gameObject = this }; _c.Add(c); return c; }
        public T GetComponent<T>() where T : Component { foreach (var c in _c) if (c is T t) return t; return null; }
        public IEnumerable<Component> Components => _c;
    }

    public class MeshFilter : Component { public Mesh sharedMesh; }
    public class Renderer : Component { public Material sharedMaterial; }
    public class MeshRenderer : Renderer { }
    public class ParticleSystemRenderer : Renderer { }

    public static class Time { public static float deltaTime => 0.016f; public static float unscaledDeltaTime => 0.016f; public static float time => 0f; public static float unscaledTime => 0f; }

    public struct GradientColorKey { public GradientColorKey(Color c, float t) { } }
    public struct GradientAlphaKey { public GradientAlphaKey(float a, float t) { } }
    public class Gradient { public void SetKeys(GradientColorKey[] c, GradientAlphaKey[] a) { } }

    public class ParticleSystem : Component
    {
        public struct MinMaxCurve { public MinMaxCurve(float a, float b) { } public MinMaxCurve(float a) { } public static implicit operator MinMaxCurve(float f) => new MinMaxCurve(f); }
        public struct MinMaxGradient { public static implicit operator MinMaxGradient(Color c) => new MinMaxGradient(); public static implicit operator MinMaxGradient(Gradient g) => new MinMaxGradient(); }
        public struct MainModule
        {
            public bool loop { get; set; } public bool prewarm { get; set; } public MinMaxCurve startLifetime { get; set; } public MinMaxCurve startSpeed { get; set; }
            public MinMaxCurve startSize { get; set; } public MinMaxGradient startColor { get; set; } public ParticleSystemSimulationSpace simulationSpace { get; set; }
            public int maxParticles { get; set; } public bool useUnscaledTime { get; set; }
        }
        public struct EmissionModule { public MinMaxCurve rateOverTime { get; set; } }
        public struct ShapeModule { public ParticleSystemShapeType shapeType { get; set; } public float angle { get; set; } public float radius { get; set; } public float radiusThickness { get; set; } }
        public struct ColorOverLifetimeModule { public bool enabled { get; set; } public MinMaxGradient color { get; set; } }
        public struct NoiseModule { public bool enabled { get; set; } public float strength { get; set; } public float frequency { get; set; } }
        public MainModule main => new MainModule();
        public EmissionModule emission => new EmissionModule();
        public ShapeModule shape => new ShapeModule();
        public ColorOverLifetimeModule colorOverLifetime => new ColorOverLifetimeModule();
        public NoiseModule noise => new NoiseModule();
        public void Stop(bool c, ParticleSystemStopBehavior b) { }
        public void Play() { }
    }
}
