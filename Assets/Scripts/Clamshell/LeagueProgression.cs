using System;
using System.Collections.Generic;
using UnityEngine;
using IronFauna.Brawl;
using IronFauna.Core;
using IronFauna.Pilots;

namespace IronFauna.Clamshell
{
    /// <summary>
    /// 5-Tier Fighting League Progression System:
    /// Players begin at League 1 (Scrap Pit League) on a 100% BARE, UNARMORED ENDOSKELETON frame
    /// against bare-frame rivals. Clearing each 5-round League unlocks the next Division, grants a
    /// guaranteed End-of-League Part Crate + Scrap payout, and permanently unlocks higher armor tiers
    /// in the Shop so you build your mech from raw steel to a Masterwork Champion!
    /// </summary>
    public static class LeagueProgression
    {
        public const int LeagueCount = 5;
        public const int RoundsPerLeague = 5;

        public sealed class LeagueDef
        {
            public int index;                    // 0..4
            public string shortCode;             // "L1" .. "L5"
            public string name;                  // "SCRAP PIT LEAGUE"
            public string divisionTag;           // "BARE FRAME DIVISION"
            public string armorRuleDesc;         // "Rivals fight in bare unarmored frames (0-6 plates)."
            public string unlockRewardSummary;   // "UNLOCKS UNCOMMON & RARE PARTS + 500 CR + 2 PART CRATES"
            public string bossCallsign;
            public string bossStyle;
            public string bossNote;
            public int bossPreset;
            public int completionScrapBonus;
            public PartRarity rewardMinRarity;
            public PartRarity rewardMaxRarity;
            public PartRarity maxShopRarityUnlockedAfter;
            public int[] roundArmorSlots;        // exact armor slots plated on rivals (rounds 1..5)
            public int[] roundAiMoveTiers;       // 0 = rookie basic punches only .. 4 = full martial arts mastery
            public float[] roundSkills;
            public float[] roundHpMults;
            public BrawlStageId[] stages;
            public string[] rivalNames;
            public string[] rivalStyles;
            public int[] rivalPresets;
        }

