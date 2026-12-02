using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using IronFauna.Brawl;
using IronFauna.Core;
using P = IronFauna.Core.IronFaunaPalette;

namespace IronFauna.Pilots
{
    public enum CoachSlot { Head, Eyes, Top, Outer, Hands, Legs, Feet, Gear }
    public enum CoachTier { Standard, Pro, Elite, Legendary }

    /// <summary>Robot bonuses a coach item gives, in percent.</summary>
    [Serializable]
    public struct CoachStats
    {
        public float hull, power, speed, stamina, regen, poise, limbs, guard;

        public CoachStats(float hull, float power, float speed, float stamina, float regen, float poise, float limbs, float guard)
        {
            this.hull = hull; this.power = power; this.speed = speed; this.stamina = stamina;
            this.regen = regen; this.poise = poise; this.limbs = limbs; this.guard = guard;
        }

        public static CoachStats operator +(CoachStats a, CoachStats b) => new CoachStats(
            a.hull + b.hull, a.power + b.power, a.speed + b.speed, a.stamina + b.stamina,
            a.regen + b.regen, a.poise + b.poise, a.limbs + b.limbs, a.guard + b.guard);

        public float Total => hull + power + speed + stamina + regen + poise + limbs + guard;

        /// <summary>"+4% HULL  +2% POWER" (only the stats that are set).</summary>
        public string Describe(string sep = "  ")
        {
            var sb = new StringBuilder();
            void Add(float v, string n) { if (v > 0.01f) { if (sb.Length > 0) sb.Append(sep); sb.Append('+').Append(v.ToString("0")).Append("% ").Append(n); } }
            Add(hull, "HULL"); Add(power, "POWER"); Add(speed, "SPEED"); Add(stamina, "STAMINA");
            Add(regen, "REGEN"); Add(poise, "POISE"); Add(limbs, "LIMBS"); Add(guard, "GUARD");
            return sb.Length == 0 ? "COSMETIC" : sb.ToString();
        }
    }

    /// <summary>One piece of coach clothing or kit. <see cref="style"/> picks the model in CoachFigure.</summary>
    public sealed class CoachItem
    {
        public string id, name, blurb, set;
        public CoachSlot slot;
        public CoachTier tier;
        public int price, level;
        public CoachStats stats;
        public int style;
        public Color main, second, trim;
        public bool dyeMain;    // main colour follows the pilot's dye (COACH SUIT colour)
        public bool glowTrim;   // trim is emissive
    }

    /// <summary>Everything needed to dress a coach figure.</summary>
    public sealed class CoachOutfit
    {
        public readonly CoachItem[] items = new CoachItem[CoachWardrobe.SlotCount];
        public Color dye, skin, accent, hair;
        public bool chrome;
        public int body;          // 0 male, 1 female
        public int hairStyle;     // index into CoachWardrobe.HairStyleNames(Female)
        public bool Female => body == 1;
        public CoachItem this[CoachSlot s] => items[(int)s];
        public Color Main(CoachItem i) => i == null ? dye : i.dyeMain ? dye : i.main;

        public CoachTier HighestTier
        {
            get
            {
                var t = CoachTier.Standard;
                foreach (var i in items) if (i != null && i.tier > t) t = i.tier;
                return t;
            }
        }
    }

    /// <summary>
    /// The coach shop (owner 2026-12-01: "make a coach shop to buy clothes and accessories, it also adds stats to the
    /// robot... make tiers of items"). 8 slots, 4 tiers (STANDARD / PRO / ELITE / LEGENDARY), prices in SCRAP with a pilot
    /// level gate, small robot bonuses per item, and three named sets whose 3-piece bonus stacks on top.
    /// Owned / worn items live on <see cref="PilotProfile.coachOwned"/> / <see cref="PilotProfile.coachWear"/>.
    /// </summary>
    public static class CoachWardrobe
    {
        public const int SlotCount = 8;
        public const string SetChampion = "CHAMPION'S CORNER";
        public const string SetNeon = "NEON SYNDICATE";
        public const string SetFoundry = "FOUNDRY BOSS";

