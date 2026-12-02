using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using IronFauna.Pilots;
using F = IronFauna.Menu.Lobby.CoachMats.Fab;
using P = IronFauna.Core.IronFaunaPalette;
using W = IronFauna.Pilots.CoachWardrobe;

namespace IronFauna.Menu.Lobby
{
    /// <summary>The joints of a built coach (same layout the old primitive coach used, so every pose keeps working).</summary>
    public sealed class CoachRig
    {
        /// <summary>neck = the joint the head turns on (old "Neck"/_head); head = the skull centre for head-worn gear.</summary>
        public Transform body, hips, spine, neck, head, shL, elL, shR, elR, thL, knL, thR, knR, tablet, handR;
    }

    /// <summary>
    /// The coach character (owner 2026-12-01: "the model looks horrid, make it look AAA"): a sculpted, smooth-skinned
    /// figure built from lofted superellipse meshes - shaped torso, deltoids, calves, a face with nose, ears, eyes, lids,
    /// brows and lips, hands with four fingers and a thumb - dressed in layered clothing from the coach shop
    /// (<see cref="CoachWardrobe"/>), each piece with its own PBR fabric (cotton weave, knit rib, denim twill, grained
    /// leather, satin, chrome, gold) and detail parts: zips, pockets, cuffs, stripes, laces, soles, buckles. Legendary
    /// gear adds a gold aura. All pieces under one joint that share a material are merged into one mesh.
    /// Joints: hips 0.96 m, spine +0.06, neck +0.58, shoulders (±0.20, 0.47), elbows -0.30, hips (±0.095, -0.04),
    /// knees -0.44; the root faces +Z and the soles touch y = 0.
    /// </summary>
    public static class CoachFigure
    {
        private const int Seg = 22;

        // body profiles: (axis position, half-width X, half-depth Z, forward offset Z)
        private static readonly Vector4[] TorsoM =
        {
            new Vector4(-0.03f, 0.150f, 0.112f, 0.000f), new Vector4(0.06f, 0.145f, 0.108f, 0.004f), new Vector4(0.16f, 0.152f, 0.113f, 0.010f),
            new Vector4(0.28f, 0.164f, 0.124f, 0.016f), new Vector4(0.38f, 0.170f, 0.124f, 0.012f), new Vector4(0.45f, 0.172f, 0.116f, 0.004f),
            new Vector4(0.505f, 0.158f, 0.100f, -0.004f), new Vector4(0.537f, 0.118f, 0.082f, -0.006f), new Vector4(0.557f, 0.086f, 0.070f, -0.005f),
            new Vector4(0.570f, 0.070f, 0.064f, -0.004f),
        };
        /// <summary>Jackets and hoodies hang over the waistband.</summary>
        private static readonly Vector4[] TorsoLongM =
        {
            new Vector4(-0.12f, 0.190f, 0.136f, 0.008f), new Vector4(-0.04f, 0.186f, 0.134f, 0.008f), new Vector4(0.06f, 0.168f, 0.120f, 0.008f),
            new Vector4(0.16f, 0.156f, 0.115f, 0.010f),
            new Vector4(0.28f, 0.164f, 0.124f, 0.016f), new Vector4(0.38f, 0.170f, 0.124f, 0.012f), new Vector4(0.45f, 0.172f, 0.116f, 0.004f),
            new Vector4(0.505f, 0.158f, 0.100f, -0.004f), new Vector4(0.537f, 0.118f, 0.082f, -0.006f), new Vector4(0.557f, 0.086f, 0.070f, -0.005f),
            new Vector4(0.570f, 0.070f, 0.064f, -0.004f),
        };
        private static readonly Vector4[] PelvisM =
        {
            new Vector4(-0.142f, 0.030f, 0.030f, 0f), new Vector4(-0.128f, 0.085f, 0.078f, 0.002f), new Vector4(-0.098f, 0.135f, 0.102f, 0.004f), new Vector4(-0.06f, 0.166f, 0.112f, 0.005f),
            new Vector4(0.00f, 0.172f, 0.118f, 0.008f), new Vector4(0.06f, 0.164f, 0.115f, 0.006f), new Vector4(0.12f, 0.155f, 0.113f, 0.004f),
        };
        private static readonly Vector4[] NeckM =
        {
            new Vector4(-0.07f, 0.076f, 0.072f, -0.006f), new Vector4(0.0f, 0.063f, 0.063f, 0f), new Vector4(0.08f, 0.057f, 0.059f, 0.006f),
        };
        private static readonly Vector4[] UpperArmM =
        {
            new Vector4(0.035f, 0.050f, 0.055f, 0f), new Vector4(-0.015f, 0.061f, 0.063f, 0.003f), new Vector4(-0.08f, 0.055f, 0.057f, 0.004f),
            new Vector4(-0.17f, 0.050f, 0.052f, 0.002f), new Vector4(-0.26f, 0.044f, 0.045f, 0f), new Vector4(-0.305f, 0.042f, 0.044f, 0f),
        };
        private static readonly Vector4[] ForearmM =
        {
            new Vector4(0.025f, 0.044f, 0.046f, 0f), new Vector4(-0.05f, 0.050f, 0.050f, 0.003f), new Vector4(-0.14f, 0.042f, 0.041f, 0.002f),
            new Vector4(-0.235f, 0.028f, 0.034f, 0f), new Vector4(-0.255f, 0.026f, 0.032f, 0f),
        };
        private static readonly Vector4[] WideCuffM =
        {
            new Vector4(0.025f, 0.044f, 0.046f, 0f), new Vector4(-0.08f, 0.054f, 0.054f, 0.002f), new Vector4(-0.2f, 0.06f, 0.06f, 0f), new Vector4(-0.235f, 0.064f, 0.064f, 0f),
        };
        private static readonly Vector4[] PalmK =
        {
            new Vector4(-0.245f, 0.021f, 0.031f, 0f), new Vector4(-0.27f, 0.019f, 0.040f, 0.002f), new Vector4(-0.305f, 0.018f, 0.044f, 0.004f),
            new Vector4(-0.335f, 0.016f, 0.042f, 0.006f), new Vector4(-0.345f, 0.013f, 0.036f, 0.006f),
        };
        private static readonly Vector4[] ThighM =
        {
            new Vector4(0.07f, 0.078f, 0.088f, 0.006f), new Vector4(0.0f, 0.088f, 0.096f, 0.010f), new Vector4(-0.12f, 0.081f, 0.088f, 0.011f),
            new Vector4(-0.29f, 0.065f, 0.071f, 0.006f), new Vector4(-0.40f, 0.055f, 0.059f, 0.004f), new Vector4(-0.455f, 0.052f, 0.057f, 0.006f),
        };
        private static readonly Vector4[] ShinM =
        {
            new Vector4(0.03f, 0.052f, 0.058f, 0.006f), new Vector4(-0.05f, 0.055f, 0.062f, -0.004f), new Vector4(-0.13f, 0.057f, 0.066f, -0.010f),
            new Vector4(-0.25f, 0.046f, 0.050f, -0.004f), new Vector4(-0.35f, 0.037f, 0.040f, 0f), new Vector4(-0.405f, 0.035f, 0.040f, 0f),
        };
        private static readonly Vector4[] ShoeK =   // along Z: (z, half width, half height, centre y)
        {
            new Vector4(-0.075f, 0.030f, 0.030f, -0.440f), new Vector4(-0.050f, 0.044f, 0.046f, -0.430f), new Vector4(0.000f, 0.048f, 0.048f, -0.428f),
            new Vector4(0.060f, 0.050f, 0.038f, -0.438f), new Vector4(0.120f, 0.047f, 0.031f, -0.445f), new Vector4(0.165f, 0.036f, 0.024f, -0.449f),
            new Vector4(0.185f, 0.018f, 0.013f, -0.452f),
        };

        // female body (owner 2026-12-01: "need male and female"): narrower shoulders and waist, wider hips, bust (see Bust)
        private static readonly Vector4[] TorsoF =
        {
            new Vector4(-0.03f, 0.156f, 0.110f, 0.004f), new Vector4(0.06f, 0.128f, 0.097f, 0.006f), new Vector4(0.15f, 0.120f, 0.093f, 0.010f),
            new Vector4(0.25f, 0.132f, 0.100f, 0.014f), new Vector4(0.33f, 0.140f, 0.104f, 0.016f), new Vector4(0.41f, 0.148f, 0.102f, 0.010f),
            new Vector4(0.455f, 0.150f, 0.096f, 0.004f), new Vector4(0.492f, 0.138f, 0.086f, -0.004f), new Vector4(0.522f, 0.100f, 0.070f, -0.006f),
            new Vector4(0.542f, 0.072f, 0.059f, -0.005f), new Vector4(0.556f, 0.058f, 0.054f, -0.004f),
        };
        private static readonly Vector4[] TorsoLongF =
        {
            new Vector4(-0.12f, 0.198f, 0.134f, 0.008f), new Vector4(-0.04f, 0.192f, 0.130f, 0.008f), new Vector4(0.06f, 0.150f, 0.110f, 0.008f),
            new Vector4(0.15f, 0.128f, 0.100f, 0.010f),
            new Vector4(0.25f, 0.132f, 0.100f, 0.014f), new Vector4(0.33f, 0.140f, 0.104f, 0.016f), new Vector4(0.41f, 0.148f, 0.102f, 0.010f),
            new Vector4(0.455f, 0.150f, 0.096f, 0.004f), new Vector4(0.492f, 0.138f, 0.086f, -0.004f), new Vector4(0.522f, 0.100f, 0.070f, -0.006f),
            new Vector4(0.542f, 0.072f, 0.059f, -0.005f), new Vector4(0.556f, 0.058f, 0.054f, -0.004f),
        };
        private static readonly Vector4[] PelvisF =
        {
            new Vector4(-0.142f, 0.030f, 0.030f, 0f), new Vector4(-0.128f, 0.092f, 0.080f, 0.002f), new Vector4(-0.098f, 0.148f, 0.105f, 0.004f), new Vector4(-0.06f, 0.178f, 0.116f, 0.006f),
            new Vector4(0.00f, 0.180f, 0.118f, 0.008f), new Vector4(0.06f, 0.163f, 0.110f, 0.006f), new Vector4(0.12f, 0.140f, 0.100f, 0.006f),
        };
        private static readonly Vector4[] ThighF =
        {
            new Vector4(0.07f, 0.086f, 0.092f, 0.006f), new Vector4(0.0f, 0.094f, 0.100f, 0.010f), new Vector4(-0.12f, 0.082f, 0.088f, 0.011f),
            new Vector4(-0.29f, 0.061f, 0.066f, 0.006f), new Vector4(-0.40f, 0.050f, 0.054f, 0.004f), new Vector4(-0.455f, 0.047f, 0.052f, 0.006f),
        };
        private static readonly Vector4[] NeckF = Scaled(NeckM, 0.86f), UpperArmF = Scaled(UpperArmM, 0.86f), ForearmF = Scaled(ForearmM, 0.86f),
                                          WideCuffF = Scaled(WideCuffM, 0.9f), ShinF = Scaled(ShinM, 0.9f);

        private static Vector4[] Scaled(Vector4[] k, float s)
        {
            var o = new Vector4[k.Length];
            for (int i = 0; i < k.Length; i++) o[i] = new Vector4(k[i].x, k[i].y * s, k[i].z * s, k[i].w * s);
            return o;
        }

        // the profiles the current build uses (Build is not re-entrant; SetBody picks the set)
        private static Vector4[] TorsoK = TorsoM, TorsoLongK = TorsoLongM, PelvisK = PelvisM, NeckK = NeckM, UpperArmK = UpperArmM,
                                 ForearmK = ForearmM, WideCuffK = WideCuffM, ThighK = ThighM, ShinK = ShinM;
        private static bool _female;
        private static string _bk = "M";                       // body key appended to cached body-shaped meshes
        private static float _armS = 1f, _legS = 1f, _ns = 1f;  // arm / leg / neck-and-collar scale vs the male figure

        private static void SetBody(bool female)
        {
            _female = female;
            _bk = female ? "F" : "M";
            TorsoK = female ? TorsoF : TorsoM; TorsoLongK = female ? TorsoLongF : TorsoLongM; PelvisK = female ? PelvisF : PelvisM;
            NeckK = female ? NeckF : NeckM; UpperArmK = female ? UpperArmF : UpperArmM; ForearmK = female ? ForearmF : ForearmM;
            WideCuffK = female ? WideCuffF : WideCuffM; ThighK = female ? ThighF : ThighM; ShinK = female ? ShinF : ShinM;
            _armS = female ? 0.86f : 1f;
            _legS = female ? 0.92f : 1f;
            _ns = female ? 0.87f : 1f;
        }

        /// <summary>Female chest: two soft lobes added to the front of the torso (and every layer worn over it).</summary>
        private static float Bust(float x, float y)
        {
            if (!_female) return 0f;
            float u = (Mathf.Abs(x) - 0.056f) / 0.047f, v = (y - 0.33f) / 0.058f;
            return 0.023f * Mathf.Exp(-(u * u + v * v));
        }

        private static bool IsTorso(Vector4[] k) => k == TorsoK || k == TorsoLongK;
        private const float TorsoN = 2.5f, PelvisN = 2.4f;

        // ------------------------------------------------------------------ piece batching
        private struct Piece { public Transform parent; public Mesh mesh; public Material mat; public Matrix4x4 m; }
        private static readonly List<Piece> Pieces = new List<Piece>();

        // ------------------------------------------------------------------ entry
        public static CoachRig Build(Transform root, CoachOutfit o)
        {
            Pieces.Clear();
            SetBody(o.Female);
            var rig = new CoachRig();
            // the whole figure hangs under one body root: a female coach is built at 95.5% scale (soles stay on y = 0)
            rig.body = J(root, o.Female ? "CoachBodyF" : "CoachBodyM", Vector3.zero);
            rig.body.localScale = Vector3.one * (o.Female ? 0.955f : 1f);
            float shX = o.Female ? 0.172f : 0.2f, shY = o.Female ? 0.452f : 0.47f, hipX = o.Female ? 0.09f : 0.095f;
            rig.hips = J(rig.body, "Hips", new Vector3(0f, 0.96f, 0f));
            rig.spine = J(rig.hips, "Spine", new Vector3(0f, 0.06f, 0f));
            rig.neck = J(rig.spine, "Neck", new Vector3(0f, 0.58f, 0f));
            rig.head = J(rig.neck, "HeadCenter", new Vector3(0f, o.Female ? 0.148f : 0.155f, 0.014f));
            if (o.Female) rig.head.localScale = Vector3.one * 0.94f;   // smaller head: hats and glasses scale with it
            rig.shL = J(rig.spine, "ShoulderL", new Vector3(-shX, shY, 0f));
            rig.elL = J(rig.shL, "ElbowL", new Vector3(0f, -0.30f, 0f));
            rig.shR = J(rig.spine, "ShoulderR", new Vector3(shX, shY, 0f));
            rig.elR = J(rig.shR, "ElbowR", new Vector3(0f, -0.30f, 0f));
            rig.thL = J(rig.hips, "HipL", new Vector3(-hipX, -0.04f, 0f));
            rig.knL = J(rig.thL, "KneeL", new Vector3(0f, -0.44f, 0f));
            rig.thR = J(rig.hips, "HipR", new Vector3(hipX, -0.04f, 0f));
            rig.knR = J(rig.thR, "KneeR", new Vector3(0f, -0.44f, 0f));
            rig.handR = J(rig.elR, "HandR", new Vector3(0f, -0.30f, 0f));

            var top = o[CoachSlot.Top];
            var outer = o[CoachSlot.Outer];
            int topStyle = top != null ? top.style : W.Top.Tee;
            int outerStyle = outer != null ? outer.style : W.Outer.None;
            bool outerSleeves = outerStyle == W.Outer.Bomber || outerStyle == W.Outer.Trench || outerStyle == W.Outer.Robe;

            Body(rig, o);
            Head(rig, o);
            Pants(rig, o, o[CoachSlot.Legs]);
            TopWear(rig, o, top, outerSleeves);
            OuterWear(rig, o, outer, TopG(topStyle));
            HandsWear(rig, o, o[CoachSlot.Hands]);
            Footwear(rig, o, o[CoachSlot.Feet]);
            Headwear(rig, o, o[CoachSlot.Head]);
            Eyewear(rig, o, o[CoachSlot.Eyes]);
            GearKit(rig, o, o[CoachSlot.Gear]);
            Tablet(rig);
            Flush();
            if (o.HighestTier == CoachTier.Legendary) Aura(rig.hips, P.RarityLegendary);
            return rig;
        }

