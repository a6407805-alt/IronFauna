using System;
using System.Collections.Generic;
using UnityEngine;
using IronFauna.Combat;
using IronFauna.Core;
using IronFauna.Pilots;

namespace IronFauna.Clamshell
{
    /// <summary>
    /// Dynamic Mech Power Rating & Automatic Rank System (F -> E -> D -> C -> B -> A -> S).
    /// Evaluates EVERY robot (both the player's upgraded mech and every AI rival bot) from its
    /// actual completed upgrades: equipped armor plates + rarity, permanent upgrade tracks,
    /// workshop mods, black-market chips, and unlocked Dojo abilities.
    /// Brackets are dynamically generated around each bot's live Rank!
    /// </summary>
    public static class MechRankSystem
    {
        public const int RankCount = 7; // F=0, E=1, D=2, C=3, B=4, A=5, S=6

        public struct RankInfo
        {
            public int tier;             // 0..6 (F..S)
            public string letter;        // "F", "E", "D", "C", "B", "A", "S"
            public string title;         // "SCRAP ROOKIE", "STREET IRON", ...
            public int powerRating;      // exact computed PWR
            public int nextTierPower;    // PWR needed for next rank (0 if S)
            public int armorSlots;       // 0..18 plated slots
            public int upgradeCount;     // completed upgrade tracks + workshop mods + chips + extra moves
            public Color color;

            public string Badge => $"[{letter}] {title}";
            public string ShortBadge => $"[{letter} · {powerRating} PWR]";
        }

        private static readonly string[] Letters = { "F", "E", "D", "C", "B", "A", "S" };
        private static readonly string[] Titles =
        {
            "SCRAP ROOKIE",
            "STREET IRON",
            "CIRCUIT PRO",
            "TITAN HEAVY",
            "CHROME ELITE",
            "MASTERWORK",
            "APEX LEGEND",
        };
        private static readonly int[] Thresholds = { 0, 150, 350, 625, 1000, 1450, 1900 };

        public static string LetterFor(int tier) => Letters[Mathf.Clamp(tier, 0, RankCount - 1)];
        public static string TitleFor(int tier) => Titles[Mathf.Clamp(tier, 0, RankCount - 1)];
        public static int ThresholdFor(int tier) => Thresholds[Mathf.Clamp(tier, 0, RankCount - 1)];

        public static Color ColorFor(int tier)
        {
            switch (Mathf.Clamp(tier, 0, RankCount - 1))
            {
                case 0: return IronFaunaPalette.RarityCommon;
                case 1: return IronFaunaPalette.RarityUncommon;
                case 2: return IronFaunaPalette.CyanEnergy;
                case 3: return IronFaunaPalette.OrangeJointCore;
                case 4: return IronFaunaPalette.RarityEpic;
                case 5: return IronFaunaPalette.RarityExotic;
                default: return IronFaunaPalette.HazardYellow;
            }
        }

        public static int TierForPower(int pwr)
        {
            for (int i = RankCount - 1; i >= 0; i--)
                if (pwr >= Thresholds[i]) return i;
            return 0;
        }

        /// <summary>Maps a 0..6 Mech Rank tier cleanly to a 0..4 League unlock tier (F->L1, E/D->L2, C->L3, B->L4, A/S->L5).</summary>
        public static int LeagueIndexForRankTier(int rankTier)
        {
            switch (Mathf.Clamp(rankTier, 0, RankCount - 1))
            {
                case 0: return 0; // F -> Scrap Pit (L1)
                case 1: return 1; // E -> Iron Circuit (L2)
                case 2: return 1; // D -> Iron Circuit (L2)
                case 3: return 2; // C -> Titan Division (L3)
                case 4: return 3; // B -> Chrome Premier (L4)
                default: return 4; // A / S -> Apex Championship (L5)
            }
        }

        private static int PointsForRarity(PartRarity r)
        {
            switch (r)
            {
                case PartRarity.Common:    return 12;
                case PartRarity.Uncommon:  return 18;
                case PartRarity.Rare:      return 24;
                case PartRarity.Superior:  return 32;
                case PartRarity.Epic:      return 40;
                case PartRarity.Exotic:    return 50;
                case PartRarity.Legendary: return 62;
                case PartRarity.Mythic:    return 75;
                default:                   return 12;
            }
        }

        /// <summary>Evaluates a player's live Bot Rank directly from their PilotProfile + equipped MechLoadout.</summary>
        public static RankInfo EvaluatePilot(PilotProfile p, MechLoadout loadoutOverride = null)
        {
            var l = loadoutOverride ?? (p != null ? p.loadout : null);
            int pwr = 0;
            int filled = 0;
            int upgrades = 0;

            if (l != null)
            {
                for (int i = 0; i < MechLoadout.SlotCount; i++)
                {
                    var sl = (ClamshellSlot)i;
                    if (l.IsSlotEmpty(sl)) continue;
                    filled++;
                    pwr += PointsForRarity(ClamshellCatalog.RarityForPart(sl, l.Get(sl)));
                }
                // Chassis weight-class upgrades boost bot Power Rating (Light=0, Medium=+60/half, Heavy=+120/half)
                if (l.torsoWeight == MechWeightClass.Medium) { pwr += 60; upgrades++; }
                else if (l.torsoWeight == MechWeightClass.Heavy) { pwr += 120; upgrades += 2; }
                if (l.legWeight == MechWeightClass.Medium) { pwr += 60; upgrades++; }
                else if (l.legWeight == MechWeightClass.Heavy) { pwr += 120; upgrades += 2; }
            }

            if (p != null)
            {
                p.EnsureSize();
                for (int t = 0; t < PilotUpgrades.TrackCount; t++)
                {
                    int lv = p.UpgradeLevel(t);
                    pwr += lv * 28;
                    upgrades += lv;
                }
                if (p.chips != null)
                {
                    foreach (var cid in p.chips)
                    {
                        if (!p.IsChipActive(cid)) continue;
                        pwr += 75;
                        upgrades++;
                    }
                }
                if (p.tournamentMods != null)
                {
                    foreach (var mid in p.tournamentMods)
                    {
                        if (string.IsNullOrEmpty(mid)) continue;
                        // Avoid double-counting chips that share an id with pilot.chips
                        if (p.chips != null && p.chips.Contains(mid)) continue;
                        pwr += 45;
                        upgrades++;
                    }
                }
                if (p.unlockedMoves != null)
                {
                    int extraMoves = Mathf.Max(0, p.unlockedMoves.Count - CombatMoveCatalog.StarterMoveIds.Length);
                    pwr += extraMoves * 16;
                    upgrades += extraMoves;
                }
            }

            return BuildInfo(pwr, filled, upgrades);
        }