        public static readonly string[] SlotNames = { "HEAD", "EYES", "TOP", "OUTER", "HANDS", "LEGS", "FEET", "GEAR" };
        public static readonly string[] TierNames = { "STANDARD", "PRO", "ELITE", "LEGENDARY" };
        public static readonly string[] BodyNames = { "MALE", "FEMALE" };
        public const int HairStyleCount = 3;
        private static readonly string[] MaleHair = { "CREW CUT", "BUZZ CUT", "SLICKED BACK" };
        private static readonly string[] FemaleHair = { "PONYTAIL", "BOB", "SHOULDER LENGTH" };
        public static string[] HairStyleNames(bool female) => female ? FemaleHair : MaleHair;

        // style ids per slot (CoachFigure switches on these)
        public static class Head { public const int None = 0, Cap = 1, Beanie = 2, Snapback = 3, HardHat = 4, CyberHelm = 5, Laurel = 6, Bandana = 7; }
        public static class Eyes { public const int None = 0, Specs = 1, Aviators = 2, Goggles = 3, ARVisor = 4, CyberEye = 5; }
        public static class Top { public const int Tee = 0, LongSleeve = 1, Hoodie = 2, Track = 3, Leather = 4, TechWeave = 5; }
        public static class Outer { public const int None = 0, Vest = 1, Harness = 2, Bomber = 3, Trench = 4, TechArmor = 5, Robe = 6; }
        public static class Hands { public const int Bare = 0, Work = 1, Fingerless = 2, Wraps = 3, Gauntlets = 4; }
        public static class Legs { public const int Cargo = 0, Track = 1, Jeans = 2, Shorts = 3, Armor = 4; }
        public static class Feet { public const int WorkBoots = 0, Sneakers = 1, HighTops = 2, Combat = 3, GoldKicks = 4; }
        public static class Gear { public const int None = 0, Clipboard = 1, Headset = 2, Stopwatch = 3, Chain = 4, Drone = 5, TitleBelt = 6; }

        private static List<CoachItem> _all;
        private static Dictionary<string, CoachItem> _byId;

        public static IReadOnlyList<CoachItem> All { get { Init(); return _all; } }

        public static CoachItem Get(string id)
        {
            Init();
            return id != null && _byId.TryGetValue(id, out var i) ? i : null;
        }

        public static IEnumerable<CoachItem> ForSlot(CoachSlot slot)
        {
            Init();
            foreach (var i in _all) if (i.slot == slot) yield return i;
        }

        /// <summary>The free item every pilot starts with in a slot.</summary>
        public static CoachItem Starter(CoachSlot slot)
        {
            Init();
            foreach (var i in _all) if (i.slot == slot && i.price == 0) return i;
            return null;
        }

        private static CoachStats S(float hull = 0, float power = 0, float speed = 0, float stamina = 0, float regen = 0, float poise = 0, float limbs = 0, float guard = 0)
            => new CoachStats(hull, power, speed, stamina, regen, poise, limbs, guard);

        private static void Add(string id, string name, CoachSlot slot, CoachTier tier, int price, int level, CoachStats st, int style,
                                Color main, Color second, Color trim, string blurb, bool dye = false, bool glow = false, string set = null)
        {
            var i = new CoachItem
            {
                id = id, name = name, slot = slot, tier = tier, price = price, level = level, stats = st, style = style,
                main = main, second = second, trim = trim, dyeMain = dye, glowTrim = glow, blurb = blurb, set = set,
            };
            _all.Add(i);
            _byId[id] = i;
        }

