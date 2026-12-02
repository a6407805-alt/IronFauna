using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using IronFauna.Boxing;
using IronFauna.Clamshell;
using IronFauna.Combat;
using IronFauna.Core;
using IronFauna.Menu;
using IronFauna.Pilots;

namespace IronFauna.Brawl
{
    /// <summary>
    /// Live Wrestling Pin-Down (1-2-3 Pinfall!) and Custom 4-Slot Special Move Combat Engine
    /// integrated into MechBrawlMatch:
    ///   - Press 1 / 2 / 3 / 4 (or Gamepad D-Pad) to unleash any equipped Pro-Wrestling, Boxing,
    ///     Muay Thai, Karate/TKD, Judo/BJJ, Street, or Custom 3-Stage Special!
    ///   - Press E (or Gamepad Y/Triangle) near any downed opponent to drop into a physical
    ///     1... 2... 3!! WRESTLING PINFALL COVER with a live Kick-Out Struggle Bar!
    /// </summary>
    public partial class MechBrawlMatch
    {
        private sealed class ActiveSpecialSeq
        {
            public Fighter attacker;
            public Fighter target;
            public List<CombatMoveDef> stages = new List<CombatMoveDef>();
            public Color fxColor;
            public string displayName;
            public int stageIdx;
            public float stageT;
            public bool hoistApplied;
            public int hitsLanded;
        }

        private sealed class ActivePinState
        {
            public Fighter pinner;
            public Fighter victim;
            public float elapsed;
            public int lastCountAnnounced; // 0, 1, 2, 3
            public float escapeMeter;      // 0..1 — if reaches 1 before count 3, victim KICKS OUT!
            public Vector3 pinSpot;
        }

        private float _specialCooldown;
        private int _scrollAbilityIdx;
        private readonly List<string> _usableAbilitiesCache = new List<string>();
        private ActiveSpecialSeq _activeSpecial;
        private ActivePinState _activePin;

        // Floating Pin-Down prompt & center-screen 1-2-3 Pinfall Overlay (all abilities live in the unified bottom-left Scroll Wheel card!)
        private GameObject _pinPromptGo;
        private Text _pinPromptText;

        private GameObject _pinOverlayGo;
        private Text _pinCountBig;
        private Text _pinSubText;
        private RectTransform _pinEscapeFill;

        private void ResetWrestlingState()
        {
            _activeSpecial = null;
            _activePin = null;
            _specialCooldown = 0f;
            _scrollAbilityIdx = 0;
            if (_pinOverlayGo != null) _pinOverlayGo.SetActive(false);
            if (_pinPromptGo != null) _pinPromptGo.SetActive(false);
        }

        private void BuildSpecialBarHud(Transform root)
        {
            // Floating "[E] PIN DOWN!" callout pill at bottom-center when next to a downed opponent
            var pinPill = MenuUI.Panel(root, "PinPromptPill", IronFaunaPalette.WithAlpha(IronFaunaPalette.CrimsonFront, 0.92f));
            _pinPromptGo = pinPill.gameObject;
            MenuUI.Place(pinPill.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-220f, 36f), new Vector2(220f, 84f));
            _pinPromptText = MenuUI.Label(pinPill.transform, "[E] PIN DOWN! (1-2-3)", 22, IronFaunaPalette.HazardYellow, TextAnchor.MiddleCenter, FontStyle.Bold);
            MenuUI.Fill(_pinPromptText.rectTransform);
            _pinPromptGo.SetActive(false);

