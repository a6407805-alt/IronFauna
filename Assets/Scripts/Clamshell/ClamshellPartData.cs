using UnityEngine;

namespace IronFauna.Clamshell
{
    public enum ClamshellSlot
    {
        // Legs (6 slots per leg)
        ThighFront,
        ThighBack,
        CalfFront,
        CalfBack,
        FootFront,
        FootBack,

        // Body (2 slots)
        BodyFront,
        BodyBack,

        // Arms (8 slots per arm)
        ShoulderFront,
        ShoulderBack,
        UpperArmFront,
        UpperArmBack,
        LowerArmFront,
        LowerArmBack,
        HandFront,
        HandBack,

        // Head (2 slots)
        HeadFront,
        HeadBack
    }

    public enum PartRarity
    {
        Common = 0,     // White         — Lv 1
        Uncommon = 1,   // Green         — Lv 1
        Rare = 2,       // Blue          — Lv 1 (Max tier buyable at Lv 1)
        Superior = 3,   // Teal          — Lv 3
        Epic = 4,       // Purple        — Lv 5
        Exotic = 5,     // Magenta       — Lv 8
        Legendary = 6,  // Gold          — Lv 12
        Mythic = 7      // Solar Crimson — Lv 18
    }

    public enum PartVfxKind
    {
        None = 0,
        Sparks,         // Mechanical grind / weld sparks (Scrapper, Ripjaw, Driller)
        SteamVent,      // Pressurized steam puffs (Goliath, Anvil, Titan)
        BeaconPulse,    // Pulsing industrial hazard beacon (Hazard)
        JetEmbers,      // Thruster flame & embers (Afterburn, Salvo)
        ElectricArcs,   // Crackling Tesla lightning arcs (Voltaic, Tempest)
        FrostMist,      // Drifting subzero cryo mist & snowflakes (Cryo)
        AcidVapor,      // Bubbling toxic acid spores (Venom)
        InfernoFlames,  // Rising furnace fire & molten cinders (Inferno)
        AbyssBubbles,   // Bioluminescent deep-sea bubbles & pressure steam (Kraken)
        OniWrath,       // Rising crimson demon embers (Oni)
        SolarHalo,      // Orbiting gilded sun-sparks & golden aura (Pharaoh)
        SeraphRadiance, // Floating radiant hard-light feathers & halo motes (Seraph, Aegis, Valkyrie)
        VoidRift        // Swirling dark violet void smoke & glitch shards (Voidwalker, Wraith)
    }

    public enum ClamshellSetArchetype
    {
        Set01_Ironclad,   // Standard flat chamfered plates + off-white stripe / hazard block
        Set02_Bastion,    // ERA reactive armor bricks / reserve ammo & recoil anchor
        Set03_Overclock,  // Cut-out cyan conduit frames / angled heat-sink radiator louvers
        Set04_Ripjaw,     // Serrated steel kicking cleats & saw-blades / twin micro-thrusters
        Set05_Afterburn,  // Ram-air intake scoops / vectored rectangular rocket nozzles
        Set06_Voltaic,    // Copper Tesla induction coils & arc-nodes / capacitor cell banks
        Set07_Salvo,      // Flush micro-missile launcher doors / chaff & flare dispensers
        Set08_Goliath,    // Heavy pneumatic pile-driver rams / counterweight ballast tanks
        Set09_Mantis,     // Faceted radar-deflecting stealth prisms / baffled ECM shrouds
        Set10_Aegis,      // Slotted cyan hard-light projector rails / field-inverter packs
        Set11_Valkyrie,   // Swept aero wing-fins & intake vanes
        Set12_Anvil,      // Sloped siege bunker plates & tow shackles
        Set13_Ronin,      // Layered samurai lamellar plates & katana vents
        Set14_Hazard,     // Industrial roll-cage bars & warning beacons
        Set15_Wraith,     // Angular stealth cowls & silent heat pipes
        Set16_Titan,      // Twin dorsal reactor cores & hydraulic siege blocks
        Set17_Scrapper,   // Welded corrugated scrapyard plates & rebar struts
        Set18_Driller,    // Rotating quarry auger cones & rock-anchor claws
        Set19_Cryo,       // Crystalline frost heat-sinks & liquid-nitrogen canisters
        Set20_Venom,      // Bio-mechanical chitin ribs & pressurized acid vials
        Set21_Inferno,    // Forged furnace chimneys & molten slag ribcage
        Set22_Kraken,     // Deep-sea bathysphere domes & hydraulic crab pincers
        Set23_Oni,        // Demon-fanged tusked mask & studded tetsubo war-plates
        Set24_Tempest,    // Hurricane turbine shrouds & lightning-rod spires
        Set25_Pharaoh,    // Gilded royal Nemes crest & radiant solar-disk armor
        Set26_Seraph,     // Multi-feathered radiant hard-light wings & halo crown
        Set27_Voidwalker  // Split obsidian monoliths & dimensional singularity rifts
    }

    public enum LegPosePreset
    {
        Pose1_HumanLeg,
        Pose2_ChickenBendForward,
        Pose3_ReverseExtended,
        Pose4_ChickenBendBackward,
        Pose5_ReverseCriticalFold
    }

    [CreateAssetMenu(fileName = "ClamshellPart", menuName = "IronFauna/Clamshell Part Data")]
    public class ClamshellPartData : ScriptableObject
    {
        public string partId = "IF_PART_01";
        public string displayName = "Ironclad Front Shell";
        public ClamshellSlot slot = ClamshellSlot.ThighFront;
        public ClamshellSetArchetype setArchetype = ClamshellSetArchetype.Set01_Ironclad;

        [Header("Optional Custom Blender Prefab (Uses Procedural Clamshell if Null)")]
        public GameObject customPartPrefab;

        [Header("Gameplay Modifiers (No Weight Classes — Pure Build Tradeoffs)")]
        public float armorBonus = 25f;
        public float moveSpeedMultiplier = 1.0f;
        public float weaponDamageMultiplier = 1.0f;
        public float cooldownMultiplier = 1.0f;
        public int creditCost = 100;
    }
}