        public static readonly LeagueDef[] Leagues =
        {
            // LEAGUE 1: Bare Endoskeleton Division — everyone starts unarmored!
            new LeagueDef
            {
                index = 0,
                shortCode = "L1",
                name = "SCRAP PIT LEAGUE",
                divisionTag = "BARE FRAME DIVISION",
                armorRuleDesc = "Raw steel-on-steel: rivals fight in bare unarmored frames (0-6 scrap plates).",
                unlockRewardSummary = "UNLOCKS UNCOMMON & RARE PARTS + 500 CR + 2 PART CRATES",
                bossCallsign = "RUST JAW",
                bossStyle = "SCRAPYARD BOSS // PATCHWORK BRAWLER",
                bossNote = "Bolted 6 junkyard plates onto his fists, chest, and jaw. Break his guard and take the League 1 title!",
                bossPreset = 3,
                completionScrapBonus = 500,
                rewardMinRarity = PartRarity.Uncommon,
                rewardMaxRarity = PartRarity.Rare,
                maxShopRarityUnlockedAfter = PartRarity.Rare,
                roundArmorSlots  = new[] { 0, 0, 2, 4, 6 },
                roundAiMoveTiers = new[] { 0, 0, 1, 1, 2 },
                roundSkills      = new[] { 0.22f, 0.28f, 0.34f, 0.40f, 0.48f },
                roundHpMults     = new[] { 0.68f, 0.74f, 0.80f, 0.86f, 1.00f },
                stages = new[]
                {
                    BrawlStageId.FightClub,
                    BrawlStageId.ScrapyardColosseum,
                    BrawlStageId.ConstructionSite,
                    BrawlStageId.MainStreet,
                    BrawlStageId.FoundryCrucible,
                },
                rivalNames   = new[] { "TIN CAN", "SPARKY-9", "BOLT RUNNER", "REBAR KID" },
                rivalStyles  = new[] { "BARE SCRAPPER", "PIT BOXER", "STREET KICKER", "ALLEY GRAPPLER" },
                rivalPresets = new[] { 0, 6, 4, 3 },
            },

            // LEAGUE 2: Light / Patchwork Armor Division
            new LeagueDef
            {
                index = 1,
                shortCode = "L2",
                name = "IRON CIRCUIT",
                divisionTag = "PATCHWORK ARMOR DIVISION",
                armorRuleDesc = "Half-plated street fighters (6-12 armor plates) with exposed joints.",
                unlockRewardSummary = "UNLOCKS SUPERIOR & EPIC PARTS + 900 CR + 2 PART CRATES",
                bossCallsign = "IRON WARDEN",
                bossStyle = "CIRCUIT BOSS // WELDED ENFORCER",
                bossNote = "Heavy patchwork armor across torso, arms, and shins. Use combos and throws to crack his plating!",
                bossPreset = 8,
                completionScrapBonus = 900,
                rewardMinRarity = PartRarity.Superior,
                rewardMaxRarity = PartRarity.Epic,
                maxShopRarityUnlockedAfter = PartRarity.Epic,
                roundArmorSlots  = new[] { 6, 8, 9, 10, 12 },
                roundAiMoveTiers = new[] { 1, 2, 2, 2, 3 },
                roundSkills      = new[] { 0.44f, 0.49f, 0.54f, 0.59f, 0.66f },
                roundHpMults     = new[] { 0.90f, 0.95f, 1.00f, 1.06f, 1.22f },
                stages = new[]
                {
                    BrawlStageId.MainStreet,
                    BrawlStageId.CarDealership,
                    BrawlStageId.BasaltMesa,
                    BrawlStageId.RedwoodForest,
                    BrawlStageId.RomanColosseum,
                },
                rivalNames   = new[] { "MANTIS-07", "AFTERBURN", "RIPJAW", "OVERCLOCK" },
                rivalStyles  = new[] { "NAK MUAY STRIKER", "BLITZ FEATHERWEIGHT", "MAT SUBMISSIONIST", "SPEED BOXER" },
                rivalPresets = new[] { 1, 4, 3, 6 },
            },

            // LEAGUE 3: Heavy Armored Division
            new LeagueDef
            {
                index = 2,
                shortCode = "L3",
                name = "TITAN DIVISION",
                divisionTag = "HEAVY ARMORED DIVISION",
                armorRuleDesc = "Armored heavyweights & tactical veterans (11-16 armor plates).",
                unlockRewardSummary = "UNLOCKS EXOTIC PARTS + 1,500 CR + 2 EXOTIC PART CRATES",
                bossCallsign = "WARDEN KRAG",
                bossStyle = "DIVISION BOSS // SUPER-HEAVY SIEGE",
                bossNote = "Oversized heavy juggernaut. +45% hull and bone-crushing slams — wear him down and stay mobile!",
                bossPreset = 5,
                completionScrapBonus = 1500,
                rewardMinRarity = PartRarity.Exotic,
                rewardMaxRarity = PartRarity.Exotic,
                maxShopRarityUnlockedAfter = PartRarity.Exotic,
                roundArmorSlots  = new[] { 11, 12, 13, 15, 16 },
                roundAiMoveTiers = new[] { 2, 3, 3, 3, 3 },
                roundSkills      = new[] { 0.58f, 0.63f, 0.68f, 0.72f, 0.78f },
                roundHpMults     = new[] { 1.04f, 1.10f, 1.16f, 1.22f, 1.42f },
                stages = new[]
                {
                    BrawlStageId.Aquarium,
                    BrawlStageId.GlacierTrench,
                    BrawlStageId.FoundryCrucible,
                    BrawlStageId.NeoMetroCity,
                    BrawlStageId.RomanColosseum,
                },
                rivalNames   = new[] { "VOLTAIC", "AEGIS-IX", "SALVO", "BASTION" },
                rivalStyles  = new[] { "CLINCH SUPLEXER", "ROOTED COUNTER", "IRON CRUSHER", "COLOSSUS TANK" },
                rivalPresets = new[] { 7, 9, 8, 5 },
            },

            // LEAGUE 4: Full-Plate Premier Division
            new LeagueDef
            {
                index = 3,
                shortCode = "L4",
                name = "CHROME PREMIER",
                divisionTag = "FULL-PLATE VETERANS",
                armorRuleDesc = "Near-full & full 18-slot armored pros with black-market hardware.",
                unlockRewardSummary = "UNLOCKS LEGENDARY PARTS + 2,400 CR + 2 LEGENDARY CRATES",
                bossCallsign = "SOLARIS REX",
                bossStyle = "PREMIER BOSS // GILDED DESTROYER",
                bossNote = "Full 18-slot veteran with blistering counters and high poise. Come fully armored and repaired!",
                bossPreset = 2,
                completionScrapBonus = 2400,
                rewardMinRarity = PartRarity.Legendary,
                rewardMaxRarity = PartRarity.Legendary,
                maxShopRarityUnlockedAfter = PartRarity.Legendary,
                roundArmorSlots  = new[] { 15, 16, 17, 18, 18 },
                roundAiMoveTiers = new[] { 3, 3, 4, 4, 4 },
                roundSkills      = new[] { 0.70f, 0.75f, 0.80f, 0.84f, 0.89f },
                roundHpMults     = new[] { 1.18f, 1.24f, 1.30f, 1.36f, 1.62f },
                stages = new[]
                {
                    BrawlStageId.NeoMetroCity,
                    BrawlStageId.SkyscraperRooftop,
                    BrawlStageId.GlacierTrench,
                    BrawlStageId.OrbitalDish,
                    BrawlStageId.WrestlingRing,
                },
                rivalNames   = new[] { "RONIN-V", "WRAITH-0", "KRAKEN-IX", "ONI FURY" },
                rivalStyles  = new[] { "LAMELLAR DUELIST", "PHASE ASSASSIN", "ABYSS GRAPPLER", "WRATH STRIKER" },
                rivalPresets = new[] { 1, 4, 7, 8 },
            },

            // LEAGUE 5: Apex Grand Championship
            new LeagueDef
            {
                index = 4,
                shortCode = "L5",
                name = "APEX CHAMPIONSHIP",
                divisionTag = "MASTERWORK & MYTHIC ELITE",
                armorRuleDesc = "Full 18-slot champions culminating in the undefeated Grand Master.",
                unlockRewardSummary = "UNLOCKS MYTHIC PARTS + 4,000 CR + MYTHIC CHAMPION CRATE",
                bossCallsign = "GRANDMASTER APEX",
                bossStyle = "FINAL BOSS // UNDEFEATED CHAMPION",
                bossNote = "Maximum AI: reads & parries combos, double hull, iron limbs. Only fully forged champions survive.",
                bossPreset = 2,
                completionScrapBonus = 4000,
                rewardMinRarity = PartRarity.Legendary,
                rewardMaxRarity = PartRarity.Mythic,
                maxShopRarityUnlockedAfter = PartRarity.Mythic,
                roundArmorSlots  = new[] { 18, 18, 18, 18, 18 },
                roundAiMoveTiers = new[] { 4, 4, 4, 4, 4 },
                roundSkills      = new[] { 0.82f, 0.86f, 0.90f, 0.94f, 0.99f },
                roundHpMults     = new[] { 1.32f, 1.42f, 1.52f, 1.62f, 1.92f },
                stages = new[]
                {
                    BrawlStageId.SkyscraperRooftop,
                    BrawlStageId.OrbitalDish,
                    BrawlStageId.Aquarium,
                    BrawlStageId.RomanColosseum,
                    BrawlStageId.WrestlingRing,
                },
                rivalNames   = new[] { "TEMPEST-X", "SERAPH-7", "PHARAOH-K", "VOID KING" },
                rivalStyles  = new[] { "STORM RUSHDOWN", "RADIANT COUNTER", "SOLAR JUGGERNAUT", "SINGULARITY BRAWLER" },
                rivalPresets = new[] { 6, 9, 5, 2 },
            },
        };

