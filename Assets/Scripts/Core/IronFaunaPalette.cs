using UnityEngine;

namespace IronFauna.Core
{
    /// <summary>
    /// Single source of truth for IronFauna's Borderlands x Zoids Clamshell Art Bible palette.
    /// Defined with pure C# Color32 structs so static initialization is 100% deterministic.
    /// </summary>
    public static class IronFaunaPalette
    {
        // Arena & Environment
        public static readonly Color FloorTan          = new Color32(0xC8, 0xB8, 0x9A, 0xFF); // #C8B89A Warm tan blueprint grid deck
        public static readonly Color GunmetalFrame     = new Color32(0x3A, 0x3F, 0x46, 0xFF); // #3A3F46 Bare gunmetal skeleton & arena walls
        public static readonly Color DarkIron          = new Color32(0x23, 0x27, 0x2D, 0xFF); // #23272D Sole pads, latches, inner sockets

        // Clamshell Armor Palette
        public static readonly Color CrimsonFront      = new Color32(0xC8, 0x28, 0x2E, 0xFF); // #C8282E Front / Outer clamshell halves
        public static readonly Color MaroonRear        = new Color32(0x6E, 0x1E, 0x26, 0xFF); // #6E1E26 Rear / Inner clamshell halves
        public static readonly Color OffWhitePanel     = new Color32(0xF0, 0xEC, 0xE1, 0xFF); // #F0ECE1 Off-white panel strips & stencils
        public static readonly Color HazardYellow      = new Color32(0xE6, 0xB8, 0x00, 0xFF); // #E6B800 Hazard warning stripes

        // Shadows & Outlines
        public static readonly Color ShadowSlate       = new Color32(0x1E, 0x22, 0x29, 0xFF); // #1E2229 Palette-tinted toon shadow & ink outline

        // Emissive Accents (HDR-ready)
        public static readonly Color OrangeJointCore   = new Color32(0xFF, 0x7A, 0x1A, 0xFF); // #FF7A1A Exposed rotary joint core glow
        public static readonly Color CyanEnergy        = new Color32(0x24, 0xE5, 0xFF, 0xFF); // #24E5FF Sensor optics, radiators & hard-light
        public static readonly Color CopperCoil        = new Color32(0xC8, 0x6D, 0x3B, 0xFF); // #C86D3B Voltaic induction coils
        public static readonly Color GoldTrim          = new Color32(0xF5, 0xC0, 0x2E, 0xFF); // #F5C02E Legendary gilded plating & crowns
        public static readonly Color PlasmaFlame       = new Color32(0xFF, 0x45, 0x12, 0xFF); // #FF4512 Inferno furnace core & embers
        public static readonly Color AcidVenom         = new Color32(0x39, 0xF5, 0x42, 0xFF); // #39F542 Venom bio-acid vials & fumes
        public static readonly Color FrostCrystal      = new Color32(0x74, 0xEA, 0xFF, 0xFF); // #74EAFF Cryo prisms & subzero mist
        public static readonly Color VoidEnergy        = new Color32(0xA6, 0x38, 0xFF, 0xFF); // #A638FF Wraith / Voidwalker rift energy
        public static readonly Color WireframeHolo     = new Color32(0x30, 0xD8, 0xFF, 0xFF); // #30D8FF Empty-slot holographic wireframe

        // Loot Rarity Tiers (8 Tiers: Common White -> Mythic Solar)
        public static readonly Color RarityCommon      = new Color32(0xE2, 0xE6, 0xEC, 0xFF); // #E2E6EC Tier 0: Common (White, Lv 1)
        public static readonly Color RarityUncommon    = new Color32(0x36, 0xD9, 0x6E, 0xFF); // #36D96E Tier 1: Uncommon (Green, Lv 1)
        public static readonly Color RarityRare        = new Color32(0x3B, 0x9E, 0xFF, 0xFF); // #3B9EFF Tier 2: Rare (Blue, Lv 1)
        public static readonly Color RaritySuperior    = new Color32(0x22, 0xF0, 0xC8, 0xFF); // #22F0C8 Tier 3: Superior (Teal, Lv 3)
        public static readonly Color RarityEpic        = new Color32(0xB8, 0x4E, 0xFF, 0xFF); // #B84EFF Tier 4: Epic (Purple, Lv 5)
        public static readonly Color RarityExotic      = new Color32(0xFF, 0x3E, 0x9A, 0xFF); // #FF3E9A Tier 5: Exotic (Magenta, Lv 8)
        public static readonly Color RarityLegendary   = new Color32(0xFF, 0xC8, 0x24, 0xFF); // #FFC824 Tier 6: Legendary (Gold, Lv 12)
        public static readonly Color RarityMythic      = new Color32(0xFF, 0x52, 0x26, 0xFF); // #FF5226 Tier 7: Mythic (Solar Crimson, Lv 18)
        public static readonly Color ContrabandRed     = new Color32(0xFF, 0x2E, 0x4C, 0xFF); // #FF2E4C Black Market contraband accent

