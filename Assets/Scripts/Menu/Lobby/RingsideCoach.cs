using UnityEngine;
using IronFauna.Core;
using IronFauna.Pilots;

namespace IronFauna.Menu.Lobby
{
    /// <summary>
    /// A squad member's coach standing ringside in the pit: a sculpted figure from <see cref="CoachFigure"/> dressed in the
    /// pilot's coach-shop wardrobe (<see cref="CoachWardrobe"/>), carrying a telemetry tablet, with procedural poses blended on the fly:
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

        private Transform _body, _hips, _spine, _head, _shL, _elL, _shR, _elR, _thL, _knL, _thR, _knR, _tablet;
        private float _moodT;          // a timed reaction runs this long before falling back to the base mood
        private Mood _baseMood = Mood.Idle;
        private float _seed;
        private float _hipsY;

        // current blended angles
        private Vector3 _aSpine, _aHead, _aShL, _aShR;
        private float _aElL, _aElR, _hop, _tabletOn, _tabletUse;

        /// <summary>Legacy look options (remote squad members without a wardrobe, old call sites).</summary>
        public static RingsideCoach Create(Transform parent, Vector3 pos, float yaw, int suit, int skin, Color corner,
            int hat = 0, int eyewear = 0, int gear = 0, int accent = 0, bool withPlate = true)
            => Create(parent, pos, yaw, CoachWardrobe.Legacy(suit, skin, hat, eyewear, gear, accent), corner, withPlate);

        /// <summary>A pilot's coach dressed in their coach-shop wardrobe (optionally trying one item on).</summary>
        public static RingsideCoach Create(Transform parent, Vector3 pos, float yaw, PilotProfile pilot, Color corner, bool withPlate = true, CoachItem tryOn = null)
            => Create(parent, pos, yaw, pilot != null ? CoachWardrobe.Resolve(pilot, tryOn) : CoachWardrobe.Default(0, 0, 0), corner, withPlate);

        public static RingsideCoach Create(Transform parent, Vector3 pos, float yaw, CoachOutfit outfit, Color corner, bool withPlate = true)
        {
            var go = new GameObject("RingsideCoach");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var c = go.AddComponent<RingsideCoach>();
            c.Build(outfit);
            if (withPlate) c.Plate = CoachWorldSpaceBillboard.Create(go.transform, corner);
            return c;
        }

        /// <summary>Rebuilds the Coach's 3D appearance in-place (for live Coach Studio & Trade Desk updates).</summary>
        public void RebuildLook(int suit, int skin, int hat, int eyewear, int gear, int accent) => RebuildLook(CoachWardrobe.Legacy(suit, skin, hat, eyewear, gear, accent));

        public void RebuildLook(PilotProfile pilot, CoachItem tryOn = null) => RebuildLook(pilot != null ? CoachWardrobe.Resolve(pilot, tryOn) : CoachWardrobe.Default(0, 0, 0));

        public void RebuildLook(CoachOutfit outfit)
        {
            if (_body != null) Destroy(_body.gameObject);
            else if (_hips != null) Destroy(_hips.gameObject);
            Build(outfit);
        }

        /// <summary>The outfit currently worn (tier colour for podiums, stats readouts).</summary>
        public CoachOutfit Outfit { get; private set; }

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
        private void Build(CoachOutfit outfit)
        {
            if (_seed == 0f) _seed = Random.Range(1f, 100f);
            Outfit = outfit;
            _hipsY = 0.96f;
            var rig = CoachFigure.Build(transform, outfit);
            _body = rig.body;
            _hips = rig.hips; _spine = rig.spine; _head = rig.neck;
            _shL = rig.shL; _elL = rig.elL; _shR = rig.shR; _elR = rig.elR;
            _thL = rig.thL; _knL = rig.knL; _thR = rig.thR; _knR = rig.knR;
            _tablet = rig.tablet;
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
                // reading it: flat in the palm; otherwise carried upright along the forearm, gripped at the edge
                _tabletUse = Mathf.MoveTowards(_tabletUse, mood == Mood.Tablet ? 1f : 0f, dt * 3.5f);
                _tablet.localPosition = Vector3.Lerp(new Vector3(-0.034f, -0.335f, 0.02f), new Vector3(0.02f, -0.3f, 0.06f), _tabletUse);
                _tablet.localRotation = Quaternion.Slerp(Quaternion.Euler(0f, 0f, 90f), Quaternion.Euler(64f, 0f, 0f), _tabletUse);
                _tablet.localScale = hideTab ? Vector3.zero : Vector3.one * Mathf.Clamp01(_tabletOn + 0.0001f);
            }
        }
    }
}
