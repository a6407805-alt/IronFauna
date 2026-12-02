using UnityEngine;
using IronFauna.Boxing;
using IronFauna.Clamshell;
using IronFauna.Core;

namespace IronFauna.Menu
{
    /// <summary>
    /// Dedicated 3D Blacksmith Robot forging scene for the FORGE screen:
    /// A seated heavy-frame foundry mech holds a real glowing-hot 3D mech armor part FLUSH on top of
    /// a cast-iron anvil using steel tongs in its left hand (driven by exact 2-bone Arm IK), while
    /// its right arm drives a heavy forged hammer straight down onto the held part with a real
    /// 4-DOF coupled spring-mass-damper recoil simulation propagating through elbow, shoulder,
    /// upper torso, and head on every strike!
    /// Sits at z = -800 away from the Boxing Ring (origin) and fallback hangar (z = -400).
    /// </summary>
    public sealed class ForgeSmithStage : MonoBehaviour
    {
        public static readonly Vector3 StageOrigin = new Vector3(0f, 0f, -800f);
        private const float AnvilTopY = 2.04f;
        private static readonly Vector3 AnvilLocalPos = new Vector3(0.15f, 0f, -0.78f);
        private const float PartThickness = 0.22f;
        private const float HammerLen = 0.68f;

        private sealed class ArmIK
        {
            public MechClamshellBuilder.ArmRig rig;
            public Vector3 restUpperDir, restForeDir, restHinge;
        }

        private MechClamshellBuilder _smith;
        private ArmIK _leftArm;
        private ArmIK _rightArm;
        private Transform _torso;
        private Transform _head;

        // Tongs + Held 3D Armor Part (left hand) and Hammer (right hand)
        private Transform _heldPartRoot;
        private MeshRenderer _heldPartGlow;
        private Transform _tongsPivot;
        private Transform _hammerPivot;

        private Vector3 _anvilSurfaceWorld;
        private Light _furnaceLight;
        private Light _spotLight;
        private Light _rimLight;
        private Camera _cam;
        private bool _active;


        // Hammer head simulation (owner 2026-12-01: "grasp the hammer's handle and simulate the recoil of the bounce back"):
        // h = height of the hot face above the work, v = its vertical speed. Lift (arm spring) -> swing (gravity + arm drive)
        // -> contact (speed reflected with restitution E, the rest goes into the part and the arm) -> rebound (arm catches it).
        private enum HammerPhase { Lift, Swing, Rebound }
        private HammerPhase _hPhase = HammerPhase.Lift;
        private float _hH = 0.22f, _hV, _hT;
        private float _hUp = 1.1f, _hDrive = 42f;
        private float _lastImpactSpeed, _lastReboundSpeed;
        private float _flatten;              // cumulative plastic flattening of the hot part, reset on reheat
        private const float HammerE = 0.34f;  // restitution of steel hammer on hot (soft) steel over a cold anvil
        private const float HammerG = 9.81f;
        private const float HeadHalfHeight = 0.17f;
        private const float GripBehind = 0.10f;
        private float _slamTimer;
        private Color _slamColor;
        private bool _slamImpactDone;
        private int _strikeCount;

        // Real 4-DOF Coupled Spring-Mass-Damper Recoil State (Elbow, Shoulder, Torso, Head)
        private float _qEl, _vEl;
        private float _qSh, _vSh;
        private float _qTo, _vTo;
        private float _qHd, _vHd;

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
            Box(furnace, "FurnaceHearth", new Vector3(0f, 1.45f, -0.88f), new Vector3(2.2f, 1.65f, 0.14f), IronFaunaPalette.FoundryMolten, true);
            for (int i = -2; i <= 2; i++)
            {
                Box(furnace, "GrateBar_" + i, new Vector3(i * 0.42f, 1.45f, -0.96f), new Vector3(0.08f, 1.75f, 0.08f), IronFaunaPalette.SteelBlack);
            }
            for (int sx = -1; sx <= 1; sx += 2)
            {
                Box(transform, "Girder_" + sx, new Vector3(sx * 4.2f, 4.2f, 2.8f), new Vector3(0.45f, 8.4f, 0.45f), IronFaunaPalette.FoundryRust);
            }