        // ------------------------------------------------------------------ helpers
        private static Transform J(Transform parent, string name, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        private static void Part(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos = default, Quaternion? rot = null, Vector3? scale = null)
        {
            if (parent == null || mesh == null || mat == null) return;
            Pieces.Add(new Piece { parent = parent, mesh = mesh, mat = mat, m = Matrix4x4.TRS(pos, rot ?? Quaternion.identity, scale ?? Vector3.one) });
        }

        /// <summary>Merges every piece under the same joint with the same material into one renderer.</summary>
        private static void Flush()
        {
            var groups = new Dictionary<(Transform, Material), List<CombineInstance>>();
            var order = new List<(Transform, Material)>();
            foreach (var p in Pieces)
            {
                var key = (p.parent, p.mat);
                if (!groups.TryGetValue(key, out var list)) { list = new List<CombineInstance>(); groups[key] = list; order.Add(key); }
                list.Add(new CombineInstance { mesh = p.mesh, transform = p.m });
            }
            Pieces.Clear();
            foreach (var key in order)
            {
                var list = groups[key];
                int verts = 0;
                foreach (var c in list) verts += c.mesh.vertexCount;
                var mesh = new Mesh { name = "Coach_" + key.Item1.name + "_" + key.Item2.name, hideFlags = HideFlags.DontSave };
                if (verts > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.CombineMeshes(list.ToArray(), true, true);
                mesh.RecalculateBounds();
                var go = new GameObject(mesh.name);
                go.transform.SetParent(key.Item1, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = key.Item2;
                go.AddComponent<CoachMeshOwner>().mesh = mesh;
            }
        }

        /// <summary>Profile row at axis position x (keys may run up or down the axis; clamps past the ends).</summary>
        private static Vector4 Interp(Vector4[] k, float x)
        {
            for (int i = 0; i < k.Length - 1; i++)
            {
                float a = Mathf.Min(k[i].x, k[i + 1].x), b = Mathf.Max(k[i].x, k[i + 1].x);
                if (x >= a && x <= b) return Vector4.Lerp(k[i], k[i + 1], Mathf.InverseLerp(k[i].x, k[i + 1].x, x));
            }
            return Mathf.Abs(x - k[0].x) < Mathf.Abs(x - k[k.Length - 1].x) ? k[0] : k[k.Length - 1];
        }

        /// <summary>Front (+Z) surface of a profile at height y and side offset x.</summary>
        private static float FrontZ(Vector4[] k, float y, float x, float grow, float n)
        {
            var v = Interp(k, y);
            float a = v.y + grow, b = v.z + grow;
            float t = Mathf.Clamp01(Mathf.Abs(x) / a);
            return v.w + b * Mathf.Pow(1f - Mathf.Pow(t, n), 1f / n) + (IsTorso(k) ? Bust(x, y) : 0f);
        }

        private static float BackZ(Vector4[] k, float y, float x, float grow, float n)
        {
            var v = Interp(k, y);
            float a = v.y + grow, b = v.z + grow;
            float t = Mathf.Clamp01(Mathf.Abs(x) / a);
            return v.w - b * Mathf.Pow(1f - Mathf.Pow(t, n), 1f / n);
        }

        private static float SideX(Vector4[] k, float y, float grow) => Interp(k, y).y + grow;

        /// <summary>Points over the top of a dome (radii r, centre c) from theta a0 to a1 degrees (negative = toward the back).</summary>
        private static Vector3[] Arc(Vector3 r, Vector3 c, float a0, float a1, float lift)
        {
            var pts = new Vector3[9];
            for (int i = 0; i < pts.Length; i++)
            {
                float th = Mathf.Lerp(a0, a1, i / (pts.Length - 1f)) * Mathf.Deg2Rad;
                pts[i] = c + new Vector3(0f, (r.y + lift) * Mathf.Cos(th), (r.z + lift) * Mathf.Sin(th));
            }
            return pts;
        }

        /// <summary>A loft of a profile clipped to [yFrom, yTo], grown outward by <paramref name="grow"/>.</summary>
        private static Mesh LoftY(string key, Vector4[] k, float grow, float n = 2f, float yFrom = float.NegativeInfinity, float yTo = float.PositiveInfinity, bool capS = true, bool capE = true)
        {
            bool bust = _female && IsTorso(k);
            return CoachMesh.Cached($"{key}{_bk}_{grow:0.0000}_{n:0.0}_{yFrom:0.000}_{yTo:0.000}_{capS}{capE}", () =>
            {
                var keys = new List<Vector4>();
                float lo = Mathf.Min(k[0].x, k[k.Length - 1].x), hi = Mathf.Max(k[0].x, k[k.Length - 1].x);
                float from = float.IsInfinity(yFrom) ? lo : Mathf.Max(lo, yFrom), to = float.IsInfinity(yTo) ? hi : Mathf.Min(hi, yTo);
                foreach (var v in k) if (v.x > from + 1e-3f && v.x < to - 1e-3f) keys.Add(v);
                keys.Add(Interp(k, from));
                keys.Add(Interp(k, to));
                keys.Sort((a, b) => a.x.CompareTo(b.x));
                System.Func<Vector3, Vector3> deform = null;
                if (bust) deform = v => { if (v.z > 0f) v.z += Bust(v.x, v.y); return v; };
                return CoachMesh.Loft(CoachMesh.Profile(keys.ToArray(), bust ? 6 : 4, n, 0f, false, grow), Seg, false, capS, capE, deform);
            });
        }

        private static Mesh Ell(Vector3 r, int lat = 12, int lon = 18) => CoachMesh.Cached($"ell_{r.x:0.0000}_{r.y:0.0000}_{r.z:0.0000}_{lat}_{lon}", () => CoachMesh.Ellipsoid(r, lat, lon));
        private static Mesh Box(Vector3 s, float bevel) => CoachMesh.Cached($"rbox_{s.x:0.0000}_{s.y:0.0000}_{s.z:0.0000}_{bevel:0.0000}", () => CoachMesh.RoundBox(s, bevel));
        private static Mesh Ring(float ra, float rb, float y0, float y1, float thick, float flare = 0f, float phi0 = 0f, float phi1 = Mathf.PI * 2f, float n = 2f)
            => CoachMesh.Cached($"band_{ra:0.0000}_{rb:0.0000}_{y0:0.0000}_{y1:0.0000}_{thick:0.0000}_{flare:0.00}_{phi0:0.000}_{phi1:0.000}_{n:0.0}",
                () => CoachMesh.Band(ra, rb, y0, y1, phi0, phi1, 32, thick, flare, n));
        private static Mesh Tube(string key, Vector3[] path, float r0, float r1, float squash = 1f, Vector3 hint = default)
        {
            int hash = 17;
            foreach (var p in path)
                unchecked { hash = hash * 31 + Mathf.RoundToInt(p.x * 2000f); hash = hash * 31 + Mathf.RoundToInt(p.y * 2000f); hash = hash * 31 + Mathf.RoundToInt(p.z * 2000f); }
            return CoachMesh.Cached($"tube_{key}_{r0:0.0000}_{r1:0.0000}_{squash:0.00}_{hash}_{hint.x:0.0}{hint.y:0.0}{hint.z:0.0}", () => CoachMesh.Tube(path, r0, r1, 10, squash, hint));
        }

        /// <summary>A band that wraps a body profile between y0 and y1 (belts, hems, cuffs, plates), sitting <paramref name="grow"/> out.</summary>
        private static void Wrap(Transform t, string name, Vector4[] k, float y0, float y1, float grow, float thick, Material m, float n = 2f,
                                 float phi0 = 0f, float phi1 = Mathf.PI * 2f, float flare = 0f)
        {
            float a = 0f, b = 0f, w = 0f;
            for (int i = 0; i <= 6; i++)
            {
                var v = Interp(k, Mathf.Lerp(y0, y1, i / 6f));
                a = Mathf.Max(a, v.y); b = Mathf.Max(b, v.z); w += v.w / 7f;
            }
            if (IsTorso(k) && _female)
            {
                // reach over the chest: push the front out by the bust height, keep the back where it is
                float bm = 0f;
                for (int i = 0; i <= 6; i++) bm = Mathf.Max(bm, Bust(0.056f, Mathf.Lerp(y0, y1, i / 6f)));
                w += bm * 0.45f; b += bm * 0.45f;
            }
            Part(t, name, Ring(a + grow + thick, b + grow + thick, y0, y1, thick, flare, phi0, phi1, n), m, new Vector3(0f, 0f, w));
        }

        private static Material Fab(F f, Color c, bool twoSided = false) => CoachMats.Get(f, c, twoSided);
        private static Material Glow(Color c) => CoachMats.Get(F.Glow, c);
        private static Color Shade(Color c, float k) => P.Lerp(c, P.WardrobeBlack, k);
        private static Material SkinMat(CoachOutfit o) => o.chrome ? Fab(F.Chrome, o.skin) : Fab(F.Skin, o.skin);

        private static bool Untucked(int topStyle) => topStyle == W.Top.Hoodie || topStyle == W.Top.Track || topStyle == W.Top.Leather || topStyle == W.Top.TechWeave;
        private static float TopG(int topStyle) => topStyle == W.Top.Hoodie ? 0.024f : topStyle == W.Top.Leather ? 0.018f : topStyle == W.Top.Tee ? 0.009f : 0.012f;

        // ------------------------------------------------------------------ body
        private static void Body(CoachRig rig, CoachOutfit o)
        {
            var skin = SkinMat(o);
            Part(rig.neck, "Neck", LoftY("neck", NeckK, 0f, 2f, capS: false, capE: false), skin);
            foreach (var (sh, el) in new[] { (rig.shL, rig.elL), (rig.shR, rig.elR) })
            {
                Part(sh, "UpperArm", LoftY("uarm", UpperArmK, 0f), skin);
                Part(el, "Forearm", LoftY("farm", ForearmK, 0f, 2.2f), skin);
                Part(sh, "Deltoid", Ell(new Vector3(0.056f, 0.05f, 0.058f)), skin, new Vector3(0f, -0.01f, 0f), null, Vector3.one * _armS);
                Part(el, "Elbow", Ell(new Vector3(0.044f, 0.044f, 0.046f)), skin, new Vector3(0f, 0f, -0.004f), null, Vector3.one * _armS);
            }
            foreach (var (th, kn) in new[] { (rig.thL, rig.knL), (rig.thR, rig.knR) })
            {
                Part(th, "Thigh", LoftY("thigh", ThighK, 0f), skin);
                Part(kn, "Shin", LoftY("shin", ShinK, 0f), skin);
                Part(kn, "Knee", Ell(new Vector3(0.05f, 0.05f, 0.054f)), skin, new Vector3(0f, 0.005f, 0.008f), null, Vector3.one * _legS);
            }
        }

        private static void Head(CoachRig rig, CoachOutfit o)
        {
            var h = rig.head;
            var skin = SkinMat(o);
            bool fem = o.Female;
            // female: softer tapered jaw, small chin, almost no brow ridge, a touch more cheekbone
            float jaw = fem ? 0.21f : 0.13f, chin = fem ? 0.007f : 0.012f, brow = fem ? 0.0015f : 0.0045f, cheek = fem ? 1.04f : 1.03f;
            var mesh = CoachMesh.Cached(fem ? "head_f1" : "head_v3", () => CoachMesh.Ellipsoid(new Vector3(0.092f, 0.118f, 0.104f), 24, 32, v =>
            {
                float ny = v.y / 0.118f;
                if (ny < 0f)
                {
                    float k = -ny;
                    v.x *= 1f - jaw * k * k;                                                // jaw taper
                    v.z *= v.z > 0f ? 1f - 0.05f * k : 1f - 0.28f * k;                    // flat nape
                    if (v.z > 0f && ny < -0.55f) v.z += chin * Mathf.InverseLerp(-0.55f, -0.95f, ny);   // chin
                }
                if (v.z < 0f && ny > -0.3f) v.z *= 1.06f;                                  // back of the skull
                if (v.z > 0.05f && ny > 0.14f && ny < 0.38f) v.z += brow * Mathf.Sin(Mathf.InverseLerp(0.14f, 0.38f, ny) * Mathf.PI);   // brow ridge
                if (v.z > 0.03f && ny > -0.32f && ny < 0.06f) v.x *= cheek;                // cheekbones
                if (v.z > 0.06f)
                {
                    float sx = (Mathf.Abs(v.x) - 0.033f) / 0.017f, sy = (ny - 0.14f) / 0.11f;
                    v.z -= 0.0065f * Mathf.Exp(-(sx * sx + sy * sy));                        // eye sockets
                }
                return v;
            }));
            Part(h, "Head", mesh, skin);
            float ns = fem ? 0.8f : 1f, nz = fem ? 0.97f : 1f;   // smaller, shorter nose
            Part(h, "Nose", CoachMesh.Cached(fem ? "nose_f1" : "nose_v3", () => CoachMesh.Loft(new List<CoachMesh.Ring>
            {
                new CoachMesh.Ring(new Vector3(0f, 0.02f, 0.088f), 0.006f * ns, 0.006f * ns),
                new CoachMesh.Ring(new Vector3(0f, 0.0f, 0.098f * nz), 0.0075f * ns, 0.008f * ns),
                new CoachMesh.Ring(new Vector3(0f, -0.02f, 0.107f * nz), 0.010f * ns, 0.009f * ns),
                new CoachMesh.Ring(new Vector3(0f, -0.03f, 0.110f * nz), 0.0135f * ns, 0.009f * ns),
                new CoachMesh.Ring(new Vector3(0f, -0.037f, 0.104f * nz), 0.011f * ns, 0.006f * ns),
                new CoachMesh.Ring(new Vector3(0f, -0.04f, 0.095f * nz), 0.006f * ns, 0.004f * ns),
            }, 16, true, true, true)), skin);
            foreach (float sx in new[] { -1f, 1f })
            {
                Part(h, "Ear", Ell(fem ? new Vector3(0.011f, 0.027f, 0.018f) : new Vector3(0.012f, 0.030f, 0.020f)), skin, new Vector3(sx * 0.090f, 0.0f, -0.008f), Quaternion.Euler(0f, sx * 12f, 0f));
                if (fem) Part(h, "Earring", Ell(new Vector3(0.0045f, 0.0045f, 0.0045f), 6, 10), Fab(F.Gold, P.GoldTrim), new Vector3(sx * 0.097f, -0.024f, -0.004f));
                if (o.chrome)
                {
                    Part(h, "Optic", Ell(new Vector3(0.014f, 0.008f, 0.006f), 8, 12), Glow(o.accent), new Vector3(sx * 0.033f, 0.017f, 0.088f));
                    continue;
                }
                Part(h, "Eye", Ell(new Vector3(0.014f, 0.014f, 0.014f), 10, 14), Fab(F.Eye, P.EyeWhite), new Vector3(sx * 0.033f, 0.016f, 0.0775f));
                Part(h, "Iris", Ell(new Vector3(0.0082f, 0.0082f, 0.003f), 8, 14), Fab(F.Eye, P.EyeIris), new Vector3(sx * 0.033f, 0.0155f, 0.0903f));
                Part(h, "Pupil", Ell(new Vector3(0.0036f, 0.0036f, 0.0012f), 6, 10), Fab(F.Eye, P.EyePupil), new Vector3(sx * 0.033f, 0.0155f, 0.0929f));
                Part(h, "Lid", Ell(new Vector3(0.0162f, 0.0075f, 0.015f), 8, 14), skin, new Vector3(sx * 0.033f, 0.0285f, 0.0775f), Quaternion.Euler(-14f, 0f, 0f));
                if (fem)
                {
                    // lashes along the lid edge, flicked out at the corner; thinner arched brows
                    Part(h, "Lash", Ell(new Vector3(0.0168f, 0.0022f, 0.0156f), 8, 14), Fab(F.Hair, P.EyeLash), new Vector3(sx * 0.033f, 0.0228f, 0.0779f), Quaternion.Euler(-14f, 0f, 0f));
                    Part(h, "LashFlick", Box(new Vector3(0.006f, 0.0018f, 0.0025f), 0.0008f), Fab(F.Hair, P.EyeLash), new Vector3(sx * 0.0485f, 0.0245f, 0.0835f), Quaternion.Euler(0f, sx * 38f, sx * 22f));
                    Part(h, "Brow", Box(new Vector3(0.034f, 0.0052f, 0.01f), 0.0024f), Fab(F.Hair, o.hair), new Vector3(sx * 0.034f, 0.045f, 0.0925f), Quaternion.Euler(0f, sx * 10f, -sx * 12f));
                }
                else Part(h, "Brow", Box(new Vector3(0.036f, 0.0085f, 0.012f), 0.003f), Fab(F.Hair, o.hair), new Vector3(sx * 0.034f, 0.043f, 0.092f), Quaternion.Euler(0f, sx * 10f, -sx * 7f));
            }
            if (!o.chrome)
            {
                if (fem)
                {
                    var lip = Fab(F.Skin, Shade(P.Lerp(o.skin, P.CrimsonFront, 0.27f), 0.08f));
                    Part(h, "UpperLip", Ell(new Vector3(0.019f, 0.0047f, 0.0058f), 8, 14), lip, new Vector3(0f, -0.0545f, 0.088f));
                    Part(h, "LowerLip", Ell(new Vector3(0.0175f, 0.0058f, 0.0064f), 8, 14), lip, new Vector3(0f, -0.0635f, 0.0868f));
                }
                else
                {
                    var lip = Fab(F.Skin, Shade(P.Lerp(o.skin, P.CrimsonFront, 0.13f), 0.12f));
                    Part(h, "UpperLip", Ell(new Vector3(0.02f, 0.004f, 0.0052f), 8, 14), lip, new Vector3(0f, -0.0555f, 0.0875f));
                    Part(h, "LowerLip", Ell(new Vector3(0.018f, 0.0046f, 0.0055f), 8, 14), lip, new Vector3(0f, -0.0635f, 0.0868f));
                }
            }
            Hair(h, o);
        }

        /// <summary>Hairstyles: male CREW CUT / BUZZ CUT / SLICKED BACK, female PONYTAIL / BOB / SHOULDER LENGTH. Hidden under the cyber helm.</summary>
        private static void Hair(Transform h, CoachOutfit o)
        {
            var hat = o[CoachSlot.Head];
            if (hat != null && hat.style == W.Head.CyberHelm) return;
            var mat = o.chrome ? Fab(F.Metal, o.hair) : Fab(F.Hair, o.hair);
            var mat2 = o.chrome ? Fab(F.Metal, o.hair, true) : Fab(F.Hair, o.hair, true);
            var off = new Vector3(0f, 0.004f, -0.004f);
            if (!o.Female)
            {
                switch (o.hairStyle)
                {
                    case 1:   // buzz cut: tight to the skull
                        Part(h, "Hair", CoachMesh.Cached("hair_buzz", () => CoachMesh.Dome(new Vector3(0.0955f, 0.1215f, 0.1075f), phi => 86f - 20f * Mathf.Cos(phi), 12, 32, 0f)), mat, off);
                        break;
                    case 2:   // slicked back: volume on top, swept to the crown
                        Part(h, "Hair", CoachMesh.Cached("hair_slick", () => CoachMesh.Dome(new Vector3(0.101f, 0.133f, 0.114f), phi => 80f - 27f * Mathf.Cos(phi), 12, 32, 0.03f)), mat, off + new Vector3(0f, 0.002f, 0f));
                        Part(h, "Sweep", Ell(new Vector3(0.078f, 0.04f, 0.055f), 10, 18), mat, new Vector3(0f, 0.085f, -0.07f), Quaternion.Euler(-35f, 0f, 0f));
                        break;
                    default:  // crew cut
                        Part(h, "Hair", CoachMesh.Cached("hair_v2", () => CoachMesh.Dome(new Vector3(0.099f, 0.125f, 0.111f), phi => 83f - 25f * Mathf.Cos(phi), 12, 32, 0.04f)), mat, off);
                        break;
                }
                return;
            }
            bool bareBrow = hat == null || hat.style == W.Head.None || hat.style == W.Head.Laurel;   // caps, beanies and bands sit over a fringe
            var top = CoachMesh.Cached("hair_f_top", () => CoachMesh.Dome(new Vector3(0.1f, 0.127f, 0.112f), phi => 84f - 22f * Mathf.Cos(phi), 12, 32, 0.04f));
            Part(h, "Hair", top, mat, off);
            switch (o.hairStyle)
            {
                case 1:   // bob: locks fall straight from the crown to the jaw and tuck under; side-swept fringe
                    Locks(h, mat, "bob", 17, 1.0f, -0.072f, 0.0f, 0.95f);
                    if (bareBrow) Fringe(h, mat);
                    break;
                case 2:   // shoulder length: longer locks that fan out over the shoulders
                    Locks(h, mat, "long", 19, 1.15f, -0.17f, 0.18f, 1f);
                    if (bareBrow) Fringe(h, mat);
                    break;
                default:  // ponytail: tied high at the back, hanging to the nape
                    Part(h, "Tie", Ring(0.02f, 0.02f, -0.007f, 0.007f, 0.007f), Fab(F.Nylon, o.accent), new Vector3(0f, 0.045f, -0.112f), Quaternion.Euler(60f, 0f, 0f));
                    Part(h, "Tail", Tube("ponytail", new[]
                    {
                        new Vector3(0f, 0.05f, -0.104f), new Vector3(0f, 0.03f, -0.13f), new Vector3(0f, -0.04f, -0.145f), new Vector3(0f, -0.11f, -0.135f), new Vector3(0f, -0.165f, -0.118f),
                    }, 0.024f, 0.007f, 0.75f, Vector3.back), mat);
                    break;
            }
        }

        /// <summary>
        /// Hair locks around the sides and back (from <paramref name="phiFront"/> rad either side of the face): flattened tapered
        /// tubes that leave the crown, hang just off the skull and end at <paramref name="endY"/>, each a slightly different
        /// length so the hem reads as hair, not a slab. <paramref name="flare"/> widens the ends, <paramref name="tuck"/> pulls them in.
        /// </summary>
        private static void Locks(Transform h, Material mat, string key, int count, float phiFront, float endY, float flare, float tuck)
        {
            float span = Mathf.PI * 2f - 2f * phiFront;
            for (int i = 0; i < count; i++)
            {
                float u = (i + 0.5f) / count;
                float phi = phiFront + span * u;
                float sx = Mathf.Sin(phi), cz = Mathf.Cos(phi);
                float vary = 0.012f * Mathf.Sin(i * 2.399f) + 0.006f * Mathf.Sin(i * 5.1f);     // uneven hem
                float side = Mathf.Abs(sx);                                                       // sides a touch shorter than the back
                float y1 = endY + vary + side * (endY < -0.1f ? 0.02f : 0.008f);
                Vector3 R(float rx, float rz, float y) => new Vector3(sx * rx, y + 0.004f, cz * rz - 0.004f);
                float fl = 1f + flare;
                var path = new[]
                {
                    R(0.088f, 0.099f, 0.07f), R(0.103f, 0.116f, 0.025f), R(0.106f, 0.12f, -0.02f),
                    R(0.106f * Mathf.Lerp(1f, fl, 0.5f), 0.12f * Mathf.Lerp(1f, fl, 0.5f), Mathf.Lerp(-0.02f, y1, 0.6f)),
                    R(0.106f * fl * tuck, 0.12f * fl * tuck, y1),
                };
                Part(h, "Lock", Tube($"lock_{key}_{i}", path, 0.024f, 0.011f, 0.42f, new Vector3(sx, 0f, cz)), mat);
            }
        }

        /// <summary>A side-swept fringe: three short locks over the forehead from a side parting.</summary>
        private static void Fringe(Transform h, Material mat)
        {
            for (int i = 0; i < 3; i++)
            {
                float x0 = 0.03f - i * 0.022f;
                var path = new[]
                {
                    new Vector3(x0 + 0.01f, 0.118f, 0.04f), new Vector3(x0 - 0.008f, 0.098f, 0.088f), new Vector3(x0 - 0.03f, 0.07f, 0.106f), new Vector3(x0 - 0.05f, 0.05f, 0.103f),
                };
                Part(h, "Fringe", Tube($"fringe_{i}", path, 0.02f, 0.008f, 0.4f, Vector3.forward), mat);
            }
        }

        // ------------------------------------------------------------------ clothing
        private static void Pants(CoachRig rig, CoachOutfit o, CoachItem it)
        {
            int style = it != null ? it.style : W.Legs.Cargo;
            Color main = o.Main(it), second = it != null ? it.second : P.WardrobeKhaki, trim = it != null ? it.trim : P.WardrobeBlack;
            F fab = style == W.Legs.Jeans ? F.Denim : style == W.Legs.Track ? F.Nylon : style == W.Legs.Shorts ? F.Satin : F.Canvas;
            var mat = Fab(fab, main);
            float g = style == W.Legs.Shorts ? 0.024f : 0.016f;
            Part(rig.hips, "Seat", LoftY("pelvis", PelvisK, g, PelvisN), mat);
            var topIt = o[CoachSlot.Top];
            bool beltHidden = Untucked(topIt != null ? topIt.style : W.Top.Tee);   // jackets and hoodies hang over the waistband
            if (beltHidden) { }
            else if (style == W.Legs.Shorts)
                Wrap(rig.hips, "Waistband", PelvisK, 0.06f, 0.12f, g + 0.002f, 0.012f, Fab(F.Satin, second), PelvisN);
            else
            {
                Wrap(rig.hips, "Belt", PelvisK, 0.072f, 0.108f, g, 0.01f, Fab(F.Leather, P.WardrobeLeather), PelvisN);
                bool gold = style == W.Legs.Jeans;
                Part(rig.hips, "Buckle", Box(new Vector3(0.05f, 0.036f, 0.01f), 0.004f), gold ? Fab(F.Gold, trim) : Fab(F.Chrome, P.WardrobeChrome),
                    new Vector3(0f, 0.09f, FrontZ(PelvisK, 0.09f, 0f, g + 0.01f, PelvisN) + 0.003f));
                foreach (float bx in new[] { -0.13f, -0.06f, 0.06f, 0.13f })
                    Part(rig.hips, "Loop", Box(new Vector3(0.008f, 0.04f, 0.005f), 0.002f), mat, new Vector3(bx, 0.09f, FrontZ(PelvisK, 0.09f, bx, g + 0.01f, PelvisN) + 0.002f),
                        Quaternion.Euler(0f, Mathf.Sign(bx) * Mathf.Lerp(0f, 50f, Mathf.Abs(bx) / 0.16f), 0f));
            }
            foreach (var (th, kn, side) in new[] { (rig.thL, rig.knL, -1f), (rig.thR, rig.knR, 1f) })
            {
                if (style == W.Legs.Shorts)
                {
                    Part(th, "ShortLeg", LoftY("thigh", ThighK, 0.03f, 2f, -0.25f, float.PositiveInfinity, false, false), mat);
                    Wrap(th, "Hem", ThighK, -0.255f, -0.225f, 0.03f, 0.006f, Fab(F.Satin, second));
                    Part(th, "Stripe", Tube($"short_stripe_{side}", new[]
                    {
                        new Vector3(side * (SideX(ThighK, 0.0f, 0.03f) + 0.001f), 0.0f, 0.004f), new Vector3(side * (SideX(ThighK, -0.12f, 0.03f) + 0.001f), -0.12f, 0.008f),
                        new Vector3(side * (SideX(ThighK, -0.23f, 0.03f) + 0.001f), -0.23f, 0.008f),
                    }, 0.006f, 0.006f, 0.35f, new Vector3(side, 0f, 0f)), Fab(F.Satin, trim));
                    Part(kn, "Sock", LoftY("shin", ShinK, 0.004f, 2f, -0.405f, -0.25f, false, false), Fab(F.Knit, P.WardrobeWhite));
                    continue;
                }
                Part(th, "PantLeg", LoftY("thigh", ThighK, g, 2f, float.NegativeInfinity, float.PositiveInfinity, false, false), mat);
                float hem = style == W.Legs.Jeans ? 0.012f : style == W.Legs.Track ? -0.004f : 0.004f;
                var legKeys = new[]
                {
                    new Vector4(0.06f, 0.058f, 0.064f, 0.008f), new Vector4(-0.13f, 0.059f, 0.068f, -0.006f), new Vector4(-0.30f, 0.050f, 0.056f, -0.002f),
                    new Vector4(-0.39f, 0.048f + hem, 0.054f + hem, 0f),
                };
                if (_female) legKeys = Scaled(legKeys, _legS);
                Part(kn, "PantShin", LoftY("pshin" + style, legKeys, g, 2f, capS: false, capE: false), mat);
                switch (style)
                {
                    case W.Legs.Track:
                        for (int s = 0; s < 2; s++)
                        {
                            float off = (s - 0.5f) * 0.016f;
                            var sm = Fab(F.Nylon, second);
                            Part(th, "Stripe", Tube($"trk_th_{side}_{s}", new[]
                            {
                                new Vector3(side * (SideX(ThighK, 0.02f, g) + 0.001f), 0.02f, off + 0.006f), new Vector3(side * (SideX(ThighK, -0.2f, g) + 0.001f), -0.2f, off + 0.008f),
                                new Vector3(side * (SideX(ThighK, -0.44f, g) + 0.001f), -0.44f, off + 0.004f),
                            }, 0.0045f, 0.0045f, 0.4f, new Vector3(side, 0f, 0f)), sm);
                            Part(kn, "Stripe", Tube($"trk_sh_{side}_{s}", new[]
                            {
                                new Vector3(side * (SideX(legKeys, 0.04f, g) + 0.001f), 0.04f, off + 0.006f), new Vector3(side * (SideX(legKeys, -0.13f, g) + 0.001f), -0.13f, off - 0.006f),
                                new Vector3(side * (SideX(legKeys, -0.38f, g) + 0.001f), -0.38f, off),
                            }, 0.0045f, 0.0045f, 0.4f, new Vector3(side, 0f, 0f)), sm);
                        }
                        Wrap(kn, "Cuff", legKeys, -0.39f, -0.36f, g, 0.005f, Fab(F.Knit, Shade(main, 0.2f)));
                        break;
                    case W.Legs.Cargo:
                    {
                        float px = SideX(ThighK, -0.2f, g);
                        Part(th, "CargoPocket", Box(new Vector3(0.022f, 0.11f, 0.085f), 0.009f), mat, new Vector3(side * (px - 0.002f), -0.21f, 0.01f));
                        Part(th, "PocketFlap", Box(new Vector3(0.026f, 0.03f, 0.09f), 0.007f), Fab(F.Canvas, Shade(main, 0.12f)), new Vector3(side * (px + 0.001f), -0.15f, 0.01f));
                        Part(th, "Snap", Ell(new Vector3(0.006f, 0.006f, 0.004f), 6, 10), Fab(F.Metal, P.WardrobeBlack), new Vector3(side * (px + 0.014f), -0.152f, 0.01f), Quaternion.Euler(0f, 90f, 0f));
                        Wrap(th, "KneeSeam", ThighK, -0.37f, -0.355f, g, 0.003f, Fab(F.Canvas, Shade(main, 0.3f)));
                        break;
                    }
                    case W.Legs.Jeans:
                        Part(th, "Seam", Tube($"jseam_{side}", new[]
                        {
                            new Vector3(side * (SideX(ThighK, 0.0f, g) + 0.001f), 0f, 0.008f), new Vector3(side * (SideX(ThighK, -0.22f, g) + 0.001f), -0.22f, 0.01f),
                            new Vector3(side * (SideX(ThighK, -0.44f, g) + 0.001f), -0.44f, 0.006f),
                        }, 0.0022f, 0.0022f), Fab(F.Leather, second));
                        Part(rig.hips, "Rivet", Ell(new Vector3(0.006f, 0.006f, 0.004f), 6, 10), Fab(F.Gold, trim),
                            new Vector3(side * 0.11f, 0.04f, FrontZ(PelvisK, 0.04f, 0.11f, g, PelvisN) + 0.001f));
                        Part(rig.hips, "PocketSeam", Tube($"jpocket_{side}", new[]
                        {
                            new Vector3(side * 0.06f, 0.065f, FrontZ(PelvisK, 0.065f, 0.06f, g, PelvisN) + 0.001f),
                            new Vector3(side * 0.1f, 0.03f, FrontZ(PelvisK, 0.03f, 0.1f, g, PelvisN) + 0.001f),
                            new Vector3(side * 0.14f, 0.0f, FrontZ(PelvisK, 0.0f, 0.14f, g, PelvisN) + 0.001f),
                        }, 0.0022f, 0.0022f), Fab(F.Leather, second));
                        Wrap(kn, "Cuff", legKeys, -0.39f, -0.365f, g + 0.001f, 0.004f, Fab(F.Denim, P.Lerp(main, P.WardrobeWhite, 0.15f)));
                        break;
                    case W.Legs.Armor:
                    {
                        var plate = Fab(F.Metal, second);
                        float kz = FrontZ(legKeys, 0.0f, 0f, g, 2f);
                        Wrap(kn, "KneePlate", legKeys, -0.05f, 0.07f, g + 0.003f, 0.014f, plate, 2f, -1.05f, 1.05f);
                        Part(kn, "KneeStud", Ell(new Vector3(0.008f, 0.008f, 0.004f), 6, 10), Glow(trim), new Vector3(0f, 0.01f, kz + 0.018f));
                        Wrap(kn, "ShinGuard", legKeys, -0.33f, -0.08f, g + 0.004f, 0.012f, plate, 2f, -0.95f, 0.95f);
                        Wrap(th, "ThighStrap", ThighK, -0.2f, -0.17f, g, 0.006f, Fab(F.Leather, P.WardrobeLeather));
                        Wrap(kn, "ShinStrap", legKeys, -0.24f, -0.215f, g + 0.016f, 0.004f, Fab(F.Leather, P.WardrobeLeather));
                        break;
                    }
                }
            }
        }

        private static void TopWear(CoachRig rig, CoachOutfit o, CoachItem it, bool outerSleeves)
        {
            var outerIt = o[CoachSlot.Outer];
            int os = outerIt != null ? outerIt.style : W.Outer.None;
            // a coat or vest over the top hides its front details (they would poke through the outer layer)
            bool covered = os == W.Outer.Vest || os == W.Outer.Bomber || os == W.Outer.Trench || os == W.Outer.Robe;
            int style = it != null ? it.style : W.Top.Tee;
            Color main = o.Main(it), second = it != null ? it.second : P.WardrobeCharcoal, trim = it != null ? it.trim : P.WardrobeWhite;
            F fab = style == W.Top.LongSleeve || style == W.Top.Hoodie ? F.Knit : style == W.Top.Track || style == W.Top.TechWeave ? F.Nylon : style == W.Top.Leather ? F.Leather : F.Cotton;
            var mat = Fab(fab, main);
            float g = TopG(style);
            bool loose = Untucked(style);
            var K = loose ? TorsoLongK : TorsoK;
            Part(rig.spine, "TopTorso", LoftY(loose ? "torsoL" : "torso", K, g, TorsoN, capS: !loose, capE: true), loose ? Fab(fab, main, true) : mat);
            float fz(float y, float x = 0f) => FrontZ(K, y, x, g, TorsoN) + 0.001f;

            // collar
            var collarMat = style == W.Top.Leather ? Fab(F.Leather, Shade(main, 0.12f)) : style == W.Top.Track || style == W.Top.TechWeave ? Fab(fab, main) : Fab(F.Knit, Shade(main, 0.15f));
            if (style == W.Top.Track || style == W.Top.Leather || style == W.Top.TechWeave)
                Part(rig.spine, "CollarStand", Ring(0.084f + g, 0.077f + g, 0.548f, 0.612f, 0.01f, -0.06f), collarMat, new Vector3(0f, _female ? -0.012f : 0f, -0.004f), null, new Vector3(_ns, 1f, _ns));
            else if (style != W.Top.Hoodie)
                Part(rig.spine, "CollarRib", Ring(0.074f + g * 0.5f, 0.068f + g * 0.5f, 0.556f, 0.58f, 0.008f), collarMat, new Vector3(0f, _female ? -0.012f : 0f, -0.004f), null, new Vector3(_ns, 1f, _ns));

            // sleeves
            bool longSleeve = style != W.Top.Tee;
            foreach (var (sh, el, side) in new[] { (rig.shL, rig.elL, -1f), (rig.shR, rig.elR, 1f) })
            {
                if (outerSleeves && longSleeve) break;
                Part(sh, "ShoulderCap", Ell(new Vector3(0.056f * _armS + g, 0.05f * _armS + g, 0.058f * _armS + g)), mat, new Vector3(0f, -0.01f, 0f));
                if (!longSleeve)
                {
                    Part(sh, "Sleeve", LoftY("uarm", UpperArmK, 0.012f, 2f, -0.15f, float.PositiveInfinity, false, false), Fab(fab, main, true));
                    Wrap(sh, "SleeveHem", UpperArmK, -0.155f, -0.138f, 0.012f, 0.004f, Fab(F.Cotton, Shade(main, 0.1f)));
                    continue;
                }
                float sg = style == W.Top.Hoodie ? 0.016f : 0.011f;
                Part(sh, "Sleeve", LoftY("uarm", UpperArmK, sg, 2f, float.NegativeInfinity, float.PositiveInfinity, false, false), mat);
                Part(el, "ElbowFill", Ell(new Vector3(0.044f * _armS + sg, 0.048f * _armS, 0.046f * _armS + sg)), mat);
                Part(el, "Sleeve2", LoftY("farm", ForearmK, sg, 2.2f, -0.215f, float.PositiveInfinity, false, false), mat);
                var cuffMat = style == W.Top.Leather ? Fab(F.Leather, Shade(main, 0.2f)) : Fab(F.Knit, Shade(main, 0.15f));
                Wrap(el, "Cuff", ForearmK, -0.245f, -0.212f, sg, 0.007f, cuffMat, 2.2f);
                if (style == W.Top.Track)
                    for (int s = 0; s < 3; s++)
                    {
                        float zo = (s - 1) * 0.012f;
                        var sm = Fab(F.Nylon, second);
                        Part(sh, "SleeveStripe", Tube($"trk_u_{side}_{s}", new[]
                        {
                            new Vector3(side * (SideX(UpperArmK, -0.01f, sg) + 0.001f), -0.01f, zo), new Vector3(side * (SideX(UpperArmK, -0.15f, sg) + 0.001f), -0.15f, zo),
                            new Vector3(side * (SideX(UpperArmK, -0.3f, sg) + 0.001f), -0.3f, zo),
                        }, 0.0038f, 0.0038f, 0.45f, new Vector3(side, 0f, 0f)), sm);
                        Part(el, "SleeveStripe", Tube($"trk_f_{side}_{s}", new[]
                        {
                            new Vector3(side * (SideX(ForearmK, 0.0f, sg) + 0.001f), 0.0f, zo), new Vector3(side * (SideX(ForearmK, -0.1f, sg) + 0.001f), -0.1f, zo),
                            new Vector3(side * (SideX(ForearmK, -0.2f, sg) + 0.001f), -0.2f, zo),
                        }, 0.0038f, 0.0038f, 0.45f, new Vector3(side, 0f, 0f)), sm);
                    }
                if (style == W.Top.TechWeave)
                {
                    Part(sh, "SleeveGlow", Tube($"tw_u_{side}", new[]
                    {
                        new Vector3(side * (SideX(UpperArmK, 0.0f, sg) + 0.001f), 0.0f, 0f), new Vector3(side * (SideX(UpperArmK, -0.15f, sg) + 0.001f), -0.15f, 0.006f),
                        new Vector3(side * (SideX(UpperArmK, -0.29f, sg) + 0.001f), -0.29f, 0f),
                    }, 0.003f, 0.003f), Glow(trim));
                    Part(el, "SleeveGlow", Tube($"tw_f_{side}", new[]
                    {
                        new Vector3(side * (SideX(ForearmK, 0.0f, sg) + 0.001f), 0.0f, 0f), new Vector3(side * (SideX(ForearmK, -0.1f, sg) + 0.001f), -0.1f, 0.006f),
                        new Vector3(side * (SideX(ForearmK, -0.2f, sg) + 0.001f), -0.2f, 0f),
                    }, 0.003f, 0.003f), Glow(trim));
                }
            }

            if (covered) return;
            switch (style)
            {
                case W.Top.Tee:
                    float py = _female ? 0.425f : 0.36f;   // above the bust on the female figure
                    Wrap(rig.spine, "ChestPrint", K, py, py + 0.032f, g, 0.0015f, Fab(F.Cotton, o.accent), TorsoN, -0.3f, 0.3f);
                    Wrap(rig.spine, "ChestPrint2", K, py - 0.014f, py - 0.008f, g, 0.0015f, Fab(F.Cotton, o.accent), TorsoN, -0.3f, 0.3f);
                    break;
                case W.Top.LongSleeve:
                    Part(rig.spine, "Placket", Box(new Vector3(0.03f, 0.075f, 0.006f), 0.003f), Fab(F.Knit, Shade(main, 0.06f)), new Vector3(0f, 0.505f, fz(0.505f) - 0.001f), Quaternion.Euler(-16f, 0f, 0f));
                    foreach (float yb in new[] { 0.485f, 0.525f })
                        Part(rig.spine, "Button", Ell(new Vector3(0.006f, 0.006f, 0.003f), 6, 10), Fab(F.Plastic, second), new Vector3(0f, yb, fz(yb) + 0.003f));
                    break;
                case W.Top.Hoodie:
                    Part(rig.spine, "Hood", Ell(new Vector3(0.13f, 0.07f, 0.08f), 12, 22), mat, new Vector3(0f, _female ? 0.528f : 0.54f, _female ? -0.072f : -0.08f), Quaternion.Euler(-24f, 0f, 0f), new Vector3(_ns, 1f, _ns));
                    Part(rig.spine, "HoodRim", Ring(0.1f, 0.09f, 0.55f, 0.61f, 0.016f, 0f, 1.3f, Mathf.PI * 2f - 1.3f), Fab(F.Knit, Shade(main, 0.08f)), new Vector3(0f, _female ? -0.012f : 0f, -0.004f), null, new Vector3(_ns, 1f, _ns));
                    Part(rig.spine, "Pocket", Box(new Vector3(0.22f, 0.1f, 0.02f), 0.012f), Fab(F.Knit, Shade(main, 0.05f)), new Vector3(0f, 0.08f, fz(0.08f) + 0.004f));
                    foreach (float sx in new[] { -1f, 1f })
                        Part(rig.spine, "Drawstring", Tube($"draw_{sx}", new[]
                        {
                            new Vector3(sx * 0.03f, 0.55f, fz(0.55f, 0.03f)), new Vector3(sx * 0.034f, 0.47f, fz(0.47f, 0.034f) + 0.003f),
                            new Vector3(sx * 0.036f, 0.38f, fz(0.38f, 0.036f) + 0.003f),
                        }, 0.0035f, 0.003f, 1f, Vector3.forward), Fab(F.Nylon, trim));
                    Wrap(rig.spine, "Hem", K, -0.12f, -0.07f, g, 0.01f, Fab(F.Knit, Shade(main, 0.15f)), TorsoN);
                    break;
                case W.Top.Track:
                    Part(rig.spine, "Zip", Tube("trk_zip", new[] { new Vector3(0f, -0.11f, fz(-0.11f)), new Vector3(0f, 0.2f, fz(0.2f)), new Vector3(0f, 0.42f, fz(0.42f)), new Vector3(0f, 0.6f, 0.07f + g) },
                        0.0035f, 0.0035f), Fab(F.Chrome, P.WardrobeChrome));
                    Part(rig.spine, "ZipPull", Box(new Vector3(0.012f, 0.028f, 0.004f), 0.002f), Fab(F.Chrome, P.WardrobeChrome), new Vector3(0f, 0.5f, fz(0.5f) + 0.006f));
                    Wrap(rig.spine, "Hem", K, -0.12f, -0.085f, g, 0.008f, Fab(F.Knit, Shade(main, 0.2f)), TorsoN);
                    foreach (float sx in new[] { -1f, 1f })
                        Part(rig.spine, "Piping", Tube($"trk_pipe_{sx}", new[]
                        {
                            new Vector3(sx * 0.12f, 0.53f, fz(0.53f, 0.12f)), new Vector3(sx * 0.17f, 0.44f, fz(0.44f, 0.17f)), new Vector3(sx * (SideX(K, 0.3f, g) + 0.001f), 0.3f, 0.01f),
                        }, 0.0032f, 0.0032f, 0.5f), Fab(F.Nylon, second));
                    break;
                case W.Top.Leather:
                    Part(rig.spine, "Zip", Tube("lea_zip", new[]
                    {
                        new Vector3(0.05f, -0.11f, fz(-0.11f, 0.05f)), new Vector3(0.045f, 0.15f, fz(0.15f, 0.045f) + 0.002f),
                        new Vector3(-0.02f, 0.38f, fz(0.38f, 0.02f) + 0.003f), new Vector3(-0.07f, 0.52f, fz(0.52f, 0.07f)),
                    }, 0.004f, 0.004f), Fab(F.Chrome, trim));
                    foreach (float sx in new[] { -1f, 1f })
                        Part(rig.spine, "Lapel", Tube($"lea_lapel_{sx}", new[]
                        {
                            new Vector3(sx * 0.07f, 0.56f, 0.05f), new Vector3(sx * 0.11f, 0.47f, fz(0.47f, 0.11f) + 0.004f), new Vector3(sx * 0.075f, 0.37f, fz(0.37f, 0.075f) + 0.004f),
                        }, 0.024f, 0.016f, 0.22f, Vector3.forward), mat);
                    Part(rig.spine, "Snap", Ell(new Vector3(0.008f, 0.008f, 0.004f), 6, 10), Fab(F.Chrome, trim), new Vector3(-0.1f, 0.5f, fz(0.5f, 0.1f) + 0.008f));
                    Part(rig.spine, "PocketZip", Tube("lea_pz", new[] { new Vector3(0.07f, 0.4f, fz(0.4f, 0.07f) + 0.001f), new Vector3(0.14f, 0.37f, fz(0.37f, 0.14f) + 0.001f) }, 0.0028f, 0.0028f), Fab(F.Chrome, trim));
                    Wrap(rig.spine, "Hem", K, -0.12f, -0.08f, g, 0.01f, Fab(F.Leather, Shade(main, 0.2f)), TorsoN);
                    break;
                case W.Top.TechWeave:
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        Part(rig.spine, "SeamGlow", Tube($"tw_side_{sx}", new[]
                        {
                            new Vector3(sx * (SideX(K, -0.1f, g) + 0.001f), -0.1f, 0.01f), new Vector3(sx * (SideX(K, 0.2f, g) + 0.001f), 0.2f, 0.01f),
                            new Vector3(sx * (SideX(K, 0.42f, g) + 0.001f), 0.42f, 0.0f),
                        }, 0.003f, 0.003f), Glow(trim));
                        Part(rig.spine, "ChestV", Tube($"tw_v_{sx}", new[]
                        {
                            new Vector3(sx * 0.15f, 0.47f, fz(0.47f, 0.15f)), new Vector3(sx * 0.07f, 0.36f, fz(0.36f, 0.07f)), new Vector3(sx * 0.012f, 0.28f, fz(0.28f, 0.012f)),
                        }, 0.003f, 0.003f), Glow(trim));
                    }
                    Part(rig.spine, "CoreDot", Ell(new Vector3(0.014f, 0.014f, 0.004f), 8, 16), Glow(trim), new Vector3(0f, 0.27f, fz(0.27f) + 0.001f));
                    Part(rig.spine, "CoreRing", Ring(0.022f, 0.022f, -0.002f, 0.002f, 0.004f), Fab(F.Chrome, P.WardrobeChrome), new Vector3(0f, 0.27f, fz(0.27f) + 0.001f), Quaternion.Euler(90f, 0f, 0f));
                    Wrap(rig.spine, "Hem", K, -0.12f, -0.09f, g, 0.008f, Fab(F.Nylon, second), TorsoN);
                    break;
            }
        }

        private static void OuterWear(CoachRig rig, CoachOutfit o, CoachItem it, float topG)
        {
            if (it == null || it.style == W.Outer.None) return;
            Color main = o.Main(it), second = it.second, trim = it.trim;
            var K = TorsoLongK;
            float og = topG + 0.02f;
            float fz(float y, float x = 0f) => FrontZ(K, y, x, og, TorsoN) + 0.001f;
            switch (it.style)
            {
                case W.Outer.Vest:
                {
                    var mat = Fab(F.Nylon, main, true);
                    Part(rig.spine, "Vest", LoftY("torsoL", K, og, TorsoN, -0.11f, 0.52f, false, false), mat);
                    foreach (float y in new[] { 0.12f, 0.27f })
                        Wrap(rig.spine, "ReflectBand", K, y - 0.018f, y + 0.018f, og, 0.004f, Fab(F.Plastic, trim), TorsoN);
                    Part(rig.spine, "Zip", Tube("vest_zip", new[] { new Vector3(0f, -0.1f, fz(-0.1f)), new Vector3(0f, 0.2f, fz(0.2f)), new Vector3(0f, 0.5f, fz(0.5f)) }, 0.0035f, 0.0035f), Fab(F.Plastic, second));
                    Wrap(rig.spine, "Binding", K, 0.505f, 0.52f, og, 0.005f, Fab(F.Nylon, second), TorsoN);
                    Wrap(rig.spine, "HemBinding", K, -0.11f, -0.095f, og, 0.005f, Fab(F.Nylon, second), TorsoN);
                    foreach (float sx in new[] { -1f, 1f })
                        Part(rig.spine, "ChestPocket", Box(new Vector3(0.07f, 0.06f, 0.014f), 0.007f), Fab(F.Nylon, Shade(main, 0.08f)),
                            new Vector3(sx * 0.09f, 0.4f, fz(0.4f, 0.09f) - 0.002f), Quaternion.Euler(-6f, sx * 18f, 0f));
                    break;
                }
                case W.Outer.Harness:
                {
                    var web = Fab(F.Nylon, second);
                    float hg = topG + 0.006f;
                    float hz(float y, float x) => FrontZ(K, y, x, hg, TorsoN) + 0.004f;
                    float bz(float y, float x) => BackZ(K, y, x, hg, TorsoN) - 0.004f;
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        Part(rig.spine, "Strap", Tube($"harn_{sx}", new[]
                        {
                            new Vector3(sx * 0.085f, -0.08f, hz(-0.08f, 0.085f)), new Vector3(sx * 0.09f, 0.3f, hz(0.3f, 0.09f)), new Vector3(sx * 0.11f, 0.5f, hz(0.5f, 0.11f)),
                            new Vector3(sx * 0.12f, 0.575f, 0.0f), new Vector3(sx * 0.1f, 0.45f, bz(0.45f, 0.1f)), new Vector3(sx * 0.085f, -0.08f, bz(-0.08f, 0.085f)),
                        }, 0.012f, 0.012f, 0.28f, Vector3.forward), web);
                        Part(rig.spine, "Buckle", Box(new Vector3(0.03f, 0.024f, 0.008f), 0.003f), Fab(F.Chrome, trim), new Vector3(sx * 0.09f, 0.18f, hz(0.18f, 0.09f) + 0.004f));
                    }
                    Wrap(rig.spine, "ChestStrap", K, 0.35f, 0.372f, hg, 0.006f, web, TorsoN, -1.05f, 1.05f);
                    Wrap(rig.spine, "WaistBelt", K, -0.1f, -0.045f, hg, 0.012f, web, TorsoN);
                    foreach (var th in new[] { rig.thL, rig.thR }) Wrap(th, "LegLoop", ThighK, -0.1f, -0.07f, 0.028f, 0.008f, web);
                    Part(rig.spine, "DRing", Ring(0.02f, 0.02f, -0.004f, 0.004f, 0.005f), Fab(F.Chrome, trim), new Vector3(0f, 0.36f, hz(0.36f, 0f) + 0.01f), Quaternion.Euler(90f, 0f, 0f));
                    Part(rig.spine, "BackRing", Ring(0.026f, 0.026f, -0.004f, 0.004f, 0.006f), Fab(F.Chrome, trim), new Vector3(0f, 0.44f, bz(0.44f, 0f) - 0.01f), Quaternion.Euler(90f, 0f, 0f));
                    break;
                }
                case W.Outer.Bomber:
                {
                    var mat = Fab(F.Nylon, main, true);
                    var rib = Fab(F.Knit, Shade(main, 0.35f));
                    Part(rig.spine, "Bomber", LoftY("torsoL", K, og + 0.008f, TorsoN, -0.06f, float.PositiveInfinity, false, false), mat);
                    Wrap(rig.spine, "Waistband", K, -0.11f, -0.04f, og + 0.004f, 0.012f, rib, TorsoN);
                    Part(rig.spine, "Collar", Ring(0.1f + og, 0.092f + og, 0.53f, 0.6f, 0.014f, -0.08f), rib, new Vector3(0f, _female ? -0.012f : 0f, -0.004f), null, new Vector3(_ns, 1f, _ns));
                    Part(rig.spine, "Zip", Tube("bomb_zip", new[] { new Vector3(0f, -0.1f, fz(-0.1f) + 0.008f), new Vector3(0f, 0.25f, fz(0.25f) + 0.008f), new Vector3(0f, 0.53f, fz(0.53f) + 0.004f) }, 0.0035f, 0.0035f),
                        Fab(F.Chrome, P.WardrobeChrome));
                    Part(rig.spine, "LiningFlash", Tube("bomb_lining", new[] { new Vector3(0.012f, -0.1f, fz(-0.1f) + 0.004f), new Vector3(0.012f, 0.53f, fz(0.53f) + 0.002f) }, 0.0045f, 0.0045f, 0.5f),
                        Fab(F.Nylon, second));
                    Sleeves(rig, mat, og * 0.85f, rib, false);
                    Part(rig.shL, "SleevePocket", Box(new Vector3(0.012f, 0.075f, 0.05f), 0.005f), Fab(F.Nylon, Shade(main, 0.12f)), new Vector3(-(SideX(UpperArmK, -0.1f, og * 0.85f) + 0.002f), -0.1f, 0.01f));
                    foreach (float px in new[] { 0.06f, 0.075f, 0.09f })
                        Part(rig.shL, "PenSlot", Tube($"bomb_pen_{px}", new[] { new Vector3(-(SideX(UpperArmK, -0.07f, og * 0.85f) + 0.009f), -0.065f, px - 0.075f), new Vector3(-(SideX(UpperArmK, -0.11f, og * 0.85f) + 0.009f), -0.11f, px - 0.075f) }, 0.003f, 0.003f), Fab(F.Metal, P.WardrobeChrome));
                    Part(rig.spine, "Patch", Ell(new Vector3(0.036f, 0.036f, 0.004f), 8, 18), Fab(F.Cotton, o.accent), new Vector3(0.11f, 0.4f, fz(0.4f, 0.11f)), Quaternion.Euler(0f, 22f, 0f));
                    break;
                }
                case W.Outer.Trench:
                case W.Outer.Robe:
                {
                    bool robe = it.style == W.Outer.Robe;
                    var mat = robe ? Fab(F.Satin, main, true) : Fab(F.Cotton, main, true);
                    var trimMat = robe ? Fab(F.Gold, trim) : Fab(F.Leather, Shade(main, 0.25f));
                    float cg = og + (robe ? 0.014f : 0.006f);
                    Part(rig.spine, "CoatTorso", LoftY("torsoL", K, cg, TorsoN, -0.06f, float.PositiveInfinity, false, true), mat);
                    float len = robe ? -0.74f : -0.62f;
                    var skirtK = new[]
                    {
                        new Vector4(len, robe ? 0.25f : 0.245f, robe ? 0.205f : 0.195f, 0f), new Vector4(-0.35f, 0.232f, 0.178f, 0f),
                        new Vector4(-0.1f, 0.214f, 0.162f, 0.004f), new Vector4(0.04f, 0.2f, 0.15f, 0.008f),
                    };
                    Part(rig.hips, "CoatSkirt", LoftY(robe ? "skirtR" : "skirtT", skirtK, topG, 2.3f, capS: false, capE: false), mat);
                    Wrap(rig.hips, "SkirtHem", skirtK, len, len + (robe ? 0.05f : 0.022f), topG, 0.006f, trimMat, 2.3f);
                    Wrap(rig.hips, "CoatBelt", PelvisK, 0.06f, 0.11f, 0.064f + topG, 0.012f, robe ? Fab(F.Satin, second) : Fab(F.Leather, Shade(main, 0.3f)), PelvisN);
                    Part(rig.hips, "BeltBuckle", Box(new Vector3(0.06f, 0.05f, 0.012f), 0.005f), Fab(F.Gold, trim), new Vector3(0f, 0.085f, FrontZ(PelvisK, 0.085f, 0f, 0.076f + topG, PelvisN) + 0.008f));
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        float lz(float y, float x) => FrontZ(K, y, x, cg, TorsoN) + 0.005f;
                        Part(rig.spine, "Lapel", Tube($"coat_lapel_{sx}_{cg:0.000}_{robe}", robe
                            ? new[] { new Vector3(sx * 0.065f, 0.575f, 0.04f), new Vector3(sx * 0.09f, 0.46f, lz(0.46f, 0.09f)), new Vector3(sx * 0.06f, 0.3f, lz(0.3f, 0.06f)), new Vector3(sx * 0.03f, 0.12f, lz(0.12f, 0.03f)) }
                            : new[] { new Vector3(sx * 0.07f, 0.575f, 0.04f), new Vector3(sx * 0.12f, 0.46f, lz(0.46f, 0.12f)), new Vector3(sx * 0.07f, 0.33f, lz(0.33f, 0.07f)) },
                            robe ? 0.022f : 0.03f, robe ? 0.018f : 0.016f, 0.2f, Vector3.forward), robe ? Fab(F.Satin, second) : mat);
                        if (robe)
                            Part(rig.spine, "LapelTrim", Tube($"robe_lap_{sx}", new[]
                            {
                                new Vector3(sx * 0.07f, 0.57f, 0.05f), new Vector3(sx * 0.08f, 0.42f, FrontZ(K, 0.42f, 0.08f, cg, TorsoN) + 0.008f),
                                new Vector3(sx * 0.035f, 0.1f, FrontZ(K, 0.1f, 0.035f, cg, TorsoN) + 0.004f),
                            }, 0.006f, 0.006f, 0.5f), trimMat);
                        else
                            Part(rig.spine, "Epaulette", Box(new Vector3(0.05f, 0.01f, 0.1f), 0.004f), Fab(F.Cotton, Shade(main, 0.18f)), new Vector3(sx * (_female ? 0.142f : 0.165f), (_female ? 0.5f : 0.52f) + cg * 0.6f, -0.004f), Quaternion.Euler(0f, 0f, sx * -16f));
                    }
                    Sleeves(rig, mat, robe ? og : og * 0.85f, trimMat, robe);
                    if (robe)
                    {
                        Part(rig.spine, "RobeHood", Ell(new Vector3(0.15f, 0.075f, 0.085f), 12, 22), mat, new Vector3(0f, _female ? 0.538f : 0.55f, _female ? -0.08f : -0.09f), Quaternion.Euler(-24f, 0f, 0f), new Vector3(_ns, 1f, _ns));
                        float bz = BackZ(K, 0.33f, 0f, cg, TorsoN);
                        Part(rig.spine, "BackEmblem", Ring(0.085f, 0.085f, -0.002f, 0.002f, 0.012f), Fab(F.Gold, trim), new Vector3(0f, 0.33f, bz), Quaternion.Euler(90f, 0f, 0f));
                        Part(rig.spine, "BackEmblemCore", Ring(0.05f, 0.05f, -0.002f, 0.002f, 0.006f), Fab(F.Gold, trim), new Vector3(0f, 0.33f, bz), Quaternion.Euler(90f, 0f, 0f));
                        Part(rig.spine, "BackGem", Ell(new Vector3(0.018f, 0.024f, 0.006f), 8, 14), Glow(P.WardrobeRuby), new Vector3(0f, 0.33f, bz - 0.002f));
                    }
                    else
                    {
                        Part(rig.spine, "CoatCollar", Ring(0.088f + cg * 0.5f, 0.082f + cg * 0.5f, 0.545f, 0.61f, 0.01f, -0.12f), mat, new Vector3(0f, _female ? -0.012f : 0f, -0.008f), Quaternion.Euler(-6f, 0f, 0f), new Vector3(_ns, 1f, _ns));
                        foreach (float yb in new[] { 0.16f, 0.29f, 0.42f })
                            foreach (float sx in new[] { -1f, 1f })
                                Part(rig.spine, "Button", Ell(new Vector3(0.009f, 0.009f, 0.004f), 6, 10), Fab(F.Gold, trim), new Vector3(sx * 0.06f, yb, FrontZ(K, yb, 0.06f, cg, TorsoN) + 0.002f));
                        Part(rig.spine, "StormFlap", Box(new Vector3(0.12f, 0.1f, 0.01f), 0.006f), mat, new Vector3(0.1f, 0.44f, fz(0.44f, 0.1f) + cg - og + 0.002f), Quaternion.Euler(-12f, 24f, 0f));
                    }
                    break;
                }
                case W.Outer.TechArmor:
                {
                    var plate = Fab(F.Metal, main);
                    var under = Fab(F.Nylon, second);
                    Wrap(rig.spine, "ChestPlate", K, 0.27f, 0.47f, topG + 0.004f, 0.022f, plate, TorsoN, -1.25f, 1.25f, -0.05f);
                    Wrap(rig.spine, "AbPlate", K, 0.08f, 0.22f, topG + 0.004f, 0.016f, plate, TorsoN, -0.9f, 0.9f);
                    Wrap(rig.spine, "BackPlate", K, 0.18f, 0.48f, topG + 0.004f, 0.02f, plate, TorsoN, Mathf.PI - 1.15f, Mathf.PI + 1.15f);
                    Wrap(rig.spine, "SideStrap", K, 0.2f, 0.235f, topG + 0.002f, 0.006f, under, TorsoN);
                    float cz = FrontZ(K, 0.37f, 0f, topG + 0.026f, TorsoN);
                    Part(rig.spine, "Core", Ell(new Vector3(0.028f, 0.028f, 0.01f), 10, 18), Glow(trim), new Vector3(0f, 0.37f, cz + 0.002f));
                    Part(rig.spine, "CoreRing", Ring(0.04f, 0.04f, -0.006f, 0.006f, 0.01f), Fab(F.Chrome, P.WardrobeChrome), new Vector3(0f, 0.37f, cz + 0.002f), Quaternion.Euler(90f, 0f, 0f));
                    Part(rig.spine, "Gorget", Ring(0.1f + topG, 0.094f + topG, 0.52f, 0.585f, 0.018f, -0.12f), plate, new Vector3(0f, _female ? -0.014f : 0f, -0.004f), null, new Vector3(_ns, 1f, _ns));
                    foreach (var sh in new[] { rig.shL, rig.shR })
                    {
                        float sx = sh == rig.shL ? -1f : 1f;
                        Part(sh, "Pauldron", Ell(new Vector3(0.074f, 0.046f, 0.074f), 12, 22), plate, new Vector3(sx * 0.008f, 0.014f, 0f), Quaternion.Euler(0f, 0f, sx * -16f), Vector3.one * _armS);
                        Part(sh, "PauldronLip", Ring(0.073f, 0.073f, -0.006f, -0.001f, 0.006f), Glow(trim), new Vector3(sx * 0.008f, 0.014f, 0f), Quaternion.Euler(0f, 0f, sx * -16f), Vector3.one * _armS);
                        Part(sh, "Rerebrace", LoftY("uarm", UpperArmK, 0.02f, 2f, -0.24f, -0.12f, false, false), plate);
                    }
                    foreach (float sx in new[] { -1f, 1f })
                        Part(rig.spine, "ChestLine", Tube($"ta_line_{sx}", new[]
                        {
                            new Vector3(sx * 0.14f, 0.43f, FrontZ(K, 0.43f, 0.14f, topG + 0.026f, TorsoN) + 0.001f), new Vector3(sx * 0.075f, 0.37f, FrontZ(K, 0.37f, 0.075f, topG + 0.026f, TorsoN) + 0.001f),
                            new Vector3(sx * 0.044f, 0.37f, cz),
                        }, 0.0035f, 0.0035f), Glow(trim));
                    break;
                }
            }
        }