        /// <summary>Evaluates any AI bot directly from its loadout, visual mods, and AI move tier.</summary>
        public static RankInfo EvaluateBot(MechLoadout l, List<string> mods, int aiMoveTier, int bossTier = 0)
        {
            int pwr = 0;
            int filled = 0;
            int upgrades = 0;

            if (l != null)
            {
                for (int i = 0; i < MechLoadout.SlotCount; i++)
                {
                    var sl = (ClamshellSlot)i;
                    if (l.IsSlotEmpty(sl)) continue;
                    filled++;
                    pwr += PointsForRarity(ClamshellCatalog.RarityForPart(sl, l.Get(sl)));
                }
                // Chassis weight-class upgrades boost bot Power Rating (Light=0, Medium=+60/half, Heavy=+120/half)
                if (l.torsoWeight == MechWeightClass.Medium) { pwr += 60; upgrades++; }
                else if (l.torsoWeight == MechWeightClass.Heavy) { pwr += 120; upgrades += 2; }
                if (l.legWeight == MechWeightClass.Medium) { pwr += 60; upgrades++; }
                else if (l.legWeight == MechWeightClass.Heavy) { pwr += 120; upgrades += 2; }
            }

            if (mods != null)
            {
                foreach (var mid in mods)
                {
                    if (string.IsNullOrEmpty(mid)) continue;
                    bool isChip = PilotUpgrades.Chip(mid) != null;
                    pwr += isChip ? 75 : 45;
                    upgrades++;
                }
            }

            pwr += Mathf.Clamp(aiMoveTier, 0, 4) * 35;
            if (bossTier >= 2) pwr += 220;
            else if (bossTier == 1) pwr += 90;

            return BuildInfo(pwr, filled, upgrades);
        }

        /// <summary>
        /// Derives fair, rank-matched armor slots, AI move tier, skill, hull multiplier, and workshop mods
        /// for an AI rival targeting <paramref name="targetPower"/> PWR!
        /// </summary>
        public static void ConfigureBotForTargetPower(
            int targetPower,
            bool isBoss,
            out int armorSlots,
            out int aiMoveTier,
            out float skill,
            out float hpMult,
            out List<string> mods)
        {
            int p = Mathf.Max(0, targetPower);
            mods = new List<string>();

            // Armor coverage grows smoothly from 0/18 (bare rookie at 0-30 PWR) up to 18/18 (750+ PWR)
            if (p < 30) armorSlots = 0;
            else if (p < 75) armorSlots = 1 + (p - 30) / 22;     // 1..2 plates
            else if (p < 160) armorSlots = 3 + (p - 75) / 28;    // 3..5 plates
            else if (p < 360) armorSlots = 6 + (p - 160) / 40;   // 6..10 plates
            else if (p < 650) armorSlots = 11 + (p - 360) / 60;  // 11..15 plates
            else if (p < 950) armorSlots = 16 + (p - 650) / 150; // 16..18 plates
            else armorSlots = 18;
            armorSlots = Mathf.Clamp(armorSlots, 0, MechLoadout.SlotCount);

            // AI Move Tier scales smoothly from 0 (rookie punches only) -> 4 (full mastery)
            aiMoveTier = p < 80 ? 0
                : p < 240 ? 1
                : p < 520 ? 2
                : p < 950 ? 3
                : 4;

            // Skill & Hull scale fairly with PWR (never unfair at 0 PWR!)
            float t01 = Mathf.Clamp01(p / 1600f);
            skill = Mathf.Clamp(Mathf.Lerp(0.22f, 0.94f, Mathf.Pow(t01, 0.85f)) + (isBoss ? 0.06f : 0f), 0.20f, 0.98f);
            hpMult = Mathf.Clamp(Mathf.Lerp(0.68f, 1.55f, t01) + (isBoss ? 0.18f : 0f), 0.65f, 1.95f);

            // Workshop mods & black-market chips appear only as rival PWR climbs!
            if (p >= 380) mods.Add("knuckle");
            if (p >= 580) mods.Add("frame");
            if (p >= 820) mods.Add("servo");
            if (p >= 1100) mods.Add("plating");
            if (p >= 1450) mods.Add("overclock");
            if (p >= 1800) { mods.Add("spikes"); if (isBoss) mods.Add("berserk"); }
        }

        private static RankInfo BuildInfo(int pwr, int filled, int upgrades)
        {
            int tier = TierForPower(pwr);
            int nextPwr = tier + 1 < RankCount ? Thresholds[tier + 1] : 0;
            return new RankInfo
            {
                tier = tier,
                letter = Letters[tier],
                title = Titles[tier],
                powerRating = pwr,
                nextTierPower = nextPwr,
                armorSlots = filled,
                upgradeCount = upgrades,
                color = ColorFor(tier),
            };
        }
    }
}
