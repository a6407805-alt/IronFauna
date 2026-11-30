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
            public bool hitApplied;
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

        private readonly float[] _specialCooldowns = new float[4];
        private ActiveSpecialSeq _activeSpecial;
        private ActivePinState _activePin;

        // Bottom-center Special Menu Bar HUD + Pinfall Overlay
        private GameObject _specialBarRoot;
        private readonly Image[] _specSlotBg = new Image[4];
        private readonly Text[] _specSlotName = new Text[4];
        private readonly Text[] _specSlotMeta = new Text[4];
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
            for (int i = 0; i < 4; i++) _specialCooldowns[i] = 0f;
            if (_pinOverlayGo != null) _pinOverlayGo.SetActive(false);
            if (_pinPromptGo != null) _pinPromptGo.SetActive(false);
        }

        private void BuildSpecialBarHud(Transform root)
        {
            // Bottom-center compact 4-Slot Special Menu Bar
            var bar = MenuUI.NewRect(root, "SpecialMenuBar");
            _specialBarRoot = bar.gameObject;
            MenuUI.Place(bar, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-460f, 18f), new Vector2(460f, 92f));
            var h = MenuUI.HStack(bar.gameObject, 10f, 0);
            h.childForceExpandWidth = true;

            for (int i = 0; i < 4; i++)
            {
                var card = MenuUI.Panel(bar, "SpecSlot_" + i, IronFaunaPalette.WithAlpha(IronFaunaPalette.UiPanel, 0.86f));
                MenuUI.Size(card, 74f, 160f, 1f);
                _specSlotBg[i] = card;

                var edge = MenuUI.Panel(card.transform, "TopEdge", IronFaunaPalette.HazardYellow);
                MenuUI.Place(edge.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -4f), Vector2.zero);

                var lbl = MenuUI.Label(card.transform, $"[{i + 1}] SPECIAL", 17, IronFaunaPalette.UiText, TextAnchor.MiddleCenter, FontStyle.Bold);
                MenuUI.Place(lbl.rectTransform, new Vector2(0f, 0.44f), Vector2.one, new Vector2(6f, 0f), new Vector2(-6f, -6f));
                MenuUI.Fit(lbl, 11);
                _specSlotName[i] = lbl;

                var meta = MenuUI.Label(card.transform, "READY", 14, IronFaunaPalette.CyanEnergy, TextAnchor.MiddleCenter, FontStyle.Bold);
                MenuUI.Place(meta.rectTransform, Vector2.zero, new Vector2(1f, 0.44f), new Vector2(6f, 4f), new Vector2(-6f, 0f));
                MenuUI.Fit(meta, 10);
                _specSlotMeta[i] = meta;
            }

            // Floating "[E] PIN DOWN!" callout pill right above the Special Bar
            var pinPill = MenuUI.Panel(root, "PinPromptPill", IronFaunaPalette.WithAlpha(IronFaunaPalette.CrimsonFront, 0.92f));
            _pinPromptGo = pinPill.gameObject;
            MenuUI.Place(pinPill.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-210f, 100f), new Vector2(210f, 146f));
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

        private void TickWrestlingAndSpecials(float dt)
        {
            if (_fighters.Count == 0) return;
            Fighter p1 = _fighters[0];
            if (p1 == null || !p1.player || p1.ragdoll == null) return;

            for (int i = 0; i < 4; i++)
                if (_specialCooldowns[i] > 0f) _specialCooldowns[i] = Mathf.Max(0f, _specialCooldowns[i] - dt);

            var pilot = p1.pilot ?? PilotStore.ForSlot(0);
            if (pilot != null) pilot.EnsureSize();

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
            else if (!p1.out_ && !p1.ragdoll.IsKO && !p1.ragdoll.IsDown)
            {
                // 3. Check player inputs for Pin-Down [E] and Specials [1/2/3/4]!
                var kb = Keyboard.current;
                var pad = Gamepad.current;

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
                else if (pilot != null)
                {
                    int slotPressed = -1;
                    if (kb != null)
                    {
                        if (kb.digit1Key.wasPressedThisFrame) slotPressed = 0;
                        else if (kb.digit2Key.wasPressedThisFrame) slotPressed = 1;
                        else if (kb.digit3Key.wasPressedThisFrame) slotPressed = 2;
                        else if (kb.digit4Key.wasPressedThisFrame) slotPressed = 3;
                    }
                    if (slotPressed < 0 && pad != null)
                    {
                        if (pad.dpad.up.wasPressedThisFrame) slotPressed = 0;
                        else if (pad.dpad.right.wasPressedThisFrame) slotPressed = 1;
                        else if (pad.dpad.down.wasPressedThisFrame) slotPressed = 2;
                        else if (pad.dpad.left.wasPressedThisFrame) slotPressed = 3;
                    }
                    if (slotPressed >= 0) TryLaunchSpecialSlot(p1, pilot, slotPressed);
                }
            }
            else if (_pinPromptGo != null)
            {
                _pinPromptGo.SetActive(false);
            }

            RefreshSpecialBarHud(p1, pilot);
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

        private void TryLaunchSpecialSlot(Fighter attacker, PilotProfile pilot, int slot)
        {
            if (slot < 0 || slot >= 4 || _specialCooldowns[slot] > 0f) return;
            string id = pilot.equippedSpecials[slot];
            if (string.IsNullOrEmpty(id)) return;

            var custom = PilotUpgrades.FindCustomSpecial(pilot, id);
            var single = custom == null ? CombatMoveCatalog.Find(id) : null;
            if (custom == null && single == null) return;

            // Special case: Pinfall Cover slot
            if (single != null && single.isPinAction)
            {
                var downed = FindNearestDownedEnemy(attacker, 4.2f);
                if (downed != null) StartWrestlingPin(attacker, downed);
                else SpawnPopup(attacker.ragdoll.Position + Vector3.up * 2.2f, "KNOCK THEM DOWN TO PIN!", IronFaunaPalette.HazardYellow, 22);
                return;
            }

            float staCost;
            float reach;
            if (custom != null)
            {
                CombatMoveCatalog.ComputeCustomStats(custom, out _, out staCost, out _, out _);
                reach = 5.6f;
            }
            else
            {
                staCost = single.staminaCost;
                reach = single.range + 1.8f;
            }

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
            _specialCooldowns[slot] = custom != null ? 3.2f : 1.9f;

            var seq = new ActiveSpecialSeq { attacker = attacker, target = target };
            if (custom != null)
            {
                seq.displayName = custom.name;
                seq.fxColor = CombatMoveCatalog.VfxColor(custom.vfxStyle);
                seq.stages.Add(CombatMoveCatalog.Find(custom.openerId) ?? CombatMoveCatalog.AllMoves[1]);
                seq.stages.Add(CombatMoveCatalog.Find(custom.linkId) ?? CombatMoveCatalog.AllMoves[2]);
                seq.stages.Add(CombatMoveCatalog.Find(custom.finisherId) ?? CombatMoveCatalog.AllMoves[13]);
            }
            else
            {
                seq.displayName = single.name;
                seq.fxColor = CombatMoveCatalog.StyleColor(single.style);
                seq.stages.Add(single);
            }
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

            seq.stageT += dt;
            Vector3 ap = seq.attacker.ragdoll.Position;
            Vector3 tp = seq.target.ragdoll.Position;
            Vector3 dir = new Vector3(tp.x - ap.x, 0f, tp.z - ap.z);
            float dist = dir.magnitude;
            Vector3 fwd = dist > 0.05f ? dir / dist : Vector3.forward;

            // Phase A: Lunge in & (for slams) hoist opponent skyward!
            if (seq.stageT < 0.22f)
            {
                if (dist > 1.35f && seq.attacker.ghost != null)
                {
                    seq.attacker.ghost.transform.position = Vector3.MoveTowards(seq.attacker.ghost.transform.position, tp - fwd * 1.1f, 16f * dt);
                }
                if (isSlam && !seq.hoistApplied && seq.stageT > 0.08f)
                {
                    seq.hoistApplied = true;
                    seq.target.ragdoll.ApplySpecialImpact(seq.attacker.ragdoll, 0f, Vector3.up * 7.5f, 0.5f, seq.fxColor, null);
                    BoxingSfx.Whoosh(1f);
                }
            }
            // Phase B: Impact!
            else if (!seq.hitApplied)
            {
                seq.hitApplied = true;
                float dmgScale = !isMulti ? 1.0f : (seq.stageIdx == 0 ? 0.45f : seq.stageIdx == 1 ? 0.50f : 0.85f);
                float dmg = move.damage * dmgScale;
                float kd = (!isMulti || seq.stageIdx == seq.stages.Count - 1) ? move.knockdownSec : 0.6f;
                Vector3 imp = isSlam
                    ? (fwd * (move.knockback * 0.45f) + Vector3.down * 11f)
                    : (fwd * (move.knockback * 0.72f) + Vector3.up * (move.upwardLift * 0.65f));

                seq.target.ragdoll.ApplySpecialImpact(seq.attacker.ragdoll, dmg, imp, kd, seq.fxColor, move.name);
                seq.attacker.damageDealt += dmg;
                _lastHitBy[seq.target.ragdoll] = (seq.attacker.ragdoll, Time.time);

                BoxingSfx.Impact(Mathf.Clamp01(0.65f + dmg / 60f));
                BoxingFeel.SlowMo(0.55f, isSlam ? 0.14f : 0.08f);
                if (move.setsUpPin && kd >= 3.2f && !seq.target.ragdoll.IsKO)
                {
                    SpawnPopup(tp + Vector3.up * 2.5f, "SLAMMED! PRESS [E] TO PIN!", IronFaunaPalette.HazardYellow, 26);
                }
            }

            float stageDur = isMulti ? 0.40f : 0.46f;
            if (seq.stageT >= stageDur)
            {
                seq.stageIdx++;
                seq.stageT = 0f;
                seq.hoistApplied = false;
                seq.hitApplied = false;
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

        private void RefreshSpecialBarHud(Fighter p1, PilotProfile pilot)
        {
            if (_specialBarRoot == null || pilot == null) return;
            float curSta = p1.ghost != null ? p1.ghost.stamina : 0f;
            for (int i = 0; i < 4; i++)
            {
                string id = pilot.equippedSpecials[i];
                var custom = PilotUpgrades.FindCustomSpecial(pilot, id);
                var single = custom == null ? CombatMoveCatalog.Find(id) : null;
                string label = custom != null ? custom.name : (single != null ? single.name : "EMPTY");
                float sta = 0f;
                if (custom != null) CombatMoveCatalog.ComputeCustomStats(custom, out _, out sta, out _, out _);
                else if (single != null) sta = single.staminaCost;

                bool cd = _specialCooldowns[i] > 0f;
                bool enough = curSta >= sta;
                if (_specSlotName[i] != null) _specSlotName[i].text = $"[{i + 1}] {label}";
                if (_specSlotMeta[i] != null)
                {
                    _specSlotMeta[i].text = cd ? $"CD {_specialCooldowns[i]:0.0}s" : (enough ? $"READY ({Mathf.RoundToInt(sta)} STA)" : $"LOW STA ({Mathf.RoundToInt(sta)})");
                    _specSlotMeta[i].color = cd ? IronFaunaPalette.UiTextDim : (enough ? IronFaunaPalette.CyanEnergy : IronFaunaPalette.CrimsonFront);
                }
                if (_specSlotBg[i] != null)
                {
                    Color accent = custom != null ? CombatMoveCatalog.VfxColor(custom.vfxStyle) : (single != null ? CombatMoveCatalog.StyleColor(single.style) : IronFaunaPalette.UiPanel);
                    _specSlotBg[i].color = (!cd && enough)
                        ? IronFaunaPalette.WithAlpha(IronFaunaPalette.Lerp(IronFaunaPalette.UiPanel, accent, 0.25f), 0.90f)
                        : IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.72f);
                }
            }
        }
    }
}
