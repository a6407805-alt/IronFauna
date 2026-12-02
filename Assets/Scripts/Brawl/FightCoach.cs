using UnityEngine;
using IronFauna.Boxing;
using IronFauna.Menu.Lobby;
using IronFauna.Pilots;
using P = IronFauna.Core.IronFaunaPalette;

namespace IronFauna.Brawl
{
    /// <summary>
    /// The operator who "drives" a robot from a booth just outside the arena wall (owner 2026-11-29: "I wanna see the coach
    /// dynamically control the robot via remote control or headsets depending on upgrades and level"). Purely visual: it
    /// reads the fighter's animated ghost every frame and mirrors it with the controller its tier allows.
    ///   Tier 0  RC transmitter: holds a radio box that tilts with the robot's movement, thumbs jab on every strike.
    ///   Tier 1  VR headset + hand controllers: throws its lead / rear hand with the robot, guards up when it blocks.
    ///   Tier 2  Motion-capture rig (glowing markers, cables): shadowboxes the whole fight - punches, kicks, slips,
    ///           crouches and walks in place.
    /// Flinches when its robot is hit, cheers when the robot scores a knockout, slumps when the robot is KO'd.
    /// The figure is the sculpted <see cref="CoachFigure"/> in the pilot's coach-shop outfit (bots get a tier-matched outfit);
    /// booth and controllers are built in code by <see cref="Spawn"/>; nothing to wire in the Inspector.
    /// </summary>
    public sealed class FightCoach : MonoBehaviour
    {
        public enum Gear { RemoteControl, Headset, MotionCapture }

        public MechBoxer ghost;
        public MechRagdoll body;
        public Gear gear;

        private Transform _root, _hips, _torso, _head, _headC, _armL, _armR, _foreL, _foreR, _legL, _legR, _kneeL, _kneeR, _device, _stickL, _stickR;
        private float _flinch, _cheer, _walkPhase, _lean;
        private Vector3 _restHips;

        /// <summary>Pilot level + total upgrade tiers → controller (bots: skill, bosses get the full rig).</summary>
        public static Gear GearFor(int pilotLevel, int upgradeTiers) =>
            pilotLevel >= 7 || upgradeTiers >= 12 ? Gear.MotionCapture : pilotLevel >= 3 || upgradeTiers >= 4 ? Gear.Headset : Gear.RemoteControl;

        public static Gear GearForBot(float skill, bool boss) => boss || skill >= 0.8f ? Gear.MotionCapture : skill >= 0.62f ? Gear.Headset : Gear.RemoteControl;

        /// <summary>A bot coach's wardrobe: the tougher the bot, the better the gear (bosses wear legendary kit).</summary>
        public static CoachOutfit OutfitForBot(string name, float skill, bool boss)
        {
            var tier = boss ? CoachTier.Legendary : skill >= 0.8f ? CoachTier.Elite : skill >= 0.62f ? CoachTier.Pro : CoachTier.Standard;
            int seed = 17;
            if (!string.IsNullOrEmpty(name)) foreach (char ch in name) seed = seed * 31 + ch;
            return CoachWardrobe.BotOutfit(seed, tier);
        }