        // Lighting Story
        public static readonly Color KeyLightWarm      = new Color32(0xFF, 0xF0, 0xD6, 0xFF); // #FFF0D6 Warm industrial directional key
        public static readonly Color AmbientSkyCool    = new Color32(0x5A, 0x68, 0x7E, 0xFF); // #5A687E Cool slate sky bounce
        public static readonly Color AmbientEquatorMid = new Color32(0x7E, 0x76, 0x6B, 0xFF); // #7E766B Neutral warm-gray equator
        public static readonly Color AmbientGroundDark = new Color32(0x3B, 0x34, 0x2C, 0xFF); // #3B342C Warm ground bounce

        // Blueprint grid lines (title / garage floor)
        public static readonly Color GridLineLight     = new Color32(0xDA, 0xCC, 0xB0, 0xFF); // #DACCB0 Minor grid line
        public static readonly Color GridLineDark      = new Color32(0xA8, 0x96, 0x74, 0xFF); // #A89674 Major grid line

        // UI neutrals (multiplier white for uGUI tints)
        public static readonly Color UiNeutral         = new Color32(0xFF, 0xFF, 0xFF, 0xFF); // #FFFFFF Untinted UI graphic
        public static readonly Color UiPanel           = new Color32(0x0A, 0x0F, 0x17, 0xFF); // #0A0F17 Garage panel backing (used translucent)
        public static readonly Color UiButton          = new Color32(0x1A, 0x23, 0x30, 0xFF); // #1A2330 Idle button / row control
        public static readonly Color UiSelect          = new Color32(0x2F, 0x5F, 0x8F, 0xFF); // #2F5F8F Hovered / selected control
        public static readonly Color UiText            = new Color32(0xDC, 0xE4, 0xEE, 0xFF); // #DCE4EE Primary readout text
        public static readonly Color UiTextDim         = new Color32(0x85, 0x92, 0xA3, 0xFF); // #8592A3 Labels and hints
        public static readonly Color UiAccent          = new Color32(0xA9, 0xD4, 0xFF, 0xFF); // #A9D4FF Header readouts, rules, stat bars
        // Damage-status colours (HUD robot outline, overhead health bars)
        public static readonly Color UiStatusGood      = new Color32(0x3F, 0xD4, 0x6B, 0xFF); // #3FD46B Part healthy
        public static readonly Color UiStatusHurt      = new Color32(0xE6, 0xB8, 0x00, 0xFF); // #E6B800 Part injured (HazardYellow)
        public static readonly Color UiStatusBad       = new Color32(0xC8, 0x28, 0x2E, 0xFF); // #C8282E Part critical (CrimsonFront)
        public static readonly Color UiStatusGone      = new Color32(0x5A, 0x60, 0x68, 0xFF); // #5A6068 Part torn off

        // Hangar studio (realistic look)
        public static readonly Color SteelBare         = new Color32(0x5C, 0x63, 0x6D, 0xFF); // #5C636D Machined skeleton steel
        public static readonly Color SteelCast         = new Color32(0x3A, 0x40, 0x48, 0xFF); // #3A4048 Matte cast skeleton metal
        public static readonly Color SteelBlack        = new Color32(0x1C, 0x20, 0x26, 0xFF); // #1C2026 Blackened recesses, conduits, treads
        public static readonly Color SteelDark         = new Color32(0x2C, 0x31, 0x38, 0xFF); // #2C3138 Blackened steel: joints caps, cables, treads
        public static readonly Color StudioBackdrop    = new Color32(0x0B, 0x12, 0x1C, 0xFF); // #0B121C Hangar void behind the mech
        public static readonly Color StudioFloor       = new Color32(0x16, 0x1B, 0x23, 0xFF); // #161B23 Polished hangar deck
        public static readonly Color StudioFloorLine   = new Color32(0x24, 0x2C, 0x38, 0xFF); // #242C38 Deck panel seams
        public static readonly Color StudioKey         = new Color32(0xFF, 0xF4, 0xE6, 0xFF); // #FFF4E6 Overhead key light
        public static readonly Color StudioRim         = new Color32(0x8F, 0xC4, 0xFF, 0xFF); // #8FC4FF Cool rim light from behind
        public static readonly Color StudioFill        = new Color32(0x4A, 0x5A, 0x72, 0xFF); // #4A5A72 Soft fill / ambient sky
        public static readonly Color StudioAmbientLow  = new Color32(0x0E, 0x12, 0x18, 0xFF); // #0E1218 Ambient ground

        // Brawl terrain (rocky hill island & multi-stage palettes)
        public static readonly Color TerrainDirt       = new Color32(0x5B, 0x4E, 0x40, 0xFF); // #5B4E40 Packed dirt / scrub
        public static readonly Color TerrainRock       = new Color32(0x6E, 0x6A, 0x63, 0xFF); // #6E6A63 Weathered basalt
        public static readonly Color TerrainRockDark   = new Color32(0x3E, 0x3B, 0x37, 0xFF); // #3E3B37 Cliff faces, shadowed rock
        public static readonly Color SkyHaze           = new Color32(0x8C, 0x9B, 0xAA, 0xFF); // #8C9BAA Overcast sky / distance fog
        public static readonly Color SunWarm           = new Color32(0xFF, 0xE6, 0xC4, 0xFF); // #FFE6C4 Low afternoon sun

