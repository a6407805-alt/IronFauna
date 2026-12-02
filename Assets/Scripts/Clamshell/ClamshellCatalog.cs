using UnityEngine;
using IronFauna.Core;

namespace IronFauna.Clamshell
{
    /// <summary>
    /// Individualized catalog for all 486 modeled IronFauna armor parts (18 slots x 27 sculpted models).
    /// Parts are NOT bundled into meta sets — every single part has its own standalone name,
    /// its own 8-tier rarity (Common -> Mythic), its own Pilot Level gate (Lv 1 can buy up to Rare),
    /// and balanced sidegrade trade-offs to reward individuality over meta builds.
    /// </summary>
    public static class ClamshellCatalog
    {
        public const int SetCount = 27;

        public struct PartStats
        {
            public int armor;
            public int speed;
            public int firepower;
            public int cooling;
            public int cost;

            public PartStats(int armor, int speed, int firepower, int cooling, int cost)
            {
                this.armor = armor;
                this.speed = speed;
                this.firepower = firepower;
                this.cooling = cooling;
                this.cost = cost;
            }

            public static PartStats operator +(PartStats a, PartStats b)
            {
                return new PartStats(a.armor + b.armor, a.speed + b.speed, a.firepower + b.firepower, a.cooling + b.cooling, a.cost + b.cost);
            }
        }

        // Base style motifs (used as creative roots combined with slot-specific nouns so every part feels individual)
        private static readonly string[] StyleMotifs =
        {
            "Ironclad", "Bastion", "Overclock", "Ripjaw", "Afterburn",
            "Voltaic", "Salvo", "Goliath", "Mantis", "Aegis",
            "Valkyrie", "Anvil", "Ronin", "Hazard", "Wraith", "Titan",
            "Scrapper", "Quarry", "Glacier", "Venom", "Furnace",
            "Abyssal", "Kishin", "Tempest", "Solaris", "Seraphim", "Singularity",
        };

        // Bespoke individual names for hero slots (Head, Chest, Hands, Feet) + slot nouns for limbs
        private static readonly string[] HeadFrontNames =
        {
            "Noble-V Visor", "Grenadier EOD Brow", "Vanguard Fin-Mask", "Shade-Eye Optic", "Recon Rangefinder",
            "Gungnir Arc-Helm", "Vulcan Commando Face", "Juggernaut Blast-Shield", "Locus Prism Mask", "Aegis Hardlight Visor",
            "Winged Aero-Helm", "Bunker Slit-Face", "Kabuto Horned Crest", "Caged Floodlight Mask", "Phantom Hooded Cowl", "Citadel Reactor Eye",
            "Junkyard Welder Mask", "Borehole Miner Lamp", "Crystalline Glacier Crown", "Six-Optic Mandible", "Foundry Slag Grate",
            "Mark-V Diving Bell", "Tusked Oni War-Mask", "Hurricane Radar Ring", "Royal Nemes Headdress", "Crowned Halo Faceplate", "Fractured Void Crown",
        };

        private static readonly string[] HandFrontNames =
        {
            "Riveted Knuckle Guard", "ERA Blast Cestus", "Conduit Shock-Glove", "Serrated Saw-Knuckles", "Afterburn Thrust-Fist",
            "Tesla Coil Gauntlet", "Salvo Micro-Pod Fist", "Pile-Driver Ram-Fist", "Stealth Claw-Mitt", "Hardlight Shield-Fist",
            "Aero Needle-Talons", "Forged Sledge-Block", "Lacquered Kote Gauntlet", "Demolition Crusher Jaws", "Twin Phase-Daggers", "Triple Piston Mega-Fist",
            "Junkyard Wrench-Claw", "Tri-Stage Quarry Auger", "Icicle Spike-Knuckles", "Venom Syringe Fangs", "Superheated Slag-Fist",
            "Hydraulic Crab Pincers", "Demon-Talon War-Claw", "Storm Arc-Cage Fist", "Gilded Scarab Gauntlet", "Radiant Lance-Gauntlet", "Gravity-Well Singularity Fist",
        };

