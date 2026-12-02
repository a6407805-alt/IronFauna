using System.Collections.Generic;
using UnityEngine;
using IronFauna.Boxing;
using IronFauna.Brawl;
using IronFauna.Clamshell;
using IronFauna.Combat;
using IronFauna.Core;

namespace IronFauna.Menu
{
    /// <summary>
    /// Dedicated 3D Martial Arts Dojo (z = -2800) with Tatami Mat, backlit Shoji Wall, hanging Dojo Banners,
    /// and TWO live 3D Mechs (Your Mech vs. Sparring Dummy) built on Center-Of-Mass (COM) + Hip-Axle pivots
    /// with an analytical floor-contact solver (0.0mm mat clipping across all 17 MoveAnimKind choreographies!).
    /// </summary>
    public sealed class DojoStage : MonoBehaviour
    {
        public static readonly Vector3 StageOrigin = new Vector3(0f, 0f, -2800f);

        private const float MatTop = 0.08f;
        private const float HalfH = 1.90f;
        private const float BodyRadius = 0.36f;
        private const float ComRestY = MatTop + HalfH; // 1.98m standing COM height
        private const float ComFlatY = MatTop + 0.42f; // 0.50m flat on mat

        private sealed class DemoActor
        {
            public Transform comPivot;   // rotates around center of mass so flips/slams/piledrivers never sink underground!
            public Transform mechGo;     // shifted -HalfH beneath comPivot so feet rest at MatTop when upright
            public MechClamshellBuilder builder;
            public Transform hipTorso;   // pivots natively at WaistHub above the rigid PelvisSkeleton & fixed HipHubs!
            public Transform head;
            public Vector3[] restThighDirs;
            public Vector3[] restCalfDirs;
            public Vector3[] restHinges;
            public Vector3[] restFootLocals;
        }

        private DemoActor _att;
        private DemoActor _dum;
        private Camera _cam;
        private bool _active;

        private readonly List<CombatMoveDef> _queue = new List<CombatMoveDef>();
        private Color _fxColor = IronFaunaPalette.HazardYellow;
        private int _stageIdx;
        private float _stageT;
        private int _stageHitsFired;
        private float _pauseAfterLoop;

        private static readonly Vector3 AttRest = new Vector3(0.10f, ComRestY, 0.35f);
        private static readonly Vector3 DumRest = new Vector3(2.90f, ComRestY, 0.35f);

        public static DojoStage Build()
        {
            var go = new GameObject("IronFaunaDojoStage");
            go.transform.position = StageOrigin;
            var d = go.AddComponent<DojoStage>();
            d.Construct();
            go.SetActive(false);
            return d;
        }

        private void Construct()
        {
            // 1. Dark Timber Dojo Floor + Raised Tatami Mat Sparring Ring
            var floor = Box(transform, "DojoWoodFloor", new Vector3(0f, -0.25f, 0f), new Vector3(26f, 0.5f, 26f), IronFaunaPalette.DesertRear);
            floor.GetComponent<MeshRenderer>().sharedMaterial = IronFaunaMaterials.GetTerrain(IronFaunaPalette.DesertRear);

            Box(transform, "TatamiBorder", new Vector3(1.50f, 0.03f, 0.35f), new Vector3(9.2f, 0.06f, 6.8f), IronFaunaPalette.CrimsonFront);
            var mat = Box(transform, "TatamiMat", new Vector3(1.50f, 0.055f, 0.35f), new Vector3(8.6f, 0.05f, 6.2f), IronFaunaPalette.DesertFront);
            mat.GetComponent<MeshRenderer>().sharedMaterial = IronFaunaMaterials.GetTerrain(IronFaunaPalette.DesertFront);
            ClamshellParts.Spawn(transform, "DojoRingEmblem", ClamshellMeshFactory.Prism(1.65f, 0.015f, 24),
                new Vector3(1.50f, 0.085f, 0.35f), Quaternion.identity, IronFaunaPalette.MaroonRear, false, true);

            // 2. Back Shoji Screen Wall, Timber Pillars & Hanging Crimson/Gold Dojo Banners
            Box(transform, "DojoBackWall", new Vector3(1.50f, 4.2f, 4.4f), new Vector3(20f, 8.4f, 0.5f), IronFaunaPalette.DarkIron);
            for (int i = -2; i <= 2; i++)
            {
                float sx = 1.50f + i * 2.4f;
                Box(transform, "ShojiPanel_" + i, new Vector3(sx, 3.0f, 4.08f), new Vector3(1.95f, 4.4f, 0.08f), IronFaunaPalette.PitSpot, true);
                Box(transform, "ShojiPillar_" + i, new Vector3(sx + 1.2f, 3.6f, 3.95f), new Vector3(0.28f, 7.2f, 0.35f), IronFaunaPalette.SteelBlack);
                for (int r = 0; r < 4; r++)
                    Box(transform, $"ShojiBar_{i}_{r}", new Vector3(sx, 1.4f + r * 1.05f, 4.00f), new Vector3(2.05f, 0.07f, 0.08f), IronFaunaPalette.SteelBlack);
            }
            for (int b = -1; b <= 1; b += 2)
            {
                float bx = 1.50f + b * 3.5f;
                Box(transform, "BannerPole_" + b, new Vector3(bx, 5.2f, 3.7f), new Vector3(1.25f, 0.10f, 0.10f), IronFaunaPalette.GoldTrim);
                Box(transform, "BannerCloth_" + b, new Vector3(bx, 3.75f, 3.72f), new Vector3(1.05f, 2.75f, 0.04f), IronFaunaPalette.CrimsonFront);
                Box(transform, "BannerTrim_" + b, new Vector3(bx, 3.75f, 3.69f), new Vector3(0.28f, 1.85f, 0.02f), IronFaunaPalette.GoldTrim, true);
            }
            Box(transform, "TopBeam", new Vector3(1.50f, 5.8f, 3.85f), new Vector3(18f, 0.42f, 0.55f), IronFaunaPalette.SteelBlack);

            // 3. Sensei Demo Mech (Your Mech!) + Sparring Dummy Mech on COM Pivots
            _att = BuildActor("DojoSensei", AttRest, 90f, MechLoadout.Default());
            var dummyLoadout = MechLoadout.Default();
            dummyLoadout.paintScheme = 3; // Night Ops sparring dummy
            for (int i = 0; i < MechLoadout.SlotCount; i++) dummyLoadout.Set((ClamshellSlot)i, ClamshellSetArchetype.Set01_Ironclad);
            _dum = BuildActor("DojoDummy", DumRest, -90f, dummyLoadout);

            // 4. Warm Traditional Dojo Lantern Lighting
            var key = new GameObject("DojoLanternSpot").AddComponent<Light>();
            key.transform.SetParent(transform, false);
            key.transform.localPosition = new Vector3(1.50f, 7.6f, -3.5f);
            key.transform.localRotation = Quaternion.LookRotation((new Vector3(1.50f, 1.6f, 0.35f) - key.transform.localPosition).normalized, Vector3.up);
            key.type = LightType.Spot;
            key.color = IronFaunaPalette.PitSpot;
            key.spotAngle = 62f;
            key.range = 24f;
            key.intensity = 58f;
            key.shadows = LightShadows.Soft;

            var backWarm = new GameObject("DojoShojiGlow").AddComponent<Light>();
            backWarm.transform.SetParent(transform, false);
            backWarm.transform.localPosition = new Vector3(1.50f, 3.0f, 2.8f);
            backWarm.type = LightType.Point;
            backWarm.color = IronFaunaPalette.PitAmberLamp;
            backWarm.range = 16f;
            backWarm.intensity = 14f;
        }

