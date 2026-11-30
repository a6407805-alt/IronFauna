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
    /// and TWO live 3D Mechs (Your Mech vs. Sparring Dummy) that perform real-time animated demonstrations
    /// of every Wrestling, Boxing, Muay Thai, Karate/TKD, Judo/BJJ, Street, Pin-Down, and Custom 3-Stage Special!
    /// </summary>
    public sealed class DojoStage : MonoBehaviour
    {
        public static readonly Vector3 StageOrigin = new Vector3(0f, 0f, -2800f);

        private Transform _attRoot;
        private Transform _dumRoot;
        private MechClamshellBuilder _attMech;
        private MechClamshellBuilder _dumMech;
        private Camera _cam;
        private bool _active;

        private readonly List<CombatMoveDef> _queue = new List<CombatMoveDef>();
        private Color _fxColor = IronFaunaPalette.HazardYellow;
        private int _stageIdx;
        private float _stageT;
        private int _stageHitsFired;
        private float _pauseAfterLoop;

        // Base resting facing positions on the Tatami Mat (shifted slightly right so left panel stays clear!)
        private static readonly Vector3 AttRest = new Vector3(0.05f, 0.08f, 0.35f);
        private static readonly Vector3 DumRest = new Vector3(2.85f, 0.08f, 0.35f);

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

            // Tatami Mat deck centered around (1.45, 0, 0.35)
            Box(transform, "TatamiBorder", new Vector3(1.45f, 0.03f, 0.35f), new Vector3(8.6f, 0.06f, 6.8f), IronFaunaPalette.CrimsonFront);
            var mat = Box(transform, "TatamiMat", new Vector3(1.45f, 0.055f, 0.35f), new Vector3(8.0f, 0.05f, 6.2f), IronFaunaPalette.DesertFront);
            mat.GetComponent<MeshRenderer>().sharedMaterial = IronFaunaMaterials.GetTerrain(IronFaunaPalette.DesertFront);
            // Center dojo emblem circle
            ClamshellParts.Spawn(transform, "DojoRingEmblem", ClamshellMeshFactory.Prism(1.65f, 0.015f, 24),
                new Vector3(1.45f, 0.085f, 0.35f), Quaternion.identity, IronFaunaPalette.MaroonRear, false, true);

            // 2. Back Shoji Screen Wall, Timber Pillars & Hanging Crimson/Gold Dojo Banners
            Box(transform, "DojoBackWall", new Vector3(1.45f, 4.2f, 4.4f), new Vector3(20f, 8.4f, 0.5f), IronFaunaPalette.DarkIron);
            // Warm backlit shoji panels
            for (int i = -2; i <= 2; i++)
            {
                float sx = 1.45f + i * 2.4f;
                Box(transform, "ShojiPanel_" + i, new Vector3(sx, 3.0f, 4.08f), new Vector3(1.95f, 4.4f, 0.08f), IronFaunaPalette.PitSpot, true);
                Box(transform, "ShojiPillar_" + i, new Vector3(sx + 1.2f, 3.6f, 3.95f), new Vector3(0.28f, 7.2f, 0.35f), IronFaunaPalette.SteelBlack);
                for (int r = 0; r < 4; r++)
                    Box(transform, $"ShojiBar_{i}_{r}", new Vector3(sx, 1.4f + r * 1.05f, 4.00f), new Vector3(2.05f, 0.07f, 0.08f), IronFaunaPalette.SteelBlack);
            }
            // Hanging crimson/gold martial arts banners
            for (int b = -1; b <= 1; b += 2)
            {
                float bx = 1.45f + b * 3.4f;
                Box(transform, "BannerPole_" + b, new Vector3(bx, 5.2f, 3.7f), new Vector3(1.25f, 0.10f, 0.10f), IronFaunaPalette.GoldTrim);
                Box(transform, "BannerCloth_" + b, new Vector3(bx, 3.75f, 3.72f), new Vector3(1.05f, 2.75f, 0.04f), IronFaunaPalette.CrimsonFront);
                Box(transform, "BannerTrim_" + b, new Vector3(bx, 3.75f, 3.69f), new Vector3(0.28f, 1.85f, 0.02f), IronFaunaPalette.GoldTrim, true);
            }
            // Top horizontal beam
            Box(transform, "TopBeam", new Vector3(1.45f, 5.8f, 3.85f), new Vector3(18f, 0.42f, 0.55f), IronFaunaPalette.SteelBlack);

            // 3. Sensei Demo Mech (Your Mech!) + Sparring Dummy Mech facing each other on the Tatami Mat
            _attRoot = new GameObject("DojoSenseiMech").transform;
            _attRoot.SetParent(transform, false);
            _attRoot.localPosition = AttRest;
            _attRoot.localRotation = Quaternion.Euler(0f, 90f, 0f);
            _attMech = _attRoot.gameObject.AddComponent<MechClamshellBuilder>();
            _attMech.buildOnStart = false;
            _attMech.showcasePose = false;
            _attMech.ApplyLoadout(MechLoadout.Default());
            _attMech.RebuildMech();

            _dumRoot = new GameObject("DojoSparringDummy").transform;
            _dumRoot.SetParent(transform, false);
            _dumRoot.localPosition = DumRest;
            _dumRoot.localRotation = Quaternion.Euler(0f, -90f, 0f);
            _dumMech = _dumRoot.gameObject.AddComponent<MechClamshellBuilder>();
            _dumMech.buildOnStart = false;
            _dumMech.showcasePose = false;
            var dummyLoadout = MechLoadout.Default();
            dummyLoadout.paintScheme = 3; // Night Ops sparring dummy
            for (int i = 0; i < MechLoadout.SlotCount; i++) dummyLoadout.Set((ClamshellSlot)i, ClamshellSetArchetype.Set01_Ironclad);
            _dumMech.ApplyLoadout(dummyLoadout);
            _dumMech.RebuildMech();

            // 4. Warm Traditional Dojo Lantern Lighting
            var key = new GameObject("DojoLanternSpot").AddComponent<Light>();
            key.transform.SetParent(transform, false);
            key.transform.localPosition = new Vector3(1.45f, 7.6f, -3.5f);
            key.transform.localRotation = Quaternion.LookRotation((new Vector3(1.45f, 1.6f, 0.35f) - key.transform.localPosition).normalized, Vector3.up);
            key.type = LightType.Spot;
            key.color = IronFaunaPalette.PitSpot;
            key.spotAngle = 62f;
            key.range = 24f;
            key.intensity = 58f;
            key.shadows = LightShadows.Soft;

            var backWarm = new GameObject("DojoShojiGlow").AddComponent<Light>();
            backWarm.transform.SetParent(transform, false);
            backWarm.transform.localPosition = new Vector3(1.45f, 3.0f, 2.8f);
            backWarm.type = LightType.Point;
            backWarm.color = IronFaunaPalette.PitAmberLamp;
            backWarm.range = 16f;
            backWarm.intensity = 14f;
        }

        public void SyncAttackerLoadout(MechLoadout loadout)
        {
            if (_attMech == null || loadout == null) return;
            var copy = loadout.Clone();
            copy.legPose = LegPosePreset.Pose1_HumanLeg;
            _attMech.ApplyLoadout(copy);
            _attMech.RebuildMech();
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
            if (_queue.Count == 0) PlayDemo(CombatMoveCatalog.AllMoves[1]); // Default to Suplex demo!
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

        public void PlayCustomDemo(CustomSpecialMove custom)
        {
            _queue.Clear();
            if (custom != null)
            {
                _queue.Add(CombatMoveCatalog.Find(custom.openerId) ?? CombatMoveCatalog.AllMoves[1]);
                _queue.Add(CombatMoveCatalog.Find(custom.linkId) ?? CombatMoveCatalog.AllMoves[2]);
                _queue.Add(CombatMoveCatalog.Find(custom.finisherId) ?? CombatMoveCatalog.AllMoves[13]);
                _fxColor = CombatMoveCatalog.VfxColor(custom.vfxStyle);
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
            if (_attRoot != null) { _attRoot.localPosition = AttRest; _attRoot.localRotation = Quaternion.Euler(0f, 90f, 0f); }
            if (_dumRoot != null) { _dumRoot.localPosition = DumRest; _dumRoot.localRotation = Quaternion.Euler(0f, -90f, 0f); }
            ResetJoints(_attMech);
            ResetJoints(_dumMech);
        }

        private static void ResetJoints(MechClamshellBuilder m)
        {
            if (m == null) return;
            if (m.bodyRoot != null) m.bodyRoot.localRotation = Quaternion.identity;
            if (m.headRoot != null) m.headRoot.localRotation = Quaternion.identity;
            if (m.leftArmRoot != null) m.leftArmRoot.localRotation = Quaternion.identity;
            if (m.rightArmRoot != null) m.rightArmRoot.localRotation = Quaternion.identity;
            if (m.legRigs != null)
            {
                foreach (var l in m.legRigs)
                {
                    if (l == null) continue;
                    if (l.thigh != null) l.thigh.localRotation = Quaternion.identity;
                    if (l.calf != null) l.calf.localRotation = Quaternion.identity;
                }
            }
        }

        private void Update()
        {
            if (!_active || _attRoot == null || _dumRoot == null) return;
            float dt = Time.unscaledDeltaTime;
            float t = Time.unscaledTime;

            if (_queue.Count == 0) { ApplyCamera(t); return; }

            if (_pauseAfterLoop > 0f)
            {
                _pauseAfterLoop -= dt;
                _attRoot.localPosition = Vector3.Lerp(_attRoot.localPosition, AttRest, 6f * dt);
                _attRoot.localRotation = Quaternion.Slerp(_attRoot.localRotation, Quaternion.Euler(0f, 90f, 0f), 6f * dt);
                _dumRoot.localPosition = Vector3.Lerp(_dumRoot.localPosition, DumRest, 6f * dt);
                _dumRoot.localRotation = Quaternion.Slerp(_dumRoot.localRotation, Quaternion.Euler(0f, -90f, 0f), 6f * dt);
                if (_pauseAfterLoop <= 0f) RestartSequence();
                ApplyCamera(t);
                return;
            }

            var move = _queue[_stageIdx];
            float dur = move.anim == MoveAnimKind.PinCover ? 2.6f : (_queue.Count > 1 ? 1.25f : 1.75f);
            _stageT += dt;
            float u = Mathf.Clamp01(_stageT / dur);

            AnimateMoveDemo(move, u);

            if (_stageT >= dur)
            {
                _stageIdx++;
                _stageT = 0f;
                _stageHitsFired = 0;
                if (_stageIdx >= _queue.Count)
                {
                    _pauseAfterLoop = 0.85f;
                }
            }

            ApplyCamera(t);
        }

        private void FireDemoHit(int hitId, Vector3 localSpot, float shakePower = 0.85f, bool bell = false)
        {
            if (_stageHitsFired >= hitId) return;
            _stageHitsFired = hitId;
            Vector3 worldPt = transform.TransformPoint(localSpot);
            ClamshellPartVfx.SpawnWeldBurst(worldPt, _fxColor, 44);
            MechRagdoll.EmitShockwave(worldPt, _fxColor, 1.1f);
            if (bell) BoxingSfx.AnnouncerBell(); else BoxingSfx.Impact(shakePower);
        }

        private void AnimateMoveDemo(CombatMoveDef move, float u)
        {
            Vector3 mid = new Vector3(1.55f, 0.08f, 0.35f);
            ResetJoints(_attMech);
            ResetJoints(_dumMech);

            switch (move.anim)
            {
                case MoveAnimKind.SuplexThrow:
                {
                    if (u < 0.25f)
                    {
                        float a = u / 0.25f;
                        _attRoot.localPosition = Vector3.Lerp(AttRest, mid + new Vector3(-0.4f, 0f, 0f), a);
                        _dumRoot.localPosition = Vector3.Lerp(DumRest, mid + new Vector3(0.45f, 0f, 0f), a);
                        SetArms(_attMech, -65f, -65f);
                    }
                    else if (u < 0.58f)
                    {
                        // Hoist opponent straight overhead & arch backward!
                        float a = Mathf.SmoothStep(0f, 1f, (u - 0.25f) / 0.33f);
                        _attRoot.localPosition = mid + new Vector3(-0.3f, 0f, 0f);
                        _attRoot.localRotation = Quaternion.Euler(0f, 90f, a * 55f); // leaning back!
                        float arcAngle = a * Mathf.PI;
                        _dumRoot.localPosition = mid + new Vector3(Mathf.Cos(arcAngle) * 1.4f - 0.3f, Mathf.Sin(arcAngle) * 2.4f + 0.6f, 0f);
                        _dumRoot.localRotation = Quaternion.Euler(0f, -90f, a * 185f);
                        SetArms(_attMech, -140f, -140f);
                    }
                    else
                    {
                        // Slam flat behind Sensei onto the Tatami Mat!
                        float a = Mathf.Clamp01((u - 0.58f) / 0.42f);
                        FireDemoHit(1, mid + new Vector3(-1.6f, 0.2f, 0f), 0.95f);
                        _attRoot.localPosition = mid + new Vector3(-0.2f, 0f, 0f);
                        _attRoot.localRotation = Quaternion.Euler(0f, 90f, Mathf.Lerp(55f, 0f, a));
                        _dumRoot.localPosition = mid + new Vector3(-1.7f, 0.22f, 0f);
                        _dumRoot.localRotation = Quaternion.Euler(0f, -90f, 90f);
                    }
                    break;
                }

                case MoveAnimKind.PowerbombSlam:
                case MoveAnimKind.ChokeslamLift:
                case MoveAnimKind.PiledriverDrop:
                {
                    bool inverted = move.anim == MoveAnimKind.PiledriverDrop;
                    if (u < 0.22f)
                    {
                        float a = u / 0.22f;
                        _attRoot.localPosition = Vector3.Lerp(AttRest, mid + new Vector3(-0.5f, 0f, 0f), a);
                        _dumRoot.localPosition = Vector3.Lerp(DumRest, mid + new Vector3(0.45f, 0f, 0f), a);
                        SetArms(_attMech, -70f, -70f);
                    }
                    else if (u < 0.54f)
                    {
                        float a = Mathf.SmoothStep(0f, 1f, (u - 0.22f) / 0.32f);
                        _attRoot.localPosition = mid + new Vector3(-0.4f, inverted ? a * 0.9f : 0f, 0f);
                        _dumRoot.localPosition = mid + new Vector3(0.25f, Mathf.Lerp(0.1f, inverted ? 1.8f : 2.5f, a), 0f);
                        _dumRoot.localRotation = Quaternion.Euler(0f, -90f, inverted ? 180f : a * 75f);
                        SetArms(_attMech, -150f, move.anim == MoveAnimKind.ChokeslamLift ? -20f : -150f);
                    }
                    else if (u < 0.68f)
                    {
                        // Thunderous vertical slam into the canvas!
                        float a = (u - 0.54f) / 0.14f;
                        _attRoot.localPosition = mid + new Vector3(-0.3f, Mathf.Lerp(inverted ? 0.9f : 0f, 0f, a), 0f);
                        if (_attMech.bodyRoot != null) _attMech.bodyRoot.localRotation = Quaternion.Euler(a * 28f, 0f, 0f);
                        _dumRoot.localPosition = mid + new Vector3(0.75f, Mathf.Lerp(2.3f, 0.22f, a * a), 0f);
                        _dumRoot.localRotation = Quaternion.Euler(0f, -90f, inverted ? 175f : 90f);
                        SetArms(_attMech, -35f, -35f);
                    }
                    else
                    {
                        FireDemoHit(1, mid + new Vector3(0.75f, 0.25f, 0f), 1.0f);
                        _attRoot.localPosition = mid + new Vector3(-0.3f, 0f, 0f);
                        _dumRoot.localPosition = mid + new Vector3(0.85f, 0.22f, 0f);
                        _dumRoot.localRotation = Quaternion.Euler(0f, -90f, 90f);
                    }
                    break;
                }

                case MoveAnimKind.PinCover:
                {
                    // Dummy already flat on the mat; Sensei drops into a Cover Pin and counts 1... 2... 3!!
                    _dumRoot.localPosition = mid + new Vector3(0.55f, 0.22f, 0f);
                    _dumRoot.localRotation = Quaternion.Euler(0f, -90f, 90f);
                    float drop = Mathf.Clamp01(u / 0.18f);
                    _attRoot.localPosition = Vector3.Lerp(AttRest, mid + new Vector3(0.40f, 0.55f, -0.35f), drop);
                    _attRoot.localRotation = Quaternion.Euler(0f, 90f, -drop * 52f);
                    float slap = Mathf.Sin(u * Mathf.PI * 6f);
                    SetArms(_attMech, -70f, -60f + slap * 35f);
                    if (u >= 0.30f) FireDemoHit(1, mid + new Vector3(0.55f, 0.20f, 0f), 0.75f);
                    if (u >= 0.60f) FireDemoHit(2, mid + new Vector3(0.55f, 0.20f, 0f), 0.90f);
                    if (u >= 0.88f) FireDemoHit(3, mid + new Vector3(0.55f, 0.25f, 0f), 1.0f, bell: true);
                    break;
                }

                case MoveAnimKind.SpinKick:
                case MoveAnimKind.HighKick:
                case MoveAnimKind.Dropkick:
                {
                    bool spin = move.anim == MoveAnimKind.SpinKick;
                    bool drop = move.anim == MoveAnimKind.Dropkick;
                    if (u < 0.45f)
                    {
                        float a = u / 0.45f;
                        _attRoot.localPosition = Vector3.Lerp(AttRest, mid + new Vector3(-0.35f, Mathf.Sin(a * Mathf.PI) * (drop ? 1.5f : 1.1f), 0f), a);
                        _attRoot.localRotation = Quaternion.Euler(0f, 90f + (spin ? a * 540f : 0f), drop ? a * 72f : 0f);
                        if (_attMech.legRigs != null && _attMech.legRigs.Count > 1 && _attMech.legRigs[1].thigh != null)
                            _attMech.legRigs[1].thigh.localRotation = Quaternion.Euler(-95f * a, 0f, 0f);
                    }
                    else
                    {
                        float a = (u - 0.45f) / 0.55f;
                        FireDemoHit(1, mid + new Vector3(0.65f, 1.5f, 0f), 0.9f);
                        _attRoot.localPosition = Vector3.Lerp(mid + new Vector3(-0.35f, 0.2f, 0f), mid + new Vector3(-0.6f, 0.08f, 0f), a);
                        _attRoot.localRotation = Quaternion.Euler(0f, 90f, 0f);
                        _dumRoot.localPosition = Vector3.Lerp(DumRest, DumRest + new Vector3(1.6f, 0.14f, 0f), Mathf.SmoothStep(0f, 1f, a));
                        _dumRoot.localRotation = Quaternion.Euler(0f, -90f, Mathf.Lerp(0f, 90f, Mathf.Clamp01(a * 1.4f)));
                    }
                    break;
                }

                case MoveAnimKind.FlurryCombo:
                {
                    float rush = Mathf.Clamp01(u / 0.18f);
                    _attRoot.localPosition = Vector3.Lerp(AttRest, mid + new Vector3(-0.45f, 0f, 0f), rush);
                    float punchWave = Mathf.Sin(u * Mathf.PI * 10f);
                    SetArms(_attMech, -85f + punchWave * 45f, -85f - punchWave * 45f);
                    if (_attMech.bodyRoot != null) _attMech.bodyRoot.localRotation = Quaternion.Euler(8f, punchWave * 24f, punchWave * 12f);
                    if (u > 0.25f) FireDemoHit(1, mid + new Vector3(0.55f, 1.5f, 0f), 0.65f);
                    if (u > 0.45f) FireDemoHit(2, mid + new Vector3(0.55f, 1.6f, 0f), 0.72f);
                    if (u > 0.65f) FireDemoHit(3, mid + new Vector3(0.55f, 1.5f, 0f), 0.85f);
                    float stagger = Mathf.Clamp01((u - 0.22f) / 0.78f);
                    _dumRoot.localPosition = DumRest + new Vector3(stagger * 0.9f, 0f, 0f);
                    if (_dumMech.bodyRoot != null) _dumMech.bodyRoot.localRotation = Quaternion.Euler(-16f * Mathf.Abs(punchWave), 0f, 0f);
                    break;
                }

                case MoveAnimKind.SubmissionLock:
                {
                    float lockA = Mathf.Clamp01(u / 0.30f);
                    _dumRoot.localPosition = Vector3.Lerp(DumRest, mid + new Vector3(0.55f, 0.22f, 0f), lockA);
                    _dumRoot.localRotation = Quaternion.Euler(0f, -90f, lockA * 90f);
                    _attRoot.localPosition = Vector3.Lerp(AttRest, mid + new Vector3(-0.15f, 0.08f, 0f), lockA);
                    float wrench = Mathf.Sin(u * Mathf.PI * 8f);
                    if (_attMech.bodyRoot != null) _attMech.bodyRoot.localRotation = Quaternion.Euler(18f - wrench * 8f, 0f, 0f);
                    SetArms(_attMech, -55f + wrench * 15f, -55f - wrench * 15f);
                    if (u > 0.40f) FireDemoHit(1, mid + new Vector3(0.45f, 0.5f, 0f), 0.75f);
                    if (u > 0.72f) FireDemoHit(2, mid + new Vector3(0.45f, 0.5f, 0f), 0.85f);
                    break;
                }

                case MoveAnimKind.DivingDrop:
                {
                    // Soar high into the air over the downed dummy and crash down!
                    _dumRoot.localPosition = mid + new Vector3(0.75f, 0.22f, 0f);
                    _dumRoot.localRotation = Quaternion.Euler(0f, -90f, 90f);
                    if (u < 0.62f)
                    {
                        float a = u / 0.62f;
                        _attRoot.localPosition = Vector3.Lerp(AttRest, mid + new Vector3(0.65f, 0.45f, 0f), a) + Vector3.up * (Mathf.Sin(a * Mathf.PI) * 2.8f);
                        _attRoot.localRotation = Quaternion.Euler(0f, 90f, -Mathf.Sin(a * Mathf.PI) * 78f);
                        SetArms(_attMech, -120f, -120f);
                    }
                    else
                    {
                        FireDemoHit(1, mid + new Vector3(0.75f, 0.28f, 0f), 1.0f);
                        _attRoot.localPosition = mid + new Vector3(0.65f, 0.35f, 0f);
                        _attRoot.localRotation = Quaternion.Euler(0f, 90f, -55f);
                    }
                    break;
                }

                default: // RushStrike, UppercutLaunch, FlyingKnee, LariatSpear, DDTSnap, BackbreakerRack
                {
                    bool launch = move.anim == MoveAnimKind.UppercutLaunch;
                    bool knee = move.anim == MoveAnimKind.FlyingKnee;
                    if (u < 0.42f)
                    {
                        float a = u / 0.42f;
                        _attRoot.localPosition = Vector3.Lerp(AttRest, mid + new Vector3(-0.30f, knee ? Mathf.Sin(a * Mathf.PI) * 1.3f : 0f, 0f), a);
                        SetArms(_attMech, -30f, launch ? Mathf.Lerp(25f, -145f, a) : -95f);
                        if (knee && _attMech.legRigs != null && _attMech.legRigs.Count > 1 && _attMech.legRigs[1].thigh != null)
                            _attMech.legRigs[1].thigh.localRotation = Quaternion.Euler(-105f * a, 0f, 0f);
                    }
                    else
                    {
                        float a = (u - 0.42f) / 0.58f;
                        FireDemoHit(1, mid + new Vector3(0.55f, launch ? 2.1f : 1.5f, 0f), 0.92f);
                        _attRoot.localPosition = mid + new Vector3(-0.25f, 0.08f, 0f);
                        SetArms(_attMech, -35f, launch ? -145f : -90f);
                        float popY = launch ? Mathf.Sin(a * Mathf.PI) * 2.4f : Mathf.Sin(a * Mathf.PI) * 0.7f;
                        _dumRoot.localPosition = Vector3.Lerp(DumRest, DumRest + new Vector3(1.5f, 0.14f, 0f), a) + Vector3.up * popY;
                        _dumRoot.localRotation = Quaternion.Euler(0f, -90f, Mathf.Lerp(0f, 90f, Mathf.Clamp01(a * 1.4f)));
                    }
                    break;
                }
            }
        }

        private static void SetArms(MechClamshellBuilder m, float leftPitch, float rightPitch)
        {
            if (m == null) return;
            if (m.leftArmRoot != null) m.leftArmRoot.localRotation = Quaternion.Euler(leftPitch, 0f, 0f);
            if (m.rightArmRoot != null) m.rightArmRoot.localRotation = Quaternion.Euler(rightPitch, 0f, 0f);
        }

        private void ApplyCamera(float t)
        {
            if (_cam == null) return;
            // Frame both Dojo Mechs sparring on the Tatami Mat cleanly on the right half of the DOJO screen!
            Vector3 focus = StageOrigin + new Vector3(0.15f, 1.85f, 0.35f);
            Vector3 pos = StageOrigin + new Vector3(0.15f + Mathf.Sin(t * 0.22f) * 0.35f, 3.15f, -9.8f);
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