        /// <summary>Builds the booth and the coach for one fighter, outside the wall at the fighter's spawn bearing.</summary>
        public static FightCoach Spawn(Transform arena, BrawlStageId stage, float islandRadius, float arenaTop, MechRagdoll body, MechBoxer ghost,
                                       Gear gear, Color suit, Color accent, string label, float bearing, CoachOutfit outfit = null)
        {
            float wall = BrawlTerrain.WallRadius(islandRadius);
            float r = wall + 1.9f;
            Vector3 dir = new Vector3(Mathf.Cos(bearing), 0f, Mathf.Sin(bearing));
            Vector3 basePos = dir * r;
            float gy = BrawlTerrain.TryTerrain(basePos + Vector3.up * 60f, out float y) ? y : arenaTop;
            if (stage == BrawlStageId.SkyscraperRooftop) gy = arenaTop;   // beyond the roof edge: hang the booth off the parapet
            float deck = Mathf.Max(BrawlTerrain.WallHeightFor(stage) + 0.45f, 2.3f);

            var booth = new GameObject("CoachBooth_" + label).transform;
            booth.SetParent(arena, false);
            booth.position = new Vector3(basePos.x, gy, basePos.z);
            booth.rotation = Quaternion.LookRotation(-dir);   // faces the fight

            // scaffold legs, deck, railing, console and a lamp
            foreach (var lx in new[] { -1.1f, 1.1f })
            foreach (var lz in new[] { -0.9f, 0.9f })
                VenueMotion.Piece(booth, "Leg", PrimitiveType.Cube, new Vector3(lx, deck * 0.5f, lz), new Vector3(0.12f, deck, 0.12f), P.GunmetalFrame);
            VenueMotion.Piece(booth, "Brace", PrimitiveType.Cube, new Vector3(0f, deck * 0.45f, 0.9f), new Vector3(2.3f, 0.08f, 0.08f), P.GunmetalFrame, false, Quaternion.Euler(0f, 0f, 28f));
            VenueMotion.Piece(booth, "Deck", PrimitiveType.Cube, new Vector3(0f, deck, 0f), new Vector3(2.6f, 0.14f, 2.2f), P.DarkIron);
            VenueMotion.Piece(booth, "Hazard", PrimitiveType.Cube, new Vector3(0f, deck - 0.02f, 1.11f), new Vector3(2.62f, 0.1f, 0.02f), P.HazardYellow);
            VenueMotion.Piece(booth, "Rail", PrimitiveType.Cube, new Vector3(0f, deck + 1.0f, 1.05f), new Vector3(2.6f, 0.06f, 0.06f), accent, true);
            foreach (var px in new[] { -1.25f, 1.25f })
                VenueMotion.Piece(booth, "RailPost", PrimitiveType.Cube, new Vector3(px, deck + 0.5f, 1.05f), new Vector3(0.06f, 1f, 0.06f), P.GunmetalFrame);
            VenueMotion.Piece(booth, "Console", PrimitiveType.Cube, new Vector3(-0.85f, deck + 0.55f, 0.75f), new Vector3(0.7f, 0.95f, 0.4f), P.ShadowSlate);
            VenueMotion.Piece(booth, "Screen", PrimitiveType.Cube, new Vector3(-0.85f, deck + 1.12f, 0.72f), new Vector3(0.6f, 0.34f, 0.04f), P.CyanEnergy, true, Quaternion.Euler(-20f, 0f, 0f));
            VenueMotion.Piece(booth, "Antenna", PrimitiveType.Cube, new Vector3(1.2f, deck + 1.6f, -0.9f), new Vector3(0.04f, 3.2f, 0.04f), P.SteelBare);
            VenueMotion.Piece(booth, "AntennaTip", PrimitiveType.Sphere, new Vector3(1.2f, deck + 3.25f, -0.9f), Vector3.one * 0.14f, accent, true);

            // nameplate on the front of the deck
            var plate = new GameObject("Nameplate");
            plate.transform.SetParent(booth, false);
            plate.transform.localPosition = new Vector3(0f, deck - 0.35f, 1.16f);
            plate.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var tm = plate.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.font = font;
            tm.text = label + "  ·  " + (gear == Gear.RemoteControl ? "RC" : gear == Gear.Headset ? "VR LINK" : "MOCAP");
            tm.fontSize = 64;
            tm.characterSize = 0.045f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.fontStyle = FontStyle.Bold;
            tm.color = accent;
            if (font != null) plate.GetComponent<MeshRenderer>().sharedMaterial = font.material;

            var coach = new GameObject("Coach").transform;
            coach.SetParent(booth, false);
            coach.localPosition = new Vector3(0.2f, deck + 0.07f, 0.1f);
            var fc = coach.gameObject.AddComponent<FightCoach>();
            fc.ghost = ghost;
            fc.body = body;
            fc.gear = gear;
            fc.Build(outfit ?? CoachWardrobe.Default(0, 0, 0), accent);
            if (body != null) body.Hit += fc.OnBodyHit;
            return fc;
        }