        // Stage palettes (Foundry, Orbital, Scrapyard, Glacier)
        public static readonly Color FoundryDeck       = new Color32(0x2B, 0x28, 0x26, 0xFF); // #2B2826 Sooty smelter deck
        public static readonly Color FoundryRust       = new Color32(0x6E, 0x38, 0x26, 0xFF); // #6E3826 Oxidised foundry girder
        public static readonly Color FoundrySky        = new Color32(0x38, 0x22, 0x1A, 0xFF); // #38221A Smelter smoke haze
        public static readonly Color OrbitalDeck       = new Color32(0xC8, 0xD2, 0xDC, 0xFF); // #C8D2DC High-altitude dish ceramic
        public static readonly Color OrbitalSky        = new Color32(0x16, 0x28, 0x44, 0xFF); // #162844 Stratosphere deep blue
        public static readonly Color ScrapyardSand     = new Color32(0x78, 0x64, 0x4C, 0xFF); // #78644C Rusty pit floor
        public static readonly Color ScrapyardSky      = new Color32(0x9E, 0x84, 0x68, 0xFF); // #9E8468 Dusty colosseum haze
        public static readonly Color GlacierIce        = new Color32(0x9A, 0xBE, 0xD8, 0xFF); // #9ABED8 Glacial blue ice
        public static readonly Color GlacierSnow       = new Color32(0xD8, 0xE4, 0xEE, 0xFF); // #D8E4EE Packed ridge snow
        public static readonly Color GlacierSky        = new Color32(0x6C, 0x88, 0xA6, 0xFF); // #6C88A6 Subzero storm sky

        // City & Forest Stage palettes
        public static readonly Color CityAsphalt       = new Color32(0x48, 0x4E, 0x58, 0xFF); // #484E58 Urban street asphalt
        public static readonly Color CityConcrete      = new Color32(0x98, 0xA2, 0xAE, 0xFF); // #98A2AE Skyscraper concrete facade
        public static readonly Color CityGlass         = new Color32(0x4C, 0x86, 0xB8, 0xFF); // #4C86B8 Office tower glass
        public static readonly Color CitySky           = new Color32(0x3A, 0x4E, 0x6E, 0xFF); // #3A4E6E Dusk metropolitan skyline
        public static readonly Color ForestMoss        = new Color32(0x46, 0x62, 0x3A, 0xFF); // #46623A Mossy forest floor
        public static readonly Color ForestBark        = new Color32(0x8A, 0x4E, 0x32, 0xFF); // #8A4E32 Warm redwood tree trunk bark
        public static readonly Color ForestCanopy      = new Color32(0x3A, 0x7A, 0x42, 0xFF); // #3A7A42 Pine / redwood foliage
        public static readonly Color ForestSky         = new Color32(0x88, 0xA8, 0x9C, 0xFF); // #88A89C Misty timberland sky

