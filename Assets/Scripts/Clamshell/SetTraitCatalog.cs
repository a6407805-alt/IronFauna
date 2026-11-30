using UnityEngine;
using IronFauna.Core;

namespace IronFauna.Clamshell
{
    /// <summary>Particle looks used by the set effects (ambient on the armor, bursts on hits, statuses on victims).</summary>
    public enum SetFx
    {
        None,
        Glint,      // polished metal twinkles
        Smoke,      // dark smoke wisps
        Steam,      // white steam puffs rising
        Sparks,     // orange grinder sparks
        Flame,      // fire jets
        Arcs,       // crackling cyan electricity
        Embers,     // glowing embers rising
        Wind,       // pale streaks trailing the body
        Dust,       // grit falling off the plates
        Motes,      // slow glowing motes (Mantis green, Aegis cyan)
        Frost,      // cold mist falling + ice glitter
        Toxic,      // green drips and fumes
        Beacon,     // amber warning flashes
        Shadow,     // dark wisps that hang in the air
        Petals,     // drifting red ember petals
        Lightning,  // white-blue bolts
        Nanite,     // teal repair swarm
        Magnet,     // violet field particles pulled in
        Explosion,  // missile pop: flash + smoke
        Shockwave,  // dust ring
        HexRing,    // cyan hard-light ring
    }

    /// <summary>
    /// What each of the 27 armor sets does in a fight (owner 2026-11-29: "make more parts and different effects for
    /// each part with particle effects"). The ambient particles on the armor are ClamshellPartVfx; this adds the
    /// fight effect, the burst where the set's limbs land a blow and any status it leaves on the target.
    /// Effects scale with how much of the robot wears the set:
    /// strength = halves of that set / 16 (capped at 1), so a robot can run two sets at full strength or mix more.
    /// The numbers live in IronFauna.Brawl.MechSetTraits; the hit / status particles in <see cref="MechSetEffects"/>.
    /// </summary>
    public static class SetTraitCatalog
    {
        public const int FullStrengthHalves = 16;

        public struct Trait
        {
            public string traitName;
            public string description;
            public SetFx strike;         // burst where this set's limbs land a blow
            public SetFx status;         // lingers on a robot this set hits (None = no status)
            public Color color;          // headline colour for UI lines
        }

        private static Trait T(string name, string desc, SetFx strike, SetFx status, Color c)
            => new Trait { traitName = name, description = desc, strike = strike, status = status, color = c };

        private static Trait[] _all;