        private static void Sleeves(CoachRig rig, Material mat, float g, Material cuffMat, bool wide)
        {
            foreach (var (sh, el) in new[] { (rig.shL, rig.elL), (rig.shR, rig.elR) })
            {
                Part(sh, "OuterShoulder", Ell(new Vector3(0.056f * _armS + g, 0.05f * _armS + g * 0.7f, 0.058f * _armS + g)), mat, new Vector3(0f, -0.012f, 0f));
                Part(sh, "OuterSleeve", LoftY("uarm", UpperArmK, g, 2f, float.NegativeInfinity, float.PositiveInfinity, false, false), mat);
                Part(el, "OuterElbow", Ell(new Vector3(0.044f * _armS + g, 0.05f * _armS, 0.046f * _armS + g)), mat);
                var k = wide ? WideCuffK : ForearmK;
                Part(el, "OuterSleeve2", LoftY(wide ? "farmW" : "farm", k, g, 2.2f, -0.215f, float.PositiveInfinity, false, false), mat);
                Wrap(el, "OuterCuff", k, -0.245f, -0.21f, g, 0.009f, cuffMat, 2.2f);
            }
        }

        private static void HandsWear(CoachRig rig, CoachOutfit o, CoachItem it)
        {
            int style = it != null ? it.style : W.Hands.Bare;
            var skin = SkinMat(o);
            Color main = o.Main(it);
            foreach (var (el, side) in new[] { (rig.elL, -1f), (rig.elR, 1f) })
            {
                // hand pivot at the wrist: female hands are built 90% size
                var hand = J(el, "Hand", new Vector3(0f, -0.245f, 0f));
                hand.localScale = Vector3.one * (o.Female ? 0.9f : 1f);
                void HP(string nm, Mesh m, Material mt, Vector3 pos = default, Quaternion? rot = null) => Part(hand, nm, m, mt, pos + new Vector3(0f, 0.245f, 0f), rot);
                float inward = -side;
                Material palm = skin, fingers = skin;
                float inflate = 0f;
                switch (style)
                {
                    case W.Hands.Work: palm = Fab(F.Leather, main); fingers = palm; inflate = 0.004f; break;
                    case W.Hands.Fingerless: palm = Fab(F.Leather, main); inflate = 0.003f; break;
                    case W.Hands.Wraps: palm = Fab(F.Canvas, main); inflate = 0.002f; break;
                    case W.Hands.Gauntlets: palm = Fab(F.Metal, main); fingers = palm; inflate = 0.008f; break;
                }
                HP("Palm", LoftY("palm", PalmK, inflate, 3f), palm, new Vector3(inward * 0.002f, 0f, 0f));
                float[] fz = { 0.031f, 0.011f, -0.009f, -0.027f };
                float[] fl = { 0.066f, 0.074f, 0.070f, 0.058f };
                for (int f = 0; f < 4; f++)
                {
                    float y0 = -0.335f, L = fl[f];
                    var path = new[]
                    {
                        new Vector3(inward * 0.001f, y0 + 0.008f, fz[f]), new Vector3(inward * 0.007f, y0 - L * 0.45f, fz[f] + 0.002f),
                        new Vector3(inward * 0.02f, y0 - L * 0.85f, fz[f] + 0.003f),
                    };
                    float r0 = 0.0088f + inflate * 0.6f, r1 = 0.0068f + inflate * 0.6f;
                    var fmesh = Tube($"finger_{f}_{side}", path, r0, r1);
                    if (style == W.Hands.Fingerless)
                    {
                        HP("Finger", fmesh, skin);
                        HP("FingerStub", Tube($"stub_{f}_{side}", new[] { path[0], Vector3.Lerp(path[0], path[1], 0.6f) }, r0 + 0.003f, r0 + 0.003f), palm);
                    }
                    else HP("Finger", fmesh, fingers);
                    if (style == W.Hands.Gauntlets)
                        HP("Knuckle", Ell(new Vector3(0.011f, 0.009f, 0.009f), 8, 12), Fab(F.Chrome, P.WardrobeChrome), new Vector3(-inward * 0.014f, y0 - 0.004f, fz[f]));
                }
                var thumb = Tube($"thumb_{side}", new[] { new Vector3(inward * 0.010f, -0.272f, 0.036f), new Vector3(inward * 0.016f, -0.300f, 0.050f), new Vector3(inward * 0.024f, -0.325f, 0.056f) },
                    0.0105f + inflate * 0.6f, 0.0085f + inflate * 0.6f);
                HP("Thumb", thumb, style == W.Hands.Fingerless || style == W.Hands.Wraps ? skin : fingers);
                switch (style)
                {
                    case W.Hands.Work:
                        HP("GloveCuff", Ring(0.036f, 0.044f, -0.27f, -0.222f, 0.007f, 0.14f), Fab(F.Canvas, it.second));
                        break;
                    case W.Hands.Fingerless:
                        HP("Strap", Ring(0.026f, 0.04f, -0.262f, -0.248f, 0.004f), Fab(F.Nylon, it.trim));
                        break;
                    case W.Hands.Wraps:
                        HP("WristWrap", Ring(0.032f, 0.038f, -0.27f, -0.205f, 0.005f), palm);
                        HP("KnuckleWrap", Ring(0.021f, 0.046f, -0.345f, -0.322f, 0.004f), palm);
                        break;
                    case W.Hands.Gauntlets:
                        HP("GauntletCuff", Ring(0.05f, 0.054f, -0.26f, -0.16f, 0.01f, 0.25f), Fab(F.Metal, it.second));
                        HP("CuffRivet", Ell(new Vector3(0.006f, 0.006f, 0.004f), 6, 10), Fab(F.Copper, it.second), new Vector3(-inward * 0.054f, -0.21f, 0f), Quaternion.Euler(0f, 90f, 0f));
                        HP("BackGlow", Tube($"gaunt_glow_{side}", new[] { new Vector3(-inward * 0.021f, -0.26f, 0.02f), new Vector3(-inward * 0.024f, -0.3f, 0.0f), new Vector3(-inward * 0.022f, -0.33f, -0.02f) }, 0.0035f, 0.0035f), Glow(it.trim));
                        break;
                }
            }
        }