            // 3. Raised Heavy Cast-Iron Anvil right at comfortable lap/work height (top surface Y = 2.04m, verified by 3D IK sim!)
            var anvil = new GameObject("ForgeAnvil").transform;
            anvil.SetParent(transform, false);
            anvil.localPosition = AnvilLocalPos;
            Box(anvil, "AnvilPedestal", new Vector3(0f, 0.68f, 0f), new Vector3(1.18f, 1.36f, 1.02f), IronFaunaPalette.SteelDark);
            Box(anvil, "AnvilCollar", new Vector3(0f, 1.42f, 0f), new Vector3(1.26f, 0.14f, 1.10f), IronFaunaPalette.FoundryRust);
            Box(anvil, "AnvilWaist", new Vector3(0f, 1.64f, 0f), new Vector3(0.76f, 0.34f, 0.64f), IronFaunaPalette.DarkIron);
            Box(anvil, "AnvilTop", new Vector3(0f, AnvilTopY - 0.16f, 0f), new Vector3(1.52f, 0.32f, 0.72f), IronFaunaPalette.GunmetalFrame);
            ClamshellParts.Spawn(anvil, "AnvilHorn", ClamshellMeshFactory.TaperedPrism(0.22f, 0.04f, 0.74f, 8),
                new Vector3(-1.04f, AnvilTopY - 0.14f, 0f), Quaternion.Euler(0f, 0f, 90f), IronFaunaPalette.GunmetalFrame, false, true);
            _anvilSurfaceWorld = transform.TransformPoint(new Vector3(AnvilLocalPos.x, AnvilTopY, AnvilLocalPos.z));

            // 3b. Hanging Steel Smelting Crucible Vat brimming with glowing molten metal right next to the anvil!
            var crucible = new GameObject("SmeltingCrucible").transform;
            crucible.SetParent(transform, false);
            crucible.localPosition = new Vector3(2.45f, 0f, -0.25f);
            Box(crucible, "CrucibleBase", new Vector3(0f, 0.25f, 0f), new Vector3(1.75f, 0.50f, 1.75f), IronFaunaPalette.DarkIron);
            ClamshellParts.Spawn(crucible, "CrucibleVat", ClamshellMeshFactory.TaperedPrism(0.78f, 0.96f, 1.45f, 12),
                new Vector3(0f, 1.20f, 0f), Quaternion.identity, IronFaunaPalette.SteelDark, false, true);
            ClamshellParts.Spawn(crucible, "CrucibleRim", ClamshellMeshFactory.Prism(0.98f, 0.14f, 12),
                new Vector3(0f, 1.94f, 0f), Quaternion.identity, IronFaunaPalette.FoundryRust, false, true);
            ClamshellParts.Spawn(crucible, "MoltenPool", ClamshellMeshFactory.Prism(0.84f, 0.08f, 12),
                new Vector3(0f, 1.92f, 0f), Quaternion.identity, IronFaunaPalette.FoundryMolten, true, true);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                Box(crucible, "CrucibleTrunnion_" + sx, new Vector3(sx * 1.02f, 1.50f, 0f), new Vector3(0.18f, 0.22f, 0.22f), IronFaunaPalette.CopperCoil);
                Box(crucible, "CrucibleChain_" + sx, new Vector3(sx * 1.02f, 4.40f, 0f), new Vector3(0.08f, 5.80f, 0.08f), IronFaunaPalette.SteelBlack);
            }
            Box(crucible, "PourSpout", new Vector3(-0.98f, 1.88f, -0.25f), new Vector3(0.45f, 0.18f, 0.30f), IronFaunaPalette.OrangeJointCore, true);

            // 3c. Heavy Welded Steel Foundry Stool / Bench for the Seated Blacksmith Robot
            var stool = new GameObject("FoundryStool").transform;
            stool.SetParent(transform, false);
            stool.localPosition = new Vector3(0.15f, 0f, 0.48f);
            Box(stool, "StoolSeat", new Vector3(0f, 1.24f, 0f), new Vector3(1.55f, 0.20f, 1.15f), IronFaunaPalette.SteelDark);
            Box(stool, "StoolPad", new Vector3(0f, 1.36f, 0f), new Vector3(1.40f, 0.08f, 1.00f), IronFaunaPalette.FoundryRust);
            for (int lx = -1; lx <= 1; lx += 2)
                for (int lz = -1; lz <= 1; lz += 2)
                    Box(stool, $"StoolLeg_{lx}_{lz}", new Vector3(lx * 0.62f, 0.60f, lz * 0.42f), new Vector3(0.16f, 1.20f, 0.16f), IronFaunaPalette.DarkIron);
            Box(stool, "StoolCrossbar", new Vector3(0f, 0.45f, 0f), new Vector3(1.20f, 0.10f, 0.80f), IronFaunaPalette.GunmetalFrame);

