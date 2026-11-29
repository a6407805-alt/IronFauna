using UnityEngine;

namespace IronFauna.Clamshell
{
    /// <summary>
    /// Display names, perks and stat deltas for the 10 clamshell set archetypes, mirroring the
    /// catalogs in Docs/. Every half (front or back, any slot) of a given set contributes the same
    /// stat delta, so mixing sets is a pure build trade-off (no weight classes).
    /// </summary>
    public static class ClamshellCatalog
    {
        public const int SetCount = 16;

        public struct PartStats
        {
            public int armor;
            public int speed;
            public int firepower;
            public int cooling;
            public int cost;

            public PartStats(int armor, int speed, int firepower, int cooling, int cost)
            {
                this.armor = armor;
                this.speed = speed;
                this.firepower = firepower;
                this.cooling = cooling;
                this.cost = cost;
            }

            public static PartStats operator +(PartStats a, PartStats b)
            {
                return new PartStats(a.armor + b.armor, a.speed + b.speed, a.firepower + b.firepower, a.cooling + b.cooling, a.cost + b.cost);
            }
        }

        private static readonly string[] HumanoidSetNames =
        {
            "Ironclad", "Bastion", "Overclock", "Ripjaw", "Afterburn",
            "Voltaic", "Salvo", "Goliath", "Mantis", "Aegis",
            "Valkyrie", "Anvil", "Ronin", "Hazard", "Wraith", "Titan",
        };

        // Humanoid head names from Docs/ironfauna_head_clamshell_catalog.md + expanded roster.
        private static readonly string[] HumanoidHeadNames =
        {
            "Noble-V", "Grenadier-UA", "Vanguard-Fin", "Shade-Eye", "Recon-Scope",
            "Gungnir-Arc", "Commando-Vulcan", "Juggernaut-EOD", "Kasuar-Locus", "Emile-Aegis",
            "Valkyrie-Aero", "Anvil-Siege", "Ronin-Kabuto", "Hazard-Cage", "Wraith-Ghost", "Titan-Core",
        };

        private static readonly string[] Perks =
        {
            "Balanced durability at the lowest credit cost.",
            "Ballistic damage reduction and extra reserve ammo.",
            "Faster energy weapon and booster cooldowns.",
            "Harder melee kicks, charges and rams.",
            "Faster dodges and air-dash acceleration.",
            "Short-range EMP pulse on melee and dash.",
            "Micro-missile swarms and countermeasures.",
            "Knockback immunity and bonus structure-bash damage.",
            "Shrinks enemy turret and drone detection range.",
            "Projects a hard-light barrier.",
            "Swept aero wing-fins boost dash speed and reactor cooling.",
            "Sloped siege bunker plates absorb heavy impacts.",
            "Layered lamellar blades balance agility and strike power.",
            "Industrial roll-cage bars fortify joints with beacon cooling.",
            "Ultralight angular stealth cowls maximize footwork & stamina.",
            "Twin dorsal reactor cores deliver massive heavy-strike power.",
        };

        // armor, speed, firepower, cooling, credit cost (per half)
        private static readonly PartStats[] HalfStats =
        {
            new PartStats(3, 0, 0, 0, 30),    // Ironclad
            new PartStats(6, -2, 1, -1, 45),  // Bastion
            new PartStats(1, 1, 1, 4, 55),    // Overclock
            new PartStats(2, 1, 3, -1, 50),   // Ripjaw
            new PartStats(1, 4, 0, 1, 52),    // Afterburn
            new PartStats(2, 0, 2, 1, 60),    // Voltaic
            new PartStats(2, -1, 4, -1, 65),  // Salvo
            new PartStats(7, -3, 2, -2, 70),  // Goliath
            new PartStats(1, 3, 1, 1, 62),    // Mantis
            new PartStats(4, -1, 0, 2, 75),   // Aegis
            new PartStats(2, 4, 1, 2, 80),    // Valkyrie
            new PartStats(8, -3, 3, -1, 85),  // Anvil
            new PartStats(3, 3, 3, 0, 90),    // Ronin
            new PartStats(5, -1, 2, 2, 82),   // Hazard
            new PartStats(0, 5, 1, 3, 88),    // Wraith
            new PartStats(6, -2, 5, 0, 100),  // Titan
        };

        public static string StatSummary(ClamshellSetArchetype set, int multiplicity = 1)
        {
            var s = Stats(set);
            string F(int v, string tag)
            {
                int val = v * multiplicity;
                return val > 0 ? $"+{val} {tag}" : val < 0 ? $"{val} {tag}" : $"0 {tag}";
            }
            return $"{F(s.armor, "ARM")}  ·  {F(s.speed, "SPD")}  ·  {F(s.firepower, "PWR")}  ·  {F(s.cooling, "STA")}";
        }

        public static string SetName(ClamshellSetArchetype set)
        {
            return HumanoidSetNames[Index(set)];
        }

        /// <summary>Name shown for a specific slot (heads have their own names).</summary>
        public static string PartName(ClamshellSlot slot, ClamshellSetArchetype set)
        {
            int i = Index(set);
            bool isHead = slot == ClamshellSlot.HeadFront || slot == ClamshellSlot.HeadBack;
            if (isHead) return HumanoidHeadNames[i];
            return HumanoidSetNames[i];
        }

        public static string Perk(ClamshellSetArchetype set)
        {
            return Perks[Index(set)];
        }

        public static PartStats Stats(ClamshellSetArchetype set)
        {
            return HalfStats[Index(set)];
        }

        public static ClamshellSetArchetype Cycle(ClamshellSetArchetype set, int delta)
        {
            int i = ((Index(set) + delta) % SetCount + SetCount) % SetCount;
            return (ClamshellSetArchetype)i;
        }

        public static ClamshellSetArchetype Random()
        {
            return (ClamshellSetArchetype)UnityEngine.Random.Range(0, SetCount);
        }

        private static int Index(ClamshellSetArchetype set)
        {
            return Mathf.Clamp((int)set, 0, SetCount - 1);
        }
    }
}
