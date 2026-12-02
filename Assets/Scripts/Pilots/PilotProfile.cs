using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using IronFauna.Brawl;
using IronFauna.Clamshell;
using IronFauna.Combat;

namespace IronFauna.Pilots
{
    /// <summary>
    /// A friend's personal fighter (owner 2026-11-22: "my friends should have their own personal fighter, save it,
    /// invest in it, incentivise play - illegal upgrades and stat increases"). Each pilot owns a robot (garage
    /// loadout), SCRAP earned in every match, XP / level, permanent upgrade tracks and black-market chips.
    /// Saved on this PC in PlayerPrefs; each split-screen player picks their pilot.
    /// </summary>
    [Serializable]
    public class PilotProfile
    {
        public string name = "PILOT";
        public MechLoadout loadout = MechLoadout.CreateWireframeStarter();
        public int scrap;
        public int xp;
        public int matches, wins, knockouts;
        public int[] upgrades = new int[PilotUpgrades.TrackCount];   // level 0..5 per track
        public List<string> chips = new List<string>();                // owned black-market chips (ids)
        public List<string> disabledChips = new List<string>();        // owned chips currently toggled off
        public List<string> tournamentMods = new List<string>();       // permanent workshop & repair-bay mods (NEVER wiped between brackets!)
        public List<string> unlockedComponents = new List<string>();   // "s:<set>" for full set, or "<slot>:<set>" for single part
        public const int CurrentProgressionEpoch = 5;                     // Bare-frame League 1 + rookie starter moves reset!
        public int progressionEpoch;
        public int highestClearedLeague;                                  // 0 = League 1 (Scrap Pit), 1..5 = Leagues cleared in current Weight Division
        public int weightDivision;                                        // 0 = LIGHTWEIGHT, 1 = MIDDLEWEIGHT, 2 = HEAVYWEIGHT
        public int unlockedWeightTier;                                    // 0 = LIGHT, 1 = MEDIUM (win Light Apex), 2 = HEAVY (win Mid Apex)
        public int ownedWeightTier;                                       // 0 = LIGHT (free), 1 = MEDIUM (bought), 2 = HEAVY (bought)
        public bool heavyweightApexCleared;                               // true after winning Heavyweight Apex Championship (L5)
        public float[] slotDurability = new float[MechLoadout.SlotCount]; // 0..100% condition per slot (repairs cost SCRAP)
        public bool durabilityInitialized;                                // distinguishes old JSON saves (0-filled) from real wear
        public List<PartInstance> partInventory = new List<PartInstance>(); // procedurally rolled Common-Legendary parts
        public string[] equippedPartIds = new string[MechLoadout.SlotCount]; // optional PartInstance UID per slot
        // Underground Factions (Black Market Rep + Pledged Allegiance)
        public int[] factionRep = new int[BlackMarketFactions.FactionCount];
        public int activeFaction;
        // Dojo Special Moves & player-ordered Scroll Wheel list
        public List<string> unlockedMoves = new List<string>();
        public List<string> specialMoveOrder = new List<string>();
        // Ringside coach (the pilot standing at the corner in the title-screen pit) and their crew tag
        public string clan = "";        // team / clan tag shown as <TAG> on the party card and coach nameplate (max 6)
        public int coachSuit;           // IronFaunaPalette.CoachSuits index
        public int coachSkin;           // IronFaunaPalette.CoachSkins index
        public int coachHat;            // IronFaunaPalette.CoachHatNames index
        public int coachEyewear;        // IronFaunaPalette.CoachEyewearNames index
        public int coachGear;           // IronFaunaPalette.CoachGearNames index
        public int coachAccent;         // IronFaunaPalette.CoachAccents index
        public int coachBody;           // 0 = male, 1 = female coach figure
        public int coachHairStyle;      // CoachWardrobe.HairStyleNames(female) index
        public int coachHairColor;      // 0 = match skin, else IronFaunaPalette.CoachHairColors[i - 1]
        // Coach shop (CoachWardrobe): owned item ids and the id worn in each CoachSlot
        public List<string> coachOwned = new List<string>();
        public string[] coachWear = new string[CoachWardrobe.SlotCount];
        public int betsWon, betsLost;   // pit wager record

        public string ClanTag => string.IsNullOrWhiteSpace(clan) ? "" : clan.Trim().ToUpperInvariant();

        public int Level => PilotUpgrades.LevelForXp(xp);