        private readonly System.Collections.Generic.List<MechRagdoll> _watched = new System.Collections.Generic.List<MechRagdoll>();
        private MechRagdoll _lastVictim;
        private float _lastVictimT = -99f;

        /// <summary>Watch an opponent: when our robot was the last to hit it before it goes down, the coach celebrates.</summary>
        public void Watch(MechRagdoll other)
        {
            if (other == null || other == body || _watched.Contains(other)) return;
            _watched.Add(other);
            other.Hit += OnOtherHit;
            other.KnockedOut += OnOtherKO;
        }

        private void OnOtherHit(MechRagdoll victim, MechRagdoll attacker, Vector3 point, float damage, float power, bool ripped)
        {
            if (attacker != body) return;
            _lastVictim = victim;
            _lastVictimT = Time.time;
            if (power > 0.7f || ripped) VenueMotion.CrowdHype(ripped ? 0.8f : 0.4f);
        }

        private void OnOtherKO(MechRagdoll victim)
        {
            if (victim == _lastVictim && Time.time - _lastVictimT < 8f) { Cheer(); VenueMotion.CrowdHype(1.2f); }
        }

        private void OnDestroy()
        {
            if (body != null) body.Hit -= OnBodyHit;
            foreach (var w in _watched)
                if (w != null) { w.Hit -= OnOtherHit; w.KnockedOut -= OnOtherKO; }
        }

        private void OnBodyHit(MechRagdoll victim, MechRagdoll attacker, Vector3 point, float damage, float power, bool ripped)
        {
            if (victim == body) _flinch = Mathf.Max(_flinch, Mathf.Clamp01(0.35f + power));
        }

        /// <summary>The robot this coach drives just knocked someone out.</summary>
        public void Cheer() => _cheer = 2.4f;

        // ------------------------------------------------------------------ figure
        private Transform Joint(Transform parent, string name, Vector3 local)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = local;
            return t;
        }