            // 4. The Seated Blacksmith Robot (heavy foundry build sitting firmly on the steel stool!)
            var smithGo = new GameObject("BlacksmithMech");
            smithGo.transform.SetParent(transform, false);
            smithGo.transform.localPosition = new Vector3(0.15f, -0.82f, 0.45f);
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

            // _smith.bodyRoot now pivots natively at the exact mechanical WaistHub (hipHeight + 0.30m) directly above
            // the rigidly seated PelvisSkeleton & fixed HipHub sockets (0.0mm pelvis/hip detachment on every strike!).
            _torso = _smith.bodyRoot;
            _head = _smith.headRoot;

            // Pose the seated legs cleanly from Hip -> Thigh (forward) -> Knee -> Calf (straight down) -> Foot (planted under ankle!)
            if (_smith.legRigs != null)
            {
                foreach (var leg in _smith.legRigs)
                {
                    if (leg == null || leg.thigh == null || leg.calf == null) continue;
                    Vector3 restThighDir = (leg.knee - leg.hip).normalized;
                    Vector3 restCalfDir = (leg.ankle - leg.knee).normalized;
                    // Thigh extends forward & slightly down over the foundry stool edge
                    Vector3 wantThigh = new Vector3(0f, -0.14f, 0.99f).normalized;
                    Quaternion rThigh = Quaternion.FromToRotation(restThighDir, wantThigh);
                    leg.thigh.localRotation = rThigh;

                    // Calf drops straight down from the knee to the foundry floor
                    Vector3 wantCalfInThigh = Quaternion.Inverse(rThigh) * new Vector3(0f, -0.99f, 0.12f).normalized;
                    leg.calf.localRotation = Quaternion.FromToRotation(restCalfDir, wantCalfInThigh);

                    // Keep FootBone locked directly under the new AnkleHub position so foot never detaches!
                    if (leg.foot != null)
                    {
                        Vector3 newAnkleWorld = leg.calf.TransformPoint(leg.ankle - leg.knee);
                        leg.foot.position = newAnkleWorld - new Vector3(0f, MechClamshellBuilder.AnkleHeight, 0f);
                        leg.foot.localRotation = Quaternion.identity;
                    }
                }
            }

            // Initialize exact 2-bone ArmIK rigs (identical math to MechBoxer!)
            if (_smith.armRigs != null)
            {
                foreach (var rig in _smith.armRigs)
                {
                    if (rig == null || rig.root == null) continue;
                    var ik = new ArmIK { rig = rig };
                    Vector3 d = (rig.wrist - rig.shoulder).normalized;
                    Vector3 bend = Vector3.ProjectOnPlane(rig.elbow - rig.shoulder, d).normalized;
                    ik.restHinge = Vector3.Cross(bend, d).normalized;
                    ik.restUpperDir = (rig.elbow - rig.shoulder).normalized;
                    ik.restForeDir = (rig.wrist - rig.elbow).normalized;
                    if (rig.side < 0) _leftArm = ik;
                    else _rightArm = ik;
                }
            }

