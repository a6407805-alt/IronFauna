using System.Collections.Generic;
using UnityEngine;

namespace IronFauna.Brawl
{
    /// <summary>
    /// Small ambient animators for the venues (owner 2026-11-29). All visual only, no physics, parented to the arena so
    /// they die with it. Built in code by BrawlStageLook.Venues; nothing to set up in the Inspector.
    /// </summary>
    public static class VenueMotion
    {
        private static Mesh _sphere, _cube, _capsule, _cylinder;

        /// <summary>Unity's built-in primitive meshes, grabbed once (no colliders, no per-object mesh copies).</summary>
        public static Mesh Primitive(PrimitiveType type)
        {
            switch (type)
            {
                case PrimitiveType.Sphere: return _sphere != null ? _sphere : (_sphere = Grab(type));
                case PrimitiveType.Capsule: return _capsule != null ? _capsule : (_capsule = Grab(type));
                case PrimitiveType.Cylinder: return _cylinder != null ? _cylinder : (_cylinder = Grab(type));
                default: return _cube != null ? _cube : (_cube = Grab(PrimitiveType.Cube));
            }
        }

        private static Mesh Grab(PrimitiveType type)
        {
            var go = GameObject.CreatePrimitive(type);
            var m = go.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(go);
            return m;
        }

        /// <summary>A visual-only piece: shared primitive mesh + cached palette material, no collider.</summary>
        public static Transform Piece(Transform parent, string name, PrimitiveType type, Vector3 localPos, Vector3 scale, Color col, bool glow = false, Quaternion? rot = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = Primitive(type);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = IronFauna.Core.IronFaunaMaterials.Get(col, glow);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        /// <summary>Big hit / knockout: the venue crowds go wild.</summary>
        public static void CrowdHype(float amount) => CrowdAnimator.Hype(amount);
    }

    /// <summary>Fish, sharks and rays circling inside the aquarium's big tank (a bobbing orbit around the centre).</summary>
    public sealed class SwimOrbit : MonoBehaviour
    {
        public float radius = 40f, speed = 0.15f, height, bob = 0.6f, phase;
        public float wiggle = 8f;   // tail-wag degrees
        private float _a;

        private void Start() => _a = phase;

        private void Update()
        {
            _a += speed * Time.deltaTime;
            float y = height + Mathf.Sin(_a * 3.1f + phase) * bob;
            transform.localPosition = new Vector3(Mathf.Cos(_a) * radius, y, Mathf.Sin(_a) * radius);
            Vector3 tangent = new Vector3(-Mathf.Sin(_a), 0f, Mathf.Cos(_a)) * Mathf.Sign(speed);
            transform.localRotation = Quaternion.LookRotation(tangent) * Quaternion.Euler(0f, Mathf.Sin(Time.time * 6f + phase) * wiggle, 0f);
        }
    }

    /// <summary>Sways a transform back and forth (kelp, hanging bulbs, banners, crane hook).</summary>
    public sealed class Sway : MonoBehaviour
    {
        public Vector3 axis = Vector3.forward;
        public float degrees = 6f, speed = 0.8f, phase;
        private Quaternion _base;

        private void Start() => _base = transform.localRotation;

        private void Update()
        {
            transform.localRotation = _base * Quaternion.AngleAxis(Mathf.Sin(Time.time * speed + phase) * degrees, axis);
        }
    }

    /// <summary>Slow continuous spin (crane jib, turntables, rotating signs).</summary>
    public sealed class Spin : MonoBehaviour
    {
        public float degreesPerSecond = 4f;
        public Vector3 axis = Vector3.up;
        public bool pingPong;
        public float range = 60f;
        private Quaternion _base;
        private float _t;

        private void Start() => _base = transform.localRotation;

        private void Update()
        {
            _t += Time.deltaTime;
            float a = pingPong ? Mathf.Sin(_t * degreesPerSecond * Mathf.Deg2Rad) * range : _t * degreesPerSecond;
            transform.localRotation = _base * Quaternion.AngleAxis(a, axis);
        }
    }

    /// <summary>Blinks a light and its glowing pieces (aviation warning lights, sirens).</summary>
    public sealed class Blink : MonoBehaviour
    {
        public float period = 1.4f, on = 0.35f, phase;
        public Light lightSource;
        public Renderer[] glow;

        private void Update()
        {
            bool lit = Mathf.Repeat(Time.time + phase, period) < on;
            if (lightSource != null) lightSource.enabled = lit;
            if (glow != null) foreach (var r in glow) if (r != null) r.enabled = lit;
        }
    }

    /// <summary>Wobbles a light's intensity and position: underwater caustics, flickering bulbs, braziers.</summary>
    public sealed class LightFlicker : MonoBehaviour
    {
        public float baseIntensity = 4f, amount = 0.35f, speed = 2f, drift;
        private Light _l;
        private Vector3 _p;
        private float _seed;