        public int UpgradeLevel(int track)
        {
            EnsureSize();
            return Mathf.Clamp(upgrades[track], 0, PilotUpgrades.MaxTier);
        }

        public bool IsChipActive(string id) => chips != null && chips.Contains(id) && (disabledChips == null || !disabledChips.Contains(id));

        public bool IsPartEquipped(string uid)
        {
            if (string.IsNullOrEmpty(uid) || equippedPartIds == null) return false;
            for (int i = 0; i < equippedPartIds.Length; i++) if (equippedPartIds[i] == uid) return true;
            return false;
        }

        public void UnequipIfMatches(string uid)
        {
            if (string.IsNullOrEmpty(uid) || equippedPartIds == null) return;
            for (int i = 0; i < equippedPartIds.Length; i++)
            {
                if (equippedPartIds[i] == uid) equippedPartIds[i] = "";
            }
        }

        public void AddInventoryPart(PartInstance inst, bool equipImmediately)
        {
            if (inst == null) return;
            EnsureSize();
            partInventory.Add(inst);
            string compKey = $"{(int)inst.slot}:{(int)inst.set}";
            if (!unlockedComponents.Contains(compKey)) unlockedComponents.Add(compKey);
            if (equipImmediately && loadout != null)
            {
                loadout.Set(inst.slot, inst.set);
                equippedPartIds[(int)inst.slot] = inst.uid;
                slotDurability[(int)inst.slot] = inst.durability;
            }
        }

        /// <summary>
        /// Explicitly triggered by the player via the 2-step "DELETE ROBOT (RESET PROGRESS)" confirmation
        /// in the Garage/Locker. Wipes all earned scrap, XP, leagues, armor parts, upgrades, workshop mods,
        /// chips, and learned moves back to a fresh bare-endoskeleton [F] rookie while preserving the pilot slot.
        /// </summary>
        public void ResetProgressToFreshRookie()
        {
            progressionEpoch = CurrentProgressionEpoch;
            highestClearedLeague = 0;
            weightDivision = 0;
            unlockedWeightTier = 0;
            ownedWeightTier = 0;
            heavyweightApexCleared = false;
            xp = 0;
            scrap = 0;
            matches = 0;
            wins = 0;
            knockouts = 0;
            betsWon = 0;
            betsLost = 0;
            upgrades = new int[PilotUpgrades.TrackCount];
            chips = new List<string>();
            disabledChips = new List<string>();
            tournamentMods = new List<string>();
            unlockedComponents = new List<string>();
            unlockedMoves = new List<string>();
            specialMoveOrder = new List<string>();
            factionRep = new int[BlackMarketFactions.FactionCount];
            activeFaction = 0;
            partInventory = new List<PartInstance>();
            equippedPartIds = new string[MechLoadout.SlotCount];
            loadout = MechLoadout.CreateWireframeStarter();
            slotDurability = new float[MechLoadout.SlotCount];
            for (int i = 0; i < slotDurability.Length; i++) slotDurability[i] = 100f;
            durabilityInitialized = true;
            EnsureSize();
        }