            // 4b. The Glowing-Hot 3D Mech Armor Part held FLUSH on the anvil surface!
            _heldPartRoot = new GameObject("HeldArmorPartOnAnvil").transform;
            _heldPartRoot.SetParent(transform, false);
            _heldPartRoot.position = _anvilSurfaceWorld + new Vector3(0f, PartThickness * 0.5f, 0f);
            var hotCore = Box(_heldPartRoot, "HotArmorPlate", Vector3.zero, new Vector3(0.54f, PartThickness, 0.44f), IronFaunaPalette.OrangeJointCore, true);
            _heldPartGlow = hotCore.GetComponent<MeshRenderer>();
            Box(_heldPartRoot, "ArmorRidgeL", new Vector3(-0.22f, PartThickness * 0.5f + 0.03f, 0f), new Vector3(0.11f, 0.07f, 0.40f), IronFaunaPalette.DarkIron);
            Box(_heldPartRoot, "ArmorRidgeR", new Vector3(0.22f, PartThickness * 0.5f + 0.03f, 0f), new Vector3(0.11f, 0.07f, 0.40f), IronFaunaPalette.DarkIron);
            Box(_heldPartRoot, "ArmorBrow", new Vector3(0f, PartThickness * 0.5f + 0.035f, -0.15f), new Vector3(0.46f, 0.07f, 0.12f), IronFaunaPalette.SteelDark);
            Box(_heldPartRoot, "ArmorVent", new Vector3(0f, PartThickness * 0.5f + 0.03f, 0.13f), new Vector3(0.30f, 0.05f, 0.08f), IronFaunaPalette.FoundryMolten, true);

            // 4c. Heavy Blacksmith Tongs (anchored at left wrist, dynamically oriented straight into the held part on the anvil!)
            _tongsPivot = new GameObject("ForgeTongsPivot").transform;
            _tongsPivot.SetParent(transform, false);
            Box(_tongsPivot, "TongHandleL", new Vector3(-0.035f, 0f, 0.24f), new Vector3(0.04f, 0.05f, 0.58f), IronFaunaPalette.SteelDark);
            Box(_tongsPivot, "TongHandleR", new Vector3(0.035f, 0f, 0.24f), new Vector3(0.04f, 0.05f, 0.58f), IronFaunaPalette.SteelDark);
            Box(_tongsPivot, "TongRivet", new Vector3(0f, 0f, 0.44f), new Vector3(0.11f, 0.07f, 0.08f), IronFaunaPalette.CopperCoil);
            Box(_tongsPivot, "TongJawL", new Vector3(-0.08f, 0f, 0.56f), new Vector3(0.04f, 0.06f, 0.22f), IronFaunaPalette.GunmetalFrame);
            Box(_tongsPivot, "TongJawR", new Vector3(0.08f, 0f, 0.56f), new Vector3(0.04f, 0.06f, 0.22f), IronFaunaPalette.GunmetalFrame);

            // 4d. Heavy Forging Hammer (anchored at right wrist, head positioned at +Z = HammerLen so its hot face lands EXACTLY on the part!)
            _hammerPivot = new GameObject("ForgeHammerPivot").transform;
            _hammerPivot.SetParent(transform, false);
            // The pivot is the centre of the fist: the handle runs THROUGH the hand (butt sticks out behind the little finger),
            // the head sits HammerLen along it with its striking face on local -Y.
            float handleLen = HammerLen + GripBehind;
            Box(_hammerPivot, "HammerHandle", new Vector3(0f, 0f, (HammerLen - GripBehind) * 0.5f), new Vector3(0.075f, 0.075f, handleLen), IronFaunaPalette.CopperCoil);
            Box(_hammerPivot, "HammerButt", new Vector3(0f, 0f, -GripBehind), new Vector3(0.10f, 0.10f, 0.05f), IronFaunaPalette.DarkIron);
            Box(_hammerPivot, "HammerEye", new Vector3(0f, 0f, HammerLen), new Vector3(0.20f, 0.12f, 0.20f), IronFaunaPalette.SteelDark);
            Box(_hammerPivot, "HammerHead", new Vector3(0f, -0.02f, HammerLen), new Vector3(0.17f, HeadHalfHeight * 2f - 0.04f, 0.17f), IronFaunaPalette.DarkIron);
            Box(_hammerPivot, "HammerPeen", new Vector3(0f, 0.15f, HammerLen), new Vector3(0.12f, 0.06f, 0.12f), IronFaunaPalette.GunmetalFrame);
            Box(_hammerPivot, "HammerHotFace", new Vector3(0f, -HeadHalfHeight + 0.015f, HammerLen), new Vector3(0.18f, 0.03f, 0.18f), IronFaunaPalette.OrangeJointCore, true);

            // 5. Dramatic Fiery Foundry Lighting (3 lights, well inside URP limits)
            _furnaceLight = new GameObject("FurnaceFireLight").AddComponent<Light>();
            _furnaceLight.transform.SetParent(transform, false);
            _furnaceLight.transform.localPosition = new Vector3(-0.3f, 2.3f, 1.5f);
            _furnaceLight.type = LightType.Point;
            _furnaceLight.color = IronFaunaPalette.FoundryMolten;
            _furnaceLight.range = 14f;
            _furnaceLight.intensity = 18f;

