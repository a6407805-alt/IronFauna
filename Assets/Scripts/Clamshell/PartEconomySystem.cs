using System;
using System.Collections.Generic;
using UnityEngine;
using IronFauna.Core;
using IronFauna.Pilots;

namespace IronFauna.Clamshell
{
    /// <summary>One rolled bonus perk (or Black Market contraband curse) on a PartInstance.</summary>
    [Serializable]
    public class PartAffix
    {
        public string name;
        public string desc;
        public bool isCurse;
        public int armor;
        public int speed;
        public int power;
        public int stamina;
    }

    /// <summary>
    /// A unique, procedurally rolled armor piece owned by a pilot, listed on the P2P Bazaar,
    /// or sold by the Black Market dealer. Tracks Common-Legendary rarity, RNG stat rolls,
    /// 0-4 affixes, contraband curses, and 0-100% durability.
    /// </summary>
    [Serializable]
    public class PartInstance
    {
        public string uid;
        public ClamshellSlot slot;
        public ClamshellSetArchetype set;
        public PartRarity rarity;
        public int qualityPercent = 50; // 1..100 roll quality
        public float durability = 100f; // 0..100%
        public bool contraband;
        public int armor;
        public int speed;
        public int power;
        public int stamina;
        public int valueScrap;
        public List<PartAffix> affixes = new List<PartAffix>();

        public string DisplayTitle
        {
            get
            {
                string prefix = contraband ? "[CONTRABAND] " : "";
                string rTag = ClamshellCatalog.RarityLabel(rarity);
                string part = ClamshellCatalog.PartName(slot, set).ToUpperInvariant();
                return $"{prefix}[{rTag}] {part} ({slot})";
            }
        }

        public string CompactStats
        {
            get
            {
                string F(int v, string t) => v > 0 ? $"+{v}{t}" : v < 0 ? $"{v}{t}" : "";
                var parts = new List<string>();
                if (armor != 0) parts.Add(F(armor, " ARM"));
                if (speed != 0) parts.Add(F(speed, " SPD"));
                if (power != 0) parts.Add(F(power, " PWR"));
                if (stamina != 0) parts.Add(F(stamina, " STA"));
                return parts.Count > 0 ? string.Join(" · ", parts) : "STOCK ROLL";
            }
        }

        public int SellPrice => Mathf.Max(20, Mathf.RoundToInt(valueScrap * 0.55f * (0.4f + 0.6f * Mathf.Clamp01(durability / 100f))));
    }

    /// <summary>Procedural RNG generator for Common (White) -> Legendary (Gold) and Contraband parts.</summary>
    public static class PartGenerator
    {
        private static readonly PartAffix[] GoodAffixes =
        {
            new PartAffix { name = "PISTON SURGE",       desc = "+4 PWR, +2 SPD",      power = 4, speed = 2 },
            new PartAffix { name = "TITANIUM LINING",    desc = "+6 ARM",              armor = 6 },
            new PartAffix { name = "CRYO VENTING",       desc = "+5 STA, +1 SPD",      stamina = 5, speed = 1 },
            new PartAffix { name = "LIGHTWEIGHT ALLOY",  desc = "+5 SPD",              speed = 5 },
            new PartAffix { name = "IMPACT DAMPENER",    desc = "+4 ARM, +3 STA",      armor = 4, stamina = 3 },
            new PartAffix { name = "HYDRAULIC OVERDRIVE",desc = "+5 PWR",              power = 5 },
            new PartAffix { name = "GYRO BALANCED",      desc = "+3 SPD, +3 STA",      speed = 3, stamina = 3 },
            new PartAffix { name = "REINFORCED SEAM",    desc = "+5 ARM, +2 PWR",      armor = 5, power = 2 },
            new PartAffix { name = "SOLAR CAPACITOR",    desc = "+4 PWR, +4 STA",      power = 4, stamina = 4 },
            new PartAffix { name = "APEX CALIBRATION",   desc = "+3 ALL STATS",        armor = 3, speed = 3, power = 3, stamina = 3 },
        };