        private static readonly string[] FootFrontNames =
        {
            "Steel-Toe Sabaton", "Recoil Anchor Toe", "Vented Conduit Boot", "Serrated Kicking Cleat", "Ram-Air Sprint Toe",
            "Grounded Copper Toe", "Stabilizer Toe-Cap", "Ballast Stomp-Boot", "Silent Prowler Claw", "Hardlight Skid-Toe",
            "Swept Aero Talon", "Bulldozer Blade-Foot", "Split-Toe War-Tabi", "Rebar Steel-Toe Tread", "Shadow Needle-Claw", "Hydraulic Anchor-Tread",
            "Chained Scrap-Plate Boot", "Tri-Spike Rock-Clamp", "Glacier Crampon Skate", "Segmented Mantis-Claw", "Cinder-Grate Forge Boot",
            "Weighted Lead Dive-Boot", "Armored War-Hoof", "Storm-Skid Turbine Toe", "Gilded Pyramid Sabaton", "Winged Levitation Boot", "Obsidian Rift-Prism Toe",
        };

        private static readonly string[] SlotNouns =
        {
            "Thigh Plate", "Thigh Guard",          // ThighFront, ThighBack
            "Shin Greave", "Calf Thruster",        // CalfFront, CalfBack
            "Toe Sabaton", "Heel Spur",            // FootFront, FootBack
            "Chest Core", "Dorsal Rig",            // BodyFront, BodyBack
            "Pauldron", "Shoulder Cowling",        // ShoulderFront, ShoulderBack
            "Bicep Plate", "Tricep Vent",          // UpperArmFront, UpperArmBack
            "Vambrace", "Forearm Strut",           // LowerArmFront, LowerArmBack
            "Gauntlet", "Wrist Backing",           // HandFront, HandBack
            "Faceplate", "Occiput Shell",          // HeadFront, HeadBack
        };

        // Baseline rarity of each of the 27 sculpted styles (individual parts shift +/- 1 tier per slot so nothing is locked to a rigid set!)
        private static readonly PartRarity[] BaseStyleRarities =
        {
            PartRarity.Common,    // 01 Ironclad
            PartRarity.Common,    // 02 Bastion
            PartRarity.Common,    // 03 Overclock (League 1 Lightweight starter tier!)
            PartRarity.Uncommon,  // 04 Ripjaw
            PartRarity.Uncommon,  // 05 Afterburn
            PartRarity.Rare,      // 06 Voltaic
            PartRarity.Rare,      // 07 Salvo
            PartRarity.Rare,      // 08 Goliath
            PartRarity.Rare,      // 09 Mantis
            PartRarity.Superior,  // 10 Aegis
            PartRarity.Rare,      // 11 Valkyrie
            PartRarity.Common,    // 12 Anvil
            PartRarity.Superior,  // 13 Ronin
            PartRarity.Uncommon,  // 14 Hazard
            PartRarity.Epic,      // 15 Wraith
            PartRarity.Epic,      // 16 Titan
            PartRarity.Common,    // 17 Scrapper
            PartRarity.Uncommon,  // 18 Driller
            PartRarity.Rare,      // 19 Cryo
            PartRarity.Superior,  // 20 Venom
            PartRarity.Epic,      // 21 Inferno
            PartRarity.Exotic,    // 22 Kraken
            PartRarity.Exotic,    // 23 Oni
            PartRarity.Exotic,    // 24 Tempest
            PartRarity.Legendary, // 25 Pharaoh
            PartRarity.Legendary, // 26 Seraph
            PartRarity.Mythic,    // 27 Voidwalker
        };

