using UnityEngine;
using IronFauna.Boxing;
using IronFauna.Clamshell;
using IronFauna.Core;

namespace IronFauna.Menu
{
    /// <summary>
    /// Dedicated 3D Blacksmith Robot forging scene for the FORGE screen:
    /// A heavy-frame foundry mech swings a forged steel hammer onto a glowing molten ingot
    /// resting on a cast-iron anvil in front of a roaring smelting furnace, showering sparks
    /// with every strike (and unleashing a big tier-colored slam burst whenever you forge a part!).
    /// Sits at z = -800 away from the Boxing Ring (origin) and fallback hangar (z = -400).
    /// </summary>
    public sealed class ForgeSmithStage : MonoBehaviour
    {
        public static readonly Vector3 StageOrigin = new Vector3(0f, 0f, -800f);

        private MechClamshellBuilder _smith;
        private Transform _hammerArm;
        private Transform _hammerFore;
        private Transform _offArm;
        private Transform _offFore;
        private Transform _heldPartRoot;
        private MeshRenderer _heldPartGlow;
        private Transform _torso;
        private Transform _head;
        private Vector3 _anvilHitWorld;
        private Light _furnaceLight;
        private Light _spotLight;
        private Light _rimLight;
        private Camera _cam;
        private bool _active;

        private float _swingPhase;
        private bool _hitFiredThisCycle;
        private float _slamTimer;
        private Color _slamColor;
        private bool _slamImpactDone;
        private float _recoilT = -1f;
        private float _recoilAmp;

        public static ForgeSmithStage Build()
        {
            var go = new GameObject("ForgeSmithStage");
            go.transform.position = StageOrigin;
            var stage = go.AddComponent<ForgeSmithStage>();
            stage.Construct();
            go.SetActive(false);
            return stage;
        }