        private static void Init()
        {
            if (_all != null) return;
            _all = new List<CoachItem>();
            _byId = new Dictionary<string, CoachItem>();
            const CoachTier Std = CoachTier.Standard, Pro = CoachTier.Pro, Eli = CoachTier.Elite, Leg = CoachTier.Legendary;

            // HEAD -----------------------------------------------------------------------------------------------
            Add("head_crewcap", "CREW CAP", CoachSlot.Head, Std, 0, 1, S(guard: 1), Head.Cap, P.WardrobeCharcoal, P.WardrobeBlack, P.HazardYellow,
                "Six-panel cotton cap in your crew colour.", dye: true);
            Add("head_none", "NO HEADWEAR", CoachSlot.Head, Std, 0, 1, S(), Head.None, P.WardrobeBlack, P.WardrobeBlack, P.WardrobeBlack,
                "Show off the hair.");
            Add("head_beanie", "KNIT BEANIE", CoachSlot.Head, Std, 150, 1, S(regen: 2), Head.Beanie, P.WardrobeCharcoal, P.WardrobeCharcoal, P.WardrobeWhite,
                "Ribbed wool, folded cuff. Keeps a cool head between rounds.", dye: true);
            Add("head_bandana", "STREET BANDANA", CoachSlot.Head, Std, 200, 1, S(speed: 1, stamina: 1), Head.Bandana, P.CrimsonFront, P.WardrobeBlack, P.WardrobeWhite,
                "Paisley sweatband from the underground circuit.");
            Add("head_snapback", "PRO SNAPBACK", CoachSlot.Head, Pro, 600, 2, S(guard: 2, power: 1), Head.Snapback, P.WardrobeBlack, P.WardrobeBlack, P.GoldTrim,
                "Flat-brim structured cap with gold-thread league crest.");
            Add("head_hardhat", "FOREMAN HARD HAT", CoachSlot.Head, Pro, 850, 3, S(poise: 3, limbs: 1), Head.HardHat, P.HazardYellow, P.WardrobeBlack, P.WardrobeReflect,
                "ABS shell with reflective band. Runs the shop floor.", set: SetFoundry);
            Add("head_cyberhelm", "HALO CYBER HELM", CoachSlot.Head, Eli, 2400, 5, S(regen: 4, guard: 3), Head.CyberHelm, P.GunmetalFrame, P.WardrobeBlack, P.CyanEnergy,
                "Carbon shell with a live telemetry halo across the eyes.", glow: true, set: SetNeon);
            Add("head_laurel", "CHAMPION'S LAUREL", CoachSlot.Head, Leg, 6500, 8, S(hull: 4, power: 3, guard: 3), Head.Laurel, P.GoldTrim, P.GoldTrim, P.WardrobeRuby,
                "Hammered 24K laurel. Only worn by those who held the title.", glow: true, set: SetChampion);

            // EYES -----------------------------------------------------------------------------------------------
            Add("eyes_none", "NO EYEWEAR", CoachSlot.Eyes, Std, 0, 1, S(), Eyes.None, P.WardrobeBlack, P.WardrobeBlack, P.WardrobeBlack, "Eyes on the fight.");
            Add("eyes_specs", "SAFETY SPECS", CoachSlot.Eyes, Std, 120, 1, S(guard: 1), Eyes.Specs, P.WardrobeClearLens, P.WardrobeBlack, P.HazardYellow,
                "Polycarbonate wraparounds. Spark-proof.");
            Add("eyes_aviators", "GOLD AVIATORS", CoachSlot.Eyes, Pro, 700, 2, S(power: 2, regen: 1), Eyes.Aviators, P.WardrobeLens, P.GoldTrim, P.GoldTrim,
                "Mirrored teardrops. The crowd can't read you.");
            Add("eyes_goggles", "WELDER GOGGLES", CoachSlot.Eyes, Pro, 900, 3, S(poise: 2, limbs: 2), Eyes.Goggles, P.WardrobeCopper, P.WardrobeBlack, P.OrangeJointCore,
                "Riveted copper cups, shade-5 lenses.", glow: true, set: SetFoundry);
            Add("eyes_arvisor", "AR TACTICAL VISOR", CoachSlot.Eyes, Eli, 2600, 5, S(speed: 3, power: 3), Eyes.ARVisor, P.WardrobeBlack, P.GunmetalFrame, P.CyanEnergy,
                "Wrap-around heads-up display tracking every strike.", glow: true, set: SetNeon);
            Add("eyes_oracle", "ORACLE CYBER-EYE", CoachSlot.Eyes, Leg, 7000, 9, S(power: 5, guard: 4, regen: 2), Eyes.CyberEye, P.WardrobeChrome, P.WardrobeBlack, P.CrimsonFront,
                "Grafted predictive optic. Sees the hook before it's thrown.", glow: true, set: SetNeon);

            // TOP ------------------------------------------------------------------------------------------------
            Add("top_tee", "CREW TEE", CoachSlot.Top, Std, 0, 1, S(stamina: 1), Top.Tee, P.WardrobeCharcoal, P.WardrobeCharcoal, P.WardrobeWhite,
                "Heavyweight cotton tee in your crew colour.", dye: true);
            Add("top_thermal", "THERMAL LONG SLEEVE", CoachSlot.Top, Std, 180, 1, S(stamina: 2), Top.LongSleeve, P.WardrobeCream, P.WardrobeCream, P.WardrobeCharcoal,
                "Waffle-knit thermal for cold warehouse nights.");
            Add("top_hoodie", "CORNER HOODIE", CoachSlot.Top, Pro, 650, 2, S(stamina: 3, regen: 1), Top.Hoodie, P.WardrobeCharcoal, P.WardrobeCharcoal, P.HazardYellow,
                "Fleece-lined pullover with kangaroo pocket.", dye: true);
            Add("top_track", "TRACK JACKET", CoachSlot.Top, Pro, 800, 3, S(speed: 2, stamina: 2), Top.Track, P.WardrobeBlack, P.WardrobeWhite, P.WardrobeWhite,
                "Tricot zip-up with triple sleeve stripes.", dye: true);
            Add("top_leather", "BLACKTOP LEATHER", CoachSlot.Top, Eli, 2200, 4, S(hull: 3, poise: 3, guard: 1), Top.Leather, P.WardrobeLeather, P.WardrobeBlack, P.WardrobeChrome,
                "Full-grain moto jacket, asymmetric zip, chrome hardware.");
            Add("top_techweave", "NEON TECH-WEAVE", CoachSlot.Top, Eli, 2800, 6, S(speed: 3, regen: 3, stamina: 2), Top.TechWeave, P.WardrobeBlack, P.WardrobeCharcoal, P.CyanEnergy,
                "Conductive fibre shell with live data seams.", glow: true, set: SetNeon);

            // OUTER ----------------------------------------------------------------------------------------------
            Add("outer_none", "NO OUTERWEAR", CoachSlot.Outer, Std, 0, 1, S(), Outer.None, P.WardrobeBlack, P.WardrobeBlack, P.WardrobeBlack, "Travel light.");
            Add("outer_vest", "PIT CREW VEST", CoachSlot.Outer, Std, 220, 1, S(hull: 1, limbs: 1), Outer.Vest, P.WardrobeHiVis, P.WardrobeBlack, P.WardrobeReflect,
                "Hi-vis mesh with retro-reflective bands.");
            Add("outer_harness", "RIGGER HARNESS", CoachSlot.Outer, Pro, 750, 2, S(poise: 2, limbs: 2), Outer.Harness, P.WardrobeBlack, P.HazardYellow, P.WardrobeChrome,
                "Full-body fall-arrest harness with forged D-rings.", set: SetFoundry);
            Add("outer_bomber", "FLIGHT BOMBER", CoachSlot.Outer, Pro, 950, 3, S(hull: 2, stamina: 2), Outer.Bomber, P.WardrobeOlive, P.WardrobeLining, P.WardrobeBlack,
                "MA-1 nylon bomber, flight-orange lining, ribbed cuffs.");
            Add("outer_trench", "SYNDICATE TRENCH", CoachSlot.Outer, Eli, 2600, 5, S(hull: 4, guard: 3), Outer.Trench, P.WardrobeBlack, P.WardrobeCharcoal, P.GoldTrim,
                "Floor-sweeping waxed trench. Deals get made in this coat.");
            Add("outer_techarmor", "AEGIS TECH ARMOR", CoachSlot.Outer, Eli, 3200, 6, S(hull: 4, poise: 3, limbs: 2), Outer.TechArmor, P.GunmetalFrame, P.WardrobeBlack, P.CyanEnergy,
                "Ceramic chest plate and pauldrons with a reactor core.", glow: true, set: SetNeon);
            Add("outer_robe", "CHAMPION'S ROBE", CoachSlot.Outer, Leg, 8000, 8, S(hull: 5, power: 3, stamina: 3), Outer.Robe, P.WardrobeSatin, P.GoldTrim, P.GoldTrim,
                "Hand-stitched satin ring robe with gold bullion trim.", glow: true, set: SetChampion);

            // HANDS ----------------------------------------------------------------------------------------------
            Add("hands_bare", "BARE HANDS", CoachSlot.Hands, Std, 0, 1, S(), Hands.Bare, P.WardrobeBlack, P.WardrobeBlack, P.WardrobeBlack, "Feel the controls.");
            Add("hands_work", "WORK GLOVES", CoachSlot.Hands, Std, 140, 1, S(power: 1, limbs: 1), Hands.Work, P.WardrobeTan, P.WardrobeCream, P.WardrobeBlack,
                "Split-cowhide palms, canvas backs.");
            Add("hands_fingerless", "FINGERLESS GRIPS", CoachSlot.Hands, Pro, 520, 2, S(power: 2, speed: 1), Hands.Fingerless, P.WardrobeBlack, P.WardrobeCharcoal, P.CrimsonFront,
                "Grippy half-fingers for fast stick work.");
            Add("hands_wraps", "FIGHT WRAPS", CoachSlot.Hands, Pro, 700, 3, S(power: 3), Hands.Wraps, P.WardrobeWhite, P.WardrobeCream, P.CrimsonFront,
                "Old-school tape wraps. You were a fighter once.");
            Add("hands_gauntlets", "FORGEMASTER GAUNTLETS", CoachSlot.Hands, Leg, 6000, 8, S(power: 6, limbs: 3), Hands.Gauntlets, P.GunmetalFrame, P.WardrobeCopper, P.OrangeJointCore,
                "Riveted plate gauntlets still warm from the crucible.", glow: true, set: SetFoundry);

            // LEGS -----------------------------------------------------------------------------------------------
            Add("legs_cargo", "CARGO PANTS", CoachSlot.Legs, Std, 0, 1, S(limbs: 1), Legs.Cargo, P.WardrobeKhaki, P.WardrobeKhaki, P.WardrobeBlack,
                "Ripstop cargos with bellows pockets.");
            Add("legs_track", "TRACK PANTS", CoachSlot.Legs, Std, 200, 1, S(speed: 2), Legs.Track, P.WardrobeBlack, P.WardrobeWhite, P.WardrobeWhite,
                "Tapered tricot with side stripes.", dye: true);
            Add("legs_jeans", "RAW DENIM", CoachSlot.Legs, Pro, 500, 2, S(limbs: 2, hull: 1), Legs.Jeans, P.WardrobeDenim, P.WardrobeTan, P.GoldTrim,
                "14oz selvedge, copper rivets.");
            Add("legs_shorts", "FIGHT SHORTS", CoachSlot.Legs, Pro, 750, 3, S(speed: 3), Legs.Shorts, P.CrimsonFront, P.WardrobeWhite, P.GoldTrim,
                "Satin trunks from your fighting days.", dye: true);
            Add("legs_armor", "PLATED FATIGUES", CoachSlot.Legs, Eli, 2400, 5, S(limbs: 4, poise: 2), Legs.Armor, P.WardrobeCharcoal, P.GunmetalFrame, P.OrangeJointCore,
                "Work pants with forged knee and shin plates.", set: SetFoundry);

            // FEET -----------------------------------------------------------------------------------------------
            Add("feet_work", "WORK BOOTS", CoachSlot.Feet, Std, 0, 1, S(poise: 1), Feet.WorkBoots, P.WardrobeTan, P.WardrobeRubber, P.WardrobeCream,
                "Oil-tanned leather, Goodyear welt.");
            Add("feet_sneakers", "COURT SNEAKERS", CoachSlot.Feet, Std, 220, 1, S(speed: 2), Feet.Sneakers, P.WardrobeWhite, P.WardrobeWhite, P.CrimsonFront,
                "Low-top leather trainers.");
            Add("feet_hightops", "NEON HIGH-TOPS", CoachSlot.Feet, Pro, 800, 3, S(speed: 3, stamina: 1), Feet.HighTops, P.WardrobeBlack, P.WardrobeWhite, P.CyanEnergy,
                "Light-up midsoles. Loud on purpose.", glow: true, set: SetNeon);
            Add("feet_combat", "STEEL-TOE COMBAT BOOTS", CoachSlot.Feet, Eli, 2000, 4, S(poise: 3, limbs: 2, speed: 1), Feet.Combat, P.WardrobeBlack, P.WardrobeRubber, P.WardrobeChrome,
                "Ten-eyelet, steel caps, lug soles.", set: SetFoundry);
            Add("feet_goldkicks", "24K GOLD KICKS", CoachSlot.Feet, Leg, 7500, 9, S(speed: 5, stamina: 3, regen: 2), Feet.GoldKicks, P.GoldTrim, P.WardrobeWhite, P.GoldTrim,
                "Electroplated high-tops. Ring-walk only.", glow: true, set: SetChampion);

            // GEAR -----------------------------------------------------------------------------------------------
            Add("gear_none", "NOTHING IN HAND", CoachSlot.Gear, Std, 0, 1, S(), Gear.None, P.WardrobeBlack, P.WardrobeBlack, P.WardrobeBlack, "Hands free.");
            Add("gear_clipboard", "TACTICS CLIPBOARD", CoachSlot.Gear, Std, 100, 1, S(guard: 1, regen: 1), Gear.Clipboard, P.WardrobeTan, P.WardrobeWhite, P.WardrobeChrome,
                "Round-by-round game plan, coffee-stained.");
            Add("gear_headset", "CORNER HEADSET", CoachSlot.Gear, Std, 250, 1, S(regen: 2), Gear.Headset, P.WardrobeBlack, P.WardrobeCharcoal, P.CyanEnergy,
                "Noise-cancelling comms to the robot's cockpit.", glow: true);
            Add("gear_stopwatch", "PRO STOPWATCH", CoachSlot.Gear, Pro, 600, 2, S(stamina: 2, regen: 1), Gear.Stopwatch, P.WardrobeChrome, P.WardrobeBlack, P.CrimsonFront,
                "Split-second timing on a lanyard.");
            Add("gear_chain", "ICED-OUT CHAIN", CoachSlot.Gear, Eli, 3000, 5, S(power: 4, hull: 2), Gear.Chain, P.GoldTrim, P.GoldTrim, P.WardrobeWhite,
                "Cuban link, 2 kg of swagger.", glow: true);
            Add("gear_drone", "HOLO SPOTTER DRONE", CoachSlot.Gear, Leg, 8500, 10, S(regen: 4, guard: 4, speed: 2), Gear.Drone, P.GunmetalFrame, P.WardrobeBlack, P.CyanEnergy,
                "A spotter drone that orbits your coach and streams angles.", glow: true, set: SetNeon);
            Add("gear_belt", "WORLD TITLE BELT", CoachSlot.Gear, Leg, 9000, 10, S(hull: 4, power: 4, poise: 3), Gear.TitleBelt, P.GoldTrim, P.WardrobeLeather, P.WardrobeRuby,
                "The real thing. Slung over the shoulder, where everyone can see it.", glow: true, set: SetChampion);
        }