        private static GameObject Kit(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, Quaternion? rot = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static Mesh RBox(Vector3 s, float b) => CoachMesh.Cached($"fc_box_{s.x:0.000}_{s.y:0.000}_{s.z:0.000}_{b:0.000}", () => CoachMesh.RoundBox(s, b));
        private static Mesh Ball(float r) => CoachMesh.Cached($"fc_ball_{r:0.000}", () => CoachMesh.Ellipsoid(new Vector3(r, r, r), 8, 12));

        private void Build(CoachOutfit outfit, Color accent)
        {
            _root = transform;
            var rig = CoachFigure.Build(_root, outfit);
            _hips = rig.hips;
            _restHips = _hips.localPosition;
            _torso = rig.spine;
            _head = rig.neck;
            _headC = rig.head;
            _armL = rig.shL; _armR = rig.shR;
            _foreL = rig.elL; _foreR = rig.elR;
            _legL = rig.thL; _legR = rig.thR;
            _kneeL = rig.knL; _kneeR = rig.knR;
            if (rig.tablet != null) rig.tablet.gameObject.SetActive(false);                 // hands are on the controls
            var board = rig.handR != null ? rig.handR.Find("Clipboard") : null;
            if (board != null) board.gameObject.SetActive(false);

            var dark = CoachMats.Get(CoachMats.Fab.Plastic, P.CoachRemote);
            var steel = CoachMats.Get(CoachMats.Fab.Chrome, P.SteelBare);
            var glow = CoachMats.Get(CoachMats.Fab.Glow, accent);
            switch (gear)
            {
                case Gear.RemoteControl:
                {
                    // radio transmitter held in both hands, aerial up, two sticks; studio headphones
                    Kit(_headC, "Headband", CoachMesh.Cached("fc_band", () => CoachMesh.Tube(new[] { new Vector3(-0.112f, 0f, 0f), new Vector3(-0.1f, 0.095f, 0f), new Vector3(0f, 0.145f, 0f), new Vector3(0.1f, 0.095f, 0f), new Vector3(0.112f, 0f, 0f) }, 0.008f, 0.008f, 10, 0.5f)), dark, Vector3.zero);
                    foreach (var sx in new[] { -1f, 1f })
                    {
                        Kit(_headC, "Cup", CoachMesh.Cached("fc_cup", () => CoachMesh.Ellipsoid(new Vector3(0.024f, 0.042f, 0.038f), 10, 16)), dark, new Vector3(sx * 0.106f, 0f, 0f));
                        Kit(_headC, "CupGlow", CoachMesh.Cached("fc_cupring", () => CoachMesh.Band(0.026f, 0.026f, -0.003f, 0.003f, 0f, Mathf.PI * 2f, 24, 0.005f)), glow, new Vector3(sx * 0.128f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f));
                    }
                    _device = new GameObject("Transmitter").transform;
                    _device.SetParent(_torso, false);
                    _device.localPosition = new Vector3(0f, 0.31f, 0.4f);
                    Kit(_device, "Box", RBox(new Vector3(0.26f, 0.15f, 0.055f), 0.02f), dark, Vector3.zero);
                    Kit(_device, "Face", RBox(new Vector3(0.22f, 0.11f, 0.006f), 0.004f), CoachMats.Get(CoachMats.Fab.Metal, P.GunmetalFrame), new Vector3(0f, 0f, 0.028f));
                    Kit(_device, "Aerial", CoachMesh.Cached("fc_aerial", () => CoachMesh.Tube(new[] { new Vector3(0f, 0f, 0f), new Vector3(0f, 0.22f, 0f), new Vector3(0f, 0.42f, 0f) }, 0.007f, 0.004f, 8)), steel, new Vector3(0.1f, 0.07f, -0.01f));
                    Kit(_device, "AerialTip", Ball(0.012f), glow, new Vector3(0.1f, 0.5f, -0.01f));
                    Kit(_device, "Led", Ball(0.009f), glow, new Vector3(0f, 0.05f, 0.032f));
                    foreach (var gx in new[] { -0.11f, 0.11f })
                        Kit(_device, "Grip", RBox(new Vector3(0.045f, 0.12f, 0.06f), 0.018f), dark, new Vector3(gx, -0.05f, -0.005f));
                    _stickL = new GameObject("StickL").transform; _stickL.SetParent(_device, false); _stickL.localPosition = new Vector3(-0.06f, 0f, 0.032f);
                    _stickR = new GameObject("StickR").transform; _stickR.SetParent(_device, false); _stickR.localPosition = new Vector3(0.06f, 0f, 0.032f);
                    foreach (var st in new[] { _stickL, _stickR })
                    {
                        Kit(st, "Shaft", CoachMesh.Cached("fc_stick", () => CoachMesh.Tube(new[] { Vector3.zero, new Vector3(0f, 0f, 0.025f), new Vector3(0f, 0f, 0.045f) }, 0.004f, 0.004f, 8)), steel, Vector3.zero);
                        Kit(st, "Knob", Ball(0.01f), dark, new Vector3(0f, 0f, 0.05f));
                    }
                    break;
                }
                case Gear.Headset:
                {
                    // VR headset with a glowing front strip, strap, and two hand controllers with tracking rings
                    Kit(_headC, "Visor", RBox(new Vector3(0.19f, 0.085f, 0.09f), 0.03f), dark, new Vector3(0f, 0.018f, 0.118f));
                    Kit(_headC, "VisorGlow", RBox(new Vector3(0.16f, 0.018f, 0.006f), 0.003f), glow, new Vector3(0f, 0.018f, 0.164f));
                    Kit(_headC, "Strap", CoachMesh.Cached("fc_vrstrap", () => CoachMesh.Band(0.108f, 0.118f, 0.0f, 0.04f, 0f, Mathf.PI * 2f, 32, 0.012f)), dark, new Vector3(0f, 0f, -0.004f));
                    foreach (var fore in new[] { _foreL, _foreR })
                    {
                        Kit(fore, "Wand", RBox(new Vector3(0.04f, 0.13f, 0.045f), 0.016f), dark, new Vector3(0f, -0.33f, 0.035f), Quaternion.Euler(70f, 0f, 0f));
                        Kit(fore, "Ring", CoachMesh.Cached("fc_wandring", () => CoachMesh.Band(0.05f, 0.05f, -0.004f, 0.004f, 0f, Mathf.PI * 2f, 28, 0.008f)), glow, new Vector3(0f, -0.3f, 0.1f), Quaternion.Euler(20f, 0f, 0f));
                    }
                    break;
                }
                default:
                {
                    // mocap: glowing markers on every joint, a tracker crown, a pack and a cable down the back
                    void Dot(Transform t, Vector3 p) => Kit(t, "Marker", Ball(0.016f), glow, p);
                    Dot(_headC, new Vector3(0f, 0.14f, 0f)); Dot(_headC, new Vector3(0.1f, 0.06f, 0.05f)); Dot(_headC, new Vector3(-0.1f, 0.06f, 0.05f));
                    Dot(_torso, new Vector3(0f, 0.45f, 0.17f)); Dot(_torso, new Vector3(0f, 0.15f, 0.17f));
                    Dot(_hips, new Vector3(0.19f, 0.02f, 0.08f)); Dot(_hips, new Vector3(-0.19f, 0.02f, 0.08f));
                    foreach (var a in new[] { _armL, _armR }) { Dot(a, new Vector3(0f, 0.06f, 0f)); Dot(a, new Vector3(0f, -0.3f, 0.06f)); }
                    foreach (var f in new[] { _foreL, _foreR }) Dot(f, new Vector3(0f, -0.25f, 0.04f));
                    foreach (var l in new[] { _legL, _legR }) Dot(l, new Vector3(0f, -0.44f, 0.08f));
                    foreach (var k in new[] { _kneeL, _kneeR }) Dot(k, new Vector3(0f, -0.38f, 0.07f));
                    Kit(_headC, "Crown", CoachMesh.Cached("fc_crown", () => CoachMesh.Band(0.112f, 0.122f, 0.06f, 0.075f, 0f, Mathf.PI * 2f, 32, 0.01f)), dark, Vector3.zero);
                    Kit(_torso, "Pack", RBox(new Vector3(0.22f, 0.28f, 0.08f), 0.03f), dark, new Vector3(0f, 0.32f, -0.2f));
                    Kit(_torso, "PackGlow", RBox(new Vector3(0.12f, 0.02f, 0.006f), 0.003f), glow, new Vector3(0f, 0.38f, -0.242f));
                    Kit(_torso, "Cable", CoachMesh.Cached("fc_cable", () => CoachMesh.Tube(new[] { new Vector3(0.05f, 0.2f, -0.23f), new Vector3(0.07f, -0.1f, -0.22f), new Vector3(0.12f, -0.5f, -0.3f), new Vector3(0.2f, -0.9f, -0.45f) }, 0.009f, 0.009f, 8)), dark, Vector3.zero);
                    break;
                }
            }
        }

        // ------------------------------------------------------------------ animation
        private static Quaternion E(float x, float y, float z) => Quaternion.Euler(x, y, z);

        private void LateUpdate()
        {
            if (ghost == null) return;
            float dt = Time.deltaTime;
            float t = Time.time;
            _flinch = Mathf.MoveTowards(_flinch, 0f, dt * 2.2f);
            _cheer = Mathf.Max(0f, _cheer - dt);

            // the robot's motion, in the coach's frame (the coach faces the arena centre)
            Vector3 v = ghost.Velocity;
            Vector3 local = transform.parent != null ? transform.parent.InverseTransformDirection(v) : v;
            float speed = new Vector2(v.x, v.z).magnitude;
            _lean = Mathf.Lerp(_lean, Mathf.Clamp(local.x * 0.12f, -1f, 1f), dt * 6f);
            bool striking = ghost.Punching;
            bool active = ghost.StrikeActive;
            bool wind = ghost.WindingUp;
            bool lead = ghost.StrikeLead;
            bool kick = ghost.StrikeIsKick;
            bool block = ghost.Blocking;
            bool slip = ghost.Dodging;
            bool crouch = ghost.IsCrouching;
            bool ko = ghost.IsKO;
            bool stagger = ghost.Staggered;

            // base pose
            Quaternion armL = E(-40f, 0f, -8f), armR = E(-40f, 0f, 8f), foreL = E(-70f, 0f, 0f), foreR = E(-70f, 0f, 0f);
            Quaternion torso = E(6f, 0f, -_lean * 6f), head = E(8f, 0f, 0f), legL = Quaternion.identity, legR = Quaternion.identity;
            Quaternion kneeL = E(4f, 0f, 0f), kneeR = E(4f, 0f, 0f);
            Vector3 hips = _restHips;

            if (gear == Gear.RemoteControl)
            {
                // both hands on the box; the box tilts with the robot, the sticks follow the inputs
                armL = E(-35f, 12f, -4f); armR = E(-35f, -12f, 4f); foreL = E(-75f, 0f, 18f); foreR = E(-75f, 0f, -18f);
                if (_device != null)
                {
                    float jab = active ? 1f : wind ? 0.4f : 0f;
                    _device.localRotation = E(-local.z * 2.5f - jab * 10f, 0f, -_lean * 18f);
                    if (_stickL != null) _stickL.localRotation = E(-local.z * 6f, local.x * 6f, 0f);
                    if (_stickR != null) _stickR.localRotation = E(active ? (lead ? -28f : 28f) : block ? 25f : 0f, active ? (kick ? 25f : 0f) : 0f, 0f);
                }
                torso = E(10f + (active ? 6f : 0f), 0f, -_lean * 10f);
                head = E(18f, 0f, 0f);
            }
            else
            {
                // headset and mocap mirror the robot's body
                if (block) { armL = E(-120f, 18f, -12f); armR = E(-120f, -18f, 12f); foreL = E(-120f, 0f, 0f); foreR = E(-120f, 0f, 0f); head = E(18f, 0f, 0f); }
                else { armL = E(-75f, 14f, -10f); armR = E(-70f, -14f, 10f); foreL = E(-95f, 0f, 0f); foreR = E(-100f, 0f, 0f); }
                if (striking && !kick)
                {
                    float ext = active ? 1f : wind ? -0.3f : 0.2f;
                    if (lead) { armL = E(-90f + ext * -2f, 0f, 0f); foreL = E(Mathf.Lerp(-100f, -4f, Mathf.Clamp01(ext)), 0f, 0f); }
                    else { armR = E(-90f, 0f, 0f); foreR = E(Mathf.Lerp(-100f, -4f, Mathf.Clamp01(ext)), 0f, 0f); }
                    torso = E(10f, lead ? 14f * ext : -22f * ext, 0f);
                }
                if (gear == Gear.MotionCapture)
                {
                    if (striking && kick)
                    {
                        float ext = active ? 1f : wind ? 0.35f : 0.15f;
                        legR = E(-85f * ext, 0f, 0f);
                        kneeR = E(Mathf.Lerp(70f, 4f, ext), 0f, 0f);
                        torso = E(-14f * ext, -10f * ext, 0f);
                    }
                    if (slip) { torso = torso * E(10f, 0f, _lean >= 0f ? -26f : 26f); hips += new Vector3(_lean >= 0f ? 0.12f : -0.12f, -0.05f, 0f); }
                    if (crouch) { hips += Vector3.down * 0.24f; legL = E(-60f, 0f, 0f); legR = E(-60f, 0f, 0f); kneeL = E(105f, 0f, 0f); kneeR = E(105f, 0f, 0f); torso = torso * E(28f, 0f, 0f); }
                    else if (speed > 0.5f && !(striking && kick))
                    {
                        _walkPhase += dt * Mathf.Lerp(5f, 10f, Mathf.Clamp01(speed / 7f));
                        float s = Mathf.Sin(_walkPhase) * Mathf.Clamp01(speed / 4f) * 28f;
                        legL = E(s, 0f, 0f); legR = E(-s, 0f, 0f);
                        kneeL = E(4f + Mathf.Max(0f, s) * 1.4f, 0f, 0f); kneeR = E(4f + Mathf.Max(0f, -s) * 1.4f, 0f, 0f);
                        hips += Vector3.up * Mathf.Abs(Mathf.Cos(_walkPhase)) * 0.04f;
                    }
                    else
                    {
                        float bounce = Mathf.Sin(t * 6f) * 0.02f;   // fighter's bounce
                        hips += Vector3.up * bounce;
                    }
                }
                else
                {
                    // headset: the body leans and steps a little, the feet stay planted
                    torso = torso * E(-local.z * 1.2f, 0f, 0f);
                    if (slip) torso = torso * E(0f, 0f, _lean >= 0f ? -18f : 18f);
                }
            }

            // reactions
            if (stagger || _flinch > 0.01f)
            {
                float f = Mathf.Max(_flinch, stagger ? 0.4f : 0f);
                torso = torso * E(-20f * f, 0f, Mathf.Sin(t * 30f) * 6f * f);
                head = head * E(-25f * f, 0f, 0f);
            }
            if (ko)
            {
                torso = E(38f, 0f, 0f); head = E(30f, 0f, 0f);
                armL = E(10f, 0f, -12f); armR = E(10f, 0f, 12f); foreL = E(-20f, 0f, 0f); foreR = E(-20f, 0f, 0f);
                hips = _restHips + Vector3.down * 0.06f;
            }
            else if (_cheer > 0f)
            {
                float pump = Mathf.Abs(Mathf.Sin(t * 9f));
                armL = E(-170f, 0f, -18f); armR = E(-170f + pump * 30f, 0f, 18f); foreL = E(-10f - pump * 40f, 0f, 0f); foreR = E(-10f, 0f, 0f);
                torso = E(-10f, 0f, 0f); head = E(-20f, 0f, 0f);
                hips = _restHips + Vector3.up * pump * 0.12f;
            }

            float k = 1f - Mathf.Exp(-dt * (gear == Gear.RemoteControl ? 10f : 16f));
            _hips.localPosition = Vector3.Lerp(_hips.localPosition, hips, k);
            _torso.localRotation = Quaternion.Slerp(_torso.localRotation, torso, k);
            _head.localRotation = Quaternion.Slerp(_head.localRotation, head, k);
            _armL.localRotation = Quaternion.Slerp(_armL.localRotation, armL, k);
            _armR.localRotation = Quaternion.Slerp(_armR.localRotation, armR, k);
            _foreL.localRotation = Quaternion.Slerp(_foreL.localRotation, foreL, k);
            _foreR.localRotation = Quaternion.Slerp(_foreR.localRotation, foreR, k);
            _legL.localRotation = Quaternion.Slerp(_legL.localRotation, legL, k);
            _legR.localRotation = Quaternion.Slerp(_legR.localRotation, legR, k);
            if (_kneeL != null) _kneeL.localRotation = Quaternion.Slerp(_kneeL.localRotation, kneeL, k);
            if (_kneeR != null) _kneeR.localRotation = Quaternion.Slerp(_kneeR.localRotation, kneeR, k);
        }
    }
}