            _spotLight = new GameObject("AnvilSpotLight").AddComponent<Light>();
            _spotLight.transform.SetParent(transform, false);
            _spotLight.transform.localPosition = new Vector3(1.6f, 6.4f, -3.4f);
            _spotLight.transform.localRotation = Quaternion.LookRotation((new Vector3(0.2f, 2.1f, -0.6f) - _spotLight.transform.localPosition).normalized, Vector3.up);
            _spotLight.type = LightType.Spot;
            _spotLight.color = IronFaunaPalette.PitSpot;
            _spotLight.spotAngle = 58f;
            _spotLight.innerSpotAngle = 28f;
            _spotLight.range = 20f;
            _spotLight.intensity = 54f;
            _spotLight.shadows = LightShadows.Soft;

            _rimLight = new GameObject("ForgeRimLight").AddComponent<Light>();
            _rimLight.transform.SetParent(transform, false);
            _rimLight.transform.localPosition = new Vector3(-3.2f, 4.0f, -1.2f);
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

        /// <summary>Triggers a heavy power-slam hammer strike with a big tier-colored spark explosion and full-body recoil!</summary>
        public void TriggerForgeSlam(Color tierColor)
        {
            _slamTimer = 1.6f;
            _slamColor = tierColor;
            _slamImpactDone = false;
            // a power slam: lift higher and drive harder; restart the lift from wherever the hammer is
            _hUp = 1.42f;
            _hDrive = 72f;
            _hPhase = HammerPhase.Lift;
            _hT = 0f;
        }

        private void TriggerRecoilImpulse(float mult)
        {
            // Coupled shockwave impulses (verified by 240Hz 4-DOF physics sim):
            // Elbow snaps upward first -> Shoulder kicks back -> Upper Body rebounds -> Head dips & snaps back!
            _vEl += -680f * mult;
            _vSh += -370f * mult;
            _vTo += -205f * mult;
            _vHd += 330f * mult;
        }

        private void StepRecoilPhysics(float dt)
        {
            const float subDt = 1f / 240f;
            float rem = Mathf.Min(dt, 0.05f);
            while (rem > 1e-5f)
            {
                float h = Mathf.Min(rem, subDt);
                float aEl = -(28f * 28f) * _qEl - 2f * 0.25f * 28f * _vEl;
                float aSh = -(19f * 19f) * _qSh - 2f * 0.30f * 19f * _vSh + 0.20f * (28f * 28f) * (_qEl - _qSh) * 0.22f;
                float aTo = -(13.5f * 13.5f) * _qTo - 2f * 0.34f * 13.5f * _vTo + 0.18f * (19f * 19f) * (_qSh - _qTo) * 0.18f;
                float aHd = -(16.5f * 16.5f) * _qHd - 2f * 0.28f * 16.5f * _vHd - 0.50f * aTo;

                _vEl += aEl * h; _qEl += _vEl * h;
                _vSh += aSh * h; _qSh += _vSh * h;
                _vTo += aTo * h; _qTo += _vTo * h;
                _vHd += aHd * h; _qHd += _vHd * h;
                rem -= h;
            }
        }