        private static void Footwear(CoachRig rig, CoachOutfit o, CoachItem it)
        {
            int style = it != null ? it.style : W.Feet.WorkBoots;
            Color main = o.Main(it), second = it != null ? it.second : P.WardrobeRubber, trim = it != null ? it.trim : P.WardrobeCream;
            F upperF = style == W.Feet.GoldKicks ? F.Gold : style == W.Feet.HighTops ? F.Nylon : F.Leather;
            var upper = Fab(upperF, main);
            var sole = Fab(F.Rubber, second);
            bool tall = style == W.Feet.Sneakers || style == W.Feet.HighTops || style == W.Feet.GoldKicks;
            float soleH = tall ? 0.016f : 0.011f;
            foreach (var (knee, side) in new[] { (rig.knL, -1f), (rig.knR, 1f) })
            {
                // foot pivot on the floor under the ankle: female feet are built 92% size and stay planted
                var kn = J(knee, "Foot", FootPivot);
                kn.localScale = Vector3.one * (o.Female ? 0.92f : 1f);
                FP(kn, "Shoe", CoachMesh.Cached("shoe_v2", () => CoachMesh.Loft(CoachMesh.Profile(ShoeK, 4, 2.6f, 0f, true), Seg, true, true, true)), upper);
                FP(kn, "Sole", CoachMesh.Cached("sole_v2_" + soleH, () => CoachMesh.Loft(CoachMesh.Profile(new[]
                {
                    new Vector4(-0.082f, 0.034f, soleH, -0.476f + soleH), new Vector4(-0.05f, 0.049f, soleH, -0.476f + soleH), new Vector4(0.06f, 0.055f, soleH, -0.476f + soleH),
                    new Vector4(0.15f, 0.045f, soleH, -0.476f + soleH), new Vector4(0.192f, 0.022f, soleH * 0.8f, -0.474f + soleH),
                }, 4, 4f, 0f, true), Seg, true, true, true)), sole);
                switch (style)
                {
                    case W.Feet.WorkBoots:
                        FP(kn, "Shaft", LoftY("bootshaft", new[] { new Vector4(-0.43f, 0.05f, 0.06f, -0.012f), new Vector4(-0.36f, 0.046f, 0.052f, -0.004f), new Vector4(-0.29f, 0.05f, 0.056f, 0f) },
                            0f, 2.2f, capS: false, capE: false), upper);
                        FP(kn, "Collar", Ring(0.052f, 0.058f, -0.302f, -0.28f, 0.01f), Fab(F.Leather, Shade(main, 0.3f)));
                        FP(kn, "Welt", Ring(0.054f, 0.13f, -0.456f, -0.449f, 0.006f), Fab(F.Leather, trim), new Vector3(0f, 0f, 0.055f));
                        FP(kn, "Heel", Box(new Vector3(0.08f, 0.024f, 0.07f), 0.006f), sole, new Vector3(0f, -0.468f, -0.045f));
                        Laces(kn, Fab(F.Canvas, trim), Fab(F.Metal, P.WardrobeCopper), 5, -0.405f, -0.31f);
                        break;
                    case W.Feet.Combat:
                        FP(kn, "Shaft", LoftY("combatshaft", new[] { new Vector4(-0.43f, 0.05f, 0.06f, -0.012f), new Vector4(-0.33f, 0.046f, 0.052f, -0.004f), new Vector4(-0.22f, 0.052f, 0.058f, 0f) },
                            0f, 2.2f, capS: false, capE: false), upper);
                        FP(kn, "Collar", Ring(0.054f, 0.06f, -0.232f, -0.21f, 0.01f), Fab(F.Leather, Shade(main, 0.2f)));
                        FP(kn, "ToeCap", Ell(new Vector3(0.05f, 0.03f, 0.05f), 10, 18), Fab(F.Chrome, trim), new Vector3(0f, -0.452f, 0.13f));
                        FP(kn, "Heel", Box(new Vector3(0.082f, 0.026f, 0.072f), 0.006f), sole, new Vector3(0f, -0.468f, -0.045f));
                        Laces(kn, Fab(F.Nylon, P.WardrobeBlack), Fab(F.Chrome, trim), 8, -0.405f, -0.24f);
                        break;
                    case W.Feet.Sneakers:
                        FP(kn, "Collar", Ring(0.047f, 0.055f, -0.39f, -0.368f, 0.01f), Fab(F.Knit, P.WardrobeWhite), new Vector3(0f, 0f, -0.02f));
                        FP(kn, "Swoosh", Ell(new Vector3(0.004f, 0.015f, 0.058f), 8, 14), Fab(F.Leather, trim), new Vector3(side * 0.049f, -0.438f, 0.04f), Quaternion.Euler(-12f, 0f, 0f));
                        FP(kn, "HeelTab", Box(new Vector3(0.03f, 0.04f, 0.01f), 0.004f), Fab(F.Leather, trim), new Vector3(0f, -0.398f, -0.076f), Quaternion.Euler(-10f, 0f, 0f));
                        FP(kn, "ToeBox", Ell(new Vector3(0.046f, 0.024f, 0.045f), 10, 16), Fab(F.Leather, P.Lerp(main, P.WardrobeCream, 0.15f)), new Vector3(0f, -0.452f, 0.138f));
                        Laces(kn, Fab(F.Canvas, P.WardrobeWhite), null, 4, -0.412f, -0.396f);
                        break;
                    case W.Feet.HighTops:
                    case W.Feet.GoldKicks:
                    {
                        bool gold = style == W.Feet.GoldKicks;
                        FP(kn, "Shaft", LoftY("hitop", new[] { new Vector4(-0.43f, 0.05f, 0.06f, -0.01f), new Vector4(-0.37f, 0.046f, 0.052f, -0.004f), new Vector4(-0.31f, 0.052f, 0.058f, 0f) },
                            0f, 2.2f, capS: false, capE: false), upper);
                        FP(kn, "Collar", Ring(0.054f, 0.06f, -0.322f, -0.3f, 0.012f), gold ? Fab(F.Leather, P.WardrobeWhite) : Fab(F.Knit, second));
                        FP(kn, "GlowSole", CoachMesh.Cached("glowsole_v2", () => CoachMesh.Loft(CoachMesh.Profile(new[]
                        {
                            new Vector4(-0.08f, 0.036f, 0.004f, -0.452f), new Vector4(-0.05f, 0.051f, 0.004f, -0.452f), new Vector4(0.06f, 0.057f, 0.004f, -0.452f),
                            new Vector4(0.15f, 0.047f, 0.004f, -0.455f), new Vector4(0.19f, 0.024f, 0.004f, -0.458f),
                        }, 4, 4f, 0f, true), Seg, true, true, true)), Glow(trim));
                        FP(kn, "AnklePatch", Ell(new Vector3(0.004f, 0.018f, 0.018f), 8, 12), gold ? Fab(F.Leather, P.WardrobeWhite) : Glow(trim), new Vector3(side * 0.049f, -0.36f, -0.01f));
                        FP(kn, "ToeBox", Ell(new Vector3(0.046f, 0.024f, 0.045f), 10, 16), gold ? Fab(F.Gold, main) : Fab(F.Rubber, P.WardrobeWhite), new Vector3(0f, -0.452f, 0.138f));
                        Laces(kn, Fab(F.Canvas, gold ? P.WardrobeWhite : trim), gold ? Fab(F.Gold, main) : null, 6, -0.405f, -0.32f);
                        break;
                    }
                }
            }
        }