        private static readonly PartAffix[] ContrabandCurses =
        {
            new PartAffix { name = "OVERHEATING CORE",   desc = "+12 PWR // -6 STA",   isCurse = true, power = 12, stamina = -6 },
            new PartAffix { name = "STRIPPED PLATING",   desc = "+11 SPD // -7 ARM",   isCurse = true, speed = 11, armor = -7 },
            new PartAffix { name = "LEAD BALLAST",       desc = "+14 ARM // -7 SPD",   isCurse = true, armor = 14, speed = -7 },
            new PartAffix { name = "UNSTABLE CAPACITOR", desc = "+10 STA, +6 PWR // -6 ARM", isCurse = true, stamina = 10, power = 6, armor = -6 },
            new PartAffix { name = "BLOOD HYDRAULICS",   desc = "+15 PWR // -8 ARM",   isCurse = true, power = 15, armor = -8 },
        };

        public static PartInstance RollPart(ClamshellSlot slot, ClamshellSetArchetype set, PartRarity? forceRarity = null, bool contraband = false, System.Random rng = null)
        {
            PartRarity rarity = forceRarity ?? ClamshellCatalog.RarityForPart(slot, set);
            float mult = ClamshellCatalog.RarityStatMultiplier(rarity);
            int quality = rng != null ? rng.Next(25, 101) : UnityEngine.Random.Range(25, 101);
            float qFactor = Mathf.Lerp(0.88f, 1.24f, quality / 100f);

            var baseStats = ClamshellCatalog.StatsForPart(slot, set);
            int multCopies = MechLoadout.SlotMultiplicity(slot);

            int ScaleStat(int raw)
            {
                if (raw == 0) return 0;
                float s = raw > 0 ? raw * mult * qFactor : raw * (1.85f - qFactor * 0.55f);
                return Mathf.RoundToInt(s);
            }

            var inst = new PartInstance
            {
                uid = Guid.NewGuid().ToString("N").Substring(0, 12),
                slot = slot,
                set = set,
                rarity = rarity,
                qualityPercent = quality,
                durability = 100f,
                contraband = contraband,
                armor = ScaleStat(baseStats.armor),
                speed = ScaleStat(baseStats.speed),
                power = ScaleStat(baseStats.firepower),
                stamina = ScaleStat(baseStats.cooling),
                affixes = new List<PartAffix>(),
            };

            int perks = ClamshellCatalog.RarityPerkSlots(rarity);
            var used = new HashSet<int>();
            for (int i = 0; i < perks; i++)
            {
                int pick = rng != null ? rng.Next(0, GoodAffixes.Length) : UnityEngine.Random.Range(0, GoodAffixes.Length);
                int guard = 0;
                while (!used.Add(pick) && guard++ < 16) pick = (pick + 1) % GoodAffixes.Length;
                var a = GoodAffixes[pick];
                inst.affixes.Add(a);
                inst.armor += a.armor;
                inst.speed += a.speed;
                inst.power += a.power;
                inst.stamina += a.stamina;
            }

            if (contraband)
            {
                int cPick = rng != null ? rng.Next(0, ContrabandCurses.Length) : UnityEngine.Random.Range(0, ContrabandCurses.Length);
                var curse = ContrabandCurses[cPick];
                inst.affixes.Add(curse);
                inst.armor += curse.armor;
                inst.speed += curse.speed;
                inst.power += curse.power;
                inst.stamina += curse.stamina;
            }

            float contrabandMult = contraband ? 1.45f : 1.0f;
            inst.valueScrap = Mathf.Max(50, Mathf.RoundToInt(baseStats.cost * multCopies * contrabandMult * qFactor));
            return inst;
        }

        /// <summary>Rolls a random standalone part drop across all 8 tiers (Common -> Mythic).</summary>
        public static PartInstance RollMysteryCrate(bool blackMarketCrate = true)
        {
            float r = UnityEngine.Random.value;
            PartRarity tier;
            if (blackMarketCrate)
            {
                tier = r < 0.06f ? PartRarity.Mythic
                     : r < 0.18f ? PartRarity.Legendary
                     : r < 0.36f ? PartRarity.Exotic
                     : r < 0.62f ? PartRarity.Epic
                     : r < 0.84f ? PartRarity.Superior
                     : PartRarity.Rare;
            }
            else
            {
                tier = r < 0.02f ? PartRarity.Mythic
                     : r < 0.06f ? PartRarity.Legendary
                     : r < 0.13f ? PartRarity.Exotic
                     : r < 0.24f ? PartRarity.Epic
                     : r < 0.40f ? PartRarity.Superior
                     : r < 0.62f ? PartRarity.Rare
                     : r < 0.82f ? PartRarity.Uncommon
                     : PartRarity.Common;
            }

            var slot = (ClamshellSlot)UnityEngine.Random.Range(0, MechLoadout.SlotCount);
            var candidates = new List<ClamshellSetArchetype>();
            for (int i = 0; i < ClamshellCatalog.SetCount; i++)
            {
                var st = (ClamshellSetArchetype)i;
                if (ClamshellCatalog.RarityForPart(slot, st) == tier) candidates.Add(st);
            }
            var chosenSet = candidates.Count > 0
                ? candidates[UnityEngine.Random.Range(0, candidates.Count)]
                : ClamshellCatalog.Random();
            return RollPart(slot, chosenSet, tier, blackMarketCrate && UnityEngine.Random.value < 0.45f);
        }
    }

