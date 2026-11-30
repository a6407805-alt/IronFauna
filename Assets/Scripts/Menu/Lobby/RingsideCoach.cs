using UnityEngine;
using IronFauna.Clamshell;
using IronFauna.Core;

namespace IronFauna.Menu.Lobby
{
    /// <summary>
    /// A squad member's coach standing ringside in the pit: a simple code-built crew figure (jumpsuit in the pilot's
    /// COACH SUIT colour, headset, telemetry tablet) with procedural poses blended on the fly:
    /// idle breathing, checking the tablet, leaning on the ropes / railing, cheering heavy hits, hands-on-head when
    /// their robot goes down, clapping. Carries a <see cref="CoachWorldSpaceBillboard"/> nameplate.
    /// </summary>
    public sealed class RingsideCoach : MonoBehaviour
    {
        public enum Mood { Idle, Tablet, Lean, Cheer, Dejected, Clap, Computer, Showcase }

        public int memberId = -1;
        public CoachWorldSpaceBillboard Plate { get; private set; }
        public Mood mood = Mood.Idle;
        /// <summary>Something to look at (their robot, the ring centre).</summary>
        public Transform lookAt;

        private Transform _hips, _spine, _head, _shL, _elL, _shR, _elR, _thL, _knL, _thR, _knR, _tablet;
        private float _moodT;          // a timed reaction runs this long before falling back to the base mood
        private Mood _baseMood = Mood.Idle;
        private float _seed;
        private float _hipsY;

        // current blended angles
        private Vector3 _aSpine, _aHead, _aShL, _aShR;
        private float _aElL, _aElR, _hop, _tabletOn;

        public static RingsideCoach Create(Transform parent, Vector3 pos, float yaw, int suit, int skin, Color corner,
            int hat = 0, int eyewear = 0, int gear = 0, int accent = 0, bool withPlate = true)
        {
            var go = new GameObject("RingsideCoach");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var c = go.AddComponent<RingsideCoach>();
            c.Build(suit, skin, hat, eyewear, gear, accent);
            if (withPlate) c.Plate = CoachWorldSpaceBillboard.Create(go.transform, corner);
            return c;
        }

        /// <summary>Rebuilds the Coach's 3D appearance in-place (for live Coach Studio & Trade Desk updates).</summary>
        public void RebuildLook(int suit, int skin, int hat, int eyewear, int gear, int accent)
        {
            if (_hips != null) Destroy(_hips.gameObject);
            Build(suit, skin, hat, eyewear, gear, accent);
        }

        /// <summary>The resting pose between reactions.</summary>
        public void SetBaseMood(Mood m) => _baseMood = m;

        /// <summary>A reaction for a few seconds (cheer, dejected, clap), then back to the base mood.</summary>
        public void React(Mood m, float seconds)
        {
            if (_moodT > 0f && mood == Mood.Cheer && m == Mood.Clap) return;   // don't downgrade a big cheer
            mood = m;
            _moodT = seconds;
        }

