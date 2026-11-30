using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using IronFauna.Clamshell;
using IronFauna.Core;

namespace IronFauna.Menu.Lobby
{
    /// <summary>
    /// The title screen's backdrop (owner 2026-11-29, Real Steel underground robot boxing): a steel sparring ring in a
    /// concrete pit at the world origin, built from code like the rest of the menus.
    ///  - Ring: plated steel deck <see cref="DeckTop"/> m up, <see cref="RingHalf"/> m half-size, corner posts (blue P1,
    ///    red P2, two neutral), three steel cables (look only) with invisible walls behind them, apron and steps.
    ///  - Pit: 12-sided concrete walls with rusted columns and caged sodium lamps, a spectator railing, a crowd of
    ///    silhouettes, an overhead truss with four tungsten spots and a four-sided scoreboard.
    ///  - Anchors for the sparring robots (<see cref="CornerSpot"/>) and the ringside coaches (<see cref="CoachSpot"/>):
    ///    P1 at the blue turnbuckle, P2 at the red one, P3 / P4 on the railing.
    /// <see cref="EnterView"/> / <see cref="ExitView"/> switch the scene's lighting between the pit and the garage hangar.
    /// </summary>
    public sealed class LobbyPitArena : MonoBehaviour
    {
        public const float DeckTop = 1.2f;
        public const float RingHalf = 6.4f;
        public const float RailRadius = 12.5f;
        private const float WallRadius = 22f;

        // corner directions: 0 blue (P1), 1 red (P2), 2 and 3 neutral
        private static readonly Vector2[] Corners = { new Vector2(-1f, -1f), new Vector2(1f, 1f), new Vector2(1f, -1f), new Vector2(-1f, 1f) };

        private readonly List<Light> _lights = new List<Light>();
        private readonly List<(Transform t, float phase, Vector3 rest)> _crowd = new List<(Transform, float, Vector3)>();
        private readonly List<Text> _boardTop = new List<Text>(), _boardBottom = new List<Text>();
        private readonly List<Light> _ownDisabledDirectionals = new List<Light>();
        private float _cheer;
        private bool _inView;
        private bool _garageSpotlight;
        private Light _flicker;
        private float _flickerT;
        private readonly List<(Light light, Quaternion wideRot, float wideAngle, float wideIntensity)> _fightSpots = new List<(Light, Quaternion, float, float)>();
        private GameObject _scoreboardGo;

        // saved hangar settings while the pit owns the view
        private Color _fogColor, _ambSky, _ambEq, _ambGround;
        private float _fogStart, _fogEnd, _reflIntensity;
        private bool _fog;
        private AmbientMode _ambMode;
        private Color _camBg;

        public PitCameraDirector CameraDirector { get; private set; }

        public static LobbyPitArena Build(Transform parent, Camera cam)
        {
            var go = new GameObject("LobbyPit");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);   // the fighters' ring clamp is world-space
            go.transform.localScale = Vector3.one;
            var a = go.AddComponent<LobbyPitArena>();
            a.BuildAll();
            a.CameraDirector = go.AddComponent<PitCameraDirector>();
            a.CameraDirector.cam = cam;
            return a;
        }

        /// <summary>Where robot <paramref name="corner"/> waits between rounds (on the deck, a step in from its post).</summary>
        public static Vector3 CornerSpot(int corner)
        {
            var c = Corners[Mathf.Clamp(corner, 0, 3)] * (RingHalf - 1.7f);
            return new Vector3(c.x, DeckTop, c.y);
        }

        public static float CornerYaw(int corner)
        {
            var c = Corners[Mathf.Clamp(corner, 0, 3)];
            return Mathf.Atan2(-c.x, -c.y) * Mathf.Rad2Deg;   // facing the centre
        }

        /// <summary>Where squad member <paramref name="slot"/>'s coach stands, and which way they face.</summary>
        public static void CoachSpot(int slot, out Vector3 pos, out float yaw, out bool atTurnbuckle)
        {
            if (slot <= 1)
            {
                var c = Corners[slot];
                Vector3 post = new Vector3(c.x * RingHalf, 0f, c.y * RingHalf);
                pos = post + new Vector3(c.x, 0f, c.y).normalized * 1.15f;
                atTurnbuckle = true;
            }
            else
            {
                float ang = slot == 2 ? 0f : Mathf.PI;   // +x and -x sides of the railing
                pos = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * (RailRadius + 0.7f);
                atTurnbuckle = false;
            }
            yaw = Mathf.Atan2(-pos.x, -pos.z) * Mathf.Rad2Deg;
        }