        public void EnsureSize()
        {
            // One-time progression reset: everyone starts at League 1 (Scrap Pit), Level 0, 0 SCRAP, bare Endoskeleton!
            if (progressionEpoch < CurrentProgressionEpoch)
            {
                progressionEpoch = CurrentProgressionEpoch;
                highestClearedLeague = 0;
                weightDivision = 0;
                unlockedWeightTier = 0;
                ownedWeightTier = 0;
                heavyweightApexCleared = false;
                xp = 0;
                matches = 0;
                wins = 0;
                knockouts = 0;
                scrap = 0;
                upgrades = new int[PilotUpgrades.TrackCount];
                chips = new List<string>();
                disabledChips = new List<string>();
                tournamentMods = new List<string>();
                unlockedComponents = new List<string>();
                unlockedMoves = new List<string>();
                specialMoveOrder = new List<string>();
                factionRep = new int[BlackMarketFactions.FactionCount];
                activeFaction = 0;
                partInventory = new List<PartInstance>();
                equippedPartIds = new string[MechLoadout.SlotCount];
                loadout = MechLoadout.CreateWireframeStarter();
                slotDurability = new float[MechLoadout.SlotCount];
                for (int i = 0; i < slotDurability.Length; i++) slotDurability[i] = 100f;
                durabilityInitialized = true;
            }

            if (upgrades == null || upgrades.Length != PilotUpgrades.TrackCount)
            {
                var n = new int[PilotUpgrades.TrackCount];
                if (upgrades != null) Array.Copy(upgrades, n, Mathf.Min(upgrades.Length, n.Length));
                upgrades = n;
            }
            if (!durabilityInitialized || slotDurability == null || slotDurability.Length != MechLoadout.SlotCount)
            {
                var d = new float[MechLoadout.SlotCount];
                for (int i = 0; i < d.Length; i++) d[i] = 100f;
                if (durabilityInitialized && slotDurability != null)
                    Array.Copy(slotDurability, d, Mathf.Min(slotDurability.Length, d.Length));
                slotDurability = d;
                durabilityInitialized = true;
            }
            if (equippedPartIds == null || equippedPartIds.Length != MechLoadout.SlotCount)
            {
                var e = new string[MechLoadout.SlotCount];
                if (equippedPartIds != null) Array.Copy(equippedPartIds, e, Mathf.Min(equippedPartIds.Length, e.Length));
                equippedPartIds = e;
            }
            if (partInventory == null) partInventory = new List<PartInstance>();
            if (unlockedMoves == null) unlockedMoves = new List<string>();
            foreach (var sm in CombatMoveCatalog.StarterMoveIds)
            {
                if (!unlockedMoves.Contains(sm)) unlockedMoves.Add(sm);
            }
            if (specialMoveOrder == null) specialMoveOrder = new List<string>();
            var cleanedOrder = new List<string>();
            foreach (var id in specialMoveOrder)
            {
                if (!string.IsNullOrEmpty(id) && CombatMoveCatalog.Find(id) != null && unlockedMoves.Contains(id) && !cleanedOrder.Contains(id))
                    cleanedOrder.Add(id);
            }
            foreach (var id in unlockedMoves)
            {
                if (!string.IsNullOrEmpty(id) && CombatMoveCatalog.Find(id) != null && !cleanedOrder.Contains(id))
                    cleanedOrder.Add(id);
            }
            specialMoveOrder = cleanedOrder;
            if (chips == null) chips = new List<string>();
            if (factionRep == null || factionRep.Length != BlackMarketFactions.FactionCount)
            {
                var fr = new int[BlackMarketFactions.FactionCount];
                if (factionRep != null) Array.Copy(factionRep, fr, Mathf.Min(factionRep.Length, fr.Length));
                factionRep = fr;
            }
            activeFaction = Mathf.Clamp(activeFaction, 0, BlackMarketFactions.FactionCount - 1);
            if (disabledChips == null) disabledChips = new List<string>();
            if (tournamentMods == null) tournamentMods = new List<string>();
            if (unlockedComponents == null) unlockedComponents = new List<string>();
            if (loadout == null) loadout = MechLoadout.CreateWireframeStarter();
            loadout.legPose = LegPosePreset.Pose1_HumanLeg;

            // Clamp Weight-Class Division career progression & enforce owned chassis weight tiers
            weightDivision = Mathf.Clamp(weightDivision, 0, 2);
            unlockedWeightTier = Mathf.Clamp(Mathf.Max(unlockedWeightTier, weightDivision), 0, 2);
            ownedWeightTier = Mathf.Clamp(ownedWeightTier, 0, unlockedWeightTier);
            if ((int)loadout.torsoWeight > ownedWeightTier) loadout.torsoWeight = (MechWeightClass)ownedWeightTier;
            if ((int)loadout.legWeight > ownedWeightTier) loadout.legWeight = (MechWeightClass)ownedWeightTier;

            // Keep any currently worn non-empty armor pieces unlocked (wireframe empty slots stay empty until bought!)
            for (int slot = 0; slot < MechLoadout.SlotCount; slot++)
            {
                var sl = (ClamshellSlot)slot;
                if (loadout.IsSlotEmpty(sl)) continue;
                int set = (int)loadout.Get(sl);
                if (!PilotUpgrades.IsComponentUnlocked(this, sl, (ClamshellSetArchetype)set))
                {
                    unlockedComponents.Add($"{slot}:{set}");
                }
            }
        }
    }

    [Serializable]
    internal class PilotRoster
    {
        public List<PilotProfile> pilots = new List<PilotProfile>();
        public int[] slotPilot = { 0, 1, 2, 3 };   // which pilot each local player (P1..P4) uses
        public int garagePilot;                     // the pilot the garage edits
    }

