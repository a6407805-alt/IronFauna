using System;
using System.Collections.Generic;
using UnityEngine;
using IronFauna.Core;
using IronFauna.Pilots;

namespace IronFauna.Clamshell
{
    public enum UndergroundFaction
    {
        IronJackals = 0,
        NeonVipers = 1,
        CrimsonSyndicate = 2,
        ApexBlackworks = 3,
    }

    /// <summary>
    /// Underground Factions, Reputation Ranks, Tier Gates, and Barter / Haggle Rules for the Back-Alley Black Market.
    /// Fighting matches while pledged to a faction, donating spare parts, or paying tribute builds Reputation
    /// (OUTSIDER -> KINGPIN), unlocking higher contraband/chip tiers, steep discounts, and bonus trade-in values.
    /// </summary>
    public static class BlackMarketFactions
    {
        public const int FactionCount = 4;
        public const int RankCount = 5;
        public const int TributeScrapCost = 250;
        public const int TributeRepGain = 60;

        public sealed class FactionDef
        {
            public UndergroundFaction faction;
            public string id;
            public string name;
            public string shortTag;
            public Color color;
            public MechWeightClass favoredWeight;
            public string motto;
            public string perkNote;
        }

        public static readonly FactionDef[] Factions =
        {
            new FactionDef
            {
                faction = UndergroundFaction.IronJackals,
                id = "jackals",
                name = "IRON JACKALS",
                shortTag = "JACKALS",
                color = IronFaunaPalette.OrangeJointCore,
                favoredWeight = MechWeightClass.Heavy,
                motto = "Heavy steel, honest scrap, bone-breaking punches.",
                perkNote = "+20% barter value on HEAVY parts · Stocks Lead Fists, Rebar Spikes & Juggernaut Slabs.",
            },
            new FactionDef
            {
                faction = UndergroundFaction.NeonVipers,
                id = "vipers",
                name = "NEON VIPERS",
                shortTag = "VIPERS",
                color = IronFaunaPalette.CyanEnergy,
                favoredWeight = MechWeightClass.Light,
                motto = "Overclocked reactors, illegal speed, zero cooldowns.",
                perkNote = "+20% barter value on LIGHT parts · Stocks Overclock Core & Nitro Injectors.",
            },
            new FactionDef
            {
                faction = UndergroundFaction.CrimsonSyndicate,
                id = "syndicate",
                name = "CRIMSON SYNDICATE",
                shortTag = "SYNDICATE",
                color = IronFaunaPalette.ContrabandRed,
                favoredWeight = MechWeightClass.Medium,
                motto = "Pit bookies, limb rippers, and cursed blood-sport tech.",
                perkNote = "+20% barter value on MEDIUM parts · Stocks Scrap-Vamp Siphon & Berserker Neural Chip.",
            },
            new FactionDef
            {
                faction = UndergroundFaction.ApexBlackworks,
                id = "blackworks",
                name = "APEX BLACKWORKS",
                shortTag = "BLACKWORKS",
                color = IronFaunaPalette.RarityLegendary,
                favoredWeight = MechWeightClass.Heavy,
                motto = "Stolen military prototypes & banned grav-core hardware.",
                perkNote = "+20% barter value on HEAVY parts · Stocks Gravity Anchors & prototype contraband.",
            },
        };

        private static readonly int[] RankThresholds = { 0, 100, 250, 500, 900 };
        private static readonly string[] RankNames = { "OUTSIDER", "ASSOCIATE", "INSIDER", "ENFORCER", "KINGPIN" };
        private static readonly float[] RankDiscounts = { 0f, 0.06f, 0.12f, 0.18f, 0.25f };
        private static readonly float[] RankBarterBonuses = { 0f, 0.10f, 0.20f, 0.30f, 0.45f };

        public static FactionDef Get(UndergroundFaction f) => Factions[Mathf.Clamp((int)f, 0, FactionCount - 1)];