    /// <summary>
    /// Durability & Repair Bay ("nothing is free including repairs").
    /// Tracks wear on every equipped slot (0..100%). Damaged parts degrade combat performance
    /// (<75% = -15%, <30% = -35%) until repaired with Scrap.
    /// </summary>
    public static class MechConditionManager
    {
        public const float FieldPatchCap = 75f;
        public const float CostPerDamagePoint = 1.8f;

        public static float GetOverallIntegrity(PilotProfile p)
        {
            if (p == null) return 100f;
            p.EnsureSize();
            float sum = 0f;
            int count = 0;
            for (int i = 0; i < MechLoadout.SlotCount; i++)
            {
                if (p.loadout != null && p.loadout.IsSlotEmpty((ClamshellSlot)i)) continue;
                sum += Mathf.Clamp(p.slotDurability[i], 0f, 100f);
                count++;
            }
            return count == 0 ? 100f : sum / count;
        }

        public static float StatMultiplierForIntegrity(float avgIntegrity)
        {
            if (avgIntegrity < 30f) return 0.65f;
            if (avgIntegrity < 75f) return 0.85f;
            return 1.00f;
        }

        public static int FieldPatchCost(PilotProfile p)
        {
            if (p == null) return 0;
            p.EnsureSize();
            float missing = 0f;
            for (int i = 0; i < MechLoadout.SlotCount; i++)
            {
                if (p.loadout != null && p.loadout.IsSlotEmpty((ClamshellSlot)i)) continue;
                float d = Mathf.Clamp(p.slotDurability[i], 0f, 100f);
                if (d < FieldPatchCap) missing += (FieldPatchCap - d);
            }
            return missing <= 0.5f ? 0 : Mathf.Max(15, Mathf.CeilToInt(missing * CostPerDamagePoint * 0.55f));
        }

        public static int FullOverhaulCost(PilotProfile p)
        {
            if (p == null) return 0;
            p.EnsureSize();
            float missing = 0f;
            for (int i = 0; i < MechLoadout.SlotCount; i++)
            {
                if (p.loadout != null && p.loadout.IsSlotEmpty((ClamshellSlot)i)) continue;
                float d = Mathf.Clamp(p.slotDurability[i], 0f, 100f);
                if (d < 99.5f) missing += (100f - d);
            }
            return missing <= 0.5f ? 0 : Mathf.Max(25, Mathf.CeilToInt(missing * CostPerDamagePoint));
        }

        public static bool FieldPatchAll(PilotProfile p)
        {
            int cost = FieldPatchCost(p);
            if (p == null || cost <= 0 || p.scrap < cost) return false;
            p.scrap -= cost;
            for (int i = 0; i < MechLoadout.SlotCount; i++)
            {
                if (p.slotDurability[i] < FieldPatchCap) p.slotDurability[i] = FieldPatchCap;
            }
            PilotStore.Save();
            return true;
        }

        public static bool FullOverhaulAll(PilotProfile p)
        {
            int cost = FullOverhaulCost(p);
            if (p == null || cost <= 0 || p.scrap < cost) return false;
            p.scrap -= cost;
            for (int i = 0; i < MechLoadout.SlotCount; i++) p.slotDurability[i] = 100f;
            if (p.partInventory != null)
            {
                foreach (var item in p.partInventory)
                {
                    if (item != null && p.IsPartEquipped(item.uid)) item.durability = 100f;
                }
            }
            PilotStore.Save();
            return true;
        }

