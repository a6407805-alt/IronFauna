using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using IronFauna.Core;

namespace IronFauna.Clamshell
{
    /// <summary>
    /// The hit and status particles of the armor-set fight effects (owner 2026-11-29: "different effects for each
    /// part with particle effects"); the always-on particles on the armor itself are ClamshellPartVfx.
    /// Everything is built in code; nothing to wire in the Inspector.
    ///  - <see cref="Burst"/>: a one-shot effect at a hit point (pooled world-space systems, one per look).
    ///  - <see cref="AttachStatus"/>: a looping effect on a robot for a few seconds (burning, frost, corrosion, shock).
    /// </summary>
    public static class MechSetEffects
    {
        public const string Prefix = "SetFX_";

        private struct Spec
        {
            public bool additive, stretch, world;
            public Color a, b;
            public float lifeMin, lifeMax, speedMin, speedMax, sizeMin, sizeMax, gravity, rate, perMetre, noise;
            public Vector3 dir;          // local push direction (z = outward from the plate)
            public bool grow;            // size grows over life (smoke) instead of shrinking (sparks)
            public int burst;            // particles per strike burst
        }

        private static Spec S(bool add, Color a, Color b, float life0, float life1, float sp0, float sp1, float sz0, float sz1,
            float grav, float rate, Vector3 dir, bool stretch = false, bool grow = false, float noise = 0f, float perMetre = 0f, int burst = 24, bool world = true)
            => new Spec
            {
                additive = add, a = a, b = b, lifeMin = life0, lifeMax = life1, speedMin = sp0, speedMax = sp1, sizeMin = sz0, sizeMax = sz1,
                gravity = grav, rate = rate, dir = dir, stretch = stretch, grow = grow, noise = noise, perMetre = perMetre, burst = burst, world = world,
            };