        private static readonly Vector3 FootPivot = new Vector3(0f, -0.476f, 0.02f);

        /// <summary>Footwear parts are authored in knee space; this re-bases them onto the foot pivot.</summary>
        private static void FP(Transform foot, string nm, Mesh m, Material mt, Vector3 pos = default, Quaternion? rot = null) => Part(foot, nm, m, mt, pos - FootPivot, rot);

        /// <summary>Laces follow the instep slope, then run up the shaft.</summary>
        private static void Laces(Transform kn, Material lace, Material eyelet, int rows, float y0, float y1)
        {
            for (int i = 0; i < rows; i++)
            {
                float t = rows == 1 ? 0f : i / (float)(rows - 1);
                float y = Mathf.Lerp(y0, y1, t);
                bool instep = y < -0.393f;
                float z = instep ? 0.05f + (-0.393f - y) * 3f : 0.056f + Mathf.InverseLerp(-0.393f, -0.22f, y) * 0.004f;
                float phi = instep ? 21f : 84f;   // surface normal tilt: instep slope / near-vertical shaft front
                FP(kn, "Lace", Box(new Vector3(0.038f, 0.005f, 0.007f), 0.002f), lace, new Vector3(0f, y, z), Quaternion.Euler(phi, 0f, i % 2 == 0 ? 12f : -12f));
                if (eyelet != null)
                    foreach (float sx in new[] { -1f, 1f })
                        FP(kn, "Eyelet", Ell(new Vector3(0.0045f, 0.0045f, 0.003f), 6, 8), eyelet, new Vector3(sx * 0.022f, y, z - 0.003f), Quaternion.Euler(phi - 90f, 0f, 0f));
            }
        }

