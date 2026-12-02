using UnityEngine;
using IronFauna.Core;

namespace IronFauna.Clamshell
{
    /// <summary>
    /// Attaches real-time Unity particle effects and animated 3D signature gizmos (spinning rotors,
    /// floating solar/seraph halos, void shards, furnace flames, cryo mist, venom fumes, lightning arcs)
    /// directly onto equipped clamshell armor halves. Works in the Garage, Title Pit, and Brawl.
    /// Named "Vfx_*" (never "Half") so MechRagdoll's CollectArmor keeps them riding the limb cleanly.
    /// </summary>
    public static class ClamshellPartVfx
    {
        private static Material _particleMat;

        private static Material GetParticleMaterial()
        {
            if (_particleMat != null) return _particleMat;
            const int sz = 64;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                name = "IF_VfxGlowDot",
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            var px = new Color[sz * sz];
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - r);
                    a = a * a * (3f - 2f * a);
                    px[y * sz + x] = IronFaunaPalette.WithAlpha(IronFaunaPalette.UiNeutral, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);

            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                        ?? Shader.Find("Particles/Standard Unlit")
                        ?? Shader.Find("Sprites/Default");
            if (sh == null)
            {
                _particleMat = IronFaunaMaterials.Get(IronFaunaPalette.UiNeutral, true, true);
                return _particleMat;
            }
            _particleMat = new Material(sh) { name = "IF_VfxParticleMat", hideFlags = HideFlags.DontSave };
            if (_particleMat.HasProperty("_BaseMap")) _particleMat.SetTexture("_BaseMap", tex);
            if (_particleMat.HasProperty("_MainTex")) _particleMat.SetTexture("_MainTex", tex);
            if (_particleMat.HasProperty("_BaseColor")) _particleMat.SetColor("_BaseColor", IronFaunaPalette.UiNeutral);
            if (_particleMat.HasProperty("_Surface")) _particleMat.SetFloat("_Surface", 1f);
            if (_particleMat.HasProperty("_Blend")) _particleMat.SetFloat("_Blend", 2f); // Additive
            if (_particleMat.HasProperty("_SrcBlend")) _particleMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (_particleMat.HasProperty("_DstBlend")) _particleMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            if (_particleMat.HasProperty("_ZWrite")) _particleMat.SetFloat("_ZWrite", 0f);
            _particleMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _particleMat.renderQueue = 3100;
            return _particleMat;
        }