        private static Spec Get(SetFx fx)
        {
            switch (fx)
            {
                case SetFx.Glint: return S(true, IronFaunaPalette.OffWhitePanel, IronFaunaPalette.OffWhitePanel, 0.15f, 0.3f, 0f, 0.1f, 0.05f, 0.12f, 0f, 1.2f, Vector3.forward, burst: 14);
                case SetFx.Smoke: return S(false, IronFaunaPalette.SteelDark, IronFaunaPalette.GunmetalFrame, 1.2f, 2.2f, 0.3f, 0.8f, 0.12f, 0.3f, -0.08f, 3f, Vector3.forward + Vector3.up, grow: true, noise: 0.3f, burst: 18);
                case SetFx.Steam: return S(false, IronFaunaPalette.OffWhitePanel, IronFaunaPalette.GlacierSnow, 0.7f, 1.3f, 0.8f, 1.6f, 0.1f, 0.22f, -0.15f, 5f, Vector3.forward + Vector3.up * 0.6f, grow: true, noise: 0.4f, burst: 20);
                case SetFx.Sparks: return S(true, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.HazardYellow, 0.15f, 0.4f, 2f, 6f, 0.02f, 0.05f, 1.6f, 2.5f, Vector3.forward, stretch: true, burst: 40);
                case SetFx.Flame: return S(true, IronFaunaPalette.HazardYellow, IronFaunaPalette.PlasmaFlame, 0.18f, 0.35f, 1.5f, 3f, 0.08f, 0.2f, -0.4f, 22f, Vector3.forward, noise: 0.5f, perMetre: 6f, burst: 36);
                case SetFx.Arcs: return S(true, IronFaunaPalette.CyanEnergy, IronFaunaPalette.OffWhitePanel, 0.05f, 0.12f, 2f, 5f, 0.015f, 0.04f, 0f, 10f, Vector3.forward, stretch: true, noise: 2f, burst: 30);
                case SetFx.Embers: return S(true, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.OrangeJointCore, 0.8f, 1.6f, 0.3f, 0.9f, 0.025f, 0.05f, -0.35f, 6f, Vector3.up, noise: 0.6f, burst: 30);
                case SetFx.Wind: return S(true, IronFaunaPalette.OffWhitePanel, IronFaunaPalette.SkyHaze, 0.25f, 0.45f, 0f, 0.2f, 0.03f, 0.06f, 0f, 0f, Vector3.zero, stretch: true, perMetre: 8f, burst: 24);
                case SetFx.Dust: return S(false, IronFaunaPalette.MesaDust, IronFaunaPalette.SteelDark, 0.6f, 1.1f, 0.05f, 0.3f, 0.03f, 0.08f, 0.6f, 2.5f, Vector3.down, burst: 30);
                case SetFx.Motes: return S(true, IronFaunaPalette.AcidVenom, IronFaunaPalette.CyanEnergy, 1.0f, 1.8f, 0.05f, 0.2f, 0.02f, 0.05f, -0.05f, 3f, Vector3.forward, noise: 0.4f, burst: 20);
                case SetFx.Frost: return S(false, IronFaunaPalette.GlacierSnow, IronFaunaPalette.FrostCrystal, 0.8f, 1.4f, 0.1f, 0.4f, 0.08f, 0.2f, 0.25f, 5f, Vector3.down + Vector3.forward * 0.3f, grow: true, noise: 0.2f, burst: 34);
                case SetFx.Toxic: return S(false, IronFaunaPalette.AcidVenom, IronFaunaPalette.SteelDark, 0.6f, 1.2f, 0.1f, 0.4f, 0.04f, 0.12f, 0.5f, 4f, Vector3.down, grow: true, noise: 0.2f, burst: 30);
                case SetFx.Beacon: return S(true, IronFaunaPalette.HazardYellow, IronFaunaPalette.OrangeJointCore, 0.12f, 0.18f, 0f, 0f, 0.3f, 0.45f, 0f, 1.6f, Vector3.zero, world: false, burst: 10);
                case SetFx.Shadow: return S(false, IronFaunaPalette.SteelDark, IronFaunaPalette.ShadowSlate, 0.8f, 1.6f, 0.05f, 0.25f, 0.1f, 0.22f, -0.03f, 4f, Vector3.zero, grow: true, noise: 0.3f, perMetre: 3f, burst: 24);
                case SetFx.Petals: return S(true, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.OrangeJointCore, 1.2f, 2.2f, 0.1f, 0.4f, 0.03f, 0.06f, 0.08f, 2.5f, Vector3.back + Vector3.up * 0.3f, noise: 0.8f, burst: 28);
                case SetFx.Lightning: return S(true, IronFaunaPalette.OffWhitePanel, IronFaunaPalette.CyanEnergy, 0.06f, 0.14f, 6f, 14f, 0.02f, 0.05f, 0f, 0f, Vector3.forward, stretch: true, noise: 3f, burst: 46);
                case SetFx.Nanite: return S(true, IronFaunaPalette.WireframeHolo, IronFaunaPalette.CyanEnergy, 0.7f, 1.3f, 0.1f, 0.3f, 0.015f, 0.035f, -0.1f, 6f, Vector3.forward, noise: 1.2f, burst: 26);
                case SetFx.Magnet: return S(true, IronFaunaPalette.VoidEnergy, IronFaunaPalette.CyanEnergy, 0.5f, 0.9f, -0.6f, -0.2f, 0.02f, 0.05f, 0f, 6f, Vector3.forward, noise: 0.6f, burst: 30);
                case SetFx.Explosion: return S(true, IronFaunaPalette.HazardYellow, IronFaunaPalette.PlasmaFlame, 0.15f, 0.35f, 2f, 6f, 0.15f, 0.35f, -0.2f, 0f, Vector3.forward, grow: true, burst: 30);
                case SetFx.Shockwave: return S(false, IronFaunaPalette.MesaDust, IronFaunaPalette.SteelDark, 0.4f, 0.7f, 4f, 7f, 0.15f, 0.3f, 0.2f, 0f, Vector3.zero, grow: true, burst: 36);
                case SetFx.HexRing: return S(true, IronFaunaPalette.CyanEnergy, IronFaunaPalette.OffWhitePanel, 0.15f, 0.3f, 3f, 5f, 0.04f, 0.08f, 0f, 0f, Vector3.zero, stretch: true, burst: 36);
                default: return S(true, IronFaunaPalette.OffWhitePanel, IronFaunaPalette.OffWhitePanel, 0.1f, 0.2f, 0f, 0f, 0.05f, 0.1f, 0f, 0f, Vector3.zero, burst: 0);
            }
        }