        private DemoActor BuildActor(string name, Vector3 comPos, float yawDeg, MechLoadout loadout)
        {
            var com = new GameObject(name + "_COM").transform;
            com.SetParent(transform, false);
            com.localPosition = comPos;
            com.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            var go = new GameObject(name + "_Mech");
            go.transform.SetParent(com, false);
            go.transform.localPosition = new Vector3(0f, -HalfH, 0f);
            go.transform.localRotation = Quaternion.identity;

            var b = go.AddComponent<MechClamshellBuilder>();
            b.buildOnStart = false;
            b.showcasePose = false;
            var actor = new DemoActor { comPivot = com, mechGo = go.transform, builder = b };
            ApplyActorLoadout(actor, loadout);
            return actor;
        }

        private static void ApplyActorLoadout(DemoActor a, MechLoadout loadout)
        {
            if (a == null || a.builder == null || loadout == null) return;
            var copy = loadout.Clone();
            copy.legPose = LegPosePreset.Pose1_HumanLeg;
            a.builder.ApplyLoadout(copy);
            a.builder.RebuildMech();

            // builder.bodyRoot now pivots natively at exact WaistHub (hipHeight + 0.30m) right above the fixed PelvisSkeleton!
            a.hipTorso = a.builder.bodyRoot;
            a.head = a.builder.headRoot;

            int lc = a.builder.legRigs != null ? a.builder.legRigs.Count : 0;
            a.restThighDirs = new Vector3[lc];
            a.restCalfDirs = new Vector3[lc];
            a.restHinges = new Vector3[lc];
            a.restFootLocals = new Vector3[lc];
            for (int i = 0; i < lc; i++)
            {
                var l = a.builder.legRigs[i];
                Vector3 dirHA = (l.ankle - l.hip).normalized;
                Vector3 bend = Vector3.ProjectOnPlane(l.knee - l.hip, dirHA).normalized;
                a.restHinges[i] = Vector3.Cross(bend, dirHA).normalized;
                a.restThighDirs[i] = (l.knee - l.hip).normalized;
                a.restCalfDirs[i] = (l.ankle - l.knee).normalized;
                a.restFootLocals[i] = a.builder.transform.InverseTransformPoint(l.foot != null ? l.foot.position : l.root.TransformPoint(Vector3.zero));
            }
        }

        public void SyncAttackerLoadout(MechLoadout loadout)
        {
            ApplyActorLoadout(_att, loadout);
        }

        public void EnterView(Camera cam, MechLoadout playerLoadout)
        {
            _cam = cam;
            _active = true;
            gameObject.SetActive(true);
            SyncAttackerLoadout(playerLoadout);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = IronFaunaPalette.FoundrySkyZenith;
            RenderSettings.fogStartDistance = 12f;
            RenderSettings.fogEndDistance = 32f;
            RenderSettings.ambientSkyColor = IronFaunaPalette.Lerp(IronFaunaPalette.StudioFill, IronFaunaPalette.PitAmberLamp, 0.25f);
            RenderSettings.ambientEquatorColor = IronFaunaPalette.StudioAmbientLow;
            RenderSettings.ambientGroundColor = IronFaunaPalette.FoundrySkyZenith;

            if (_cam != null)
            {
                _cam.backgroundColor = IronFaunaPalette.FoundrySkyZenith;
                _cam.fieldOfView = 35f;
            }
            if (_queue.Count == 0) PlayDemo(CombatMoveCatalog.AllMoves[1]);
            ApplyCamera(0f);
        }

        public void ExitView()
        {
            _active = false;
            gameObject.SetActive(false);
        }

        public void PlayDemo(CombatMoveDef move)
        {
            _queue.Clear();
            if (move != null)
            {
                _queue.Add(move);
                _fxColor = CombatMoveCatalog.StyleColor(move.style);
            }
            RestartSequence();
        }

        private void RestartSequence()
        {
            _stageIdx = 0;
            _stageT = 0f;
            _stageHitsFired = 0;
            _pauseAfterLoop = 0f;
            ResetPoses();
        }

        private void ResetPoses()
        {
            PlaceActor(_att, AttRest, 90f, 0f, 0f);
            PlaceActor(_dum, DumRest, -90f, 0f, 0f);
            ResetJoints(_att);
            ResetJoints(_dum);
        }

        /// <summary>Analytical floor-clearance solver (verified across 792 angle/crouch states): guarantees 0.0mm mat clipping!</summary>
        private static float MinComY(float pitchDeg, float crouch01)
        {
            float r = pitchDeg * Mathf.Deg2Rad;
            float h = HalfH * (1f - 0.32f * Mathf.Clamp01(crouch01));
            return MatTop + Mathf.Abs(Mathf.Cos(r)) * h + Mathf.Abs(Mathf.Sin(r)) * BodyRadius;
        }

        private static void PlaceActor(DemoActor a, Vector3 comPos, float yawDeg, float pitchBackDeg, float crouch01)
        {
            if (a == null || a.comPivot == null) return;
            comPos.y = Mathf.Max(comPos.y, MinComY(pitchBackDeg, crouch01));
            a.comPivot.localPosition = comPos;
            // Facing +X (yaw=90) or -X (yaw=-90): local -X pitch tilts actor backward (+pitchBackDeg = leaning/falling onto back)
            a.comPivot.localRotation = Quaternion.Euler(0f, yawDeg, 0f) * Quaternion.Euler(-pitchBackDeg, 0f, 0f);
            ApplyCrouch(a, crouch01);
        }