        public static int GetRep(PilotProfile p, UndergroundFaction f)
        {
            if (p == null) return 0;
            p.EnsureSize();
            return Mathf.Max(0, p.factionRep[Mathf.Clamp((int)f, 0, FactionCount - 1)]);
        }

        public static int RankForRep(int rep)
        {
            for (int r = RankCount - 1; r >= 0; r--)
                if (rep >= RankThresholds[r]) return r;
            return 0;
        }

        public static int GetRank(PilotProfile p, UndergroundFaction f) => RankForRep(GetRep(p, f));

        public static string RankName(int rank) => RankNames[Mathf.Clamp(rank, 0, RankCount - 1)];

        public static int NextRankThreshold(int rank) => rank >= RankCount - 1 ? RankThresholds[RankCount - 1] : RankThresholds[rank + 1];
        public static int CurrentRankFloor(int rank) => RankThresholds[Mathf.Clamp(rank, 0, RankCount - 1)];

        public static float DiscountRate(int rep) => RankDiscounts[RankForRep(rep)];
        public static float BarterBonusRate(int rep) => RankBarterBonuses[RankForRep(rep)];

        public static int MaxRankAcrossFactions(PilotProfile p)
        {
            if (p == null) return 0;
            int best = 0;
            for (int i = 0; i < FactionCount; i++)
                best = Mathf.Max(best, GetRank(p, (UndergroundFaction)i));
            return best;
        }

        public static bool IsBlackMarketTierUnlocked(PilotProfile p, MechWeightClass tier)
        {
            if (tier == MechWeightClass.Light) return true;
            if (tier == MechWeightClass.Medium)
                return LeagueProgression.IsWeightTierUnlocked(p, 1) || MaxRankAcrossFactions(p) >= 2;
            return LeagueProgression.IsWeightTierUnlocked(p, 2) || MaxRankAcrossFactions(p) >= 3;
        }

        public static string TierGateLabel(MechWeightClass tier)
        {
            if (tier == MechWeightClass.Medium) return "WIN LIGHT APEX OR RANK 2 REP";
            if (tier == MechWeightClass.Heavy) return "WIN MID APEX OR RANK 3 REP";
            return "";
        }

        public static string TierName(MechWeightClass tier, bool chipMode)
        {
            if (chipMode)
            {
                return tier == MechWeightClass.Light ? "TIER I · STREET"
                     : tier == MechWeightClass.Medium ? "TIER II · SYNDICATE"
                     : "TIER III · BANNED";
            }
            return tier == MechWeightClass.Light ? "TIER I · LIGHT"
                 : tier == MechWeightClass.Medium ? "TIER II · MEDIUM"
                 : "TIER III · HEAVY";
        }

        public static Color TierColor(MechWeightClass tier)
        {
            return tier == MechWeightClass.Light ? IronFaunaPalette.CyanEnergy
                 : tier == MechWeightClass.Medium ? IronFaunaPalette.OrangeJointCore
                 : IronFaunaPalette.HazardYellow;
        }

        public static MechWeightClass ChipTier(string chipId)
        {
            switch (chipId)
            {
                case "overclock":
                case "nitro":
                    return MechWeightClass.Light;
                case "lead":
                case "spikes":
                case "anchors":
                    return MechWeightClass.Medium;
                default:
                    return MechWeightClass.Heavy; // plating, vamp, berserk
            }
        }

        public static UndergroundFaction FactionForChip(string chipId)
        {
            switch (chipId)
            {
                case "overclock":
                case "nitro":
                    return UndergroundFaction.NeonVipers;
                case "lead":
                case "spikes":
                case "plating":
                    return UndergroundFaction.IronJackals;
                case "anchors":
                    return UndergroundFaction.ApexBlackworks;
                default:
                    return UndergroundFaction.CrimsonSyndicate; // vamp, berserk
            }
        }

