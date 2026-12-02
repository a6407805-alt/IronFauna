using UnityEngine;

namespace IronFauna.Boxing
{
    /// <summary>
    /// Sparring partner: circles at the edge of range, steps in to throw short combinations, steps back out,
    /// reads the player's wind-ups (guard or slip after a human-ish reaction delay) and covers up when hurt.
    /// </summary>
    [RequireComponent(typeof(MechBoxer))]
    public class MechBoxerAI : MonoBehaviour
    {
        [Range(0f, 1f)] public float skill = 0.55f;
        /// <summary>0 = Bare-Frame Rookie (basic jabs/crosses/hooks only, no parries or limb tears) .. 4 = Full Mastery.</summary>
        [Range(0, 4)] public int moveTier = 4;
        public float idealRange = 2.7f;
        /// <summary>Keep this far inside the centre (half-size of the floor); &lt;= 0 uses the boxer's ring size.</summary>
        public float edgeHalfSize = 22f;
        [Tooltip("Title-screen sparring: boxing combos and kicks only, grabs become short clinches (no throws, finishers or limb tears)")]
        public bool sparring;

        private MechBoxer _me;
        private float _circleDir = 1f;
        private float _circleT;
        private float _thinkT;
        private float _guardT;
        private readonly System.Collections.Generic.Queue<PunchType> _combo = new System.Collections.Generic.Queue<PunchType>();
        private float _comboGap;
        private enum Mode { Circle, Engage, Retreat }
        private Mode _mode = Mode.Circle;
        private float _modeT;
        private float _grabT, _holdT, _crouchT;
        private int _readSerial = -1;
        private float _parryAt, _dodgeAt, _oppBlockT;
        private bool _holdActed;

        private static readonly PunchType[][] Combos =
        {
            new[] { PunchType.Jab },
            new[] { PunchType.Jab, PunchType.Jab },
            new[] { PunchType.Jab, PunchType.Cross },
            new[] { PunchType.Jab, PunchType.Cross, PunchType.Hook },
            new[] { PunchType.Cross, PunchType.Hook },
            new[] { PunchType.Hook, PunchType.Uppercut },
            new[] { PunchType.Jab, PunchType.Uppercut, PunchType.Hook },
            new[] { PunchType.Jab, PunchType.Roundhouse },
            new[] { PunchType.FrontKick },
            new[] { PunchType.Jab, PunchType.Cross, PunchType.SpinningBackfist },
            new[] { PunchType.FlyingKnee },
            new[] { PunchType.SupermanPunch, PunchType.Hook },
            new[] { PunchType.Elbow, PunchType.Uppercut },
            new[] { PunchType.LowCalfKick, PunchType.Cross, PunchType.QuestionMarkKick },
            new[] { PunchType.Jab, PunchType.TornadoKick },
            new[] { PunchType.CapoeiraSweep, PunchType.AxeKick },
            new[] { PunchType.DoubleLegTakedown },
            new[] { PunchType.ClinchKnee, PunchType.Elbow },
            new[] { PunchType.FlyingScissor, PunchType.Upkick },
        };

        private void Awake() => _me = GetComponent<MechBoxer>();

