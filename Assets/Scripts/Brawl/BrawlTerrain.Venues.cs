using UnityEngine;
using IronFauna.Clamshell;
using IronFauna.Core;
using P = IronFauna.Core.IronFaunaPalette;

namespace IronFauna.Brawl
{
    /// <summary>
    /// The seven venues (owner 2026-11-29: "add a city level like city street, construction site, roof top of a sky
    /// scraper, one in an aquarium, one at a dealership with angry employees surrounding in a circle, an illegal fight
    /// club, a roman colosseum"): names, ground shape, arena-wall style and destructible props. Their look, backdrop,
    /// crowds and lights are in BrawlStageLook.Venues.cs.
    /// Layout rules shared with the other stages: clear fighting floor r &lt; 14 m, cover ring ~18.5 m, decoration band
    /// 21-25 m, arena wall at 0.82 x 34 = 27.9 m. Venues are flat to the edge of the ground mesh (no cliff) except the
    /// skyscraper roof, which ends in a sheer drop.
    /// </summary>
    public static partial class BrawlTerrain
    {
        public static bool IsVenue(BrawlStageId stage) => (int)stage >= (int)BrawlStageId.MainStreet;

        /// <summary>Indoor venues: a ceiling, artificial light and no sky.</summary>
        public static bool IsIndoor(BrawlStageId stage) =>
            stage == BrawlStageId.Aquarium || stage == BrawlStageId.CarDealership || stage == BrawlStageId.FightClub;

        private static string VenueName(BrawlStageId stage)
        {
            switch (stage)
            {
                case BrawlStageId.MainStreet: return "MAIN STREET";
                case BrawlStageId.ConstructionSite: return "CONSTRUCTION SITE";
                case BrawlStageId.SkyscraperRooftop: return "SKYSCRAPER ROOFTOP";
                case BrawlStageId.Aquarium: return "DEEP BLUE AQUARIUM";
                case BrawlStageId.CarDealership: return "PRESTIGE AUTO DEALERSHIP";
                case BrawlStageId.FightClub: return "UNDERGROUND FIGHT CLUB";
                default: return "ROMAN COLOSSEUM";
            }
        }

        private static void VenueColors(BrawlStageId stage, out Color ground, out Color rock, out Color rim, out Color sky, out Color sun)
        {
            switch (stage)
            {
                case BrawlStageId.MainStreet:
                    ground = P.CityAsphalt; rock = P.CityConcrete; rim = P.StorefrontBrick; sky = P.StreetDuskHorizon; sun = P.StreetDuskHorizon; break;
                case BrawlStageId.ConstructionSite:
                    ground = P.SiteGravel; rock = P.SiteConcrete; rim = P.SiteMud; sky = P.SiteSkyHorizon; sun = P.SunWarm; break;
                case BrawlStageId.SkyscraperRooftop:
                    ground = P.RoofConcrete; rock = P.GunmetalFrame; rim = P.DarkIron; sky = P.RoofSkyHorizon; sun = P.RoofSkyHorizon; break;
                case BrawlStageId.Aquarium:
                    ground = P.AquaTile; rock = P.AquaWater; rim = P.AquaDeep; sky = P.IndoorFogAqua; sun = P.AquaGlass; break;
                case BrawlStageId.CarDealership:
                    ground = P.ShowroomTile; rock = P.ShowroomTrim; rim = P.DealerRed; sky = P.IndoorFogShowroom; sun = P.StageWhite; break;
                case BrawlStageId.FightClub:
                    ground = P.ClubConcrete; rock = P.DarkIron; rim = P.ClubHaze; sky = P.ClubHaze; sun = P.ClubBulb; break;
                default:
                    ground = P.ColosseumSand; rock = P.ColosseumStone; rim = P.ColosseumShade; sky = P.ColosseumSkyHorizon; sun = P.SunWarm; break;
            }
        }