        // Stage looks (BrawlStageLook): baked ground detail, skies, lighting and set dressing
        public static readonly Color MesaDust          = new Color32(0x8A, 0x74, 0x58, 0xFF); // #8A7458 Pale trail dust
        public static readonly Color MesaGrass         = new Color32(0x6B, 0x6A, 0x3A, 0xFF); // #6B6A3A Dry olive scrub grass
        public static readonly Color MesaSkyZenith     = new Color32(0x3E, 0x62, 0x8E, 0xFF); // #3E628E Late-afternoon zenith
        public static readonly Color MesaSkyHorizon    = new Color32(0xD9, 0xC3, 0xA0, 0xFF); // #D9C3A0 Warm dusty horizon
        public static readonly Color MesaSun           = new Color32(0xFF, 0xD9, 0xA8, 0xFF); // #FFD9A8 Low golden sun
        public static readonly Color FoundryPlate      = new Color32(0x3C, 0x3B, 0x3A, 0xFF); // #3C3B3A Scorched steel deck plate
        public static readonly Color FoundrySeam       = new Color32(0x14, 0x13, 0x12, 0xFF); // #141312 Plate seams and soot
        public static readonly Color FoundryMolten     = new Color32(0xFF, 0x5A, 0x10, 0xFF); // #FF5A10 Molten metal glow
        public static readonly Color FoundrySkyZenith  = new Color32(0x10, 0x0B, 0x09, 0xFF); // #100B09 Smoke-black sky
        public static readonly Color FoundrySkyHorizon = new Color32(0x6A, 0x30, 0x16, 0xFF); // #6A3016 Furnace-lit smoke
        public static readonly Color OrbitalPanel      = new Color32(0xD7, 0xDE, 0xE6, 0xFF); // #D7DEE6 Ceramic dish panel
        public static readonly Color OrbitalSeam       = new Color32(0x6E, 0x7A, 0x88, 0xFF); // #6E7A88 Panel seams
        public static readonly Color OrbitalSkyZenith  = new Color32(0x04, 0x09, 0x1A, 0xFF); // #04091A Near-space black-blue
        public static readonly Color OrbitalSkyHorizon = new Color32(0x4A, 0x86, 0xCC, 0xFF); // #4A86CC Thin bright limb
        public static readonly Color OrbitalCloud      = new Color32(0xE8, 0xEE, 0xF4, 0xFF); // #E8EEF4 Cloud sea far below
        public static readonly Color OrbitalPlanet     = new Color32(0xB8, 0x8A, 0x6A, 0xFF); // #B88A6A Gas giant / moon in the sky
        public static readonly Color ScrapOil          = new Color32(0x2A, 0x24, 0x1E, 0xFF); // #2A241E Oil stains
        public static readonly Color ScrapSkyZenith    = new Color32(0x4E, 0x4A, 0x6E, 0xFF); // #4E4A6E Dusk violet
        public static readonly Color ScrapSkyHorizon   = new Color32(0xE8, 0x9A, 0x5A, 0xFF); // #E89A5A Rust sunset
        public static readonly Color ScrapSun          = new Color32(0xFF, 0xB0, 0x70, 0xFF); // #FFB070 Sunset key light
        public static readonly Color GlacierDeepIce    = new Color32(0x3E, 0x7C, 0xA8, 0xFF); // #3E7CA8 Deep blue ice
        public static readonly Color GlacierCrack     = new Color32(0x1C, 0x3A, 0x56, 0xFF); // #1C3A56 Crevasse shadow
        public static readonly Color GlacierSkyZenith  = new Color32(0x5E, 0x78, 0x98, 0xFF); // #5E7898 Cold zenith
        public static readonly Color GlacierSkyHorizon = new Color32(0xD6, 0xE2, 0xEC, 0xFF); // #D6E2EC Whiteout horizon
        public static readonly Color GlacierAurora     = new Color32(0x5C, 0xFF, 0xB0, 0xFF); // #5CFFB0 Faint aurora
        public static readonly Color CitySidewalk      = new Color32(0x6E, 0x73, 0x7A, 0xFF); // #6E737A Concrete paving
        public static readonly Color CitySkyZenith     = new Color32(0x06, 0x09, 0x16, 0xFF); // #060916 Night zenith
        public static readonly Color CitySkyHorizon    = new Color32(0x3A, 0x30, 0x5E, 0xFF); // #3A305E Light-polluted horizon
        public static readonly Color CityNeonPink      = new Color32(0xFF, 0x3E, 0x9A, 0xFF); // #FF3E9A Neon signage
        public static readonly Color CityWindow        = new Color32(0xFF, 0xD3, 0x8A, 0xFF); // #FFD38A Lit office windows
        public static readonly Color ForestLitter      = new Color32(0x6A, 0x4A, 0x30, 0xFF); // #6A4A30 Needle and leaf litter
        public static readonly Color ForestDirt        = new Color32(0x4A, 0x3A, 0x2A, 0xFF); // #4A3A2A Trail dirt
        public static readonly Color ForestFern        = new Color32(0x2E, 0x5A, 0x2E, 0xFF); // #2E5A2E Fern undergrowth
        public static readonly Color ForestSkyZenith   = new Color32(0x7F, 0xA6, 0xB8, 0xFF); // #7FA6B8 Morning zenith
        public static readonly Color ForestSkyHorizon  = new Color32(0xD8, 0xE0, 0xC8, 0xFF); // #D8E0C8 Misty horizon
        public static readonly Color ForestSun         = new Color32(0xFF, 0xE8, 0xB8, 0xFF); // #FFE8B8 Soft morning sun
        public static readonly Color StageBlack        = new Color32(0x00, 0x00, 0x00, 0xFF); // #000000 Unlit / no emission
        public static readonly Color StageWhite        = new Color32(0xFF, 0xFF, 0xFF, 0xFF); // #FFFFFF Neutral tint
        public static readonly Color StageGrey         = new Color32(0x80, 0x80, 0x80, 0xFF); // #808080 Neutral detail (x2 multiply)
        public static readonly Color StageNormalFlat   = new Color32(0x80, 0x80, 0xFF, 0xFF); // #8080FF Flat tangent-space normal

        // Garage paint schemes (front / rear halves). Index 0 is the art-bible default.
        public static readonly Color DesertFront       = new Color32(0xC9, 0xA1, 0x5B, 0xFF); // #C9A15B Desert Raider front
        public static readonly Color DesertRear        = new Color32(0x7A, 0x5A, 0x2E, 0xFF); // #7A5A2E Desert Raider rear
        public static readonly Color ArcticFront       = new Color32(0xDD, 0xE3, 0xE8, 0xFF); // #DDE3E8 Arctic Hunter front
        public static readonly Color ArcticRear        = new Color32(0x6F, 0x7F, 0x8C, 0xFF); // #6F7F8C Arctic Hunter rear
        public static readonly Color NightFront        = new Color32(0x4A, 0x52, 0x60, 0xFF); // #4A5260 Night Ops front
        public static readonly Color NightRear         = new Color32(0x2A, 0x2F, 0x38, 0xFF); // #2A2F38 Night Ops rear
        public static readonly Color JungleFront       = new Color32(0x5E, 0x7A, 0x3E, 0xFF); // #5E7A3E Jungle Stalker front
        public static readonly Color JungleRear        = new Color32(0x2F, 0x44, 0x26, 0xFF); // #2F4426 Jungle Stalker rear
        public static readonly Color CobaltFront       = new Color32(0x2F, 0x6F, 0xC8, 0xFF); // #2F6FC8 Cobalt Lancer front
        public static readonly Color CobaltRear        = new Color32(0x1B, 0x35, 0x66, 0xFF); // #1B3566 Cobalt Lancer rear