        // ------------------------------------------------------------------ sets
        public static CoachStats SetBonus(string set)
        {
            switch (set)
            {
                case SetChampion: return S(hull: 6, power: 6);
                case SetNeon: return S(speed: 5, regen: 6);
                case SetFoundry: return S(poise: 8, limbs: 6);
                default: return default;
            }
        }

        public const int SetPieces = 3;

        public static int SetCount(PilotProfile p, string set)
        {
            if (string.IsNullOrEmpty(set) || p == null) return 0;
            Ensure(p);
            int n = 0;
            foreach (var id in p.coachWear) { var i = Get(id); if (i != null && i.set == set) n++; }
            return n;
        }

        // ------------------------------------------------------------------ ownership
        public static void Ensure(PilotProfile p)
        {
            if (p == null) return;
            if (p.coachOwned == null) p.coachOwned = new List<string>();
            if (p.coachWear == null || p.coachWear.Length != SlotCount)
            {
                var old = p.coachWear;
                p.coachWear = new string[SlotCount];
                if (old != null) for (int i = 0; i < Mathf.Min(old.Length, SlotCount); i++) p.coachWear[i] = old[i];
            }
            for (int s = 0; s < SlotCount; s++)
            {
                var start = Starter((CoachSlot)s);
                if (start != null && !p.coachOwned.Contains(start.id)) p.coachOwned.Add(start.id);
                if (Get(p.coachWear[s]) == null) p.coachWear[s] = start != null ? start.id : null;
            }
        }