        /// <summary>
        /// Decides whether this slot should emit particle FX (keeps perf crisp by concentrating VFX on
        /// hero slots: Head, Body, Shoulders, Hands, Feet — plus back thrusters).
        /// </summary>
        private static bool IsHeroVfxSlot(ClamshellSlot slot)
        {
            switch (slot)
            {
                case ClamshellSlot.HeadFront:
                case ClamshellSlot.BodyFront:
                case ClamshellSlot.BodyBack:
                case ClamshellSlot.ShoulderFront:
                case ClamshellSlot.HandFront:
                case ClamshellSlot.FootBack:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Attaches set-specific particle emitters and unique animated 3D parts onto a built armor half.</summary>
        public static void Attach(Transform halfParent, ClamshellSlot slot, ClamshellSetArchetype set, Vector3 localOffset)
        {
            if (halfParent == null || !IsHeroVfxSlot(slot)) return;
            PartVfxKind vfx = ClamshellCatalog.Vfx(set);
            PartRarity rarity = ClamshellCatalog.Rarity(set);
            if (vfx == PartVfxKind.None && rarity < PartRarity.Legendary) return;

            var anchor = new GameObject($"Vfx_{set}_{slot}");
            anchor.transform.SetParent(halfParent, false);
            anchor.transform.localPosition = localOffset;

            switch (vfx)
            {
                case PartVfxKind.InfernoFlames:
                    AddEmitter(anchor.transform, IronFaunaPalette.PlasmaFlame, IronFaunaPalette.OrangeJointCore,
                        rate: slot == ClamshellSlot.BodyBack ? 18f : 9f, sizeMin: 0.04f, sizeMax: 0.11f,
                        speedMin: 0.35f, speedMax: 0.95f, life: 0.65f, gravity: -0.35f, radius: 0.14f);
                    break;

                case PartVfxKind.JetEmbers:
                    AddEmitter(anchor.transform, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.HazardYellow,
                        rate: slot == ClamshellSlot.BodyBack || slot == ClamshellSlot.FootBack ? 14f : 6f,
                        sizeMin: 0.03f, sizeMax: 0.08f, speedMin: 0.4f, speedMax: 1.1f, life: 0.50f, gravity: -0.2f, radius: 0.10f);
                    break;

                case PartVfxKind.ElectricArcs:
                    AddEmitter(anchor.transform, IronFaunaPalette.CyanEnergy, IronFaunaPalette.FrostCrystal,
                        rate: 11f, sizeMin: 0.025f, sizeMax: 0.07f, speedMin: 0.25f, speedMax: 0.9f, life: 0.28f, gravity: 0f, radius: 0.16f);
                    if (set == ClamshellSetArchetype.Set24_Tempest && (slot == ClamshellSlot.BodyBack || slot == ClamshellSlot.ShoulderFront))
                        AddSpinningRing(anchor.transform, 0.20f, IronFaunaPalette.CyanEnergy, 210f);
                    break;

                case PartVfxKind.FrostMist:
                    AddEmitter(anchor.transform, IronFaunaPalette.FrostCrystal, IronFaunaPalette.OffWhitePanel,
                        rate: 12f, sizeMin: 0.05f, sizeMax: 0.13f, speedMin: 0.08f, speedMax: 0.28f, life: 1.15f, gravity: 0.06f, radius: 0.18f);
                    break;

                case PartVfxKind.AcidVapor:
                    AddEmitter(anchor.transform, IronFaunaPalette.AcidVenom, IronFaunaPalette.JungleFront,
                        rate: 10f, sizeMin: 0.04f, sizeMax: 0.10f, speedMin: 0.10f, speedMax: 0.35f, life: 0.95f, gravity: -0.14f, radius: 0.15f);
                    break;

                case PartVfxKind.AbyssBubbles:
                    AddEmitter(anchor.transform, IronFaunaPalette.CyanEnergy, IronFaunaPalette.GlacierAurora,
                        rate: 9f, sizeMin: 0.03f, sizeMax: 0.09f, speedMin: 0.15f, speedMax: 0.45f, life: 1.05f, gravity: -0.18f, radius: 0.16f);
                    break;

                case PartVfxKind.OniWrath:
                    AddEmitter(anchor.transform, IronFaunaPalette.ContrabandRed, IronFaunaPalette.OrangeJointCore,
                        rate: 13f, sizeMin: 0.035f, sizeMax: 0.09f, speedMin: 0.25f, speedMax: 0.75f, life: 0.75f, gravity: -0.25f, radius: 0.16f);
                    break;

                case PartVfxKind.SteamVent:
                    if (slot == ClamshellSlot.BodyBack || slot == ClamshellSlot.ShoulderFront)
                        AddEmitter(anchor.transform, IronFaunaPalette.WithAlpha(IronFaunaPalette.OffWhitePanel, 0.55f), IronFaunaPalette.UiTextDim,
                            rate: 8f, sizeMin: 0.07f, sizeMax: 0.17f, speedMin: 0.20f, speedMax: 0.55f, life: 0.85f, gravity: -0.12f, radius: 0.10f);
                    break;

                case PartVfxKind.Sparks:
                    if (slot == ClamshellSlot.HandFront || slot == ClamshellSlot.ShoulderFront)
                    {
                        AddEmitter(anchor.transform, IronFaunaPalette.HazardYellow, IronFaunaPalette.OrangeJointCore,
                            rate: 8f, sizeMin: 0.02f, sizeMax: 0.055f, speedMin: 0.5f, speedMax: 1.4f, life: 0.35f, gravity: 0.5f, radius: 0.10f);
                        if (set == ClamshellSetArchetype.Set18_Driller && slot == ClamshellSlot.HandFront)
                            AddSpinningRing(anchor.transform, 0.14f, IronFaunaPalette.HazardYellow, 420f);
                    }
                    break;

                case PartVfxKind.BeaconPulse:
                    if (slot == ClamshellSlot.HeadFront || slot == ClamshellSlot.ShoulderFront)
                        AddSpinningRing(anchor.transform, 0.12f, IronFaunaPalette.OrangeJointCore, 280f);
                    break;

                case PartVfxKind.SolarHalo:
                    AddEmitter(anchor.transform, IronFaunaPalette.RarityLegendary, IronFaunaPalette.OrangeJointCore,
                        rate: 14f, sizeMin: 0.035f, sizeMax: 0.095f, speedMin: 0.18f, speedMax: 0.55f, life: 0.95f, gravity: -0.18f, radius: 0.20f);
                    if (slot == ClamshellSlot.BodyBack || slot == ClamshellSlot.HeadFront)
                        AddSpinningRing(anchor.transform, slot == ClamshellSlot.BodyBack ? 0.52f : 0.26f, IronFaunaPalette.RarityLegendary, 65f);
                    break;

                case PartVfxKind.SeraphRadiance:
                    AddEmitter(anchor.transform, IronFaunaPalette.CyanEnergy, IronFaunaPalette.RarityLegendary,
                        rate: 12f, sizeMin: 0.035f, sizeMax: 0.09f, speedMin: 0.14f, speedMax: 0.45f, life: 1.0f, gravity: -0.15f, radius: 0.20f);
                    if (set == ClamshellSetArchetype.Set26_Seraph && (slot == ClamshellSlot.HeadFront || slot == ClamshellSlot.BodyBack))
                        AddSpinningRing(anchor.transform, slot == ClamshellSlot.BodyBack ? 0.58f : 0.28f, IronFaunaPalette.CyanEnergy, -55f);
                    break;

                case PartVfxKind.VoidRift:
                    AddEmitter(anchor.transform, IronFaunaPalette.VoidEnergy, IronFaunaPalette.RarityLegendary,
                        rate: 14f, sizeMin: 0.04f, sizeMax: 0.11f, speedMin: 0.12f, speedMax: 0.48f, life: 0.90f, gravity: -0.10f, radius: 0.20f);
                    if (set == ClamshellSetArchetype.Set27_Voidwalker && (slot == ClamshellSlot.BodyBack || slot == ClamshellSlot.HandFront))
                        AddOrbitShards(anchor.transform, slot == ClamshellSlot.BodyBack ? 0.44f : 0.19f, IronFaunaPalette.VoidEnergy, 110f);
                    break;
            }
        }

        /// <summary>One-shot welding/equipping spark burst (for Garage part installs and Repair Bay overhauls).</summary>
        public static void SpawnWeldBurst(Vector3 worldPos, Color? tint = null, int count = 42)
        {
            var go = new GameObject("Vfx_WeldBurst");
            go.transform.position = worldPos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.6f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.72f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 4.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.095f);
            main.gravityModifier = 0.85f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.Destroy;
            Color c = tint ?? IronFaunaPalette.HazardYellow;
            main.startColor = new ParticleSystem.MinMaxGradient(c, IronFaunaPalette.OrangeJointCore);

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.35f;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = GetParticleMaterial();
            ps.Play();
        }

        private static void AddEmitter(Transform parent, Color c1, Color c2, float rate,
            float sizeMin, float sizeMax, float speedMin, float speedMax, float life, float gravity, float radius)
        {
            var go = new GameObject("Vfx_Particles");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.gravityModifier = gravity;
            main.maxParticles = 48;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(c1, c2);

            var em = ps.emission;
            em.rateOverTime = rate;

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = radius;

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(c1, 0f), new GradientColorKey(c2, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.18f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = GetParticleMaterial();
        }

        private static void AddSpinningRing(Transform parent, float radius, Color glow, float degPerSec)
        {
            var ring = new GameObject("Vfx_SpinRing");
            ring.transform.SetParent(parent, false);
            const int segs = 6;
            for (int i = 0; i < segs; i++)
            {
                float ang = (i / (float)segs) * Mathf.PI * 2f;
                Vector3 p = new Vector3(Mathf.Cos(ang) * radius, Mathf.Sin(ang) * radius, 0f);
                var mesh = ClamshellMeshFactory.BeveledBox(new Vector3(radius * 0.42f, radius * 0.10f, radius * 0.10f), radius * 0.02f);
                ClamshellParts.Spawn(ring.transform, "Vfx_Seg_" + i, mesh, p, Quaternion.Euler(0f, 0f, ang * Mathf.Rad2Deg + 90f), glow, true, true);
            }
            var spin = ring.AddComponent<VfxSpinner>();
            spin.axis = Vector3.forward;
            spin.speed = degPerSec;
        }

        private static void AddOrbitShards(Transform parent, float radius, Color glow, float degPerSec)
        {
            var hub = new GameObject("Vfx_OrbitShards");
            hub.transform.SetParent(parent, false);
            for (int i = 0; i < 4; i++)
            {
                float ang = i * Mathf.PI * 0.5f;
                Vector3 p = new Vector3(Mathf.Cos(ang) * radius, Mathf.Sin(ang) * radius * 0.65f, Mathf.Sin(ang * 2f) * radius * 0.25f);
                var mesh = ClamshellMeshFactory.TaperedPrism(radius * 0.11f, radius * 0.02f, radius * 0.34f, 4);
                ClamshellParts.Spawn(hub.transform, "Vfx_Shard_" + i, mesh, p, Quaternion.Euler(25f, ang * Mathf.Rad2Deg, 0f), glow, true, true);
            }
            var spin = hub.AddComponent<VfxSpinner>();
            spin.axis = new Vector3(0.3f, 0.8f, 0.5f).normalized;
            spin.speed = degPerSec;
        }
    }

    /// <summary>Tiny self-contained rotor/orbit animator for legendary & high-tier mech attachments.</summary>
    public sealed class VfxSpinner : MonoBehaviour
    {
        public Vector3 axis = Vector3.forward;
        public float speed = 90f;

        private void Update()
        {
            transform.Rotate(axis, speed * Time.unscaledDeltaTime, Space.Self);
        }
    }
}