        // Lobby pit (title-screen underground sparring ring, party hub, coaches, betting)
        public static readonly Color PitConcrete       = new Color32(0x1A, 0x1C, 0x20, 0xFF); // #1A1C20 Wet underground concrete floor
        public static readonly Color PitWall           = new Color32(0x24, 0x26, 0x2A, 0xFF); // #24262A Pit retaining walls
        public static readonly Color PitCanvas         = new Color32(0x4A, 0x4D, 0x52, 0xFF); // #4A4D52 Scuffed steel ring deck
        public static readonly Color PitCanvasLine     = new Color32(0x30, 0x33, 0x38, 0xFF); // #303338 Deck plate seams
        public static readonly Color PitRust           = new Color32(0x5E, 0x34, 0x22, 0xFF); // #5E3422 Rusted girders, chain-link frames
        public static readonly Color PitSpot           = new Color32(0xFF, 0xE8, 0xC8, 0xFF); // #FFE8C8 Tungsten fight spotlights
        public static readonly Color PitAmberLamp      = new Color32(0xFF, 0x9A, 0x3C, 0xFF); // #FF9A3C Caged sodium work lamps
        public static readonly Color PitFog            = new Color32(0x08, 0x09, 0x0C, 0xFF); // #08090C Smoky pit darkness
        public static readonly Color CornerBlue        = new Color32(0x2E, 0x7B, 0xFF, 0xFF); // #2E7BFF Blue corner (P1)
        public static readonly Color CornerBlueDark    = new Color32(0x14, 0x2E, 0x66, 0xFF); // #142E66 Blue corner pad shadow
        public static readonly Color CornerRed         = new Color32(0xE8, 0x2C, 0x30, 0xFF); // #E82C30 Red corner (P2)
        public static readonly Color CornerRedDark     = new Color32(0x5C, 0x12, 0x16, 0xFF); // #5C1216 Red corner pad shadow
        public static readonly Color CornerNeutral     = new Color32(0xC8, 0xCC, 0xD2, 0xFF); // #C8CCD2 Neutral corners / P3-P4
        public static readonly Color CoachSkin         = new Color32(0xB0, 0x86, 0x6A, 0xFF); // #B0866A Coach face and hands
        public static readonly Color CoachSkinDark     = new Color32(0x6E, 0x4E, 0x3A, 0xFF); // #6E4E3A Coach face, darker tone
        public static readonly Color CoachBoots        = new Color32(0x14, 0x15, 0x18, 0xFF); // #141518 Work boots, headset
        public static readonly Color CoachTablet       = new Color32(0x7C, 0xE8, 0xFF, 0xFF); // #7CE8FF Glowing telemetry tablet screen
        public static readonly Color ScrapGold         = new Color32(0xFF, 0xC4, 0x3A, 0xFF); // #FFC43A Scrap coin / wager badge
        public static readonly Color HostCrown         = new Color32(0xFF, 0xD2, 0x4A, 0xFF); // #FFD24A Party host crown
        public static readonly Color PartyReady        = new Color32(0x3F, 0xD4, 0x6B, 0xFF); // #3FD46B Ready pip
        public static readonly Color PartyNotReady     = new Color32(0x5A, 0x60, 0x68, 0xFF); // #5A6068 Not-ready pip
        public static readonly Color MicLive           = new Color32(0x3F, 0xD4, 0x6B, 0xFF); // #3FD46B Party sounds on
        public static readonly Color MicMuted          = new Color32(0xC8, 0x28, 0x2E, 0xFF); // #C8282E Party sounds muted

        /// <summary>Corner colour for a party slot: 0 blue, 1 red, 2-3 neutral.</summary>
        public static Color CornerColor(int slot) => slot == 0 ? CornerBlue : slot == 1 ? CornerRed : CornerNeutral;

        /// <summary>Coach jumpsuit colours (garage COACH SUIT option).</summary>
        public static readonly Color[] CoachSuits =
        {
            new Color32(0x2B, 0x31, 0x3A, 0xFF), // #2B313A Pit-crew charcoal
            new Color32(0x1E, 0x3E, 0x7A, 0xFF), // #1E3E7A Corner blue
            new Color32(0x7A, 0x1E, 0x24, 0xFF), // #7A1E24 Corner red
            new Color32(0x4E, 0x5A, 0x2E, 0xFF), // #4E5A2E Army surplus olive
            new Color32(0xC2, 0x6A, 0x1C, 0xFF), // #C26A1C Hi-vis orange
            new Color32(0xD8, 0xD4, 0xC8, 0xFF), // #D8D4C8 Lab white
            new Color32(0x8C, 0x6E, 0x22, 0xFF), // #8C6E22 VIP Gold jacket
            new Color32(0x46, 0x24, 0x66, 0xFF), // #462466 Underground purple
        };
        public static readonly string[] CoachSuitNames = { "PIT CHARCOAL", "CORNER BLUE", "CORNER RED", "SURPLUS OLIVE", "HI-VIS ORANGE", "LAB WHITE", "VIP GOLD", "NEON PURPLE" };