        public static bool Owns(PilotProfile p, CoachItem i) { Ensure(p); return i != null && (i.price == 0 || p.coachOwned.Contains(i.id)); }
        public static bool Wears(PilotProfile p, CoachItem i) { Ensure(p); return i != null && p.coachWear[(int)i.slot] == i.id; }
        public static CoachItem Worn(PilotProfile p, CoachSlot s) { Ensure(p); return Get(p.coachWear[(int)s]) ?? Starter(s); }

        public static bool CanBuy(PilotProfile p, CoachItem i, out string why)
        {
            why = null;
            if (p == null || i == null) { why = "NO PILOT"; return false; }
            if (Owns(p, i)) { why = "OWNED"; return false; }
            if (p.Level < i.level) { why = "PILOT LV " + i.level; return false; }
            if (p.scrap < i.price) { why = "NEED " + i.price.ToString("N0"); return false; }
            return true;
        }

        public static bool Buy(PilotProfile p, CoachItem i)
        {
            if (!CanBuy(p, i, out _)) return false;
            p.scrap -= i.price;
            p.coachOwned.Add(i.id);
            p.coachWear[(int)i.slot] = i.id;   // put it on straight away
            PilotStore.Save();
            return true;
        }

        public static bool Equip(PilotProfile p, CoachItem i)
        {
            if (!Owns(p, i)) return false;
            p.coachWear[(int)i.slot] = i.id;
            PilotStore.Save();
            return true;
        }