        private static Trait[] All
        {
            get
            {
                if (_all != null) return _all;
                _all = new[]
                {
                    T("STEADFAST", "+10% hull.", SetFx.Sparks, SetFx.None, IronFaunaPalette.OffWhitePanel),                                              // 01 Ironclad
                    T("REACTIVE ARMOR", "Take 12% less damage from strikes; plates blast smoke when hit.", SetFx.Explosion, SetFx.None, IronFaunaPalette.SteelDark),        // 02 Bastion
                    T("HEAT SINK", "+25% stamina regeneration.", SetFx.Arcs, SetFx.None, IronFaunaPalette.CyanEnergy),                                    // 03 Overclock
                    T("SERRATED", "+25% damage to limbs: tear robots apart faster.", SetFx.Sparks, SetFx.None, IronFaunaPalette.OrangeJointCore),          // 04 Ripjaw
                    T("AFTERBURNER", "+20% dodge speed and +10% sprint speed.", SetFx.Flame, SetFx.None, IronFaunaPalette.PlasmaFlame),                     // 05 Afterburn
                    T("ARC DISCHARGE", "+30% poise damage; 15% of hits SHOCK the target (staggered).", SetFx.Lightning, SetFx.Arcs, IronFaunaPalette.CyanEnergy), // 06 Voltaic
                    T("PAYLOAD", "20% of hits fire a micro-missile for +4 damage.", SetFx.Explosion, SetFx.None, IronFaunaPalette.OrangeJointCore),       // 07 Salvo
                    T("PILE DRIVER", "+35% knockback dealt, -30% knockback taken.", SetFx.Shockwave, SetFx.None, IronFaunaPalette.HazardYellow),          // 08 Goliath
                    T("STEALTH", "Dodges cost 25% less stamina.", SetFx.Glint, SetFx.None, IronFaunaPalette.AcidVenom),                                    // 09 Mantis
                    T("HARD-LIGHT", "Blocks chip 60% less hull and drain 15% less stamina.", SetFx.HexRing, SetFx.None, IronFaunaPalette.CyanEnergy),      // 10 Aegis
                    T("TAILWIND", "+8% walk speed.", SetFx.Wind, SetFx.None, IronFaunaPalette.OffWhitePanel),                                              // 11 Valkyrie
                    T("IMMOVABLE", "+35% poise: much harder to knock down.", SetFx.Shockwave, SetFx.None, IronFaunaPalette.MesaDust),                       // 12 Anvil
                    T("IAIDO", "Counters and ripostes deal +35%; strikes 6% faster.", SetFx.Petals, SetFx.None, IronFaunaPalette.CrimsonFront),           // 13 Ronin
                    T("WORKHORSE", "+20% limb toughness.", SetFx.Sparks, SetFx.None, IronFaunaPalette.HazardYellow),                                       // 14 Hazard
                    T("SHADOW STEP", "+15% max stamina.", SetFx.Shadow, SetFx.None, IronFaunaPalette.SteelDark),                                           // 15 Wraith
                    T("REACTOR", "+15% strike damage, -10% stamina regeneration.", SetFx.Embers, SetFx.None, IronFaunaPalette.OrangeJointCore),           // 16 Titan
                    T("SCRAP WELD", "Every hit you land welds back up to 1.5 hull.", SetFx.Sparks, SetFx.None, IronFaunaPalette.ScrapGold),               // 17 Scrapper
                    T("AUGER", "Your blows drain a blocker's stamina 40% faster (guard breaks).", SetFx.Sparks, SetFx.None, IronFaunaPalette.HazardYellow), // 18 Driller
                    T("FROSTBITE", "Hits CHILL the target: up to 25% slower moves and strikes for 1.5 s.", SetFx.Frost, SetFx.Frost, IronFaunaPalette.FrostCrystal), // 19 Cryo
                    T("CORROSION", "Hits CORRODE the target: its limbs take up to 25% more damage for 4 s.", SetFx.Toxic, SetFx.Toxic, IronFaunaPalette.AcidVenom),  // 20 Venom
                    T("IGNITE", "Hits set the target on FIRE: up to 1.4 hull damage a second for 3 s.", SetFx.Flame, SetFx.Flame, IronFaunaPalette.PlasmaFlame),     // 21 Inferno
                    T("CRUSHING GRIP", "Robots you grab struggle free up to 40% slower.", SetFx.Steam, SetFx.None, IronFaunaPalette.CyanEnergy),           // 22 Kraken
                    T("BERSERK", "Below half hull: +25% strike damage.", SetFx.Embers, SetFx.None, IronFaunaPalette.CrimsonFront),                        // 23 Oni
                    T("STORM SURGE", "From the 3rd hit of a combo, hits deal +25% and strike lightning.", SetFx.Lightning, SetFx.None, IronFaunaPalette.SkyHaze), // 24 Tempest
                    T("RADIANT", "+12% hull and +10% max stamina.", SetFx.Glint, SetFx.None, IronFaunaPalette.GoldTrim),                                  // 25 Pharaoh
                    T("HALO REPAIR", "Out of combat for 3 s: repairs up to 1.5 hull a second.", SetFx.HexRing, SetFx.None, IronFaunaPalette.GoldTrim),     // 26 Seraph
                    T("RIFT STEP", "+20% dodge speed and dodges cost 20% less stamina.", SetFx.Magnet, SetFx.None, IronFaunaPalette.VoidEnergy),            // 27 Voidwalker
                };
                return _all;
            }
        }

        public static Trait Get(ClamshellSetArchetype set) => All[Mathf.Clamp((int)set, 0, All.Length - 1)];

        /// <summary>Halves of each set on a loadout (arms and legs count twice, like the stats; empty sockets count for nothing).</summary>
        public static int[] CountHalves(MechLoadout l)
        {
            var counts = new int[ClamshellCatalog.SetCount];
            if (l == null) return counts;
            for (int i = 0; i < MechLoadout.SlotCount; i++)
            {
                var slot = (ClamshellSlot)i;
                if (l.IsSlotEmpty(slot)) continue;   // bare wireframe socket: no armor, no effect
                counts[(int)l.Get(slot)] += MechLoadout.SlotMultiplicity(slot);
            }
            return counts;
        }

        public static float Strength(int halves) => Mathf.Clamp01(halves / (float)FullStrengthHalves);

        /// <summary>One-line summary of the active set effects, strongest first ("ARC DISCHARGE 100% · IGNITE 50%").</summary>
        public static string ActiveSummary(MechLoadout l, int max = 4)
        {
            var c = CountHalves(l);
            var order = new System.Collections.Generic.List<int>();
            for (int i = 0; i < c.Length; i++) if (c[i] > 0) order.Add(i);
            order.Sort((a, b) => c[b].CompareTo(c[a]));
            var sb = new System.Text.StringBuilder();
            for (int k = 0; k < order.Count && k < max; k++)
            {
                if (sb.Length > 0) sb.Append("  ·  ");
                var t = Get((ClamshellSetArchetype)order[k]);
                sb.Append(t.traitName).Append(' ').Append(Mathf.RoundToInt(Strength(c[order[k]]) * 100f)).Append('%');
            }
            return sb.ToString();
        }
    }
}
