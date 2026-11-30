using UnityEngine;
using IronFauna.Boxing;
using IronFauna.Clamshell;

namespace IronFauna.Brawl
{
    /// <summary>
    /// The fight side of the armor-set effects (owner 2026-11-29: "different effects for each part"). Added to every
    /// fighter body by <see cref="MechRagdoll.ApplyLoadoutStats"/>; the effect list and particles are in
    /// <see cref="SetTraitCatalog"/> / <see cref="MechSetEffects"/>.
    /// Strength per set = halves of that set / 16 (capped at 1). Flat stat effects are applied once at spawn; hit
    /// effects run in <see cref="MechRagdoll.ReceiveFighterStrike"/>; statuses (fire, frost, corrosion) and Hydra
    /// repair tick here on the host. Online clients only play the particles (the host owns hull and timers).
    /// </summary>
    public class MechSetTraits : MonoBehaviour
    {
        private MechRagdoll _r;
        private readonly float[] _s = new float[ClamshellCatalog.SetCount];
        private ClamshellSetArchetype _armSet, _legSet;
        private const ClamshellSetArchetype EmptyLimb = (ClamshellSetArchetype)(-1);   // bare arm / leg: plain sparks only

        // ---- outgoing / incoming multipliers read by MechRagdoll
        public float IncomingMul { get; private set; } = 1f;     // Bastion
        public float ChipMul { get; private set; } = 1f;         // Aegis
        public float LimbDmgMul { get; private set; } = 1f;      // Ripjaw
        public float PoiseDmgMul { get; private set; } = 1f;     // Voltaic
        public float StruggleMul { get; private set; } = 1f;     // Kraken (applied to the held robot's struggle)
        public float GuardBreakMul { get; private set; } = 1f;   // Driller (stamina a blocked blow drains)
        public float CorrodeMul => _corrodeT > 0f ? _corrodeMul : 1f;   // Venom status on THIS robot

        // ---- statuses on this robot
        private float _burnT, _burnDps, _chillT, _chillFactor = 1f, _corrodeT, _corrodeMul = 1f;
        private float _baseMaxSpeed, _baseStrikeSpeed;
        private bool _chillApplied;
        // ---- combo (Tempest) and repair (Seraph)
        private int _combo;
        private float _lastLandT = -10f, _lastHurtT = -10f;

        public float Strength(ClamshellSetArchetype set) => _s[(int)set];

        public static MechSetTraits Apply(MechRagdoll r, MechLoadout l)
        {
            var t = r.GetComponent<MechSetTraits>();
            if (t == null) t = r.gameObject.AddComponent<MechSetTraits>();
            t.Setup(r, l);
            return t;
        }

        private void Setup(MechRagdoll r, MechLoadout l)
        {
            if (_r != null) _r.Hit -= OnAnyHit;
            _r = r;
            _r.Hit += OnAnyHit;
            var counts = SetTraitCatalog.CountHalves(l);
            for (int i = 0; i < _s.Length; i++) _s[i] = SetTraitCatalog.Strength(counts[i]);
            _armSet = Dominant(l, ClamshellSlot.ShoulderFront, ClamshellSlot.HandBack);
            _legSet = Dominant(l, ClamshellSlot.ThighFront, ClamshellSlot.FootBack);

            float S(ClamshellSetArchetype set) => _s[(int)set];
            var g = r.ghost;

            // flat effects (multiply on top of the weight-class numbers; pilot upgrades / bosses apply after this)
            float hull = (1f + 0.10f * S(ClamshellSetArchetype.Set01_Ironclad)) * (1f + 0.12f * S(ClamshellSetArchetype.Set25_Pharaoh));
            r.maxHealth = Mathf.Round(r.maxHealth * hull);
            r.health = r.maxHealth;
            IncomingMul = 1f - 0.12f * S(ClamshellSetArchetype.Set02_Bastion);
            LimbDmgMul = 1f + 0.25f * S(ClamshellSetArchetype.Set04_Ripjaw);
            PoiseDmgMul = 1f + 0.30f * S(ClamshellSetArchetype.Set06_Voltaic);
            r.knockbackScale *= 1f + 0.35f * S(ClamshellSetArchetype.Set08_Goliath);
            r.knockbackTakenScale *= 1f - 0.30f * S(ClamshellSetArchetype.Set08_Goliath);
            ChipMul = 1f - 0.6f * S(ClamshellSetArchetype.Set10_Aegis);
            r.ScalePoise(1f + 0.35f * S(ClamshellSetArchetype.Set12_Anvil));
            r.ScaleLimbs(1f + 0.20f * S(ClamshellSetArchetype.Set14_Hazard));
            StruggleMul = 1f - 0.4f * S(ClamshellSetArchetype.Set22_Kraken);
            GuardBreakMul = 1f + 0.4f * S(ClamshellSetArchetype.Set18_Driller);
            if (g != null)
            {
                g.staminaRegen *= (1f + 0.25f * S(ClamshellSetArchetype.Set03_Overclock)) * (1f - 0.10f * S(ClamshellSetArchetype.Set16_Titan));
                g.dodgeSpeed *= (1f + 0.20f * S(ClamshellSetArchetype.Set05_Afterburn)) * (1f + 0.20f * S(ClamshellSetArchetype.Set27_Voidwalker));
                g.sprintSpeed *= 1f + 0.10f * S(ClamshellSetArchetype.Set05_Afterburn);
                g.dodgeCost *= (1f - 0.25f * S(ClamshellSetArchetype.Set09_Mantis)) * (1f - 0.20f * S(ClamshellSetArchetype.Set27_Voidwalker));
                g.guardCostScale *= 1f - 0.15f * S(ClamshellSetArchetype.Set10_Aegis);
                g.maxSpeed *= 1f + 0.08f * S(ClamshellSetArchetype.Set11_Valkyrie);
                g.strikeSpeedScale *= 1f + 0.06f * S(ClamshellSetArchetype.Set13_Ronin);
                g.staminaMax *= (1f + 0.15f * S(ClamshellSetArchetype.Set15_Wraith)) * (1f + 0.10f * S(ClamshellSetArchetype.Set25_Pharaoh));
                g.stamina = g.staminaMax;
                g.damageScale *= 1f + 0.15f * S(ClamshellSetArchetype.Set16_Titan);
            }
            _burnT = _chillT = _corrodeT = 0f;
            _chillApplied = false;
            _combo = 0;
        }