        // ------------------------------------------------------------------ stats
        /// <summary>Sum of every worn item plus completed set bonuses.</summary>
        public static CoachStats TotalStats(PilotProfile p, CoachItem tryOn = null)
        {
            if (p == null) return default;
            Ensure(p);
            var worn = new CoachItem[SlotCount];
            for (int s = 0; s < SlotCount; s++) worn[s] = Get(p.coachWear[s]);
            if (tryOn != null) worn[(int)tryOn.slot] = tryOn;
            CoachStats total = default;
            var sets = new Dictionary<string, int>();
            foreach (var i in worn)
            {
                if (i == null) continue;
                total += i.stats;
                if (!string.IsNullOrEmpty(i.set)) sets[i.set] = sets.TryGetValue(i.set, out int n) ? n + 1 : 1;
            }
            foreach (var kv in sets) if (kv.Value >= SetPieces) total += SetBonus(kv.Key);
            return total;
        }

        /// <summary>Applied with the pilot's upgrades (<see cref="PilotUpgrades.ApplyToFighter"/>).</summary>
        public static void ApplyToFighter(PilotProfile p, MechRagdoll r)
        {
            if (p == null || r == null) return;
            var s = TotalStats(p);
            if (s.Total <= 0.01f) return;
            r.maxHealth = Mathf.Round(r.maxHealth * (1f + s.hull * 0.01f));
            r.health = r.maxHealth;
            r.poiseMax *= 1f + s.poise * 0.01f;
            if (s.limbs > 0.01f) r.ScaleLimbHealth(1f + s.limbs * 0.01f);
            var g = r.ghost;
            if (g == null) return;
            g.damageScale *= 1f + s.power * 0.01f;
            g.maxSpeed *= 1f + s.speed * 0.01f;
            g.sprintSpeed *= 1f + s.speed * 0.01f;
            g.staminaMax *= 1f + s.stamina * 0.01f;
            g.stamina = g.staminaMax;
            g.staminaRegen *= 1f + s.regen * 0.01f;
            g.guardCostScale *= Mathf.Max(0.5f, 1f - s.guard * 0.01f);
        }

