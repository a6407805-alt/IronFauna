using System.Collections.Generic;
using UnityEngine;
using IronFauna.Core;

namespace IronFauna.Clamshell
{
    /// <summary>
    /// Attaches visible 3D mechanical hardware directly onto a built <see cref="MechClamshellBuilder"/>'s
    /// body, head, arm, and leg pivots so pilot upgrades, workshop mods, and black-market chips are
    /// unmistakable both on the Garage turntable and during live ragdoll combat.
    /// Named "Mod_*" (never "Half") so they move cleanly with limbs and aren't popped off by CollectArmor.
    /// </summary>
    public static class MechUpgradeVisuals
    {
        public static void Build(MechClamshellBuilder mech)
        {
            if (mech == null || mech.visualMods == null || mech.visualMods.Count == 0) return;

            var seen = new HashSet<string>();
            foreach (string raw in mech.visualMods)
            {
                if (string.IsNullOrEmpty(raw)) continue;
                string id = raw.ToLowerInvariant();
                if (!seen.Add(id)) continue;

                switch (id)
                {
                    case "overclock": BuildOverclockCore(mech); break;
                    case "nitro": BuildNitroInjectors(mech); break;
                    case "spikes": BuildHydraulicSpikes(mech); break;
                    case "lead": BuildLeadFists(mech); break;
                    case "anchors": BuildGravityAnchors(mech); break;
                    case "plating": BuildJuggernautSlabs(mech); break;
                    case "vamp": BuildScrapVamp(mech); break;
                    case "berserk": BuildBerserkerChip(mech); break;
                    case "frame":
                    case "track0": BuildReinforcedFrame(mech); break;
                    case "knuckle":
                    case "track1": BuildHardenedKnuckles(mech); break;
                    case "servo":
                    case "track2": BuildServoActuators(mech); break;
                    case "coolant":
                    case "track3": BuildCoolantLoop(mech); break;
                    case "joints":
                    case "track4": BuildJointLocks(mech); break;
                    case "gyro": BuildGyroStabilizer(mech); break;
                    case "actuator": BuildPneumaticStroke(mech); break;
                    case "breaker": BuildWrenchClaws(mech); break;
                }
            }
        }

        private static void SpawnBox(Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 size, Color col, bool emissive = false, bool runtimeMaterial = false)
        {
            if (parent == null) return;
            var mesh = ClamshellMeshFactory.BeveledBox(size, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.16f);
            ClamshellParts.Spawn(parent, "Mod_" + name, mesh, pos, rot, col, emissive, runtimeMaterial);
        }

        private static void SpawnPrism(Transform parent, string name, Vector3 pos, Quaternion rot, float radius, float len, int sides, Color col, bool emissive = false, bool runtimeMaterial = false)
        {
            if (parent == null) return;
            var mesh = ClamshellMeshFactory.Prism(radius, len, sides);
            ClamshellParts.Spawn(parent, "Mod_" + name, mesh, pos, rot, col, emissive, runtimeMaterial);
        }

        private static void SpawnCone(Transform parent, string name, Vector3 pos, Quaternion rot, float rBot, float rTop, float len, int sides, Color col, bool emissive = false, bool runtimeMaterial = false)
        {
            if (parent == null) return;
            var mesh = ClamshellMeshFactory.TaperedPrism(rBot, rTop, len, sides);
            ClamshellParts.Spawn(parent, "Mod_" + name, mesh, pos, rot, col, emissive, runtimeMaterial);
        }

        // bodyRoot now sits at exact WaistHub (hipHeight + 0.30m) instead of legacy chest center (hipHeight + 0.82m),
        // so chest/backplate attachments shift +0.52m in bodyRoot local Y to remain flush on the ribcage.
        private const float ChestY = 0.52f;