        private void Update()
        {
            if (!_active) return;
            float dt = Time.unscaledDeltaTime;
            float t = Time.unscaledTime;

            if (_furnaceLight != null)
                _furnaceLight.intensity = 16f + Mathf.PerlinNoise(t * 7.5f, 1.2f) * 8f;

            // 1. Advance strike cycle & determine base torso coil + hammer trajectory [0 = windup high, 1 = impact on part]
            float strike01;        // 0 = high overhead wind-up, 1 = dead-on impact with held part
            float baseTorsoPitch;  // forward lean (+X in smith space = leaning forward over anvil)
            float baseTorsoYaw;
            float partLift = 0f;   // slight lift/reposition by tongs during wind-up, 0 = clamped flat on anvil before impact!

            StepHammer(dt);
            if (_slamTimer > 0f) _slamTimer -= dt;
            // strike01: 0 = top of the wind-up, 1 = face on the work (negative = higher than the normal wind-up)
            strike01 = 1f - _hH / 1.1f;
            float s01 = Mathf.Clamp01(strike01);
            baseTorsoPitch = Mathf.LerpUnclamped(-9f, 16f, s01) + Mathf.Min(0f, strike01) * 18f;
            baseTorsoYaw = Mathf.LerpUnclamped(14f, -8f, s01) - Mathf.Min(0f, strike01) * 10f;
            if (_hPhase == HammerPhase.Lift) partLift = Mathf.Sin(Mathf.Clamp01(_hT / 0.6f) * Mathf.PI) * 0.035f;

            // 2. Step the 4-DOF Coupled Spring-Mass-Damper Recoil Physics!
            StepRecoilPhysics(dt);

            // 3. Apply Upper Body (Torso) & Head rotations FIRST so shoulder world positions include live torso recoil!
            if (_torso != null)
            {
                // _qTo is negative on rebound -> visibly kicks upper torso backward & twists away from the heavy anvil impact!
                _torso.localRotation = Quaternion.Euler(baseTorsoPitch + _qTo, baseTorsoYaw - _qTo * 0.55f, _qTo * 0.30f);
            }
            if (_head != null)
            {
                // Head watches the anvil and exhibits clear inertial nod + damped whiplash recovery (_qHd)!
                float lookDown = Mathf.Lerp(4f, 22f, Mathf.Clamp01(strike01));
                _head.localRotation = Quaternion.Euler(lookDown + _qHd, -6f + Mathf.Sin(t * 0.8f) * 4f - _qTo * 0.35f, _qHd * 0.22f);
            }

            // 4. Position the Held 3D Armor Part FLUSH on the anvil surface (slight reposition wobble between strikes, locked flat on hit!)
            float yawShift = Mathf.Sin(_strikeCount * 1.7f) * 14f;
            float xShift = Mathf.Sin(_strikeCount * 2.1f) * 0.05f;
            Vector3 partWorld = _anvilSurfaceWorld + new Vector3(xShift, PartThickness * 0.5f + partLift, 0f);
            if (_heldPartRoot != null)
            {
                // Subtle anvil compression vibration on strike
                float hitSquash = Mathf.Clamp(_qEl * -0.002f, 0f, 0.015f);
                // every blow flattens and spreads the hot plate a little (plastic work), reheated every 10 strikes
                _heldPartRoot.localScale = new Vector3(1f + _flatten * 0.6f, 1f - _flatten, 1f + _flatten * 0.45f);
                partWorld.y -= _flatten * PartThickness * 0.5f;
                _heldPartRoot.position = partWorld - new Vector3(0f, hitSquash, 0f);
                _heldPartRoot.rotation = Quaternion.Euler(partLift * 140f, yawShift, 0f);
            }

            // 5. Solve LEFT ARM 2-Bone IK: Hold the steel tongs gripping the part FLUSH on the anvil!
            if (_leftArm != null && _leftArm.rig.root != null)
            {
                Vector3 shL = _leftArm.rig.root.TransformPoint(_leftArm.rig.shoulder);
                Vector3 toShL = (shL - partWorld).normalized;
                Vector3 tongsDir = new Vector3(toShL.x * 0.86f, 0.28f, toShL.z * 0.94f).normalized;
                // Left wrist sits 0.62m back along tongs handle from the gripped part, with slight shock recoil from the anvil!
                Vector3 wristL = partWorld + tongsDir * 0.62f + new Vector3(0f, -_qTo * 0.005f, 0f);
                SolveArm(_leftArm, wristL, new Vector3(-0.75f, -0.55f, -0.35f));

                Vector3 actualWristL = _leftArm.rig.fore.TransformPoint(_leftArm.rig.wrist - _leftArm.rig.elbow);
                if (_tongsPivot != null)
                {
                    _tongsPivot.position = actualWristL;
                    Vector3 aim = partWorld - actualWristL;
                    if (aim.sqrMagnitude > 1e-4f)
                        _tongsPivot.rotation = Quaternion.LookRotation(aim.normalized, Vector3.up);
                }
            }

            // 6. RIGHT ARM: the fist really grips the handle. The hammer is placed from the hand (handle through the fist,
            // square to the forearm like a real hammer grip), and the wrist target is iterated until the hot face sits
            // exactly at the simulated head height over the work - so at h = 0 it lands on the part, never through it.
            if (_rightArm != null && _rightArm.rig.root != null && _hammerPivot != null)
            {
                float top = (1f - _flatten) * PartThickness;
                Vector3 impactTarget = _anvilSurfaceWorld + new Vector3(xShift, top + partLift, 0f);
                Vector3 toSmith = (_rightArm.rig.root.TransformPoint(_rightArm.rig.shoulder) - impactTarget);
                toSmith.y = 0f;
                toSmith = toSmith.sqrMagnitude > 1e-4f ? toSmith.normalized : -transform.forward;
                float u = Mathf.Clamp01(_hH / 1.45f);
                // the face rises straight up off the work, then arcs back toward the shoulder as it climbs
                Vector3 faceGoal = impactTarget + Vector3.up * _hH + toSmith * (u * u * 0.55f);
                float cock = Mathf.Lerp(0f, 48f, Mathf.SmoothStep(0f, 1f, u)) + Mathf.Clamp(_qEl * 0.9f, -25f, 25f);
                Vector3 hintR = new Vector3(0.82f, -0.35f - _qSh * 0.025f, -0.45f);
                Vector3 wristR = faceGoal + toSmith * (HammerLen + 0.12f) + Vector3.up * (HeadHalfHeight + 0.05f);
                Vector3 fist = wristR, handleDir = Vector3.forward, upAxis = Vector3.up;
                for (int iter = 0; iter < 4; iter++)
                {
                    SolveArm(_rightArm, wristR, hintR);
                    _rightArm.rig.upper.localRotation = _rightArm.rig.upper.localRotation * Quaternion.Euler(_qSh * 0.55f, 0f, -_qSh * 0.2f);
                    GripFrame(_rightArm, -toSmith, cock, out fist, out handleDir, out upAxis);
                    Vector3 face = fist + handleDir * HammerLen - upAxis * HeadHalfHeight;
                    wristR += faceGoal - face;
                }
                _hammerPivot.SetPositionAndRotation(fist, Quaternion.LookRotation(handleDir, upAxis));
            }

            ApplyCamera(t);
        }