        // ------------------------------------------------------------------ outfits
        public static CoachOutfit Resolve(PilotProfile p, CoachItem tryOn = null)
        {
            var o = new CoachOutfit();
            if (p == null) return Default(0, 0, 0);
            Ensure(p);
            for (int s = 0; s < SlotCount; s++) o.items[s] = Worn(p, (CoachSlot)s);
            if (tryOn != null) o.items[(int)tryOn.slot] = tryOn;
            Colours(o, p.coachSuit, p.coachSkin, p.coachAccent, p.coachHairColor);
            o.body = p.coachBody == 1 ? 1 : 0;
            o.hairStyle = Mathf.Abs(p.coachHairStyle) % HairStyleCount;
            return o;
        }

        public static CoachOutfit Default(int suit, int skin, int accent, int body = 0, int hairStyle = 0, int hairColor = 0)
        {
            var o = new CoachOutfit();
            for (int s = 0; s < SlotCount; s++) o.items[s] = Starter((CoachSlot)s);
            Colours(o, suit, skin, accent, hairColor);
            o.body = body == 1 ? 1 : 0;
            o.hairStyle = Mathf.Abs(hairStyle) % HairStyleCount;
            return o;
        }

        /// <summary>Old saves / remote coaches without a wardrobe: map the legacy look options onto items.</summary>
        public static CoachOutfit Legacy(int suit, int skin, int hat, int eyewear, int gear, int accent)
        {
            var o = Default(suit, skin, accent);
            string[] heads = { "head_crewcap", "head_hardhat", "head_beanie", "head_cyberhelm", "head_hardhat", "head_crewcap" };
            string[] eyes = { "eyes_none", "eyes_aviators", "eyes_oracle", "eyes_goggles", "eyes_arvisor" };
            string[] outers = { "outer_vest", "outer_techarmor", "outer_none", "outer_harness", "outer_trench" };
            o.items[(int)CoachSlot.Head] = Get(heads[Mathf.Abs(hat) % heads.Length]);
            o.items[(int)CoachSlot.Eyes] = Get(eyes[Mathf.Abs(eyewear) % eyes.Length]);
            o.items[(int)CoachSlot.Outer] = Get(outers[Mathf.Abs(gear) % outers.Length]);
            return o;
        }