        /// <summary>Applies battle wear across equipped slots after a fight.</summary>
        public static void ApplyMatchWear(PilotProfile p, float baseWear = 18f)
        {
            if (p == null) return;
            p.EnsureSize();
            for (int i = 0; i < MechLoadout.SlotCount; i++)
            {
                if (p.loadout != null && p.loadout.IsSlotEmpty((ClamshellSlot)i)) continue;
                float delta = baseWear * UnityEngine.Random.Range(0.55f, 1.45f);
                p.slotDurability[i] = Mathf.Clamp(p.slotDurability[i] - delta, 8f, 100f);
            }
            PilotStore.Save();
        }
    }

    /// <summary>
    /// Underground Black Market ("Chop Shop"): refreshes its 12-item tiered stock (4 Light, 4 Medium, 4 Heavy)
    /// of Contraband cursed parts every time the player finishes a match round (persisted across sessions).
    /// </summary>
    public static class BlackMarketManager
    {
        private const string CyclePrefKey = "IronFauna.BlackMarketCycle.v1";
        public const int MysteryCrateCost = 1400;
        public const int StockSize = 12;

        private static int _loadedCycle = -1;
        private static readonly List<PartInstance> _stock = new List<PartInstance>();
        private static readonly HashSet<string> _soldUids = new HashSet<string>();

        public static int RoundCycle
        {
            get
            {
                if (_loadedCycle < 0) _loadedCycle = Mathf.Max(1, PlayerPrefs.GetInt(CyclePrefKey, 1));
                return _loadedCycle;
            }
        }

        /// <summary>Called at the end of every played round so the Black Market rotates fresh stock!</summary>
        public static void OnRoundPlayed()
        {
            int next = RoundCycle + 1;
            _loadedCycle = next;
            PlayerPrefs.SetInt(CyclePrefKey, next);
            PlayerPrefs.Save();
            _stock.Clear();
            _soldUids.Clear();
            BlackMarketBarter.ClearForNewCycle();
        }

        public static string RefreshStatusText => $"REFRESHES EVERY PLAYED ROUND  //  STOCK #{RoundCycle}";

        public static IReadOnlyList<PartInstance> GetStock()
        {
            int cid = RoundCycle;
            if (_stock.Count == 0)
            {
                _soldUids.Clear();
                var rng = new System.Random(cid * 7919 + 1337);
                var byTier = new List<ClamshellSetArchetype>[3]
                {
                    new List<ClamshellSetArchetype>(),
                    new List<ClamshellSetArchetype>(),
                    new List<ClamshellSetArchetype>(),
                };
                for (int s = 0; s < ClamshellCatalog.SetCount; s++)
                {
                    var st = (ClamshellSetArchetype)s;
                    byTier[(int)ClamshellCatalog.WeightTier(st)].Add(st);
                }

                // Build 4 Light, 4 Medium, 4 Heavy contraband parts spread cleanly across Body/Front/Back slots!
                ClamshellSlot[] slotSample =
                {
                    ClamshellSlot.HeadFront, ClamshellSlot.BodyFront, ClamshellSlot.HandFront, ClamshellSlot.FootFront,
                    ClamshellSlot.HeadBack,  ClamshellSlot.BodyBack,  ClamshellSlot.ShoulderBack, ClamshellSlot.ThighBack,
                    ClamshellSlot.LowerArmFront, ClamshellSlot.CalfFront, ClamshellSlot.UpperArmBack, ClamshellSlot.CalfBack,
                };
                for (int tier = 0; tier < 3; tier++)
                {
                    var pool = byTier[tier];
                    for (int k = 0; k < 4; k++)
                    {
                        int idx = tier * 4 + k;
                        var slot = slotSample[(idx + (cid % 4)) % slotSample.Length];
                        var set = pool[rng.Next(0, pool.Count)];
                        PartRarity rarity = tier == 0
                            ? (k == 0 ? PartRarity.Epic : k == 1 ? PartRarity.Superior : PartRarity.Rare)
                            : tier == 1
                            ? (k == 0 ? PartRarity.Exotic : k == 1 ? PartRarity.Epic : PartRarity.Superior)
                            : (k == 0 ? PartRarity.Mythic : k == 1 ? PartRarity.Legendary : PartRarity.Exotic);
                        bool cursed = k < 3;
                        var item = PartGenerator.RollPart(slot, set, rarity, cursed, rng);
                        item.uid = $"BM_{cid}_{idx}";
                        _stock.Add(item);
                    }
                }
            }
            return _stock;
        }