        public static UndergroundFaction FactionForPart(ClamshellSlot slot, ClamshellSetArchetype set)
        {
            var wt = ClamshellCatalog.WeightTier(set);
            int hash = (((int)slot * 7) + (int)set) & 0x7FFFFFFF;
            if (wt == MechWeightClass.Light)
                return (hash % 3 == 0) ? UndergroundFaction.CrimsonSyndicate : UndergroundFaction.NeonVipers;
            if (wt == MechWeightClass.Medium)
                return (hash % 3 == 0) ? UndergroundFaction.IronJackals : UndergroundFaction.CrimsonSyndicate;
            return (hash % 2 == 0) ? UndergroundFaction.IronJackals : UndergroundFaction.ApexBlackworks;
        }

        public static void AddReputation(PilotProfile p, UndergroundFaction f, int delta, out bool rankedUp)
        {
            rankedUp = false;
            if (p == null || delta <= 0) return;
            p.EnsureSize();
            int idx = Mathf.Clamp((int)f, 0, FactionCount - 1);
            int before = RankForRep(p.factionRep[idx]);
            p.factionRep[idx] += delta;
            int after = RankForRep(p.factionRep[idx]);
            rankedUp = after > before;
            PilotStore.Save();
        }

        public static void PledgeFaction(PilotProfile p, UndergroundFaction f)
        {
            if (p == null) return;
            p.EnsureSize();
            p.activeFaction = Mathf.Clamp((int)f, 0, FactionCount - 1);
            PilotStore.Save();
        }

        public static bool PayTribute(PilotProfile p, UndergroundFaction f, out string message)
        {
            if (p == null) { message = "NO ACTIVE PILOT."; return false; }
            p.EnsureSize();
            if (p.scrap < TributeScrapCost)
            {
                message = $"NEED {TributeScrapCost} CR TO BRIBE {Get(f).name}.";
                return false;
            }
            p.scrap -= TributeScrapCost;
            AddReputation(p, f, TributeRepGain, out bool up);
            int rank = GetRank(p, f);
            message = up
                ? $"{Get(f).name}: +{TributeRepGain} REP — PROMOTED TO {RankName(rank)}!"
                : $"{Get(f).name}: +{TributeRepGain} REP ({GetRep(p, f)} TOTAL).";
            return true;
        }

        public static bool DonateLowestSpare(PilotProfile p, UndergroundFaction f, out string message)
        {
            if (p == null || p.partInventory == null)
            {
                message = "NO SPARE PARTS IN LOCKER TO DONATE.";
                return false;
            }
            p.EnsureSize();
            PartInstance worst = null;
            foreach (var item in p.partInventory)
            {
                if (item == null || p.IsPartEquipped(item.uid)) continue;
                if (worst == null || (int)item.rarity < (int)worst.rarity || (item.rarity == worst.rarity && item.qualityPercent < worst.qualityPercent))
                    worst = item;
            }
            if (worst == null)
            {
                message = "NO UNEQUIPPED SPARE PARTS IN LOCKER TO DONATE.";
                return false;
            }
            p.partInventory.Remove(worst);
            int gain = 45 + (int)worst.rarity * 12;
            AddReputation(p, f, gain, out bool up);
            int rank = GetRank(p, f);
            string pName = ClamshellCatalog.PartName(worst.slot, worst.set).ToUpperInvariant();
            message = up
                ? $"DONATED {pName} TO {Get(f).name}: +{gain} REP — PROMOTED TO {RankName(rank)}!"
                : $"DONATED {pName} TO {Get(f).name}: +{gain} REP.";
            return true;
        }
    }

    /// <summary>
    /// Stateful Back-Alley Barter & Haggle Engine (resets dealer haggle patience every played match round).
    /// </summary>
    public static class BlackMarketBarter
    {
        private const int MaxPatience = 3;
        private static readonly Dictionary<string, int> _haggleDiscountPct = new Dictionary<string, int>();
        private static readonly Dictionary<string, int> _patienceLeft = new Dictionary<string, int>();