        public static readonly Color[] CoachSkins =
        {
            new Color32(0xD8, 0xAD, 0x8E, 0xFF), // Fair
            new Color32(0xB0, 0x86, 0x6A, 0xFF), // Tan
            new Color32(0x8A, 0x5E, 0x42, 0xFF), // Bronze
            new Color32(0x52, 0x36, 0x26, 0xFF), // Deep
            new Color32(0x8E, 0x99, 0xA6, 0xFF), // Chrome Cyborg
        };
        public static readonly string[] CoachSkinNames = { "FAIR", "TAN", "BRONZE", "DEEP", "CHROME CYBORG" };

        public static readonly Color[] CoachAccents =
        {
            HazardYellow,
            CyanEnergy,
            CrimsonFront,
            GoldTrim,
            AcidVenom,
            OrangeJointCore,
        };
        public static readonly string[] CoachAccentNames = { "HAZARD YELLOW", "CYBER CYAN", "PIT CRIMSON", "GOLD TRIM", "ACID GREEN", "PLASMA ORANGE" };
        public static readonly string[] CoachHatNames = { "PIT CAP", "WELDING MASK", "BEANIE", "CYBER HELM", "HARD HAT", "HEADSET ONLY" };
        public static readonly string[] CoachEyewearNames = { "NONE", "SHADES", "CYBER EYE", "GOGGLES", "AR VISOR" };
        public static readonly string[] CoachGearNames = { "PIT VEST", "SHOULDER PADS", "TECH PACK", "SAFETY HARNESS", "TRENCH COLLAR" };

        public struct PaintScheme
        {
            public readonly string name;
            public readonly Color front;
            public readonly Color rear;

            public PaintScheme(string name, Color front, Color rear)
            {
                this.name = name;
                this.front = front;
                this.rear = rear;
            }
        }

        public static readonly PaintScheme[] PaintSchemes =
        {
            new PaintScheme("Crimson Standard", CrimsonFront, MaroonRear),
            new PaintScheme("Desert Raider", DesertFront, DesertRear),
            new PaintScheme("Arctic Hunter", ArcticFront, ArcticRear),
            new PaintScheme("Night Ops", NightFront, NightRear),
            new PaintScheme("Jungle Stalker", JungleFront, JungleRear),
            new PaintScheme("Cobalt Lancer", CobaltFront, CobaltRear),
            new PaintScheme("Hazard Works", HazardYellow, GunmetalFrame),
            new PaintScheme("Solar Gold", GoldTrim, CopperCoil),
            new PaintScheme("Venom Acid", AcidVenom, JungleRear),
            new PaintScheme("Void Rift", VoidEnergy, NightRear),
        };

        public static PaintScheme GetPaint(int index)
        {
            int count = PaintSchemes.Length;
            return PaintSchemes[((index % count) + count) % count];
        }