        // ------------------------------------------------------------------ view switching
        public void EnterView()
        {
            if (_inView) return;
            _inView = true;
            _fog = RenderSettings.fog; _fogColor = RenderSettings.fogColor; _fogStart = RenderSettings.fogStartDistance; _fogEnd = RenderSettings.fogEndDistance;
            _ambMode = RenderSettings.ambientMode; _ambSky = RenderSettings.ambientSkyColor; _ambEq = RenderSettings.ambientEquatorColor; _ambGround = RenderSettings.ambientGroundColor;
            _reflIntensity = RenderSettings.reflectionIntensity;
            _ownDisabledDirectionals.Clear();
            foreach (var l in FindObjectsByType<Light>())
            {
                if (l == null || !l.enabled || l.type != LightType.Directional || l.transform.IsChildOf(transform)) continue;
                l.enabled = false;
                _ownDisabledDirectionals.Add(l);
            }
            foreach (var l in _lights) if (l != null) l.enabled = true;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = IronFaunaPalette.PitFog;
            RenderSettings.fogStartDistance = 16f;
            RenderSettings.fogEndDistance = 48f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = IronFaunaPalette.Lerp(IronFaunaPalette.PitFog, IronFaunaPalette.StudioFill, 0.35f);
            RenderSettings.ambientEquatorColor = IronFaunaPalette.Lerp(IronFaunaPalette.PitFog, IronFaunaPalette.PitAmberLamp, 0.08f);
            RenderSettings.ambientGroundColor = IronFaunaPalette.PitFog;
            RenderSettings.reflectionIntensity = 0.45f;
            if (CameraDirector != null)
            {
                CameraDirector.active = true;
                if (CameraDirector.cam != null)
                {
                    _camBg = CameraDirector.cam.backgroundColor;
                    CameraDirector.cam.backgroundColor = IronFaunaPalette.PitFog;
                }
                CameraDirector.Snap();
            }
        }

        public void ExitView()
        {
            if (!_inView) return;
            _inView = false;
            foreach (var l in _ownDisabledDirectionals) if (l != null) l.enabled = true;
            _ownDisabledDirectionals.Clear();
            foreach (var l in _lights) if (l != null) l.enabled = false;
            RenderSettings.fog = _fog; RenderSettings.fogColor = _fogColor; RenderSettings.fogStartDistance = _fogStart; RenderSettings.fogEndDistance = _fogEnd;
            RenderSettings.ambientMode = _ambMode; RenderSettings.ambientSkyColor = _ambSky; RenderSettings.ambientEquatorColor = _ambEq; RenderSettings.ambientGroundColor = _ambGround;
            RenderSettings.reflectionIntensity = _reflIntensity;
            if (CameraDirector != null)
            {
                CameraDirector.active = false;
                if (CameraDirector.cam != null) CameraDirector.cam.backgroundColor = _camBg;
            }
        }

        public bool InView => _inView;

        /// <summary>
        /// Garage-in-the-Ring mode: keeps the boxing ring, steel ropes, concrete pit and dust visible,
        /// focuses all 4 overhead tungsten spotlights straight down onto the center of the ring where
        /// the player's Garage mech stands, activates the volumetric spotlight cone, and pauses the pit
        /// camera director so MechShowcaseStage's orbit/zoom camera owns the view.
        /// </summary>
        public void SetGarageSpotlightMode(bool active)
        {
            _garageSpotlight = active;
            if (active)
            {
                if (!_inView) EnterView();
                if (CameraDirector != null) CameraDirector.active = false;
                Vector3 centerTarget = new Vector3(0f, DeckTop + 1.85f, 0f);
                for (int i = 0; i < _fightSpots.Count; i++)
                {
                    var sp = _fightSpots[i];
                    if (sp.light == null) continue;
                    sp.light.enabled = true;
                    sp.light.transform.localRotation = Quaternion.LookRotation((centerTarget - sp.light.transform.localPosition).normalized, Vector3.up);
                    sp.light.spotAngle = 52f;
                    sp.light.innerSpotAngle = 26f;
                    sp.light.intensity = i < 2 ? 78f : 54f;
                }
                // Crisp ring spotlight bounce + reflection so metallic armor bevels pop without dark muddiness
                RenderSettings.ambientSkyColor = IronFaunaPalette.Lerp(IronFaunaPalette.PitFog, IronFaunaPalette.StudioFill, 0.58f);
                RenderSettings.ambientEquatorColor = IronFaunaPalette.Lerp(IronFaunaPalette.PitFog, IronFaunaPalette.StudioFill, 0.28f);
                RenderSettings.reflectionIntensity = 0.92f;
                if (_scoreboardGo != null) _scoreboardGo.SetActive(false);
            }
            else
            {
                for (int i = 0; i < _fightSpots.Count; i++)
                {
                    var sp = _fightSpots[i];
                    if (sp.light == null) continue;
                    sp.light.transform.localRotation = sp.wideRot;
                    sp.light.spotAngle = sp.wideAngle;
                    sp.light.innerSpotAngle = 34f;
                    sp.light.intensity = sp.wideIntensity;
                }
                if (_scoreboardGo != null) _scoreboardGo.SetActive(true);
                if (_inView)
                {
                    RenderSettings.ambientSkyColor = IronFaunaPalette.Lerp(IronFaunaPalette.PitFog, IronFaunaPalette.StudioFill, 0.35f);
                    RenderSettings.ambientEquatorColor = IronFaunaPalette.Lerp(IronFaunaPalette.PitFog, IronFaunaPalette.PitAmberLamp, 0.08f);
                    RenderSettings.reflectionIntensity = 0.45f;
                }
                if (_inView && CameraDirector != null)
                {
                    CameraDirector.active = true;
                    CameraDirector.Snap();
                }
            }
        }