        /// <summary>Absolute ground height of a venue (no rim cliff except the roof's sheer drop).</summary>
        private static float VenueHeight(BrawlStageId stage, float x, float z, float r, float fbm, float top)
        {
            switch (stage)
            {
                case BrawlStageId.MainStreet:
                {
                    // a long avenue along X; sidewalks step up 18 cm either side
                    float kerb = Mathf.Clamp01((Mathf.Abs(z) - 7.3f) / 0.25f);
                    return top + kerb * 0.18f + fbm * 0.03f;
                }
                case BrawlStageId.ConstructionSite:
                {
                    // graded flat pad in the middle, gravel heaps and ruts outside it
                    float outer = Mathf.Clamp01((r - 0.48f) / 0.3f);
                    float heaps = Mathf.Max(0f, Mathf.PerlinNoise(x * 0.11f + 3f, z * 0.11f + 7f) - 0.45f) * 5f;
                    return top + fbm * 0.35f + outer * outer * heaps;
                }
                case BrawlStageId.SkyscraperRooftop:
                {
                    // dead flat roof slab, then a sheer drop past the parapet line
                    if (r > 0.9f) return top - 320f * Mathf.Clamp01((r - 0.9f) / 0.02f);
                    return top;
                }
                case BrawlStageId.RomanColosseum:
                    return top + fbm * 0.28f;   // raked sand
                default:
                    return top;                 // aquarium gallery, showroom, basement: flat floors
            }
        }

        // ------------------------------------------------------------------ arena wall per venue
        public struct WallStyle
        {
            public float height, barStart, barGap, postHeight;
            public int barCount;
            public Color panel, trim, stripe, bars;
            public bool barsGlow, beacons, chainLink;
        }

        public static WallStyle WallStyleFor(BrawlStageId stage)
        {
            var w = new WallStyle
            {
                height = WallHeight, barStart = 1.4f, barGap = 1.75f, postHeight = FenceHeight, barCount = 3,
                panel = P.GunmetalFrame, trim = P.DarkIron, stripe = P.HazardYellow, bars = P.CyanEnergy, barsGlow = true, beacons = true,
            };
            switch (stage)
            {
                case BrawlStageId.ConstructionSite:
                    w.panel = P.SiteConcrete; w.stripe = P.SiteOrange; w.bars = P.SiteOrange; w.height = 2.4f; break;
                case BrawlStageId.SkyscraperRooftop:
                    // glass safety parapet with a lit rail
                    w.height = 1.25f; w.panel = P.RoofConcrete; w.stripe = P.AviationRed; w.bars = P.AquaGlass; w.barStart = 0.6f; w.barGap = 1.2f; w.barCount = 4; break;
                case BrawlStageId.Aquarium:
                    w.height = 1.0f; w.panel = P.AquaTile; w.trim = P.AquaDeep; w.stripe = P.AquaGlass; w.bars = P.AquaGlass; w.barStart = 0.5f; w.barGap = 0.9f; w.barCount = 2; w.postHeight = 1.4f; break;
                case BrawlStageId.CarDealership:
                    // low showroom kerb + red barrier ropes so the staff ring is in full view
                    w.height = 0.8f; w.panel = P.ShowroomTrim; w.trim = P.ShowroomTrim; w.stripe = P.DealerRed; w.bars = P.DealerRed; w.barsGlow = false;
                    w.barStart = 0.25f; w.barGap = 0.5f; w.barCount = 2; w.postHeight = 1.2f; w.beacons = false; break;
                case BrawlStageId.FightClub:
                    // chain-link cage on a low kerb
                    w.height = 0.7f; w.panel = P.ClubConcrete; w.trim = P.DarkIron; w.stripe = P.ClubBulb; w.bars = P.SteelBare; w.barsGlow = false;
                    w.barStart = 0.2f; w.barGap = 1.6f; w.barCount = 4; w.beacons = false; w.chainLink = true; break;
                case BrawlStageId.RomanColosseum:
                    // the podium wall of the arena floor, gilded rail
                    w.height = 2.2f; w.panel = P.ColosseumStone; w.trim = P.ColosseumShade; w.stripe = P.ImperialPurple; w.bars = P.GoldTrim; w.barsGlow = false;
                    w.barStart = 0.9f; w.barGap = 2f; w.barCount = 2; w.postHeight = 3f; w.beacons = false; break;
                case BrawlStageId.MainStreet:
                    w.panel = P.CityConcrete; w.height = 1.6f; w.stripe = P.OffWhitePanel; w.bars = P.HazardYellow; w.barStart = 0.8f; w.barGap = 1.4f; break;
            }
            return w;
        }