    /// <summary>All pilots on this PC.</summary>
    public static class PilotStore
    {
        private const string Key = "IronFauna.Pilots.v1";
        public const int MaxPilots = 8;
        private static PilotRoster _roster;

        private static PilotRoster Roster
        {
            get
            {
                if (_roster == null) Load();
                return _roster;
            }
        }

        public static IReadOnlyList<PilotProfile> Pilots => Roster.pilots;
        public static int Count => Roster.pilots.Count;

        private static void Load()
        {
            _roster = null;
            if (PlayerPrefs.HasKey(Key))
            {
                try { _roster = JsonUtility.FromJson<PilotRoster>(PlayerPrefs.GetString(Key)); }
                catch (ArgumentException) { _roster = null; }
            }
            if (_roster == null || _roster.pilots == null || _roster.pilots.Count == 0)
            {
                // first run: new pilot starts at Level 0, 0 SCRAP, bare Endoskeleton
                _roster = new PilotRoster();
                var first = new PilotProfile
                {
                    name = "PILOT 1",
                    loadout = MechLoadout.CreateWireframeStarter(),
                    scrap = 0,
                    progressionEpoch = PilotProfile.CurrentProgressionEpoch,
                };
                _roster.pilots.Add(first);
            }
            if (_roster.slotPilot == null || _roster.slotPilot.Length != 4) _roster.slotPilot = new[] { 0, 1, 2, 3 };
            foreach (var p in _roster.pilots) p.EnsureSize();
            Save();
        }