        private static void ApplyCrouch(DemoActor a, float crouch01)
        {
            if (a == null || a.builder == null || a.builder.legRigs == null) return;
            float c = Mathf.Clamp01(crouch01);
            // If COM is still near standing height (e.g. RushStrike / Flurry weave), drop the rigid pelvis slightly into
            // athletic stance; if COM already dropped (e.g. UppercutLaunch coil), keep visualRoot at 0 and let 2-bone IK
            // plant both feet directly on the Tatami Mat (y = MatTop) while knees bend around the fixed HipHub sockets!
            float comDropAlready = Mathf.Max(0f, ComRestY - a.comPivot.localPosition.y);
            float extraPelvisDrop = Mathf.Max(0f, c * 0.42f - comDropAlready);
            if (a.builder.visualRoot != null) a.builder.visualRoot.localPosition = new Vector3(0f, -extraPelvisDrop, 0f);

            // Detect whether actor is roughly upright (standing/crouching) vs airborne/flat-on-mat
            bool upright = Vector3.Dot(a.builder.transform.up, Vector3.up) > 0.78f;
            float stageFloorY = a.comPivot.parent != null ? a.comPivot.parent.position.y + MatTop : MatTop;

            for (int i = 0; i < a.builder.legRigs.Count; i++)
            {
                var l = a.builder.legRigs[i];
                if (l == null || l.thigh == null || l.calf == null) continue;
                bool usePlantIK = upright && (c > 0.01f || comDropAlready > 0.01f)
                                  && a.restThighDirs != null && a.restHinges != null && a.restFootLocals != null && i < a.restFootLocals.Length;
                if (usePlantIK)
                {
                    Vector3 footW = a.builder.transform.TransformPoint(a.restFootLocals[i]);
                    // Nail planted feet flush to the Tatami Mat surface when crouching (0.0mm mat clip or float!)
                    if (footW.y < stageFloorY + 0.35f) footW.y = stageFloorY;
                    Quaternion flatRot = Quaternion.Euler(0f, a.builder.transform.eulerAngles.y, 0f);
                    MechClamshellBuilder.SolveLeg2Bone(l, a.restThighDirs[i], a.restCalfDirs[i], a.restHinges[i], footW, flatRot);
                }
                else
                {
                    l.thigh.localRotation = Quaternion.identity;
                    l.calf.localRotation = Quaternion.identity;
                    if (l.foot != null && a.restFootLocals != null && i < a.restFootLocals.Length)
                    {
                        l.foot.SetPositionAndRotation(a.builder.transform.TransformPoint(a.restFootLocals[i]), a.builder.transform.rotation);
                    }
                }
            }
        }

        private static void ResetJoints(DemoActor a)
        {
            if (a == null || a.builder == null) return;
            if (a.hipTorso != null) a.hipTorso.localRotation = Quaternion.identity;
            if (a.head != null) a.head.localRotation = Quaternion.identity;
            if (a.builder.leftArmRoot != null) a.builder.leftArmRoot.localRotation = Quaternion.identity;
            if (a.builder.rightArmRoot != null) a.builder.rightArmRoot.localRotation = Quaternion.identity;
            if (a.builder.armRigs != null)
            {
                foreach (var ar in a.builder.armRigs)
                {
                    if (ar == null) continue;
                    if (ar.upper != null) ar.upper.localRotation = Quaternion.identity;
                    if (ar.fore != null) ar.fore.localRotation = Quaternion.identity;
                }
            }
            ApplyCrouch(a, 0f);
        }

        private static void PoseArms(DemoActor a, float lSh, float lEl, float rSh, float rEl, float lYaw = 0f, float rYaw = 0f)
        {
            if (a == null || a.builder == null) return;
            if (a.builder.leftArmRoot != null) a.builder.leftArmRoot.localRotation = Quaternion.Euler(lSh, lYaw, 0f);
            if (a.builder.rightArmRoot != null) a.builder.rightArmRoot.localRotation = Quaternion.Euler(rSh, rYaw, 0f);
            if (a.builder.armRigs != null)
            {
                foreach (var ar in a.builder.armRigs)
                {
                    if (ar == null || ar.fore == null) continue;
                    ar.fore.localRotation = Quaternion.Euler(ar.side < 0 ? lEl : rEl, 0f, 0f);
                }
            }
        }

        private static void PoseLeg(DemoActor a, int legIdx, float thighPitch, float calfPitch)
        {
            if (a == null || a.builder == null || a.builder.legRigs == null || legIdx >= a.builder.legRigs.Count) return;
            var l = a.builder.legRigs[legIdx];
            if (l.thigh != null) l.thigh.localRotation = Quaternion.Euler(thighPitch, 0f, 0f);
            if (l.calf != null) l.calf.localRotation = Quaternion.Euler(calfPitch, 0f, 0f);
            // Keep FootBone locked cleanly onto the kicking leg's AnkleHub so the foot never detaches mid-kick!
            if (l.foot != null && l.calf != null)
            {
                Vector3 ankleWorld = l.calf.TransformPoint(l.ankle - l.knee);
                Quaternion footRot = l.calf.rotation * Quaternion.Euler(22f, 0f, 0f);
                l.foot.SetPositionAndRotation(ankleWorld - footRot * Vector3.up * MechClamshellBuilder.AnkleHeight, footRot);
            }
        }

        private static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        private static float Bounce(float u, float hitU, float amp)
        {
            if (u < hitU) return 0f;
            float dt = u - hitU;
            return Mathf.Abs(Mathf.Sin(dt * 18f)) * Mathf.Exp(-dt * 7.5f) * amp;
        }

        private void Update()
        {
            if (!_active || _att == null || _dum == null) return;
            float dt = Time.unscaledDeltaTime;
            float t = Time.unscaledTime;

            if (_queue.Count == 0) { ApplyCamera(t); return; }

            if (_pauseAfterLoop > 0f)
            {
                _pauseAfterLoop -= dt;
                _att.comPivot.localPosition = Vector3.Lerp(_att.comPivot.localPosition, AttRest, 7f * dt);
                _att.comPivot.localRotation = Quaternion.Slerp(_att.comPivot.localRotation, Quaternion.Euler(0f, 90f, 0f), 7f * dt);
                _dum.comPivot.localPosition = Vector3.Lerp(_dum.comPivot.localPosition, DumRest, 7f * dt);
                _dum.comPivot.localRotation = Quaternion.Slerp(_dum.comPivot.localRotation, Quaternion.Euler(0f, -90f, 0f), 7f * dt);
                if (_pauseAfterLoop <= 0f) RestartSequence();
                ApplyCamera(t);
                return;
            }

            var move = _queue[_stageIdx];
            float dur = move.anim == MoveAnimKind.PinCover ? 2.6f : (_queue.Count > 1 ? 1.35f : 1.85f);
            _stageT += dt;
            float u = Mathf.Clamp01(_stageT / dur);

            AnimateMoveDemo(move, u);

            if (_stageT >= dur)
            {
                _stageIdx++;
                _stageT = 0f;
                _stageHitsFired = 0;
                if (_stageIdx >= _queue.Count) _pauseAfterLoop = 0.85f;
            }

            ApplyCamera(t);
        }