        // ---------------------------------------------------------------- black-market visible mods
        private static void BuildOverclockCore(MechClamshellBuilder m)
        {
            if (m.bodyRoot == null) return;
            SpawnBox(m.bodyRoot, "OverclockCage", new Vector3(0f, ChestY + 0.24f, -0.52f), Quaternion.identity, new Vector3(0.74f, 0.72f, 0.24f), IronFaunaPalette.DarkIron);
            for (int side = -1; side <= 1; side += 2)
            {
                SpawnPrism(m.bodyRoot, "OverclockCoil", new Vector3(side * 0.22f, ChestY + 0.26f, -0.62f), Quaternion.identity, 0.11f, 0.68f, 8, IronFaunaPalette.OrangeJointCore, true);
                SpawnCone(m.bodyRoot, "OverclockStack", new Vector3(side * 0.28f, ChestY + 0.78f, -0.48f), Quaternion.Euler(-18f, 0f, side * -12f), 0.08f, 0.06f, 0.42f, 8, IronFaunaPalette.GunmetalFrame);
                SpawnPrism(m.bodyRoot, "OverclockCollar", new Vector3(side * 0.46f, ChestY + 0.66f, -0.10f), Quaternion.Euler(0f, 0f, 90f), 0.07f, 0.26f, 8, IronFaunaPalette.OrangeJointCore, true);
            }
        }