        public static void ClearForNewCycle()
        {
            _haggleDiscountPct.Clear();
            _patienceLeft.Clear();
        }

        public static int GetHaggleDiscountPct(string itemKey)
        {
            if (string.IsNullOrEmpty(itemKey)) return 0;
            return _haggleDiscountPct.TryGetValue(itemKey, out int pct) ? pct : 0;
        }

        public static int GetPatienceLeft(string itemKey)
        {
            if (string.IsNullOrEmpty(itemKey)) return MaxPatience;
            return _patienceLeft.TryGetValue(itemKey, out int p) ? p : MaxPatience;
        }

        public static int EffectivePrice(PilotProfile p, int basePrice, UndergroundFaction faction, string itemKey)
        {
            int rep = BlackMarketFactions.GetRep(p, faction);
            float facMult = 1f - BlackMarketFactions.DiscountRate(rep);
            float hagMult = 1f - (GetHaggleDiscountPct(itemKey) / 100f);
            return Mathf.Max(10, Mathf.RoundToInt(basePrice * facMult * hagMult));
        }

        public static int PartBarterValue(PilotProfile p, PartInstance part, UndergroundFaction faction)
        {
            if (part == null) return 0;
            int rep = BlackMarketFactions.GetRep(p, faction);
            float repBonus = 1f + BlackMarketFactions.BarterBonusRate(rep);
            var def = BlackMarketFactions.Get(faction);
            bool favored = ClamshellCatalog.WeightTier(part.set) == def.favoredWeight;
            float favorMult = favored ? 1.20f : 1.0f;
            return Mathf.Max(20, Mathf.RoundToInt(part.SellPrice * 1.35f * repBonus * favorMult));
        }

        public static int TotalBarterOfferValue(PilotProfile p, IReadOnlyList<PartInstance> offered, UndergroundFaction faction)
        {
            if (offered == null) return 0;
            int sum = 0;
            foreach (var part in offered) sum += PartBarterValue(p, part, faction);
            return sum;
        }

        public static bool TryHaggle(PilotProfile p, string itemKey, UndergroundFaction faction, out string feedback)
        {
            if (string.IsNullOrEmpty(itemKey)) { feedback = "SELECT AN ITEM TO HAGGLE."; return false; }
            int pat = GetPatienceLeft(itemKey);
            int curPct = GetHaggleDiscountPct(itemKey);
            if (curPct >= 36) { feedback = "GIDDY: \"36% OFF IS MY ROCK-BOTTOM CUT!\""; return false; }
            if (pat <= 0) { feedback = "GIDDY: \"NO MORE HAGGLING ON THIS PIECE. TAKE IT OR WALK.\""; return false; }

            int rank = BlackMarketFactions.GetRank(p, faction);
            float chance = 0.52f + rank * 0.08f;
            if (UnityEngine.Random.value <= chance)
            {
                int nextPct = Mathf.Min(36, curPct + 12);
                _haggleDiscountPct[itemKey] = nextPct;
                _patienceLeft[itemKey] = pat - 1;
                feedback = $"HAGGLE SUCCESS! {nextPct}% DEALER CUT LOCKED IN ({pat - 1} PATIENCE LEFT).";
                return true;
            }
            _patienceLeft[itemKey] = pat - 1;
            feedback = pat - 1 > 0
                ? $"GIDDY LAUGHED IT OFF ({pat - 1} PATIENCE LEFT)."
                : "GIDDY LOST PATIENCE! NO MORE HAGGLE DISCOUNTS THIS ROUND.";
            return false;
        }