        private static ClamshellSetArchetype Dominant(MechLoadout l, ClamshellSlot from, ClamshellSlot to)
        {
            var counts = new int[ClamshellCatalog.SetCount];
            for (int i = (int)from; i <= (int)to; i++)
                if (!l.IsSlotEmpty((ClamshellSlot)i)) counts[(int)l.Get((ClamshellSlot)i)]++;
            int best = -1;
            for (int i = 0; i < counts.Length; i++) if (counts[i] > 0 && (best < 0 || counts[i] > counts[best])) best = i;
            return best < 0 ? EmptyLimb : (ClamshellSetArchetype)best;
        }

        private void OnDestroy()
        {
            if (_r != null) _r.Hit -= OnAnyHit;
        }

        private void OnAnyHit(MechRagdoll victim, MechRagdoll attacker, Vector3 point, float damage, float power, bool ripped)
        {
            if (victim == _r)
            {
                _lastHurtT = Time.time;
                _combo = 0;   // getting hit breaks your own Tempest chain
            }
        }

        // ------------------------------------------------------------------ hits this robot lands
        /// <summary>Host: adjusts a landed blow's damage (Ronin counters, Salvo missiles, Tempest combos).</summary>
        public float ModifyOutgoing(MechRagdoll victim, float damage, bool counterOrRiposte, Vector3 point, Vector3 dir)
        {
            float ronin = _s[(int)ClamshellSetArchetype.Set13_Ronin];
            if (counterOrRiposte && ronin > 0f) damage *= 1f + 0.35f * ronin;

            float salvo = _s[(int)ClamshellSetArchetype.Set07_Salvo];
            if (salvo > 0f && Random.value < 0.2f * salvo)
            {
                damage += 4f;
                MechSetEffects.Burst(SetFx.Explosion, point, -dir, 1.2f);
                IronFauna.Boxing.BoxingSfx.Impact(0.5f);
                victim.RaiseCue(_r, point, "MISSILE");
            }

            _combo = Time.time - _lastLandT < 2.2f ? _combo + 1 : 1;
            _lastLandT = Time.time;
            float oni = _s[(int)ClamshellSetArchetype.Set23_Oni];
            if (oni > 0f && _r.health < _r.maxHealth * 0.5f) damage *= 1f + 0.25f * oni;

            float storm = _s[(int)ClamshellSetArchetype.Set24_Tempest];
            if (storm > 0f && _combo >= 3)
            {
                damage *= 1f + 0.25f * storm;
                MechSetEffects.Burst(SetFx.Lightning, point, dir, 1.3f);
            }
            return damage;
        }