        public static bool IsSold(string uid) => _soldUids.Contains(uid);

        public static bool BuyContraband(PilotProfile buyer, PartInstance item)
        {
            return BuyContrabandWithPrice(buyer, item, item != null ? item.valueScrap : 0);
        }

        public static bool BuyContrabandWithPrice(PilotProfile buyer, PartInstance item, int finalPrice)
        {
            if (buyer == null || item == null || IsSold(item.uid)) return false;
            var tier = ClamshellCatalog.WeightTier(item.set);
            if (!BlackMarketFactions.IsBlackMarketTierUnlocked(buyer, tier)) return false;
            if (buyer.Level < ClamshellCatalog.RequiredLevel(item.rarity)) return false;
            int cost = Mathf.Max(0, finalPrice);
            if (buyer.scrap < cost) return false;
            buyer.EnsureSize();
            buyer.scrap -= cost;
            _soldUids.Add(item.uid);
            var owned = JsonUtility.FromJson<PartInstance>(JsonUtility.ToJson(item));
            owned.uid = Guid.NewGuid().ToString("N").Substring(0, 12);
            buyer.AddInventoryPart(owned, equipImmediately: true);
            PilotStore.Save();
            return true;
        }

        public static PartInstance BuyMysteryCrate(PilotProfile buyer, int priceOverride = -1)
        {
            int cost = priceOverride >= 0 ? priceOverride : MysteryCrateCost;
            if (buyer == null || buyer.scrap < cost) return null;
            buyer.EnsureSize();
            buyer.scrap -= cost;
            var rolled = PartGenerator.RollMysteryCrate(blackMarketCrate: true);
            buyer.AddInventoryPart(rolled, equipImmediately: false);
            PilotStore.Save();
            return rolled;
        }
    }

    /// <summary>One player-to-player Bazaar or online Squad Trade listing.</summary>
    [Serializable]
    public class BazaarListing
    {
        public string listingId;
        public int sellerMemberId;
        public string sellerName;
        public int askScrap;
        public PartInstance part;
    }

    [Serializable]
    public class BazaarLedger
    {
        public List<BazaarListing> listings = new List<BazaarListing>();
    }

    /// <summary>
    /// Player-to-Player Bazaar & Squad Marketplace: players can list rolled parts for custom Scrap
    /// prices and buy/sell parts to each other (persisted locally + synced across squad rooms).
    /// </summary>
    public static class TradeSessionManager
    {
        private const string PrefKey = "IronFauna.Bazaar.v1";
        private static BazaarLedger _ledger;

        private static BazaarLedger Ledger
        {
            get
            {
                if (_ledger == null) Load();
                return _ledger;
            }
        }

        public static IReadOnlyList<BazaarListing> Listings => Ledger.listings;

        private static void Load()
        {
            _ledger = null;
            if (PlayerPrefs.HasKey(PrefKey))
            {
                try { _ledger = JsonUtility.FromJson<BazaarLedger>(PlayerPrefs.GetString(PrefKey)); }
                catch (ArgumentException) { _ledger = null; }
            }
            if (_ledger == null || _ledger.listings == null)
            {
                _ledger = new BazaarLedger();
            }
            // Trade is strictly between real players (purge any legacy seeded NPC entries)
            int removed = _ledger.listings.RemoveAll(l => l == null || l.part == null || (l.listingId != null && l.listingId.StartsWith("SEED_")));
            if (removed > 0) Save();
        }

        private static void Save()
        {
            if (_ledger == null) return;
            PlayerPrefs.SetString(PrefKey, JsonUtility.ToJson(_ledger));
            PlayerPrefs.Save();
        }

        public static bool ListPartForSale(PilotProfile seller, PartInstance part, int askPrice)
        {
            if (seller == null || part == null || askPrice < 25) return false;
            seller.EnsureSize();
            if (!seller.partInventory.Remove(part)) return false;
            seller.UnequipIfMatches(part.uid);
            Ledger.listings.Insert(0, new BazaarListing
            {
                listingId = Guid.NewGuid().ToString("N").Substring(0, 10),
                sellerName = seller.name,
                askScrap = askPrice,
                part = part,
            });
            Save();
            PilotStore.Save();
            return true;
        }