        /// <summary>Natural visual order in which fighters bolt armor onto a bare frame (fists -> chest -> head -> shins -> shoulders -> ...).</summary>
        private static readonly ClamshellSlot[] PlatePriorityOrder =
        {
            ClamshellSlot.HandFront,
            ClamshellSlot.BodyFront,
            ClamshellSlot.HeadFront,
            ClamshellSlot.CalfFront,
            ClamshellSlot.ShoulderFront,
            ClamshellSlot.LowerArmFront,
            ClamshellSlot.FootFront,
            ClamshellSlot.ThighFront,
            ClamshellSlot.BodyBack,
            ClamshellSlot.UpperArmFront,
            ClamshellSlot.HeadBack,
            ClamshellSlot.ShoulderBack,
            ClamshellSlot.HandBack,
            ClamshellSlot.CalfBack,
            ClamshellSlot.LowerArmBack,
            ClamshellSlot.ThighBack,
            ClamshellSlot.FootBack,
            ClamshellSlot.UpperArmBack,
        };

        public static LeagueDef Get(int leagueIndex) => Leagues[Mathf.Clamp(leagueIndex, 0, LeagueCount - 1)];

        public const int WeightDivisionCount = 3; // 0 = LIGHTWEIGHT, 1 = MIDDLEWEIGHT, 2 = HEAVYWEIGHT