        public static void Save()
        {
            if (_roster == null) return;
            string json = JsonUtility.ToJson(_roster);
            PlayerPrefs.SetString(Key, json);
            PlayerPrefs.Save();
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IronFauna");
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "pilots-live.json"), json);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
        }

        public static PilotProfile Get(int index) => Count == 0 ? null : Roster.pilots[Mathf.Clamp(index, 0, Count - 1)];

        public static int GaragePilotIndex
        {
            get => Mathf.Clamp(Roster.garagePilot, 0, Count - 1);
            set { Roster.garagePilot = Mathf.Clamp(value, 0, Count - 1); Save(); }
        }

        public static PilotProfile GaragePilot => Get(GaragePilotIndex);

        /// <summary>The pilot local player <paramref name="slot"/> (0 = P1) fights as. Players without a pilot
        /// of their own (more players than pilots) get null and fight with a preset robot.</summary>
        public static int SlotPilotIndex(int slot)
        {
            slot = Mathf.Clamp(slot, 0, 3);
            int i = Roster.slotPilot[slot];
            return i >= 0 && i < Count ? i : (slot < Count ? slot : -1);
        }

        public static PilotProfile ForSlot(int slot)
        {
            int i = SlotPilotIndex(slot);
            return i >= 0 ? Roster.pilots[i] : null;
        }

        public static void SetSlotPilot(int slot, int pilotIndex)
        {
            Roster.slotPilot[Mathf.Clamp(slot, 0, 3)] = Mathf.Clamp(pilotIndex, 0, Count - 1);
            Save();
        }

        public static PilotProfile Create()
        {
            if (Count >= MaxPilots) return null;
            int n = Count + 1;
            // New fighters start at Level 0, 0 SCRAP, bare Endoskeleton!
            var p = new PilotProfile
            {
                name = $"PILOT {n}",
                loadout = MechLoadout.CreateWireframeStarter(),
                scrap = 0,
                progressionEpoch = PilotProfile.CurrentProgressionEpoch,
            };
            p.EnsureSize();
            Roster.pilots.Add(p);
            Save();
            return p;
        }

        public static void Delete(int index)
        {
            if (Count <= 1 || index < 0 || index >= Count) return;
            Roster.pilots.RemoveAt(index);
            for (int s = 0; s < 4; s++)
            {
                if (Roster.slotPilot[s] == index) Roster.slotPilot[s] = Mathf.Min(s, Count - 1);
                else if (Roster.slotPilot[s] > index) Roster.slotPilot[s]--;
            }
            if (Roster.garagePilot >= Count) Roster.garagePilot = Count - 1;
            Save();
        }
    }

    /// <summary>
    /// One black-market chip: extreme combat upside paired with a permanent mechanical trade-off and steep SCRAP cost.
    /// Never lost to RNG. Visible as hardware on the mech frame.
    /// </summary>
    public sealed class PilotChip
    {
        public string id, name, desc;
        public int cost;
        public int minLevel;
        public float hull = 1f, damage = 1f, speed = 1f, regen = 1f, limbTear = 1f, poise = 1f, strikeSpeed = 1f;
        public float limbToughness = 1f, knockback = 1f;
        public bool hyperArmor, disableParry, vampOnTear;
    }

    /// <summary>Upgrade tracks, chips, Shell Shop unlocks, XP curve, rewards and applying it all to a fighter.</summary>
    public static class PilotUpgrades
    {
        public const int TrackCount = 5;
        public const int MaxTier = 5;
        public static readonly string[] TrackNames = { "HULL PLATING", "STRIKE POWER", "SERVO SPEED", "REACTOR (STAMINA)", "JOINT LOCKS" };
        public static readonly string[] TrackPerTier = { "+6% HULL", "+5% DAMAGE", "+4% SPEED", "+8% STAMINA REGEN, +5% MAX", "+8% LIMB TOUGHNESS" };
        private static readonly int[] TierCost = { 200, 450, 800, 1300, 2000 };
        private static readonly int[] TierLevel = { 1, 3, 5, 7, 10 };   // pilot level needed for each tier

        public static readonly PilotChip[] Chips =
        {
            new PilotChip { id = "overclock", name = "OVERCLOCK CORE",         desc = "+30% DAMAGE, +14% STRIKE SPD  //  -22% MAX HULL",      cost = 2400, minLevel = 2, damage = 1.30f, strikeSpeed = 1.14f, hull = 0.78f },
            new PilotChip { id = "nitro",     name = "NITRO INJECTORS",        desc = "+25% SPEED, +45% STAMINA REGEN  //  -25% LIMB ARMOR",   cost = 2600, minLevel = 2, speed = 1.25f, regen = 1.45f, limbToughness = 0.75f },
            new PilotChip { id = "lead",      name = "DEPLETED-URANIUM FISTS", desc = "+45% KNOCKBACK, +18% DAMAGE  //  -18% MOVE SPEED",    cost = 2800, minLevel = 3, knockback = 1.45f, damage = 1.18f, speed = 0.82f },
            new PilotChip { id = "spikes",    name = "HYDRAULIC REBAR SPIKES", desc = "+70% LIMB TEARING  //  -25% STAMINA REGEN",             cost = 2900, minLevel = 3, limbTear = 1.70f, regen = 0.75f },
            new PilotChip { id = "anchors",   name = "GRAVITY ANCHOR BOOTS",   desc = "+70% POISE  //  -24% MOVE SPEED",                      cost = 3100, minLevel = 4, poise = 1.70f, speed = 0.76f },
            new PilotChip { id = "plating",   name = "WELDED JUGGERNAUT SLAB", desc = "+40% HULL, +35% POISE  //  -18% SPD, -12% STRIKE SPD", cost = 3300, minLevel = 4, hull = 1.40f, poise = 1.35f, speed = 0.82f, strikeSpeed = 0.88f },
            new PilotChip { id = "vamp",      name = "SCRAP-VAMP SIPHON",      desc = "+20% DMG, +25% TEAR, HEALS ON RIP  //  -20% MAX HULL",  cost = 3600, minLevel = 5, damage = 1.20f, limbTear = 1.25f, vampOnTear = true, hull = 0.80f },
            new PilotChip { id = "berserk",   name = "BERSERKER NEURAL CHIP",  desc = "+40% DMG & HYPER-ARMOR  //  -25% POISE, NO GUARD/PARRY", cost = 4200, minLevel = 6, damage = 1.40f, hyperArmor = true, poise = 0.75f, disableParry = true },
        };

        public static PilotChip Chip(string id)
        {
            foreach (var c in Chips) if (c.id == id) return c;
            return null;
        }

        // ---------------------------------------------------------------- Shell Shop (Nothing is free!)
        public static bool IsComponentUnlocked(PilotProfile p, ClamshellSlot slot, ClamshellSetArchetype set)
        {
            if (p == null) return false;
            if (p.unlockedComponents == null) return false;
            int s = (int)set;
            if (p.unlockedComponents.Contains("s:" + s)) return true;
            return p.unlockedComponents.Contains($"{(int)slot}:{s}");
        }

        public static bool IsSetFullyUnlocked(PilotProfile p, ClamshellSetArchetype set)
        {
            if (p == null) return false;
            if (p.unlockedComponents != null && p.unlockedComponents.Contains("s:" + (int)set)) return true;
            for (int i = 0; i < MechLoadout.SlotCount; i++)
            {
                if (!IsComponentUnlocked(p, (ClamshellSlot)i, set)) return false;
            }
            return true;
        }

        public static int ComponentCost(ClamshellSlot slot, ClamshellSetArchetype set)
        {
            var stats = ClamshellCatalog.StatsForPart(slot, set);
            return Mathf.Max(40, stats.cost * MechLoadout.SlotMultiplicity(slot));
        }

        public static int ComponentRequiredLevel(ClamshellSlot slot, ClamshellSetArchetype set)
        {
            return LeagueProgression.RequiredClearedLeague(slot, set);
        }

        public static bool MeetsLevelForComponent(PilotProfile p, ClamshellSlot slot, ClamshellSetArchetype set)
        {
            return LeagueProgression.MeetsLeagueForPart(p, slot, set);
        }

        public static bool CanBuyComponent(PilotProfile p, ClamshellSlot slot, ClamshellSetArchetype set, out string reason)
        {
            if (p == null) { reason = "NO PILOT"; return false; }
            if (IsComponentUnlocked(p, slot, set)) { reason = "OWNED"; return true; }
            if (!LeagueProgression.MeetsLeagueForPart(p, slot, set))
            {
                reason = LeagueProgression.LeagueGateLabel(p, slot, set);
                return false;
            }
            int cost = ComponentCost(slot, set);
            if (p.scrap < cost) { reason = $"NEED {cost} CR"; return false; }
            reason = $"BUY {cost} CR";
            return true;
        }

        public static int SetBundleCost(PilotProfile p, ClamshellSetArchetype set)
        {
            int sum = 0;
            for (int i = 0; i < MechLoadout.SlotCount; i++)
            {
                var slot = (ClamshellSlot)i;
                if (!IsComponentUnlocked(p, slot, set)) sum += ComponentCost(slot, set);
            }
            return sum <= 0 ? 0 : Mathf.RoundToInt(sum * 0.85f);
        }

        public static bool BuyComponent(PilotProfile p, ClamshellSlot slot, ClamshellSetArchetype set)
        {
            if (p == null) return false;
            p.EnsureSize();
            if (IsComponentUnlocked(p, slot, set)) return true;
            if (!MeetsLevelForComponent(p, slot, set)) return false;
            int cost = ComponentCost(slot, set);
            if (p.scrap < cost) return false;
            p.scrap -= cost;
            var rolled = PartGenerator.RollPart(slot, set, ClamshellCatalog.RarityForPart(slot, set));
            p.AddInventoryPart(rolled, equipImmediately: false);
            PilotStore.Save();
            return true;
        }

        public static bool BuySet(PilotProfile p, ClamshellSetArchetype set)
        {
            if (p == null) return false;
            p.EnsureSize();
            int cost = SetBundleCost(p, set);
            if (cost <= 0) return true;
            if (p.scrap < cost) return false;
            p.scrap -= cost;
            string key = "s:" + (int)set;
            if (!p.unlockedComponents.Contains(key)) p.unlockedComponents.Add(key);
            PilotStore.Save();
            return true;
        }

        public static bool ToggleChip(PilotProfile p, string id)
        {
            if (p == null || p.chips == null || !p.chips.Contains(id)) return false;
            p.EnsureSize();
            if (p.disabledChips.Contains(id)) p.disabledChips.Remove(id);
            else p.disabledChips.Add(id);
            PilotStore.Save();
            return true;
        }

        // ---------------------------------------------------------------- XP & levels (Level 0 start!)
        /// <summary>XP needed to reach a level (Level 0 = 0 XP, Level 1 = 250, Level 2 = 600 ...)</summary>
        public static int XpForLevel(int level) => level <= 0 ? 0 : 50 * level * (level + 4);
        public static int LevelForXp(int xp)
        {
            int l = 0;
            while (l < 50 && xp >= XpForLevel(l + 1)) l++;
            return l;
        }

        // ---------------------------------------------------------------- shop
        public static int NextTierCost(PilotProfile p, int track)
        {
            int lv = p.UpgradeLevel(track);
            return lv >= MaxTier ? 0 : TierCost[lv];
        }

        public static int NextTierLevelNeeded(PilotProfile p, int track)
        {
            int lv = p.UpgradeLevel(track);
            return lv >= MaxTier ? 0 : TierLevel[lv];
        }

        public static bool CanUpgrade(PilotProfile p, int track) =>
            p.UpgradeLevel(track) < MaxTier && p.scrap >= NextTierCost(p, track) && p.Level >= NextTierLevelNeeded(p, track);

        public static bool Upgrade(PilotProfile p, int track)
        {
            if (!CanUpgrade(p, track)) return false;
            p.scrap -= NextTierCost(p, track);
            p.upgrades[track]++;
            PilotStore.Save();
            return true;
        }

        public static bool BuyChip(PilotProfile p, PilotChip c)
        {
            return BuyChipWithPrice(p, c, c != null ? c.cost : 0);
        }

        public static bool BuyChipWithPrice(PilotProfile p, PilotChip c, int finalPrice)
        {
            if (p == null || c == null) return false;
            p.EnsureSize();
            if (p.chips.Contains(c.id) || p.Level < c.minLevel) return false;
            int cost = Mathf.Max(0, finalPrice);
            if (p.scrap < cost) return false;
            p.scrap -= cost;
            p.chips.Add(c.id);
            PilotStore.Save();
            return true;
        }

        // ---------------------------------------------------------------- Dojo Special Moves
        public static bool IsMoveUnlocked(PilotProfile p, string moveId)
        {
            if (string.IsNullOrEmpty(moveId)) return false;
            if (CombatMoveCatalog.IsStarter(moveId)) return true;
            if (p == null) return false;
            p.EnsureSize();
            return p.unlockedMoves.Contains(moveId);
        }

        public static bool BuyMove(PilotProfile p, CombatMoveDef move)
        {
            if (p == null || move == null) return false;
            p.EnsureSize();
            if (IsMoveUnlocked(p, move.id)) return true;
            if (p.Level < move.minLevel || p.scrap < move.cost) return false;
            p.scrap -= move.cost;
            p.unlockedMoves.Add(move.id);
            if (!p.specialMoveOrder.Contains(move.id)) p.specialMoveOrder.Add(move.id);
            PilotStore.Save();
            return true;
        }

        public static List<string> GetOrderedSpecialMoves(PilotProfile p)
        {
            var res = new List<string>();
            if (p == null) { res.AddRange(CombatMoveCatalog.StarterMoveIds); return res; }
            p.EnsureSize();
            foreach (var id in p.specialMoveOrder)
            {
                if (!string.IsNullOrEmpty(id) && CombatMoveCatalog.Find(id) != null && !res.Contains(id))
                    res.Add(id);
            }
            if (res.Count == 0) res.AddRange(CombatMoveCatalog.StarterMoveIds);
            return res;
        }

        public static bool MoveSpecialInOrder(PilotProfile p, int fromIndex, int toIndex)
        {
            if (p == null) return false;
            p.EnsureSize();
            int n = p.specialMoveOrder.Count;
            if (n <= 1 || fromIndex < 0 || fromIndex >= n) return false;
            toIndex = Mathf.Clamp(toIndex, 0, n - 1);
            if (fromIndex == toIndex) return false;
            string id = p.specialMoveOrder[fromIndex];
            p.specialMoveOrder.RemoveAt(fromIndex);
            p.specialMoveOrder.Insert(toIndex, id);
            PilotStore.Save();
            return true;
        }

        public static void CollectVisualMods(PilotProfile p, List<string> dst)
        {
            if (p == null || dst == null) return;
            p.EnsureSize();
            for (int t = 0; t < TrackCount; t++)
            {
                if (p.UpgradeLevel(t) > 0)
                {
                    string key = "track" + t;
                    if (!dst.Contains(key)) dst.Add(key);
                }
            }
            foreach (var id in p.chips)
            {
                if (p.IsChipActive(id) && !dst.Contains(id)) dst.Add(id);
            }
        }

        // ---------------------------------------------------------------- in the ring
        /// <summary>Applies a pilot's upgrade tracks and chips to a freshly spawned fighter
        /// (call right after <see cref="MechRagdoll.ApplyLoadoutStats"/>).</summary>
        public static void ApplyToFighter(PilotProfile p, MechRagdoll r)
        {
            if (p == null || r == null) return;
            p.EnsureSize();
            float hull = 1f + 0.06f * p.UpgradeLevel(0);
            float dmg = 1f + 0.05f * p.UpgradeLevel(1);
            float speed = 1f + 0.04f * p.UpgradeLevel(2);
            float regen = 1f + 0.08f * p.UpgradeLevel(3);
            float stamMax = 1f + 0.05f * p.UpgradeLevel(3);
            float limb = 1f + 0.08f * p.UpgradeLevel(4);
            float tear = 1f, poise = 1f, strike = 1f, knockback = 1f;
            bool hyper = false, noParry = false, vamp = false;
            foreach (var id in p.chips)
            {
                if (!p.IsChipActive(id)) continue;
                var c = Chip(id);
                if (c == null) continue;
                hull *= c.hull; dmg *= c.damage; speed *= c.speed; regen *= c.regen;
                tear *= c.limbTear; poise *= c.poise; strike *= c.strikeSpeed;
                limb *= c.limbToughness; knockback *= c.knockback;
                hyper |= c.hyperArmor; noParry |= c.disableParry; vamp |= c.vampOnTear;
            }
            // Apply battle-wear integrity penalty (<75% = -15% stats, <30% = -35% stats)
            float condMult = MechConditionManager.StatMultiplierForIntegrity(MechConditionManager.GetOverallIntegrity(p));
            hull *= condMult;
            dmg *= condMult;
            speed *= Mathf.Lerp(1f, condMult, 0.5f);

            r.maxHealth = Mathf.Max(40f, Mathf.Round(r.maxHealth * hull));
            r.health = r.maxHealth;
            r.poiseMax *= poise;
            r.limbTearScale *= tear;
            r.knockbackScale *= knockback;
            if (vamp) r.vampOnTear = true;
            r.ScaleLimbHealth(limb);
            if (r.ghost != null)
            {
                r.ghost.damageScale *= dmg;
                r.ghost.strikeSpeedScale *= strike;
                r.ghost.maxSpeed *= speed;
                r.ghost.sprintSpeed *= speed;
                r.ghost.staminaRegen *= regen;
                r.ghost.staminaMax *= stamMax;
                r.ghost.stamina = r.ghost.staminaMax;
                if (hyper) r.ghost.hyperArmor = true;
                if (noParry) r.ghost.disableBlockAndParry = true;
            }
            CoachWardrobe.ApplyToFighter(p, r);   // coach clothing & accessories add their own bonuses
        }

        /// <summary>
        /// End-of-match pay-out for one pilot: SCRAP, XP, battle wear (repairs cost SCRAP), and salvaged part loot!
        /// </summary>
        public static string AwardMatch(PilotProfile p, float damageDealt, int kos, bool won)
        {
            if (p == null) return null;
            p.EnsureSize();
            int before = p.Level;
            int pay = Mathf.RoundToInt(damageDealt * 1.2f) + kos * 60 + (won ? 200 : 40);
            p.scrap += pay;
            p.xp += pay;
            p.matches++;
            if (won) p.wins++;
            p.knockouts += kos;
            // Apply real battle wear to armor parts (nothing is free, including repairs!)
            MechConditionManager.ApplyMatchWear(p, won ? 14f : 24f);
            // Earn Black Market Reputation with pledged underground faction!
            var faction = (UndergroundFaction)Mathf.Clamp(p.activeFaction, 0, BlackMarketFactions.FactionCount - 1);
            int repGain = (won ? 35 : 15) + kos * 10;
            BlackMarketFactions.AddReputation(p, faction, repGain, out bool repRankedUp);
            // Rotate the Black Market stock after every played round!
            BlackMarketManager.OnRoundPlayed();
            // Roll a salvaged loot part from your unlocked League rarity pool on victory or KO!
            string lootNote = "";
            if (won || kos > 0)
            {
                var drop = LeagueProgression.RollLeagueSalvagePart(p);
                p.AddInventoryPart(drop, equipImmediately: false);
                lootNote = $"  //  LOOT: [{ClamshellCatalog.RarityLabel(drop.rarity)}] {ClamshellCatalog.PartName(drop.slot, drop.set).ToUpperInvariant()}";
            }
            string facTag = BlackMarketFactions.Get(faction).shortTag;
            string line = $"{p.name}: +{pay} SCRAP · +{repGain} {facTag} REP{(repRankedUp ? " (RANK UP!)" : "")}{lootNote}";
            if (p.Level > before) line += $"  //  LEVEL {p.Level}!";
            PilotStore.Save();
            return line;
        }
    }
}