        /// <summary>After a landed blow: the striking limb's burst and the statuses this robot's sets inflict.
        /// visualsOnly = online client (show the particles, the host owns the numbers).</summary>
        public void AfterLanded(MechRagdoll victim, Vector3 point, Vector3 dir, bool visualsOnly)
        {
            if (victim == null) return;
            bool kick = _r != null && _r.ghost != null && _r.ghost.StrikeIsKick;
            var limbSet = kick ? _legSet : _armSet;
            if (limbSet != EmptyLimb) MechSetEffects.Burst(SetTraitCatalog.Get(limbSet).strike, point, dir, 1f);

            var vt = victim.Traits;
            Transform body = victim.TorsoTransform;
            float scrap = _s[(int)ClamshellSetArchetype.Set17_Scrapper];
            if (scrap > 0f && !visualsOnly && !_r.IsKO) _r.health = Mathf.Min(_r.maxHealth, _r.health + 1.5f * scrap);

            float fire = _s[(int)ClamshellSetArchetype.Set21_Inferno];
            if (fire > 0f)
            {
                MechSetEffects.AttachStatus(body, SetFx.Flame, 3f);
                if (!visualsOnly && vt != null) vt.Ignite(1.4f * fire, 3f);
            }
            float frost = _s[(int)ClamshellSetArchetype.Set19_Cryo];
            if (frost > 0f)
            {
                MechSetEffects.AttachStatus(body, SetFx.Frost, 1.5f);
                if (!visualsOnly && vt != null) vt.Chill(1f - 0.25f * frost, 1.5f);
            }
            float venom = _s[(int)ClamshellSetArchetype.Set20_Venom];
            if (venom > 0f)
            {
                MechSetEffects.AttachStatus(body, SetFx.Toxic, 4f);
                if (!visualsOnly && vt != null) vt.Corrode(1f + 0.25f * venom, 4f);
            }
            float volt = _s[(int)ClamshellSetArchetype.Set06_Voltaic];
            if (volt > 0f && !visualsOnly && Random.value < 0.15f * volt && victim.ghost != null && !victim.IsKO)
            {
                victim.ghost.Interrupt(0.55f);
                MechSetEffects.AttachStatus(body, SetFx.Arcs, 0.7f);
                MechSetEffects.Burst(SetFx.Lightning, point, dir, 1f);
                victim.RaiseCue(_r, point, "SHOCKED");
            }
        }

        /// <summary>This robot was struck (not blocked): Bastion plates blast smoke.</summary>
        public void OnStruck(Vector3 point, Vector3 dir)
        {
            float b = _s[(int)ClamshellSetArchetype.Set02_Bastion];
            if (b > 0f && Random.value < 0.35f + 0.4f * b) MechSetEffects.Burst(SetFx.Smoke, point, -dir, 0.8f + b);
        }

        // ------------------------------------------------------------------ statuses
        public void Ignite(float dps, float seconds)
        {
            _burnDps = Mathf.Max(_burnT > 0f ? _burnDps : 0f, dps);
            _burnT = Mathf.Max(_burnT, seconds);
        }

        public void Chill(float factor, float seconds)
        {
            _chillFactor = Mathf.Min(_chillT > 0f ? _chillFactor : 1f, factor);
            _chillT = Mathf.Max(_chillT, seconds);
        }

        public void Corrode(float mul, float seconds)
        {
            _corrodeMul = Mathf.Max(_corrodeT > 0f ? _corrodeMul : 1f, mul);
            _corrodeT = Mathf.Max(_corrodeT, seconds);
        }

        private void Update()
        {
            if (_r == null || _r.netPuppet) return;
            float dt = Time.deltaTime;
            if (_r.IsKO)
            {
                _burnT = _corrodeT = 0f;
                if (_chillApplied) ReleaseChill();
                return;
            }

            if (_burnT > 0f)
            {
                _burnT -= dt;
                _r.ApplyStatusDamage(_burnDps * dt);
            }
            if (_corrodeT > 0f) _corrodeT -= dt;

            var g = _r.ghost;
            if (_chillT > 0f && g != null)
            {
                if (!_chillApplied)
                {
                    _baseMaxSpeed = g.maxSpeed;
                    _baseStrikeSpeed = g.strikeSpeedScale;
                    _chillApplied = true;
                }
                g.maxSpeed = _baseMaxSpeed * _chillFactor;
                g.strikeSpeedScale = _baseStrikeSpeed * _chillFactor;
                _chillT -= dt;
                if (_chillT <= 0f) ReleaseChill();
            }

            float hydra = _s[(int)ClamshellSetArchetype.Set26_Seraph];
            if (hydra > 0f && Time.time - _lastHurtT > 3f && _burnT <= 0f && _r.health < _r.maxHealth)
                _r.health = Mathf.Min(_r.maxHealth, _r.health + 1.5f * hydra * dt);
        }

        private void ReleaseChill()
        {
            var g = _r != null ? _r.ghost : null;
            if (g != null && _chillApplied)
            {
                g.maxSpeed = _baseMaxSpeed;
                g.strikeSpeedScale = _baseStrikeSpeed;
            }
            _chillApplied = false;
            _chillT = 0f;
            _chillFactor = 1f;
        }
    }
}