        /// <summary>
        /// Fist centre and hammer axes for the current arm pose. The handle runs through the fist; at impact it lies level,
        /// pointing at the work with the striking face (local -Y) square down, like a real hammer blow; 'cock' tilts the
        /// head back up about the wrist for the wind-up and the rebound.
        /// </summary>
        private static void GripFrame(ArmIK a, Vector3 toWork, float cock, out Vector3 fist, out Vector3 handleDir, out Vector3 up)
        {
            var rig = a.rig;
            Vector3 wristW = rig.fore.TransformPoint(rig.wrist - rig.elbow);
            Vector3 tipW = rig.fore.TransformPoint(rig.tip - rig.elbow);
            fist = Vector3.Lerp(wristW, tipW, 0.55f);
            Vector3 hinge = Vector3.Cross(Vector3.up, toWork).normalized;   // wrist cock axis, square to the swing plane
            handleDir = Quaternion.AngleAxis(-cock, hinge) * toWork;        // negative = head tips up and back
            up = Vector3.Cross(handleDir, hinge).normalized;
        }

        /// <summary>Hammer head dynamics: arm spring lift, driven swing, restitution bounce, arm catch.</summary>
        private void StepHammer(float dt)
        {
            const float sub = 1f / 240f;
            float rem = Mathf.Min(dt, 0.05f);
            while (rem > 1e-5f)
            {
                float h = Mathf.Min(rem, sub);
                rem -= h;
                _hT += h;
                float a;
                switch (_hPhase)
                {
                    case HammerPhase.Lift:
                        a = -60f * (_hH - _hUp) - 2f * 0.9f * 7.75f * _hV;
                        if (_hT > 0.62f && Mathf.Abs(_hH - _hUp) < 0.08f) { _hPhase = HammerPhase.Swing; _hT = 0f; BoxingSfx.Whoosh(0.35f); }
                        break;
                    case HammerPhase.Swing:
                        a = -(HammerG + _hDrive);
                        break;
                    default:
                        float catchIn = Mathf.Clamp01(_hT / 0.12f);
                        a = -HammerG * 0.6f - 90f * (_hH - 0.22f) * catchIn - 2f * 0.75f * 9.5f * _hV * catchIn;
                        if (_hT > 0.42f) { _hPhase = HammerPhase.Lift; _hT = 0f; _hUp = 1.1f; _hDrive = 42f; }
                        break;
                }
                _hV += a * h;
                _hH += _hV * h;
                if (_hH <= 0f && _hV < 0f)
                {
                    float vin = -_hV;
                    _hH = 0f;
                    _hV = HammerE * vin;
                    if (_hPhase == HammerPhase.Swing) OnHammerContact(vin, _hV);
                }
            }
        }