        /// <summary>Height of the arena wall's panel above the ground on a stage (coach booths stand just above it).</summary>
        public static float WallHeightFor(BrawlStageId stage) => WallStyleFor(stage).height;

        // ------------------------------------------------------------------ destructible props
        private static Vector3 OnGround(float x, float z, float lift = 0f)
        {
            Vector3 p = new Vector3(x, 0f, z);
            p.y = (TryTerrain(p + Vector3.up * 25f, out float gy) ? gy : 0f) + lift;
            return p;
        }

        private static BreakableProp Prop(Transform arena, string name, float x, float z, Vector3 size, Color col, float yaw, float mass = 60f, bool anchored = true, Vector3Int? pieces = null)
        {
            var p = BreakableProp.Create(arena, name, OnGround(x, z, size.y * 0.5f - 0.02f), size, col, mass, anchored, pieces ?? new Vector3Int(2, 2, 2));
            p.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return p;
        }

        private static void Detail(Transform parent, string name, Vector3 localPos, Vector3 size, Color col, bool glow = false)
        {
            ClamshellParts.Spawn(parent, name, ClamshellMeshFactory.BeveledBox(size, Mathf.Min(0.03f, size.x * 0.1f)), localPos, Quaternion.identity, col, glow);
        }

        private static BreakableProp Car(Transform arena, float x, float z, float yaw, Color col)
        {
            var car = Prop(arena, "Car", x, z, new Vector3(2.1f, 0.95f, 4.3f), col, yaw, 85f, false, new Vector3Int(2, 2, 3));
            car.transform.position += Vector3.up * 0.25f;   // on its wheels
            Detail(car.transform, "Cabin", new Vector3(0f, 0.76f, -0.15f), new Vector3(1.78f, 0.66f, 2.2f), P.CityGlass);
            Detail(car.transform, "Headlights", new Vector3(0f, 0.12f, 2.16f), new Vector3(1.6f, 0.2f, 0.1f), P.HazardYellow, true);
            Detail(car.transform, "Taillights", new Vector3(0f, 0.12f, -2.16f), new Vector3(1.6f, 0.2f, 0.1f), P.CrimsonFront, true);
            for (int i = 0; i < 4; i++)
                Detail(car.transform, "Wheel", new Vector3(i < 2 ? -1.02f : 1.02f, -0.45f, i % 2 == 0 ? 1.35f : -1.35f), new Vector3(0.28f, 0.62f, 0.62f), P.ShadowSlate);
            return car;
        }