        private void Construct()
        {
            // 1. Industrial Foundry Floor & Backdrop Walls
            var floor = Box(transform, "ForgeFloor", new Vector3(0f, -0.25f, 0f), new Vector3(26f, 0.5f, 26f), IronFaunaPalette.FoundryDeck);
            floor.GetComponent<MeshRenderer>().sharedMaterial = IronFaunaMaterials.GetTerrain(IronFaunaPalette.FoundryDeck);
            var wall = Box(transform, "BackWall", new Vector3(0f, 5.5f, 4.4f), new Vector3(22f, 11f, 0.6f), IronFaunaPalette.PitWall);
            wall.GetComponent<MeshRenderer>().sharedMaterial = IronFaunaMaterials.GetTerrain(IronFaunaPalette.PitWall);

            // 2. Smelting Furnace behind the Blacksmith Robot
            var furnace = new GameObject("SmeltingFurnace").transform;
            furnace.SetParent(transform, false);
            furnace.localPosition = new Vector3(-0.3f, 0f, 3.1f);
            Box(furnace, "FurnaceBody", new Vector3(0f, 2.2f, 0f), new Vector3(3.6f, 4.4f, 1.8f), IronFaunaPalette.DarkIron);
            Box(furnace, "FurnaceChimney", new Vector3(0f, 5.8f, 0f), new Vector3(1.8f, 3.2f, 1.4f), IronFaunaPalette.SteelDark);
            Box(furnace, "FurnaceHearth", new Vector3(0f, 1.35f, -0.88f), new Vector3(2.2f, 1.55f, 0.14f), IronFaunaPalette.FoundryMolten, true);
            for (int i = -2; i <= 2; i++)
            {
                Box(furnace, "GrateBar_" + i, new Vector3(i * 0.42f, 1.35f, -0.96f), new Vector3(0.08f, 1.65f, 0.08f), IronFaunaPalette.SteelBlack);
            }
            // Side rusted steel girders
            for (int sx = -1; sx <= 1; sx += 2)
            {
                Box(transform, "Girder_" + sx, new Vector3(sx * 4.2f, 4.2f, 2.8f), new Vector3(0.45f, 8.4f, 0.45f), IronFaunaPalette.FoundryRust);
            }

            // 3. Heavy Cast-Iron Anvil + Glowing Molten Ingot right in front of the robot
            var anvil = new GameObject("ForgeAnvil").transform;
            anvil.SetParent(transform, false);
            anvil.localPosition = new Vector3(0.32f, 0f, -1.28f);
            Box(anvil, "AnvilStump", new Vector3(0f, 0.45f, 0f), new Vector3(1.15f, 0.90f, 1.05f), IronFaunaPalette.SteelDark);
            Box(anvil, "AnvilWaist", new Vector3(0f, 1.06f, 0f), new Vector3(0.75f, 0.36f, 0.65f), IronFaunaPalette.DarkIron);
            Box(anvil, "AnvilTop", new Vector3(0f, 1.36f, 0f), new Vector3(1.48f, 0.32f, 0.72f), IronFaunaPalette.GunmetalFrame);
            ClamshellParts.Spawn(anvil, "AnvilHorn", ClamshellMeshFactory.TaperedPrism(0.22f, 0.04f, 0.72f, 8),
                new Vector3(-1.02f, 1.38f, 0f), Quaternion.Euler(0f, 0f, 90f), IronFaunaPalette.GunmetalFrame, false, true);
            // Glowing hot armor plate / molten ingot on top of anvil
            Box(anvil, "MoltenIngot", new Vector3(0.05f, 1.56f, 0f), new Vector3(0.62f, 0.09f, 0.36f), IronFaunaPalette.OrangeJointCore, true);
            _anvilHitWorld = transform.TransformPoint(new Vector3(0.37f, 1.62f, -1.28f));

            // 3b. Hanging Steel Smelting Crucible Vat brimming with glowing molten metal right next to the anvil!
            var crucible = new GameObject("SmeltingCrucible").transform;
            crucible.SetParent(transform, false);
            crucible.localPosition = new Vector3(2.35f, 0f, -0.35f);
            Box(crucible, "CrucibleBase", new Vector3(0f, 0.25f, 0f), new Vector3(1.75f, 0.50f, 1.75f), IronFaunaPalette.DarkIron);
            ClamshellParts.Spawn(crucible, "CrucibleVat", ClamshellMeshFactory.TaperedPrism(0.78f, 0.96f, 1.45f, 12),
                new Vector3(0f, 1.20f, 0f), Quaternion.identity, IronFaunaPalette.SteelDark, false, true);
            ClamshellParts.Spawn(crucible, "CrucibleRim", ClamshellMeshFactory.Prism(0.98f, 0.14f, 12),
                new Vector3(0f, 1.94f, 0f), Quaternion.identity, IronFaunaPalette.FoundryRust, false, true);
            ClamshellParts.Spawn(crucible, "MoltenPool", ClamshellMeshFactory.Prism(0.84f, 0.08f, 12),
                new Vector3(0f, 1.92f, 0f), Quaternion.identity, IronFaunaPalette.FoundryMolten, true, true);
            // Hoist yoke & chains suspending the crucible from the rafters
            for (int sx = -1; sx <= 1; sx += 2)
            {
                Box(crucible, "CrucibleTrunnion_" + sx, new Vector3(sx * 1.02f, 1.50f, 0f), new Vector3(0.18f, 0.22f, 0.22f), IronFaunaPalette.CopperCoil);
                Box(crucible, "CrucibleChain_" + sx, new Vector3(sx * 1.02f, 4.40f, 0f), new Vector3(0.08f, 5.80f, 0.08f), IronFaunaPalette.SteelBlack);
            }
            Box(crucible, "PourSpout", new Vector3(-0.98f, 1.88f, -0.25f), new Vector3(0.45f, 0.18f, 0.30f), IronFaunaPalette.OrangeJointCore, true);

            // 3c. Heavy Welded Steel Foundry Stool / Bench for the Seated Blacksmith Robot!
            var stool = new GameObject("FoundryStool").transform;
            stool.SetParent(transform, false);
            stool.localPosition = new Vector3(0.15f, 0f, 0.38f);
            Box(stool, "StoolSeat", new Vector3(0f, 1.24f, 0f), new Vector3(1.55f, 0.20f, 1.15f), IronFaunaPalette.SteelDark);
            Box(stool, "StoolPad", new Vector3(0f, 1.36f, 0f), new Vector3(1.40f, 0.08f, 1.00f), IronFaunaPalette.FoundryRust);
            for (int lx = -1; lx <= 1; lx += 2)
                for (int lz = -1; lz <= 1; lz += 2)
                    Box(stool, $"StoolLeg_{lx}_{lz}", new Vector3(lx * 0.62f, 0.60f, lz * 0.42f), new Vector3(0.16f, 1.20f, 0.16f), IronFaunaPalette.DarkIron);
            Box(stool, "StoolCrossbar", new Vector3(0f, 0.45f, 0f), new Vector3(1.20f, 0.10f, 0.80f), IronFaunaPalette.GunmetalFrame);

            // 4. The Seated Blacksmith Robot (heavy foundry build sitting on the steel stool!)
            var smithGo = new GameObject("BlacksmithMech");
            smithGo.transform.SetParent(transform, false);
            smithGo.transform.localPosition = new Vector3(0.15f, -0.82f, 0.35f);
            smithGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // faces -Z toward the anvil & camera
            _smith = smithGo.AddComponent<MechClamshellBuilder>();
            _smith.buildOnStart = false;
            var loadout = new MechLoadout
            {
                torsoWeight = MechWeightClass.Heavy,
                legWeight = MechWeightClass.Heavy,
                paintScheme = 6, // Hazard Works industrial look
            };
            for (int i = 0; i < MechLoadout.SlotCount; i++) loadout.Set((ClamshellSlot)i, ClamshellSetArchetype.Set12_Anvil);
            loadout.Set(ClamshellSlot.HeadFront, ClamshellSetArchetype.Set17_Scrapper);  // welding mask!
            loadout.Set(ClamshellSlot.BodyFront, ClamshellSetArchetype.Set21_Inferno);   // molten foundry chest!
            loadout.Set(ClamshellSlot.BodyBack, ClamshellSetArchetype.Set21_Inferno);    // twin furnace chimneys!
            loadout.Set(ClamshellSlot.ShoulderFront, ClamshellSetArchetype.Set14_Hazard);
            loadout.Set(ClamshellSlot.HandFront, ClamshellSetArchetype.Set12_Anvil);     // heavy sledge gauntlets!
            _smith.ApplyLoadout(loadout);
            _smith.showcasePose = false;
            _smith.RebuildMech();

            // Pose the Blacksmith Robot sitting firmly on the foundry bench (thighs forward, calves down to floor)
            if (_smith.legRigs != null)
            {
                foreach (var leg in _smith.legRigs)
                {
                    if (leg == null) continue;
                    if (leg.thigh != null) leg.thigh.localRotation = Quaternion.Euler(-84f, 0f, 0f);
                    if (leg.calf != null) leg.calf.localRotation = Quaternion.Euler(86f, 0f, 0f);
                    if (leg.foot != null) leg.foot.localRotation = Quaternion.Euler(-2f, 0f, 0f);
                }
            }

            _torso = _smith.bodyRoot;
            _head = _smith.headRoot;
            _hammerArm = _smith.rightArmRoot;
            _offArm = _smith.leftArmRoot;

            // Mount a heavy steel forging hammer in the RIGHT hand AND steel forging tongs gripping a real glowing-hot Mech Armor Part in the LEFT hand!
            if (_smith.armRigs != null)
            {
                foreach (var arm in _smith.armRigs)
                {
                    if (arm.side > 0 && arm.fore != null)
                    {
                        _hammerFore = arm.fore;
                        var hammer = new GameObject("ForgeHammer").transform;
                        hammer.SetParent(arm.fore, false);
                        hammer.localPosition = (arm.tip - arm.elbow) + new Vector3(0f, -0.05f, 0.12f);
                        hammer.localRotation = Quaternion.Euler(18f, 0f, 0f);
                        Box(hammer, "Handle", new Vector3(0f, 0f, 0.42f), new Vector3(0.09f, 0.09f, 1.05f), IronFaunaPalette.CopperCoil);
                        Box(hammer, "Head", new Vector3(0f, 0f, 0.96f), new Vector3(0.32f, 0.48f, 0.34f), IronFaunaPalette.DarkIron);
                        Box(hammer, "HotFace", new Vector3(0f, -0.24f, 0.96f), new Vector3(0.28f, 0.05f, 0.30f), IronFaunaPalette.OrangeJointCore, true);
                    }
                    else if (arm.side < 0 && arm.fore != null)
                    {
                        _offFore = arm.fore;
                        var tongs = new GameObject("ForgeTongs").transform;
                        tongs.SetParent(arm.fore, false);
                        tongs.localPosition = (arm.tip - arm.elbow) + new Vector3(0f, -0.04f, 0.08f);
                        tongs.localRotation = Quaternion.Euler(8f, -22f, 0f);

                        // Heavy blacksmith iron tongs gripping the workpiece
                        Box(tongs, "TongGripL", new Vector3(-0.04f, 0f, 0.32f), new Vector3(0.04f, 0.05f, 0.72f), IronFaunaPalette.SteelDark);
                        Box(tongs, "TongGripR", new Vector3(0.04f, 0f, 0.32f), new Vector3(0.04f, 0.05f, 0.72f), IronFaunaPalette.SteelDark);
                        Box(tongs, "TongRivet", new Vector3(0f, 0f, 0.56f), new Vector3(0.11f, 0.07f, 0.08f), IronFaunaPalette.CopperCoil);
                        Box(tongs, "TongJawL", new Vector3(-0.08f, 0f, 0.72f), new Vector3(0.04f, 0.06f, 0.28f), IronFaunaPalette.GunmetalFrame);
                        Box(tongs, "TongJawR", new Vector3(0.08f, 0f, 0.72f), new Vector3(0.04f, 0.06f, 0.28f), IronFaunaPalette.GunmetalFrame);

                        // Real 3D glowing-hot Mech Armor Part clamped in the tongs!
                        _heldPartRoot = new GameObject("HeldArmorPart").transform;
                        _heldPartRoot.SetParent(tongs, false);
                        _heldPartRoot.localPosition = new Vector3(0f, 0f, 0.92f);
                        _heldPartRoot.localRotation = Quaternion.Euler(14f, 25f, 8f);

                        // Sculpted beveled mech helmet / breastplate chassis piece glowing red-hot from the furnace!
                        var shell = Box(_heldPartRoot, "HotArmorPlate", Vector3.zero, new Vector3(0.56f, 0.22f, 0.48f), IronFaunaPalette.OrangeJointCore, true);
                        _heldPartGlow = shell.GetComponent<MeshRenderer>();
                        Box(_heldPartRoot, "ArmorRidgeL", new Vector3(-0.22f, 0.12f, 0.02f), new Vector3(0.12f, 0.09f, 0.42f), IronFaunaPalette.DarkIron);
                        Box(_heldPartRoot, "ArmorRidgeR", new Vector3(0.22f, 0.12f, 0.02f), new Vector3(0.12f, 0.09f, 0.42f), IronFaunaPalette.DarkIron);
                        Box(_heldPartRoot, "ArmorBrow", new Vector3(0f, 0.13f, -0.16f), new Vector3(0.46f, 0.08f, 0.14f), IronFaunaPalette.SteelDark);
                        Box(_heldPartRoot, "ArmorVent", new Vector3(0f, 0.12f, 0.14f), new Vector3(0.32f, 0.06f, 0.08f), IronFaunaPalette.FoundryMolten, true);
                    }
                }
            }

            // 5. Dramatic Fiery Foundry Lighting (3 lights, well inside URP limits)
            _furnaceLight = new GameObject("FurnaceFireLight").AddComponent<Light>();
            _furnaceLight.transform.SetParent(transform, false);
            _furnaceLight.transform.localPosition = new Vector3(-0.3f, 2.0f, 1.5f);
            _furnaceLight.type = LightType.Point;
            _furnaceLight.color = IronFaunaPalette.FoundryMolten;
            _furnaceLight.range = 14f;
            _furnaceLight.intensity = 18f;

            _spotLight = new GameObject("AnvilSpotLight").AddComponent<Light>();
            _spotLight.transform.SetParent(transform, false);
            _spotLight.transform.localPosition = new Vector3(1.6f, 6.2f, -3.4f);
            _spotLight.transform.localRotation = Quaternion.LookRotation((new Vector3(0.2f, 1.8f, -0.4f) - _spotLight.transform.localPosition).normalized, Vector3.up);
            _spotLight.type = LightType.Spot;
            _spotLight.color = IronFaunaPalette.PitSpot;
            _spotLight.spotAngle = 58f;
            _spotLight.innerSpotAngle = 28f;
            _spotLight.range = 20f;
            _spotLight.intensity = 52f;
            _spotLight.shadows = LightShadows.Soft;

            _rimLight = new GameObject("ForgeRimLight").AddComponent<Light>();
            _rimLight.transform.SetParent(transform, false);
            _rimLight.transform.localPosition = new Vector3(-3.2f, 3.8f, -1.2f);
            _rimLight.type = LightType.Point;
            _rimLight.color = IronFaunaPalette.StudioRim;
            _rimLight.range = 14f;
            _rimLight.intensity = 9f;
        }