        private static readonly PartVfxKind[] VfxKinds =
        {
            PartVfxKind.None,           // 01 Ironclad
            PartVfxKind.None,           // 02 Bastion
            PartVfxKind.ElectricArcs,   // 03 Overclock
            PartVfxKind.Sparks,         // 04 Ripjaw
            PartVfxKind.JetEmbers,      // 05 Afterburn
            PartVfxKind.ElectricArcs,   // 06 Voltaic
            PartVfxKind.JetEmbers,      // 07 Salvo
            PartVfxKind.SteamVent,      // 08 Goliath
            PartVfxKind.None,           // 09 Mantis
            PartVfxKind.SeraphRadiance, // 10 Aegis
            PartVfxKind.SeraphRadiance, // 11 Valkyrie
            PartVfxKind.SteamVent,      // 12 Anvil
            PartVfxKind.Sparks,         // 13 Ronin
            PartVfxKind.BeaconPulse,    // 14 Hazard
            PartVfxKind.VoidRift,       // 15 Wraith
            PartVfxKind.SteamVent,      // 16 Titan
            PartVfxKind.Sparks,         // 17 Scrapper
            PartVfxKind.Sparks,         // 18 Driller
            PartVfxKind.FrostMist,      // 19 Cryo
            PartVfxKind.AcidVapor,      // 20 Venom
            PartVfxKind.InfernoFlames,  // 21 Inferno
            PartVfxKind.AbyssBubbles,   // 22 Kraken
            PartVfxKind.OniWrath,       // 23 Oni
            PartVfxKind.ElectricArcs,   // 24 Tempest
            PartVfxKind.SolarHalo,      // 25 Pharaoh
            PartVfxKind.SeraphRadiance, // 26 Seraph
            PartVfxKind.VoidRift,       // 27 Voidwalker
        };

        private static readonly string[] UniqueTraits =
        {
            "STOCK PLATING",
            "REACTIVE BRICKS",
            "OVERCLOCK CONDUITS [ARC VFX]",
            "SERRATED CLEATS [SPARK VFX]",
            "VECTOR NOZZLES [EMBER VFX]",
            "TESLA COILS [LIGHTNING VFX]",
            "COUNTERMEASURE PODS [FLARE VFX]",
            "PNEUMATIC RAMS [STEAM VFX]",
            "STEALTH PRISMS",
            "HARD-LIGHT RAILS [AURA VFX]",
            "AERO WING-FINS [RADIANT VFX]",
            "SIEGE BUNKER SLABS [STEAM VFX]",
            "SAMURAI LAMELLAR [SPARK VFX]",
            "ROLL-CAGE BEACONS [PULSE VFX]",
            "PHANTOM PHASE COWL [VOID VFX]",
            "FUSION REACTOR DRUMS [STEAM VFX]",
            "WELDED REBAR PLATES [WELD SPARKS]",
            "ROTARY QUARRY AUGERS [DRILL + SPARKS]",
            "LIQUID-NITROGEN SINKS [FROST MIST]",
            "PRESSURIZED ACID VIALS [TOXIC FUMES]",
            "MOLTEN FURNACE STACKS [FIRE + EMBERS]",
            "BATHYSPHERE DOMES [ABYSS BUBBLES]",
            "DEMON TUSKS & STUDS [WRATH EMBERS]",
            "HURRICANE TURBINES [STORM ARCS + ROTOR]",
            "ROYAL SOLAR DISK [GOLDEN HALO AURA]",
            "RADIANT ANGEL WINGS [FEATHER HALO VFX]",
            "OBSIDIAN SINGULARITY [VOID RIFT + ORBIT]",
        };