        /// <summary>The crowd jumps (0..1, decays by itself).</summary>
        public void Cheer(float amount) => _cheer = Mathf.Clamp01(Mathf.Max(_cheer, amount));

        /// <summary>The hanging scoreboard: round / timer on top, the bout underneath.</summary>
        public void SetBoard(string top, string bottom)
        {
            foreach (var t in _boardTop) if (t != null) t.text = top;
            foreach (var t in _boardBottom) if (t != null) t.text = bottom;
        }

        /// <summary>Reboot sequence: the spots stutter for a moment.</summary>
        public void FlickerLights(float seconds) => _flickerT = Mathf.Max(_flickerT, seconds);

        private void Update()
        {
            float t = Time.unscaledTime;
            _cheer = Mathf.MoveTowards(_cheer, 0f, Time.unscaledDeltaTime * 0.35f);
            foreach (var c in _crowd)
            {
                if (c.t == null) continue;
                float bob = Mathf.Sin(t * (1.6f + _cheer * 5f) + c.phase) * (0.02f + _cheer * 0.22f);
                c.t.localPosition = c.rest + new Vector3(0f, Mathf.Max(-0.02f, bob), 0f);
            }
            if (_flickerT > 0f)
            {
                _flickerT -= Time.unscaledDeltaTime;
                bool on = _flickerT <= 0f || Mathf.PerlinNoise(t * 22f, 0.3f) > 0.42f;
                foreach (var l in _lights) if (l != null && l.type == LightType.Spot) l.enabled = _inView && on;
            }
            if (_flicker != null && _inView) _flicker.intensity = 2.2f + Mathf.PerlinNoise(t * 3f, 1.7f) * 1.4f;
        }

        // ------------------------------------------------------------------ construction
        private void BuildAll()
        {
            BuildFloor();
            BuildRing();
            BuildRailing();
            BuildWalls();
            BuildCrowd();
            BuildTruss();
            BuildDust();
            foreach (var l in _lights) if (l != null) l.enabled = false;   // EnterView turns them on
        }

        private GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Color col, bool collider, bool emissive = false, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = IronFaunaMaterials.Get(col, emissive, true);
            if (!collider) DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static void Matte(GameObject go, Color col)
        {
            var r = go.GetComponent<MeshRenderer>();
            if (r != null) r.sharedMaterial = IronFaunaMaterials.GetTerrain(col);
        }

        private Transform Group(string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(transform, false);
            return t;
        }

