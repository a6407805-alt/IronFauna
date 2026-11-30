using UnityEngine;
using UnityEngine.Rendering;
using IronFauna.Clamshell;
using IronFauna.Core;
using P = IronFauna.Core.IronFaunaPalette;

namespace IronFauna.Brawl
{
    /// <summary>
    /// Look, ground, backdrop, crowds and lights of the seven venues (owner 2026-11-29), plus the fog pass every stage
    /// gets (owner: "add fog and make the levels much better"): exponential-squared distance fog, layered low ground fog
    /// that is thin over the fighting floor and thick towards the walls, and slow drifting mist banks.
    /// </summary>
    public static partial class BrawlStageLook
    {
        // ================================================================== looks
        private static Look VenueLook(BrawlStageId stage)
        {
            switch (stage)
            {
                case BrawlStageId.MainStreet:
                    return new Look
                    {
                        zenith = P.StreetDuskZenith, horizon = P.StreetDuskHorizon, below = P.CityAsphalt * 0.5f, sun = P.StreetDuskHorizon,
                        sunPitch = 9f, sunYaw = -90f, sunIntensity = 1.8f, fillIntensity = 0.4f,
                        ambSky = L(P.StreetDuskZenith, P.StreetDuskHorizon, 0.5f), ambEquator = P.StreetDuskHorizon * 0.6f, ambGround = P.CityAsphalt * 0.6f,
                        fog = L(P.StreetDuskHorizon, P.StreetDuskZenith, 0.4f), fogStart = 20f, fogEnd = 210f, clouds = 0.5f, filter = P.StreetDuskHorizon,
                        exposure = 0.1f, contrast = 16f, saturation = 10f, bloom = 0.7f, bloomThreshold = 1f, vignette = 0.32f, temperature = 12f,
                        groundMetal = 0.1f, sky = SkyKind.Sunset, fx = Fx.Dust,
                    };
                case BrawlStageId.ConstructionSite:
                    return new Look
                    {
                        zenith = P.SiteSkyZenith, horizon = P.SiteSkyHorizon, below = P.SiteMud, sun = P.SunWarm,
                        sunPitch = 48f, sunYaw = 30f, sunIntensity = 2.2f, fillIntensity = 0.5f,
                        ambSky = L(P.SiteSkyZenith, P.SiteSkyHorizon, 0.5f), ambEquator = P.SiteSkyHorizon * 0.8f, ambGround = P.SiteMud,
                        fog = L(P.SiteSkyHorizon, P.SiteGravel, 0.25f), fogStart = 25f, fogEnd = 230f, clouds = 0.3f, filter = P.SunWarm,
                        exposure = -0.1f, contrast = 12f, saturation = 4f, bloom = 0.35f, bloomThreshold = 1.2f, vignette = 0.28f, temperature = 9f,
                        sky = SkyKind.Day, fx = Fx.Dust,
                    };
                case BrawlStageId.SkyscraperRooftop:
                    return new Look
                    {
                        zenith = P.RoofSkyZenith, horizon = P.RoofSkyHorizon, below = P.RoofCityGlow * 0.3f, sun = P.RoofSkyHorizon,
                        sunPitch = 5f, sunYaw = -120f, sunIntensity = 1.6f, fillIntensity = 0.45f,
                        ambSky = L(P.RoofSkyZenith, P.RoofSkyHorizon, 0.4f), ambEquator = P.RoofSkyHorizon * 0.55f, ambGround = P.RoofSkyZenith,
                        fog = L(P.RoofSkyHorizon, P.RoofSkyZenith, 0.5f), fogStart = 40f, fogEnd = 520f, clouds = 0.6f, filter = P.RoofSkyHorizon,
                        exposure = 0.15f, contrast = 18f, saturation = 12f, bloom = 0.9f, bloomThreshold = 0.95f, vignette = 0.36f, temperature = 6f,
                        sky = SkyKind.Sunset, fx = Fx.Dust,
                    };
                case BrawlStageId.Aquarium:
                    return new Look
                    {
                        zenith = P.AquaDeep, horizon = P.AquaWater, below = P.AquaDeep, sun = P.AquaGlass,
                        sunPitch = 80f, sunYaw = 0f, sunIntensity = 0.9f, fillIntensity = 0.25f,
                        ambSky = P.AquaWater * 0.8f, ambEquator = P.AquaDeep * 1.3f, ambGround = P.AquaTile,
                        fog = P.IndoorFogAqua, fogStart = 8f, fogEnd = 95f, clouds = 0f, filter = P.AquaGlass,
                        exposure = 0.25f, contrast = 14f, saturation = 14f, bloom = 1f, bloomThreshold = 0.85f, vignette = 0.42f, temperature = -18f,
                        groundMetal = 0.2f, sky = SkyKind.Night, fx = Fx.Sparkle,
                    };
                case BrawlStageId.CarDealership:
                    return new Look
                    {
                        zenith = P.IndoorFogShowroom, horizon = P.IndoorFogShowroom, below = P.ShowroomTrim, sun = P.StageWhite,
                        sunPitch = 72f, sunYaw = 20f, sunIntensity = 1.1f, fillIntensity = 0.35f,
                        ambSky = P.ShowroomTile * 0.6f, ambEquator = P.IndoorFogShowroom * 0.8f, ambGround = P.ShowroomTrim,
                        fog = P.IndoorFogShowroom * 0.7f, fogStart = 30f, fogEnd = 320f, clouds = 0f, filter = P.StageWhite,
                        exposure = -0.75f, contrast = 16f, saturation = 12f, bloom = 0.3f, bloomThreshold = 1.4f, vignette = 0.3f, temperature = 0f,
                        groundMetal = 0.05f, sky = SkyKind.Day, fx = Fx.Dust,
                    };
                case BrawlStageId.FightClub:
                    return new Look
                    {
                        zenith = P.ClubHaze * 0.4f, horizon = P.ClubHaze, below = P.DarkIron, sun = P.ClubBulb,
                        sunPitch = 70f, sunYaw = 0f, sunIntensity = 0.35f, fillIntensity = 0.1f,
                        ambSky = P.ClubHaze * 0.6f, ambEquator = P.ClubHaze * 0.5f, ambGround = P.DarkIron,
                        fog = P.ClubHaze, fogStart = 6f, fogEnd = 70f, clouds = 0f, filter = P.ClubBulb,
                        exposure = 0.35f, contrast = 22f, saturation = -6f, bloom = 1.2f, bloomThreshold = 0.8f, vignette = 0.5f, temperature = 12f,
                        groundMetal = 0.1f, sky = SkyKind.Night, fx = Fx.Dust,
                    };
                default:   // Roman colosseum
                    return new Look
                    {
                        zenith = P.ColosseumSkyZenith, horizon = P.ColosseumSkyHorizon, below = P.ColosseumShade, sun = P.SunWarm,
                        sunPitch = 52f, sunYaw = 40f, sunIntensity = 2.4f, fillIntensity = 0.5f,
                        ambSky = L(P.ColosseumSkyZenith, P.ColosseumSkyHorizon, 0.5f), ambEquator = P.ColosseumSkyHorizon * 0.8f, ambGround = P.ColosseumSand * 0.7f,
                        fog = L(P.ColosseumSkyHorizon, P.ColosseumSand, 0.3f), fogStart = 30f, fogEnd = 260f, clouds = 0.25f, filter = P.SunWarm,
                        exposure = -0.1f, contrast = 14f, saturation = 8f, bloom = 0.4f, bloomThreshold = 1.15f, vignette = 0.3f, temperature = 12f,
                        sky = SkyKind.Day, fx = Fx.Dust,
                    };
            }
        }

        private static bool VenueGlow(BrawlStageId stage) => stage == BrawlStageId.SkyscraperRooftop;

        private static Color VenueDust(BrawlStageId stage)
        {
            switch (stage)
            {
                case BrawlStageId.MainStreet: return L(P.CityAsphalt, P.StreetDuskHorizon, 0.3f);
                case BrawlStageId.ConstructionSite: return P.SiteGravel;
                case BrawlStageId.SkyscraperRooftop: return P.RoofConcrete;
                case BrawlStageId.Aquarium: return P.AquaGlass;
                case BrawlStageId.CarDealership: return P.ShowroomTile;
                case BrawlStageId.FightClub: return P.ClubConcrete;
                default: return P.ColosseumSand;
            }
        }

        /// <summary>Exponential-squared fog density: clear near the fight, thick by the old linear end distance.</summary>
        private static float FogDensity(Look look) => 1.9f / Mathf.Max(30f, look.fogEnd);

