using System.Collections.Generic;
using UnityEngine;
using IronFauna.Pilots;

namespace IronFauna.Brawl
{
    /// <summary>The six repairable parts of the player's tournament rig.</summary>
    public enum RigPart { Hull, Head, ArmL, ArmR, LegL, LegR }

    /// <summary>One purchasable upgrade. Illegal mods offer extreme power at high prices with real combat trade-offs (no RNG caught system).</summary>
    public sealed class TournamentMod
    {
        public string id;
        public string name;
        public string desc;
        public int cost;
        public bool illegal;

        public float hullMult = 1f;
        public float poiseMult = 1f;
        public float limbMult = 1f;
        public float damageMult = 1f;
        public float strikeSpeedMult = 1f;
        public float moveSpeedMult = 1f;
        public float staminaRegenMult = 1f;
        public float knockbackMult = 1f;
        public float limbTearMult = 1f;
        public bool hyperArmor;
        public bool disableParry;
        public bool vampOnTear;
    }

    /// <summary>
    /// Tournament-only economy and wear: credits earned by landing hits, per-part condition that carries from bout to
    /// bout (torn-off limbs stay missing until replaced), repairs, legal mods and high-cost black-market trade-off mods.
    /// Lives on <see cref="TournamentState.garage"/> and is reset with every new bracket.
    /// </summary>
    public sealed class TournamentGarage
    {
        // ---------------------------------------------------------------- economy tuning
        public const float CreditsPerDamage = 3f;      // a 20-damage hook pays 60 CR
        public const int LimbTearBonus = 150;
        /// <summary>Lowest hull a rig can start a bout with, so an unrepaired wreck is fragile but still fights.</summary>
        public const float MinStartHull = 0.2f;

        public static readonly RigPart[] Parts = { RigPart.Hull, RigPart.Head, RigPart.ArmL, RigPart.ArmR, RigPart.LegL, RigPart.LegR };

        public static readonly TournamentMod[] Catalog =
        {
            // ---- legal workshop parts
            new TournamentMod { id = "frame",     name = "REINFORCED FRAME",   desc = "+15% HULL",                                   cost = 350, hullMult = 1.15f },
            new TournamentMod { id = "servo",     name = "SERVO TUNE",         desc = "+10% WALK & SPRINT SPEED",                    cost = 300, moveSpeedMult = 1.10f },
            new TournamentMod { id = "knuckle",   name = "HARDENED KNUCKLES",  desc = "+10% STRIKE DAMAGE",                          cost = 400, damageMult = 1.10f },
            new TournamentMod { id = "joints",    name = "JOINT LOCKS",        desc = "+30% LIMB TOUGHNESS",                         cost = 300, limbMult = 1.30f },
            new TournamentMod { id = "coolant",   name = "COOLANT LOOP",       desc = "+20% STAMINA REGEN",                          cost = 250, staminaRegenMult = 1.20f },
            new TournamentMod { id = "gyro",      name = "GYRO STABILIZER",    desc = "+22% POISE",                                  cost = 350, poiseMult = 1.22f },
            new TournamentMod { id = "actuator",  name = "PNEUMATIC STROKE",   desc = "+8% STRIKE SPEED, +12% KNOCKBACK",            cost = 420, strikeSpeedMult = 1.08f, knockbackMult = 1.12f },
            new TournamentMod { id = "breaker",   name = "WRENCH CLAWS",       desc = "+25% LIMB TEAR, +8% LIMB ARMOR",              cost = 400, limbTearMult = 1.25f, limbMult = 1.08f },
            // ---- black market (steep cost + real mechanical downsides, visible on chassis)
            new TournamentMod { id = "overclock", name = "OVERCLOCK CORE",         desc = "+32% DAMAGE, +15% STRIKE SPD  //  -22% MAX HULL",      cost = 1100, illegal = true, damageMult = 1.32f, strikeSpeedMult = 1.15f, hullMult = 0.78f },
            new TournamentMod { id = "lead",      name = "DEPLETED-URANIUM FISTS", desc = "+50% KNOCKBACK, +18% DAMAGE  //  -18% MOVE SPEED",    cost = 1050, illegal = true, knockbackMult = 1.50f, damageMult = 1.18f, moveSpeedMult = 0.82f },
            new TournamentMod { id = "nitro",     name = "NITRO INJECTORS",        desc = "+28% SPEED, +45% STAMINA REGEN  //  -25% LIMB ARMOR",   cost = 1150, illegal = true, moveSpeedMult = 1.28f, staminaRegenMult = 1.45f, limbMult = 0.75f },
            new TournamentMod { id = "spikes",    name = "HYDRAULIC REBAR SPIKES", desc = "+75% LIMB TEARING  //  -25% STAMINA REGEN",             cost = 1250, illegal = true, limbTearMult = 1.75f, staminaRegenMult = 0.75f },
            new TournamentMod { id = "anchors",   name = "GRAVITY ANCHOR BOOTS",   desc = "+70% POISE & ANTI-SHOVE  //  -24% MOVE SPEED",         cost = 1200, illegal = true, poiseMult = 1.70f, moveSpeedMult = 0.76f },
            new TournamentMod { id = "plating",   name = "WELDED JUGGERNAUT SLAB", desc = "+45% HULL, +35% POISE  //  -20% SPD, -14% STRIKE SPD", cost = 1350, illegal = true, hullMult = 1.45f, poiseMult = 1.35f, moveSpeedMult = 0.80f, strikeSpeedMult = 0.86f },
            new TournamentMod { id = "vamp",      name = "SCRAP-VAMP SIPHON",      desc = "+20% DMG, +25% TEAR, HEALS ON RIP  //  -20% MAX HULL",  cost = 1400, illegal = true, damageMult = 1.20f, limbTearMult = 1.25f, vampOnTear = true, hullMult = 0.80f },
            new TournamentMod { id = "berserk",   name = "BERSERKER NEURAL CHIP",  desc = "+40% DMG & HYPER-ARMOR  //  -28% POISE, NO GUARD/PARRY", cost = 1600, illegal = true, damageMult = 1.40f, hyperArmor = true, poiseMult = 0.72f, disableParry = true },
        };