        public static string WeightDivisionName(int div)
        {
            switch (Mathf.Clamp(div, 0, WeightDivisionCount - 1))
            {
                case 0: return "LIGHTWEIGHT";
                case 1: return "MIDDLEWEIGHT";
                default: return "HEAVYWEIGHT";
            }
        }

        public static string WeightDivisionShort(int div)
        {
            switch (Mathf.Clamp(div, 0, WeightDivisionCount - 1))
            {
                case 0: return "LIGHT";
                case 1: return "MID";
                default: return "HEAVY";
            }
        }

        public static Color WeightDivisionColor(int div)
        {
            switch (Mathf.Clamp(div, 0, WeightDivisionCount - 1))
            {
                case 0: return IronFaunaPalette.CyanEnergy;
                case 1: return IronFaunaPalette.OrangeJointCore;
                default: return IronFaunaPalette.HazardYellow;
            }
        }

        public static int ChassisUpgradeCost(int weightTier)
        {
            switch (Mathf.Clamp(weightTier, 0, WeightDivisionCount - 1))
            {
                case 0: return 0;    // Lightweight chassis is included from the start
                case 1: return 1200; // Middleweight chassis upgrade (after winning Lightweight Apex)
                default: return 2800; // Heavyweight chassis upgrade (after winning Middleweight Apex)
            }
        }

        public static int CurrentWeightDivision(PilotProfile p) => p != null ? Mathf.Clamp(p.weightDivision, 0, WeightDivisionCount - 1) : 0;

        public static bool IsWeightTierUnlocked(PilotProfile p, int tier)
        {
            if (tier <= 0) return true;
            return p != null && p.unlockedWeightTier >= tier;
        }

        public static bool IsWeightTierOwned(PilotProfile p, int tier)
        {
            if (tier <= 0) return true;
            return p != null && p.ownedWeightTier >= tier;
        }

        public static bool IsWeightClassOwned(PilotProfile p, MechWeightClass wc) => IsWeightTierOwned(p, (int)wc);

        public static bool BuyWeightChassisTier(PilotProfile p, int tier, out string message)
        {
            if (p == null) { message = "NO ACTIVE PILOT"; return false; }
            p.EnsureSize();
            tier = Mathf.Clamp(tier, 0, WeightDivisionCount - 1);
            if (tier <= p.ownedWeightTier) { message = $"{WeightDivisionName(tier)} CHASSIS ALREADY OWNED!"; return true; }
            if (tier > p.unlockedWeightTier)
            {
                string prev = WeightDivisionName(tier - 1);
                message = $"LOCKED — WIN {prev} APEX CHAMPIONSHIP (L5) FIRST!";
                return false;
            }
            int cost = ChassisUpgradeCost(tier);
            if (p.scrap < cost)
            {
                message = $"NEED {cost:N0} SCRAP TO BUY {WeightDivisionName(tier)} CHASSIS!";
                return false;
            }
            p.scrap -= cost;
            p.ownedWeightTier = tier;
            var wc = (MechWeightClass)tier;
            if (p.loadout != null)
            {
                p.loadout.torsoWeight = wc;
                p.loadout.legWeight = wc;
            }
            PilotStore.Save();
            message = $"UPGRADED TO {WeightDivisionName(tier)} CHASSIS! (-{cost:N0} CR)";
            return true;
        }

        public static int ClearedLeagues(PilotProfile p) => p != null ? Mathf.Clamp(p.highestClearedLeague, 0, LeagueCount) : 0;