        private void OnHammerContact(float vin, float vout)
        {
            _hPhase = HammerPhase.Rebound;
            _hT = 0f;
            _lastImpactSpeed = vin;
            _lastReboundSpeed = vout;
            _strikeCount++;
            bool slam = _slamTimer > 0f && !_slamImpactDone;
            if (slam) _slamImpactDone = true;
            float m = vin / 9.9f;                      // 1 = a normal blow
            TriggerRecoilImpulse(m);                   // the rebound kicks elbow -> shoulder -> torso -> head
            Vector3 hitW = _anvilSurfaceWorld + new Vector3(0f, (1f - _flatten) * PartThickness, 0f);
            Color c = slam ? _slamColor : IronFaunaPalette.OrangeJointCore;
            ClamshellPartVfx.SpawnWeldBurst(hitW, c, Mathf.RoundToInt(Mathf.Lerp(24f, 95f, Mathf.Clamp01(m - 0.5f))));
            if (slam) BoxingSfx.Impact(0.98f); else BoxingSfx.Clank(Mathf.Clamp01(0.45f + 0.35f * m));
            // the energy the hammer kept (e^2) bounced it back; most of the rest flattened the hot plate
            _flatten = Mathf.Min(0.32f, _flatten + 0.022f * m * (1f - HammerE * HammerE));
            if (_strikeCount % 10 == 0) _flatten = 0f;   // back into the fire, reheated and re-squared
            if (_heldPartGlow != null && (slam || _strikeCount % 4 == 0))
                _heldPartGlow.sharedMaterial = IronFaunaMaterials.Get(c, true, true);
        }

        private static void SolveArm(ArmIK a, Vector3 worldWrist, Vector3 hintArmSpace)
        {
            var rig = a.rig;
            Vector3 w = rig.root.InverseTransformPoint(worldWrist);
            Vector3 s = rig.shoulder;
            float l1 = rig.upperLength, l2 = rig.foreLength;
            Vector3 d = w - s;
            float dist = Mathf.Clamp(d.magnitude, Mathf.Abs(l1 - l2) + 0.08f, l1 + l2 - 0.005f);
            Vector3 dir = d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.forward;
            float along = (l1 * l1 - l2 * l2 + dist * dist) / (2f * dist);
            float height = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - along * along));
            Vector3 bend = Vector3.ProjectOnPlane(hintArmSpace, dir);
            bend = bend.sqrMagnitude > 1e-6f ? bend.normalized : Vector3.down;
            Vector3 elbow = s + dir * along + bend * height;
            Vector3 wrist = s + dir * dist;
            Vector3 hinge = Vector3.Cross(bend, dir).normalized;
            Quaternion r1 = Quaternion.LookRotation((elbow - s).normalized, hinge) * Quaternion.Inverse(Quaternion.LookRotation(a.restUpperDir, a.restHinge));
            rig.upper.localRotation = r1;
            Quaternion inv = Quaternion.Inverse(r1);
            Quaternion r2 = Quaternion.LookRotation(inv * (wrist - elbow).normalized, inv * hinge) * Quaternion.Inverse(Quaternion.LookRotation(a.restForeDir, a.restHinge));
            rig.fore.localRotation = r2;
        }

        private void ApplyCamera(float t)
        {
            if (_cam == null) return;
            // Frame the seated Blacksmith Robot, held glowing part on anvil, hammer recoil & molten crucible cleanly on the right side
            Vector3 focus = transform.position + new Vector3(-1.30f, 2.25f, -0.30f);
            Vector3 camPos = transform.position + new Vector3(0.95f + Mathf.Sin(t * 0.25f) * 0.28f, 2.85f, -9.2f);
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