        private static readonly string[] Perks =
        {
            "Reliable balanced armor with zero stat penalties.",
            "Heavy ballistic plating; trades footwork for raw hull.",
            "Aggressive cooling conduits; light armor, fast recovery.",
            "Serrated impact edges built for raw brawling punch.",
            "High-thrust vector geometry for explosive dodge bursts.",
            "Arc-charged copper coils; boosts strike force & recovery.",
            "Ordnance-grade heavy mount; high punch, heavier draw.",
            "Massive counterweight armor; immovable poise, slower pace.",
            "Ultralight radar-baffled shell built for relentless speed.",
            "Hard-light lattice; strong barrier & stamina, modest power.",
            "Aero foil fins trade hull bulk for blistering dash agility.",
            "Sloped bunker steel absorbs crushing blows at speed cost.",
            "Balanced lamellar craft; sharp strikes & crisp footwork.",
            "Roll-cage industrial build; rugged joints & steady cooling.",
            "Razor-thin stealth cowl; extreme speed & stamina, fragile.",
            "Reactor-backed siege block; devastating hits, heavy drag.",
            "Cheap junkyard rebar; scrappy punch & hull, rough cooling.",
            "Quarry auger hardware; shreds limbs at minor speed cost.",
            "Cryo nitrogen heat-sink; elite stamina regen, lighter punch.",
            "Bio-acid pressurized housing; toxic strike power & agility.",
            "Foundry slag furnace; scorching power, vents heavy heat.",
            "Deep-sea pressure dome; fortress armor, deliberate stride.",
            "Demon-forged war plate; ferocious power, lighter cooling.",
            "Storm turbine intake; wild speed & cooling, lean armor.",
            "Gilded solar relic; elite hybrid punch & armor, heavy frame.",
            "Hard-light feathered artifact; peak agility & stamina, thin hull.",
            "Singularity monolith; extreme power & speed, unstable hull.",
        };

        // Sidegrade-balanced base profiles (arm, spd, pwr, sta, baseCost) — EVERY build has trade-offs (no single meta!)
        private static readonly PartStats[] StyleBaseStats =
        {
            new PartStats( 3,  0,  0,  1,  35),  // 01 Ironclad
            new PartStats( 6, -2,  1, -1,  45),  // 02 Bastion
            new PartStats( 0,  2,  1,  4,  58),  // 03 Overclock
            new PartStats( 1,  1,  4, -1,  55),  // 04 Ripjaw
            new PartStats(-1,  5,  0,  2,  58),  // 05 Afterburn
            new PartStats( 1,  0,  4,  2,  82),  // 06 Voltaic
            new PartStats( 2, -2,  5,  0,  86),  // 07 Salvo
            new PartStats( 7, -3,  3, -2,  90),  // 08 Goliath
            new PartStats(-1,  5,  2,  1,  84),  // 09 Mantis
            new PartStats( 5, -1, -1,  5, 118),  // 10 Aegis
            new PartStats( 0,  5,  1,  3,  88),  // 11 Valkyrie
            new PartStats( 7, -3,  2, -2,  42),  // 12 Anvil
            new PartStats( 2,  4,  4, -2, 122),  // 13 Ronin
            new PartStats( 5, -2,  2,  2,  62),  // 14 Hazard
            new PartStats(-2,  7,  2,  4, 155),  // 15 Wraith
            new PartStats( 8, -4,  6, -2, 162),  // 16 Titan
            new PartStats( 4, -1,  2, -1,  30),  // 17 Scrapper
            new PartStats( 3, -2,  5,  0,  64),  // 18 Driller
            new PartStats( 2,  2, -1,  6,  92),  // 19 Cryo
            new PartStats( 0,  4,  5, -1, 124),  // 20 Venom
            new PartStats( 3, -2,  8, -1, 160),  // 21 Inferno
            new PartStats( 9, -4,  2,  2, 195),  // 22 Kraken
            new PartStats( 4,  1,  8, -3, 200),  // 23 Oni
            new PartStats(-1,  7,  2,  5, 205),  // 24 Tempest
            new PartStats( 7, -2,  7,  1, 290),  // 25 Pharaoh
            new PartStats(-2,  8,  3,  6, 305),  // 26 Seraph
            new PartStats(-3,  6,  9,  2, 410),  // 27 Voidwalker
        };