        // ------------------------------------------------------------------ materials
        private static Texture2D _dot;
        private static Shader _shader;
        private static bool _triedShader;
        private static readonly Dictionary<bool, Material> _mats = new Dictionary<bool, Material>();

        private static Texture2D Dot
        {
            get
            {
                if (_dot != null) return _dot;
                const int N = 64;
                _dot = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "IF_FxDot", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
                var px = new Color32[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp01(1f - d);
                        a = a * a * (3f - 2f * a);
                        px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                    }
                _dot.SetPixels32(px);
                _dot.Apply(false, true);
                return _dot;
            }
        }

        private static Material Mat(bool additive)
        {
            if (_mats.TryGetValue(additive, out var m) && m != null) return m;
            if (!_triedShader)
            {
                _triedShader = true;
                _shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            }
            if (_shader == null)
            {
                m = IronFaunaMaterials.Get(IronFaunaPalette.OffWhitePanel, true);
                _mats[additive] = m;
                return m;
            }
            m = new Material(_shader) { name = additive ? "IF_SetFxAdd" : "IF_SetFxAlpha", hideFlags = HideFlags.DontSave };
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (additive) m.EnableKeyword("_BLENDMODE_ADD");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetTexture("_BaseMap", Dot);
            m.mainTexture = Dot;
            _mats[additive] = m;
            return m;
        }