        /// <summary>
        /// Shop rarity unlocks never regress when you win Apex and start the next Weight Division's L1-L5 climb!
        /// </summary>
        public static int EffectiveShopClearedLeagues(PilotProfile p)
        {
            if (p == null) return 0;
            return p.unlockedWeightTier > 0 ? LeagueCount : ClearedLeagues(p);
        }

        public static int ActiveLeagueIndex(PilotProfile p) => Mathf.Clamp(ClearedLeagues(p), 0, LeagueCount - 1);

        public static bool IsLeagueUnlocked(PilotProfile p, int leagueIndex) => leagueIndex <= ClearedLeagues(p);

        public static bool IsLeagueCleared(PilotProfile p, int leagueIndex) => ClearedLeagues(p) > leagueIndex;

        /// <summary>How many Leagues must be cleared to unlock a part rarity in the Shop (0 = available immediately in League 1).</summary>
        public static int RequiredClearedLeague(PartRarity r)
        {
            switch (r)
            {
                case PartRarity.Common:    return 0; // League 1 starter shop
                case PartRarity.Uncommon:  return 1; // Unlocked by clearing League 1: Scrap Pit
                case PartRarity.Rare:      return 1; // Unlocked by clearing League 1: Scrap Pit
                case PartRarity.Superior:  return 2; // Unlocked by clearing League 2: Iron Circuit
                case PartRarity.Epic:      return 2; // Unlocked by clearing League 2: Iron Circuit
                case PartRarity.Exotic:    return 3; // Unlocked by clearing League 3: Titan Division
                case PartRarity.Legendary: return 4; // Unlocked by clearing League 4: Chrome Premier
                case PartRarity.Mythic:    return 5; // Unlocked by clearing League 5: Apex Championship
                default:                   return 0;
            }
        }

        public static int RequiredClearedLeague(ClamshellSlot slot, ClamshellSetArchetype set) =>
            RequiredClearedLeague(ClamshellCatalog.RarityForPart(slot, set));

        public static bool MeetsWeightTierForPart(PilotProfile p, ClamshellSetArchetype set) =>
            IsWeightTierUnlocked(p, (int)ClamshellCatalog.WeightTier(set));

        public static string WeightTierGateLabel(MechWeightClass wc) =>
            wc == MechWeightClass.Medium ? "WIN LIGHT APEX" : wc == MechWeightClass.Heavy ? "WIN MID APEX" : "";

        public static bool MeetsLeagueForPart(PilotProfile p, ClamshellSlot slot, ClamshellSetArchetype set) =>
            MeetsWeightTierForPart(p, set) && EffectiveShopClearedLeagues(p) >= RequiredClearedLeague(slot, set);

        public static string LeagueGateLabel(PilotProfile p, ClamshellSlot slot, ClamshellSetArchetype set)
        {
            if (!MeetsWeightTierForPart(p, set))
                return WeightTierGateLabel(ClamshellCatalog.WeightTier(set));
            return LeagueGateLabel(slot, set);
        }

        public static PartRarity MaxUnlockedRarity(PilotProfile p)
        {
            int c = EffectiveShopClearedLeagues(p);
            if (c >= 5) return PartRarity.Mythic;
            if (c >= 4) return PartRarity.Legendary;
            if (c >= 3) return PartRarity.Exotic;
            if (c >= 2) return PartRarity.Epic;
            if (c >= 1) return PartRarity.Rare;
            return PartRarity.Common;
        }

        public static string LeagueGateLabel(PartRarity r)
        {
            int req = RequiredClearedLeague(r);
            if (req <= 0) return "";
            var def = Get(req - 1);
            return $"CLEAR {def.shortCode}: {def.name.Split(' ')[0]}";
        }

        public static string LeagueGateLabel(ClamshellSlot slot, ClamshellSetArchetype set) =>
            LeagueGateLabel(ClamshellCatalog.RarityForPart(slot, set));

        public static Color LeagueColor(int leagueIndex)
        {
            switch (Mathf.Clamp(leagueIndex, 0, LeagueCount - 1))
            {
                case 0: return IronFaunaPalette.RarityCommon;
                case 1: return IronFaunaPalette.CyanEnergy;
                case 2: return IronFaunaPalette.OrangeJointCore;
                case 3: return IronFaunaPalette.RarityExotic;
                default: return IronFaunaPalette.HazardYellow;
            }
        }