        /// <summary>
        /// Deterministic per-part rarity: varies individually across slots so every slot has a rich
        /// spread of Common, Uncommon, Rare (all Lv 1!), Superior (Lv 3), Epic (Lv 5), Exotic (Lv 8),
        /// Legendary (Lv 12), and Mythic (Lv 18) standalone parts.
        /// </summary>
        public static PartRarity RarityForPart(ClamshellSlot slot, ClamshellSetArchetype style)
        {
            int b = (int)BaseStyleRarities[Index(style)];
            // Deterministic hash per (slot, style) shifts some non-anchor parts +/- 1 tier for pure individuality
            int h = (((int)slot * 31 + Index(style) * 17) & 0x7FFFFFFF) % 7;
            if (b >= (int)PartRarity.Common && b <= (int)PartRarity.Legendary)
            {
                if (h == 0 && b > 0) b -= 1;
                else if (h == 6 && b < (int)PartRarity.Mythic) b += 1;
            }
            return (PartRarity)Mathf.Clamp(b, 0, (int)PartRarity.Mythic);
        }

        public static PartRarity Rarity(ClamshellSetArchetype style) => BaseStyleRarities[Index(style)];
        public static PartVfxKind Vfx(ClamshellSetArchetype style) => VfxKinds[Index(style)];
        /// <summary>The set's fight effect name (SetTraitCatalog, owner 2026-11-29), e.g. "IGNITE".</summary>
        public static string UniqueTrait(ClamshellSetArchetype style) => "FIGHT EFFECT: " + SetTraitCatalog.Get(style).traitName;

        /// <summary>Pilot level required to buy/unlock a tier. Level 0 starters can buy Common, Uncommon, and Rare!</summary>
        public static int RequiredLevel(PartRarity r)
        {
            switch (r)
            {
                case PartRarity.Common:    return 0;
                case PartRarity.Uncommon:  return 0;
                case PartRarity.Rare:      return 0;
                case PartRarity.Superior:  return 3;
                case PartRarity.Epic:      return 5;
                case PartRarity.Exotic:    return 8;
                case PartRarity.Legendary: return 12;
                case PartRarity.Mythic:    return 18;
                default:                   return 0;
            }
        }

        public static int RequiredLevel(ClamshellSlot slot, ClamshellSetArchetype style) => RequiredLevel(RarityForPart(slot, style));

        public static string RarityLabel(ClamshellSetArchetype style) => RarityLabel(Rarity(style));
        public static string RarityLabel(ClamshellSlot slot, ClamshellSetArchetype style) => RarityLabel(RarityForPart(slot, style));

        public static string RarityLabel(PartRarity r)
        {
            switch (r)
            {
                case PartRarity.Uncommon:  return "UNCOMMON";
                case PartRarity.Rare:      return "RARE";
                case PartRarity.Superior:  return "SUPERIOR";
                case PartRarity.Epic:      return "EPIC";
                case PartRarity.Exotic:    return "EXOTIC";
                case PartRarity.Legendary: return "LEGENDARY";
                case PartRarity.Mythic:    return "MYTHIC";
                default:                   return "COMMON";
            }
        }

        public static Color RarityColor(PartRarity r)
        {
            switch (r)
            {
                case PartRarity.Uncommon:  return IronFaunaPalette.RarityUncommon;
                case PartRarity.Rare:      return IronFaunaPalette.RarityRare;
                case PartRarity.Superior:  return IronFaunaPalette.RaritySuperior;
                case PartRarity.Epic:      return IronFaunaPalette.RarityEpic;
                case PartRarity.Exotic:    return IronFaunaPalette.RarityExotic;
                case PartRarity.Legendary: return IronFaunaPalette.RarityLegendary;
                case PartRarity.Mythic:    return IronFaunaPalette.RarityMythic;
                default:                   return IronFaunaPalette.RarityCommon;
            }
        }

        public static Color RarityColor(ClamshellSetArchetype style) => RarityColor(Rarity(style));
        public static Color RarityColor(ClamshellSlot slot, ClamshellSetArchetype style) => RarityColor(RarityForPart(slot, style));