        private void BuildFloor()
        {
            var g = Group("PitFloor");
            var floor = Box(g, "Concrete", new Vector3(0f, -0.25f, 0f), new Vector3(WallRadius * 2.4f, 0.5f, WallRadius * 2.4f), IronFaunaPalette.PitConcrete, true);
            Matte(floor, IronFaunaPalette.PitConcrete);
            // oil stains and drain grates
            var rng = new System.Random(4242);
            for (int i = 0; i < 14; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float r = Mathf.Lerp(RingHalf + 2f, WallRadius - 2f, (float)rng.NextDouble());
                float s = Mathf.Lerp(0.8f, 2.6f, (float)rng.NextDouble());
                var stain = ClamshellParts.Spawn(g, "Stain", ClamshellMeshFactory.Prism(s, 0.01f, 14), new Vector3(Mathf.Cos(a) * r, 0.006f, Mathf.Sin(a) * r),
                    Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), IronFaunaPalette.ScrapOil, false, true);
                stain.transform.localScale = new Vector3(1f, 1f, Mathf.Lerp(0.5f, 1f, (float)rng.NextDouble()));
            }
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                Box(g, "Drain", new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (RingHalf + 3.2f) + Vector3.up * 0.01f, new Vector3(1.4f, 0.02f, 1.4f), IronFaunaPalette.SteelBlack, false);
            }
        }

        private void BuildRing()
        {
            var g = Group("Ring");
            float h = RingHalf;
            // base and plated deck (the plates are the floor the robots stand on)
            Box(g, "DeckBase", new Vector3(0f, (DeckTop - 0.06f) * 0.5f, 0f), new Vector3(h * 2f + 0.5f, DeckTop - 0.06f, h * 2f + 0.5f), IronFaunaPalette.DarkIron, true);
            const int plates = 4;
            float plate = (h * 2f + 0.5f) / plates;
            for (int x = 0; x < plates; x++)
                for (int z = 0; z < plates; z++)
                {
                    var p = Box(g, "DeckPlate", new Vector3(-h - 0.25f + plate * (x + 0.5f), DeckTop - 0.03f, -h - 0.25f + plate * (z + 0.5f)),
                        new Vector3(plate - 0.04f, 0.06f, plate - 0.04f), (x + z) % 2 == 0 ? IronFaunaPalette.PitCanvas : IronFaunaPalette.Lerp(IronFaunaPalette.PitCanvas, IronFaunaPalette.PitCanvasLine, 0.35f), true);
                    Matte(p, (x + z) % 2 == 0 ? IronFaunaPalette.PitCanvas : IronFaunaPalette.Lerp(IronFaunaPalette.PitCanvas, IronFaunaPalette.PitCanvasLine, 0.35f));
                }
            // centre mark
            ClamshellParts.Spawn(g, "CentreRing", ClamshellMeshFactory.Prism(1.9f, 0.012f, 32), new Vector3(0f, DeckTop + 0.006f, 0f), Quaternion.identity, IronFaunaPalette.HazardYellow, false, true);
            ClamshellParts.Spawn(g, "CentreDisc", ClamshellMeshFactory.Prism(1.7f, 0.014f, 32), new Vector3(0f, DeckTop + 0.008f, 0f), Quaternion.identity, IronFaunaPalette.PitCanvasLine, false, true);
            // blue and red corner wedges painted on the deck
            for (int c = 0; c < 2; c++)
            {
                var d = Corners[c] * (h - 0.9f);
                ClamshellParts.Spawn(g, "CornerPaint", ClamshellMeshFactory.Prism(1.1f, 0.012f, 4), new Vector3(d.x, DeckTop + 0.006f, d.y),
                    Quaternion.Euler(0f, 45f, 0f), c == 0 ? IronFaunaPalette.CornerBlueDark : IronFaunaPalette.CornerRedDark, false, true);
            }

            // apron skirt with a hazard band
            float skirtY = (DeckTop - 0.06f) * 0.5f;
            float span = h * 2f + 0.62f;
            for (int s = 0; s < 4; s++)
            {
                Quaternion r = Quaternion.Euler(0f, s * 90f, 0f);
                Vector3 n = r * Vector3.forward;
                Box(g, "Apron", n * (h + 0.31f) + Vector3.up * skirtY, new Vector3(span, DeckTop - 0.06f, 0.1f), IronFaunaPalette.PitWall, false, false, r);
                Box(g, "ApronHazard", n * (h + 0.37f) + Vector3.up * (DeckTop - 0.24f), new Vector3(span, 0.12f, 0.02f), IronFaunaPalette.HazardYellow, false, false, r);
                Box(g, "ApronGlow", n * (h + 0.37f) + Vector3.up * 0.12f, new Vector3(span, 0.035f, 0.02f), IronFaunaPalette.CyanEnergy, false, true, r);
            }

            // posts, turnbuckle pads, cables and the invisible walls behind them
            float[] ropeY = { 0.55f, 1.05f, 1.55f };
            for (int c = 0; c < 4; c++)
            {
                var d = Corners[c] * h;
                Vector3 post = new Vector3(d.x, DeckTop, d.y);
                ClamshellParts.Spawn(g, "Post", ClamshellMeshFactory.Prism(0.15f, 2.1f, 12), post + Vector3.up * 1.05f, Quaternion.identity, IronFaunaPalette.GunmetalFrame);
                var col = Box(g, "PostCollider", post + Vector3.up * 1.0f, new Vector3(0.34f, 2.0f, 0.34f), IronFaunaPalette.GunmetalFrame, true);
                col.GetComponent<MeshRenderer>().enabled = false;
                ClamshellParts.Spawn(g, "PostCap", ClamshellMeshFactory.Prism(0.2f, 0.1f, 12), post + Vector3.up * 2.15f, Quaternion.identity, IronFaunaPalette.CornerColor(c), c < 2, true);
                Color pad = c == 0 ? IronFaunaPalette.CornerBlue : c == 1 ? IronFaunaPalette.CornerRed : IronFaunaPalette.CornerNeutral;
                Quaternion face = Quaternion.Euler(0f, 45f + (c == 0 ? 0f : c == 1 ? 180f : c == 2 ? 270f : 90f), 0f);
                foreach (float y in ropeY)
                    Box(g, "Turnbuckle", post + Vector3.up * y - new Vector3(d.x, 0f, d.y).normalized * 0.18f, new Vector3(0.42f, 0.34f, 0.2f), pad, false, false, face);
                // corner light strip on the post (blue / red glow so the corners read from the back of the pit)
                if (c < 2) Box(g, "CornerGlow", post + Vector3.up * 1.05f + new Vector3(d.x, 0f, d.y).normalized * 0.16f, new Vector3(0.05f, 1.8f, 0.05f), pad, false, true);
            }
            for (int s = 0; s < 4; s++)
            {
                Quaternion r = Quaternion.Euler(0f, s * 90f, 0f);
                Vector3 n = r * Vector3.forward;
                for (int k = 0; k < ropeY.Length; k++)
                {
                    Color cable = k == 0 ? IronFaunaPalette.CyanEnergy : IronFaunaPalette.SteelBare;
                    Box(g, "Cable", n * h + Vector3.up * (DeckTop + ropeY[k]), new Vector3(h * 2f, 0.06f, 0.06f), cable, false, k == 0, r);
                }
                var wall = Box(g, "RopeWall", n * (h + 0.15f) + Vector3.up * (DeckTop + 1.3f), new Vector3(h * 2f, 2.6f, 0.3f), IronFaunaPalette.SteelBare, true, false, r);
                wall.GetComponent<MeshRenderer>().enabled = false;
            }
            // steps at the blue and red corners
            for (int c = 0; c < 2; c++)
            {
                var d = Corners[c];
                Vector3 outward = new Vector3(d.x, 0f, d.y).normalized;
                Vector3 baseP = new Vector3(d.x * (h + 1.1f), 0f, d.y * (h + 1.1f));
                Quaternion r = Quaternion.LookRotation(-outward, Vector3.up);
                for (int st = 0; st < 3; st++)
                    Box(g, "Step", baseP - outward * (st * 0.3f) + Vector3.up * ((0.2f + st * 0.35f) * 0.5f),
                        new Vector3(1.2f, 0.2f + st * 0.35f, 0.4f), IronFaunaPalette.SteelDark, false, false, r);
            }
        }

        private void BuildRailing()
        {
            var g = Group("Railing");
            const int posts = 36;
            for (int i = 0; i < posts; i++)
            {
                float a = i / (float)posts * Mathf.PI * 2f;
                Vector3 p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * RailRadius;
                Box(g, "RailPost", p + Vector3.up * 0.55f, new Vector3(0.08f, 1.1f, 0.08f), IronFaunaPalette.PitRust, false);
                float a2 = (i + 1) / (float)posts * Mathf.PI * 2f;
                Vector3 p2 = new Vector3(Mathf.Cos(a2), 0f, Mathf.Sin(a2)) * RailRadius;
                Vector3 mid = (p + p2) * 0.5f;
                Quaternion r = Quaternion.LookRotation(p2 - p, Vector3.up);
                float len = (p2 - p).magnitude + 0.04f;
                Box(g, "Rail", mid + Vector3.up * 1.1f, new Vector3(0.07f, 0.07f, len), IronFaunaPalette.GunmetalFrame, false, false, r);
                Box(g, "RailLow", mid + Vector3.up * 0.55f, new Vector3(0.04f, 0.04f, len), IronFaunaPalette.PitRust, false, false, r);
            }
        }

        private void BuildWalls()
        {
            var g = Group("PitWalls");
            const int sides = 12;
            const float height = 14f;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i / (float)sides * Mathf.PI * 2f, a1 = (i + 1) / (float)sides * Mathf.PI * 2f;
                Vector3 p0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * WallRadius;
                Vector3 p1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * WallRadius;
                Vector3 mid = (p0 + p1) * 0.5f;
                Quaternion r = Quaternion.LookRotation(-mid.normalized, Vector3.up);
                var wall = Box(g, "Wall", mid + Vector3.up * height * 0.5f - mid.normalized * -0.4f, new Vector3((p1 - p0).magnitude + 0.2f, height, 0.8f), IronFaunaPalette.PitWall, false, false, r);
                Matte(wall, IronFaunaPalette.PitWall);
                Box(g, "WallHazard", mid + Vector3.up * 1.4f - mid.normalized * 0.02f, new Vector3((p1 - p0).magnitude, 0.25f, 0.05f), IronFaunaPalette.Lerp(IronFaunaPalette.HazardYellow, IronFaunaPalette.PitWall, 0.45f), false, false, r);
                // column at the corner, with a caged lamp on every third one
                var col = Box(g, "Column", p0 * 0.985f + Vector3.up * height * 0.5f, new Vector3(0.7f, height, 0.7f), IronFaunaPalette.PitRust, false, false, Quaternion.Euler(0f, -a0 * Mathf.Rad2Deg, 0f));
                Matte(col, IronFaunaPalette.PitRust);
                if (i % 3 == 0)
                {
                    Vector3 lampP = p0 * 0.95f + Vector3.up * 7.8f;
                    Box(g, "Cage", lampP, new Vector3(0.36f, 0.5f, 0.36f), IronFaunaPalette.PitAmberLamp, false, true);
                    var l = new GameObject("SodiumLamp").AddComponent<Light>();
                    l.transform.SetParent(g, false);
                    l.transform.localPosition = lampP - p0.normalized * 0.6f;
                    l.type = LightType.Point;
                    l.color = IronFaunaPalette.PitAmberLamp;
                    l.range = 14f;
                    l.intensity = 3.2f;
                    l.shadows = LightShadows.None;
                    _lights.Add(l);
                    if (i == 3) _flicker = l;
                }
                // overhead pipes
                Box(g, "Pipe", mid * 0.97f + Vector3.up * 12.2f, new Vector3((p1 - p0).magnitude, 0.28f, 0.28f), IronFaunaPalette.SteelDark, false, false, r);
            }
            var ceiling = Box(g, "Ceiling", new Vector3(0f, height + 0.2f, 0f), new Vector3(WallRadius * 2.2f, 0.4f, WallRadius * 2.2f), IronFaunaPalette.PitFog, false);
            Matte(ceiling, IronFaunaPalette.PitFog);
        }

        private void BuildCrowd()
        {
            var g = Group("Crowd");
            var rng = new System.Random(77);
            Color[] tones = { IronFaunaPalette.ShadowSlate, IronFaunaPalette.SteelBlack, IronFaunaPalette.PitWall, IronFaunaPalette.DarkIron };
            for (int i = 0; i < 34; i++)
            {
                float a = (i + (float)rng.NextDouble() * 0.6f) / 34f * Mathf.PI * 2f;
                // keep the camera's usual side a little clearer
                float r = RailRadius + 0.9f + (float)rng.NextDouble() * 4.5f;
                Vector3 p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                var body = new GameObject("Spectator").transform;
                body.SetParent(g, false);
                body.localPosition = p;
                body.localRotation = Quaternion.LookRotation(-new Vector3(p.x, 0f, p.z), Vector3.up);
                Color tone = tones[rng.Next(tones.Length)];
                float hgt = Mathf.Lerp(1.6f, 1.9f, (float)rng.NextDouble());
                var torso = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                torso.name = "Body";
                DestroyImmediate(torso.GetComponent<Collider>());
                torso.transform.SetParent(body, false);
                torso.transform.localPosition = new Vector3(0f, hgt * 0.42f, 0f);
                torso.transform.localScale = new Vector3(0.5f, hgt * 0.42f, 0.34f);
                torso.GetComponent<MeshRenderer>().sharedMaterial = IronFaunaMaterials.GetTerrain(tone);
                var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                head.name = "Head";
                DestroyImmediate(head.GetComponent<Collider>());
                head.transform.SetParent(body, false);
                head.transform.localPosition = new Vector3(0f, hgt * 0.9f, 0f);
                head.transform.localScale = Vector3.one * 0.26f;
                head.GetComponent<MeshRenderer>().sharedMaterial = IronFaunaMaterials.GetTerrain(tone);
                if (rng.NextDouble() < 0.3)   // a phone up, filming
                    Box(body, "Phone", new Vector3(0.18f, hgt * 0.86f, 0.22f), new Vector3(0.07f, 0.13f, 0.01f), IronFaunaPalette.CoachTablet, false, true);
                _crowd.Add((body, (float)rng.NextDouble() * 6.28f, p));
            }
        }

        private void BuildTruss()
        {
            var g = Group("LightRig");
            const float y = 11.8f;
            float s = RingHalf + 0.6f;
            for (int k = 0; k < 4; k++)
            {
                Quaternion r = Quaternion.Euler(0f, k * 90f, 0f);
                Vector3 n = r * Vector3.forward;
                Box(g, "Truss", n * s + Vector3.up * y, new Vector3(s * 2f + 0.4f, 0.32f, 0.32f), IronFaunaPalette.SteelDark, false, false, r);
                Box(g, "TrussLow", n * s + Vector3.up * (y - 0.45f), new Vector3(s * 2f + 0.4f, 0.12f, 0.12f), IronFaunaPalette.GunmetalFrame, false, false, r);
            }
            // chains up into the dark
            for (int c = 0; c < 4; c++)
            {
                var d = Corners[c] * s;
                Box(g, "Chain", new Vector3(d.x, y + 1.6f, d.y), new Vector3(0.06f, 3.2f, 0.06f), IronFaunaPalette.SteelBlack, false);
            }
            // four tungsten spots on the truss corners, aimed at the deck
            for (int c = 0; c < 4; c++)
            {
                var d = Corners[c] * s;
                Vector3 p = new Vector3(d.x, y - 0.3f, d.y);
                Box(g, "SpotCan", p, new Vector3(0.45f, 0.55f, 0.45f), IronFaunaPalette.SteelBlack, false);
                Box(g, "SpotLens", p + Vector3.down * 0.29f, new Vector3(0.36f, 0.02f, 0.36f), IronFaunaPalette.PitSpot, false, true);
                var l = new GameObject("FightSpot").AddComponent<Light>();
                l.transform.SetParent(g, false);
                l.transform.localPosition = p + Vector3.down * 0.35f;
                l.transform.localRotation = Quaternion.LookRotation(new Vector3(-d.x * 0.55f, DeckTop - p.y, -d.y * 0.55f).normalized, Vector3.up);
                l.type = LightType.Spot;
                l.color = IronFaunaPalette.PitSpot;
                l.spotAngle = 62f;
                l.innerSpotAngle = 34f;
                l.range = 28f;
                l.intensity = c < 2 ? 42f : 28f;
                l.shadows = c == 0 ? LightShadows.Soft : LightShadows.None;
                _lights.Add(l);
                _fightSpots.Add((l, l.transform.localRotation, l.spotAngle, l.intensity));
            }
            // (no extra fill light: URP lights a renderer with 4 additional lights by default, the spots use them all;
            // the pit's trilight ambient keeps the robots' backs from going fully black)
            BuildScoreboard(g, y - 1.9f);
        }

        private void BuildScoreboard(Transform g, float y)
        {
            var board = new GameObject("Scoreboard").transform;
            _scoreboardGo = board.gameObject;
            board.SetParent(g, false);
            board.localPosition = new Vector3(0f, y, 0f);
            var cube = Box(board, "Housing", Vector3.zero, new Vector3(3.6f, 1.6f, 3.6f), IronFaunaPalette.SteelBlack, false);
            Matte(cube, IronFaunaPalette.SteelBlack);
            for (int f = 0; f < 4; f++)
            {
                Quaternion r = Quaternion.Euler(0f, f * 90f, 0f);
                Box(board, "Screen", r * new Vector3(0f, 0f, 1.81f), new Vector3(3.3f, 1.3f, 0.02f), IronFaunaPalette.UiPanel, false, false, r);
                var cgo = new GameObject("ScreenCanvas", typeof(RectTransform), typeof(Canvas));
                cgo.transform.SetParent(board, false);
                var canvas = cgo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                var rt = (RectTransform)cgo.transform;
                rt.sizeDelta = new Vector2(330f, 130f);
                rt.localScale = Vector3.one * 0.01f;
                rt.localRotation = r * Quaternion.Euler(0f, 180f, 0f);
                rt.localPosition = r * new Vector3(0f, 0f, 1.83f);
                var top = MenuUI.Label(rt, "IRON PIT", 46, IronFaunaPalette.HazardYellow, TextAnchor.MiddleCenter, FontStyle.Bold);
                MenuUI.Place(top.rectTransform, new Vector2(0f, 0.5f), Vector2.one, new Vector2(8f, 0f), new Vector2(-8f, -6f));
                top.supportRichText = false;
                MenuUI.Fit(top, 14);
                var bot = MenuUI.Label(rt, "SPARRING", 30, IronFaunaPalette.CyanEnergy, TextAnchor.MiddleCenter, FontStyle.Bold);
                MenuUI.Place(bot.rectTransform, Vector2.zero, new Vector2(1f, 0.5f), new Vector2(8f, 6f), new Vector2(-8f, 0f));
                bot.supportRichText = false;
                MenuUI.Fit(bot, 10);
                _boardTop.Add(top);
                _boardBottom.Add(bot);
            }
        }

        private void BuildDust()
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh == null) return;
            var go = new GameObject("SpotDust");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 4.5f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.12f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.06f);
            main.startColor = new ParticleSystem.MinMaxGradient(IronFaunaPalette.WithAlpha(IronFaunaPalette.PitSpot, 0.35f), IronFaunaPalette.WithAlpha(IronFaunaPalette.PitAmberLamp, 0.25f));
            main.maxParticles = 600;
            var em = ps.emission;
            em.rateOverTime = 55f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(RingHalf * 3f, 7f, RingHalf * 3f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.12f;
            noise.frequency = 0.25f;
            var rend = go.GetComponent<ParticleSystemRenderer>();
            var mat = new Material(sh) { name = "IF_PitDust", hideFlags = HideFlags.DontSave };
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 2f);   // additive
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.One);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.EnableKeyword("_BLENDMODE_ADD");
            mat.renderQueue = (int)RenderQueue.Transparent;
            var dot = LobbyIcons.Get(LobbyIcons.Icon.Dot).texture;
            mat.SetTexture("_BaseMap", dot);
            mat.mainTexture = dot;
            rend.sharedMaterial = mat;
            ps.Play();
        }
    }

    /// <summary>
    /// Code-driven "virtual cameras" for the pit (the project builds everything at runtime, so this stands in for a
    /// Cinemachine rig): a slow wide orbit, a side-on action shot that follows the bout, and a short push-in on a
    /// knockdown. The framing slides right so the ring sits beside the title menu column.
    /// </summary>
    public sealed class PitCameraDirector : MonoBehaviour
    {
        public Camera cam;
        public bool active;
        public float screenOffset = 3.2f;

        private enum Shot { Wide, Action, Focus }
        private Shot _shot = Shot.Wide;
        private float _shotT = 8f;
        private float _yaw = 200f;
        private Vector3 _pos, _look;
        private Transform _focus;
        private float _focusT;
        private readonly List<Transform> _subjects = new List<Transform>();

        public void SetSubjects(IEnumerable<Transform> subjects)
        {
            _subjects.Clear();
            if (subjects != null) foreach (var s in subjects) if (s != null) _subjects.Add(s);
        }

        /// <summary>Push in on one robot for a few seconds (knockdowns, reboots).</summary>
        public void Focus(Transform t, float seconds)
        {
            if (t == null) return;
            _focus = t;
            _focusT = seconds;
            _shot = Shot.Focus;
        }

        public void Snap()
        {
            Compute(out _pos, out _look, 0f);
            Apply();
        }

        private void LateUpdate()
        {
            if (!active || cam == null) return;
            float dt = Time.unscaledDeltaTime;
            _yaw += dt * (_shot == Shot.Wide ? 5f : 2.2f);
            if (_shot == Shot.Focus)
            {
                _focusT -= dt;
                if (_focusT <= 0f || _focus == null) { _shot = Shot.Wide; _shotT = 7f; }
            }
            else
            {
                _shotT -= dt;
                if (_shotT <= 0f)
                {
                    _shot = _shot == Shot.Wide && _subjects.Count >= 2 ? Shot.Action : Shot.Wide;
                    _shotT = _shot == Shot.Action ? Random.Range(9f, 13f) : Random.Range(7f, 10f);
                }
            }
            Compute(out Vector3 pos, out Vector3 look, dt);
            float k = 1f - Mathf.Exp(-(_shot == Shot.Focus ? 3.2f : 1.6f) * dt);
            _pos = Vector3.Lerp(_pos, pos, k);
            _look = Vector3.Lerp(_look, look, k);
            Apply();
        }

        private void Compute(out Vector3 pos, out Vector3 look, float dt)
        {
            Vector3 centre = new Vector3(0f, LobbyPitArena.DeckTop + 1.7f, 0f);
            if (_shot == Shot.Focus && _focus != null)
            {
                look = _focus.position + Vector3.up * 0.6f;
                Vector3 away = new Vector3(look.x, 0f, look.z);
                away = away.sqrMagnitude > 0.5f ? away.normalized : Quaternion.Euler(0f, _yaw, 0f) * Vector3.back;
                pos = look + Quaternion.Euler(0f, 35f, 0f) * away * 7.5f + Vector3.up * 2.2f;
                return;
            }
            if (_shot == Shot.Action && _subjects.Count >= 2)
            {
                Vector3 a = _subjects[0].position, b = _subjects[1].position;
                Vector3 mid = (a + b) * 0.5f;
                Vector3 axis = b - a;
                axis.y = 0f;
                Vector3 side = axis.sqrMagnitude > 0.01f ? Vector3.Cross(Vector3.up, axis.normalized) : Vector3.forward;
                // stay on the side of the ring the camera is already on
                if (Vector3.Dot(side, _pos - mid) < 0f) side = -side;
                look = new Vector3(mid.x, LobbyPitArena.DeckTop + 1.9f, mid.z);
                pos = look + side * 11.5f + Vector3.up * 2.4f;
                return;
            }
            look = centre;
            pos = centre + Quaternion.Euler(18f, _yaw, 0f) * new Vector3(0f, 0f, -19f);
        }

        private void Apply()
        {
            if (cam == null) return;
            var t = cam.transform;
            t.position = _pos;
            t.rotation = Quaternion.LookRotation(_look - _pos, Vector3.up);
            t.position -= t.right * screenOffset;
            cam.fieldOfView = 34f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 120f;
        }
    }
}