        /// <summary>A bot's coach: better gear the tougher the bot (tier 0..3).</summary>
        public static CoachOutfit BotOutfit(int seed, CoachTier maxTier)
        {
            var rng = new System.Random(seed);
            var o = new CoachOutfit();
            for (int s = 0; s < SlotCount; s++)
            {
                var pool = new List<CoachItem>();
                foreach (var i in ForSlot((CoachSlot)s)) if (i.tier <= maxTier) pool.Add(i);
                // lean toward the top tier allowed
                pool.Sort((a, b) => b.tier.CompareTo(a.tier));
                int pick = Mathf.Min(pool.Count - 1, (int)(Math.Pow(rng.NextDouble(), 1.6) * pool.Count));
                o.items[s] = pool.Count > 0 ? pool[Mathf.Max(0, pick)] : Starter((CoachSlot)s);
            }
            int skinI = rng.Next(4);
            // natural hair most of the time; the odd dyed punk
            int hairC = rng.NextDouble() < 0.5 ? 0 : 1 + (rng.NextDouble() < 0.85 ? rng.Next(7) : 7 + rng.Next(2));
            Colours(o, rng.Next(P.CoachSuits.Length), skinI, rng.Next(P.CoachAccents.Length), hairC);
            o.body = rng.NextDouble() < 0.42 ? 1 : 0;
            o.hairStyle = rng.Next(HairStyleCount);
            return o;
        }

        /// <summary>The colour a pilot's hair setting gives (0 = match the skin tone).</summary>
        public static Color HairColor(int skin, int hairColor)
        {
            int si = Mathf.Abs(skin) % P.CoachSkins.Length;
            if (hairColor <= 0 || si == 4) return P.CoachHair[Mathf.Min(si, P.CoachHair.Length - 1)];
            return P.CoachHairColors[(hairColor - 1) % P.CoachHairColors.Length];
        }

        private static void Colours(CoachOutfit o, int suit, int skin, int accent, int hairColor = 0)
        {
            int si = Mathf.Abs(skin) % P.CoachSkins.Length;
            o.dye = P.CoachSuits[Mathf.Abs(suit) % P.CoachSuits.Length];
            o.skin = P.CoachSkins[si];
            o.hair = HairColor(si, hairColor);
            o.accent = P.CoachAccents[Mathf.Abs(accent) % P.CoachAccents.Length];
            o.chrome = si == 4;
        }
    }
}