        private static void PopulateVenue(Transform arena, BrawlStageId stage, System.Random rng)
        {
            float R(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
            switch (stage)
            {
                case BrawlStageId.MainStreet:
                {
                    Color[] paint = { P.CrimsonFront, P.CobaltFront, P.HazardYellow, P.OffWhitePanel, P.JungleFront, P.ShadowSlate };
                    // cars parked along both kerbs, nose to tail, leaving the middle of the avenue open
                    for (int i = 0; i < 8; i++)
                    {
                        float x = (i % 2 == 0 ? 1f : -1f) * (13f + (i / 2) * 5.2f);
                        float z = (i / 2) % 2 == 0 ? 5.9f : -5.9f;
                        if (Mathf.Abs(x) > 25f) continue;
                        Car(arena, x, z, 90f + (z > 0 ? 0f : 180f), paint[rng.Next(paint.Length)]);
                    }
                    // street furniture on the sidewalks: lamp posts, a bus shelter, hydrants, newspaper boxes
                    for (int i = -2; i <= 2; i++)
                    {
                        foreach (float zs in new[] { 8.6f, -8.6f })
                        {
                            var post = Prop(arena, "LampPost", i * 9f, zs, new Vector3(0.32f, 5.6f, 0.32f), P.GunmetalFrame, 0f, 120f, true, new Vector3Int(1, 4, 1));
                            Detail(post.transform, "LampHead", new Vector3(0f, 2.85f, zs > 0 ? -0.6f : 0.6f), new Vector3(0.5f, 0.22f, 1.3f), P.ClubBulb, true);
                        }
                    }
                    var shelter = Prop(arena, "BusShelter", 18f, 10.6f, new Vector3(4.4f, 2.6f, 1.6f), P.CityGlass, 0f, 40f, true, new Vector3Int(4, 2, 1));
                    Detail(shelter.transform, "ShelterRoof", new Vector3(0f, 1.35f, 0f), new Vector3(4.6f, 0.14f, 1.9f), P.GunmetalFrame);
                    Detail(shelter.transform, "AdPanel", new Vector3(2.1f, 0f, 0f), new Vector3(0.08f, 1.8f, 1.2f), P.CityNeonPink, true);
                    for (int i = 0; i < 6; i++)
                    {
                        float x = R(-22f, 22f), z = (i % 2 == 0 ? 1f : -1f) * R(9.5f, 11.5f);
                        if (Mathf.Abs(x - 18f) < 3f) continue;
                        if (i % 3 == 0) Prop(arena, "Hydrant", x, z, new Vector3(0.4f, 0.85f, 0.4f), P.DealerRed, 0f, 200f);
                        else if (i % 3 == 1) Prop(arena, "NewsBox", x, z, new Vector3(0.6f, 1.1f, 0.5f), P.CobaltFront, R(0f, 360f), 60f);
                        else Prop(arena, "Mailbox", x, z, new Vector3(0.6f, 1.25f, 0.6f), P.DealerBlue, 0f, 80f);
                    }
                    break;
                }
                case BrawlStageId.ConstructionSite:
                {
                    const int n = 6;
                    float phase = R(0f, Mathf.PI * 2f);
                    for (int i = 0; i < n; i++)
                    {
                        float a = phase + i * Mathf.PI * 2f / n;
                        float x = Mathf.Cos(a) * 18.5f, z = Mathf.Sin(a) * 18.5f, yaw = -a * Mathf.Rad2Deg + 90f;
                        switch (i % 3)
                        {
                            case 0:   // jersey barriers
                                for (int k = -1; k <= 1; k++)
                                {
                                    Vector3 off = Quaternion.Euler(0f, yaw, 0f) * Vector3.right * (k * 2.1f);
                                    var j = Prop(arena, "JerseyBarrier", x + off.x, z + off.z, new Vector3(2f, 1f, 0.7f), k == 0 ? P.SiteOrange : P.SiteConcrete, yaw, 160f);
                                    Detail(j.transform, "Stripe", new Vector3(0f, 0.2f, 0f), new Vector3(2.02f, 0.14f, 0.72f), P.OffWhitePanel);
                                }
                                break;
                            case 1:   // a bundle of I-beams
                                for (int k = 0; k < 3; k++)
                                    Prop(arena, "IBeams", x, z, new Vector3(6f, 0.45f, 1.4f), P.SiteOrange, yaw + k * 4f, 260f).transform.position += Vector3.up * (k * 0.45f);
                                break;
                            default:  // scaffold tower
                            {
                                var tower = Prop(arena, "Scaffold", x, z, new Vector3(2.2f, 6.5f, 2.2f), P.SiteConcrete, yaw, 30f, true, new Vector3Int(2, 4, 2));
                                for (int k = 0; k < 3; k++) Detail(tower.transform, "Plank", new Vector3(0f, -2.2f + k * 2.2f, 0f), new Vector3(2.4f, 0.12f, 2.4f), P.SiteMud);
                                Detail(tower.transform, "Netting", new Vector3(0f, 0f, 1.12f), new Vector3(2.2f, 6.4f, 0.03f), P.SiteOrange);
                                break;
                            }
                        }
                    }
                    // in the decoration band: cable spools, a porta-potty, pipes, a cement mixer, pallets of bricks
                    for (int i = 0; i < 8; i++)
                    {
                        float a = (i + 0.5f) / 8f * Mathf.PI * 2f + R(-0.15f, 0.15f), d = R(21.5f, 24.5f);
                        float x = Mathf.Cos(a) * d, z = Mathf.Sin(a) * d, yaw = R(0f, 360f);
                        switch (i % 4)
                        {
                            case 0: Prop(arena, "CableSpool", x, z, new Vector3(1.8f, 1.6f, 1.2f), P.SiteMud, yaw, 90f); break;
                            case 1:
                            {
                                var pp = Prop(arena, "PortaPotty", x, z, new Vector3(1.2f, 2.3f, 1.2f), P.DealerBlue, yaw, 30f);
                                Detail(pp.transform, "Roof", new Vector3(0f, 1.2f, 0f), new Vector3(1.3f, 0.1f, 1.3f), P.ShirtWhite);
                                break;
                            }
                            case 2: Prop(arena, "ConcretePipe", x, z, new Vector3(1.6f, 1.6f, 3f), P.SiteConcrete, yaw, 220f); break;
                            default:
                            {
                                var m = Prop(arena, "CementMixer", x, z, new Vector3(1.6f, 1.8f, 2.4f), P.SiteOrange, yaw, 70f);
                                Detail(m.transform, "Drum", new Vector3(0f, 0.4f, 0.2f), new Vector3(1.4f, 1.3f, 1.6f), P.SiteConcrete);
                                break;
                            }
                        }
                    }
                    break;
                }
                case BrawlStageId.SkyscraperRooftop:
                {
                    // rooftop plant: AC units and vent stacks on the cover ring, skylights in the band (the helipad stays clear)
                    const int n = 6;
                    for (int i = 0; i < n; i++)
                    {
                        float a = (i + 0.25f) * Mathf.PI * 2f / n, yaw = -a * Mathf.Rad2Deg + 90f;
                        float x = Mathf.Cos(a) * 18.5f, z = Mathf.Sin(a) * 18.5f;
                        if (i % 2 == 0)
                        {
                            var ac = Prop(arena, "ACUnit", x, z, new Vector3(3.2f, 1.8f, 2.2f), P.OffWhitePanel, yaw, 90f, true, new Vector3Int(3, 2, 2));
                            Detail(ac.transform, "FanGrille", new Vector3(0f, 0.92f, 0f), new Vector3(1.6f, 0.06f, 1.6f), P.DarkIron);
                        }
                        else
                        {
                            var v = Prop(arena, "VentStack", x, z, new Vector3(1.2f, 4.2f, 1.2f), P.GunmetalFrame, yaw, 120f, true, new Vector3Int(1, 3, 1));
                            Detail(v.transform, "Cowl", new Vector3(0f, 2.2f, 0f), new Vector3(1.6f, 0.3f, 1.6f), P.DarkIron);
                        }
                    }
                    for (int i = 0; i < 4; i++)
                    {
                        float a = (i + 0.5f) / 4f * Mathf.PI * 2f, x = Mathf.Cos(a) * 23f, z = Mathf.Sin(a) * 23f;
                        var sky = Prop(arena, "Skylight", x, z, new Vector3(3.6f, 0.9f, 2.4f), P.AquaGlass, -a * Mathf.Rad2Deg, 40f, true, new Vector3Int(3, 1, 2));
                        Detail(sky.transform, "Frame", new Vector3(0f, 0.46f, 0f), new Vector3(3.7f, 0.06f, 0.12f), P.ShowroomTrim);
                    }
                    break;
                }
                case BrawlStageId.Aquarium:
                {
                    // display tanks (glass boxes with water and fish inside), touch pools and info kiosks
                    const int n = 6;
                    for (int i = 0; i < n; i++)
                    {
                        float a = i * Mathf.PI * 2f / n, yaw = -a * Mathf.Rad2Deg + 90f;
                        float x = Mathf.Cos(a) * 18.5f, z = Mathf.Sin(a) * 18.5f;
                        if (i % 2 == 0)
                        {
                            var tank = Prop(arena, "DisplayTank", x, z, new Vector3(3.4f, 2.6f, 1.4f), P.AquaGlass, yaw, 50f, true, new Vector3Int(3, 3, 1));
                            Detail(tank.transform, "Water", new Vector3(0f, -0.1f, 0f), new Vector3(3.2f, 2.2f, 1.25f), P.AquaWater, true);
                            Detail(tank.transform, "Coral", new Vector3(-0.8f, -0.95f, 0f), new Vector3(0.7f, 0.5f, 0.6f), P.CoralPink, true);
                            Detail(tank.transform, "Coral2", new Vector3(0.9f, -1.0f, 0.1f), new Vector3(0.5f, 0.4f, 0.5f), P.CoralOrange, true);
                            Detail(tank.transform, "Base", new Vector3(0f, -1.25f, 0f), new Vector3(3.5f, 0.2f, 1.5f), P.AquaTile);
                        }
                        else
                        {
                            var k = Prop(arena, "InfoKiosk", x, z, new Vector3(0.9f, 2.2f, 0.6f), P.AquaTile, yaw, 90f, true, new Vector3Int(1, 3, 1));
                            Detail(k.transform, "Screen", new Vector3(0f, 0.5f, 0.31f), new Vector3(0.7f, 0.9f, 0.03f), P.AquaWater, true);
                        }
                    }
                    for (int i = 0; i < 3; i++)
                    {
                        float a = (i + 0.5f) / 3f * Mathf.PI * 2f, x = Mathf.Cos(a) * 23.5f, z = Mathf.Sin(a) * 23.5f;
                        var pool = Prop(arena, "TouchPool", x, z, new Vector3(4.2f, 0.9f, 2.4f), P.AquaTile, -a * Mathf.Rad2Deg, 120f, true, new Vector3Int(3, 1, 2));
                        Detail(pool.transform, "PoolWater", new Vector3(0f, 0.42f, 0f), new Vector3(3.8f, 0.06f, 2f), P.AquaWater, true);
                    }
                    break;
                }
                case BrawlStageId.CarDealership:
                {
                    // the stock: display cars on turntable plinths round the cover ring, sales desks in the band
                    Color[] paint = { P.DealerRed, P.CobaltFront, P.HazardYellow, P.ShirtWhite, P.ShadowSlate, P.JungleFront };
                    const int n = 6;
                    for (int i = 0; i < n; i++)
                    {
                        float a = (i + 0.5f) * Mathf.PI * 2f / n;
                        float x = Mathf.Cos(a) * 18.5f, z = Mathf.Sin(a) * 18.5f;
                        var plinth = Prop(arena, "Turntable", x, z, new Vector3(5.6f, 0.3f, 5.6f), P.ShowroomTrim, 0f, 300f, true, new Vector3Int(2, 1, 2));
                        Detail(plinth.transform, "TurntableRing", new Vector3(0f, 0.16f, 0f), new Vector3(5.2f, 0.03f, 5.2f), P.CyanEnergy, true);
                        var car = Car(arena, x, z, -a * Mathf.Rad2Deg + 30f, paint[i % paint.Length]);
                        car.transform.position += Vector3.up * 0.3f;
                        Detail(car.transform, "PriceTag", new Vector3(0f, 1.25f, 0.6f), new Vector3(0.9f, 0.45f, 0.04f), P.HazardYellow, true);
                    }
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i / 4f * Mathf.PI * 2f, x = Mathf.Cos(a) * 23.5f, z = Mathf.Sin(a) * 23.5f;
                        var desk = Prop(arena, "SalesDesk", x, z, new Vector3(2.4f, 0.85f, 1f), P.ShowroomTrim, -a * Mathf.Rad2Deg + 90f, 60f);
                        Detail(desk.transform, "Monitor", new Vector3(0f, 0.7f, 0f), new Vector3(0.7f, 0.5f, 0.06f), P.DealerBlue, true);
                        Detail(desk.transform, "DeskTop", new Vector3(0f, 0.44f, 0f), new Vector3(2.5f, 0.05f, 1.1f), P.ShirtWhite);
                    }
                    break;
                }
                case BrawlStageId.FightClub:
                {
                    // basement junk: kegs, crates, an old couch, oil drums, a busted car
                    for (int i = 0; i < 10; i++)
                    {
                        float a = (i + 0.5f) / 10f * Mathf.PI * 2f + R(-0.12f, 0.12f), d = i % 2 == 0 ? 18.5f : R(21.5f, 24f);
                        float x = Mathf.Cos(a) * d, z = Mathf.Sin(a) * d, yaw = R(0f, 360f);
                        switch (i % 5)
                        {
                            case 0: Prop(arena, "BeerKeg", x, z, new Vector3(0.7f, 0.95f, 0.7f), P.SteelBare, yaw, 120f); break;
                            case 1:
                                Prop(arena, "Crates", x, z, new Vector3(1.4f, 1.4f, 1.4f), P.FoundryRust, yaw, 50f);
                                Prop(arena, "Crates", x, z, new Vector3(1.1f, 1.1f, 1.1f), P.SiteMud, yaw + 20f, 50f).transform.position += Vector3.up * 1.25f;
                                break;
                            case 2:
                            {
                                var c = Prop(arena, "Couch", x, z, new Vector3(2.4f, 0.8f, 1f), P.MaroonRear, yaw, 40f);
                                Detail(c.transform, "Back", new Vector3(0f, 0.5f, -0.4f), new Vector3(2.4f, 0.8f, 0.25f), P.MaroonRear);
                                break;
                            }
                            case 3:
                                for (int k = 0; k < 3; k++)
                                    Prop(arena, "OilDrum", x + (k - 1) * 0.75f, z, new Vector3(0.65f, 1f, 0.65f), k == 1 ? P.DealerBlue : P.FoundryRust, yaw, 80f);
                                break;
                            default:
                                Car(arena, x, z, yaw, P.Lerp(P.FoundryRust, P.CobaltFront, 0.3f));
                                break;
                        }
                    }
                    break;
                }
                default:   // Roman colosseum
                {
                    const int n = 6;
                    for (int i = 0; i < n; i++)
                    {
                        float a = i * Mathf.PI * 2f / n, yaw = -a * Mathf.Rad2Deg + 90f;
                        float x = Mathf.Cos(a) * 18.5f, z = Mathf.Sin(a) * 18.5f;
                        if (i % 2 == 0)
                        {
                            // a marble column on a plinth, ready to topple
                            var col = Prop(arena, "MarbleColumn", x, z, new Vector3(1.5f, 6.5f, 1.5f), P.OffWhitePanel, yaw, 260f, true, new Vector3Int(1, 5, 1));
                            Detail(col.transform, "Capital", new Vector3(0f, 3.3f, 0f), new Vector3(2f, 0.4f, 2f), P.ColosseumStone);
                            Detail(col.transform, "Plinth", new Vector3(0f, -3.1f, 0f), new Vector3(2.1f, 0.5f, 2.1f), P.ColosseumStone);
                        }
                        else
                        {
                            // a gladiator statue (plinth, body, head, shield)
                            var st = Prop(arena, "Statue", x, z, new Vector3(1.6f, 4.4f, 1.6f), P.ColosseumStone, yaw + 180f, 240f, true, new Vector3Int(1, 3, 1));
                            Detail(st.transform, "StatueHead", new Vector3(0f, 2.55f, 0f), new Vector3(0.7f, 0.75f, 0.7f), P.ColosseumStone);
                            Detail(st.transform, "Shield", new Vector3(0.95f, 0.6f, 0.2f), new Vector3(0.15f, 1.6f, 1.2f), P.GoldTrim);
                        }
                    }
                    for (int i = 0; i < 6; i++)
                    {
                        float a = (i + 0.5f) / 6f * Mathf.PI * 2f, x = Mathf.Cos(a) * 23f, z = Mathf.Sin(a) * 23f;
                        var rack = Prop(arena, "WeaponRack", x, z, new Vector3(2.6f, 1.8f, 0.6f), P.SiteMud, -a * Mathf.Rad2Deg + 90f, 50f);
                        for (int k = -1; k <= 1; k++) Detail(rack.transform, "Spear", new Vector3(k * 0.8f, 0.5f, 0.1f), new Vector3(0.08f, 2.6f, 0.08f), P.SteelBare);
                    }
                    break;
                }
            }
        }
    }
}