        public void EnterView(Camera cam)
        {
            _cam = cam;
            _active = true;
            gameObject.SetActive(true);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = IronFaunaPalette.FoundrySkyZenith;
            RenderSettings.fogStartDistance = 8f;
            RenderSettings.fogEndDistance = 26f;
            RenderSettings.ambientSkyColor = IronFaunaPalette.Lerp(IronFaunaPalette.FoundrySkyZenith, IronFaunaPalette.FoundryMolten, 0.25f);
            RenderSettings.ambientEquatorColor = IronFaunaPalette.Lerp(IronFaunaPalette.FoundrySkyZenith, IronFaunaPalette.PitAmberLamp, 0.18f);
            RenderSettings.ambientGroundColor = IronFaunaPalette.FoundrySkyZenith;
            if (_cam != null)
            {
                _cam.backgroundColor = IronFaunaPalette.FoundrySkyZenith;
                _cam.fieldOfView = 36f;
                ApplyCamera(0f);
            }
        }

        public void ExitView()
        {
            _active = false;
            gameObject.SetActive(false);
        }

        /// <summary>Triggers a heavy power-slam hammer strike with a big tier-colored spark explosion!</summary>
        public void TriggerForgeSlam(Color tierColor)
        {
            _slamTimer = 0.72f;
            _slamColor = tierColor;
            _slamImpactDone = false;
        }