        private PilotProfile _pilot;
        private int _localCredits;
        private readonly Dictionary<RigPart, float> _condition = new Dictionary<RigPart, float>();
        private readonly HashSet<RigPart> _missing = new HashSet<RigPart>();
        private readonly HashSet<string> _owned = new HashSet<string>();

        /// <summary>Unified permanent Scrap wallet: directly backed by the active PilotProfile so credits NEVER wipe between brackets!</summary>
        public int credits
        {
            get => _pilot != null ? _pilot.scrap : _localCredits;
            set
            {
                int clamped = Mathf.Max(0, value);
                if (_pilot != null)
                {
                    _pilot.scrap = clamped;
                    PilotStore.Save();
                }
                else
                {
                    _localCredits = clamped;
                }
            }
        }

        public TournamentGarage() { ResetConditionOnly(); }

        /// <summary>Binds this Repair Bay directly to a permanent PilotProfile so credits and bought mods persist across every bracket!</summary>
        public void BindPilot(PilotProfile pilot)
        {
            _pilot = pilot;
            if (_pilot != null)
            {
                _pilot.EnsureSize();
                foreach (var mid in _pilot.tournamentMods)
                    if (!string.IsNullOrEmpty(mid)) _owned.Add(mid);
                foreach (var cid in _pilot.chips)
                    if (!string.IsNullOrEmpty(cid) && _pilot.IsChipActive(cid)) _owned.Add(cid);
            }
        }

        /// <summary>Restores hull and limbs to 100% for a fresh bracket WITHOUT wiping your bot's credits or owned upgrades!</summary>
        public void ResetConditionOnly()
        {
            _missing.Clear();
            foreach (var p in Parts) _condition[p] = 1f;
        }

        public void Reset()
        {
            // Never wipe permanent pilot progress — only restore chassis condition for a new bracket!
            ResetConditionOnly();
        }

        // ---------------------------------------------------------------- parts
        public static string PartName(RigPart p)
        {
            switch (p)
            {
                case RigPart.Hull: return "HULL / TORSO";
                case RigPart.Head: return "HEAD";
                case RigPart.ArmL: return "LEFT ARM";
                case RigPart.ArmR: return "RIGHT ARM";
                case RigPart.LegL: return "LEFT LEG";
                default: return "RIGHT LEG";
            }
        }

        public static LimbId ToLimb(RigPart p)
        {
            switch (p)
            {
                case RigPart.Head: return LimbId.Head;
                case RigPart.ArmL: return LimbId.ArmL;
                case RigPart.ArmR: return LimbId.ArmR;
                case RigPart.LegL: return LimbId.LegL;
                case RigPart.LegR: return LimbId.LegR;
                default: return LimbId.None;
            }
        }

        public float Condition(RigPart p) => _missing.Contains(p) ? 0f : (_condition.TryGetValue(p, out float c) ? c : 1f);
        public bool IsMissing(RigPart p) => _missing.Contains(p);

        /// <summary>Full-repair price at 0%; the actual price scales with the damage. A missing limb costs a replacement.</summary>
        private static int FullRepairPrice(RigPart p) => p == RigPart.Hull ? 400 : p == RigPart.Head ? 150 : 120;
        private const int LimbReplacementPrice = 300;

        public int RepairCost(RigPart p)
        {
            if (_missing.Contains(p)) return LimbReplacementPrice;
            float dmg = 1f - Condition(p);
            if (dmg <= 0.005f) return 0;
            return Mathf.Max(5, Mathf.CeilToInt(FullRepairPrice(p) * dmg));
        }

        public int RepairAllCost()
        {
            int sum = 0;
            foreach (var p in Parts) sum += RepairCost(p);
            return sum;
        }

        public bool Repair(RigPart p)
        {
            int cost = RepairCost(p);
            if (cost <= 0 || credits < cost) return false;
            credits -= cost;
            _missing.Remove(p);
            _condition[p] = 1f;
            return true;
        }