        private void Update()
        {
            var opp = _me.opponent;
            if (opp == null || _me.IsKO || opp.IsKO)
            {
                _me.intent.move = Vector2.zero;
                _me.intent.guard = false;
                return;
            }
            float dt = Time.deltaTime;
            Vector3 d = opp.transform.position - transform.position;
            d.y = 0f;
            float dist = d.magnitude;

            // ---------------- defence: read the wind-up, then parry, dodge or block on time (Souls-style)
            if (opp.Telegraphing && opp.PunchSerial != _readSerial && dist < 5.5f)
            {
                _readSerial = opp.PunchSerial;
                float reaction = Mathf.Lerp(0.3f, 0.12f, skill) + Random.Range(0f, 0.06f);
                float left = opp.WindupRemaining;
                if (left > reaction && !_me.Punching)
                {
                    float r = Random.value;
                    if (opp.StrikeUnblockable)
                    {
                        if (moveTier >= 1 && r < 0.15f + skill * 0.55f) { _dodgeAt = Mathf.Max(0.01f, left - 0.06f); }
                    }
                    else if (moveTier >= 2 && r < skill * 0.40f && _me.stamina > 10f)
                    {
                        // parry: unlocked from League 2+ (rookies in League 1 don't pro-parry your jabs!)
                        _parryAt = Mathf.Max(0.01f, left - 0.03f + Random.Range(-0.08f, 0.1f) * (1.1f - skill));
                        _guardT = 0f;
                    }
                    else if (moveTier >= 1 && r < skill * 0.35f + 0.14f + skill * 0.10f && _me.stamina > _me.dodgeCost)
                    {
                        _dodgeAt = Mathf.Max(0.01f, left - 0.05f);
                    }
                    else if (r < (moveTier == 0 ? 0.38f : 0.78f))
                    {
                        _guardT = left + 0.45f;
                    }
                }
                else if (_guardT > 0f) _guardT = Mathf.Max(_guardT, 0.5f);   // already covered: stay covered
            }
            if (_parryAt > 0f)
            {
                _parryAt -= dt;
                _guardT = 0f;
                if (_parryAt <= 0f) _guardT = 0.4f;
            }
            if (_dodgeAt > 0f)
            {
                _dodgeAt -= dt;
                if (_dodgeAt <= 0f) _me.intent.slip = Random.value < 0.5f ? -1 : 1;
            }
            // count how long the opponent turtles (a guard is beaten by a grab)
            _oppBlockT = opp.Blocking ? _oppBlockT + dt : 0f;
            float hurt = 1f - _me.health / _me.maxHealth;
            _guardT -= dt;
            _crouchT -= dt;
            if (_me.intent.sit && (dist > 4.5f || Random.value < 0.35f * dt)) _me.intent.sit = false;
            _me.intent.crouch = _crouchT > 0f;

            // ---------------- footwork modes
            _modeT -= dt;
            _circleT -= dt;
            if (_circleT <= 0f) { _circleDir = Random.value < 0.5f ? -1f : 1f; _circleT = Random.Range(0.8f, 2.2f); }
            if (_modeT <= 0f)
            {
                float r = Random.value;
                _mode = _me.Exhausted || _me.Stamina01 < 0.3f ? Mode.Retreat : r < 0.3f + skill * 0.12f ? Mode.Engage : (r < 0.85f ? Mode.Circle : Mode.Retreat);
                _modeT = _mode == Mode.Engage ? Random.Range(0.9f, 1.6f) : Random.Range(0.6f, 1.4f);
                if (_mode == Mode.Engage && _me.Stamina01 > 0.45f) QueueCombo();
            }

            Vector2 move = Vector2.zero;
            if (dist > 5.0f)
            {
                // Always sprint straight toward the opponent when separated so late-round duels close distance immediately!
                _mode = Mode.Engage;
                move.x = _circleDir * 0.14f;
                move.y = 1f;
            }
            else
            {
                switch (_mode)
                {
                    case Mode.Circle:
                        move.x = _circleDir * 0.8f;
                        move.y = Mathf.Clamp((dist - (idealRange + 0.6f)) * 1.2f, -1f, 1f);
                        break;
                    case Mode.Engage:
                        move.x = _circleDir * 0.25f;
                        move.y = Mathf.Clamp((dist - (idealRange - 0.25f)) * 1.6f, -1f, 1f);
                        break;
                    case Mode.Retreat:
                        move.x = _circleDir * 0.6f;
                        move.y = -0.9f;
                        break;
                }
            }
            // keep off the ropes / cliff edge
            Vector3 p = transform.position;
            float edge = edgeHalfSize > 0f ? edgeHalfSize : _me.ringHalfSize - 1.2f;
            Vector3 oppFwd = dist > 0.01f ? d / dist : transform.forward;
            Vector3 oppRight = Vector3.Cross(Vector3.up, oppFwd);
            Vector3 worldWish = oppRight * move.x + oppFwd * move.y;
            if (p.x * p.x + p.z * p.z > edge * edge * 0.75f)
            {
                Vector3 toCentre = -new Vector3(p.x, 0f, p.z).normalized;
                worldWish = Vector3.Lerp(worldWish, toCentre, 0.65f);
            }

            if (_me.moveReference != null)
            {
                // Convert desired world direction into camera-relative input frame (for Player 1 Auto-Pilot!)
                Vector3 refFwd = Vector3.ProjectOnPlane(_me.moveReference.forward, Vector3.up).normalized;
                Vector3 refRight = Vector3.Cross(Vector3.up, refFwd);
                move = new Vector2(Vector3.Dot(worldWish, refRight), Vector3.Dot(worldWish, refFwd));
            }
            else
            {
                move = new Vector2(Vector3.Dot(worldWish, oppRight), Vector3.Dot(worldWish, oppFwd));
            }
            _me.intent.move = Vector2.ClampMagnitude(move, 1f);
            _me.intent.sprint = dist > 4.8f && !_me.Punching;

            // ---------------- offence
            _comboGap -= dt;
            bool rested = _me.Stamina01 > 0.45f && !_me.Exhausted;
            // punish: a whiffed or blocked blow, a stagger or a broken guard is an opening; a parry earns a riposte
            if (!_me.Punching && _parryAt <= 0f && dist < idealRange + 0.6f && !_me.Exhausted && _comboGap <= 0f)
            {
                if (_me.RiposteReady)
                {
                    _combo.Clear();
                    _me.intent.punch = _me.LegsLeft == 2 && Random.value < 0.5f ? PunchType.Roundhouse : PunchType.Haymaker;
                    _comboGap = 0.4f;
                }
                else if ((opp.InRecovery || opp.Staggered || opp.GuardBroken) && Random.value < 0.35f + skill * 0.6f)
                {
                    _combo.Clear();
                    _combo.Enqueue(opp.GuardBroken ? PunchType.Cross : PunchType.Jab);
                    if (_me.Stamina01 > 0.5f) _combo.Enqueue(PunchType.Hook);
                    _guardT = 0f;
                }
            }
            if (!rested && _combo.Count > 0 && !_me.Punching) _combo.Clear();   // out of breath: stop swinging, back off
            if (_combo.Count > 0 && dist < idealRange + 0.35f && _comboGap <= 0f && !_me.Punching && _guardT <= 0f && _parryAt <= 0f)
            {
                _me.intent.punch = _combo.Dequeue();
                _comboGap = Random.Range(0.08f, 0.2f);
                if (_combo.Count == 0) { _mode = Mode.Retreat; _modeT = Random.Range(0.5f, 0.9f); }
            }
            // patient: open up now and then when rested and in range; a turtling opponent gets grabbed
            _thinkT -= dt;
            if (_thinkT <= 0f)
            {
                _thinkT = 0.3f;
                if (rested && !opp.Punching && dist < idealRange + 0.2f && _combo.Count == 0 && Random.value < 0.1f + skill * 0.12f) QueueCombo();
                if (_oppBlockT > 0.7f && rested && dist < idealRange + 0.4f && !_me.holding && Random.value < 0.3f + skill * 0.4f)
                {
                    _grabT = Random.Range(0.8f, 1.4f);
                    _holdT = 0f;
                    _holdActed = false;
                }
            }

            // grapples: unlocked from moveTier >= 1 (League 1 R1-R2 rookies stick to raw fist-fighting!)
            _grabT -= dt;
            if (moveTier >= 1 && _grabT <= 0f && !_me.Punching && !_me.holding && rested && dist < idealRange + 0.6f && _combo.Count == 0 && Random.value < (0.02f + skill * 0.04f) * dt * 4f)
            {
                _grabT = Random.Range(1.2f, 2.4f);
                _holdT = 0f;
                _holdActed = false;
            }
            if (_me.holding)
            {
                _holdT += dt;
                if (sparring || moveTier == 0)
                {
                    // clinch: tie up, then break apart cleanly
                    if (!_holdActed && _holdT > Random.Range(0.5f, 0.9f)) { _holdActed = true; _grabT = Mathf.Max(_grabT, 0.9f); }
                    if (_holdActed && _holdT > 1.3f) _grabT = 0f;
                }
                else if (!_holdActed && _holdT > Random.Range(0.45f, 1.05f))
                {
                    _holdActed = true;
                    float r = Random.value;
                    if (moveTier == 1)
                    {
                        // Street brawler: simple push throw only (no piledrivers or limb tears!)
                        _me.intent.punch = PunchType.Jab;
                        _grabT = 0f;
                    }
                    else if (moveTier == 2)
                    {
                        // Circuit fighter: throws & chokeslam / powerbomb, rare tears
                        if (r < 0.40f) { _me.intent.punch = PunchType.Jab; _grabT = 0f; }
                        else if (r < 0.72f) { _grabT = Mathf.Max(_grabT, 1.8f); _me.intent.punch = PunchType.Uppercut; }
                        else { _grabT = Mathf.Max(_grabT, 1.8f); _me.intent.punch = PunchType.Hook; }
                    }
                    else
                    {
                        if (r >= 0.18f) _grabT = Mathf.Max(_grabT, 2.1f);               // keep hold long enough to finish the move
                        if (r < 0.18f) _grabT = 0f;                                    // let go = throw
                        else if (r < 0.30f) _me.intent.punch = PunchType.Jab;           // throw
                        else if (r < 0.42f) _me.intent.punch = PunchType.Uppercut;      // powerbomb
                        else if (r < 0.52f) _me.intent.punch = PunchType.Hook;          // chokeslam
                        else if (r < 0.60f) _me.intent.punch = PunchType.FrontKick;     // piledriver
                        else if (r < 0.68f) _me.intent.punch = PunchType.Roundhouse;    // giant swing
                        else if (r < 0.84f) _me.intent.punch = PunchType.Cross;         // standing limb tear
                        else
                        {
                            // Jiu-Jitsu ground drag & joint crank on the floor!
                            _me.intent.sit = true;
                            _me.intent.punch = PunchType.Cross;
                        }
                    }
                }
                if (_holdActed && _holdT > 3.2f) { _grabT = 0f; _me.intent.sit = false; }   // finishers run up to ~1.7 s
            }
            else if (_grabT > 0f && _grabT < 0.4f) _grabT = 0f;
            if (sparring && _me.holding) { _me.intent.punch = PunchType.None; _me.intent.sit = false; }   // a clinch never becomes a finisher
            _me.intent.grab = _grabT > 0f;
            if (_me.intent.grab) _me.intent.move = _me.intent.sit ? new Vector2(0f, -1f) : new Vector2(0f, 1f);

            // hurt: covers up more often (sticky, so the guard does not flicker)
            if (hurt > 0.5f && !_me.Punching && _combo.Count == 0 && _guardT <= 0f && Random.value < hurt * 0.6f * dt) _guardT = Random.Range(0.5f, 1.1f);
            _me.intent.guard = _guardT > 0f;
        }