        private void Update()
        {
            if (!_active) return;
            float dt = Time.unscaledDeltaTime;
            float t = Time.unscaledTime;

            // Flickering molten furnace glow
            if (_furnaceLight != null)
                _furnaceLight.intensity = 16f + Mathf.PerlinNoise(t * 7.5f, 1.2f) * 8f;

            // Hammer swing animation (either big forge-button power slam or steady background hammering)
            float armPitch;
            float torsoPitch;
            if (_slamTimer > 0f)
            {
                _slamTimer -= dt;
                float u = 1f - Mathf.Clamp01(_slamTimer / 0.72f); // 0 -> 1
                if (u < 0.45f)
                {
                    float w = u / 0.45f;
                    armPitch = Mathf.Lerp(-20f, -135f, w * w); // high overhead wind-up
                    torsoPitch = Mathf.Lerp(0f, -16f, w);
                }
                else if (u < 0.62f)
                {
                    float s = (u - 0.45f) / 0.17f;
                    armPitch = Mathf.Lerp(-135f, 12f, s * s);  // rapid heavy slam down onto anvil!
                    torsoPitch = Mathf.Lerp(-16f, 14f, s);
                }
                else
                {
                    if (!_slamImpactDone)
                    {
                        _slamImpactDone = true;
                        _recoilT = 0.001f;
                        _recoilAmp = 30f;
                        ClamshellPartVfx.SpawnWeldBurst(_anvilHitWorld, _slamColor, 85);
                        if (_heldPartGlow != null) _heldPartGlow.sharedMaterial = IronFaunaMaterials.Get(_slamColor, true, true);
                        BoxingSfx.Impact(0.95f);
                    }
                    float r = (u - 0.62f) / 0.38f;
                    armPitch = Mathf.Lerp(12f, -20f, r);
                    torsoPitch = Mathf.Lerp(14f, 0f, r);
                }
            }
            else
            {
                _swingPhase += dt * 0.62f; // steady rhythmic blacksmith cadence (~1.6s per strike)
                if (_swingPhase >= 1f) { _swingPhase -= 1f; _hitFiredThisCycle = false; }
                if (_swingPhase < 0.55f)
                {
                    float w = _swingPhase / 0.55f;
                    armPitch = Mathf.Lerp(-18f, -108f, Mathf.SmoothStep(0f, 1f, w));
                    torsoPitch = Mathf.Lerp(2f, -10f, w);
                }
                else if (_swingPhase < 0.70f)
                {
                    float s = (_swingPhase - 0.55f) / 0.15f;
                    armPitch = Mathf.Lerp(-108f, 6f, s * s);
                    torsoPitch = Mathf.Lerp(-10f, 9f, s);
                }
                else
                {
                    if (!_hitFiredThisCycle)
                    {
                        _hitFiredThisCycle = true;
                        _recoilT = 0.001f;
                        _recoilAmp = 18f;
                        ClamshellPartVfx.SpawnWeldBurst(_anvilHitWorld, IronFaunaPalette.OrangeJointCore, 28);
                    }
                    float r = (_swingPhase - 0.70f) / 0.30f;
                    armPitch = Mathf.Lerp(6f, -18f, r);
                    torsoPitch = Mathf.Lerp(9f, 2f, r);
                }
            }

            // Spring-damped kinetic recoil kick on the right hammer arm & elbow upon steel-on-anvil impact!
            float recoilKick = 0f;
            float forearmRecoil = 0f;
            if (_recoilT > 0f)
            {
                _recoilT += dt;
                float decay = Mathf.Exp(-_recoilT * 8.5f);
                // Immediate upward bounce off the anvil followed by 2 rapid damped mechanical vibrations
                recoilKick = -Mathf.Sin(_recoilT * 36f) * decay * _recoilAmp;
                forearmRecoil = -Mathf.Sin(_recoilT * 44f) * decay * (_recoilAmp * 1.35f);
                if (_recoilT > 0.55f) _recoilT = -1f;
            }

            if (_hammerArm != null) _hammerArm.localRotation = Quaternion.Euler(armPitch + recoilKick, -10f, -8f + recoilKick * 0.25f);
            if (_hammerFore != null) _hammerFore.localRotation = Quaternion.Euler(forearmRecoil, 0f, 0f);
            // Left arm positions the tongs & glowing armor part directly over the anvil, jolting slightly on strike
            if (_offArm != null) _offArm.localRotation = Quaternion.Euler(-34f + recoilKick * 0.22f + Mathf.Sin(t * 1.4f) * 2.5f, 24f, 16f);
            if (_offFore != null) _offFore.localRotation = Quaternion.Euler(-22f + Mathf.Sin(t * 0.9f) * 4f, -14f, 0f);
            if (_heldPartRoot != null) _heldPartRoot.localRotation = Quaternion.Euler(14f + recoilKick * 0.35f, 25f + Mathf.Sin(t * 0.85f) * 14f, 8f);
            if (_torso != null) _torso.localRotation = Quaternion.Euler(torsoPitch + recoilKick * 0.18f, 0f, 0f);
            if (_head != null) _head.localRotation = Quaternion.Euler(14f + recoilKick * 0.12f, -8f + Mathf.Sin(t * 0.8f) * 5f, 0f);

            ApplyCamera(t);
        }

        private void ApplyCamera(float t)
        {
            if (_cam == null) return;
            // Frame the SEATED Blacksmith Robot (full head-to-boot), glowing anvil, furnace & crucible cleanly on the right side
            Vector3 focus = transform.position + new Vector3(-1.35f, 1.95f, -0.35f);
            Vector3 camPos = transform.position + new Vector3(0.95f + Mathf.Sin(t * 0.25f) * 0.30f, 2.55f, -9.2f);
            _cam.transform.position = camPos;
            _cam.transform.rotation = Quaternion.LookRotation(focus - camPos, Vector3.up);
        }

        private static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Color col, bool emissive = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = IronFaunaMaterials.Get(col, emissive, true);
            var c = go.GetComponent<Collider>();
            if (c != null) DestroyImmediate(c);
            return go;
        }
    }
}