        public static float RarityStatMultiplier(PartRarity r)
        {
            // Gentle specialization curve so individual build creativity beats pure tier chasing
            switch (r)
            {
                case PartRarity.Uncommon:  return 1.06f;
                case PartRarity.Rare:      return 1.12f;
                case PartRarity.Superior:  return 1.18f;
                case PartRarity.Epic:      return 1.24f;
                case PartRarity.Exotic:    return 1.30f;
                case PartRarity.Legendary: return 1.36f;
                case PartRarity.Mythic:    return 1.42f;
                default:                   return 1.00f;
            }
        }

        public static int RarityPerkSlots(PartRarity r)
        {
            switch (r)
            {
                case PartRarity.Common:    return 0;
                case PartRarity.Uncommon:  return 1;
                case PartRarity.Rare:      return 1;
                case PartRarity.Superior:  return 2;
                case PartRarity.Epic:      return 2;
                case PartRarity.Exotic:    return 3;
                case PartRarity.Legendary: return 3;
                case PartRarity.Mythic:    return 4;
                default:                   return 0;
            }
        }

        /// <summary>Individual sidegrade stats for one specific slot + sculpted style.</summary>
        public static PartStats StatsForPart(ClamshellSlot slot, ClamshellSetArchetype style)
        {
            var s = StyleBaseStats[Index(style)];
            // Subtle per-slot specialization so mixing different arms, legs, chest, and head creates unique builds!
            int slotId = (int)slot;
            int arm = s.armor, spd = s.speed, pwr = s.firepower, sta = s.cooling;
            if (slot == ClamshellSlot.BodyFront || slot == ClamshellSlot.BodyBack) { arm += 2; spd -= 1; }
            else if (slot == ClamshellSlot.HandFront || slot == ClamshellSlot.LowerArmFront) { pwr += 2; sta -= 1; }
            else if (slot == ClamshellSlot.FootFront || slot == ClamshellSlot.CalfBack) { spd += 2; arm -= 1; }
            else if (slot == ClamshellSlot.HeadFront || slot == ClamshellSlot.HeadBack) { sta += 2; }
            // Tiny deterministic per-part personality twist (+/-1 trade-off)
            int twist = ((slotId * 13 + Index(style) * 7) & 0x7FFFFFFF) % 4;
            if (twist == 0) { arm += 1; spd -= 1; }
            else if (twist == 1) { pwr += 1; arm -= 1; }
            else if (twist == 2) { spd += 1; pwr -= 1; }
            else { sta += 1; arm -= 1; }

            var r = RarityForPart(slot, style);
            int tierPrice = Mathf.RoundToInt(s.cost * (1f + (int)r * 0.42f));
            return new PartStats(arm, spd, pwr, sta, Mathf.Max(35, tierPrice));
        }

        public static string StatSummary(ClamshellSlot slot, ClamshellSetArchetype style, int multiplicity = 1)
        {
            var s = StatsForPart(slot, style);
            string F(int v, string tag)
            {
                int val = v * multiplicity;
                return val > 0 ? $"+{val} {tag}" : val < 0 ? $"{val} {tag}" : $"0 {tag}";
            }
            return $"{F(s.armor, "ARM")}  ·  {F(s.speed, "SPD")}  ·  {F(s.firepower, "PWR")}  ·  {F(s.cooling, "STA")}";
        }

        public static string StatSummary(ClamshellSetArchetype style, int multiplicity = 1)
        {
            var s = Stats(style);
            string F(int v, string tag)
            {
                int val = v * multiplicity;
                return val > 0 ? $"+{val} {tag}" : val < 0 ? $"{val} {tag}" : $"0 {tag}";
            }
            return $"{F(s.armor, "ARM")}  ·  {F(s.speed, "SPD")}  ·  {F(s.firepower, "PWR")}  ·  {F(s.cooling, "STA")}";
        }

        public static string SetName(ClamshellSetArchetype style) => StyleMotifs[Index(style)];