        /// <summary>
        /// Strips a preset loadout down to exact <paramref name="platedSlotCount"/> armor pieces (0 = 100% bare endoskeleton,
        /// 18 = full armor). Keeps iconic silhouette slots first with deterministic variation so every opponent looks distinct!
        /// </summary>
        public static void ApplyArmorCoverage(MechLoadout loadout, int platedSlotCount, int seed = 0)
        {
            if (loadout == null) return;
            int keep = Mathf.Clamp(platedSlotCount, 0, MechLoadout.SlotCount);
            if (keep >= MechLoadout.SlotCount) return;

            if (keep <= 0)
            {
                for (int i = 0; i < MechLoadout.SlotCount; i++) loadout.SetEmpty((ClamshellSlot)i);
                return;
            }

            // Pick 'keep' slots from PlatePriorityOrder with slight deterministic shuffle in the middle band for variety
            var keepSet = new HashSet<ClamshellSlot>();
            int offset = Math.Abs(seed) % 3;
            for (int i = 0; i < PlatePriorityOrder.Length && keepSet.Count < keep; i++)
            {
                int idx = (i < 2) ? i : ((i + offset) % PlatePriorityOrder.Length);
                keepSet.Add(PlatePriorityOrder[idx]);
            }
            for (int i = 0; i < PlatePriorityOrder.Length && keepSet.Count < keep; i++)
                keepSet.Add(PlatePriorityOrder[i]);

            for (int i = 0; i < MechLoadout.SlotCount; i++)
            {
                var sl = (ClamshellSlot)i;
                if (!keepSet.Contains(sl)) loadout.SetEmpty(sl);
            }
        }

        /// <summary>Suggested bot armor count for FFA / Squad / Pit bots matching the player's current League.</summary>
        public static int BotArmorSlotsForLeague(int leagueIndex, int botSeed)
        {
            int l = Mathf.Clamp(leagueIndex, 0, LeagueCount - 1);
            switch (l)
            {
                case 0: return (Math.Abs(botSeed) % 3 == 0) ? 2 : 0;           // League 1: mostly bare endoskeletons!
                case 1: return 6 + (Math.Abs(botSeed) % 5);                    // League 2: 6..10 patchwork plates
                case 2: return 11 + (Math.Abs(botSeed) % 5);                   // League 3: 11..15 heavy plates
                case 3: return 15 + (Math.Abs(botSeed) % 4);                   // League 4: 15..18 full-plate pros
                default: return 18;                                             // League 5: full 18-slot elite
            }
        }

        /// <summary>Rolls a post-match salvaged part bounded by the pilot's unlocked League rarity tier!</summary>
        public static PartInstance RollLeagueSalvagePart(PilotProfile p)
        {
            PartRarity maxR = MaxUnlockedRarity(p);
            int maxIdx = (int)maxR;
            int minIdx = Mathf.Max(0, maxIdx - 1);
            PartRarity tier = (PartRarity)UnityEngine.Random.Range(minIdx, maxIdx + 1);
            var slot = PickUnownedOrRandomSlot(p);
            var style = PickStyleForRarity(slot, tier);
            return PartGenerator.RollPart(slot, style, tier, false);
        }