        /// <summary>Repairs the cheapest damaged parts first until the money runs out. Returns how many were fixed.</summary>
        public int RepairAllAffordable()
        {
            var order = new List<RigPart>(Parts);
            order.Sort((a, b) => RepairCost(a).CompareTo(RepairCost(b)));
            int fixedCount = 0;
            foreach (var p in order)
            {
                if (RepairCost(p) > 0 && Repair(p)) fixedCount++;
            }
            return fixedCount;
        }

        // ---------------------------------------------------------------- mods
        public bool Owns(TournamentMod m)
        {
            if (m == null) return false;
            if (_owned.Contains(m.id)) return true;
            if (_pilot != null && _pilot.tournamentMods != null && _pilot.tournamentMods.Contains(m.id)) return true;
            return _pilot != null && _pilot.IsChipActive(m.id);
        }

        public bool Buy(TournamentMod m)
        {
            if (m == null || Owns(m) || credits < m.cost) return false;
            credits -= m.cost;
            _owned.Add(m.id);
            if (_pilot != null)
            {
                _pilot.EnsureSize();
                if (!_pilot.tournamentMods.Contains(m.id)) _pilot.tournamentMods.Add(m.id);
                if (m.illegal && !_pilot.chips.Contains(m.id)) _pilot.chips.Add(m.id);
                PilotStore.Save();
            }
            return true;
        }

        public IEnumerable<TournamentMod> OwnedMods()
        {
            foreach (var m in Catalog) if (Owns(m)) yield return m;
        }

        public int IllegalCount()
        {
            int n = 0;
            foreach (var m in OwnedMods()) if (m.illegal) n++;
            return n;
        }

        public void AppendOwnedModIds(List<string> dst)
        {
            if (dst == null) return;
            foreach (var m in OwnedMods()) if (!dst.Contains(m.id)) dst.Add(m.id);
        }

        /// <summary>RNG inspection busts were replaced by direct negative combat trade-offs and high prices.</summary>
        public string RunInspection() => null;

        // ---------------------------------------------------------------- applying to / reading from a fighter
        /// <summary>Applies owned mods, then the carried wear, to a freshly spawned player rig.
        /// Call right after <see cref="MechRagdoll.ApplyLoadoutStats"/>.</summary>
        public void ApplyToFighter(MechRagdoll r)
        {
            if (r == null) return;
            float hull = 1f, poise = 1f, limb = 1f, dmg = 1f, strike = 1f, move = 1f, regen = 1f, kb = 1f, tear = 1f;
            bool hyper = false, noParry = false, vamp = false;
            foreach (var m in OwnedMods())
            {
                // Black-market chips already applied by PilotUpgrades.ApplyToFighter — don't double-apply!
                if (_pilot != null && m.illegal && _pilot.IsChipActive(m.id)) continue;
                hull *= m.hullMult; poise *= m.poiseMult; limb *= m.limbMult; dmg *= m.damageMult;
                strike *= m.strikeSpeedMult; move *= m.moveSpeedMult; regen *= m.staminaRegenMult;
                kb *= m.knockbackMult; tear *= m.limbTearMult;
                hyper |= m.hyperArmor; noParry |= m.disableParry; vamp |= m.vampOnTear;
            }

            r.maxHealth = Mathf.Max(40f, Mathf.Round(r.maxHealth * hull));
            r.health = r.maxHealth;
            r.poiseMax = Mathf.Round(r.poiseMax * poise);
            r.knockbackScale *= kb;
            r.limbTearScale *= tear;
            if (vamp) r.vampOnTear = true;
            r.ScaleLimbHealth(limb);
            if (r.ghost != null)
            {
                r.ghost.damageScale *= dmg;
                r.ghost.strikeSpeedScale *= strike;
                r.ghost.maxSpeed *= move;
                r.ghost.sprintSpeed *= move;
                r.ghost.staminaRegen *= regen;
                if (hyper) r.ghost.hyperArmor = true;
                if (noParry) r.ghost.disableBlockAndParry = true;
            }

            // carried wear
            r.health = r.maxHealth * Mathf.Max(MinStartHull, Condition(RigPart.Hull));
            foreach (var p in Parts)
            {
                if (p == RigPart.Hull) continue;
                var id = ToLimb(p);
                if (_missing.Contains(p) && p != RigPart.Head) r.RemoveLimbQuiet(id);
                else r.SetLimbHealth01(id, Mathf.Max(0.1f, Condition(p)));
            }
        }

        /// <summary>Records the rig's wear at the end of a bout so it carries into the next one.</summary>
        public void CaptureFromFighter(MechRagdoll r)
        {
            if (r == null) return;
            _condition[RigPart.Hull] = r.maxHealth > 0f ? Mathf.Clamp01(r.health / r.maxHealth) : 0f;
            foreach (var p in Parts)
            {
                if (p == RigPart.Hull) continue;
                var id = ToLimb(p);
                if (!r.HasLimb(id))
                {
                    if (p == RigPart.Head) _condition[p] = 0f;   // a lost head is a KO: wrecked, not missing
                    else _missing.Add(p);
                }
                else _condition[p] = r.GetLimbHealth01(id);
            }
        }
    }
}