        /// <summary>Unique standalone item name for this individual part (never labeled as a "set").</summary>
        public static string PartName(ClamshellSlot slot, ClamshellSetArchetype style)
        {
            int i = Index(style);
            if (slot == ClamshellSlot.HeadFront) return HeadFrontNames[i];
            if (slot == ClamshellSlot.HandFront) return HandFrontNames[i];
            if (slot == ClamshellSlot.FootFront) return FootFrontNames[i];
            int si = Mathf.Clamp((int)slot, 0, SlotNouns.Length - 1);
            return $"{StyleMotifs[i]} {SlotNouns[si]}";
        }

        /// <summary>What the set does in a fight (real, see SetTraitCatalog / MechSetTraits) + its build flavour.</summary>
        public static string Perk(ClamshellSetArchetype style) =>
            SetTraitCatalog.Get(style).description + " Full effect at 16 halves (half the robot). " + Perks[Index(style)];
        public static PartStats Stats(ClamshellSetArchetype style) => StyleBaseStats[Index(style)];

        private static readonly MechWeightClass[] StyleWeightTiers =
        {
            MechWeightClass.Medium, // 01 Ironclad (Common)
            MechWeightClass.Heavy,  // 02 Bastion (Common)
            MechWeightClass.Light,  // 03 Overclock (Common)
            MechWeightClass.Medium, // 04 Ripjaw (Uncommon)
            MechWeightClass.Light,  // 05 Afterburn (Uncommon)
            MechWeightClass.Medium, // 06 Voltaic (Rare)
            MechWeightClass.Medium, // 07 Salvo (Rare)
            MechWeightClass.Heavy,  // 08 Goliath (Rare)
            MechWeightClass.Light,  // 09 Mantis (Rare)
            MechWeightClass.Heavy,  // 10 Aegis (Superior)
            MechWeightClass.Light,  // 11 Valkyrie (Rare)
            MechWeightClass.Heavy,  // 12 Anvil (Common)
            MechWeightClass.Medium, // 13 Ronin (Superior)
            MechWeightClass.Heavy,  // 14 Hazard (Uncommon)
            MechWeightClass.Light,  // 15 Wraith (Epic)
            MechWeightClass.Heavy,  // 16 Titan (Epic)
            MechWeightClass.Medium, // 17 Scrapper (Common)
            MechWeightClass.Medium, // 18 Driller (Uncommon)
            MechWeightClass.Light,  // 19 Cryo (Rare)
            MechWeightClass.Light,  // 20 Venom (Superior)
            MechWeightClass.Heavy,  // 21 Inferno (Epic)
            MechWeightClass.Heavy,  // 22 Kraken (Exotic)
            MechWeightClass.Medium, // 23 Oni (Exotic)
            MechWeightClass.Light,  // 24 Tempest (Exotic)
            MechWeightClass.Heavy,  // 25 Pharaoh (Legendary)
            MechWeightClass.Light,  // 26 Seraph (Legendary)
            MechWeightClass.Medium, // 27 Voidwalker (Mythic)
        };

        public static MechWeightClass WeightTier(ClamshellSetArchetype style) => StyleWeightTiers[Index(style)];

        public static string WeightTierLabel(MechWeightClass wc)
        {
            switch (wc)
            {
                case MechWeightClass.Light: return "LIGHT";
                case MechWeightClass.Heavy: return "HEAVY";
                default: return "MEDIUM";
            }
        }

        public static Color WeightTierColor(MechWeightClass wc)
        {
            switch (wc)
            {
                case MechWeightClass.Light: return IronFaunaPalette.CyanEnergy;
                case MechWeightClass.Heavy: return IronFaunaPalette.HazardYellow;
                default: return IronFaunaPalette.OrangeJointCore;
            }
        }

        public static ClamshellSetArchetype Cycle(ClamshellSetArchetype style, int delta)
        {
            int i = ((Index(style) + delta) % SetCount + SetCount) % SetCount;
            return (ClamshellSetArchetype)i;
        }

        public static ClamshellSetArchetype Random() => (ClamshellSetArchetype)UnityEngine.Random.Range(0, SetCount);

        private static int Index(ClamshellSetArchetype style) => Mathf.Clamp((int)style, 0, SetCount - 1);
    }
}