        private static void Headwear(CoachRig rig, CoachOutfit o, CoachItem it)
        {
            if (it == null || it.style == W.Head.None) return;
            var h = rig.head;
            Color main = o.Main(it), second = it.second, trim = it.trim;
            switch (it.style)
            {
                case W.Head.Cap:
                case W.Head.Snapback:
                {
                    bool snap = it.style == W.Head.Snapback;
                    var mat = Fab(F.Cotton, main);
                    Part(h, "Crown", CoachMesh.Cached("capcrown", () => CoachMesh.Dome(new Vector3(0.108f, 0.122f, 0.118f), phi => 74f, 10, 32, 0.05f)), mat, new Vector3(0f, 0.008f, -0.004f));
                    for (int s = 0; s < 6; s++)
                    {
                        float phi = s / 6f * Mathf.PI * 2f + Mathf.PI / 6f;
                        var seam = new List<Vector3>();
                        for (int q = 0; q <= 6; q++)
                        {
                            float th = Mathf.Lerp(0.05f, 72f * Mathf.Deg2Rad, q / 6f);
                            seam.Add(new Vector3(0.1095f * Mathf.Sin(th) * Mathf.Sin(phi), 0.008f + 0.1235f * Mathf.Cos(th), -0.004f + 0.1195f * Mathf.Sin(th) * Mathf.Cos(phi)));
                        }
                        Part(h, "PanelSeam", Tube($"capseam_{s}", seam.ToArray(), 0.0018f, 0.0018f), Fab(F.Cotton, Shade(main, 0.25f)));
                    }
                    Part(h, "Brim", CoachMesh.Cached(snap ? "brim_flat" : "brim_curve", () => CoachMesh.Loft(new List<CoachMesh.Ring>
                    {
                        new CoachMesh.Ring(new Vector3(0f, 0.044f, 0.07f), 0.09f, 0.005f, 2f),
                        new CoachMesh.Ring(new Vector3(0f, snap ? 0.044f : 0.04f, 0.13f), snap ? 0.09f : 0.085f, 0.0045f, 2f),
                        new CoachMesh.Ring(new Vector3(0f, snap ? 0.044f : 0.032f, 0.18f), snap ? 0.08f : 0.068f, 0.004f, 2f),
                        new CoachMesh.Ring(new Vector3(0f, snap ? 0.044f : 0.028f, 0.195f), snap ? 0.05f : 0.04f, 0.0035f, 2f),
                    }, 26, true, true, true)), snap ? Fab(F.Cotton, second) : mat);
                    Part(h, "Button", Ell(new Vector3(0.012f, 0.007f, 0.012f), 8, 12), mat, new Vector3(0f, 0.132f, -0.004f));
                    Part(h, "Logo", Ell(new Vector3(0.026f, 0.02f, 0.004f), 8, 16), snap ? Fab(F.Gold, trim) : Fab(F.Cotton, o.accent), new Vector3(0f, 0.08f, 0.104f), Quaternion.Euler(-30f, 0f, 0f));
                    if (snap) Part(h, "BrimEdge", Ring(0.09f, 0.125f, 0.039f, 0.049f, 0.003f, 0f, -0.95f, 0.95f), Fab(F.Gold, trim), new Vector3(0f, 0f, 0.07f));
                    break;
                }
                case W.Head.Beanie:
                {
                    var mat = Fab(F.Knit, main);
                    Part(h, "Beanie", CoachMesh.Cached("beanie", () => CoachMesh.Dome(new Vector3(0.112f, 0.142f, 0.122f), phi => 78f, 12, 32, 0.04f)), mat, new Vector3(0f, 0.004f, -0.006f));
                    Part(h, "Cuff", Ring(0.114f, 0.124f, 0.024f, 0.066f, 0.014f), Fab(F.Knit, Shade(main, 0.15f)), new Vector3(0f, 0f, -0.006f));
                    Part(h, "Tag", Box(new Vector3(0.03f, 0.016f, 0.004f), 0.002f), Fab(F.Leather, trim), new Vector3(0f, 0.045f, 0.118f));
                    break;
                }
                case W.Head.Bandana:
                {
                    var mat = Fab(F.Cotton, main);
                    Part(h, "Band", Ring(0.1f, 0.112f, 0.035f, 0.075f, 0.008f), mat, new Vector3(0f, 0f, -0.003f));
                    Part(h, "Knot", Ell(new Vector3(0.022f, 0.018f, 0.016f)), mat, new Vector3(0f, 0.05f, -0.118f));
                    foreach (float sx in new[] { -1f, 1f })
                        Part(h, "Tail", Ell(new Vector3(0.016f, 0.05f, 0.006f)), Fab(F.Cotton, main, true), new Vector3(sx * 0.02f, 0.012f, -0.122f), Quaternion.Euler(14f, 0f, sx * 18f));
                    for (int d = 0; d < 7; d++)
                    {
                        float phi = (d / 6f - 0.5f) * 2.2f;
                        Part(h, "Paisley", Ell(new Vector3(0.006f, 0.008f, 0.002f), 6, 8), Fab(F.Cotton, trim), new Vector3(Mathf.Sin(phi) * 0.112f, 0.055f, Mathf.Cos(phi) * 0.124f - 0.003f), Quaternion.Euler(0f, phi * Mathf.Rad2Deg, 0f));
                    }
                    break;
                }
                case W.Head.HardHat:
                {
                    var mat = Fab(F.Plastic, main);
                    Part(h, "Shell", CoachMesh.Cached("hardhat", () => CoachMesh.Dome(new Vector3(0.118f, 0.138f, 0.13f), phi => 72f, 12, 32, 0f)), mat, new Vector3(0f, 0.014f, -0.004f));
                    Part(h, "Brim", Ring(0.13f, 0.143f, 0.052f, 0.06f, 0.024f), mat, new Vector3(0f, 0f, -0.002f));
                    Part(h, "Peak", Ring(0.14f, 0.178f, 0.05f, 0.058f, 0.05f, 0.25f, -0.95f, 0.95f), mat, new Vector3(0f, 0f, -0.006f));
                    Part(h, "Ridge", Tube("hardhat_ridge", Arc(new Vector3(0.118f, 0.138f, 0.13f), new Vector3(0f, 0.014f, -0.004f), -62f, 58f, 0.004f), 0.011f, 0.011f, 0.6f, Vector3.up), mat);
                    Part(h, "Reflect", Ring(0.112f, 0.124f, 0.07f, 0.088f, 0.004f), Fab(F.Plastic, trim), new Vector3(0f, 0f, -0.004f));
                    break;
                }
                case W.Head.CyberHelm:
                {
                    var shell = Fab(F.Metal, main);
                    Part(h, "HelmShell", CoachMesh.Cached("cyberhelm", () => CoachMesh.Dome(new Vector3(0.115f, 0.135f, 0.125f), phi => 98f - 12f * Mathf.Cos(phi), 14, 32, 0.05f)), shell, new Vector3(0f, 0.002f, -0.004f));
                    Part(h, "Halo", Ring(0.12f, 0.132f, 0.0f, 0.03f, 0.008f, 0f, -1.3f, 1.3f), Glow(trim), new Vector3(0f, 0f, -0.004f));
                    Part(h, "Crest", Tube("cyber_crest", Arc(new Vector3(0.115f, 0.135f, 0.125f), new Vector3(0f, 0.002f, -0.004f), -70f, 55f, 0.004f), 0.01f, 0.007f, 0.7f, Vector3.up), Fab(F.Metal, second));
                    Part(h, "CrestGlow", Tube("cyber_crest_glow", Arc(new Vector3(0.115f, 0.135f, 0.125f), new Vector3(0f, 0.002f, -0.004f), -60f, 45f, 0.011f), 0.0025f, 0.0025f), Glow(trim));
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        Part(h, "EarPod", Ell(new Vector3(0.022f, 0.042f, 0.04f), 10, 16), Fab(F.Metal, second), new Vector3(sx * 0.112f, 0.0f, -0.005f));
                        Part(h, "EarGlow", Ring(0.026f, 0.026f, -0.003f, 0.003f, 0.006f), Glow(trim), new Vector3(sx * 0.134f, 0.0f, -0.005f), Quaternion.Euler(0f, 0f, 90f));
                    }
                    break;
                }
                case W.Head.Laurel:
                {
                    var gold = Fab(F.Gold, main);
                    Part(h, "LaurelBand", Ring(0.1f, 0.11f, 0.045f, 0.056f, 0.006f), gold, new Vector3(0f, 0f, -0.004f));
                    for (int i = 0; i < 18; i++)
                    {
                        float side = i < 9 ? -1f : 1f;
                        int k = i % 9;
                        float phi = side * Mathf.Lerp(0.28f, 2.65f, k / 8f);
                        Vector3 p = new Vector3(Mathf.Sin(phi) * 0.105f, 0.058f + Mathf.Sin(k * 0.9f) * 0.006f, Mathf.Cos(phi) * 0.115f - 0.004f);
                        Part(h, "Leaf", Ell(new Vector3(0.007f, 0.022f, 0.004f), 6, 10), gold, p, Quaternion.Euler(0f, phi * Mathf.Rad2Deg, side * 55f));
                    }
                    Part(h, "Gem", Ell(new Vector3(0.012f, 0.014f, 0.008f), 8, 12), Glow(trim), new Vector3(0f, 0.056f, 0.116f));
                    break;
                }
            }
        }