        private void Start()
        {
            _l = GetComponent<Light>();
            _p = transform.localPosition;
            _seed = Random.value * 100f;
        }

        private void Update()
        {
            if (_l == null) return;
            float n = Mathf.PerlinNoise(_seed, Time.time * speed);
            _l.intensity = baseIntensity * (1f - amount + amount * 2f * n);
            if (drift > 0f)
                transform.localPosition = _p + new Vector3(Mathf.Sin(Time.time * 0.37f + _seed), 0f, Mathf.Cos(Time.time * 0.29f + _seed)) * drift;
        }
    }

    /// <summary>An inflatable tube man: a stack of segments that flail, buckle and spring back up.</summary>
    public sealed class TubeMan : MonoBehaviour
    {
        public Transform[] segments;
        public Transform[] arms;
        private float _seed;

        private void Start() => _seed = Random.value * 50f;

        private void Update()
        {
            float t = Time.time * 2.2f + _seed;
            float buckle = Mathf.Clamp01(Mathf.PerlinNoise(_seed, Time.time * 0.6f) * 2f - 0.7f);   // now and then it folds over
            for (int i = 0; i < segments.Length; i++)
            {
                if (segments[i] == null) continue;
                float bend = Mathf.Sin(t + i * 0.9f) * (8f + i * 4f) + buckle * 35f * (i > 1 ? 1f : 0f);
                segments[i].localRotation = Quaternion.Euler(bend, 0f, Mathf.Cos(t * 0.8f + i) * (6f + i * 3f));
            }
            if (arms == null) return;
            for (int i = 0; i < arms.Length; i++)
                if (arms[i] != null) arms[i].localRotation = Quaternion.Euler(0f, 0f, (i == 0 ? 1f : -1f) * (60f + Mathf.Sin(t * 1.7f + i * 2f) * 50f));
        }
    }

    /// <summary>
    /// Animates a crowd of primitive figures (built by <see cref="BrawlCrowd"/>): bob on their heels, punch the air,
    /// clap, point, jump and wave. Excited levels rise when the fight gets loud (<see cref="Hype"/>).
    /// </summary>
    public sealed class CrowdAnimator : MonoBehaviour
    {
        public enum Gesture { FistPump, Clap, Point, Wave, ShakeFists, Jump }

        public class Figure
        {
            public Transform body, armL, armR;
            public Vector3 basePos;
            public float phase, energy;
            public Gesture gesture;
        }

        public readonly List<Figure> figures = new List<Figure>();
        private static float _hype;

        /// <summary>Call on big hits / knockdowns: the crowds go wild for a few seconds.</summary>
        public static void Hype(float amount) => _hype = Mathf.Clamp(_hype + amount, 0f, 2f);

        private void Update()
        {
            _hype = Mathf.MoveTowards(_hype, 0f, Time.deltaTime * 0.4f);
            float t = Time.time;
            foreach (var f in figures)
            {
                if (f.body == null) continue;
                float e = Mathf.Clamp01(f.energy + _hype * 0.5f);
                float s = t * (2.2f + e * 3f) + f.phase;
                float bob = Mathf.Max(0f, Mathf.Sin(s)) * 0.08f * (0.4f + e);
                if (f.gesture == Gesture.Jump && e > 0.6f) bob += Mathf.Max(0f, Mathf.Sin(s * 0.5f)) * 0.35f * e;
                f.body.localPosition = f.basePos + Vector3.up * bob;
                if (f.armL == null || f.armR == null) continue;
                float l, r;
                switch (f.gesture)
                {
                    case Gesture.FistPump: l = 20f; r = 150f + Mathf.Sin(s * 2f) * 25f * e; break;
                    case Gesture.Clap: l = 75f + Mathf.Sin(s * 4f) * 12f; r = 75f - Mathf.Sin(s * 4f) * 12f; break;
                    case Gesture.Point: l = 15f; r = 95f + Mathf.Sin(s * 3f) * 8f; break;
                    case Gesture.Wave: l = 160f + Mathf.Sin(s * 2.5f) * 20f; r = 160f - Mathf.Sin(s * 2.5f) * 20f; break;
                    case Gesture.ShakeFists: l = 120f + Mathf.Sin(s * 6f) * 18f * (0.5f + e); r = 120f + Mathf.Sin(s * 6f + 1.3f) * 18f * (0.5f + e); break;
                    default: l = 140f + Mathf.Sin(s) * 30f; r = 140f + Mathf.Sin(s + 1f) * 30f; break;
                }
                // arms swing forward/up around the shoulder X axis
                f.armL.localRotation = Quaternion.Euler(-l, 0f, 8f);
                f.armR.localRotation = Quaternion.Euler(-r, 0f, -8f);
            }
        }
    }
}