        private static void Configure(ParticleSystem ps, Spec s, bool looping, Vector3 boxSize)
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = looping;
            main.playOnAwake = looping;
            main.duration = looping ? 1f : 0.5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(s.lifeMin, s.lifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(s.speedMin, s.speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(s.sizeMin, s.sizeMax);
            main.startColor = new ParticleSystem.MinMaxGradient(s.a, s.b);
            main.gravityModifier = s.gravity;
            main.simulationSpace = s.world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.maxParticles = looping ? 40 : 300;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;

            var em = ps.emission;
            em.rateOverTime = looping ? s.rate : 0f;
            em.rateOverDistance = looping ? s.perMetre : 0f;

            var shape = ps.shape;
            if (looping)
            {
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = boxSize;
            }
            else
            {
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = 0.12f;
            }

            if (looping)
            {
                // ambient: drift out of the plate (local +Z = outward, the emitter is turned to face out);
                // rising / falling comes from gravity, so it reads right on arms and legs at any angle
                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.Local;
                float outward = s.dir.z * (s.speedMin + s.speedMax) * 0.5f;
                vel.x = new ParticleSystem.MinMaxCurve(0f);
                vel.y = new ParticleSystem.MinMaxCurve(0f);
                vel.z = new ParticleSystem.MinMaxCurve(outward);
                main.startSpeed = 0f;
            }

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(s.a, 0f), new GradientColorKey(s.b, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(s.additive ? 1f : 0.55f, 0.12f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, s.grow ? AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f) : AnimationCurve.Linear(0f, 1f, 1f, 0.1f));

            var noise = ps.noise;
            noise.enabled = s.noise > 0f;
            if (s.noise > 0f)
            {
                noise.strength = s.noise;
                noise.frequency = 1.2f;
                noise.scrollSpeed = 0.6f;
                noise.quality = ParticleSystemNoiseQuality.Low;
            }

            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Mat(s.additive);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (s.stretch)
            {
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = 0.05f;
                r.lengthScale = 2.5f;
            }
            else r.renderMode = ParticleSystemRenderMode.Billboard;
            if (looping) ps.Play();
        }

        // ------------------------------------------------------------------ bursts (hits)
        private static readonly Dictionary<SetFx, ParticleSystem> _pool = new Dictionary<SetFx, ParticleSystem>();

        /// <summary>One-shot burst at a hit point; dir = the blow's direction.</summary>
        public static void Burst(SetFx fx, Vector3 at, Vector3 dir, float intensity = 1f)
        {
            if (fx == SetFx.None || !Application.isPlaying) return;
            if (!_pool.TryGetValue(fx, out var ps) || ps == null)
            {
                var go = new GameObject("SetFxPool_" + fx) { hideFlags = HideFlags.DontSave };
                Object.DontDestroyOnLoad(go);
                ps = go.AddComponent<ParticleSystem>();
                Configure(ps, Get(fx), false, Vector3.one);
                _pool[fx] = ps;
            }
            var s = Get(fx);
            int count = Mathf.RoundToInt(s.burst * Mathf.Clamp(intensity, 0.3f, 1.6f));
            if (count <= 0) return;
            Vector3 d = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.up;
            for (int i = 0; i < count; i++)
            {
                Vector3 v;
                if (fx == SetFx.Shockwave || fx == SetFx.HexRing)
                {
                    float a = i / (float)count * Mathf.PI * 2f;
                    v = new Vector3(Mathf.Cos(a), 0.05f, Mathf.Sin(a)) * Random.Range(s.speedMin, s.speedMax);
                }
                else
                {
                    v = (d * 0.6f + Random.insideUnitSphere).normalized * Random.Range(s.speedMin, s.speedMax);
                    if (fx == SetFx.Magnet) v = -v * 0.5f;
                }
                var ep = new ParticleSystem.EmitParams
                {
                    position = at + Random.insideUnitSphere * 0.12f,
                    velocity = v,
                    startLifetime = Random.Range(s.lifeMin, s.lifeMax),
                    startSize = Random.Range(s.sizeMin, s.sizeMax) * (fx == SetFx.Explosion || fx == SetFx.Shockwave ? 1.8f : 1.3f),
                    startColor = Color.Lerp(s.a, s.b, Random.value),
                };
                ps.Emit(ep, 1);
            }
        }

        // ------------------------------------------------------------------ statuses (burning, frost, corrosion, shock)
        /// <summary>A looping effect on a robot part for <paramref name="seconds"/>; refreshes an existing one.</summary>
        public static void AttachStatus(Transform target, SetFx fx, float seconds)
        {
            if (target == null || fx == SetFx.None || !Application.isPlaying) return;
            string name = Prefix + "Status_" + fx;
            var existing = target.Find(name);
            if (existing != null)
            {
                var timer = existing.GetComponent<SetFxTimer>();
                if (timer != null) timer.Extend(seconds);
                return;
            }
            var go = new GameObject(name);
            go.transform.SetParent(target, false);
            var ps = go.AddComponent<ParticleSystem>();
            var spec = Get(fx);
            spec.rate = Mathf.Max(spec.rate * 3f, 18f);
            spec.perMetre = 0f;
            Configure(ps, spec, true, new Vector3(0.6f, 0.8f, 0.5f));
            go.AddComponent<SetFxTimer>().Extend(seconds);
        }
    }

    /// <summary>Stops a status effect after its time is up and removes it once the last particles fade.</summary>
    public sealed class SetFxTimer : MonoBehaviour
    {
        private float _left;
        private bool _stopping;

        public void Extend(float seconds)
        {
            _left = Mathf.Max(_left, seconds);
            if (_stopping)
            {
                _stopping = false;
                var ps = GetComponent<ParticleSystem>();
                if (ps != null) ps.Play();
            }
        }

        private void Update()
        {
            _left -= Time.deltaTime;
            if (_left > 0f || _stopping) return;
            _stopping = true;
            var ps = GetComponent<ParticleSystem>();
            if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Destroy(gameObject, 2.5f);
        }
    }
}