        private static void Eyewear(CoachRig rig, CoachOutfit o, CoachItem it)
        {
            if (it == null || it.style == W.Eyes.None) return;
            var h = rig.head;
            switch (it.style)
            {
                case W.Eyes.Specs:
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        var q = Quaternion.Euler(0f, sx * 14f, 0f);
                        Part(h, "Lens", Ell(new Vector3(0.022f, 0.015f, 0.003f), 8, 16), Fab(F.Lens, it.main), new Vector3(sx * 0.034f, 0.016f, 0.098f), q);
                        Part(h, "Rim", Ring(0.023f, 0.016f, -0.0025f, 0.0025f, 0.003f), Fab(F.Plastic, it.second), new Vector3(sx * 0.034f, 0.016f, 0.098f), q * Quaternion.Euler(90f, 0f, 0f));
                        Part(h, "BrowBar", Box(new Vector3(0.046f, 0.006f, 0.006f), 0.002f), Fab(F.Plastic, it.trim), new Vector3(sx * 0.034f, 0.032f, 0.097f), q);
                    }
                    Part(h, "Bridge", Box(new Vector3(0.022f, 0.004f, 0.004f), 0.0015f), Fab(F.Plastic, it.second), new Vector3(0f, 0.024f, 0.103f));
                    foreach (float sx in new[] { -1f, 1f })
                        Part(h, "Temple", Tube($"spec_temple_{sx}", new[] { new Vector3(sx * 0.066f, 0.03f, 0.074f), new Vector3(sx * 0.099f, 0.03f, 0.04f), new Vector3(sx * 0.102f, 0.024f, -0.02f) }, 0.0028f, 0.0028f), Fab(F.Plastic, it.trim));
                    break;
                case W.Eyes.Aviators:
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        Part(h, "Lens", Ell(new Vector3(0.022f, 0.018f, 0.004f), 8, 16), Fab(F.Lens, it.main), new Vector3(sx * 0.034f, 0.012f, 0.097f), Quaternion.Euler(0f, sx * 12f, sx * 8f));
                        Part(h, "Rim", Ring(0.023f, 0.019f, -0.002f, 0.002f, 0.002f), Fab(F.Gold, it.second), new Vector3(sx * 0.034f, 0.012f, 0.097f), Quaternion.Euler(90f, sx * 12f, sx * 8f));
                        Part(h, "Temple", Tube($"avi_temple_{sx}", new[] { new Vector3(sx * 0.056f, 0.02f, 0.092f), new Vector3(sx * 0.099f, 0.024f, 0.04f), new Vector3(sx * 0.102f, 0.02f, -0.02f) }, 0.0016f, 0.0016f), Fab(F.Gold, it.second));
                    }
                    Part(h, "Bridge", Box(new Vector3(0.024f, 0.003f, 0.003f), 0.001f), Fab(F.Gold, it.second), new Vector3(0f, 0.027f, 0.1f));
                    break;
                case W.Eyes.Goggles:
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        Part(h, "Cup", CoachMesh.Cached("gogglecup", () => CoachMesh.Loft(new List<CoachMesh.Ring>
                        {
                            new CoachMesh.Ring(new Vector3(0f, 0f, 0f), 0.024f, 0.024f), new CoachMesh.Ring(new Vector3(0f, 0f, 0.022f), 0.022f, 0.022f),
                            new CoachMesh.Ring(new Vector3(0f, 0f, 0.026f), 0.019f, 0.019f),
                        }, 18, true, false, true)), Fab(F.Copper, it.main), new Vector3(sx * 0.036f, 0.018f, 0.076f), Quaternion.Euler(0f, sx * 14f, 0f));
                        Part(h, "GLens", Ell(new Vector3(0.018f, 0.018f, 0.003f), 8, 16), Glow(it.trim), new Vector3(sx * 0.0423f, 0.018f, 0.102f), Quaternion.Euler(0f, sx * 14f, 0f));
                    }
                    Part(h, "Strap", Ring(0.104f, 0.112f, 0.006f, 0.028f, 0.005f), Fab(F.Leather, it.second), new Vector3(0f, 0f, -0.004f));
                    break;
                case W.Eyes.ARVisor:
                    Part(h, "Visor", Ring(0.104f, 0.112f, -0.002f, 0.04f, 0.007f, 0f, -1.25f, 1.25f), Glow(it.trim));
                    Part(h, "VisorFrame", Ring(0.105f, 0.113f, 0.038f, 0.048f, 0.009f, 0f, -1.3f, 1.3f), Fab(F.Metal, it.second));
                    break;
                case W.Eyes.CyberEye:
                    Part(h, "Housing", CoachMesh.Cached("cyb_house", () => CoachMesh.Loft(new List<CoachMesh.Ring>
                    {
                        new CoachMesh.Ring(new Vector3(0f, 0f, 0f), 0.024f, 0.022f), new CoachMesh.Ring(new Vector3(0f, 0f, 0.016f), 0.022f, 0.02f),
                        new CoachMesh.Ring(new Vector3(0f, 0f, 0.02f), 0.017f, 0.016f),
                    }, 18, true, false, true)), Fab(F.Chrome, it.main), new Vector3(0.034f, 0.018f, 0.076f), Quaternion.Euler(0f, 12f, 0f));
                    Part(h, "Optic", Ell(new Vector3(0.012f, 0.012f, 0.004f), 8, 16), Glow(it.trim), new Vector3(0.038f, 0.018f, 0.098f), Quaternion.Euler(0f, 12f, 0f));
                    Part(h, "Implant", Tube("cyb_wire", new[] { new Vector3(0.055f, 0.03f, 0.08f), new Vector3(0.085f, 0.04f, 0.04f), new Vector3(0.095f, 0.02f, -0.02f) }, 0.004f, 0.004f), Fab(F.Metal, it.second));
                    break;
            }
        }

        private static void GearKit(CoachRig rig, CoachOutfit o, CoachItem it)
        {
            if (it == null || it.style == W.Gear.None) return;
            int topStyle = o[CoachSlot.Top] != null ? o[CoachSlot.Top].style : W.Top.Tee;
            var outer = o[CoachSlot.Outer];
            float g = TopG(topStyle) + (outer != null && outer.style != W.Outer.None && outer.style != W.Outer.Harness ? 0.03f : 0.004f);
            float fz(float y, float x = 0f) => FrontZ(TorsoLongK, y, x, g, TorsoN);
            switch (it.style)
            {
                case W.Gear.Clipboard:
                {
                    var board = J(rig.handR, "Clipboard", new Vector3(-0.014f, -0.035f, 0.04f));
                    board.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    Part(board, "Board", Box(new Vector3(0.21f, 0.29f, 0.01f), 0.004f), Fab(F.Leather, it.main), new Vector3(0f, -0.05f, 0f));
                    Part(board, "Paper", Box(new Vector3(0.18f, 0.24f, 0.003f), 0.001f), Fab(F.Cotton, it.second), new Vector3(0f, -0.06f, 0.0065f));
                    for (int l = 0; l < 7; l++)
                        Part(board, "Line", Box(new Vector3(0.14f, 0.004f, 0.001f), 0.0004f), Fab(F.Cotton, P.WardrobeCharcoal), new Vector3(-0.01f, 0.02f - l * 0.028f, 0.0085f));
                    Part(board, "Clip", Box(new Vector3(0.07f, 0.03f, 0.016f), 0.004f), Fab(F.Chrome, it.trim), new Vector3(0f, 0.085f, 0.008f));
                    break;
                }
                case W.Gear.Headset:
                {
                    var h = rig.head;
                    Part(h, "HeadBand", Tube("hs_band", new[] { new Vector3(-0.108f, 0.0f, 0f), new Vector3(-0.098f, 0.09f, 0f), new Vector3(0f, 0.142f, 0f), new Vector3(0.098f, 0.09f, 0f), new Vector3(0.108f, 0.0f, 0f) }, 0.007f, 0.007f, 0.5f), Fab(F.Plastic, it.main));
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        Part(h, "EarCup", Ell(new Vector3(0.022f, 0.04f, 0.036f), 10, 16), Fab(F.Plastic, it.second), new Vector3(sx * 0.104f, 0.0f, 0f));
                        Part(h, "CupRing", Ring(0.026f, 0.026f, -0.003f, 0.003f, 0.005f), Glow(it.trim), new Vector3(sx * 0.124f, 0.0f, 0f), Quaternion.Euler(0f, 0f, 90f));
                    }
                    Part(h, "Boom", Tube("hs_boom", new[] { new Vector3(-0.112f, -0.01f, 0.01f), new Vector3(-0.09f, -0.045f, 0.07f), new Vector3(-0.035f, -0.062f, 0.1f) }, 0.004f, 0.004f), Fab(F.Plastic, it.main));
                    Part(h, "Mic", Ell(new Vector3(0.009f, 0.007f, 0.012f), 8, 12), Glow(it.trim), new Vector3(-0.03f, -0.062f, 0.104f));
                    break;
                }
                case W.Gear.Stopwatch:
                {
                    var cord = new[]
                    {
                        new Vector3(-0.065f, 0.585f, 0.01f), new Vector3(-0.085f, 0.5f, fz(0.5f, 0.085f)), new Vector3(-0.035f, 0.36f, fz(0.36f, 0.035f) + 0.004f),
                        new Vector3(0f, 0.33f, fz(0.33f) + 0.006f), new Vector3(0.035f, 0.36f, fz(0.36f, 0.035f) + 0.004f), new Vector3(0.085f, 0.5f, fz(0.5f, 0.085f)), new Vector3(0.065f, 0.585f, 0.01f),
                    };
                    Part(rig.spine, "Lanyard", Tube("sw_cord_" + g.ToString("0.000"), cord, 0.006f, 0.006f, 0.3f, Vector3.forward), Fab(F.Nylon, it.trim));
                    var watch = J(rig.spine, "Stopwatch", new Vector3(0f, 0.3f, fz(0.3f) + 0.014f));
                    Part(watch, "Case", CoachMesh.Cached("sw_case", () => CoachMesh.Loft(new List<CoachMesh.Ring>
                    {
                        new CoachMesh.Ring(new Vector3(0f, 0f, -0.007f), 0.028f, 0.028f), new CoachMesh.Ring(new Vector3(0f, 0f, 0.0f), 0.031f, 0.031f), new CoachMesh.Ring(new Vector3(0f, 0f, 0.007f), 0.028f, 0.028f),
                    }, 24, true, true, true)), Fab(F.Chrome, it.main));
                    Part(watch, "Face", Ell(new Vector3(0.024f, 0.024f, 0.002f), 6, 20), Fab(F.Plastic, P.WardrobeWhite), new Vector3(0f, 0f, 0.0075f));
                    Part(watch, "Hand", Box(new Vector3(0.002f, 0.018f, 0.001f), 0.0005f), Fab(F.Plastic, it.trim), new Vector3(0.004f, 0.007f, 0.0098f), Quaternion.Euler(0f, 0f, -30f));
                    Part(watch, "Crown", Box(new Vector3(0.012f, 0.012f, 0.01f), 0.002f), Fab(F.Plastic, it.trim), new Vector3(0f, 0.036f, 0f));
                    break;
                }
                case W.Gear.Chain:
                {
                    var gold = Fab(F.Gold, it.main);
                    var path = new List<Vector3>();
                    for (int i = 0; i <= 30; i++)
                    {
                        float a = Mathf.Lerp(-1f, 1f, i / 30f);
                        float y = 0.575f - (1f - a * a) * 0.22f;
                        float x = a * 0.085f;
                        float z = Mathf.Lerp(0.03f, fz(y, x) + 0.006f, Mathf.Clamp01((0.575f - y) / 0.05f));
                        path.Add(new Vector3(x, y, z));
                    }
                    for (int i = 0; i < path.Count - 1; i++)
                    {
                        Vector3 d = path[i + 1] - path[i];
                        Part(rig.spine, "Link", Ell(new Vector3(0.007f, 0.0035f, 0.0045f), 6, 10), gold, (path[i] + path[i + 1]) * 0.5f,
                            Quaternion.LookRotation(Vector3.forward, d.normalized) * Quaternion.Euler(0f, i % 2 == 0 ? 0f : 90f, 0f) * Quaternion.Euler(0f, 0f, 90f));
                    }
                    var pend = J(rig.spine, "Pendant", new Vector3(0f, 0.34f, fz(0.34f) + 0.012f));
                    Part(pend, "Plate", Box(new Vector3(0.05f, 0.06f, 0.01f), 0.006f), gold);
                    Part(pend, "Stone", Ell(new Vector3(0.012f, 0.014f, 0.006f), 8, 12), Glow(it.trim), new Vector3(0f, 0f, 0.007f));
                    break;
                }
                case W.Gear.TitleBelt:
                {
                    var strap = Fab(F.Leather, it.second);
                    var path = new[]
                    {
                        new Vector3(0.17f, 0.44f, BackZ(TorsoLongK, 0.44f, 0.17f, g, TorsoN) - 0.01f), new Vector3(0.16f, 0.585f, 0.0f), new Vector3(0.11f, 0.5f, fz(0.5f, 0.11f) + 0.01f),
                        new Vector3(0.0f, 0.3f, fz(0.3f) + 0.014f), new Vector3(-0.12f, 0.1f, fz(0.1f, 0.12f) + 0.01f), new Vector3(-0.19f, 0.0f, 0.04f),
                    };
                    Part(rig.spine, "Strap", Tube("belt_strap_" + g.ToString("0.000"), path, 0.03f, 0.03f, 0.2f, Vector3.back), strap);
                    var plate = J(rig.spine, "TitlePlate", new Vector3(0.0f, 0.3f, fz(0.3f) + 0.03f));
                    plate.localRotation = Quaternion.Euler(0f, 0f, -44f);
                    var gold = Fab(F.Gold, it.main);
                    Part(plate, "Plate", CoachMesh.Cached("titleplate", () => CoachMesh.Loft(new List<CoachMesh.Ring>
                    {
                        new CoachMesh.Ring(new Vector3(0f, 0f, -0.008f), 0.1f, 0.085f, 3f), new CoachMesh.Ring(new Vector3(0f, 0f, 0.004f), 0.104f, 0.088f, 3f),
                        new CoachMesh.Ring(new Vector3(0f, 0f, 0.012f), 0.09f, 0.075f, 3f),
                    }, 28, true, true, true)), gold);
                    Part(plate, "Globe", Ell(new Vector3(0.045f, 0.045f, 0.012f), 10, 20), gold, new Vector3(0f, 0.005f, 0.014f));
                    Part(plate, "Gem", Ell(new Vector3(0.014f, 0.014f, 0.007f), 8, 12), Glow(it.trim), new Vector3(0f, 0.005f, 0.028f));
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        Part(plate, "SidePlate", Box(new Vector3(0.045f, 0.06f, 0.012f), 0.008f), gold, new Vector3(sx * 0.15f, 0f, 0f));
                        Part(plate, "SideGem", Ell(new Vector3(0.008f, 0.008f, 0.004f), 6, 10), Glow(it.trim), new Vector3(sx * 0.15f, 0f, 0.008f));
                    }
                    break;
                }
                case W.Gear.Drone:
                {
                    var orbit = J(rig.hips, "DroneOrbit", new Vector3(0f, 0.85f, 0f));
                    var drone = J(orbit, "Drone", new Vector3(0.42f, 0f, 0.1f));
                    var body = Fab(F.Metal, it.main);
                    Part(drone, "Body", Ell(new Vector3(0.05f, 0.022f, 0.05f), 10, 18), body);
                    Part(drone, "Eye", Ell(new Vector3(0.014f, 0.014f, 0.008f), 8, 12), Glow(it.trim), new Vector3(0f, -0.004f, 0.048f));
                    var rotors = new List<Transform>();
                    for (int i = 0; i < 4; i++)
                    {
                        float a = (i + 0.5f) * Mathf.PI * 0.5f;
                        Vector3 arm = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.07f;
                        Part(drone, "Arm", Box(new Vector3(0.012f, 0.008f, 0.06f), 0.003f), body, arm * 0.55f, Quaternion.LookRotation(arm));
                        var rotor = J(drone, "Rotor", arm + Vector3.up * 0.014f);
                        Part(rotor, "Disc", Ring(0.03f, 0.03f, -0.0015f, 0.0015f, 0.004f), Glow(it.trim));
                        Part(rotor, "Blade", Box(new Vector3(0.056f, 0.002f, 0.008f), 0.001f), Fab(F.Plastic, it.second));
                        rotors.Add(rotor);
                    }
                    var anim = orbit.gameObject.AddComponent<CoachDroneOrbit>();
                    anim.drone = drone;
                    anim.rotors = rotors.ToArray();
                    break;
                }
            }
        }

        private static void Tablet(CoachRig rig)
        {
            rig.tablet = J(rig.elL, "Tablet", new Vector3(0.02f, -0.3f, 0.06f));
            Part(rig.tablet, "Body", Box(new Vector3(0.24f, 0.012f, 0.17f), 0.006f), Fab(F.Metal, P.SteelBlack));
            Part(rig.tablet, "Screen", Box(new Vector3(0.21f, 0.003f, 0.14f), 0.001f), Glow(P.CoachTablet), new Vector3(0f, 0.007f, 0f));
        }

        private static void Aura(Transform hips, Color c)
        {
            var mat = CoachMats.Spark();
            if (mat == null) return;
            var go = new GameObject("LegendaryAura");
            go.transform.SetParent(hips, false);
            go.transform.localPosition = new Vector3(0f, -0.9f, 0f);
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);   // cone emits up
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.035f);
            main.startColor = c;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 90;
            main.useUnscaledTime = true;
            var em = ps.emission;
            em.rateOverTime = 24f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 4f;
            shape.radius = 0.34f;
            shape.radiusThickness = 0.15f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(P.StageWhite, 0f), new GradientColorKey(c, 0.35f), new GradientColorKey(c, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.2f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.2f;
            noise.frequency = 0.8f;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            ps.Play();
        }
    }

    /// <summary>Destroys a coach's merged mesh with its renderer (the figure is rebuilt on every try-on).</summary>
    public sealed class CoachMeshOwner : MonoBehaviour
    {
        public Mesh mesh;
        private void OnDestroy() { if (mesh != null) Destroy(mesh); }
    }

    /// <summary>The legendary spotter drone: orbits the coach, bobs, tilts into the turn, rotors spin.</summary>
    public sealed class CoachDroneOrbit : MonoBehaviour
    {
        public Transform drone;
        public Transform[] rotors;
        private float _a;

        private void Update()
        {
            float dt = Time.unscaledDeltaTime, t = Time.unscaledTime;
            _a += dt * 38f;
            transform.localRotation = Quaternion.Euler(0f, _a, 0f);
            if (drone != null)
            {
                drone.localPosition = new Vector3(0.42f, Mathf.Sin(t * 1.7f) * 0.05f, 0.1f);
                drone.localRotation = Quaternion.Euler(Mathf.Sin(t * 1.3f) * 4f, 0f, 14f);
            }
            if (rotors != null) foreach (var r in rotors) if (r != null) r.localRotation = Quaternion.Euler(0f, (t * 2400f) % 360f, 0f);
        }
    }
}