        // ================================================================== ground bake
        private static void VenueSample(BrawlStageId stage, float nx, float nz, float x, float z, float h, float slope, float r,
                                        out Color col, out float smooth, out Color emit)
        {
            emit = P.StageBlack;
            float grain = Hash(Mathf.FloorToInt(x * 13.5f), Mathf.FloorToInt(z * 13.5f));
            float d = Mathf.Sqrt(x * x + z * z);
            switch (stage)
            {
                case BrawlStageId.MainStreet:
                {
                    float az = Mathf.Abs(z);
                    if (az < 7.3f)
                    {
                        col = P.CityAsphalt * (0.82f + 0.22f * Fbm(nx * 0.3f, nz * 0.3f)) * (0.94f + grain * 0.1f);
                        smooth = 0.32f;
                        bool crosswalk = Mathf.Abs(Mathf.Abs(x) - 11.5f) < 1.6f;
                        if (!crosswalk && az > 0.08f && az < 0.22f) col = P.HazardYellow * 0.9f;                                       // double yellow
                        if (!crosswalk && Mathf.Abs(az - 3.6f) < 0.08f && Mathf.Repeat(x / 4f, 1f) < 0.5f) col = P.OffWhitePanel * 0.85f;  // lane dashes
                        if (!crosswalk && Mathf.Abs(az - 6.9f) < 0.08f) col = P.OffWhitePanel * 0.8f;                                      // edge line
                        if (crosswalk && Mathf.Repeat(z / 1.2f, 1f) < 0.5f) col = P.OffWhitePanel * 0.88f;                                 // zebra
                        float mx = Mathf.Repeat(x + 3f, 13f) - 6.5f, mz = z - 3.6f * Mathf.Sign(z);
                        float md = Mathf.Sqrt(mx * mx + mz * mz);
                        if (md < 0.55f) col = md > 0.48f ? P.DarkIron : P.GunmetalFrame * (Mathf.Repeat((mx + mz) * 5f, 1f) < 0.5f ? 0.8f : 1f);
                        col = L(col, P.ShadowSlate, Ramp(0.975f, 0.99f, Ridge(nx * 0.18f, nz * 0.18f)) * 0.8f);
                        float puddle = Ramp(0.66f, 0.72f, N(nx * 0.12f + 60f, nz * 0.12f));
                        col *= Mathf.Lerp(1f, 0.6f, puddle);
                        smooth = Mathf.Lerp(smooth, 0.9f, puddle);
                    }
                    else
                    {
                        float tx = Mathf.Repeat(x / 1.6f, 1f), tz = Mathf.Repeat(z / 1.6f, 1f);
                        bool joint = Mathf.Min(Mathf.Min(tx, 1f - tx), Mathf.Min(tz, 1f - tz)) * 1.6f < 0.03f;
                        col = P.CitySidewalk * (0.9f + 0.15f * Hash(Mathf.FloorToInt(x / 1.6f), Mathf.FloorToInt(z / 1.6f), 2));
                        if (joint) col *= 0.72f;
                        if (az < 7.65f) col = P.OffWhitePanel * 0.62f;   // kerb
                        col = L(col, P.ShadowSlate, Ramp(0.6f, 0.85f, Fbm(nx * 0.2f, nz * 0.2f)) * 0.22f);
                        smooth = 0.3f;
                    }
                    break;
                }
                case BrawlStageId.ConstructionSite:
                {
                    col = L(P.SiteGravel, P.SiteMud, Ramp(0.4f, 0.66f, Fbm(nx * 0.07f, nz * 0.07f)));
                    col = L(col, P.SiteConcrete, Ramp(0.05f, 0.0f, Mathf.Abs(d - 13f) - 0.2f) * 0.0f + (d < 12.5f ? 0.25f : 0f));   // graded pad
                    // tyre tracks: two parallel ruts sweeping round the site
                    float arc = Mathf.Abs(d - 20f - Mathf.Sin(Mathf.Atan2(z, x) * 3f) * 2f);
                    float rut = Mathf.Max(Ramp(0.35f, 0.15f, Mathf.Abs(arc - 1.1f)), Ramp(0.35f, 0.15f, Mathf.Abs(arc + 1.1f - 2.2f)));
                    if (Mathf.Repeat(Mathf.Atan2(z, x) * 30f, 1f) < 0.35f) rut *= 0.7f;   // tread blocks
                    col = L(col, P.SiteMud * 0.7f, rut * 0.7f);
                    float puddle = Ramp(0.68f, 0.73f, N(nx * 0.1f + 30f, nz * 0.1f));
                    col = L(col, P.SiteMud * 0.45f, puddle);
                    col *= 0.88f + grain * 0.2f;
                    smooth = 0.1f + puddle * 0.75f;
                    break;
                }
                case BrawlStageId.SkyscraperRooftop:
                {
                    float tx = Mathf.Repeat(x / 3f, 1f), tz = Mathf.Repeat(z / 3f, 1f);
                    bool joint = Mathf.Min(Mathf.Min(tx, 1f - tx), Mathf.Min(tz, 1f - tz)) * 3f < 0.04f;
                    col = P.RoofConcrete * (0.86f + 0.12f * Hash(Mathf.FloorToInt(x / 3f), Mathf.FloorToInt(z / 3f), 5)) * (0.95f + grain * 0.08f);
                    if (joint) col *= 0.7f;
                    col = L(col, P.ShadowSlate, Ramp(0.62f, 0.7f, Fbm(nx * 0.15f, nz * 0.15f)) * 0.55f);   // tar patches
                    smooth = 0.22f;
                    // helipad: yellow ring, white H
                    if (d < 10.5f) col = L(col, P.ShadowSlate, 0.35f);
                    if (Mathf.Abs(d - 8.8f) < 0.22f) col = P.HazardYellow;
                    float ax = Mathf.Abs(x), az = Mathf.Abs(z);
                    if ((ax > 2f && ax < 3f && az < 3.6f) || (az < 0.5f && ax <= 2f)) col = P.OffWhitePanel * 0.95f;
                    // edge safety stripe and helipad edge lights
                    if (Mathf.Abs(d - 26.6f) < 0.25f) col = Mathf.Repeat(Mathf.Atan2(z, x) * 40f, 1f) < 0.5f ? P.HazardYellow : P.ShadowSlate;
                    float ang = Mathf.Atan2(z, x);
                    float seg = Mathf.Repeat(ang / (Mathf.PI * 2f) * 24f, 1f);
                    if (Mathf.Abs(d - 9.7f) < 0.18f && seg < 0.08f) { col = P.StageWhite; emit = (Mathf.FloorToInt(ang / (Mathf.PI * 2f) * 24f) % 2 == 0) ? P.CyanEnergy : P.StageWhite; }
                    break;
                }
                case BrawlStageId.Aquarium:
                {
                    float tx = Mathf.Repeat(x / 1.2f, 1f), tz = Mathf.Repeat(z / 1.2f, 1f);
                    bool joint = Mathf.Min(Mathf.Min(tx, 1f - tx), Mathf.Min(tz, 1f - tz)) * 1.2f < 0.02f;
                    col = P.AquaTile * (0.9f + 0.15f * Hash(Mathf.FloorToInt(x / 1.2f), Mathf.FloorToInt(z / 1.2f), 6));
                    if (joint) col = L(col, P.AquaDeep, 0.6f);
                    // caustic light dancing on the floor
                    float c = Ramp(0.82f, 0.98f, Ridge(nx * 0.35f, nz * 0.35f)) + Ramp(0.86f, 0.99f, Ridge(nx * 0.6f + 9f, nz * 0.6f)) * 0.6f;
                    col = L(col, P.AquaGlass, c * 0.35f);
                    smooth = 0.7f;
                    break;
                }
                case BrawlStageId.CarDealership:
                {
                    float tx = Mathf.Repeat(x / 1.5f, 1f), tz = Mathf.Repeat(z / 1.5f, 1f);
                    bool joint = Mathf.Min(Mathf.Min(tx, 1f - tx), Mathf.Min(tz, 1f - tz)) * 1.5f < 0.015f;
                    col = P.ShowroomTile * 0.8f * (0.95f + 0.05f * Hash(Mathf.FloorToInt(x / 1.5f), Mathf.FloorToInt(z / 1.5f), 7));
                    if (joint) col *= 0.82f;
                    // the brand roundel in the middle and a red walkway ring
                    if (Mathf.Abs(d - 4.2f) < 0.28f || Mathf.Abs(d - 13.6f) < 0.12f) col = P.DealerRed;
                    if (d < 3.9f) col = L(P.DealerBlue, P.ShowroomTile, Ramp(3.9f, 0f, d) * 0.2f);
                    smooth = 0.58f;   // polished, but not a mirror (glare)
                    break;
                }
                case BrawlStageId.FightClub:
                {
                    col = P.ClubConcrete * (0.8f + 0.3f * Fbm(nx * 0.12f, nz * 0.12f)) * (0.92f + grain * 0.14f);
                    col = L(col, P.DarkIron, Ramp(0.55f, 0.75f, Fbm(nx * 0.25f + 40f, nz * 0.25f)) * 0.6f);   // oil stains
                    if (Mathf.Abs(d - 13.5f) < 0.12f && N(nx * 0.8f, nz * 0.8f) > 0.3f) col = P.OffWhitePanel * 0.7f;  // chalk circle
                    float splat = Ramp(0.78f, 0.82f, N(nx * 0.4f + 70f, nz * 0.4f));
                    col = L(col, P.MaroonRear * 0.6f, splat * 0.7f);
                    if (d < 0.35f) col = d > 0.3f ? P.GunmetalFrame : P.DarkIron;                                  // drain
                    smooth = 0.18f + splat * 0.4f;
                    break;
                }
                default:   // Roman colosseum sand
                {
                    col = L(P.ColosseumSand, P.ColosseumShade, Ramp(0.45f, 0.7f, Fbm(nx * 0.06f, nz * 0.06f)) * 0.5f);
                    float rake = 0.5f + 0.5f * Mathf.Sin(d * 5f + Fbm(nx * 0.1f, nz * 0.1f) * 4f);
                    col *= 0.92f + rake * 0.08f;
                    col = L(col, P.MaroonRear * 0.7f, Ramp(0.8f, 0.84f, N(nx * 0.3f + 20f, nz * 0.3f)) * 0.55f);
                    // two trapdoors (wood) in the floor
                    if ((Mathf.Abs(x - 9f) < 1.6f || Mathf.Abs(x + 9f) < 1.6f) && Mathf.Abs(z) < 1.1f) col = Mathf.Repeat(z * 4f, 1f) < 0.12f ? P.SiteMud * 0.6f : P.SiteMud;
                    col *= 0.9f + grain * 0.15f;
                    smooth = 0.06f;
                    break;
                }
            }
            col.a = 1f;
            emit.a = 1f;
        }

        private static float VenueDetailHeight(BrawlStageId stage, float u, float v)
        {
            switch (stage)
            {
                case BrawlStageId.CarDealership:
                case BrawlStageId.Aquarium:
                    return 0.5f + (VNoise(u, v, 64, 31) - 0.5f) * 0.08f;   // smooth polished tile
                case BrawlStageId.RomanColosseum:
                case BrawlStageId.ConstructionSite:
                {
                    float peb = Ramp(0.6f, 0.75f, VNoise(u, v, 24, 32));
                    return 0.3f * VNoise(u, v, 12, 33) + 0.35f * VNoise(u, v, 64, 34) + peb * 0.35f;
                }
                default:
                    return 0.3f * VNoise(u, v, 16, 35) + 0.4f * VNoise(u, v, 64, 36) + 0.3f * VNoise(u, v, 128, 37);
            }
        }

        // ================================================================== helpers
        private static Material Glass(Color c, float alpha, float smooth = 0.9f)
        {
            var m = Lit(c, smooth, 0f);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            var cc = c;
            cc.a = alpha;
            m.color = cc;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", cc);
            return m;
        }

        private static Font _signFont;