        // ---- Venues (owner 2026-11-29: city street, construction site, skyscraper roof, aquarium, car dealership,
        // underground fight club, Roman colosseum) and the fight coaches' control gear
        public static readonly Color StreetDuskZenith  = new Color32(0x34, 0x45, 0x72, 0xFF); // #344572 Main Street evening sky
        public static readonly Color StreetDuskHorizon = new Color32(0xF0, 0x9A, 0x5E, 0xFF); // #F09A5E Main Street sunset glow
        public static readonly Color StorefrontBrick   = new Color32(0x8A, 0x46, 0x34, 0xFF); // #8A4634 Old brick facades
        public static readonly Color StorefrontAwning  = new Color32(0x2E, 0x7D, 0x5B, 0xFF); // #2E7D5B Green shop awnings
        public static readonly Color SiteOrange        = new Color32(0xF2, 0x6A, 0x1B, 0xFF); // #F26A1B Safety orange, crane paint
        public static readonly Color SiteConcrete      = new Color32(0x9A, 0x96, 0x8E, 0xFF); // #9A968E Raw concrete
        public static readonly Color SiteGravel        = new Color32(0x7C, 0x78, 0x70, 0xFF); // #7C7870 Gravel
        public static readonly Color SiteMud           = new Color32(0x5C, 0x45, 0x30, 0xFF); // #5C4530 Churned mud
        public static readonly Color SiteSkyZenith     = new Color32(0x5E, 0x8F, 0xC7, 0xFF); // #5E8FC7 Hazy noon sky
        public static readonly Color SiteSkyHorizon    = new Color32(0xD9, 0xC9, 0xA8, 0xFF); // #D9C9A8 Dusty horizon
        public static readonly Color RoofConcrete      = new Color32(0x8E, 0x90, 0x96, 0xFF); // #8E9096 Rooftop slab
        public static readonly Color AviationRed       = new Color32(0xFF, 0x26, 0x20, 0xFF); // #FF2620 Mast warning lights
        public static readonly Color RoofSkyZenith     = new Color32(0x1B, 0x22, 0x44, 0xFF); // #1B2244 High-altitude dusk
        public static readonly Color RoofSkyHorizon    = new Color32(0xE8, 0x6A, 0x4A, 0xFF); // #E86A4A Sunset band below the roof
        public static readonly Color RoofCityGlow      = new Color32(0xFF, 0xB8, 0x5C, 0xFF); // #FFB85C Streetlight grid far below
        public static readonly Color AquaDeep          = new Color32(0x0B, 0x3A, 0x5C, 0xFF); // #0B3A5C Deep tank water
        public static readonly Color AquaWater         = new Color32(0x1C, 0x7F, 0xB8, 0xFF); // #1C7FB8 Lit tank water
        public static readonly Color AquaGlass         = new Color32(0x8F, 0xD8, 0xFF, 0xFF); // #8FD8FF Acrylic panels
        public static readonly Color AquaTile          = new Color32(0x1E, 0x2A, 0x36, 0xFF); // #1E2A36 Dark gallery floor
        public static readonly Color CoralPink         = new Color32(0xFF, 0x6F, 0x7A, 0xFF); // #FF6F7A Coral
        public static readonly Color CoralOrange       = new Color32(0xFF, 0x9B, 0x3D, 0xFF); // #FF9B3D Coral, clownfish
        public static readonly Color KelpGreen         = new Color32(0x2F, 0x8F, 0x4E, 0xFF); // #2F8F4E Kelp
        public static readonly Color FishSilver        = new Color32(0xC8, 0xD8, 0xE4, 0xFF); // #C8D8E4 Schooling fish
        public static readonly Color ShowroomTile      = new Color32(0xE9, 0xEB, 0xEE, 0xFF); // #E9EBEE Polished showroom floor
        public static readonly Color ShowroomTrim      = new Color32(0x2B, 0x2F, 0x36, 0xFF); // #2B2F36 Showroom trim, glass mullions
        public static readonly Color DealerRed         = new Color32(0xD7, 0x26, 0x2E, 0xFF); // #D7262E Dealership banners
        public static readonly Color DealerBlue        = new Color32(0x1F, 0x5F, 0xD1, 0xFF); // #1F5FD1 Dealership polos, balloons
        public static readonly Color ShirtWhite        = new Color32(0xF2, 0xF2, 0xEE, 0xFF); // #F2F2EE Salesman shirts, togas
        public static readonly Color SlacksDark        = new Color32(0x23, 0x26, 0x2E, 0xFF); // #23262E Trousers
        public static readonly Color ClubConcrete      = new Color32(0x4A, 0x47, 0x44, 0xFF); // #4A4744 Basement concrete
        public static readonly Color ClubBulb          = new Color32(0xFF, 0xB3, 0x4D, 0xFF); // #FFB34D Bare bulbs
        public static readonly Color ClubHaze          = new Color32(0x4E, 0x42, 0x38, 0xFF); // #4E4238 Cigarette-smoke haze
        public static readonly Color ClubHoodie        = new Color32(0x3D, 0x4A, 0x3A, 0xFF); // #3D4A3A Crowd hoodies
        public static readonly Color ColosseumStone    = new Color32(0xC9, 0xB4, 0x8E, 0xFF); // #C9B48E Travertine
        public static readonly Color ColosseumShade    = new Color32(0x8E, 0x7A, 0x5C, 0xFF); // #8E7A5C Shaded stone
        public static readonly Color ColosseumSand     = new Color32(0xD8, 0xC0, 0x8C, 0xFF); // #D8C08C Arena sand
        public static readonly Color ImperialPurple    = new Color32(0x6B, 0x2C, 0x8F, 0xFF); // #6B2C8F Emperor's box
        public static readonly Color ColosseumSkyZenith  = new Color32(0x4C, 0x86, 0xC8, 0xFF); // #4C86C8 Roman noon
        public static readonly Color ColosseumSkyHorizon = new Color32(0xF2, 0xD8, 0xA8, 0xFF); // #F2D8A8 Sun-bleached horizon
        public static readonly Color IndoorFogAqua     = new Color32(0x0E, 0x4A, 0x6E, 0xFF); // #0E4A6E Aquarium haze
        public static readonly Color IndoorFogShowroom = new Color32(0xC8, 0xCE, 0xD6, 0xFF); // #C8CED6 Showroom haze
        public static readonly Color CoachRemote       = new Color32(0x2A, 0x2D, 0x33, 0xFF); // #2A2D33 RC transmitter body
        public static readonly Color CoachRig          = new Color32(0x16, 0x18, 0x1C, 0xFF); // #16181C Motion-capture suit