        public static bool ExecuteBarterPart(PilotProfile p, PartInstance target, IReadOnlyList<PartInstance> offered, UndergroundFaction faction, out string feedback)
        {
            if (p == null || target == null) { feedback = "INVALID BARTER TARGET."; return false; }
            if (BlackMarketManager.IsSold(target.uid)) { feedback = "ITEM ALREADY SOLD."; return false; }
            var tier = ClamshellCatalog.WeightTier(target.set);
            if (!BlackMarketFactions.IsBlackMarketTierUnlocked(p, tier))
            {
                feedback = $"LOCKED — {BlackMarketFactions.TierGateLabel(tier)}.";
                return false;
            }
            int reqLv = ClamshellCatalog.RequiredLevel(target.rarity);
            if (p.Level < reqLv) { feedback = $"REQUIRES PILOT LEVEL {reqLv}."; return false; }

            int ask = EffectivePrice(p, target.valueScrap, faction, target.uid);
            int offerVal = TotalBarterOfferValue(p, offered, faction);
            int cashNeeded = Mathf.Max(0, ask - offerVal);
            if (p.scrap < cashNeeded)
            {
                feedback = $"NEED {cashNeeded:N0} MORE CR OR ADD ANOTHER SPARE PART.";
                return false;
            }

            p.EnsureSize();
            if (offered != null)
            {
                foreach (var sp in offered)
                {
                    if (sp != null && !p.IsPartEquipped(sp.uid)) p.partInventory.Remove(sp);
                }
            }
            if (!BlackMarketManager.BuyContrabandWithPrice(p, target, cashNeeded))
            {
                feedback = "COULD NOT COMPLETE BARTER.";
                return false;
            }
            int repGain = 15 + (offered != null ? offered.Count * 10 : 0);
            BlackMarketFactions.AddReputation(p, faction, repGain, out bool up);
            feedback = $"BARTER DEAL CLOSED! +{repGain} {BlackMarketFactions.Get(faction).shortTag} REP" + (up ? " (RANK UP!)" : "") + ".";
            return true;
        }

        public static bool ExecuteBarterChip(PilotProfile p, PilotChip target, IReadOnlyList<PartInstance> offered, UndergroundFaction faction, out string feedback)
        {
            if (p == null || target == null) { feedback = "SELECT AN ILLEGAL CHIP."; return false; }
            if (p.chips != null && p.chips.Contains(target.id)) { feedback = "CHIP ALREADY OWNED."; return false; }
            var tier = BlackMarketFactions.ChipTier(target.id);
            if (!BlackMarketFactions.IsBlackMarketTierUnlocked(p, tier))
            {
                feedback = $"LOCKED — {BlackMarketFactions.TierGateLabel(tier)}.";
                return false;
            }
            if (p.Level < target.minLevel) { feedback = $"REQUIRES PILOT LEVEL {target.minLevel}."; return false; }

            string key = "chip_" + target.id;
            int ask = EffectivePrice(p, target.cost, faction, key);
            int offerVal = TotalBarterOfferValue(p, offered, faction);
            int cashNeeded = Mathf.Max(0, ask - offerVal);
            if (p.scrap < cashNeeded)
            {
                feedback = $"NEED {cashNeeded:N0} MORE CR OR OFFER MORE SPARES.";
                return false;
            }

            p.EnsureSize();
            if (offered != null)
            {
                foreach (var sp in offered)
                {
                    if (sp != null && !p.IsPartEquipped(sp.uid)) p.partInventory.Remove(sp);
                }
            }
            if (!PilotUpgrades.BuyChipWithPrice(p, target, cashNeeded))
            {
                feedback = "COULD NOT INSTALL CHIP.";
                return false;
            }
            int repGain = 25 + (offered != null ? offered.Count * 12 : 0);
            BlackMarketFactions.AddReputation(p, faction, repGain, out bool up);
            feedback = $"INSTALLED {target.name}! +{repGain} {BlackMarketFactions.Get(faction).shortTag} REP" + (up ? " (RANK UP!)" : "") + ".";
            return true;
        }
    }
}