        private void QueueCombo()
        {
            _combo.Clear();
            var opp = _me != null ? _me.opponent : null;
            if (_me != null && _me.LegsLeft <= 1 && !_me.IsSeated && Random.value < 0.85f)
            {
                // With 0 or 1 leg left, usually rely on upper-body boxing/elbows/headbutts so we don't topple our only standing leg!
                PunchType[][] oneLegCombos =
                {
                    new[] { PunchType.Jab, PunchType.Cross, PunchType.Hook },
                    new[] { PunchType.Elbow, PunchType.Uppercut },
                    new[] { PunchType.SupermanPunch, PunchType.Hook },
                    new[] { PunchType.Headbutt, PunchType.Cross },
                };
                var oc = oneLegCombos[Random.Range(0, oneLegCombos.Length)];
                foreach (var p in oc) _combo.Enqueue(p);
                return;
            }
            if (opp != null && (opp.LegsLeft == 0 || opp.IsSeated || opp.suppressed) && _me.LegsLeft > 0)
            {
                // Against a downed, seated, or legless crawler: use low kicks, axe kicks, or ground-and-pound hooks!
                PunchType[][] groundCombos =
                {
                    new[] { PunchType.LowCalfKick, PunchType.AxeKick },
                    new[] { PunchType.CapoeiraSweep, PunchType.Uppercut },
                    new[] { PunchType.Hook, PunchType.Uppercut },
                    new[] { PunchType.FrontKick, PunchType.AxeKick },
                };
                var gc = groundCombos[Random.Range(0, groundCombos.Length)];
                foreach (var p in gc) _combo.Enqueue(p);
                return;
            }
            // Scale AI combo complexity with moveTier (0 = rookie punches only -> 4 = full martial arts arsenal!)
            int[] pool = sparring ? SparringCombos
                : moveTier <= 0 ? Tier0Combos
                : moveTier == 1 ? Tier1Combos
                : moveTier == 2 ? Tier2Combos
                : moveTier == 3 ? Tier3Combos
                : null;
            var c = pool != null ? Combos[pool[Random.Range(0, pool.Length)]] : Combos[Random.Range(0, Combos.Length)];
            foreach (var p in c) _combo.Enqueue(p);
        }

        // Progressive AI move tiers so rivals grow in abilities alongside the player!
        private static readonly int[] Tier0Combos = { 0, 1, 2, 4 };                                     // Bare rookie: jabs, crosses, hooks only
        private static readonly int[] Tier1Combos = { 0, 1, 2, 3, 4, 5, 7, 8 };                         // Street: adds uppercuts & basic kicks
        private static readonly int[] Tier2Combos = { 2, 3, 4, 5, 6, 7, 8, 9, 12, 17 };                 // Circuit: adds elbows, clinch knees, backfists
        private static readonly int[] Tier3Combos = { 3, 5, 6, 7, 9, 10, 11, 12, 13, 16, 17 };          // Titan: adds flying knee, superman, takedowns
        // boxing combos, teeps, roundhouses, elbows and clinch knees (no takedowns, flying or spinning moves)
        private static readonly int[] SparringCombos = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 12, 13, 17 };
    }
}