        // ------------------------------------------------------------------ figure
        private void Build(int suit, int skin, int hat, int eyewear, int gear, int accent)
        {
            _seed = Random.Range(0f, 100f);
            Color suitCol = IronFaunaPalette.CoachSuits[Mathf.Abs(suit) % IronFaunaPalette.CoachSuits.Length];
            Color suitDark = IronFaunaPalette.Lerp(suitCol, IronFaunaPalette.SteelBlack, 0.45f);
            Color skinCol = IronFaunaPalette.CoachSkins[Mathf.Abs(skin) % IronFaunaPalette.CoachSkins.Length];
            Color accentCol = IronFaunaPalette.CoachAccents[Mathf.Abs(accent) % IronFaunaPalette.CoachAccents.Length];
            int hatStyle = Mathf.Abs(hat) % IronFaunaPalette.CoachHatNames.Length;
            int eyeStyle = Mathf.Abs(eyewear) % IronFaunaPalette.CoachEyewearNames.Length;
            int gearStyle = Mathf.Abs(gear) % IronFaunaPalette.CoachGearNames.Length;

            _hipsY = 0.96f;
            _hips = Joint(transform, "Hips", new Vector3(0f, _hipsY, 0f));
            Limb(_hips, "Pelvis", new Vector3(0f, 0f, 0f), new Vector3(0.34f, 0.16f, 0.22f), suitDark, PrimitiveType.Cube);
            Limb(_hips, "Belt", new Vector3(0f, 0.06f, 0f), new Vector3(0.36f, 0.06f, 0.24f), IronFaunaPalette.CoachBoots, PrimitiveType.Cube);
            Limb(_hips, "BeltBuckle", new Vector3(0f, 0.06f, 0.125f), new Vector3(0.08f, 0.05f, 0.02f), accentCol, PrimitiveType.Cube);

            _spine = Joint(_hips, "Spine", new Vector3(0f, 0.06f, 0f));
            Limb(_spine, "Torso", new Vector3(0f, 0.27f, 0f), new Vector3(0.38f, 0.27f, 0.24f), suitCol, PrimitiveType.Capsule);

            // Outerwear / Gear customization
            if (gearStyle == 0) // Pit Vest
            {
                Limb(_spine, "Vest", new Vector3(0f, 0.34f, 0.04f), new Vector3(0.41f, 0.27f, 0.21f), suitDark, PrimitiveType.Cube);
                Limb(_spine, "Patch", new Vector3(0.11f, 0.42f, 0.15f), new Vector3(0.09f, 0.05f, 0.015f), accentCol, PrimitiveType.Cube);
            }
            else if (gearStyle == 1) // Armored Shoulders
            {
                Limb(_spine, "ChestPlate", new Vector3(0f, 0.36f, 0.06f), new Vector3(0.40f, 0.24f, 0.20f), IronFaunaPalette.GunmetalFrame, PrimitiveType.Cube);
                Limb(_spine, "PauldronL", new Vector3(-0.27f, 0.49f, 0f), new Vector3(0.17f, 0.13f, 0.19f), accentCol, PrimitiveType.Cube);
                Limb(_spine, "PauldronR", new Vector3(0.27f, 0.49f, 0f), new Vector3(0.17f, 0.13f, 0.19f), accentCol, PrimitiveType.Cube);
            }
            else if (gearStyle == 2) // Tech Pack
            {
                Limb(_spine, "Vest", new Vector3(0f, 0.34f, 0.02f), new Vector3(0.39f, 0.26f, 0.20f), suitDark, PrimitiveType.Cube);
                Limb(_spine, "Backpack", new Vector3(0f, 0.34f, -0.17f), new Vector3(0.30f, 0.34f, 0.14f), IronFaunaPalette.DarkIron, PrimitiveType.Cube);
                var core = Limb(_spine, "PackCore", new Vector3(0f, 0.38f, -0.25f), new Vector3(0.10f, 0.12f, 0.03f), accentCol, PrimitiveType.Cube);
                core.GetComponent<MeshRenderer>().sharedMaterial = IronFaunaMaterials.Get(accentCol, true, true);
                Limb(_spine, "PackAnt", new Vector3(0.11f, 0.62f, -0.17f), new Vector3(0.02f, 0.32f, 0.02f), IronFaunaPalette.SteelBare, PrimitiveType.Cube);
            }
            else if (gearStyle == 3) // Safety Harness
            {
                Limb(_spine, "StrapL", new Vector3(-0.11f, 0.34f, 0.01f), new Vector3(0.06f, 0.38f, 0.26f), accentCol, PrimitiveType.Cube);
                Limb(_spine, "StrapR", new Vector3(0.11f, 0.34f, 0.01f), new Vector3(0.06f, 0.38f, 0.26f), accentCol, PrimitiveType.Cube);
                Limb(_spine, "CrossStrap", new Vector3(0f, 0.28f, 0.01f), new Vector3(0.41f, 0.06f, 0.26f), accentCol, PrimitiveType.Cube);
            }
            else // Heavy Trench Collar
            {
                Limb(_spine, "CoatTorso", new Vector3(0f, 0.32f, 0.01f), new Vector3(0.43f, 0.34f, 0.26f), suitDark, PrimitiveType.Cube);
                Limb(_spine, "HighCollar", new Vector3(0f, 0.56f, -0.02f), new Vector3(0.32f, 0.12f, 0.24f), suitCol, PrimitiveType.Cube);
                Limb(_spine, "CollarTrim", new Vector3(0f, 0.57f, 0.11f), new Vector3(0.24f, 0.04f, 0.02f), accentCol, PrimitiveType.Cube);
            }

            _head = Joint(_spine, "Neck", new Vector3(0f, 0.58f, 0f));
            Limb(_head, "Neck", new Vector3(0f, 0.04f, 0f), new Vector3(0.1f, 0.06f, 0.1f), skinCol, PrimitiveType.Cylinder);
            Limb(_head, "Head", new Vector3(0f, 0.17f, 0.01f), new Vector3(0.2f, 0.24f, 0.22f), skinCol, PrimitiveType.Sphere);

            // Headgear / Hat customization
            if (hatStyle == 0) // Pit Baseball Cap
            {
                Limb(_head, "Cap", new Vector3(0f, 0.25f, 0f), new Vector3(0.215f, 0.10f, 0.23f), suitDark, PrimitiveType.Sphere);
                Limb(_head, "Brim", new Vector3(0f, 0.245f, 0.12f), new Vector3(0.18f, 0.02f, 0.11f), accentCol, PrimitiveType.Cube);
            }
            else if (hatStyle == 1) // Welding Mask (pushed up on brow or visor face)
            {
                Limb(_head, "WeldShell", new Vector3(0f, 0.20f, 0.05f), new Vector3(0.25f, 0.24f, 0.20f), IronFaunaPalette.DarkIron, PrimitiveType.Cube);
                var slit = Limb(_head, "WeldSlit", new Vector3(0f, 0.21f, 0.155f), new Vector3(0.16f, 0.05f, 0.02f), accentCol, PrimitiveType.Cube);
                slit.GetComponent<MeshRenderer>().sharedMaterial = IronFaunaMaterials.Get(accentCol, true, true);
            }
            else if (hatStyle == 2) // Knit Beanie
            {
                Limb(_head, "Beanie", new Vector3(0f, 0.27f, -0.01f), new Vector3(0.22f, 0.14f, 0.23f), accentCol, PrimitiveType.Sphere);
                Limb(_head, "BeanieRim", new Vector3(0f, 0.235f, 0.01f), new Vector3(0.225f, 0.05f, 0.235f), suitDark, PrimitiveType.Cylinder);
            }
            else if (hatStyle == 3) // Cyber Visor Helm
            {
                Limb(_head, "CyberHelm", new Vector3(0f, 0.21f, 0f), new Vector3(0.24f, 0.25f, 0.25f), IronFaunaPalette.GunmetalFrame, PrimitiveType.Sphere);
                var band = Limb(_head, "CyberBand", new Vector3(0f, 0.20f, 0.10f), new Vector3(0.22f, 0.07f, 0.08f), accentCol, PrimitiveType.Cube);
                band.GetComponent<MeshRenderer>().sharedMaterial = IronFaunaMaterials.Get(accentCol, true, true);
            }
            else if (hatStyle == 4) // Industrial Hard Hat
            {
                Limb(_head, "HardHatDome", new Vector3(0f, 0.26f, 0f), new Vector3(0.24f, 0.13f, 0.25f), accentCol, PrimitiveType.Sphere);
                Limb(_head, "HardHatRidge", new Vector3(0f, 0.31f, 0f), new Vector3(0.05f, 0.06f, 0.23f), accentCol, PrimitiveType.Cube);
                Limb(_head, "HardHatBrim", new Vector3(0f, 0.235f, 0.03f), new Vector3(0.26f, 0.025f, 0.29f), accentCol, PrimitiveType.Cylinder);
            }
            // Headset always stays on (fits arena coach vibe!)
            Limb(_head, "Headset", new Vector3(0f, 0.18f, 0f), new Vector3(0.24f, 0.06f, 0.06f), IronFaunaPalette.CoachBoots, PrimitiveType.Cube);
            Limb(_head, "MicBoom", new Vector3(0.09f, 0.12f, 0.09f), new Vector3(0.015f, 0.015f, 0.12f), IronFaunaPalette.CoachBoots, PrimitiveType.Cube);

            // Eyewear customization
            if (eyeStyle == 1) // Aviator Shades
            {
                Limb(_head, "Shades", new Vector3(0f, 0.19f, 0.115f), new Vector3(0.17f, 0.048f, 0.03f), IronFaunaPalette.SteelBlack, PrimitiveType.Cube);
            }
            else if (eyeStyle == 2) // Glowing Cyber Eye
            {
                Limb(_head, "EyeHousing", new Vector3(0.045f, 0.19f, 0.11f), new Vector3(0.06f, 0.06f, 0.03f), IronFaunaPalette.DarkIron, PrimitiveType.Cube);
                var eye = Limb(_head, "CyberPupil", new Vector3(0.045f, 0.19f, 0.128f), new Vector3(0.035f, 0.035f, 0.015f), accentCol, PrimitiveType.Sphere);
                eye.GetComponent<MeshRenderer>().sharedMaterial = IronFaunaMaterials.Get(accentCol, true, true);
            }
            else if (eyeStyle == 3) // Welding Goggles
            {
                Limb(_head, "GoggleL", new Vector3(-0.045f, 0.195f, 0.11f), new Vector3(0.065f, 0.065f, 0.045f), IronFaunaPalette.CopperCoil, PrimitiveType.Cylinder);
                Limb(_head, "GoggleR", new Vector3(0.045f, 0.195f, 0.11f), new Vector3(0.065f, 0.065f, 0.045f), IronFaunaPalette.CopperCoil, PrimitiveType.Cylinder);
                var lL = Limb(_head, "LensL", new Vector3(-0.045f, 0.195f, 0.132f), new Vector3(0.045f, 0.045f, 0.015f), accentCol, PrimitiveType.Sphere);
                var lR = Limb(_head, "LensR", new Vector3(0.045f, 0.195f, 0.132f), new Vector3(0.045f, 0.045f, 0.015f), accentCol, PrimitiveType.Sphere);
                lL.GetComponent<MeshRenderer>().sharedMaterial = IronFaunaMaterials.Get(accentCol, true, true);
                lR.GetComponent<MeshRenderer>().sharedMaterial = IronFaunaMaterials.Get(accentCol, true, true);
            }
            else if (eyeStyle == 4) // Wide AR Visor
            {
                var visor = Limb(_head, "ARVisor", new Vector3(0f, 0.19f, 0.115f), new Vector3(0.19f, 0.06f, 0.04f), accentCol, PrimitiveType.Cube);
                visor.GetComponent<MeshRenderer>().sharedMaterial = IronFaunaMaterials.Get(accentCol, true, true);
            }

            _shL = Joint(_spine, "ShoulderL", new Vector3(-0.23f, 0.48f, 0f));
            Limb(_shL, "UpperArm", new Vector3(0f, -0.15f, 0f), new Vector3(0.1f, 0.15f, 0.1f), suitCol, PrimitiveType.Capsule);
            _elL = Joint(_shL, "ElbowL", new Vector3(0f, -0.3f, 0f));
            Limb(_elL, "Forearm", new Vector3(0f, -0.13f, 0f), new Vector3(0.085f, 0.13f, 0.085f), suitCol, PrimitiveType.Capsule);
            Limb(_elL, "Glove", new Vector3(0f, -0.29f, 0f), new Vector3(0.09f, 0.09f, 0.09f), IronFaunaPalette.CoachBoots, PrimitiveType.Sphere);
            _shR = Joint(_spine, "ShoulderR", new Vector3(0.23f, 0.48f, 0f));
            Limb(_shR, "UpperArm", new Vector3(0f, -0.15f, 0f), new Vector3(0.1f, 0.15f, 0.1f), suitCol, PrimitiveType.Capsule);
            _elR = Joint(_shR, "ElbowR", new Vector3(0f, -0.3f, 0f));
            Limb(_elR, "Forearm", new Vector3(0f, -0.13f, 0f), new Vector3(0.085f, 0.13f, 0.085f), suitCol, PrimitiveType.Capsule);
            Limb(_elR, "Glove", new Vector3(0f, -0.29f, 0f), new Vector3(0.09f, 0.09f, 0.09f), IronFaunaPalette.CoachBoots, PrimitiveType.Sphere);

            // telemetry tablet in the left hand
            _tablet = Joint(_elL, "Tablet", new Vector3(0.02f, -0.3f, 0.06f));
            Limb(_tablet, "Body", Vector3.zero, new Vector3(0.24f, 0.012f, 0.17f), IronFaunaPalette.SteelBlack, PrimitiveType.Cube);
            var screen = Limb(_tablet, "Screen", new Vector3(0f, 0.008f, 0f), new Vector3(0.21f, 0.004f, 0.14f), IronFaunaPalette.CoachTablet, PrimitiveType.Cube);
            screen.GetComponent<MeshRenderer>().sharedMaterial = IronFaunaMaterials.Get(IronFaunaPalette.CoachTablet, true, true);

            _thL = Joint(_hips, "HipL", new Vector3(-0.1f, -0.04f, 0f));
            Limb(_thL, "Thigh", new Vector3(0f, -0.22f, 0f), new Vector3(0.14f, 0.22f, 0.14f), suitCol, PrimitiveType.Capsule);
            _knL = Joint(_thL, "KneeL", new Vector3(0f, -0.44f, 0f));
            Limb(_knL, "Shin", new Vector3(0f, -0.21f, 0f), new Vector3(0.115f, 0.21f, 0.115f), suitCol, PrimitiveType.Capsule);
            Limb(_knL, "Boot", new Vector3(0f, -0.44f, 0.05f), new Vector3(0.12f, 0.09f, 0.26f), IronFaunaPalette.CoachBoots, PrimitiveType.Cube);
            _thR = Joint(_hips, "HipR", new Vector3(0.1f, -0.04f, 0f));
            Limb(_thR, "Thigh", new Vector3(0f, -0.22f, 0f), new Vector3(0.14f, 0.22f, 0.14f), suitCol, PrimitiveType.Capsule);
            _knR = Joint(_thR, "KneeR", new Vector3(0f, -0.44f, 0f));
            Limb(_knR, "Shin", new Vector3(0f, -0.21f, 0f), new Vector3(0.115f, 0.21f, 0.115f), suitCol, PrimitiveType.Capsule);
            Limb(_knR, "Boot", new Vector3(0f, -0.44f, 0.05f), new Vector3(0.12f, 0.09f, 0.26f), IronFaunaPalette.CoachBoots, PrimitiveType.Cube);
        }