        /// <summary>
        /// Grants the End-of-League completion rewards: unlocks the next League + new Shop part rarities,
        /// pays Scrap bonus, and drops 2 guaranteed new-tier Armor Parts directly into the pilot's Locker!
        /// </summary>
        public static string GrantLeagueCompletionRewards(PilotProfile p, int leagueIndex)
        {
            if (p == null) return "";
            p.EnsureSize();
            var def = Get(leagueIndex);
            bool firstClear = p.highestClearedLeague <= leagueIndex;
            int prevDiv = p.weightDivision;
            bool promotedDivision = false;

            if (leagueIndex >= LeagueCount - 1)
            {
                // Winning League 5 (Apex Championship) completes the current Weight Division!
                // Lightweight Apex -> unlocks Middleweight & restarts L1-L5 in Middleweight!
                // Middleweight Apex -> unlocks Heavyweight & restarts L1-L5 in Heavyweight!
                // Heavyweight Apex -> crowns Undisputed Heavyweight Grand Champion!
                if (p.weightDivision == 0)
                {
                    p.unlockedWeightTier = Mathf.Max(p.unlockedWeightTier, 1);
                    p.weightDivision = 1;
                    p.highestClearedLeague = 0; // Restart L1-L5 in Middleweight Division!
                    promotedDivision = true;
                }
                else if (p.weightDivision == 1)
                {
                    p.unlockedWeightTier = Mathf.Max(p.unlockedWeightTier, 2);
                    p.weightDivision = 2;
                    p.highestClearedLeague = 0; // Restart L1-L5 in Heavyweight Division!
                    promotedDivision = true;
                }
                else
                {
                    p.heavyweightApexCleared = true;
                    p.highestClearedLeague = LeagueCount;
                }
            }
            else if (firstClear)
            {
                p.highestClearedLeague = Mathf.Clamp(leagueIndex + 1, 0, LeagueCount);
            }

            int scrapAward = (firstClear || promotedDivision) ? def.completionScrapBonus : Mathf.RoundToInt(def.completionScrapBonus * 0.5f);
            p.scrap += scrapAward;

            var grantedNames = new List<string>();
            int crates = 2;
            for (int c = 0; c < crates; c++)
            {
                PartRarity tier = c == crates - 1 ? def.rewardMaxRarity : def.rewardMinRarity;
                var slot = PickUnownedOrRandomSlot(p);
                var style = PickStyleForRarity(slot, tier);
                var inst = PartGenerator.RollPart(slot, style, tier, false);
                p.AddInventoryPart(inst, equipImmediately: false);
                grantedNames.Add($"[{ClamshellCatalog.RarityLabel(tier)}] {ClamshellCatalog.PartName(slot, style).ToUpperInvariant()}");
            }
            PilotStore.Save();

            string unlockLine;
            if (promotedDivision)
            {
                string nextDiv = WeightDivisionName(p.weightDivision);
                int nextCost = ChassisUpgradeCost(p.weightDivision);
                unlockLine = $"{WeightDivisionName(prevDiv)} APEX CHAMPION! MOVED TO {nextDiv} DIVISION (L1-L5) — BUY {nextDiv} CHASSIS ({nextCost:N0} CR) IN LOCKER -> FRAME!";
            }
            else if (leagueIndex >= LeagueCount - 1)
            {
                unlockLine = "UNDISPUTED HEAVYWEIGHT APEX GRAND CHAMPION! ALL 3 WEIGHT DIVISIONS CONQUERED!";
            }
            else if (firstClear)
            {
                unlockLine = $"[{WeightDivisionShort(p.weightDivision)}] UNLOCKED {Get(leagueIndex + 1).name} + {ClamshellCatalog.RarityLabel(def.rewardMinRarity)}/{ClamshellCatalog.RarityLabel(def.rewardMaxRarity)} SHOP PARTS!";
            }
            else
            {
                unlockLine = $"[{WeightDivisionShort(p.weightDivision)}] {def.name} REPEAT CLEAR!";
            }
            return $"{unlockLine}  +{scrapAward:N0} CR  //  CRATES: {string.Join(" + ", grantedNames)}";
        }

        private static ClamshellSlot PickUnownedOrRandomSlot(PilotProfile p)
        {
            var emptySlots = new List<ClamshellSlot>();
            if (p != null && p.loadout != null)
            {
                for (int i = 0; i < MechLoadout.SlotCount; i++)
                {
                    var sl = (ClamshellSlot)i;
                    if (p.loadout.IsSlotEmpty(sl)) emptySlots.Add(sl);
                }
            }
            if (emptySlots.Count > 0) return emptySlots[UnityEngine.Random.Range(0, emptySlots.Count)];
            return (ClamshellSlot)UnityEngine.Random.Range(0, MechLoadout.SlotCount);
        }

        private static ClamshellSetArchetype PickStyleForRarity(ClamshellSlot slot, PartRarity tier)
        {
            var matches = new List<ClamshellSetArchetype>();
            for (int i = 0; i < ClamshellCatalog.SetCount; i++)
            {
                var st = (ClamshellSetArchetype)i;
                if (ClamshellCatalog.RarityForPart(slot, st) == tier) matches.Add(st);
            }
            return matches.Count > 0
                ? matches[UnityEngine.Random.Range(0, matches.Count)]
                : ClamshellCatalog.Random();
        }
    }
}