        // ---- Coach wardrobe (owner 2026-12-01: coach shop with tiered clothes and accessories) ----
        public static readonly Color WardrobeBlack     = new Color32(0x17, 0x18, 0x1B, 0xFF); // #17181B Black fabric / leather
        public static readonly Color WardrobeCharcoal  = new Color32(0x33, 0x36, 0x3C, 0xFF); // #33363C Charcoal cotton
        public static readonly Color WardrobeWhite     = new Color32(0xEC, 0xEB, 0xE6, 0xFF); // #ECEBE6 Off-white cotton, sneaker uppers
        public static readonly Color WardrobeCream     = new Color32(0xD9, 0xCF, 0xB8, 0xFF); // #D9CFB8 Canvas, tape wraps
        public static readonly Color WardrobeKhaki     = new Color32(0x8A, 0x7E, 0x5E, 0xFF); // #8A7E5E Cargo khaki
        public static readonly Color WardrobeOlive     = new Color32(0x4C, 0x55, 0x36, 0xFF); // #4C5536 Bomber olive
        public static readonly Color WardrobeDenim     = new Color32(0x2C, 0x45, 0x6E, 0xFF); // #2C456E Raw denim
        public static readonly Color WardrobeLeather    = new Color32(0x1E, 0x1B, 0x1A, 0xFF); // #1E1B1A Black leather
        public static readonly Color WardrobeTan       = new Color32(0x8A, 0x5A, 0x34, 0xFF); // #8A5A34 Tan leather, work boots
        public static readonly Color WardrobeSatin     = new Color32(0x8E, 0x12, 0x1E, 0xFF); // #8E121E Champion's robe satin
        public static readonly Color WardrobeLining    = new Color32(0xE0, 0x6A, 0x14, 0xFF); // #E06A14 Bomber flight-orange lining
        public static readonly Color WardrobeHiVis     = new Color32(0xC9, 0xD8, 0x20, 0xFF); // #C9D820 Hi-vis lime
        public static readonly Color WardrobeReflect   = new Color32(0xB9, 0xC2, 0xCC, 0xFF); // #B9C2CC Retro-reflective tape
        public static readonly Color WardrobeRubber    = new Color32(0x22, 0x22, 0x24, 0xFF); // #222224 Soles
        public static readonly Color WardrobeChrome    = new Color32(0xC4, 0xCC, 0xD6, 0xFF); // #C4CCD6 Polished chrome
        public static readonly Color WardrobeLens      = new Color32(0x10, 0x14, 0x1A, 0xFF); // #10141A Dark mirrored lens
        public static readonly Color WardrobeClearLens = new Color32(0x9C, 0xB4, 0xC4, 0xFF); // #9CB4C4 Safety-glass lens
        public static readonly Color WardrobeCopper    = new Color32(0x9A, 0x5A, 0x2E, 0xFF); // #9A5A2E Goggle rims
        public static readonly Color WardrobeRuby      = new Color32(0xE0, 0x1E, 0x3C, 0xFF); // #E01E3C Title-belt gems
        public static readonly Color EyeWhite          = new Color32(0xEE, 0xEA, 0xE4, 0xFF); // #EEEAE4 Sclera
        public static readonly Color EyeIris           = new Color32(0x5B, 0x3E, 0x28, 0xFF); // #5B3E28 Brown iris
        public static readonly Color EyePupil          = new Color32(0x0B, 0x09, 0x08, 0xFF); // #0B0908 Pupil
        public static readonly Color[] CoachHair =
        {
            new Color32(0x4A, 0x32, 0x22, 0xFF), // Fair -> brown
            new Color32(0x2A, 0x1E, 0x16, 0xFF), // Tan -> dark brown
            new Color32(0x1A, 0x14, 0x10, 0xFF), // Bronze -> near black
            new Color32(0x12, 0x0F, 0x0D, 0xFF), // Deep -> black
            new Color32(0x30, 0x34, 0x3A, 0xFF), // Chrome cyborg -> machined cap
        };
        /// <summary>Coach hair colours picked on the IDENTITY tab (index 0 there = match the skin tone via CoachHair).</summary>
        public static readonly Color[] CoachHairColors =
        {
            new Color32(0x14, 0x11, 0x0F, 0xFF), // Black
            new Color32(0x2E, 0x1F, 0x15, 0xFF), // Dark brown
            new Color32(0x5A, 0x36, 0x20, 0xFF), // Chestnut
            new Color32(0x7A, 0x34, 0x1C, 0xFF), // Auburn
            new Color32(0xB8, 0x8A, 0x4A, 0xFF), // Golden blonde
            new Color32(0xD8, 0xCC, 0xB0, 0xFF), // Platinum
            new Color32(0x9A, 0x9C, 0xA0, 0xFF), // Silver
            new Color32(0x9E, 0x1E, 0x2A, 0xFF), // Dyed crimson
            new Color32(0x1E, 0x9E, 0xB8, 0xFF), // Dyed cyan
        };
        public static readonly string[] CoachHairColorNames = { "BLACK", "DARK BROWN", "CHESTNUT", "AUBURN", "GOLDEN BLONDE", "PLATINUM", "SILVER", "DYED CRIMSON", "DYED CYAN" };
        public static readonly Color EyeLash           = new Color32(0x0E, 0x0B, 0x0A, 0xFF); // #0E0B0A Lashes / liner
        /// <summary>Wardrobe tiers: STANDARD grey, PRO blue, ELITE purple, LEGENDARY gold.</summary>
        public static Color WardrobeTier(int tier) => tier <= 0 ? RarityCommon : tier == 1 ? RarityRare : tier == 2 ? RarityEpic : RarityLegendary;

        public static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        public static Color Lerp(Color a, Color b, float t)
        {
            return Color.Lerp(a, b, t);
        }
    }
}