            // Dramatic Center-Screen 1-2-3 Pinfall Overlay
            var pinOv = MenuUI.Panel(root, "PinfallOverlay", IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.84f));
            _pinOverlayGo = pinOv.gameObject;
            MenuUI.Place(pinOv.rectTransform, new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.52f), new Vector2(-320f, -110f), new Vector2(320f, 110f));
            var pEdge = MenuUI.Panel(pinOv.transform, "PinEdge", IronFaunaPalette.HazardYellow);
            MenuUI.Place(pEdge.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -6f), Vector2.zero);

            _pinCountBig = MenuUI.Label(pinOv.transform, "PINFALL!!  1...", 52, IronFaunaPalette.HazardYellow, TextAnchor.MiddleCenter, FontStyle.Bold);
            MenuUI.Place(_pinCountBig.rectTransform, new Vector2(0f, 0.46f), Vector2.one, new Vector2(12f, 0f), new Vector2(-12f, -10f));
            MenuUI.Fit(_pinCountBig, 26);

            _pinSubText = MenuUI.Label(pinOv.transform, "KICK-OUT STRUGGLE", 20, IronFaunaPalette.UiText, TextAnchor.MiddleCenter, FontStyle.Bold);
            MenuUI.Place(_pinSubText.rectTransform, new Vector2(0f, 0.24f), new Vector2(1f, 0.46f), new Vector2(12f, 0f), new Vector2(-12f, 0f));
            MenuUI.Fit(_pinSubText, 13);

            var barBg = MenuUI.Panel(pinOv.transform, "EscapeBarBg", IronFaunaPalette.SteelBlack);
            MenuUI.Place(barBg.rectTransform, new Vector2(0.08f, 0.08f), new Vector2(0.92f, 0.22f), Vector2.zero, Vector2.zero);
            var barFill = MenuUI.Panel(barBg.transform, "EscapeBarFill", IronFaunaPalette.CyanEnergy);
            _pinEscapeFill = barFill.rectTransform;
            MenuUI.Place(_pinEscapeFill, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, Vector2.zero);

            _pinOverlayGo.SetActive(false);
        }

        /// <summary>
        /// Collects ALL owned Special Moves for this pilot into ONE unified scroll-wheel list,
        /// preserving the exact click-and-drag order configured in the Dojo!
        /// </summary>
        private List<string> BuildUsableAbilityList(PilotProfile pilot)
        {
            _usableAbilitiesCache.Clear();
            _usableAbilitiesCache.AddRange(PilotUpgrades.GetOrderedSpecialMoves(pilot));
            return _usableAbilitiesCache;
        }

        private void TickWrestlingAndSpecials(float dt)
        {
            if (_fighters.Count == 0) return;
            Fighter p1 = _fighters[0];
            if (p1 == null || !p1.player || p1.ragdoll == null) return;

            if (_specialCooldown > 0f) _specialCooldown = Mathf.Max(0f, _specialCooldown - dt);

            var pilot = p1.pilot ?? PilotStore.ForSlot(0);
            var abilities = BuildUsableAbilityList(pilot);
            if (_scrollAbilityIdx >= abilities.Count || _scrollAbilityIdx < 0) _scrollAbilityIdx = 0;

            // Mouse Scroll Wheel & Gamepad D-Pad Left/Right ALWAYS cycle your unified usable ability wheel!
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            var pad = Gamepad.current;
            if (abilities.Count > 1 && !MechBoxerPlayerInput.InputBlocked)
            {
                int delta = 0;
                if (mouse != null)
                {
                    float sc = mouse.scroll.ReadValue().y;
                    if (Mathf.Abs(sc) > 0.01f) delta = sc > 0f ? -1 : 1;
                }
                if (delta == 0 && pad != null)
                {
                    if (pad.dpad.right.wasPressedThisFrame) delta = 1;
                    else if (pad.dpad.left.wasPressedThisFrame) delta = -1;
                }
                if (delta != 0)
                {
                    _scrollAbilityIdx = ((_scrollAbilityIdx + delta) % abilities.Count + abilities.Count) % abilities.Count;
                    UiSfx.Hover();
                }
            }

            // 1. Tick active Pin-Down 1-2-3 count!
            if (_activePin != null)
            {
                TickActivePin(dt);
            }
            else if (_activeSpecial != null)
            {
                // 2. Tick active Special Move / 3-Stage Custom Combo!
                TickActiveSpecial(dt);
            }
            else if (!p1.out_ && !p1.ragdoll.IsKO && !p1.ragdoll.IsDown && !IsRoundLocked && !MechBoxerPlayerInput.InputBlocked)
            {
                Fighter pinTarget = FindNearestDownedEnemy(p1, 3.9f);
                if (_pinPromptGo != null)
                {
                    _pinPromptGo.SetActive(pinTarget != null);
                    if (pinTarget != null && _pinPromptText != null)
                        _pinPromptText.text = $"[E] PIN {pinTarget.name}! (1-2-3)";
                }

                bool pinPressed = (kb != null && kb.eKey.wasPressedThisFrame)
                               || (pad != null && pad.buttonNorth.wasPressedThisFrame);
                if (pinPressed && pinTarget != null)
                {
                    StartWrestlingPin(p1, pinTarget);
                }
                else
                {
                    // SPACE (or Gamepad RT) triggers the currently scroll-selected ability!
                    bool triggerScrolled = (kb != null && kb.spaceKey.wasPressedThisFrame)
                                        || (pad != null && pad.rightTrigger.wasPressedThisFrame);
                    if (triggerScrolled && abilities.Count > 0)
                    {
                        TryLaunchSpecialById(p1, pilot, abilities[_scrollAbilityIdx]);
                    }
                    else if (kb != null)
                    {
                        // Optional 1-4 quick-pick shortcuts jump & launch top 4 favorites cleanly
                        int quick = kb.digit1Key.wasPressedThisFrame ? 0
                                  : kb.digit2Key.wasPressedThisFrame ? 1
                                  : kb.digit3Key.wasPressedThisFrame ? 2
                                  : kb.digit4Key.wasPressedThisFrame ? 3 : -1;
                        if (quick >= 0 && quick < abilities.Count)
                        {
                            _scrollAbilityIdx = quick;
                            TryLaunchSpecialById(p1, pilot, abilities[quick]);
                        }
                    }
                }
            }
            else if (_pinPromptGo != null)
            {
                _pinPromptGo.SetActive(false);
            }
        }

        private Fighter FindNearestEnemy(Fighter attacker, float maxRange)
        {
            Fighter best = null;
            float bestD = maxRange * maxRange;
            Vector3 ap = attacker.ragdoll.Position;
            foreach (var f in _fighters)
            {
                if (f == null || f == attacker || f.out_ || f.ragdoll == null || f.ragdoll.IsKO) continue;
                if (attacker.team > 0 && f.team == attacker.team) continue;
                float d = (f.ragdoll.Position - ap).sqrMagnitude;
                if (d < bestD) { bestD = d; best = f; }
            }
            return best;
        }

        private Fighter FindNearestDownedEnemy(Fighter attacker, float maxRange)
        {
            Fighter best = null;
            float bestD = maxRange * maxRange;
            Vector3 ap = attacker.ragdoll.Position;
            foreach (var f in _fighters)
            {
                if (f == null || f == attacker || f.out_ || f.ragdoll == null || f.ragdoll.IsKO) continue;
                if (attacker.team > 0 && f.team == attacker.team) continue;
                if (!f.ragdoll.IsDown) continue;
                float d = (f.ragdoll.Position - ap).sqrMagnitude;
                if (d < bestD) { bestD = d; best = f; }
            }
            return best;
        }

        private static PunchType FallbackPunchForAnim(MoveAnimKind anim)
        {
            switch (anim)
            {
                case MoveAnimKind.UppercutLaunch: return PunchType.Uppercut;
                case MoveAnimKind.FlurryCombo:    return PunchType.Hook;
                case MoveAnimKind.SpinKick:       return PunchType.TornadoKick;
                case MoveAnimKind.HighKick:       return PunchType.Roundhouse;
                case MoveAnimKind.FlyingKnee:     return PunchType.FlyingKnee;
                case MoveAnimKind.Dropkick:       return PunchType.RunningDropkick;
                case MoveAnimKind.LariatSpear:    return PunchType.Spear;
                default:                          return PunchType.Haymaker;
            }
        }

        private void TryLaunchSpecialById(Fighter attacker, PilotProfile pilot, string id)
        {
            if (_specialCooldown > 0f || string.IsNullOrEmpty(id)) return;

            var single = CombatMoveCatalog.Find(id);
            if (single == null) return;

            // Special case: Pinfall Cover
            if (single.isPinAction)
            {
                var downed = FindNearestDownedEnemy(attacker, 4.2f);
                if (downed != null) StartWrestlingPin(attacker, downed);
                else SpawnPopup(attacker.ragdoll.Position + Vector3.up * 2.2f, "KNOCK THEM DOWN TO PIN!", IronFaunaPalette.HazardYellow, 22);
                return;
            }

            // Online Client: forward the mapped physical special punch cleanly to Host via net intent!
            if (NetClient && attacker.ghost != null)
            {
                var pt = FallbackPunchForAnim(single.anim);
                var intent = attacker.ghost.intent;
                intent.punch = pt;
                attacker.ghost.intent = intent;
                attacker.ghost.netLastPunch = pt;
                attacker.ghost.netPunchSerial++;
                _specialCooldown = 1.6f;
                return;
            }

            float staCost = single.staminaCost;
            float reach = single.range + 1.8f;

            if (attacker.ghost != null && attacker.ghost.stamina < staCost)
            {
                SpawnPopup(attacker.ragdoll.Position + Vector3.up * 2.2f, $"NEED {Mathf.RoundToInt(staCost)} STAMINA", IronFaunaPalette.CrimsonFront, 22);
                return;
            }

            Fighter target = FindNearestEnemy(attacker, reach);
            if (target == null)
            {
                SpawnPopup(attacker.ragdoll.Position + Vector3.up * 2.2f, "MOVE CLOSER!", IronFaunaPalette.UiAccent, 22);
                return;
            }

            if (attacker.ghost != null) attacker.ghost.stamina = Mathf.Max(0f, attacker.ghost.stamina - staCost);
            _specialCooldown = 1.9f;

            var seq = new ActiveSpecialSeq
            {
                attacker = attacker,
                target = target,
                displayName = single.name,
                fxColor = CombatMoveCatalog.StyleColor(single.style),
            };
            seq.stages.Add(single);
            _activeSpecial = seq;
            Banner(seq.displayName + "!", 1.3f, true);
            BoxingSfx.Whoosh(0.9f);
        }

        private void TickActiveSpecial(float dt)
        {
            var seq = _activeSpecial;
            if (seq == null || seq.attacker == null || seq.target == null || seq.attacker.ragdoll.IsKO || seq.target.ragdoll.IsKO)
            {
                _activeSpecial = null;
                return;
            }

            var move = seq.stages[seq.stageIdx];
            bool isMulti = seq.stages.Count > 1;
            bool isSlam = move.anim == MoveAnimKind.SuplexThrow || move.anim == MoveAnimKind.PowerbombSlam
                       || move.anim == MoveAnimKind.PiledriverDrop || move.anim == MoveAnimKind.ChokeslamLift
                       || move.anim == MoveAnimKind.DDTSnap || move.anim == MoveAnimKind.BackbreakerRack;
            bool isFlurry = move.anim == MoveAnimKind.FlurryCombo || move.anim == MoveAnimKind.SubmissionLock;
            bool isDive = move.anim == MoveAnimKind.DivingDrop;

            seq.stageT += dt;
            Vector3 ap = seq.attacker.ragdoll.Position;
            Vector3 tp = seq.target.ragdoll.Position;
            Vector3 dir = new Vector3(tp.x - ap.x, 0f, tp.z - ap.z);
            float dist = dir.magnitude;
            Vector3 fwd = dist > 0.05f ? dir / dist : Vector3.forward;

            // Phase A: Lunge / Leap / Clinch Hoist!
            if (seq.stageT < 0.24f)
            {
                if (dist > 1.25f && seq.attacker.ghost != null)
                {
                    float rushSpd = (move.anim == MoveAnimKind.LariatSpear || move.anim == MoveAnimKind.Dropkick || isDive) ? 22f : 16f;
                    seq.attacker.ghost.transform.position = Vector3.MoveTowards(seq.attacker.ghost.transform.position, tp - fwd * 1.05f, rushSpd * dt);
                }
                if ((isSlam || isDive) && !seq.hoistApplied && seq.stageT > 0.07f)
                {
                    seq.hoistApplied = true;
                    if (isSlam)
                        seq.target.ragdoll.ApplySpecialImpact(seq.attacker.ragdoll, 0f, Vector3.up * 8.6f - fwd * 1.2f, 0.6f, seq.fxColor, null);
                    else
                        seq.attacker.ragdoll.ApplySpecialImpact(seq.attacker.ragdoll, 0f, Vector3.up * 8.2f + fwd * 3.5f, 0f, seq.fxColor, null);
                    BoxingSfx.Whoosh(1f);
                }
            }

            // Phase B: Archetype-specific multi-hit or single heavy impact!
            float dmgScale = !isMulti ? 1.0f : (seq.stageIdx == 0 ? 0.45f : seq.stageIdx == 1 ? 0.50f : 0.85f);
            bool lastStage = !isMulti || seq.stageIdx == seq.stages.Count - 1;

            if (isFlurry)
            {
                // 3 crisp rhythmic impacts (Dempsey Roll / Wing Chun / Clinch Knees / Submission torque cranks!)
                int wantHits = seq.stageT >= 0.42f ? 3 : seq.stageT >= 0.28f ? 2 : seq.stageT >= 0.14f ? 1 : 0;
                while (seq.hitsLanded < wantHits && !seq.target.ragdoll.IsKO)
                {
                    seq.hitsLanded++;
                    bool finalHit = seq.hitsLanded == 3;
                    float subDmg = (move.damage * dmgScale) * (finalHit ? 0.44f : 0.28f);
                    float kd = (finalHit && lastStage) ? move.knockdownSec : (move.isSubmission ? 1.2f : 0f);
                    Vector3 imp = move.isSubmission
                        ? Vector3.down * 6.5f
                        : (fwd * (finalHit ? move.knockback * 0.65f : 2.2f) + Vector3.up * (finalHit ? 3.2f : 0.8f));
                    seq.target.ragdoll.ApplySpecialImpact(seq.attacker.ragdoll, subDmg, imp, kd, seq.fxColor, finalHit ? move.name : null);
                    seq.attacker.damageDealt += subDmg;
                    _lastHitBy[seq.target.ragdoll] = (seq.attacker.ragdoll, Time.time);
                    BoxingSfx.Impact(finalHit ? 0.92f : 0.65f);
                    if (finalHit && move.setsUpPin && kd >= 3.2f && !seq.target.ragdoll.IsKO)
                        SpawnPopup(tp + Vector3.up * 2.5f, "PIN READY! PRESS [E]!", IronFaunaPalette.HazardYellow, 26);
                }
            }
            else if (seq.stageT >= 0.24f && seq.hitsLanded == 0)
            {
                seq.hitsLanded = 1;
                float dmg = move.damage * dmgScale;
                float kd = lastStage ? move.knockdownSec : 0.65f;
                Vector3 imp = isSlam
                    ? (fwd * (move.knockback * 0.42f) + Vector3.down * 13.5f)
                    : (fwd * (move.knockback * 0.78f) + Vector3.up * (move.upwardLift * 0.72f));

                seq.target.ragdoll.ApplySpecialImpact(seq.attacker.ragdoll, dmg, imp, kd, seq.fxColor, move.name);
                seq.attacker.damageDealt += dmg;
                _lastHitBy[seq.target.ragdoll] = (seq.attacker.ragdoll, Time.time);

                // Diving Drop (Frog Splash / Seismic Stomp) also hits any adjacent enemies with AoE mat shockwave!
                if (isDive)
                {
                    foreach (var other in _fighters)
                    {
                        if (other == null || other == seq.attacker || other == seq.target || other.out_ || other.ragdoll.IsKO) continue;
                        if (seq.attacker.team > 0 && other.team == seq.attacker.team) continue;
                        if ((other.ragdoll.Position - tp).sqrMagnitude < 16f)
                            other.ragdoll.ApplySpecialImpact(seq.attacker.ragdoll, dmg * 0.55f, Vector3.up * 4.5f, 3.0f, seq.fxColor, "SHOCKWAVE!");
                    }
                }

                BoxingSfx.Impact(Mathf.Clamp01(0.68f + dmg / 58f));
                BoxingFeel.SlowMo(0.52f, (isSlam || isDive) ? 0.16f : 0.08f);
                if (move.setsUpPin && kd >= 3.2f && !seq.target.ragdoll.IsKO)
                {
                    SpawnPopup(tp + Vector3.up * 2.5f, "SLAMMED! PRESS [E] TO PIN!", IronFaunaPalette.HazardYellow, 26);
                }
            }

            float stageDur = isFlurry ? 0.54f : (isMulti ? 0.42f : 0.48f);
            if (seq.stageT >= stageDur)
            {
                seq.stageIdx++;
                seq.stageT = 0f;
                seq.hoistApplied = false;
                seq.hitsLanded = 0;
                if (seq.stageIdx >= seq.stages.Count) _activeSpecial = null;
            }
        }

        // ------------------------------------------------------------------ WRESTLING 1-2-3 PIN-DOWN
        private void StartWrestlingPin(Fighter pinner, Fighter victim)
        {
            if (pinner == null || victim == null || victim.ragdoll.IsKO) return;
            _activePin = new ActivePinState
            {
                pinner = pinner,
                victim = victim,
                elapsed = 0f,
                lastCountAnnounced = 0,
                escapeMeter = 0f,
                pinSpot = victim.ragdoll.Position,
            };
            if (_pinPromptGo != null) _pinPromptGo.SetActive(false);
            if (_pinOverlayGo != null) _pinOverlayGo.SetActive(true);
            if (_pinCountBig != null) { _pinCountBig.text = "COVER PIN!!"; _pinCountBig.color = IronFaunaPalette.HazardYellow; }
            if (_pinSubText != null) _pinSubText.text = $"{pinner.name} PINS {victim.name}!";
            BoxingSfx.Impact(0.75f);
        }

        private void TickActivePin(float dt)
        {
            var pin = _activePin;
            if (pin == null || pin.pinner == null || pin.victim == null || pin.pinner.ragdoll.IsKO || pin.victim.ragdoll.IsKO)
            {
                EndPin();
                return;
            }

            pin.elapsed += dt;
            // Hold victim flat on the mat & keep pinner pressing down over them!
            pin.victim.ragdoll.HoldPinnedOnCanvas(pin.pinSpot);
            if (pin.pinner.ghost != null)
            {
                Vector3 holdPos = new Vector3(pin.pinSpot.x, pin.pinner.ghost.transform.position.y, pin.pinSpot.z);
                pin.pinner.ghost.transform.position = Vector3.Lerp(pin.pinner.ghost.transform.position, holdPos, 12f * dt);
            }

            // Compute Defender Kick-Out Struggle!
            float hp01 = Mathf.Clamp01(pin.victim.ragdoll.health / Mathf.Max(1f, pin.victim.ragdoll.maxHealth));
            if (pin.victim.player)
            {
                var kb = Keyboard.current;
                var pad = Gamepad.current;
                bool mash = (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.jKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame))
                         || (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.buttonWest.wasPressedThisFrame));
                if (mash) pin.escapeMeter += Mathf.Lerp(0.08f, 0.24f, hp01);
                if (_pinSubText != null) _pinSubText.text = "MASH [SPACE] TO KICK OUT!!";
            }
            else
            {
                // AI struggle rate scales strongly with remaining health:
                // >60% HP kicks out quickly; <28% HP struggles slowly so player scores clean 1-2-3 Pinfall!
                float aiRate = Mathf.Lerp(0.14f, 0.72f, hp01 * hp01) + Random.Range(-0.04f, 0.08f);
                pin.escapeMeter += Mathf.Max(0.06f, aiRate) * dt;
                if (_pinSubText != null) _pinSubText.text = $"{pin.victim.name} STRUGGLING ({Mathf.RoundToInt(hp01 * 100f)}% HULL)";
            }

            if (_pinEscapeFill != null)
                _pinEscapeFill.anchorMax = new Vector2(Mathf.Clamp01(pin.escapeMeter), 1f);

            // Check Kick-Out!
            if (pin.escapeMeter >= 1f)
            {
                int kickedAt = Mathf.Max(1, pin.lastCountAnnounced);
                Banner($"KICK OUT AT {kickedAt}!!", 1.8f, false);
                MechRagdoll.EmitShockwave(pin.pinSpot + Vector3.up * 0.5f, IronFaunaPalette.CyanEnergy, 1.3f);
                BoxingSfx.Impact(0.85f);
                // Burst pinner backward so defender can stand up
                Vector3 push = (pin.pinner.ragdoll.Position - pin.pinSpot).normalized;
                if (push.sqrMagnitude < 0.01f) push = Vector3.back;
                pin.pinner.ragdoll.ApplySpecialImpact(pin.victim.ragdoll, 0f, push * 7f + Vector3.up * 2f, 0f, IronFaunaPalette.CyanEnergy, "KICK OUT!");
                EndPin();
                return;
            }

            // Referee 1... 2... 3!! Count cadence
            int countNow = pin.elapsed >= 2.70f ? 3 : pin.elapsed >= 1.75f ? 2 : pin.elapsed >= 0.85f ? 1 : 0;
            if (countNow > pin.lastCountAnnounced)
            {
                pin.lastCountAnnounced = countNow;
                if (countNow == 1)
                {
                    if (_pinCountBig != null) { _pinCountBig.text = "ONE!!"; _pinCountBig.color = IronFaunaPalette.HazardYellow; }
                    BoxingSfx.Impact(0.80f);
                    MechRagdoll.EmitShockwave(pin.pinSpot + Vector3.up * 0.2f, IronFaunaPalette.HazardYellow, 0.9f);
                }
                else if (countNow == 2)
                {
                    if (_pinCountBig != null) { _pinCountBig.text = "TWO!!"; _pinCountBig.color = IronFaunaPalette.OrangeJointCore; }
                    BoxingSfx.Impact(0.95f);
                    BoxingFeel.SlowMo(0.65f, 0.16f);
                    MechRagdoll.EmitShockwave(pin.pinSpot + Vector3.up * 0.2f, IronFaunaPalette.OrangeJointCore, 1.15f);
                }
                else if (countNow == 3)
                {
                    if (_pinCountBig != null) { _pinCountBig.text = "THREE!! PINFALL!!"; _pinCountBig.color = IronFaunaPalette.PartyReady; }
                    BoxingSfx.AnnouncerBell();
                    MechRagdoll.EmitShockwave(pin.pinSpot + Vector3.up * 0.3f, IronFaunaPalette.RarityLegendary, 1.8f);
                    _lastHitBy[pin.victim.ragdoll] = (pin.pinner.ragdoll, Time.time);
                    pin.pinner.kos++;
                    pin.victim.ragdoll.ForcePinDefeat();
                    Banner($"1 - 2 - 3!!  {pin.pinner.name} WINS BY PINFALL!", 2.8f, true);
                    EndPin();
                }
            }
        }

        private void EndPin()
        {
            _activePin = null;
            if (_pinOverlayGo != null) _pinOverlayGo.SetActive(false);
        }

        private string AbilityLabelFor(PilotProfile pilot, string id, out float staCost)
        {
            staCost = 0f;
            var single = CombatMoveCatalog.Find(id);
            if (single != null)
            {
                staCost = single.staminaCost;
                return single.name;
            }
            return id ?? "";
        }

        /// <summary>Drives the ONE unified bottom-left Scroll-Wheel Ability Card with all unlocked/equipped moves & Custom Specials.</summary>
        private void UpdateUnifiedAbilityScrollHud()
        {
            if (_moveLabel == null || _fighters.Count == 0) return;
            var p1 = _fighters[0];
            var pilot = p1 != null ? (p1.pilot ?? PilotStore.ForSlot(0)) : PilotStore.ForSlot(0);
            var list = BuildUsableAbilityList(pilot);
            int n = list.Count;
            if (n == 0) return;
            int idx = ((_scrollAbilityIdx % n) + n) % n;

            string prev = n > 1 ? AbilityLabelFor(pilot, list[(idx - 1 + n) % n], out _) : "— BUY MORE IN DOJO —";
            string cur = AbilityLabelFor(pilot, list[idx], out float staCost);
            string next = n > 1 ? AbilityLabelFor(pilot, list[(idx + 1) % n], out _) : "— VISIT DOJO —";

            float curSta = p1 != null && p1.ghost != null ? p1.ghost.stamina : 0f;
            bool executing = _activeSpecial != null;
            bool cd = _specialCooldown > 0f;
            bool enough = curSta >= staCost;

            string curColor = executing ? "#FFC83A" : (cd ? "#8592A3" : (enough ? "#FFFFFF" : "#FF6464"));
            string statusTag = executing ? $"<color=#FFC83A>EXECUTING: {_activeSpecial.displayName}</color>"
                : cd ? $"<color=#8592A3>COOLDOWN {_specialCooldown:0.0}s · SCROLL ({idx + 1}/{n})</color>"
                : enough ? $"<color=#A9D4FF>SCROLL ({idx + 1}/{n}) · SPACE THROW · {Mathf.RoundToInt(staCost)} STA</color>"
                : $"<color=#FF6464>LOW STA ({Mathf.RoundToInt(staCost)}) · SCROLL ({idx + 1}/{n})</color>";

            _moveLabel.text = $"<size=14><color=#8592A3>{prev}</color></size>\n<size=24><color={curColor}>{cur}</color></size>\n<size=14><color=#8592A3>{next}</color></size>\n<size=13>{statusTag}</size>";
        }
    }
}