        public static bool BuyListing(PilotProfile buyer, BazaarListing listing)
        {
            if (buyer == null || listing == null || listing.part == null) return false;
            if (!Ledger.listings.Contains(listing)) return false;
            bool isOwn = string.Equals(listing.sellerName, buyer.name, StringComparison.OrdinalIgnoreCase);
            if (!isOwn && buyer.scrap < listing.askScrap) return false;

            if (!isOwn)
            {
                buyer.scrap -= listing.askScrap;
                // Credit seller if they exist as a local pilot profile
                foreach (var p in PilotStore.Pilots)
                {
                    if (p != null && string.Equals(p.name, listing.sellerName, StringComparison.OrdinalIgnoreCase))
                    {
                        p.scrap += listing.askScrap;
                        break;
                    }
                }
            }
            Ledger.listings.Remove(listing);
            buyer.AddInventoryPart(listing.part, equipImmediately: false);
            Save();
            PilotStore.Save();
            return true;
        }

        public static bool QuickSellToDealer(PilotProfile seller, PartInstance part)
        {
            if (seller == null || part == null) return false;
            seller.EnsureSize();
            if (!seller.partInventory.Remove(part)) return false;
            seller.UnequipIfMatches(part.uid);
            seller.scrap += part.SellPrice;
            PilotStore.Save();
            return true;
        }
    }

    /// <summary>
    /// The Scrap Forge: sacrifice 3 unequipped parts of any tier (e.g. 3 Common -> 1 Uncommon,
    /// 3 Uncommon -> 1 Rare, up to Legendary -> Mythic) plus a smelting Scrap fee to forge a
    /// guaranteed higher-tier individual part!
    /// </summary>
    public static class PartForgeManager
    {
        public const int SacrificeCount = 3;

        public static int SmeltCost(PartRarity fromTier)
        {
            switch (fromTier)
            {
                case PartRarity.Common:    return 50;
                case PartRarity.Uncommon:  return 120;
                case PartRarity.Rare:      return 250;
                case PartRarity.Superior:  return 500;
                case PartRarity.Epic:      return 900;
                case PartRarity.Exotic:    return 1600;
                case PartRarity.Legendary: return 3000;
                default:                   return 0;
            }
        }

        public static List<PartInstance> GetSacrificeCandidates(PilotProfile p, PartRarity tier)
        {
            var list = new List<PartInstance>();
            if (p == null || p.partInventory == null) return list;
            foreach (var item in p.partInventory)
            {
                if (item != null && item.rarity == tier && !p.IsPartEquipped(item.uid))
                    list.Add(item);
            }
            // Sacrifice lowest-quality parts first so your best rolls stay safe!
            list.Sort((a, b) => a.qualityPercent.CompareTo(b.qualityPercent));
            return list;
        }

        public static bool CanForge(PilotProfile p, PartRarity fromTier, out string reason)
        {
            if (fromTier >= PartRarity.Mythic) { reason = "MAX TIER"; return false; }
            if (p == null) { reason = "NO PILOT"; return false; }
            PartRarity nextTier = fromTier + 1;
            int reqLv = ClamshellCatalog.RequiredLevel(nextTier);
            if (p.Level < reqLv) { reason = $"LOCKED LV {reqLv}"; return false; }
            var cands = GetSacrificeCandidates(p, fromTier);
            if (cands.Count < SacrificeCount) { reason = $"NEED {SacrificeCount - cands.Count} MORE"; return false; }
            int cost = SmeltCost(fromTier);
            if (p.scrap < cost) { reason = $"NEED {cost} CR"; return false; }
            reason = $"FORGE ({cost} CR)";
            return true;
        }