        private static Transform Joint(Transform parent, string name, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        private static GameObject Limb(Transform parent, string name, Vector3 pos, Vector3 scale, Color col, PrimitiveType shape)
        {
            var go = GameObject.CreatePrimitive(shape);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = shape == PrimitiveType.Capsule ? new Vector3(scale.x, scale.y, scale.z) : scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = IronFaunaMaterials.GetTerrain(col);
            return go;
        }

        // ------------------------------------------------------------------ poses
        private void Update()
        {
            float dt = Time.deltaTime;
            float t = Time.time + _seed;
            if (_moodT > 0f)
            {
                _moodT -= dt;
                if (_moodT <= 0f) mood = _baseMood;
            }
            else mood = _baseMood;

            Vector3 spine, head, shL, shR;
            float elL, elR, hop = 0f, tablet = 0f;
            switch (mood)
            {
                case Mood.Tablet:
                    spine = new Vector3(6f, 0f, 0f);
                    head = new Vector3(26f + Mathf.Sin(t * 0.7f) * 3f, Mathf.Sin(t * 0.4f) * 6f, 0f);
                    shL = new Vector3(-38f, 0f, -12f);
                    elL = -78f;
                    shR = new Vector3(-30f + Mathf.Sin(t * 2.3f) * 4f, -10f, 14f);
                    elR = -74f + Mathf.Max(0f, Mathf.Sin(t * 4.1f)) * 10f;   // tapping
                    tablet = 1f;
                    break;
                case Mood.Lean:
                    spine = new Vector3(20f + Mathf.Sin(t * 0.9f) * 2f, Mathf.Sin(t * 0.35f) * 5f, 0f);
                    head = new Vector3(-16f, Mathf.Sin(t * 0.5f) * 10f, 0f);
                    shL = new Vector3(-74f, 0f, -12f);
                    elL = -58f;
                    shR = new Vector3(-74f, 0f, 12f);
                    elR = -58f + Mathf.Sin(t * 1.7f) * 6f;
                    break;
                case Mood.Cheer:
                {
                    float pump = Mathf.Sin(t * 9f);
                    spine = new Vector3(-8f, 0f, Mathf.Sin(t * 4.5f) * 4f);
                    head = new Vector3(-14f, 0f, 0f);
                    shL = new Vector3(-160f + pump * 16f, 0f, -24f);
                    shR = new Vector3(-160f - pump * 16f, 0f, 24f);
                    elL = -24f;
                    elR = -24f;
                    hop = Mathf.Max(0f, Mathf.Sin(t * 9f)) * 0.07f;
                    break;
                }
                case Mood.Dejected:
                    spine = new Vector3(14f, 0f, 0f);
                    head = new Vector3(18f, Mathf.Sin(t * 1.3f) * 8f, 0f);
                    shL = new Vector3(-150f, 0f, -42f);
                    shR = new Vector3(-150f, 0f, 42f);
                    elL = -128f;
                    elR = -128f;
                    break;
                case Mood.Clap:
                {
                    float clap = Mathf.Abs(Mathf.Sin(t * 7f));
                    spine = new Vector3(4f, 0f, 0f);
                    head = new Vector3(-6f, 0f, 0f);
                    shL = new Vector3(-62f, 0f, -10f - clap * 22f);
                    shR = new Vector3(-62f, 0f, 10f + clap * 22f);
                    elL = -64f;
                    elR = -64f;
                    break;
                }
                case Mood.Computer:
                {
                    // Seated at the IronNet computer desk typing rapidly to trade parts!
                    float typeL = Mathf.Sin(t * 11f) * 6f;
                    float typeR = Mathf.Sin(t * 11f + 2.2f) * 6f;
                    spine = new Vector3(11f, Mathf.Sin(t * 0.5f) * 3f, 0f);
                    head = new Vector3(4f + Mathf.Sin(t * 1.1f) * 3f, Mathf.Sin(t * 0.65f) * 9f, 0f);
                    shL = new Vector3(-42f + typeL * 0.4f, 8f, -10f);
                    elL = -68f + typeL;
                    shR = new Vector3(-42f + typeR * 0.4f, -8f, 10f);
                    elR = -68f + typeR;
                    tablet = 0f;
                    break;
                }
                case Mood.Showcase:
                {
                    // Confident standing pose in the Coach Customization Studio
                    spine = new Vector3(-2f + Mathf.Sin(t * 1.1f) * 1.2f, Mathf.Sin(t * 0.4f) * 4f, 0f);
                    head = new Vector3(-2f, Mathf.Sin(t * 0.55f) * 10f, 0f);
                    shL = new Vector3(10f, 0f, -16f);
                    elL = -26f;
                    shR = new Vector3(10f, 0f, 16f);
                    elR = -26f;
                    tablet = 0f;
                    break;
                }
                default:
                    spine = new Vector3(2f + Mathf.Sin(t * 1.2f) * 1.5f, 0f, Mathf.Sin(t * 0.45f) * 2.5f);
                    head = new Vector3(Mathf.Sin(t * 0.6f) * 4f, Mathf.Sin(t * 0.3f) * 14f, 0f);
                    shL = new Vector3(6f, 0f, -9f);
                    shR = new Vector3(6f, 0f, 9f);
                    elL = -14f;
                    elR = -18f;
                    break;
            }

            // look at the action: turn the head (and a little of the spine) toward the target
            if (lookAt != null && mood != Mood.Tablet && mood != Mood.Dejected)
            {
                Vector3 local = transform.InverseTransformPoint(lookAt.position);
                float yaw = Mathf.Clamp(Mathf.Atan2(local.x, Mathf.Max(0.2f, local.z)) * Mathf.Rad2Deg, -55f, 55f);
                head.y = yaw * 0.7f;
                spine.y += yaw * 0.25f;
            }

            float k = 1f - Mathf.Exp(-9f * dt);
            _aSpine = Vector3.Lerp(_aSpine, spine, k);
            _aHead = Vector3.Lerp(_aHead, head, k);
            _aShL = Vector3.Lerp(_aShL, shL, k);
            _aShR = Vector3.Lerp(_aShR, shR, k);
            _aElL = Mathf.Lerp(_aElL, elL, k);
            _aElR = Mathf.Lerp(_aElR, elR, k);
            _hop = Mathf.Lerp(_hop, hop, 1f - Mathf.Exp(-20f * dt));
            _tabletOn = Mathf.MoveTowards(_tabletOn, tablet > 0.5f || mood == Mood.Idle ? 1f : 0f, dt * 4f);

            float breathe = Mathf.Sin(t * 1.25f) * 0.006f;
            float sway = mood == Mood.Computer ? 0f : Mathf.Sin(t * 0.45f) * 0.02f;
            float hipY = mood == Mood.Computer ? 0.56f : (_hipsY + breathe + _hop - (mood == Mood.Lean ? 0.03f : 0f));
            _hips.localPosition = new Vector3(sway, hipY, mood == Mood.Lean ? -0.06f : 0f);
            _hips.localRotation = Quaternion.Euler(0f, 0f, -sway * 60f);
            _spine.localRotation = Quaternion.Euler(_aSpine);
            _head.localRotation = Quaternion.Euler(_aHead);
            _shL.localRotation = Quaternion.Euler(_aShL);
            _shR.localRotation = Quaternion.Euler(_aShR);
            _elL.localRotation = Quaternion.Euler(_aElL, 0f, 0f);
            _elR.localRotation = Quaternion.Euler(_aElR, 0f, 0f);
            // legs: seated 90-deg bend at computer desk, or planted standing pose
            if (mood == Mood.Computer)
            {
                _thL.localRotation = Quaternion.Euler(-88f, -6f, 0f);
                _thR.localRotation = Quaternion.Euler(-88f, 6f, 0f);
                _knL.localRotation = Quaternion.Euler(88f, 0f, 0f);
                _knR.localRotation = Quaternion.Euler(88f, 0f, 0f);
            }
            else
            {
                float knee = mood == Mood.Lean ? 14f : mood == Mood.Cheer ? 10f : 4f;
                _thL.localRotation = Quaternion.Euler(-knee * 0.5f, 0f, sway * 50f);
                _thR.localRotation = Quaternion.Euler(-knee * 0.5f, 0f, sway * 50f);
                _knL.localRotation = Quaternion.Euler(knee, 0f, 0f);
                _knR.localRotation = Quaternion.Euler(knee, 0f, 0f);
            }
            // the tablet sits flat in the hand while checking it, tucked away otherwise
            if (_tablet != null)
            {
                bool hideTab = mood == Mood.Computer || mood == Mood.Showcase;
                _tablet.localRotation = Quaternion.Euler(Mathf.Lerp(0f, 64f, mood == Mood.Tablet ? 1f : 0f), 0f, 0f);
                _tablet.localScale = hideTab ? Vector3.zero : Vector3.one * Mathf.Clamp01(_tabletOn + 0.0001f);
            }
        }
    }
}