        /// <summary>A big lit sign (TextMesh with the built-in font).</summary>
        private static void Sign(Transform root, string text, Vector3 pos, Quaternion rot, float height, Color col)
        {
            if (_signFont == null) _signFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go = new GameObject("Sign_" + text);
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(pos, rot);
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.font = _signFont;
            tm.fontSize = 96;
            tm.characterSize = height / 9.6f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = col;
            var mr = go.GetComponent<MeshRenderer>();
            if (_signFont != null) mr.sharedMaterial = _signFont.material;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static Light PointLight(Transform root, string name, Vector3 pos, Color col, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        private static Light SpotLight(Transform root, string name, Vector3 pos, Vector3 target, Color col, float intensity, float range, float angle)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(target - pos);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            l.spotAngle = angle;
            l.shadows = LightShadows.None;
            return l;
        }

        /// <summary>A flat disc ceiling that never blocks the key light (shadows off).</summary>
        private static void Ceiling(Transform root, float y, float radius, Color col)
        {
            var mb = new MeshBuilder();
            const int seg = 48;
            mb.v.Add(new Vector3(0f, y, 0f));
            mb.uv.Add(Vector2.zero);
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                mb.v.Add(new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius));
                mb.uv.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)));
            }
            for (int i = 1; i <= seg; i++) { mb.t.Add(0); mb.t.Add(i); mb.t.Add(i + 1); }   // faces down
            var go = mb.Spawn(root, "Ceiling", Lit(col, 0.2f, 0f));
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>A ring of vertical panels (glass walls, tank walls, room walls) facing the centre.</summary>
        private static GameObject PanelRing(Transform root, string name, float radius, float y0, float height, int segs, float thickness, Material mat, bool shadows = true)
        {
            var mb = new MeshBuilder();
            float segLen = 2f * Mathf.PI * radius / segs + 0.05f;
            for (int i = 0; i < segs; i++)
            {
                float a = (i + 0.5f) / segs * Mathf.PI * 2f;
                mb.Box(new Vector3(Mathf.Cos(a) * radius, y0 + height * 0.5f, Mathf.Sin(a) * radius), new Vector3(segLen, height, thickness), -a * Mathf.Rad2Deg + 90f, 4f);
            }
            var go = mb.Spawn(root, name, mat);
            if (!shadows) go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private static ParticleSystem Rising(Transform root, string name, Vector3 pos, Color col, float rate, float speed, float size, float height, bool additive)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh == null) return null;
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = height / Mathf.Max(0.1f, speed);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.8f, speed * 1.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size * 1.4f);
            main.startColor = col;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 400;
            var em = ps.emission;
            em.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 6f;
            shape.radius = 0.4f;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.3f;
            noise.frequency = 0.5f;
            var c = ps.colorOverLifetime;
            c.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(P.StageWhite, 0f), new GradientColorKey(P.StageWhite, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(additive ? 0.9f : 0.35f, 0.15f), new GradientAlphaKey(0f, 1f) });
            c.color = g;
            if (!additive)
            {
                var sz = ps.sizeOverLifetime;
                sz.enabled = true;
                sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.4f));
            }
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = ParticleMat(sh, additive);
            ps.Play();
            return ps;
        }

        private static Material ParticleMat(Shader sh, bool additive)
        {
            var mat = Own(new Material(sh) { hideFlags = HideFlags.DontSave });
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", additive ? 2f : 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (additive) mat.EnableKeyword("_BLENDMODE_ADD");
            Texture2D dot = SoftDot();
            mat.SetTexture("_BaseMap", dot);
            mat.mainTexture = dot;
            return mat;
        }

        // ================================================================== fog pass (every stage)
        /// <summary>
        /// Layered ground fog (owner 2026-11-29: "add fog"): four big horizontal veils with a radial mask, clear over the
        /// fighting floor and thickening towards the walls and beyond, plus slow mist banks drifting round the arena.
        /// </summary>
        private static void Atmosphere(Transform root, BrawlStageId stage, Look look, float top)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh == null) return;
            bool indoor = BrawlTerrain.IsIndoor(stage);
            Color fogCol = L(look.fog, P.StageWhite, indoor ? 0.08f : 0.2f);

            // veils
            const int S = 256;
            var px = new Color32[S * S];
            for (int j = 0; j < S; j++)
            for (int i = 0; i < S; i++)
            {
                float u = (i + 0.5f) / S * 2f - 1f, w = (j + 0.5f) / S * 2f - 1f;
                float rr = Mathf.Sqrt(u * u + w * w);
                float a = Ramp(0.2f, 0.5f, rr) * (1f - Ramp(0.85f, 1f, rr));
                a *= 0.55f + 0.45f * Fbm(u * 3f + 11f, w * 3f + 5f);
                px[j * S + i] = P.WithAlpha(P.StageWhite, a);
            }
            var tex = Own(new Texture2D(S, S, TextureFormat.RGBA32, true) { name = "IF_FogVeil", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave });
            tex.SetPixels32(px);
            tex.Apply(true, true);
            var veilMat = ParticleMat(sh, false);
            veilMat.SetTexture("_BaseMap", tex);
            veilMat.mainTexture = tex;
            var tint = fogCol;
            tint.a = stage == BrawlStageId.CarDealership ? 0.07f : indoor ? 0.18f : stage == BrawlStageId.SkyscraperRooftop ? 0.1f : 0.16f;
            veilMat.SetColor("_BaseColor", tint);
            veilMat.color = tint;
            float[] heights = stage == BrawlStageId.SkyscraperRooftop ? new[] { 0.2f, 1.1f, -25f, -70f } : new[] { 0.15f, 0.8f, 1.7f, 3f };
            for (int k = 0; k < heights.Length; k++)
            {
                var mb = new MeshBuilder();
                float half = 62f + k * 12f;
                float y = top + heights[k];
                mb.v.Add(new Vector3(-half, y, -half)); mb.uv.Add(new Vector2(0f, 0f));
                mb.v.Add(new Vector3(half, y, -half)); mb.uv.Add(new Vector2(1f, 0f));
                mb.v.Add(new Vector3(half, y, half)); mb.uv.Add(new Vector2(1f, 1f));
                mb.v.Add(new Vector3(-half, y, half)); mb.uv.Add(new Vector2(0f, 1f));
                mb.t.Add(0); mb.t.Add(2); mb.t.Add(1);
                mb.t.Add(0); mb.t.Add(3); mb.t.Add(2);
                mb.t.Add(0); mb.t.Add(1); mb.t.Add(2);   // both faces (seen from above and below)
                mb.t.Add(0); mb.t.Add(2); mb.t.Add(3);
                var go = mb.Spawn(root, "FogVeil", veilMat);
                go.transform.rotation = Quaternion.Euler(0f, k * 37f, 0f);
                var mr = go.GetComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                var spin = go.AddComponent<Spin>();
                spin.degreesPerSecond = (k % 2 == 0 ? 0.6f : -0.45f);
            }

            // drifting mist banks round the arena
            var mgo = new GameObject("MistBanks");
            mgo.transform.SetParent(root, false);
            mgo.transform.position = new Vector3(0f, top + 1.2f, 0f);
            var ps = mgo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(14f, 22f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(6f, 13f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = fogCol;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 140;
            var em = ps.emission;
            em.rateOverTime = 7f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Donut;
            shape.radius = 26f;
            shape.donutRadius = 12f;
            shape.rotation = new Vector3(90f, 0f, 0f);
            shape.scale = new Vector3(1f, 1f, 0.08f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.orbitalY = new ParticleSystem.MinMaxCurve(0.025f);
            vel.x = new ParticleSystem.MinMaxCurve(0f);
            vel.y = new ParticleSystem.MinMaxCurve(0f);
            vel.z = new ParticleSystem.MinMaxCurve(0f);
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(P.StageWhite, 0f), new GradientColorKey(P.StageWhite, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(indoor ? 0.2f : 0.14f, 0.3f), new GradientAlphaKey(indoor ? 0.2f : 0.14f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var rend = mgo.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = ParticleMat(sh, false);
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.maxParticleSize = 4f;
            ps.Play();
        }

        // ================================================================== backdrops & dressing
        private static void DressVenue(Transform root, BrawlStageId stage, float top, float radius, System.Random rng)
        {
            switch (stage)
            {
                case BrawlStageId.MainStreet: DressMainStreet(root, top, rng); break;
                case BrawlStageId.ConstructionSite: DressConstruction(root, top, radius, rng); break;
                case BrawlStageId.SkyscraperRooftop: DressRooftop(root, top, rng); break;
                case BrawlStageId.Aquarium: DressAquarium(root, top, rng); break;
                case BrawlStageId.CarDealership: DressDealership(root, top, rng); break;
                case BrawlStageId.FightClub: DressFightClub(root, top, rng); break;
                default: DressColosseum(root, top, rng); break;
            }
        }

        // ------------------------------------------------------------------ Main Street
        private static void DressMainStreet(Transform root, float top, System.Random rng)
        {
            Floor(root, top - 0.06f, IronFaunaMaterials.GetTerrain(P.CityAsphalt * 0.75f));
            // shopfront blocks lining the avenue (outside the arena wall), then the skyline behind
            var blocks = new MeshBuilder();
            var bricks = new MeshBuilder();
            var awnings = new MeshBuilder();
            var shops = new MeshBuilder();
            var signsA = new MeshBuilder();
            var signsB = new MeshBuilder();
            foreach (float side in new[] { 1f, -1f })
            {
                for (float x = -130f; x < 130f;)
                {
                    float w = Rand(rng, 8f, 14f);
                    float cx = x + w * 0.5f;
                    float front = Mathf.Max(12f, Mathf.Sqrt(Mathf.Max(0f, 31.5f * 31.5f - cx * cx)) + 0.5f);
                    float depth = 14f, h = Rand(rng, 9f, 26f);
                    Vector3 c = new Vector3(cx, top - 0.06f + h * 0.5f, side * (front + depth * 0.5f));
                    (rng.NextDouble() < 0.45 ? bricks : blocks).Box(c, new Vector3(w - 0.4f, h, depth), 0f, 12f);
                    Vector3 face = new Vector3(cx, top, side * (front - 0.05f));
                    shops.Box(face + Vector3.up * 1.6f, new Vector3(w - 1.4f, 2.6f, 0.1f), 0f);                                     // lit shop window
                    awnings.Box(face + new Vector3(0f, 3.2f, -side * 0.7f), new Vector3(w - 1f, 0.12f, 1.5f), 0f);                  // awning
                    if (rng.NextDouble() < 0.6)
                        (rng.NextDouble() < 0.5 ? signsA : signsB).Box(face + new Vector3(Rand(rng, -w * 0.25f, w * 0.25f), Rand(rng, 4.5f, Mathf.Min(h - 1f, 9f)), -side * 0.15f), new Vector3(Rand(rng, 2.5f, 5f), Rand(rng, 0.8f, 1.6f), 0.2f), 0f);
                    x += w;
                }
            }
            blocks.Spawn(root, "Storefronts", WindowMaterial());
            bricks.Spawn(root, "BrickFronts", IronFaunaMaterials.GetTerrain(P.StorefrontBrick));
            awnings.Spawn(root, "Awnings", Lit(P.StorefrontAwning, 0.2f, 0f));
            shops.Spawn(root, "ShopWindows", Emissive(P.ClubBulb, 1.6f, P.ShadowSlate));
            signsA.Spawn(root, "ShopSignsPink", Emissive(P.CityNeonPink, 2.6f, P.DarkIron));
            signsB.Spawn(root, "ShopSignsCyan", Emissive(P.CyanEnergy, 2.6f, P.DarkIron));
            Skyline(root, top, rng);

            // street lamps down the avenue beyond the wall + festoon lights strung across it
            var poles = new MeshBuilder();
            var heads = new MeshBuilder();
            var bulbs = new MeshBuilder();
            Mesh bulb = ClamshellMeshFactory.Prism(0.09f, 0.16f, 6);
            for (float x = 34f; x < 130f; x += 14f)
            {
                foreach (float sx in new[] { x, -x })
                foreach (float sz in new[] { 8.6f, -8.6f })
                {
                    poles.Box(new Vector3(sx, top + 2.8f, sz), new Vector3(0.25f, 5.6f, 0.25f), 0f);
                    heads.Box(new Vector3(sx, top + 5.6f, sz - Mathf.Sign(sz) * 0.7f), new Vector3(0.45f, 0.2f, 1.3f), 0f);
                }
                if ((int)(x / 14f) % 2 == 0)
                    foreach (float sx in new[] { x, -x })
                        for (int k = 0; k <= 12; k++)
                        {
                            float t = k / 12f, zz = Mathf.Lerp(-8.6f, 8.6f, t);
                            bulbs.Add(bulb, TRS(new Vector3(sx, top + 5.4f - Mathf.Sin(t * Mathf.PI) * 0.9f, zz), Quaternion.identity, Vector3.one));
                        }
            }
            poles.Spawn(root, "StreetLampPoles", Lit(P.GunmetalFrame, 0.4f, 0.6f));
            heads.Spawn(root, "StreetLampHeads", Emissive(P.ClubBulb, 3.2f, P.DarkIron));
            bulbs.Spawn(root, "FestoonBulbs", Emissive(P.ClubBulb, 4f, P.ClubBulb));
            PointLight(root, "StreetGlowA", new Vector3(24f, top + 5f, 9f), P.ClubBulb, 4f, 20f);
            PointLight(root, "StreetGlowB", new Vector3(-24f, top + 5f, -9f), P.ClubBulb, 4f, 20f);
            // manhole steam
            Rising(root, "ManholeSteamA", new Vector3(16f, top, 3.6f), P.WithAlpha(P.OffWhitePanel, 1f), 6f, 0.9f, 1.4f, 6f, false);
            Rising(root, "ManholeSteamB", new Vector3(-10f, top, -3.6f), P.WithAlpha(P.OffWhitePanel, 1f), 6f, 0.9f, 1.4f, 6f, false);
        }

        // ------------------------------------------------------------------ Construction site
        private static void DressConstruction(Transform root, float top, float radius, System.Random rng)
        {
            Floor(root, top - 0.1f, IronFaunaMaterials.GetTerrain(P.SiteGravel * 0.85f));
            Skyline(root, top, rng);
            var steel = new MeshBuilder();
            var slabs = new MeshBuilder();
            // a 6-storey steel frame going up behind the north-east of the site
            Vector3 o = new Vector3(30f, top, 34f);
            const float bay = 7f, storey = 4.2f;
            for (int i = 0; i <= 5; i++)
            for (int j = 0; j <= 3; j++)
            {
                Vector3 b = o + new Vector3(i * bay, 0f, j * bay);
                int floors = 6 - (i % 3 == 2 && j == 0 ? 2 : 0);
                steel.Box(b + Vector3.up * (floors * storey * 0.5f), new Vector3(0.5f, floors * storey, 0.5f), 0f);
                for (int f = 1; f <= floors; f++)
                {
                    if (i < 5) steel.Box(b + new Vector3(bay * 0.5f, f * storey, 0f), new Vector3(bay, 0.45f, 0.3f), 0f);
                    if (j < 3) steel.Box(b + new Vector3(0f, f * storey, bay * 0.5f), new Vector3(0.3f, 0.45f, bay), 0f);
                }
            }
            for (int f = 1; f <= 3; f++) slabs.Box(o + new Vector3(bay * 2.5f, f * storey - 0.3f, bay * 1.5f), new Vector3(bay * 5f, 0.3f, bay * 3f), 0f);
            steel.Spawn(root, "SteelFrame", Lit(P.SiteOrange, 0.35f, 0.4f));
            slabs.Spawn(root, "ConcreteSlabs", IronFaunaMaterials.GetTerrain(P.SiteConcrete));

            // tower crane: mast, slewing jib with a swinging hook and a hanging beam
            var crane = new GameObject("TowerCrane").transform;
            crane.SetParent(root, false);
            crane.position = new Vector3(-40f, top, 26f);
            var mast = new MeshBuilder();
            mast.Box(new Vector3(0f, 28f, 0f), new Vector3(2f, 56f, 2f), 0f);
            for (int k = 0; k < 28; k++) mast.Box(new Vector3(0f, k * 2f + 1f, 0f), new Vector3(2.3f, 0.12f, 2.3f), 0f);
            mast.Spawn(crane, "Mast", Lit(P.HazardYellow, 0.35f, 0.4f));
            var slew = new GameObject("Slew").transform;
            slew.SetParent(crane, false);
            slew.localPosition = new Vector3(0f, 56f, 0f);
            var jib = new MeshBuilder();
            jib.Box(new Vector3(0f, 1f, 24f), new Vector3(1.6f, 1.6f, 50f), 0f);
            jib.Box(new Vector3(0f, 1f, -8f), new Vector3(1.6f, 1.4f, 16f), 0f);
            jib.Box(new Vector3(0f, -0.2f, -14f), new Vector3(3.2f, 3f, 4f), 0f);   // counterweight
            jib.Box(new Vector3(1.6f, -1.2f, 1.5f), new Vector3(2.2f, 2.4f, 2.6f), 0f);   // cab
            jib.Box(new Vector3(0f, 6f, 0f), new Vector3(1f, 10f, 1f), 0f);   // apex
            jib.Spawn(slew, "Jib", Lit(P.HazardYellow, 0.35f, 0.4f));
            var spin = slew.gameObject.AddComponent<Spin>();
            spin.pingPong = true; spin.degreesPerSecond = 6f; spin.range = 40f;
            var hook = new GameObject("HookPivot").transform;
            hook.SetParent(slew, false);
            hook.localPosition = new Vector3(0f, 0f, 30f);
            VenueMotion.Piece(hook, "Cable", PrimitiveType.Cube, new Vector3(0f, -15f, 0f), new Vector3(0.08f, 30f, 0.08f), P.DarkIron);
            VenueMotion.Piece(hook, "HookBlock", PrimitiveType.Cube, new Vector3(0f, -30.5f, 0f), new Vector3(0.9f, 1.2f, 0.6f), P.HazardYellow);
            VenueMotion.Piece(hook, "Load", PrimitiveType.Cube, new Vector3(0f, -32f, 0f), new Vector3(8f, 0.5f, 0.6f), P.SiteOrange);
            var sway = hook.gameObject.AddComponent<Sway>();
            sway.axis = Vector3.right; sway.degrees = 4f; sway.speed = 0.5f;
            var aviation = PointLight(crane, "CraneBeacon", crane.position + new Vector3(0f, 66f, 0f), P.AviationRed, 3f, 12f);
            var bl = aviation.gameObject.AddComponent<Blink>(); bl.lightSource = aviation;

            // excavator by the spoil heaps
            var ex = new MeshBuilder();
            Vector3 e = new Vector3(-34f, top, -30f);
            ex.Box(e + new Vector3(0f, 0.6f, 0f), new Vector3(3.4f, 1.2f, 4.8f), 30f);
            ex.Box(e + new Vector3(0f, 2f, 0f), new Vector3(3f, 1.8f, 3.4f), 30f);
            ex.Box(e + new Vector3(-1.6f, 4.2f, 2.4f), new Vector3(0.7f, 0.7f, 6f), 30f);
            ex.Box(e + new Vector3(-3.2f, 3f, 5.4f), new Vector3(0.6f, 4f, 0.6f), 30f);
            ex.Box(e + new Vector3(-3.6f, 1f, 6f), new Vector3(1.6f, 1.2f, 1.2f), 30f);
            ex.Spawn(root, "Excavator", Lit(P.HazardYellow, 0.3f, 0.3f));

            // orange safety fence ring, site trailers, containers
            var fence = new MeshBuilder();
            for (int i = 0; i < 64; i++)
            {
                if (i % 9 == 4) continue;
                float a = (i + 0.5f) / 64f * Mathf.PI * 2f;
                fence.Box(new Vector3(Mathf.Cos(a) * 31.5f, top + 0.6f, Mathf.Sin(a) * 31.5f), new Vector3(2.9f, 1.2f, 0.06f), -a * Mathf.Rad2Deg + 90f);
            }
            fence.Spawn(root, "SafetyFence", Lit(P.SiteOrange, 0.2f, 0f));
            var boxes = new MeshBuilder();
            for (int i = 0; i < 7; i++)
            {
                float a = Rand(rng, 3.4f, 5.6f), d = Rand(rng, 36f, 52f);
                boxes.Box(new Vector3(Mathf.Cos(a) * d, top + 1.3f, Mathf.Sin(a) * d), new Vector3(2.5f, 2.6f, 6.1f), Rand(rng, 0f, 180f));
            }
            boxes.Spawn(root, "Containers", Lit(P.CobaltFront, 0.3f, 0.3f));
            Floodlights(root, top, radius);
        }

        // ------------------------------------------------------------------ Skyscraper rooftop
        private static Material _cityGrid;

        private static Material CityGridMaterial()
        {
            if (_cityGrid != null) return _cityGrid;
            const int S = 256;
            var alb = new Color32[S * S];
            var emi = new Color32[S * S];
            for (int j = 0; j < S; j++)
            for (int i = 0; i < S; i++)
            {
                bool street = (i % 32) < 3 || (j % 32) < 3;
                bool lamp = street && Hash(i / 4, j / 4, 51) > 0.7f;
                bool window = !street && Hash(i / 2, j / 2, 52) > 0.82f;
                alb[j * S + i] = street ? P.CityAsphalt * 0.5f : P.ShadowSlate;
                Color e = lamp ? P.RoofCityGlow * 1.1f : window ? P.CityWindow * 0.6f : street ? P.RoofCityGlow * 0.18f : P.StageBlack;
                e.a = 1f;
                emi[j * S + i] = e;
            }
            var at = new Texture2D(S, S, TextureFormat.RGBA32, true) { name = "IF_CityGrid", wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.DontSave };
            at.SetPixels32(alb); at.Apply(true, true);
            var et = new Texture2D(S, S, TextureFormat.RGBA32, true) { name = "IF_CityGridGlow", wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.DontSave };
            et.SetPixels32(emi); et.Apply(true, true);
            _cityGrid = Lit(P.StageWhite, 0.2f, 0f);
            Owned.Remove(_cityGrid);
            _cityGrid.SetTexture("_BaseMap", at);
            _cityGrid.mainTexture = at;
            _cityGrid.EnableKeyword("_EMISSION");
            _cityGrid.SetTexture("_EmissionMap", et);
            _cityGrid.SetColor("_EmissionColor", P.StageWhite * 2f);
            _cityGrid.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            return _cityGrid;
        }

        private static void DressRooftop(Transform root, float top, System.Random rng)
        {
            float street = top - 320f;
            Floor(root, street, CityGridMaterial());
            // this tower's own facade under the roof edge, and its neighbours
            var towers = new MeshBuilder();
            towers.Box(new Vector3(0f, (street + top - 0.4f) * 0.5f, 0f), new Vector3(60f, top - 0.4f - street, 60f), 0f, 12f);
            var tips = new System.Collections.Generic.List<Vector3>();
            for (int i = 0; i < 70; i++)
            {
                float a = Rand(rng, 0f, Mathf.PI * 2f), d = Rand(rng, 80f, 620f);
                float w = Rand(rng, 18f, 46f), dd = Rand(rng, 18f, 46f);
                float h = Rand(rng, -150f, -10f) + Mathf.Pow((float)rng.NextDouble(), 2.5f) * 170f;
                Vector3 c = new Vector3(Mathf.Cos(a) * d, (street + top + h) * 0.5f, Mathf.Sin(a) * d);
                towers.Box(c, new Vector3(w, top + h - street, dd), Mathf.Round(Rand(rng, 0f, 4f)) * 90f, 12f);
                if (h > 5f) tips.Add(new Vector3(c.x, top + h + 2f, c.z));
            }
            towers.Spawn(root, "Skyscrapers", WindowMaterial());
            var beacons = new MeshBuilder();
            foreach (var t in tips) beacons.Box(t, new Vector3(1f, 1f, 1f), 0f);
            var bgo = beacons.Spawn(root, "TowerBeacons", Emissive(P.AviationRed, 5f, P.AviationRed));
            var bb = bgo.AddComponent<Blink>(); bb.period = 2f; bb.on = 0.6f; bb.glow = new[] { bgo.GetComponent<Renderer>() };
            CloudPuffs(root, top - 90f, rng);
            CloudPuffs(root, top - 160f, rng);

            // roof furniture: antenna mast, water tower, billboard on the edge
            var mast = new MeshBuilder();
            Vector3 m = new Vector3(23f, top, 9f);
            mast.Box(m + Vector3.up * 13f, new Vector3(0.5f, 26f, 0.5f), 0f);
            for (int k = 0; k < 4; k++) mast.Box(m + new Vector3(0f, 6f + k * 5f, 0f), new Vector3(2.2f, 0.12f, 0.12f), k * 45f);
            mast.Spawn(root, "AntennaMast", Lit(P.OffWhitePanel, 0.3f, 0.5f));
            var light = PointLight(root, "MastLight", m + Vector3.up * 26.5f, P.AviationRed, 5f, 14f);
            var lamp = VenueMotion.Piece(root, "MastLamp", PrimitiveType.Sphere, m + Vector3.up * 26.4f, Vector3.one * 0.6f, P.AviationRed, true);
            var blink = light.gameObject.AddComponent<Blink>(); blink.lightSource = light; blink.glow = new[] { lamp.GetComponent<Renderer>() };

            var water = new MeshBuilder();
            Vector3 w0 = new Vector3(-22f, top, -11f);
            for (int k = 0; k < 4; k++)
                water.Box(w0 + new Vector3(k < 2 ? -1.6f : 1.6f, 2.5f, k % 2 == 0 ? -1.6f : 1.6f), new Vector3(0.3f, 5f, 0.3f), 0f);
            water.Add(ClamshellMeshFactory.Prism(2.6f, 4.2f, 14), TRS(w0 + Vector3.up * 7.1f, Quaternion.identity, Vector3.one));
            water.Add(ClamshellMeshFactory.TaperedPrism(2.7f, 0.2f, 1.6f, 14), TRS(w0 + Vector3.up * 10f, Quaternion.identity, Vector3.one));
            water.Spawn(root, "WaterTower", IronFaunaMaterials.GetTerrain(P.SiteMud));

            float ba = 200f * Mathf.Deg2Rad;
            Vector3 bpos = new Vector3(Mathf.Cos(ba) * 29.6f, top, Mathf.Sin(ba) * 29.6f);
            Quaternion facing = Quaternion.LookRotation(new Vector3(-bpos.x, 0f, -bpos.z));
            var frame = new MeshBuilder();
            frame.Box(bpos + Vector3.up * 3f, new Vector3(0.4f, 6f, 0.4f), facing.eulerAngles.y);
            frame.Box(bpos + Vector3.up * 8.5f, new Vector3(16f, 5.4f, 0.4f), facing.eulerAngles.y);
            frame.Spawn(root, "Billboard", Lit(P.DarkIron, 0.3f, 0.4f));
            Sign(root, "IRONFAUNA LEAGUE", bpos + Vector3.up * 8.5f - facing * Vector3.forward * -0.25f, facing * Quaternion.Euler(0f, 180f, 0f), 3.2f, P.CyanEnergy);
        }

        // ------------------------------------------------------------------ Aquarium
        private static void DressAquarium(Transform root, float top, System.Random rng)
        {
            Floor(root, top - 0.04f, Lit(P.AquaTile, 0.75f, 0.1f));
            Ceiling(root, top + 24f, 80f, P.AquaDeep * 0.5f);
            // the tank: glass ring, mullions, glowing water behind, sand and coral on its floor
            PanelRing(root, "TankGlass", 32.5f, top, 20f, 48, 0.2f, Glass(P.AquaGlass, 0.16f), false);
            var mull = new MeshBuilder();
            for (int i = 0; i < 48; i++)
            {
                float a = i / 48f * Mathf.PI * 2f;
                mull.Box(new Vector3(Mathf.Cos(a) * 32.4f, top + 10f, Mathf.Sin(a) * 32.4f), new Vector3(0.35f, 20f, 0.35f), -a * Mathf.Rad2Deg);
            }
            mull.Box(new Vector3(0f, top + 20.2f, 0f), new Vector3(0.1f, 0.1f, 0.1f), 0f);
            mull.Spawn(root, "TankMullions", Lit(P.ShowroomTrim, 0.4f, 0.5f));
            PanelRing(root, "TankWater", 54f, top - 6f, 34f, 40, 0.5f, Emissive(P.AquaWater, 0.9f, P.AquaDeep), false);
            var sand = new MeshBuilder();
            const int seg = 48;
            for (int i = 0; i < seg; i++)
            {
                float a0 = i / (float)seg * Mathf.PI * 2f, a1 = (i + 1) / (float)seg * Mathf.PI * 2f;
                int b = sand.v.Count;
                foreach (float rr in new[] { 33f, 54f })
                {
                    sand.v.Add(new Vector3(Mathf.Cos(a0) * rr, top + 0.03f, Mathf.Sin(a0) * rr)); sand.uv.Add(Vector2.zero);
                    sand.v.Add(new Vector3(Mathf.Cos(a1) * rr, top + 0.03f, Mathf.Sin(a1) * rr)); sand.uv.Add(Vector2.zero);
                }
                sand.t.Add(b); sand.t.Add(b + 2); sand.t.Add(b + 1);
                sand.t.Add(b + 1); sand.t.Add(b + 2); sand.t.Add(b + 3);
            }
            sand.Spawn(root, "TankSand", IronFaunaMaterials.GetTerrain(P.ColosseumSand * 0.7f));
            var coralA = new MeshBuilder();
            var coralB = new MeshBuilder();
            var rocks = new MeshBuilder();
            for (int i = 0; i < 60; i++)
            {
                float a = Rand(rng, 0f, Mathf.PI * 2f), d = Rand(rng, 35f, 50f);
                Vector3 p = new Vector3(Mathf.Cos(a) * d, top - 0.5f, Mathf.Sin(a) * d);
                float s = Rand(rng, 0.6f, 2.4f);
                if (i % 3 == 0) rocks.Add(BrawlTerrain.RockMesh(rng.Next()), TRS(p, Quaternion.Euler(0f, Rand(rng, 0f, 360f), 0f), new Vector3(s * 2f, s * 1.2f, s * 1.6f)));
                else (i % 3 == 1 ? coralA : coralB).Add(ClamshellMeshFactory.TaperedPrism(s * 0.4f, s * 0.15f, s * 1.6f, 6), TRS(p + Vector3.up * s * 0.8f, Quaternion.Euler(Rand(rng, -20f, 20f), 0f, Rand(rng, -20f, 20f)), Vector3.one));
            }
            rocks.Spawn(root, "TankRocks", IronFaunaMaterials.GetTerrain(P.AquaDeep * 1.4f));
            coralA.Spawn(root, "CoralPink", Emissive(P.CoralPink, 0.6f, P.CoralPink));
            coralB.Spawn(root, "CoralOrange", Emissive(P.CoralOrange, 0.6f, P.CoralOrange));

            // kelp that sways, fish schools, sharks, a manta and a whale shark circling
            var tank = new GameObject("TankLife").transform;
            tank.SetParent(root, false);
            tank.position = new Vector3(0f, top, 0f);
            for (int i = 0; i < 28; i++)
            {
                float a = Rand(rng, 0f, Mathf.PI * 2f), d = Rand(rng, 38f, 52f), h = Rand(rng, 6f, 16f);
                var stalk = new GameObject("Kelp").transform;
                stalk.SetParent(tank, false);
                stalk.localPosition = new Vector3(Mathf.Cos(a) * d, -0.5f, Mathf.Sin(a) * d);
                VenueMotion.Piece(stalk, "Blade", PrimitiveType.Cube, new Vector3(0f, h * 0.5f, 0f), new Vector3(0.35f, h, 0.05f), P.KelpGreen, false, Quaternion.Euler(0f, Rand(rng, 0f, 180f), 0f));
                var sw = stalk.gameObject.AddComponent<Sway>();
                sw.degrees = Rand(rng, 4f, 9f); sw.speed = Rand(rng, 0.4f, 0.8f); sw.phase = Rand(rng, 0f, 6f); sw.axis = Vector3.right;
            }
            void Fish(string name, float scale, Color col, float r, float h, float speed, float phase, bool fin)
            {
                var f = new GameObject(name).transform;
                f.SetParent(tank, false);
                VenueMotion.Piece(f, "Body", PrimitiveType.Capsule, Vector3.zero, new Vector3(0.35f, 0.7f, 0.35f) * scale, col, false, Quaternion.Euler(90f, 0f, 0f));
                VenueMotion.Piece(f, "Tail", PrimitiveType.Cube, new Vector3(0f, 0f, -0.75f * scale), new Vector3(0.05f, 0.45f, 0.3f) * scale, col);
                if (fin) VenueMotion.Piece(f, "Fin", PrimitiveType.Cube, new Vector3(0f, 0.3f * scale, 0f), new Vector3(0.05f, 0.45f, 0.35f) * scale, col, false, Quaternion.Euler(-25f, 0f, 0f));
                var s = f.gameObject.AddComponent<SwimOrbit>();
                s.radius = r; s.height = h; s.speed = speed; s.phase = phase; s.bob = scale * 0.4f; s.wiggle = fin ? 4f : 12f;
            }
            for (int school = 0; school < 3; school++)
            {
                float r = Rand(rng, 37f, 46f), h = Rand(rng, 3f, 12f), sp = (school % 2 == 0 ? 1f : -1f) * Rand(rng, 0.12f, 0.2f), ph = Rand(rng, 0f, 6f);
                Color c = school == 1 ? P.CoralOrange : P.FishSilver;
                for (int k = 0; k < 14; k++)
                    Fish("Fish", Rand(rng, 0.6f, 0.9f), c, r + Rand(rng, -1.5f, 1.5f), h + Rand(rng, -1.5f, 1.5f), sp, ph + k * 0.035f + Rand(rng, -0.01f, 0.01f), false);
            }
            for (int k = 0; k < 3; k++) Fish("Shark", 4.2f, P.SteelBare, Rand(rng, 40f, 47f), Rand(rng, 5f, 13f), (k % 2 == 0 ? 1f : -1f) * Rand(rng, 0.05f, 0.08f), k * 2.1f, true);
            Fish("WhaleShark", 11f, P.AquaDeep * 1.6f, 47f, 15f, 0.025f, 1f, true);
            var manta = new GameObject("Manta").transform;
            manta.SetParent(tank, false);
            VenueMotion.Piece(manta, "Wings", PrimitiveType.Cube, Vector3.zero, new Vector3(5f, 0.2f, 2.6f), P.ShadowSlate);
            VenueMotion.Piece(manta, "Tail", PrimitiveType.Cube, new Vector3(0f, 0f, -2.6f), new Vector3(0.1f, 0.1f, 2.6f), P.ShadowSlate);
            var ms = manta.gameObject.AddComponent<SwimOrbit>(); ms.radius = 42f; ms.height = 9f; ms.speed = -0.05f; ms.bob = 1.4f; ms.wiggle = 2f;
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f + 0.3f, d = Rand(rng, 36f, 50f);
                Rising(root, "Bubbles", new Vector3(Mathf.Cos(a) * d, top - 0.5f, Mathf.Sin(a) * d), P.AquaGlass, 14f, 1.6f, 0.18f, 24f, true);
            }
            // caustic spotlights rippling down from the ceiling
            for (int i = 0; i < 3; i++)
            {
                float a = i / 3f * Mathf.PI * 2f;
                var s = SpotLight(root, "Caustic", new Vector3(Mathf.Cos(a) * 8f, top + 22f, Mathf.Sin(a) * 8f), new Vector3(Mathf.Cos(a) * 6f, top, Mathf.Sin(a) * 6f), P.AquaGlass, 18f, 40f, 70f);
                var fl = s.gameObject.AddComponent<LightFlicker>(); fl.baseIntensity = 18f; fl.amount = 0.3f; fl.speed = 1.2f; fl.drift = 3f;
            }
        }

        // ------------------------------------------------------------------ Car dealership
        private static void DressDealership(Transform root, float top, System.Random rng)
        {
            Floor(root, top - 0.04f, Lit(P.ShowroomTile, 0.5f, 0f));
            Ceiling(root, top + 11f, 46f, P.ShowroomTile * 0.8f);
            var panels = new MeshBuilder();
            for (int i = 0; i < 18; i++)
            {
                float a = i / 18f * Mathf.PI * 2f;
                foreach (float rr in new[] { 12f, 24f, 36f })
                    panels.Box(new Vector3(Mathf.Cos(a) * rr, top + 10.95f, Mathf.Sin(a) * rr), new Vector3(3.6f, 0.06f, 1.1f), -a * Mathf.Rad2Deg);
            }
            var pgo = panels.Spawn(root, "CeilingLights", Emissive(P.StageWhite, 1.1f, P.StageWhite));
            pgo.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            // glass curtain wall with the lot outside: rows of stock cars, flag poles, tube men, balloons
            PanelRing(root, "CurtainGlass", 44f, top, 11f, 40, 0.15f, Glass(P.AquaGlass, 0.12f), false);
            var mull = new MeshBuilder();
            for (int i = 0; i < 40; i++)
            {
                float a = i / 40f * Mathf.PI * 2f;
                mull.Box(new Vector3(Mathf.Cos(a) * 43.9f, top + 5.5f, Mathf.Sin(a) * 43.9f), new Vector3(0.25f, 11f, 0.25f), -a * Mathf.Rad2Deg);
            }
            for (int k = 1; k <= 2; k++) PanelRingInto(mull, 43.9f, top + k * 3.7f, 0.18f, 40);
            mull.Spawn(root, "Mullions", Lit(P.ShowroomTrim, 0.5f, 0.6f));
            var lot = new MeshBuilder();
            var lotGlass = new MeshBuilder();
            Color[] stock = { P.DealerRed, P.CobaltFront, P.ShirtWhite, P.ShadowSlate, P.HazardYellow, P.JungleFront };
            var lotCars = new MeshBuilder[stock.Length];
            for (int c = 0; c < stock.Length; c++) lotCars[c] = new MeshBuilder();
            for (int row = 0; row < 3; row++)
            for (int i = 0; i < 30; i++)
            {
                float a = (i + row * 0.5f) / 30f * Mathf.PI * 2f, d = 52f + row * 7f;
                Vector3 p = new Vector3(Mathf.Cos(a) * d, top, Mathf.Sin(a) * d);
                float yaw = -a * Mathf.Rad2Deg;
                lotCars[(i + row) % stock.Length].Box(p + Vector3.up * 0.75f, new Vector3(2f, 0.95f, 4.2f), yaw);
                lotGlass.Box(p + Vector3.up * 1.45f, new Vector3(1.7f, 0.6f, 2.1f), yaw);
            }
            for (int c = 0; c < stock.Length; c++) lotCars[c].Spawn(root, "LotCars", Lit(stock[c], 0.7f, 0.5f));
            lotGlass.Spawn(root, "LotCarGlass", Lit(P.CityGlass, 0.8f, 0.2f));
            for (int i = 0; i < 12; i++)
            {
                float a = i / 12f * Mathf.PI * 2f;
                lot.Box(new Vector3(Mathf.Cos(a) * 48f, top + 6f, Mathf.Sin(a) * 48f), new Vector3(0.2f, 12f, 0.2f), 0f);
            }
            lot.Spawn(root, "FlagPoles", Lit(P.SteelBare, 0.6f, 0.8f));
            var flags = new GameObject("Flags").transform;
            flags.SetParent(root, false);
            for (int i = 0; i < 12; i++)
            {
                float a = i / 12f * Mathf.PI * 2f;
                var piv = new GameObject("Flag").transform;
                piv.SetParent(flags, false);
                piv.position = new Vector3(Mathf.Cos(a) * 48f, top + 11.2f, Mathf.Sin(a) * 48f);
                VenueMotion.Piece(piv, "Cloth", PrimitiveType.Cube, new Vector3(1f, 0f, 0f), new Vector3(2f, 1.2f, 0.03f), i % 2 == 0 ? P.DealerRed : P.DealerBlue);
                var sw = piv.gameObject.AddComponent<Sway>(); sw.axis = Vector3.up; sw.degrees = 25f; sw.speed = 1.6f; sw.phase = i;
            }
            for (int i = 0; i < 4; i++)
            {
                float a = (i + 0.5f) / 4f * Mathf.PI * 2f;
                TubeMan(root, new Vector3(Mathf.Cos(a) * 47f, top, Mathf.Sin(a) * 47f), i % 2 == 0 ? P.DealerRed : P.HazardYellow);
            }
            // balloon bunches by the showroom kerb, pennant strings under the ceiling
            for (int i = 0; i < 10; i++)
            {
                float a = (i + 0.5f) / 10f * Mathf.PI * 2f;
                var bunch = new GameObject("Balloons").transform;
                bunch.SetParent(root, false);
                bunch.position = new Vector3(Mathf.Cos(a) * 31f, top, Mathf.Sin(a) * 31f);
                for (int k = 0; k < 5; k++)
                {
                    Color bc = k % 3 == 0 ? P.DealerRed : k % 3 == 1 ? P.DealerBlue : P.ShirtWhite;
                    Vector3 off = new Vector3(Rand(rng, -0.6f, 0.6f), Rand(rng, 3.2f, 4.4f), Rand(rng, -0.6f, 0.6f));
                    VenueMotion.Piece(bunch, "String", PrimitiveType.Cube, off * 0.5f, new Vector3(0.015f, off.y, 0.015f), P.ShirtWhite);
                    VenueMotion.Piece(bunch, "Balloon", PrimitiveType.Sphere, off, new Vector3(0.55f, 0.65f, 0.55f), bc);
                }
                var sw = bunch.gameObject.AddComponent<Sway>(); sw.degrees = 4f; sw.speed = 0.7f; sw.phase = i;
            }
            var pennant = new MeshBuilder();
            var pennantB = new MeshBuilder();
            for (int line = 0; line < 8; line++)
            {
                float a = line / 8f * Mathf.PI * 2f;
                for (int k = 1; k < 20; k++)
                {
                    float t = k / 20f, rr = t * 40f;
                    float y = top + 10.6f - Mathf.Sin(t * Mathf.PI) * 1.4f - 0.25f;
                    (k % 2 == 0 ? pennant : pennantB).Box(new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr), new Vector3(0.6f, 0.5f, 0.02f), -a * Mathf.Rad2Deg);
                }
            }
            pennant.Spawn(root, "PennantsRed", Lit(P.DealerRed, 0.2f, 0f)).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            pennantB.Spawn(root, "PennantsBlue", Lit(P.DealerBlue, 0.2f, 0f)).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            // signs on the glass band, facing in
            string[] words = { "PRESTIGE AUTO", "0% APR!", "NO REFUNDS", "SALE SALE SALE" };
            for (int i = 0; i < 4; i++)
            {
                float a = i / 4f * Mathf.PI * 2f + 0.39f;
                Vector3 pos = new Vector3(Mathf.Cos(a) * 43.2f, top + 9.2f, Mathf.Sin(a) * 43.2f);
                Sign(root, words[i], pos, Quaternion.LookRotation(new Vector3(pos.x, 0f, pos.z)), 2.2f, i == 0 ? P.DealerBlue : P.DealerRed);
            }
            // the furious sales team, packed shoulder to shoulder round the ring
            var staff = BrawlCrowd.Ring(root, BrawlCrowd.Style.Employees, 29.5f, 2, 34, 1.3f, (x, z, row) => top, rng);
            staff.transform.position = Vector3.zero;
            for (int i = 0; i < 4; i++)
            {
                float a = (i + 0.5f) / 4f * Mathf.PI * 2f;
                PointLight(root, "ShowroomLight", new Vector3(Mathf.Cos(a) * 16f, top + 9f, Mathf.Sin(a) * 16f), P.StageWhite, 2f, 26f);
            }
        }

        private static void PanelRingInto(MeshBuilder mb, float radius, float y, float size, int segs)
        {
            float segLen = 2f * Mathf.PI * radius / segs + 0.05f;
            for (int i = 0; i < segs; i++)
            {
                float a = (i + 0.5f) / segs * Mathf.PI * 2f;
                mb.Box(new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius), new Vector3(segLen, size, size), -a * Mathf.Rad2Deg + 90f);
            }
        }

        private static void TubeMan(Transform root, Vector3 pos, Color col)
        {
            var baseT = new GameObject("TubeMan").transform;
            baseT.SetParent(root, false);
            baseT.position = pos;
            VenueMotion.Piece(baseT, "Blower", PrimitiveType.Cylinder, new Vector3(0f, 0.3f, 0f), new Vector3(1f, 0.3f, 1f), P.ShowroomTrim);
            var segs = new Transform[5];
            Transform parent = baseT;
            float y = 0.6f;
            for (int i = 0; i < segs.Length; i++)
            {
                var s = new GameObject("Seg" + i).transform;
                s.SetParent(parent, false);
                s.localPosition = new Vector3(0f, y, 0f);
                VenueMotion.Piece(s, "Tube", PrimitiveType.Cylinder, new Vector3(0f, 0.6f, 0f), new Vector3(0.7f, 0.6f, 0.7f), col);
                segs[i] = s;
                parent = s;
                y = 1.2f;
            }
            VenueMotion.Piece(segs[4], "Face", PrimitiveType.Sphere, new Vector3(0f, 1.4f, 0f), new Vector3(0.75f, 0.75f, 0.75f), col);
            VenueMotion.Piece(segs[4], "Eyes", PrimitiveType.Cube, new Vector3(0f, 1.5f, 0.34f), new Vector3(0.4f, 0.1f, 0.05f), P.ShirtWhite);
            var arms = new Transform[2];
            for (int k = 0; k < 2; k++)
            {
                var arm = new GameObject(k == 0 ? "ArmL" : "ArmR").transform;
                arm.SetParent(segs[3], false);
                arm.localPosition = new Vector3(k == 0 ? -0.35f : 0.35f, 0.9f, 0f);
                VenueMotion.Piece(arm, "Sleeve", PrimitiveType.Cylinder, new Vector3(k == 0 ? -0.8f : 0.8f, 0f, 0f), new Vector3(0.3f, 0.8f, 0.3f), col, false, Quaternion.Euler(0f, 0f, 90f));
                arms[k] = arm;
            }
            var tm = baseT.gameObject.AddComponent<TubeMan>();
            tm.segments = segs;
            tm.arms = arms;
        }

        // ------------------------------------------------------------------ Underground fight club
        private static void DressFightClub(Transform root, float top, System.Random rng)
        {
            Floor(root, top - 0.04f, IronFaunaMaterials.GetTerrain(P.ClubConcrete * 0.8f));
            Ceiling(root, top + 8.8f, 60f, P.ClubConcrete * 0.45f);
            PanelRing(root, "BasementWalls", 44f, top - 0.1f, 9.2f, 16, 1f, IronFaunaMaterials.GetTerrain(P.ClubConcrete));
            var pillars = new MeshBuilder();
            var pipes = new MeshBuilder();
            for (int i = 0; i < 16; i++)
            {
                float a = (i + 0.5f) / 16f * Mathf.PI * 2f;
                pillars.Box(new Vector3(Mathf.Cos(a) * 36f, top + 4.4f, Mathf.Sin(a) * 36f), new Vector3(1.2f, 8.8f, 1.2f), -a * Mathf.Rad2Deg);
            }
            for (int i = 0; i < 6; i++)
            {
                float z = -30f + i * 12f + Rand(rng, -2f, 2f);
                pipes.Box(new Vector3(0f, top + 8.2f - (i % 2) * 0.5f, z), new Vector3(86f, 0.35f, 0.35f), 0f);
            }
            pipes.Box(new Vector3(6f, top + 7.9f, 0f), new Vector3(1.4f, 0.8f, 86f), 0f);   // air duct
            pillars.Spawn(root, "Pillars", IronFaunaMaterials.GetTerrain(P.ClubConcrete * 0.9f));
            pipes.Spawn(root, "Pipes", Lit(P.FoundryRust, 0.35f, 0.5f)).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            // pallets and crates for the back rows to stand on
            var pallets = new MeshBuilder();
            for (int row = 1; row <= 2; row++)
            for (int i = 0; i < 28; i++)
            {
                float a = (i + 0.5f) / 28f * Mathf.PI * 2f, d = 29.4f + row * 1.25f;
                pallets.Box(new Vector3(Mathf.Cos(a) * d, top + row * 0.225f, Mathf.Sin(a) * d), new Vector3(2.4f, row * 0.45f, 1.2f), -a * Mathf.Rad2Deg + 90f);
            }
            pallets.Spawn(root, "Pallets", IronFaunaMaterials.GetTerrain(P.SiteMud));
            BrawlCrowd.Ring(root, BrawlCrowd.Style.Rowdy, 29.4f, 3, 36, 1.25f, (x, z, row) => top + row * 0.45f, rng);
            // bare bulbs on long flexes, swinging
            for (int i = 0; i < 7; i++)
            {
                float a = i / 6f * Mathf.PI * 2f, d = i == 6 ? 0f : 9f;
                var piv = new GameObject("BulbPivot").transform;
                piv.SetParent(root, false);
                piv.position = new Vector3(Mathf.Cos(a) * d, top + 8.6f, Mathf.Sin(a) * d);
                VenueMotion.Piece(piv, "Flex", PrimitiveType.Cube, new Vector3(0f, -1.1f, 0f), new Vector3(0.03f, 2.2f, 0.03f), P.DarkIron);
                VenueMotion.Piece(piv, "Shade", PrimitiveType.Cylinder, new Vector3(0f, -2.25f, 0f), new Vector3(0.7f, 0.08f, 0.7f), P.GunmetalFrame);
                VenueMotion.Piece(piv, "Bulb", PrimitiveType.Sphere, new Vector3(0f, -2.45f, 0f), Vector3.one * 0.22f, P.ClubBulb, true);
                var lgo = new GameObject("BulbLight");
                lgo.transform.SetParent(piv, false);
                lgo.transform.localPosition = new Vector3(0f, -2.6f, 0f);
                var l = lgo.AddComponent<Light>();
                l.type = LightType.Point; l.color = P.ClubBulb; l.intensity = i == 6 ? 7f : 4.5f; l.range = 16f; l.shadows = LightShadows.None;
                var fl = lgo.AddComponent<LightFlicker>(); fl.baseIntensity = l.intensity; fl.amount = 0.12f; fl.speed = 6f;
                var sw = piv.gameObject.AddComponent<Sway>(); sw.degrees = 5f; sw.speed = Rand(rng, 0.6f, 1f); sw.phase = i; sw.axis = i % 2 == 0 ? Vector3.right : Vector3.forward;
            }
            Sign(root, "FIGHT NIGHT", new Vector3(0f, top + 5.5f, 43.2f), Quaternion.Euler(0f, 0f, 0f), 2.6f, P.CityNeonPink);
            Sign(root, "NO RULES", new Vector3(0f, top + 5.5f, -43.2f), Quaternion.Euler(0f, 180f, 0f), 2.2f, P.CyanEnergy);
            Rising(root, "CigSmokeA", new Vector3(31f, top + 1.6f, 4f), P.ClubHaze * 1.6f, 4f, 0.5f, 1.2f, 6f, false);
            Rising(root, "CigSmokeB", new Vector3(-30f, top + 1.6f, -9f), P.ClubHaze * 1.6f, 4f, 0.5f, 1.2f, 6f, false);
        }

        // ------------------------------------------------------------------ Roman colosseum
        private static void DressColosseum(Transform root, float top, System.Random rng)
        {
            Floor(root, top - 0.06f, IronFaunaMaterials.GetTerrain(P.ColosseumSand));
            const float boxStart = 78f, boxEnd = 102f;   // emperor's box (degrees)
            // seating tiers (cavea): front rows hold the animated crowd, the upper rows a painted crowd mass
            var tiers = new MeshBuilder();
            var crowdMass = new MeshBuilder();
            for (int s = 0; s < 14; s++)
            {
                float rr = 31f + s * 2.6f, y = top + 2.6f + s * 1.5f;
                for (int i = 0; i < 64; i++)
                {
                    float a = (i + 0.5f) / 64f * Mathf.PI * 2f;
                    float segLen = 2f * Mathf.PI * rr / 64f + 0.05f;
                    tiers.Box(new Vector3(Mathf.Cos(a) * (rr + 1.3f), y - 0.75f - 4f, Mathf.Sin(a) * (rr + 1.3f)), new Vector3(segLen, 9.5f, 2.6f), -a * Mathf.Rad2Deg + 90f);
                    float deg = a * Mathf.Rad2Deg;
                    if (s >= 4 && !(deg >= boxStart && deg <= boxEnd))
                        crowdMass.Box(new Vector3(Mathf.Cos(a) * (rr + 0.4f), y + 0.6f, Mathf.Sin(a) * (rr + 0.4f)), new Vector3(segLen, 1.2f, 0.8f), -a * Mathf.Rad2Deg + 90f, 0.7f);
                }
            }
            tiers.Spawn(root, "Cavea", IronFaunaMaterials.GetTerrain(P.ColosseumStone));
            crowdMass.Spawn(root, "CrowdMass", CrowdMassMaterial());
            BrawlCrowd.Ring(root, BrawlCrowd.Style.Romans, 31.4f, 4, 40, 2.6f, (x, z, row) => top + 2.6f + row * 1.5f, rng, boxStart, boxEnd);
            // outer wall: three storeys of arcades
            var arcade = new MeshBuilder();
            var arches = new MeshBuilder();
            const int bays = 72;
            float ro = 31f + 14f * 2.6f + 2f;
            for (int i = 0; i < bays; i++)
            {
                float a = (i + 0.5f) / bays * Mathf.PI * 2f, yaw = -a * Mathf.Rad2Deg + 90f;
                float bw = 2f * Mathf.PI * ro / bays;
                Vector3 c = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * ro;
                for (int st = 0; st < 3; st++)
                {
                    float y0 = top + st * 10f;
                    arcade.Box(c + Vector3.up * (y0 + 4f), new Vector3(bw * 0.28f, 8f, 2.4f), yaw);              // pier
                    arcade.Box(c + Vector3.up * (y0 + 9f), new Vector3(bw, 2f, 2.6f), yaw);                      // entablature
                    arches.Box(c + Vector3.up * (y0 + 4f), new Vector3(bw * 0.72f, 8f, 1.6f), yaw);              // dark opening
                }
                arcade.Box(c + Vector3.up * (top + 32f), new Vector3(bw, 4f, 2.4f), yaw);                        // attic
            }
            arcade.Spawn(root, "Arcades", IronFaunaMaterials.GetTerrain(P.ColosseumStone));
            arches.Spawn(root, "ArchShadows", Lit(P.ColosseumShade * 0.5f, 0.05f, 0f));
            // velarium sails and banners
            var sailA = new MeshBuilder();
            var sailB = new MeshBuilder();
            for (int i = 0; i < 48; i++)
            {
                float a = (i + 0.5f) / 48f * Mathf.PI * 2f;
                float deg = a * Mathf.Rad2Deg;
                if (deg > 200f && deg < 330f) continue;   // open to the sun on one side
                Vector3 c = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (ro - 8f);
                (i % 2 == 0 ? sailA : sailB).Add(ClamshellMeshFactory.BeveledBox(new Vector3(2f * Mathf.PI * (ro - 8f) / 48f, 0.08f, 16f), 0.02f),
                    TRS(c + Vector3.up * (top + 33f), Quaternion.Euler(0f, -a * Mathf.Rad2Deg + 90f, 0f) * Quaternion.Euler(-14f, 0f, 0f), Vector3.one));
            }
            sailA.Spawn(root, "VelariumA", Lit(P.ShirtWhite, 0.1f, 0f));
            sailB.Spawn(root, "VelariumB", Lit(P.CrimsonFront, 0.1f, 0f));
            var banners = new MeshBuilder();
            for (int i = 0; i < 16; i++)
            {
                float a = (i + 0.5f) / 16f * Mathf.PI * 2f, deg = a * Mathf.Rad2Deg;
                if (deg >= boxStart && deg <= boxEnd) continue;
                banners.Box(new Vector3(Mathf.Cos(a) * 30.9f, top + 1.6f, Mathf.Sin(a) * 30.9f), new Vector3(1.6f, 3.2f, 0.06f), -a * Mathf.Rad2Deg + 90f);
            }
            banners.Spawn(root, "Banners", Lit(P.ImperialPurple, 0.2f, 0f));
            // the emperor's box
            float ea = 90f * Mathf.Deg2Rad;
            Vector3 eb = new Vector3(Mathf.Cos(ea), 0f, Mathf.Sin(ea)) * 34f;
            var box = new MeshBuilder();
            box.Box(eb + Vector3.up * (top + 2.5f), new Vector3(12f, 5f, 6f), 0f);
            for (int k = -2; k <= 2; k++) box.Box(eb + new Vector3(k * 2.6f, top + 8.5f, -2.4f), new Vector3(0.6f, 7f, 0.6f), 0f);
            box.Spawn(root, "EmperorsBox", IronFaunaMaterials.GetTerrain(P.OffWhitePanel));
            var canopy = new MeshBuilder();
            canopy.Box(eb + Vector3.up * (top + 12.2f), new Vector3(13f, 0.4f, 7f), 0f);
            canopy.Spawn(root, "EmperorsCanopy", Lit(P.ImperialPurple, 0.2f, 0f));
            var trim = new MeshBuilder();
            trim.Box(eb + new Vector3(0f, top + 5.1f, -3f), new Vector3(12.2f, 0.4f, 0.3f), 0f);
            trim.Box(eb + new Vector3(0f, top + 11.8f, -3.4f), new Vector3(13.2f, 0.5f, 0.3f), 0f);
            trim.Spawn(root, "EmperorsGold", Lit(P.GoldTrim, 0.7f, 0.9f));
            // braziers round the podium (fire + flickering light on some)
            for (int i = 0; i < 8; i++)
            {
                float a = (i + 0.5f) / 8f * Mathf.PI * 2f;
                Vector3 p = new Vector3(Mathf.Cos(a) * 30.2f, top, Mathf.Sin(a) * 30.2f);
                VenueMotion.Piece(root, "BrazierStand", PrimitiveType.Cylinder, p + Vector3.up * 1.2f, new Vector3(0.3f, 1.2f, 0.3f), P.GoldTrim);
                VenueMotion.Piece(root, "BrazierBowl", PrimitiveType.Cylinder, p + Vector3.up * 2.5f, new Vector3(1.2f, 0.18f, 1.2f), P.DarkIron);
                Rising(root, "BrazierFire", p + Vector3.up * 2.6f, P.PlasmaFlame, 30f, 1.6f, 0.5f, 2f, true);
                if (i % 2 == 0)
                {
                    var l = PointLight(root, "BrazierLight", p + Vector3.up * 3.2f, P.PlasmaFlame, 3f, 12f);
                    var fl = l.gameObject.AddComponent<LightFlicker>(); fl.baseIntensity = 3f; fl.amount = 0.35f; fl.speed = 5f;
                }
            }
        }

        private static Material _crowdMass;

        private static Material CrowdMassMaterial()
        {
            if (_crowdMass != null) return _crowdMass;
            const int S = 64;
            var px = new Color32[S * S];
            Color[] cols = { P.ShirtWhite, P.CrimsonFront, P.ImperialPurple, P.GoldTrim, P.CoachSkin, P.CoachSkinDark, P.ColosseumShade };
            for (int j = 0; j < S; j++)
            for (int i = 0; i < S; i++)
            {
                int cell = Mathf.FloorToInt(Hash(i / 2, j / 3, 61) * cols.Length);
                Color c = cols[Mathf.Clamp(cell, 0, cols.Length - 1)] * (0.65f + 0.35f * Hash(i, j, 62));
                if ((j % 3) == 2) c = P.ColosseumShade * 0.6f;
                c.a = 1f;
                px[j * S + i] = c;
            }
            var t = new Texture2D(S, S, TextureFormat.RGBA32, true) { name = "IF_CrowdMass", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point, hideFlags = HideFlags.DontSave };
            t.SetPixels32(px);
            t.Apply(true, true);
            _crowdMass = Lit(P.StageWhite, 0.1f, 0f);
            Owned.Remove(_crowdMass);
            _crowdMass.SetTexture("_BaseMap", t);
            _crowdMass.mainTexture = t;
            return _crowdMass;
        }

        // ================================================================== menu previews
        private static void VenuePreviewSkyline(BrawlStageId stage, float[] skyline, bool[] lit, System.Random rng, int W)
        {
            switch (stage)
            {
                case BrawlStageId.MainStreet:
                    for (int x = 0; x < W; x++)
                    {
                        float t = Mathf.Abs(x / (float)W - 0.5f) * 2f;   // buildings frame the avenue, the vista stays open
                        skyline[x] = t < 0.15f ? 0.04f : 0.08f + t * 0.4f + ((x / 18) % 3) * 0.02f;
                        lit[x] = t > 0.15f && (x % 5) < 2;
                    }
                    break;
                case BrawlStageId.ConstructionSite:
                    for (int x = 0; x < W; x++) skyline[x] = 0.05f + ((x / 30) % 2) * 0.02f;
                    for (int x = 60; x < 64; x++) skyline[x] = 0.55f;                       // crane mast
                    for (int x = 60; x < 260; x++) skyline[x] = Mathf.Max(skyline[x], (x > 63 && x < 260) ? 0f : 0.55f);
                    for (int x = 250; x < 330; x++) skyline[x] = Mathf.Max(skyline[x], 0.28f);   // steel frame
                    break;
                case BrawlStageId.SkyscraperRooftop:
                    for (int x = 0; x < W;)
                    {
                        int bw = rng.Next(10, 26);
                        float h = 0.02f + Mathf.Pow((float)rng.NextDouble(), 2.5f) * 0.45f;
                        for (int i = 0; i < bw && x < W; i++, x++) { skyline[x] = h; lit[x] = (i % 3) == 1; }
                        x += rng.Next(3, 9);
                    }
                    break;
                case BrawlStageId.Aquarium:
                    for (int x = 0; x < W; x++) { skyline[x] = 0.6f; lit[x] = rng.NextDouble() < 0.05; }
                    break;
                case BrawlStageId.CarDealership:
                    for (int x = 0; x < W; x++) { skyline[x] = 0.14f; lit[x] = (x % 7) == 0; }
                    for (int k = 0; k < 3; k++) { int c = rng.Next(30, W - 30); for (int x = c; x < c + 4; x++) skyline[x] = 0.3f; }
                    break;
                case BrawlStageId.FightClub:
                    for (int x = 0; x < W; x++) { skyline[x] = 0.62f; lit[x] = (x % 64) < 3; }
                    break;
                default:
                    for (int x = 0; x < W; x++)
                    {
                        float t = Mathf.Abs(x / (float)W - 0.5f) * 2f;
                        skyline[x] = 0.12f + t * t * 0.2f;
                        lit[x] = ((x / 6) % 2 == 0) && t > 0.2f;
                    }
                    break;
            }
        }

        private static Color VenuePreviewLit(BrawlStageId stage)
        {
            switch (stage)
            {
                case BrawlStageId.Aquarium: return P.FishSilver;
                case BrawlStageId.FightClub: return P.ClubBulb;
                case BrawlStageId.RomanColosseum: return P.ColosseumShade * 0.5f;
                case BrawlStageId.CarDealership: return P.DealerRed;
                default: return P.CityWindow;
            }
        }
    }
}