        public static PartInstance ForgeNextTier(PilotProfile p, PartRarity fromTier)
        {
            if (!CanForge(p, fromTier, out _)) return null;
            p.EnsureSize();
            var cands = GetSacrificeCandidates(p, fromTier);
            int cost = SmeltCost(fromTier);
            p.scrap -= cost;
            for (int i = 0; i < SacrificeCount; i++)
            {
                p.partInventory.Remove(cands[i]);
            }

            PartRarity targetTier = fromTier + 1;
            var slot = (ClamshellSlot)UnityEngine.Random.Range(0, MechLoadout.SlotCount);
            var matching = new List<ClamshellSetArchetype>();
            for (int i = 0; i < ClamshellCatalog.SetCount; i++)
            {
                var st = (ClamshellSetArchetype)i;
                if (ClamshellCatalog.RarityForPart(slot, st) == targetTier) matching.Add(st);
            }
            var chosen = matching.Count > 0 ? matching[UnityEngine.Random.Range(0, matching.Count)] : ClamshellCatalog.Random();
            var forged = PartGenerator.RollPart(slot, chosen, targetTier, contraband: false);
            p.AddInventoryPart(forged, equipImmediately: false);
            PilotStore.Save();
            return forged;
        }

        /// <summary>Validates 3 manually chosen spare parts loaded into the Forge Crucible slots.</summary>
        public static bool CanForgeSelected(PilotProfile p, IList<PartInstance> chosen, out PartRarity resultTier, out int cost, out string reason)
        {
            resultTier = PartRarity.Uncommon;
            cost = 0;
            if (p == null) { reason = "NO PILOT"; return false; }
            if (chosen == null || chosen.Count < SacrificeCount)
            {
                int need = SacrificeCount - (chosen != null ? chosen.Count : 0);
                reason = $"PICK {need} MORE PART{(need == 1 ? "" : "S")}";
                return false;
            }

            var seen = new HashSet<string>();
            PartRarity baseTier = chosen[0] != null ? chosen[0].rarity : PartRarity.Common;
            for (int i = 0; i < SacrificeCount; i++)
            {
                var item = chosen[i];
                if (item == null || !seen.Add(item.uid)) { reason = "SELECT 3 DISTINCT PARTS"; return false; }
                if (p.partInventory == null || !p.partInventory.Contains(item)) { reason = "PART MISSING"; return false; }
                if (p.IsPartEquipped(item.uid)) { reason = "UNEQUIP PART FIRST"; return false; }
                if (item.rarity != baseTier) { reason = "ALL 3 MUST BE SAME TIER"; return false; }
            }

            if (baseTier >= PartRarity.Mythic) { reason = "MYTHIC IS MAX TIER"; return false; }
            resultTier = baseTier + 1;
            int reqLv = ClamshellCatalog.RequiredLevel(resultTier);
            if (p.Level < reqLv) { reason = $"LOCKED — REQ LV {reqLv}"; return false; }

            cost = SmeltCost(baseTier);
            if (p.scrap < cost) { reason = $"NEED {cost} SCRAP"; return false; }

            reason = $"SMELT -> {ClamshellCatalog.RarityLabel(resultTier)} ({cost} CR)";
            return true;
        }

        /// <summary>Consumes the exact 3 chosen Crucible parts + Scrap fee and forges 1 guaranteed next-tier part!</summary>
        public static PartInstance ForgeSelectedParts(PilotProfile p, IList<PartInstance> chosen)
        {
            if (!CanForgeSelected(p, chosen, out PartRarity targetTier, out int cost, out _)) return null;
            p.EnsureSize();

            // 65% chance to inherit one of the sacrificed slots (so combining 3 Heads usually yields a Head!), 35% wild slot
            ClamshellSlot slot = UnityEngine.Random.value < 0.65f
                ? chosen[UnityEngine.Random.Range(0, SacrificeCount)].slot
                : (ClamshellSlot)UnityEngine.Random.Range(0, MechLoadout.SlotCount);

            p.scrap -= cost;
            for (int i = 0; i < SacrificeCount; i++)
            {
                p.partInventory.Remove(chosen[i]);
            }

            var matching = new List<ClamshellSetArchetype>();
            for (int i = 0; i < ClamshellCatalog.SetCount; i++)
            {
                var st = (ClamshellSetArchetype)i;
                if (ClamshellCatalog.RarityForPart(slot, st) == targetTier) matching.Add(st);
            }
            var chosenSet = matching.Count > 0 ? matching[UnityEngine.Random.Range(0, matching.Count)] : ClamshellCatalog.Random();
            var forged = PartGenerator.RollPart(slot, chosenSet, targetTier, contraband: false);
            p.AddInventoryPart(forged, equipImmediately: false);
            PilotStore.Save();
            return forged;
        }
    }
}