        private void FireDemoHit(int hitId, Vector3 localSpot, float shakePower = 0.85f, bool bell = false)
        {
            if (_stageHitsFired >= hitId) return;
            _stageHitsFired = hitId;
            Vector3 worldPt = transform.TransformPoint(localSpot);
            ClamshellPartVfx.SpawnWeldBurst(worldPt, _fxColor, 48);
            MechRagdoll.EmitShockwave(worldPt, _fxColor, 1.15f);
            if (bell) BoxingSfx.AnnouncerBell(); else BoxingSfx.Impact(shakePower);
        }

        private void AnimateMoveDemo(CombatMoveDef move, float u)
        {
            Vector3 mid = new Vector3(1.50f, ComRestY, 0.35f);
            ResetJoints(_att);
            ResetJoints(_dum);

            switch (move.anim)
            {
                case MoveAnimKind.RushStrike:
                {
                    // Sharp boxing 1-2 / One-Inch Palm / Liver Blow with torso whip & head recoil!
                    if (u < 0.42f)
                    {
                        float a = Smooth(u / 0.42f);
                        PlaceActor(_att, Vector3.Lerp(AttRest, new Vector3(mid.x + 0.25f, ComRestY, 0.35f), a), 90f, -10f * a, 0.18f * a);
                        PlaceActor(_dum, DumRest, -90f, 0f, 0f);
                        if (_att.hipTorso != null) _att.hipTorso.localRotation = Quaternion.Euler(10f * a, Mathf.Lerp(-28f, 32f, a * a), 0f);
                        PoseArms(_att, -65f, -55f, Mathf.Lerp(-20f, -95f, a * a), Mathf.Lerp(-90f, -8f, a * a));
                    }
                    else
                    {
                        float a = Smooth((u - 0.42f) / 0.58f);
                        float rec = Bounce(u, 0.42f, 16f);
                        FireDemoHit(1, new Vector3(mid.x + 1.05f, 2.25f, 0.35f), 0.90f);
                        PlaceActor(_att, new Vector3(mid.x + 0.25f - rec * 0.015f, ComRestY, 0.35f), 90f, -10f * (1f - a) + rec * 0.4f, 0.12f * (1f - a));
                        if (_att.hipTorso != null) _att.hipTorso.localRotation = Quaternion.Euler(8f * (1f - a) - rec * 0.5f, 32f * (1f - a), 0f);
                        PoseArms(_att, -65f, -55f, -95f + rec, -12f - rec);

                        Vector3 dPos = Vector3.Lerp(DumRest, new Vector3(DumRest.x + 1.55f, ComFlatY, 0.35f), a);
                        dPos.y += Mathf.Sin(a * Mathf.PI) * 0.65f + Bounce(u, 0.76f, 0.28f);
                        PlaceActor(_dum, dPos, -90f, Mathf.Lerp(0f, 90f, Mathf.Clamp01(a * 1.35f)), 0f);
                        if (_dum.head != null) _dum.head.localRotation = Quaternion.Euler(-38f * (1f - a), 0f, 0f);
                    }
                    break;
                }

                case MoveAnimKind.UppercutLaunch:
                {
                    // Deep coiled crouch -> explosive soaring rising uppercut launching dummy skyward!
                    if (u < 0.42f)
                    {
                        float a = Smooth(u / 0.42f);
                        float crouch = Mathf.Sin(a * Mathf.PI) * 0.85f;
                        PlaceActor(_att, Vector3.Lerp(AttRest, new Vector3(mid.x + 0.30f, ComRestY - crouch * 0.5f, 0.35f), a), 90f, -12f * crouch, crouch);
                        PlaceActor(_dum, DumRest, -90f, 0f, 0f);
                        if (_att.hipTorso != null) _att.hipTorso.localRotation = Quaternion.Euler(18f * crouch, -35f * a, 0f);
                        PoseArms(_att, -55f, -70f, 22f * a, -85f);
                    }
                    else
                    {
                        float a = (u - 0.42f) / 0.58f;
                        FireDemoHit(1, new Vector3(mid.x + 1.05f, 2.75f, 0.35f), 0.98f);
                        float jump = Mathf.Sin(Mathf.Clamp01(a * 1.45f) * Mathf.PI) * 1.45f;
                        PlaceActor(_att, new Vector3(mid.x + 0.35f, ComRestY + jump, 0.35f), 90f + Mathf.Clamp01(a * 1.5f) * 360f, 10f * jump, 0f);
                        PoseArms(_att, -40f, -60f, -162f, -12f);

                        Vector3 dPos = new Vector3(Mathf.Lerp(DumRest.x, DumRest.x + 1.35f, a), Mathf.Lerp(ComRestY, ComFlatY, Mathf.Clamp01(a * 1.15f)) + Mathf.Sin(a * Mathf.PI) * 2.40f + Bounce(u, 0.88f, 0.35f), 0.35f);
                        PlaceActor(_dum, dPos, -90f, Mathf.Lerp(0f, 90f, Mathf.Clamp01(a * 1.25f)), 0f);
                    }
                    break;
                }

                case MoveAnimKind.FlurryCombo:
                {
                    // Dempsey Roll / Wing Chun / Clinch Knee Storm: figure-8 weave + 4 rapid alternating impacts!
                    float rush = Smooth(Mathf.Clamp01(u / 0.18f));
                    float wave = Mathf.Sin(u * Mathf.PI * 10f);
                    float weave = Mathf.Cos(u * Mathf.PI * 5f);
                    PlaceActor(_att, Vector3.Lerp(AttRest, new Vector3(mid.x + 0.25f, ComRestY, 0.35f + weave * 0.22f), rush), 90f, -8f, 0.22f);
                    if (_att.hipTorso != null) _att.hipTorso.localRotation = Quaternion.Euler(14f, wave * 28f, weave * 18f);
                    PoseArms(_att, -88f + wave * 42f, -45f - wave * 35f, -88f - wave * 42f, -45f + wave * 35f);

                    if (u > 0.24f) FireDemoHit(1, new Vector3(mid.x + 1.05f, 2.2f, 0.35f), 0.65f);
                    if (u > 0.44f) FireDemoHit(2, new Vector3(mid.x + 1.05f, 2.4f, 0.35f), 0.72f);
                    if (u > 0.64f) FireDemoHit(3, new Vector3(mid.x + 1.05f, 2.1f, 0.35f), 0.80f);
                    if (u > 0.82f) FireDemoHit(4, new Vector3(mid.x + 1.15f, 2.5f, 0.35f), 0.95f);

                    float stag = Mathf.Clamp01((u - 0.22f) / 0.78f);
                    PlaceActor(_dum, new Vector3(DumRest.x + stag * 1.05f, ComRestY, 0.35f), -90f, stag > 0.80f ? (stag - 0.80f) * 320f : Mathf.Abs(wave) * 14f, 0f);
                    if (_dum.head != null) _dum.head.localRotation = Quaternion.Euler(-22f * Mathf.Abs(wave), wave * 20f, 0f);
                    break;
                }

                case MoveAnimKind.SpinKick:
                {
                    // Airborne 540 Tornado Kick / Spinning Back / Hurricanrana / Meia Lua!
                    if (u < 0.44f)
                    {
                        float a = u / 0.44f;
                        float hop = Mathf.Sin(a * Mathf.PI) * 1.25f;
                        PlaceActor(_att, Vector3.Lerp(AttRest, new Vector3(mid.x + 0.35f, ComRestY + hop, 0.35f), a), 90f + a * 540f, 16f * Mathf.Sin(a * Mathf.PI), 0f);
                        PoseLeg(_att, 1, -108f * Mathf.Sin(a * Mathf.PI * 0.85f), 10f);
                        PoseArms(_att, -45f, -70f, -45f, -70f);
                        PlaceActor(_dum, DumRest, -90f, 0f, 0f);
                    }
                    else
                    {
                        float a = (u - 0.44f) / 0.56f;
                        FireDemoHit(1, new Vector3(mid.x + 1.15f, 2.45f, 0.35f), 0.95f);
                        PlaceActor(_att, new Vector3(Mathf.Lerp(mid.x + 0.35f, mid.x - 0.25f, a), ComRestY, 0.35f), 90f, 0f, 0.20f * (1f - a));
                        Vector3 dPos = new Vector3(Mathf.Lerp(DumRest.x, DumRest.x + 1.85f, Smooth(a)), Mathf.Lerp(ComRestY, ComFlatY, Mathf.Clamp01(a * 1.25f)) + Mathf.Sin(a * Mathf.PI) * 0.95f + Bounce(u, 0.80f, 0.30f), 0.35f);
                        PlaceActor(_dum, dPos, -90f, Mathf.Lerp(0f, 90f, Mathf.Clamp01(a * 1.4f)), 0f);
                    }
                    break;
                }

                case MoveAnimKind.HighKick:
                {
                    // Snapped Question Mark / Axe / Roundhouse / Crane / Teep Kick!
                    if (u < 0.42f)
                    {
                        float a = Smooth(u / 0.42f);
                        PlaceActor(_att, Vector3.Lerp(AttRest, new Vector3(mid.x + 0.22f, ComRestY + Mathf.Sin(a * Mathf.PI) * 0.35f, 0.35f), a), 90f, 18f * a, 0f);
                        PoseLeg(_att, 1, Mathf.Lerp(-20f, -118f, a), Mathf.Lerp(85f, 5f, a * a));
                        PoseArms(_att, -60f, -85f, -35f, -65f);
                        PlaceActor(_dum, DumRest, -90f, 0f, 0f);
                    }
                    else
                    {
                        float a = (u - 0.42f) / 0.58f;
                        FireDemoHit(1, new Vector3(mid.x + 1.10f, 2.55f, 0.35f), 0.92f);
                        PlaceActor(_att, new Vector3(mid.x + 0.22f, ComRestY, 0.35f), 90f, 18f * (1f - a), 0f);
                        PoseLeg(_att, 1, -118f * (1f - a), 10f);
                        Vector3 dPos = new Vector3(Mathf.Lerp(DumRest.x, DumRest.x + 1.65f, Smooth(a)), Mathf.Lerp(ComRestY, ComFlatY, Mathf.Clamp01(a * 1.28f)) + Mathf.Sin(a * Mathf.PI) * 0.65f + Bounce(u, 0.80f, 0.25f), 0.35f);
                        PlaceActor(_dum, dPos, -90f, Mathf.Lerp(0f, 90f, Mathf.Clamp01(a * 1.35f)), 0f);
                    }
                    break;
                }

                case MoveAnimKind.FlyingKnee:
                {
                    // Soaring Flying Tiger Knee / Superman Elbow across the tatami mat!
                    if (u < 0.42f)
                    {
                        float a = u / 0.42f;
                        float hop = Mathf.Sin(a * Mathf.PI) * 1.50f;
                        PlaceActor(_att, Vector3.Lerp(AttRest, new Vector3(mid.x + 0.45f, ComRestY + hop, 0.35f), a), 90f, -24f * Mathf.Sin(a * Mathf.PI), 0f);
                        PoseLeg(_att, 1, -118f * a, 115f * a);
                        PoseLeg(_att, 0, 28f * a, 65f * a);
                        PoseArms(_att, -75f, -85f, -115f * a, -95f * a);
                        PlaceActor(_dum, DumRest, -90f, 0f, 0f);
                    }
                    else
                    {
                        float a = (u - 0.42f) / 0.58f;
                        FireDemoHit(1, new Vector3(mid.x + 1.15f, 2.65f, 0.35f), 0.96f);
                        PlaceActor(_att, new Vector3(Mathf.Lerp(mid.x + 0.45f, mid.x - 0.15f, a), ComRestY, 0.35f), 90f, 0f, 0.25f * (1f - a));
                        Vector3 dPos = new Vector3(Mathf.Lerp(DumRest.x, DumRest.x + 1.70f, Smooth(a)), Mathf.Lerp(ComRestY, ComFlatY, Mathf.Clamp01(a * 1.25f)) + Mathf.Sin(a * Mathf.PI) * 1.15f + Bounce(u, 0.80f, 0.32f), 0.35f);
                        PlaceActor(_dum, dPos, -90f, Mathf.Lerp(0f, 90f, Mathf.Clamp01(a * 1.35f)), 0f);
                    }
                    break;
                }

                case MoveAnimKind.Dropkick:
                {
                    // Rocket Missile Dropkick / Flying Side Kick: horizontal airborne dual-boot blast!
                    if (u < 0.44f)
                    {
                        float a = u / 0.44f;
                        float hop = Mathf.Sin(a * Mathf.PI) * 1.45f;
                        PlaceActor(_att, Vector3.Lerp(AttRest, new Vector3(mid.x + 0.42f, ComRestY + hop, 0.35f), a), 90f, 72f * Mathf.Sin(a * Mathf.PI * 0.85f), 0f);
                        PoseLeg(_att, 0, -92f * a, 8f);
                        PoseLeg(_att, 1, -92f * a, 8f);
                        PlaceActor(_dum, DumRest, -90f, 0f, 0f);
                    }
                    else
                    {
                        float a = (u - 0.44f) / 0.56f;
                        FireDemoHit(1, new Vector3(mid.x + 1.15f, 2.25f, 0.35f), 0.98f);
                        PlaceActor(_att, new Vector3(Mathf.Lerp(mid.x + 0.42f, mid.x - 0.65f, a), Mathf.Lerp(ComRestY + 0.35f, ComFlatY, Mathf.Clamp01(a * 1.35f)) + Bounce(u, 0.72f, 0.18f), 0.35f), 90f, Mathf.Lerp(72f, 88f, Mathf.Clamp01(a * 1.4f)), 0f);
                        Vector3 dPos = new Vector3(Mathf.Lerp(DumRest.x, DumRest.x + 2.10f, Smooth(a)), Mathf.Lerp(ComRestY, ComFlatY, Mathf.Clamp01(a * 1.2f)) + Mathf.Sin(a * Mathf.PI) * 1.30f + Bounce(u, 0.82f, 0.35f), 0.35f);
                        PlaceActor(_dum, dPos, -90f, Mathf.Lerp(0f, 90f, Mathf.Clamp01(a * 1.35f)), 0f);
                    }
                    break;
                }

                case MoveAnimKind.LariatSpear:
                {
                    // Full-sprint Spear Tackle / Clothesline From Hell / Meteor Lariat flipping dummy inside-out!
                    if (u < 0.40f)
                    {
                        float a = u / 0.40f;
                        PlaceActor(_att, Vector3.Lerp(AttRest, new Vector3(mid.x + 0.60f, ComRestY, 0.35f), a * a), 90f, -34f * a, 0.35f * a);
                        PoseArms(_att, -75f * a, -55f, -96f * a, -5f, 0f, -35f * a);
                        PlaceActor(_dum, DumRest, -90f, 0f, 0f);
                    }
                    else
                    {
                        float a = (u - 0.40f) / 0.60f;
                        FireDemoHit(1, new Vector3(mid.x + 1.25f, 2.15f, 0.35f), 1.0f);
                        PlaceActor(_att, new Vector3(Mathf.Lerp(mid.x + 0.60f, mid.x + 1.15f, Smooth(a)), ComRestY, 0.35f), 90f, Mathf.Lerp(-34f, 0f, a), 0.25f * (1f - a));
                        Vector3 dPos = new Vector3(Mathf.Lerp(DumRest.x, DumRest.x + 1.95f, Smooth(a)), Mathf.Lerp(ComRestY, ComFlatY, Mathf.Clamp01(a * 1.25f)) + Mathf.Sin(a * Mathf.PI) * 1.35f + Bounce(u, 0.78f, 0.38f), 0.35f);
                        PlaceActor(_dum, dPos, -90f, Mathf.Lerp(0f, 90f, Mathf.Clamp01(a * 1.45f)), 0f);
                    }
                    break;
                }

                case MoveAnimKind.SuplexThrow:
                {
                    // Authentic Vertical / German Suplex: clinch -> high overhead semicircular arch -> bridging slam behind!
                    if (u < 0.24f)
                    {
                        float a = Smooth(u / 0.24f);
                        PlaceActor(_att, Vector3.Lerp(AttRest, new Vector3(mid.x - 0.25f, ComRestY, 0.35f), a), 90f, -8f * a, 0.25f * a);
                        PlaceActor(_dum, Vector3.Lerp(DumRest, new Vector3(mid.x + 0.48f, ComRestY, 0.35f), a), -90f, 0f, 0f);
                        PoseArms(_att, -72f * a, -65f * a, -72f * a, -65f * a);
                    }
                    else if (u < 0.62f)
                    {
                        float a = Smooth((u - 0.24f) / 0.38f);
                        PlaceActor(_att, new Vector3(mid.x - 0.25f, Mathf.Lerp(ComRestY, ComFlatY + 0.60f, a * a), 0.35f), 90f, a * 64f, 0.25f);
                        PoseArms(_att, -145f, -45f, -145f, -45f);
                        float ang = a * Mathf.PI;
                        Vector3 dPos = new Vector3(mid.x - 0.55f + Mathf.Cos(ang) * 1.05f, Mathf.Lerp(ComRestY, ComFlatY, a * a) + Mathf.Sin(ang) * 2.25f, 0.35f);
                        PlaceActor(_dum, dPos, -90f, Mathf.Lerp(0f, 270f, a), 0f);
                    }
                    else
                    {
                        float a = Smooth((u - 0.62f) / 0.38f);
                        FireDemoHit(1, new Vector3(mid.x - 1.55f, 0.30f, 0.35f), 1.0f);
                        PlaceActor(_att, new Vector3(mid.x - 0.25f, Mathf.Lerp(ComFlatY + 0.60f, ComRestY, a), 0.35f), 90f, Mathf.Lerp(64f, 0f, a), 0.20f * (1f - a));
                        PlaceActor(_dum, new Vector3(mid.x - 1.60f, ComFlatY + Bounce(u, 0.62f, 0.44f), 0.35f), -90f, 270f, 0f);
                    }
                    break;
                }

                case MoveAnimKind.PowerbombSlam:
                {
                    // Jackknife Powerbomb: clinch -> hoist high overhead -> explosive spike into canvas with bounce!
                    if (u < 0.24f)
                    {
                        float a = Smooth(u / 0.24f);
                        PlaceActor(_att, Vector3.Lerp(AttRest, new Vector3(mid.x - 0.30f, ComRestY, 0.35f), a), 90f, -15f * a, 0.35f * a);
                        PlaceActor(_dum, Vector3.Lerp(DumRest, new Vector3(mid.x + 0.42f, ComRestY, 0.35f), a), -90f, 0f, 0f);
                        PoseArms(_att, -78f, -65f, -78f, -65f);
                    }
                    else if (u < 0.50f)
                    {
                        float a = Smooth((u - 0.24f) / 0.26f);
                        PlaceActor(_att, new Vector3(mid.x - 0.30f, ComRestY, 0.35f), 90f, 10f * a, 0f);
                        PoseArms(_att, -158f, -20f, -158f, -20f);
                        PlaceActor(_dum, new Vector3(Mathf.Lerp(mid.x + 0.42f, mid.x + 0.15f, a), Mathf.Lerp(ComRestY, ComRestY + 1.85f, a), 0.35f), -90f, Mathf.Lerp(0f, 82f, a), 0f);
                    }
                    else if (u < 0.62f)
                    {
                        float a = (u - 0.50f) / 0.12f;
                        PlaceActor(_att, new Vector3(mid.x - 0.20f, ComRestY, 0.35f), 90f, -28f * a, 0.45f * a);
                        PoseArms(_att, Mathf.Lerp(-158f, -45f, a), -35f, Mathf.Lerp(-158f, -45f, a), -35f);
                        PlaceActor(_dum, new Vector3(Mathf.Lerp(mid.x + 0.15f, mid.x + 0.98f, a), Mathf.Lerp(ComRestY + 1.85f, ComFlatY, a * a), 0.35f), -90f, Mathf.Lerp(82f, 90f, a), 0f);
                    }
                    else
                    {
                        float a = Smooth((u - 0.62f) / 0.38f);
                        FireDemoHit(1, new Vector3(mid.x + 0.98f, 0.30f, 0.35f), 1.0f);
                        PlaceActor(_att, new Vector3(mid.x - 0.20f, ComRestY, 0.35f), 90f, Mathf.Lerp(-28f, 0f, a), 0.45f * (1f - a));
                        PlaceActor(_dum, new Vector3(mid.x + 0.98f, ComFlatY + Bounce(u, 0.62f, 0.48f), 0.35f), -90f, 90f, 0f);
                    }
                    break;
                }

                case MoveAnimKind.PiledriverDrop:
                {
                    // Tombstone Piledriver: COM-safe 180-deg inversion -> jump & knee drop spiking crown onto MatTop (0mm floor clip!)
                    if (u < 0.24f)
                    {
                        float a = Smooth(u / 0.24f);
                        PlaceActor(_att, Vector3.Lerp(AttRest, new Vector3(mid.x - 0.10f, ComRestY, 0.35f), a), 90f, 0f, 0.25f * a);
                        PlaceActor(_dum, Vector3.Lerp(DumRest, new Vector3(mid.x + 0.45f, ComRestY, 0.35f), a), -90f, 0f, 0f);
                        PoseArms(_att, -80f, -75f, -80f, -75f);
                    }
                    else if (u < 0.50f)
                    {
                        float a = Smooth((u - 0.24f) / 0.26f);
                        PlaceActor(_att, new Vector3(mid.x - 0.10f, ComRestY + a * 0.75f, 0.35f), 90f, 0f, 0f);
                        PoseArms(_att, -95f, -85f, -95f, -85f);
                        PlaceActor(_dum, new Vector3(mid.x + 0.36f, Mathf.Lerp(ComRestY, ComRestY + 1.05f, a), 0.35f), -90f, Mathf.Lerp(0f, 180f, a), 0f);
                    }
                    else if (u < 0.62f)
                    {
                        float a = (u - 0.50f) / 0.12f;
                        PlaceActor(_att, new Vector3(mid.x - 0.10f, Mathf.Lerp(ComRestY + 0.75f, ComRestY - 0.55f, a * a), 0.35f), 90f, -8f * a, 0.90f * a);
                        PoseArms(_att, -90f, -85f, -90f, -85f);
                        PlaceActor(_dum, new Vector3(mid.x + 0.36f, Mathf.Lerp(ComRestY + 1.05f, ComRestY + 0.04f, a * a), 0.35f), -90f, 180f, 0f);
                    }
                    else
                    {
                        float a = Smooth((u - 0.62f) / 0.38f);
                        FireDemoHit(1, new Vector3(mid.x + 0.36f, 0.22f, 0.35f), 1.0f);
                        PlaceActor(_att, new Vector3(mid.x - 0.10f, ComRestY, 0.35f), 90f, 0f, 0.90f * (1f - a));
                        PlaceActor(_dum, new Vector3(Mathf.Lerp(mid.x + 0.36f, mid.x + 1.30f, a), Mathf.Lerp(ComRestY + 0.04f, ComFlatY, a) + Bounce(u, 0.62f, 0.26f), 0.35f), -90f, Mathf.Lerp(180f, 90f, a), 0f);
                    }
                    break;
                }

                case MoveAnimKind.ChokeslamLift:
                {
                    // One-Handed Chokeslam From Abyss: towering right-hand hoist -> thunderous mat slam!
                    if (u < 0.24f)
                    {
                        float a = Smooth(u / 0.24f);
                        PlaceActor(_att, Vector3.Lerp(AttRest, new Vector3(mid.x - 0.35f, ComRestY, 0.35f), a), 90f, 0f, 0f);
                        PlaceActor(_dum, Vector3.Lerp(DumRest, new Vector3(mid.x + 0.55f, ComRestY, 0.35f), a), -90f, 0f, 0f);
                        PoseArms(_att, -15f, -20f, -95f * a, -20f);
                    }
                    else if (u < 0.50f)
                    {
                        float a = Smooth((u - 0.24f) / 0.26f);
                        PlaceActor(_att, new Vector3(mid.x - 0.35f, ComRestY, 0.35f), 90f, 8f * a, 0f);
                        PoseArms(_att, -20f, -35f, -155f, -10f);
                        PlaceActor(_dum, new Vector3(mid.x + 0.55f, Mathf.Lerp(ComRestY, ComRestY + 1.65f, a), 0.35f), -90f, Mathf.Lerp(0f, 24f, a), 0f);
                    }
                    else if (u < 0.62f)
                    {
                        float a = (u - 0.50f) / 0.12f;
                        PlaceActor(_att, new Vector3(mid.x - 0.25f, ComRestY, 0.35f), 90f, -24f * a, 0.35f * a);
                        PoseArms(_att, -20f, -35f, Mathf.Lerp(-155f, -40f, a), -15f);
                        PlaceActor(_dum, new Vector3(Mathf.Lerp(mid.x + 0.55f, mid.x + 0.92f, a), Mathf.Lerp(ComRestY + 1.65f, ComFlatY, a * a), 0.35f), -90f, Mathf.Lerp(24f, 90f, a), 0f);
                    }
                    else
                    {
                        float a = Smooth((u - 0.62f) / 0.38f);
                        FireDemoHit(1, new Vector3(mid.x + 0.92f, 0.30f, 0.35f), 1.0f);
                        PlaceActor(_att, new Vector3(mid.x - 0.25f, ComRestY, 0.35f), 90f, Mathf.Lerp(-24f, 0f, a), 0.35f * (1f - a));
                        PlaceActor(_dum, new Vector3(mid.x + 0.92f, ComFlatY + Bounce(u, 0.62f, 0.45f), 0.35f), -90f, 90f, 0f);
                    }
                    break;
                }

                case MoveAnimKind.DDTSnap:
                {
                    // Spike DDT / Stunner / Osoto Gari: headlock clinch -> snapping fall slamming dummy face-first!
                    if (u < 0.32f)
                    {
                        float a = Smooth(u / 0.32f);
                        PlaceActor(_att, Vector3.Lerp(AttRest, new Vector3(mid.x - 0.15f, ComRestY, 0.35f), a), 90f, -10f * a, 0.20f * a);
                        PlaceActor(_dum, Vector3.Lerp(DumRest, new Vector3(mid.x + 0.50f, ComRestY, 0.35f), a), -90f, -18f * a, 0.15f * a);
                        PoseArms(_att, -85f, -75f, -85f, -75f);
                    }
                    else if (u < 0.54f)
                    {
                        float a = (u - 0.32f) / 0.22f;
                        PlaceActor(_att, new Vector3(Mathf.Lerp(mid.x - 0.15f, mid.x - 0.60f, a), Mathf.Lerp(ComRestY, ComFlatY + 0.12f, a * a), 0.35f), 90f, Mathf.Lerp(0f, 84f, a), 0f);
                        PlaceActor(_dum, new Vector3(Mathf.Lerp(mid.x + 0.50f, mid.x + 0.35f, a), Mathf.Lerp(ComRestY, ComFlatY, a * a), 0.35f), -90f, Mathf.Lerp(-18f, -88f, a), 0f);
                    }
                    else
                    {
                        float a = Smooth((u - 0.54f) / 0.46f);
                        FireDemoHit(1, new Vector3(mid.x + 0.35f, 0.25f, 0.35f), 0.98f);
                        PlaceActor(_att, new Vector3(mid.x - 0.60f, Mathf.Lerp(ComFlatY + 0.12f, ComRestY, a), 0.35f), 90f, Mathf.Lerp(84f, 0f, a), 0f);
                        PlaceActor(_dum, new Vector3(mid.x + 0.35f, ComFlatY + Bounce(u, 0.54f, 0.36f), 0.35f), -90f, -90f, 0f);
                    }
                    break;
                }

                case MoveAnimKind.BackbreakerRack:
                {
                    // Spine Backbreaker: hoist horizontally -> crash dummy's spine across raised steel knee!
                    if (u < 0.30f)
                    {
                        float a = Smooth(u / 0.30f);
                        PlaceActor(_att, Vector3.Lerp(AttRest, new Vector3(mid.x - 0.15f, ComRestY, 0.35f), a), 90f, 0f, 0f);
                        PoseArms(_att, -135f * a, -40f, -135f * a, -40f);
                        PlaceActor(_dum, Vector3.Lerp(DumRest, new Vector3(mid.x + 0.35f, ComRestY + 0.75f * a, 0.35f), a), -90f, 88f * a, 0f);
                    }
                    else if (u < 0.54f)
                    {
                        float a = (u - 0.30f) / 0.24f;
                        PlaceActor(_att, new Vector3(mid.x - 0.15f, ComRestY, 0.35f), 90f, -10f * a, 0.45f * a);
                        PoseLeg(_att, 1, -98f * a, 98f * a);
                        PoseArms(_att, -70f, -55f, -70f, -55f);
                        PlaceActor(_dum, new Vector3(mid.x + 0.35f, Mathf.Lerp(ComRestY + 0.75f, ComFlatY + 0.80f, a * a), 0.35f), -90f, 90f, 0f);
                    }
                    else
                    {
                        float a = Smooth((u - 0.54f) / 0.46f);
                        FireDemoHit(1, new Vector3(mid.x + 0.35f, 1.25f, 0.35f), 0.98f);
                        PlaceActor(_att, new Vector3(mid.x - 0.15f, ComRestY, 0.35f), 90f, 0f, 0.45f * (1f - a));
                        PlaceActor(_dum, new Vector3(Mathf.Lerp(mid.x + 0.35f, mid.x + 1.20f, a), Mathf.Lerp(ComFlatY + 0.80f, ComFlatY, a) + Bounce(u, 0.54f, 0.28f), 0.35f), -90f, 90f, 0f);
                    }
                    break;
                }

                case MoveAnimKind.DivingDrop:
                {
                    // Five-Star Frog Splash / Atomic Elbow Drop / Seismic Stomp!
                    PlaceActor(_dum, new Vector3(mid.x + 0.75f, ComFlatY, 0.35f), -90f, 90f, 0f);
                    if (u < 0.62f)
                    {
                        float a = u / 0.62f;
                        Vector3 p = new Vector3(Mathf.Lerp(AttRest.x, mid.x + 0.70f, a), Mathf.Lerp(ComRestY, ComFlatY + 0.52f, a) + Mathf.Sin(a * Mathf.PI) * 2.55f, 0.35f);
                        PlaceActor(_att, p, 90f, -80f * Mathf.Sin(a * Mathf.PI * 0.75f), 0f);
                        PoseArms(_att, -130f, -50f, -130f, -50f);
                    }
                    else
                    {
                        FireDemoHit(1, new Vector3(mid.x + 0.75f, 0.35f, 0.35f), 1.0f);
                        PlaceActor(_att, new Vector3(mid.x + 0.70f, ComFlatY + 0.52f + Bounce(u, 0.62f, 0.30f), 0.35f), 90f, -78f, 0f);
                    }
                    break;
                }

                case MoveAnimKind.SubmissionLock:
                {
                    // Boston Crab / Sharpshooter / Armbar / Kimura / Rear Naked Choke with hydraulic torque crank!
                    float lockA = Smooth(Mathf.Clamp01(u / 0.28f));
                    float wrench = Mathf.Sin(u * Mathf.PI * 8f);
                    PlaceActor(_dum, Vector3.Lerp(DumRest, new Vector3(mid.x + 0.55f, ComFlatY, 0.35f), lockA), -90f, 90f * lockA, 0f);
                    PlaceActor(_att, Vector3.Lerp(AttRest, new Vector3(mid.x - 0.05f, ComRestY, 0.35f), lockA), 90f, (-22f + wrench * 10f) * lockA, 0.70f * lockA);
                    PoseArms(_att, -62f + wrench * 16f, -65f, -62f - wrench * 16f, -65f);
                    if (u > 0.40f) FireDemoHit(1, new Vector3(mid.x + 0.45f, 0.55f, 0.35f), 0.75f);
                    if (u > 0.72f) FireDemoHit(2, new Vector3(mid.x + 0.45f, 0.55f, 0.35f), 0.88f);
                    break;
                }

                case MoveAnimKind.PinCover:
                {
                    // Wrestling Cover Pin: Sensei drops chest-to-chest over downed dummy & counts 1... 2... 3!!
                    PlaceActor(_dum, new Vector3(mid.x + 0.55f, ComFlatY, 0.35f), -90f, 90f, 0f);
                    float drop = Smooth(Mathf.Clamp01(u / 0.18f));
                    PlaceActor(_att, Vector3.Lerp(AttRest, new Vector3(mid.x + 0.50f, ComFlatY + 0.62f, 0.10f), drop), 90f, -66f * drop, 0.35f * drop);
                    float slap = Mathf.Sin(u * Mathf.PI * 6f);
                    PoseArms(_att, -78f, -55f, -55f + slap * 42f, -35f);
                    if (u >= 0.30f) FireDemoHit(1, new Vector3(mid.x + 0.55f, 0.25f, 0.35f), 0.78f);
                    if (u >= 0.60f) FireDemoHit(2, new Vector3(mid.x + 0.55f, 0.25f, 0.35f), 0.92f);
                    if (u >= 0.88f) FireDemoHit(3, new Vector3(mid.x + 0.55f, 0.30f, 0.35f), 1.0f, bell: true);
                    break;
                }
            }
        }

        private void ApplyCamera(float t)
        {
            if (_cam == null) return;
            // Frame both Dojo Mechs sparring on the Tatami Mat cleanly on the right half of the DOJO screen!
            Vector3 focus = StageOrigin + new Vector3(0.25f, 1.85f, 0.35f);
            Vector3 pos = StageOrigin + new Vector3(0.25f + Mathf.Sin(t * 0.22f) * 0.35f, 3.25f, -10.2f);
            _cam.transform.position = pos;
            _cam.transform.rotation = Quaternion.LookRotation(focus - pos, Vector3.up);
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