        private static void BuildNitroInjectors(MechClamshellBuilder m)
        {
            if (m.bodyRoot != null)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    var rot = Quaternion.Euler(24f, side * -14f, side * -16f);
                    SpawnBox(m.bodyRoot, "NitroPod", new Vector3(side * 0.42f, ChestY + 0.36f, -0.52f), rot, new Vector3(0.24f, 0.56f, 0.26f), IronFaunaPalette.CobaltFront);
                    SpawnCone(m.bodyRoot, "NitroNozzle", new Vector3(side * 0.48f, ChestY + 0.06f, -0.66f), rot, 0.09f, 0.12f, 0.20f, 8, IronFaunaPalette.CyanEnergy, true);
                }
            }
            foreach (var leg in m.legRigs)
            {
                if (leg.calf == null) continue;
                Vector3 mid = (leg.ankle - leg.knee) * 0.45f;
                SpawnBox(leg.calf, "CalfThruster", mid + new Vector3(0f, 0f, -0.26f), Quaternion.Euler(20f, 0f, 0f), new Vector3(0.18f, 0.34f, 0.18f), IronFaunaPalette.DarkIron);
                SpawnPrism(leg.calf, "CalfThrusterGlow", mid + new Vector3(0f, -0.18f, -0.32f), Quaternion.Euler(20f, 0f, 0f), 0.07f, 0.06f, 8, IronFaunaPalette.CyanEnergy, true);
            }
        }

        private static void BuildHydraulicSpikes(MechClamshellBuilder m)
        {
            foreach (var arm in m.armRigs)
            {
                if (arm.fore == null) continue;
                Vector3 toWrist = arm.wrist - arm.elbow;
                Vector3 sideOut = new Vector3(arm.side * 0.22f, 0f, 0f);
                SpawnBox(arm.fore, "SpikeClamp", toWrist * 0.52f + sideOut, Quaternion.identity, new Vector3(0.10f, 0.48f, 0.24f), IronFaunaPalette.DarkIron);
                for (int i = 0; i < 3; i++)
                {
                    Vector3 p = toWrist * (0.25f + i * 0.24f) + sideOut + new Vector3(arm.side * 0.14f, 0f, 0.05f);
                    SpawnCone(arm.fore, "RebarSpike_" + i, p, Quaternion.Euler(0f, 0f, arm.side * -90f), 0.055f, 0.008f, 0.28f, 6, IronFaunaPalette.CrimsonFront);
                }
            }
        }

        private static void BuildLeadFists(MechClamshellBuilder m)
        {
            foreach (var arm in m.armRigs)
            {
                if (arm.fore == null) continue;
                Vector3 fist = arm.tip - arm.elbow;
                SpawnBox(arm.fore, "UraniumCestus", fist, Quaternion.identity, new Vector3(0.42f, 0.36f, 0.36f), IronFaunaPalette.DarkIron);
                SpawnBox(arm.fore, "UraniumHazard", fist + new Vector3(0f, 0f, 0.16f), Quaternion.identity, new Vector3(0.34f, 0.12f, 0.08f), IronFaunaPalette.HazardYellow);
            }
        }

        private static void BuildGravityAnchors(MechClamshellBuilder m)
        {
            foreach (var leg in m.legRigs)
            {
                if (leg.foot == null) continue;
                for (int side = -1; side <= 1; side += 2)
                {
                    SpawnBox(leg.foot, "AnchorClamp", new Vector3(side * 0.32f, 0.12f, 0.06f), Quaternion.identity, new Vector3(0.14f, 0.20f, 0.88f), IronFaunaPalette.DarkIron);
                    SpawnBox(leg.foot, "AnchorMagStrip", new Vector3(side * 0.37f, 0.08f, 0.06f), Quaternion.identity, new Vector3(0.05f, 0.07f, 0.72f), IronFaunaPalette.CyanEnergy, true);
                }
            }
        }

        private static void BuildJuggernautSlabs(MechClamshellBuilder m)
        {
            if (m.bodyRoot == null) return;
            SpawnBox(m.bodyRoot, "ChestSlab", new Vector3(0f, ChestY + 0.22f, 0.44f), Quaternion.identity, new Vector3(0.92f, 0.56f, 0.18f), IronFaunaPalette.GunmetalFrame);
            SpawnBox(m.bodyRoot, "ChestHazardBand", new Vector3(0f, ChestY + 0.36f, 0.52f), Quaternion.identity, new Vector3(0.76f, 0.10f, 0.06f), IronFaunaPalette.HazardYellow);
            for (int side = -1; side <= 1; side += 2)
            {
                SpawnBox(m.bodyRoot, "WeldPauldron", new Vector3(side * 0.78f, ChestY + 0.68f, 0f), Quaternion.Euler(0f, 0f, side * -22f), new Vector3(0.28f, 0.38f, 0.54f), IronFaunaPalette.GunmetalFrame);
            }
        }

        private static void BuildScrapVamp(MechClamshellBuilder m)
        {
            if (m.bodyRoot == null) return;
            for (int side = -1; side <= 1; side += 2)
            {
                SpawnPrism(m.bodyRoot, "VampTank", new Vector3(side * 0.30f, ChestY - 0.05f, -0.46f), Quaternion.identity, 0.12f, 0.55f, 10, IronFaunaPalette.CrimsonFront);
                SpawnPrism(m.bodyRoot, "VampHose", new Vector3(side * 0.42f, ChestY + 0.18f, 0.22f), Quaternion.Euler(55f, 0f, 0f), 0.045f, 0.62f, 8, IronFaunaPalette.CopperCoil);
            }
        }

        private static void BuildBerserkerChip(MechClamshellBuilder m)
        {
            if (m.headRoot != null)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    SpawnCone(m.headRoot, "BerserkHorn", new Vector3(side * 0.22f, 0.66f, 0.14f), Quaternion.Euler(35f, 0f, side * -28f), 0.065f, 0.008f, 0.42f, 6, IronFaunaPalette.CrimsonFront);
                }
                SpawnBox(m.headRoot, "BerserkOptic", new Vector3(0f, 0.36f, 0.31f), Quaternion.identity, new Vector3(0.32f, 0.06f, 0.06f), IronFaunaPalette.OrangeJointCore, true);
            }
            if (m.bodyRoot != null)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    SpawnBox(m.bodyRoot, "BerserkStrobe", new Vector3(side * 0.64f, ChestY + 0.84f, 0f), Quaternion.identity, new Vector3(0.14f, 0.12f, 0.14f), IronFaunaPalette.CrimsonFront, true);
                }
            }
        }

        // ---------------------------------------------------------------- legal / pilot track mods
        private static void BuildReinforcedFrame(MechClamshellBuilder m)
        {
            if (m.bodyRoot == null) return;
            SpawnBox(m.bodyRoot, "FrameRib_Top", new Vector3(0f, ChestY + 0.42f, 0.34f), Quaternion.identity, new Vector3(0.86f, 0.10f, 0.20f), IronFaunaPalette.SteelCast);
            SpawnBox(m.bodyRoot, "FrameRib_Low", new Vector3(0f, ChestY - 0.18f, 0.32f), Quaternion.identity, new Vector3(0.72f, 0.10f, 0.18f), IronFaunaPalette.SteelCast);
        }

        private static void BuildHardenedKnuckles(MechClamshellBuilder m)
        {
            foreach (var arm in m.armRigs)
            {
                if (arm.fore == null) continue;
                Vector3 fist = arm.tip - arm.elbow;
                SpawnBox(arm.fore, "SteelKnuckles", fist + new Vector3(0f, -0.02f, 0.13f), Quaternion.identity, new Vector3(0.28f, 0.16f, 0.10f), IronFaunaPalette.OffWhitePanel);
            }
        }

        private static void BuildServoActuators(MechClamshellBuilder m)
        {
            foreach (var leg in m.legRigs)
            {
                if (leg.thigh == null) continue;
                float side = leg.root != null && leg.root.name.EndsWith("_L") ? -1f : 1f;
                Vector3 mid = (leg.knee - leg.hip) * 0.5f + new Vector3(side * 0.28f, 0f, 0f);
                SpawnPrism(leg.thigh, "ServoPiston", mid, Quaternion.identity, 0.055f, 0.72f, 8, IronFaunaPalette.CopperCoil);
            }
        }

        private static void BuildCoolantLoop(MechClamshellBuilder m)
        {
            if (m.bodyRoot == null) return;
            for (int i = 0; i < 4; i++)
            {
                SpawnBox(m.bodyRoot, "CoolantFin_" + i, new Vector3(0f, ChestY + 0.04f + i * 0.14f, -0.46f), Quaternion.Euler(-20f, 0f, 0f), new Vector3(0.62f, 0.04f, 0.18f), IronFaunaPalette.OffWhitePanel);
            }
        }

        private static void BuildJointLocks(MechClamshellBuilder m)
        {
            foreach (var leg in m.legRigs)
            {
                if (leg.calf == null) continue;
                SpawnBox(leg.calf, "KneeLockBrace", new Vector3(0f, 0.04f, 0.22f), Quaternion.identity, new Vector3(0.32f, 0.18f, 0.14f), IronFaunaPalette.SteelCast);
            }
        }

        private static void BuildGyroStabilizer(MechClamshellBuilder m)
        {
            if (m.bodyRoot == null) return;
            SpawnPrism(m.bodyRoot, "GyroDrum", new Vector3(0f, ChestY + 0.28f, -0.44f), Quaternion.Euler(90f, 0f, 0f), 0.24f, 0.14f, 12, IronFaunaPalette.HazardYellow);
        }

        private static void BuildPneumaticStroke(MechClamshellBuilder m)
        {
            foreach (var arm in m.armRigs)
            {
                if (arm.upper == null) continue;
                Vector3 mid = (arm.elbow - arm.shoulder) * 0.5f + new Vector3(arm.side * 0.18f, 0f, -0.04f);
                SpawnPrism(arm.upper, "PneumaticRam", mid, Quaternion.identity, 0.05f, 0.48f, 8, IronFaunaPalette.CopperCoil);
            }
        }

        private static void BuildWrenchClaws(MechClamshellBuilder m)
        {
            foreach (var arm in m.armRigs)
            {
                if (arm.fore == null) continue;
                Vector3 wrist = arm.wrist - arm.elbow;
                SpawnBox(arm.fore, "ClawSpur_A", wrist + new Vector3(arm.side * 0.12f, -0.14f, 0.12f), Quaternion.Euler(20f, 0f, 0f), new Vector3(0.06f, 0.26f, 0.08f), IronFaunaPalette.OffWhitePanel);
                SpawnBox(arm.fore, "ClawSpur_B", wrist + new Vector3(arm.side * -0.08f, -0.14f, 0.12f), Quaternion.Euler(20f, 0f, 0f), new Vector3(0.06f, 0.26f, 0.08f), IronFaunaPalette.OffWhitePanel);
            }
        }

        // ---------------------------------------------------------------- standalone Back-Alley 3D models (1 per upgrade & contraband piece)
        /// <summary>
        /// Spawns a heroic standalone 3D display model for any Black Market Chip or Pilot Upgrade Track
        /// centered around local (0, 0, 0) so players can inspect every piece live on Giddy's pedestal.
        /// </summary>
        public static void BuildStandaloneUpgradeModel(Transform parent, string upgradeId)
        {
            if (parent == null) return;
            string id = (upgradeId ?? "overclock").ToLowerInvariant();

            // Shared dark base circuit carrier
            SpawnBox(parent, "ChipMount", new Vector3(0f, -0.26f, 0f), Quaternion.identity, new Vector3(0.54f, 0.06f, 0.44f), IronFaunaPalette.SteelBlack, false, true);

            switch (id)
            {
                case "overclock":
                    SpawnBox(parent, "CoreHousing", Vector3.zero, Quaternion.identity, new Vector3(0.58f, 0.44f, 0.34f), IronFaunaPalette.DarkIron, false, true);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        SpawnPrism(parent, "Coil_" + s, new Vector3(s * 0.22f, 0.04f, 0.14f), Quaternion.identity, 0.10f, 0.56f, 10, IronFaunaPalette.OrangeJointCore, true, true);
                        SpawnCone(parent, "Stack_" + s, new Vector3(s * 0.24f, 0.38f, -0.06f), Quaternion.Euler(-16f, 0f, s * -12f), 0.08f, 0.05f, 0.34f, 8, IronFaunaPalette.GunmetalFrame, false, true);
                        SpawnPrism(parent, "Bus_" + s, new Vector3(s * 0.34f, 0.18f, 0f), Quaternion.Euler(0f, 0f, 90f), 0.055f, 0.20f, 8, IronFaunaPalette.HazardYellow, true, true);
                    }
                    break;

                case "nitro":
                    SpawnBox(parent, "Manifold", new Vector3(0f, 0.14f, 0f), Quaternion.identity, new Vector3(0.56f, 0.16f, 0.26f), IronFaunaPalette.GunmetalFrame, false, true);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        var rot = Quaternion.Euler(14f, 0f, s * -14f);
                        SpawnPrism(parent, "Tank_" + s, new Vector3(s * 0.22f, 0.04f, 0f), rot, 0.13f, 0.62f, 12, IronFaunaPalette.CobaltFront, false, true);
                        SpawnCone(parent, "Nozzle_" + s, new Vector3(s * 0.28f, -0.26f, -0.06f), rot, 0.08f, 0.14f, 0.22f, 10, IronFaunaPalette.CyanEnergy, true, true);
                        SpawnBox(parent, "Strap_" + s, new Vector3(s * 0.22f, 0.06f, 0f), rot, new Vector3(0.30f, 0.07f, 0.30f), IronFaunaPalette.OffWhitePanel, false, true);
                    }
                    break;

                case "lead":
                    SpawnBox(parent, "FistBlock", new Vector3(0f, 0.04f, 0f), Quaternion.identity, new Vector3(0.64f, 0.44f, 0.50f), IronFaunaPalette.DarkIron, false, true);
                    SpawnBox(parent, "HazardBand", new Vector3(0f, 0.06f, 0.24f), Quaternion.identity, new Vector3(0.56f, 0.16f, 0.10f), IronFaunaPalette.HazardYellow, false, true);
                    for (int k = -1; k <= 1; k++)
                        SpawnBox(parent, "Knuckle_" + k, new Vector3(k * 0.18f, 0.24f, 0.18f), Quaternion.identity, new Vector3(0.14f, 0.14f, 0.22f), IronFaunaPalette.GunmetalFrame, false, true);
                    SpawnPrism(parent, "CoreCell", new Vector3(0f, 0.04f, -0.24f), Quaternion.Euler(90f, 0f, 0f), 0.12f, 0.14f, 8, IronFaunaPalette.AcidVenom, true, true);
                    break;

                case "spikes":
                    SpawnBox(parent, "RailBar", new Vector3(0f, -0.04f, 0f), Quaternion.Euler(0f, 0f, 12f), new Vector3(0.74f, 0.16f, 0.26f), IronFaunaPalette.DarkIron, false, true);
                    SpawnPrism(parent, "HydraPiston", new Vector3(0f, -0.14f, 0.10f), Quaternion.Euler(0f, 0f, 90f), 0.07f, 0.62f, 8, IronFaunaPalette.CopperCoil, false, true);
                    for (int i = 0; i < 4; i++)
                    {
                        float x = -0.24f + i * 0.16f;
                        SpawnCone(parent, "Spike_" + i, new Vector3(x, 0.22f, 0f), Quaternion.Euler(0f, 0f, (i - 1.5f) * -6f), 0.075f, 0.01f, 0.42f, 6, IronFaunaPalette.CrimsonFront, false, true);
                        SpawnCone(parent, "Tip_" + i, new Vector3(x, 0.40f, 0f), Quaternion.identity, 0.025f, 0.005f, 0.12f, 6, IronFaunaPalette.ContrabandRed, true, true);
                    }
                    break;

                case "anchors":
                    SpawnBox(parent, "MagBeam", new Vector3(0f, 0.08f, 0f), Quaternion.identity, new Vector3(0.68f, 0.14f, 0.22f), IronFaunaPalette.SteelDark, false, true);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        SpawnBox(parent, "AnchorShoe_" + s, new Vector3(s * 0.26f, -0.06f, 0f), Quaternion.identity, new Vector3(0.22f, 0.26f, 0.72f), IronFaunaPalette.DarkIron, false, true);
                        SpawnBox(parent, "MagGlow_" + s, new Vector3(s * 0.36f, -0.08f, 0f), Quaternion.identity, new Vector3(0.06f, 0.10f, 0.60f), IronFaunaPalette.CyanEnergy, true, true);
                    }
                    break;

                case "plating":
                    SpawnBox(parent, "ArmorSlab", Vector3.zero, Quaternion.Euler(-14f, 0f, 0f), new Vector3(0.76f, 0.56f, 0.22f), IronFaunaPalette.GunmetalFrame, false, true);
                    SpawnBox(parent, "SlabTrim", new Vector3(0f, 0.12f, 0.11f), Quaternion.Euler(-14f, 0f, 0f), new Vector3(0.66f, 0.12f, 0.08f), IronFaunaPalette.HazardYellow, false, true);
                    for (int s = -1; s <= 1; s += 2)
                        SpawnBox(parent, "PauldronWing_" + s, new Vector3(s * 0.42f, 0.22f, 0f), Quaternion.Euler(0f, 0f, s * -26f), new Vector3(0.24f, 0.30f, 0.34f), IronFaunaPalette.SteelCast, false, true);
                    break;

                case "vamp":
                    SpawnBox(parent, "SiphonPump", new Vector3(0f, 0.10f, 0f), Quaternion.identity, new Vector3(0.32f, 0.38f, 0.28f), IronFaunaPalette.SteelBlack, false, true);
                    SpawnPrism(parent, "VampHeart", new Vector3(0f, 0.12f, 0.16f), Quaternion.Euler(90f, 0f, 0f), 0.11f, 0.10f, 10, IronFaunaPalette.ContrabandRed, true, true);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        SpawnPrism(parent, "BloodVial_" + s, new Vector3(s * 0.28f, 0.02f, 0f), Quaternion.identity, 0.11f, 0.52f, 10, IronFaunaPalette.CrimsonFront, false, true);
                        SpawnPrism(parent, "CopperFeed_" + s, new Vector3(s * 0.18f, 0.24f, 0.04f), Quaternion.Euler(0f, 0f, s * 52f), 0.04f, 0.34f, 8, IronFaunaPalette.CopperCoil, false, true);
                    }
                    break;

                case "berserk":
                    SpawnBox(parent, "NeuralSkull", new Vector3(0f, 0.02f, 0f), Quaternion.identity, new Vector3(0.46f, 0.44f, 0.44f), IronFaunaPalette.DarkIron, false, true);
                    SpawnBox(parent, "VisorSlit", new Vector3(0f, 0.08f, 0.23f), Quaternion.identity, new Vector3(0.38f, 0.09f, 0.06f), IronFaunaPalette.OrangeJointCore, true, true);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        SpawnCone(parent, "BerserkHorn_" + s, new Vector3(s * 0.22f, 0.34f, 0.08f), Quaternion.Euler(28f, 0f, s * -28f), 0.085f, 0.01f, 0.48f, 6, IronFaunaPalette.CrimsonFront, false, true);
                        SpawnBox(parent, "Strobe_" + s, new Vector3(s * 0.28f, -0.02f, -0.14f), Quaternion.identity, new Vector3(0.12f, 0.16f, 0.12f), IronFaunaPalette.ContrabandRed, true, true);
                    }
                    break;

                case "track0":
                case "frame":
                    SpawnBox(parent, "RibA", new Vector3(0f, 0.16f, 0f), Quaternion.identity, new Vector3(0.72f, 0.14f, 0.32f), IronFaunaPalette.SteelCast, false, true);
                    SpawnBox(parent, "RibB", new Vector3(0f, -0.06f, 0f), Quaternion.identity, new Vector3(0.60f, 0.14f, 0.28f), IronFaunaPalette.GunmetalFrame, false, true);
                    break;

                case "track1":
                case "knuckle":
                    SpawnBox(parent, "Plate", Vector3.zero, Quaternion.identity, new Vector3(0.62f, 0.30f, 0.28f), IronFaunaPalette.OffWhitePanel, false, true);
                    SpawnBox(parent, "Brace", new Vector3(0f, 0f, 0.16f), Quaternion.identity, new Vector3(0.48f, 0.10f, 0.10f), IronFaunaPalette.OrangeJointCore, true, true);
                    break;

                case "track2":
                case "servo":
                    SpawnPrism(parent, "Cylinder", Vector3.zero, Quaternion.Euler(0f, 0f, 90f), 0.14f, 0.68f, 12, IronFaunaPalette.CopperCoil, false, true);
                    SpawnPrism(parent, "Rod", new Vector3(0.28f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), 0.07f, 0.36f, 8, IronFaunaPalette.CyanEnergy, true, true);
                    break;

                case "track3":
                case "coolant":
                    for (int i = 0; i < 4; i++)
                        SpawnBox(parent, "Fin_" + i, new Vector3(0f, -0.12f + i * 0.12f, 0f), Quaternion.Euler(-18f, 0f, 0f), new Vector3(0.64f, 0.05f, 0.34f), IronFaunaPalette.OffWhitePanel, false, true);
                    SpawnPrism(parent, "CoreTube", Vector3.zero, Quaternion.identity, 0.09f, 0.50f, 10, IronFaunaPalette.CyanEnergy, true, true);
                    break;

                default:
                    SpawnBox(parent, "JointCollar", Vector3.zero, Quaternion.identity, new Vector3(0.54f, 0.34f, 0.34f), IronFaunaPalette.SteelCast, false, true);
                    SpawnPrism(parent, "Bearing", Vector3.zero, Quaternion.Euler(90f, 0f, 0f), 0.18f, 0.38f, 12, IronFaunaPalette.HazardYellow, true, true);
                    break;
            }
        }

        /// <summary>
        /// Spawns a standalone 3D display model for any Contraband Armor Part (custom FBX if present, else procedural clamshell + greebles).
        /// </summary>
        public static void BuildStandalonePartModel(Transform parent, ClamshellSlot slot, ClamshellSetArchetype set, Color accent, bool contraband)
        {
            if (parent == null) return;
            bool isFront = MechLoadout.IsFrontSlot(slot);
            Color baseCol = contraband ? IronFaunaPalette.Lerp(accent, IronFaunaPalette.ContrabandRed, 0.35f) : accent;
            Color trimCol = isFront ? IronFaunaPalette.CyanEnergy : IronFaunaPalette.OrangeJointCore;

            // Pedestal cradle bar behind the floating plate
            SpawnBox(parent, "PartStand", new Vector3(0f, -0.30f, 0f), Quaternion.identity, new Vector3(0.46f, 0.06f, 0.38f), IronFaunaPalette.SteelBlack, false, true);
            SpawnBox(parent, "SideMarker", new Vector3(0f, -0.26f, isFront ? 0.18f : -0.18f), Quaternion.identity, new Vector3(0.40f, 0.04f, 0.06f), trimCol, true, true);

            Bounds target = new Bounds(Vector3.zero, new Vector3(0.56f, 0.62f, 0.28f));
            if (ClamshellMeshLibrary.TryGet(slot, set, target, out Mesh customMesh, out ClamshellMeshLibrary.PartRole[] roles) && customMesh != null)
            {
                var go = ClamshellParts.Spawn(parent, "PartMesh_" + slot, customMesh, new Vector3(0f, 0.06f, 0f), Quaternion.identity, baseCol, false, true);
                var rend = go.GetComponent<MeshRenderer>();
                int subCount = Mathf.Max(1, customMesh.subMeshCount);
                if (subCount > 1 && rend != null)
                {
                    var mats = new Material[subCount];
                    for (int m = 0; m < subCount; m++)
                    {
                        var role = roles != null && m < roles.Length ? roles[m] : ClamshellMeshLibrary.PartRole.Shell;
                        Color mc = role == ClamshellMeshLibrary.PartRole.Glow || role == ClamshellMeshLibrary.PartRole.Core ? trimCol
                                 : role == ClamshellMeshLibrary.PartRole.Hazard ? IronFaunaPalette.HazardYellow
                                 : role == ClamshellMeshLibrary.PartRole.Dark || role == ClamshellMeshLibrary.PartRole.Frame ? IronFaunaPalette.DarkIron
                                 : baseCol;
                        bool em = role == ClamshellMeshLibrary.PartRole.Glow || role == ClamshellMeshLibrary.PartRole.Core;
                        mats[m] = IronFaunaMaterials.Get(mc, em, true);
                    }
                    rend.sharedMaterials = mats;
                }
                return;
            }

            float w = 0.48f, len = 0.56f, depth = 0.18f, inner = 0.02f;
            float sign = isFront ? 1f : -1f;
            Mesh shellMesh = ClamshellMeshFactory.ShellHalf(len, w, depth, inner, 0.05f, sign);
            var plateGo = ClamshellParts.Spawn(parent, "ProcShell_" + slot, shellMesh, new Vector3(0f, 0.06f, 0f), Quaternion.identity, baseCol, false, true);
            ClamshellFeatureKit.Build(plateGo.transform, set, isFront, new ClamshellFeatureKit.Frame
            {
                width = w,
                length = len,
                depth = depth,
                outer = inner + depth,
                sign = sign,
                bandLo = -0.35f,
                bandHi = 0.35f,
                shellColor = baseCol,
                runtimeMaterial = true,
            });
        }
    }
}
