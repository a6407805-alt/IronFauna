using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using IronFauna.Clamshell;
using IronFauna.Core;
using IronFauna.Menu;
using IronFauna.Pilots;

namespace IronFauna.Brawl
{
    /// <summary>
    /// 10-round Tournament Campaign gauntlet (owner 2026-11-22): rounds 1-4 rising rivals, round 5 MINI-BOSS,
    /// rounds 6-9 a tougher tier, round 10 the GRAND MASTER (a very hard final boss). Damage carries between rounds
    /// (Repair Bay). Rendered as a 10-round ladder overlay with MenuUI + IronFaunaPalette.
    /// </summary>
    public sealed class TournamentEntrant
    {
        public int seed;
        public string callsign;
        public string styleTitle;
        public string roleNote;
        public string weightTag;
        public bool isPlayer;
        public bool isBoss;
        /// <summary>0 = regular rival, 1 = round-5 mini-boss, 2 = round-10 Grand Master.</summary>
        public int bossTier;
        public int presetIndex;
        public int paintScheme;
        public int armorSlots = 18;   // 0 = bare unarmored endoskeleton, 18 = full armor!
        public int aiMoveTier = 4;    // 0 = bare-frame rookie punches only .. 4 = full martial arts mastery
        public MechWeightClass divisionWeight = MechWeightClass.Light;
        public MechRankSystem.RankInfo rankInfo; // dynamically computed Rank [F..S] & Power Rating for THIS bot!
        public float skill;
        public float hpMult;
        public int wins;
        public bool eliminated;
        public readonly List<string> visualMods = new List<string>();

        public MechLoadout BuildLoadout(MechLoadout playerLoadout)
        {
            if (isPlayer && playerLoadout != null) return playerLoadout.Clone();
            var l = MechLoadout.CreatePreset(presetIndex, out _, out _);
            l.torsoWeight = divisionWeight;
            l.legWeight = divisionWeight;
            l.paintScheme = paintScheme;
            LeagueProgression.ApplyArmorCoverage(l, armorSlots, seed * 7 + presetIndex);
            if (visualMods.Count > 0) l.visualMods = new List<string>(visualMods);
            return l;
        }

        public string ArmorLabel => armorSlots <= 0 ? "BARE FRAME (0/18)"
            : armorSlots <= 6 ? $"SCRAP ({armorSlots}/18)"
            : armorSlots <= 12 ? $"PATCHWORK ({armorSlots}/18)"
            : armorSlots < 18 ? $"HEAVY ({armorSlots}/18)"
            : "FULL PLATE (18/18)";
    }

    public sealed class TournamentMatch
    {
        public int roundIndex; // 0..9
        public int matchIndex;
        public TournamentEntrant fighterA;
        public TournamentEntrant fighterB;
        public TournamentEntrant winner;
        public bool completed;

        public bool IsPlayerMatch =>
            (fighterA != null && fighterA.isPlayer) || (fighterB != null && fighterB.isPlayer);

        public TournamentEntrant OpponentOfPlayer
        {
            get
            {
                if (fighterA != null && fighterA.isPlayer) return fighterB;
                if (fighterB != null && fighterB.isPlayer) return fighterA;
                return null;
            }
        }
    }

    public sealed class TournamentState
    {
        public const int TotalRounds = LeagueProgression.RoundsPerLeague; // 5 rounds per League (4 Rivals + League Boss)
        public const int MiniBossRound = 4;                               // League Boss on Round 5
        public const int GrandMasterRound = 4;

        public readonly TournamentMatch[] rounds = new TournamentMatch[TotalRounds];

        public int leagueIndex; // 0..4 (Scrap Pit -> Iron Circuit -> Titan -> Chrome Premier -> Apex)
        public int weightDivision; // 0 = LIGHTWEIGHT, 1 = MIDDLEWEIGHT, 2 = HEAVYWEIGHT
        public LeagueProgression.LeagueDef League => LeagueProgression.Get(leagueIndex);
        public TournamentEntrant playerEntrant;
        /// <summary>Credits, carried part wear and mods for the player's rig (Repair Bay).</summary>
        public readonly TournamentGarage garage = new TournamentGarage();
        public int currentRound; // 0..4
        public bool tournamentWon;
        public bool playerEliminated;
        public string lastRoundFeed = "";
        public string leagueRewardBanner = "";

        public BrawlStageId StageForRound(int r)
        {
            var stages = League.stages;
            return stages[Mathf.Clamp(r, 0, stages.Length - 1)];
        }

        public string RoundName(int round)
        {
            if (round >= TotalRounds - 1)
                return leagueIndex == LeagueProgression.LeagueCount - 1 ? "FINAL — GRAND MASTER" : $"ROUND {TotalRounds} — LEAGUE BOSS";
            return $"ROUND {round + 1}";
        }

        public BrawlStageId CurrentStage => StageForRound(currentRound);
        public string CurrentRoundName => RoundName(Mathf.Clamp(currentRound, 0, TotalRounds - 1));
        public bool IsFinalRound => currentRound >= TotalRounds - 1;

        public TournamentMatch ActivePlayerMatch => rounds[Mathf.Clamp(currentRound, 0, TotalRounds - 1)];
        public TournamentEntrant CurrentOpponent => ActivePlayerMatch != null ? ActivePlayerMatch.OpponentOfPlayer : null;

        /// <summary>Updates the player's live Bot Rank & armor count immediately after any Shop/Garage/Dojo/Repair Bay upgrade.</summary>
        public void RefreshPlayerRank(PilotProfile pilot, MechLoadout currentLoadout)
        {
            garage.BindPilot(pilot);
            if (playerEntrant == null) return;
            playerEntrant.rankInfo = MechRankSystem.EvaluatePilot(pilot, currentLoadout);
            playerEntrant.armorSlots = playerEntrant.rankInfo.armorSlots;
            if (currentLoadout != null)
            {
                playerEntrant.weightTag = currentLoadout.ComputeCombatModifiers().weightLabel;
                playerEntrant.paintScheme = currentLoadout.paintScheme;
            }
        }

        public void GenerateNewBracket(MechLoadout playerLoadout, int league = -1, PilotProfile pilot = null)
        {
            var activePilot = pilot ?? PilotStore.ForSlot(0);
            var effectiveLoadout = playerLoadout ?? (activePilot != null ? activePilot.loadout : null);
            garage.BindPilot(activePilot);
            garage.ResetConditionOnly(); // NEVER wipes your credits, armor, mods, or upgrades!

            var playerRank = MechRankSystem.EvaluatePilot(activePilot, effectiveLoadout);
            weightDivision = LeagueProgression.CurrentWeightDivision(activePilot);
            var divWeight = (MechWeightClass)weightDivision;
            int autoLeague = MechRankSystem.LeagueIndexForRankTier(playerRank.tier);
            leagueIndex = league >= 0
                ? Mathf.Clamp(league, 0, LeagueProgression.LeagueCount - 1)
                : autoLeague;
            var def = League;

            currentRound = 0;
            tournamentWon = false;
            playerEliminated = false;
            leagueRewardBanner = "";

            string playerWeight = effectiveLoadout != null
                ? effectiveLoadout.ComputeCombatModifiers().weightLabel
                : LeagueProgression.WeightDivisionShort(weightDivision);

            playerEntrant = new TournamentEntrant
            {
                seed = 0,
                callsign = activePilot != null && !string.IsNullOrEmpty(activePilot.name) ? activePilot.name : "YOU",
                styleTitle = playerRank.Badge,
                roleNote = "CUSTOM UPGRADED RIG.",
                weightTag = playerWeight,
                divisionWeight = divWeight,
                isPlayer = true,
                presetIndex = 0,
                paintScheme = effectiveLoadout != null ? effectiveLoadout.paintScheme : 0,
                armorSlots = playerRank.armorSlots,
                rankInfo = playerRank,
                skill = 0.7f,
                hpMult = 1.0f,
            };

            // Dynamic Rank-Matched Bracket Generation:
            // Every rival bot fights in your active Weight Division (Light / Medium / Heavy) and is seeded directly
            // around YOUR bot's live Power Rating with its own individual Rank [F..S]!
            int divFloorBonus = weightDivision == 0 ? 0 : (weightDivision == 1 ? 240 : 540);
            int[] leagueFloors = { 0, 180, 520, 960, 1500 };
            int basePwr = Mathf.Max(playerRank.powerRating, leagueFloors[leagueIndex] + divFloorBonus);
            int[] roundTargetPwrs =
            {
                Mathf.Max(0, Mathf.RoundToInt(basePwr * 0.85f)),
                Mathf.RoundToInt(basePwr * 1.00f + 12f),
                Mathf.RoundToInt(basePwr * 1.12f + 28f),
                Mathf.RoundToInt(basePwr * 1.24f + 48f),
                Mathf.RoundToInt(basePwr * 1.38f + 85f),
            };

            var rivals = new List<TournamentEntrant>();
            for (int i = 0; i < 4; i++)
            {
                int preset = def.rivalPresets[i % def.rivalPresets.Length];
                var ent = MakeRival(def.rivalNames[i], def.rivalStyles[i], preset, (leagueIndex * 2 + i) % IronFaunaPalette.PaintSchemes.Length);
                ent.divisionWeight = divWeight;
                ent.weightTag = LeagueProgression.WeightDivisionShort(weightDivision);
                rivals.Add(ent);
            }
            Shuffle(rivals);

            var ladder = new TournamentEntrant[TotalRounds];
            for (int i = 0; i < 4; i++)
            {
                ConfigureRankedRival(rivals[i], roundTargetPwrs[i], false, 0, i + 1);
                ladder[i] = rivals[i];
            }

            var boss = MakeRival(def.bossCallsign, def.bossStyle, def.bossPreset, leagueIndex % IronFaunaPalette.PaintSchemes.Length);
            boss.divisionWeight = divWeight;
            boss.weightTag = LeagueProgression.WeightDivisionShort(weightDivision);
            boss.isBoss = true;
            boss.bossTier = leagueIndex == LeagueProgression.LeagueCount - 1 ? 2 : 1;
            boss.roleNote = def.bossNote;
            ConfigureRankedRival(boss, roundTargetPwrs[4], true, boss.bossTier, 5);
            ladder[TotalRounds - 1] = boss;

            for (int i = 0; i < TotalRounds; i++)
            {
                ladder[i].seed = i + 1;
                rounds[i] = new TournamentMatch { roundIndex = i, matchIndex = 0, fighterA = playerEntrant, fighterB = ladder[i] };
            }

            lastRoundFeed = $"{LeagueProgression.WeightDivisionName(weightDivision)} DIV  //  {def.shortCode}: {def.name} MATCHED TO {playerRank.Badge} ({playerRank.powerRating} PWR)  —  {def.unlockRewardSummary}";
        }

        private static void ConfigureRankedRival(TournamentEntrant e, int targetPwr, bool isBoss, int bossTier, int seed)
        {
            MechRankSystem.ConfigureBotForTargetPower(targetPwr, isBoss, out int armorSlots, out int aiTier, out float skill, out float hpMult, out var mods);
            e.seed = seed;
            e.armorSlots = armorSlots;
            e.aiMoveTier = aiTier;
            e.skill = skill;
            e.hpMult = hpMult;
            e.visualMods.Clear();
            if (mods != null) e.visualMods.AddRange(mods);

            // Evaluate the bot's actual MechLoadout + mods + AI tier so its displayed Rank [F..S] & PWR is 100% authentic!
            var previewLoadout = e.BuildLoadout(null);
            e.rankInfo = MechRankSystem.EvaluateBot(previewLoadout, e.visualMods, e.aiMoveTier, bossTier);
        }

        public void RecordPlayerResult(bool playerWon)
        {
            var match = ActivePlayerMatch;
            if (match == null) return;
            var opp = match.OpponentOfPlayer;

            if (!playerWon)
            {
                playerEliminated = true;
                lastRoundFeed = opp != null
                    ? $"KNOCKED OUT BY {opp.callsign} IN {CurrentRoundName}. HIT THE SHOP OR REPAIR BAY, THEN REMATCH!"
                    : $"KNOCKED OUT IN {CurrentRoundName}.";
                return;
            }

            match.completed = true;
            match.winner = playerEntrant;
            playerEntrant.wins++;
            if (opp != null) opp.eliminated = true;

            if (currentRound >= TotalRounds - 1)
            {
                tournamentWon = true;
                lastRoundFeed = $"{League.name} CLEARED! NEW ARMOR PARTS UNLOCKED IN THE SHOP!";
                return;
            }

            string cleared = $"{CurrentRoundName} CLEARED.";
            currentRound++;
            var next = CurrentOpponent;
            lastRoundFeed = currentRound >= TotalRounds - 1
                ? $"{cleared}  FINAL BOUT: LEAGUE BOSS {(next != null ? next.callsign : "BOSS")} AT {BrawlTerrain.StageName(CurrentStage)}!"
                : $"{cleared}  NEXT: {CurrentRoundName} VS {(next != null ? next.callsign : "TBD")} ({(next != null ? next.ArmorLabel : "")}) AT {BrawlTerrain.StageName(CurrentStage)}.";
        }

        public void PrepareRematch()
        {
            playerEliminated = false;
            lastRoundFeed = $"REMATCH — {League.shortCode} {CurrentRoundName} AT {BrawlTerrain.StageName(CurrentStage)}.";
        }

        private static TournamentEntrant MakeRival(string callsign, string styleTitle, int presetIndex, int paintScheme, params string[] mods)
        {
            var l = MechLoadout.CreatePreset(presetIndex, out _, out string roleNote);
            var entrant = new TournamentEntrant
            {
                callsign = callsign,
                styleTitle = styleTitle,
                roleNote = roleNote,
                weightTag = l.ComputeCombatModifiers().weightLabel,
                presetIndex = presetIndex,
                paintScheme = paintScheme % IronFaunaPalette.PaintSchemes.Length,
                armorSlots = 18,
                skill = 0.5f,
                hpMult = 1f,
            };
            if (mods != null) entrant.visualMods.AddRange(mods);
            return entrant;
        }

        private static void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }

    /// <summary>
    /// Full-screen interactive Tournament Bracket & Scouting Overlay built in code with MenuUI + IronFaunaPalette.
    /// Shown before the first bout, between rounds as the bracket advances, and upon championship victory or KO.
    /// </summary>
    public sealed class TournamentBracketOverlay
    {
        private Canvas _canvas;
        private Transform _contentRoot;

        public bool IsVisible => _canvas != null && _canvas.gameObject.activeSelf;

        public void Build(Transform parent)
        {
            MenuUI.EnsureEventSystem();
            _canvas = MenuUI.CreateCanvas("TournamentBracketCanvas", 20);
            _canvas.transform.SetParent(parent, false);
            _contentRoot = _canvas.transform;
            _canvas.gameObject.SetActive(false);
        }

        public void Hide()
        {
            if (_canvas != null) _canvas.gameObject.SetActive(false);
        }

        public void Show(
            TournamentState state,
            int localPlayers,
            UnityAction onFight,
            UnityAction onRematch,
            UnityAction onNewTournament,
            UnityAction onMainMenu,
            UnityAction onRepairBay = null,
            UnityAction onGarage = null,
            System.Action<int> onHub = null,
            List<BrawlLobbyOverlay.LobbyPlayerEntry> onlinePlayers = null,
            UnityAction onForceFight = null,
            UnityAction onNextLeague = null)
        {
            if (_canvas == null || state == null) return;

            for (int i = _contentRoot.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.Destroy(_contentRoot.GetChild(i).gameObject);
            }

            _canvas.gameObject.SetActive(true);
            var league = state.League;
            Color leagueCol = LeagueProgression.LeagueColor(state.leagueIndex);

            // Full-screen dark industrial backdrop
            var bg = MenuUI.Panel(_contentRoot, "Backdrop", IronFaunaPalette.WithAlpha(IronFaunaPalette.StudioBackdrop, 0.94f));
            MenuUI.Fill(bg.rectTransform);

            // Top championship header bar
            var header = MenuUI.Panel(_contentRoot, "Header", IronFaunaPalette.WithAlpha(IronFaunaPalette.UiPanel, 0.96f));
            MenuUI.Place(header.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -116f), Vector2.zero);
            var headerRule = MenuUI.Panel(header.transform, "HeaderRule", state.tournamentWon ? IronFaunaPalette.HazardYellow : leagueCol);
            MenuUI.Place(headerRule.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 5f));

            string divPrefix = LeagueProgression.WeightDivisionName(state.weightDivision);
            string titleText = state.tournamentWon
                ? $"{divPrefix} // {league.shortCode}: {league.name} — CHAMPION!"
                : state.playerEliminated
                ? $"{divPrefix} // {league.shortCode}: {league.name} — KO ({state.CurrentRoundName})"
                : $"{divPrefix} // {league.shortCode}: {league.name} — {state.CurrentRoundName}";
            var title = MenuUI.Label(header.transform, titleText, 38, state.tournamentWon ? IronFaunaPalette.HazardYellow : IronFaunaPalette.UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(title.rectTransform, new Vector2(0f, 0f), new Vector2(0.66f, 1f), new Vector2(36f, 6f), Vector2.zero);
            MenuUI.Fit(title, 18);

            string myRankTag = state.playerEntrant != null ? state.playerEntrant.rankInfo.ShortBadge : "[F · 0 PWR]";
            string recStr = (localPlayers > 1
                ? $"{localPlayers}P SQUAD · {myRankTag}  //  WINS: {state.playerEntrant.wins}/{TournamentState.TotalRounds}"
                : $"YOUR BOT {myRankTag}  //  WINS: {state.playerEntrant.wins}/{TournamentState.TotalRounds}")
                + $"  //  {state.garage.credits:N0} CR";
            var rec = MenuUI.Label(header.transform, recStr, 20, IronFaunaPalette.CyanEnergy, TextAnchor.MiddleRight, FontStyle.Bold);
            MenuUI.Place(rec.rectTransform, new Vector2(0.58f, 0f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-36f, 0f));
            MenuUI.Fit(rec, 12);

            // Left / Center: 5-Round Ranked Ladder + End-of-League Part Unlock Reward Banner
            var bracketPanel = MenuUI.Panel(_contentRoot, "LadderArea", IronFaunaPalette.WithAlpha(IronFaunaPalette.UiPanel, 0.88f));
            MenuUI.Place(bracketPanel.rectTransform, new Vector2(0.015f, 0.105f), new Vector2(0.645f, 0.89f), Vector2.zero, Vector2.zero);
            var bracketTop = MenuUI.Panel(bracketPanel.transform, "LadderTopRule", leagueCol);
            MenuUI.Place(bracketTop.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -4f), Vector2.zero);

            BuildColumnTitle(bracketPanel.transform, $"RANKED {league.shortCode} BRACKET  //  MATCHED TO YOUR BOT {myRankTag}  (PROGRESS & CREDITS PERSIST!)", 0.02f, 0.98f, true);
            for (int i = 0; i < TournamentState.TotalRounds; i++)
            {
                float y1 = 0.90f - i * 0.145f;
                BuildRoundCard(bracketPanel.transform, state, i, 0.02f, 0.98f, y1 - 0.130f, y1);
            }

            // End-of-League Part Unlock Reward Box at bottom of ladder panel
            var rewardBox = MenuUI.Panel(bracketPanel.transform, "LeagueUnlockRewardBox", IronFaunaPalette.Lerp(IronFaunaPalette.DarkIron, leagueCol, 0.18f));
            MenuUI.Place(rewardBox.rectTransform, new Vector2(0.02f, 0.02f), new Vector2(0.98f, 0.165f), Vector2.zero, Vector2.zero);
            var rwStripe = MenuUI.Panel(rewardBox.transform, "RwStripe", IronFaunaPalette.HazardYellow);
            MenuUI.Place(rwStripe.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(7f, 0f));
            var rwHdr = MenuUI.Label(rewardBox.transform,
                state.tournamentWon ? "END-OF-LEAGUE REWARD GRANTED!" : $"END-OF-LEAGUE COMPLETION REWARD ({league.shortCode} CLEAR):",
                17, IronFaunaPalette.HazardYellow, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(rwHdr.rectTransform, new Vector2(0.02f, 0.52f), new Vector2(0.98f, 0.96f), Vector2.zero, Vector2.zero);
            MenuUI.Fit(rwHdr, 11);
            string rwText = state.tournamentWon && !string.IsNullOrEmpty(state.leagueRewardBanner)
                ? state.leagueRewardBanner
                : league.unlockRewardSummary;
            var rwBody = MenuUI.Label(rewardBox.transform, rwText, 19, IronFaunaPalette.UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(rwBody.rectTransform, new Vector2(0.02f, 0.06f), new Vector2(0.98f, 0.54f), Vector2.zero, Vector2.zero);
            MenuUI.Fit(rwBody, 11);

            // Right Panel: Next Bout / Scouting Report, Live Squad Ready Check & Action Buttons (x: 0.66..0.985)
            var scoutPanel = MenuUI.Panel(_contentRoot, "ScoutingPanel", IronFaunaPalette.WithAlpha(IronFaunaPalette.UiPanel, 0.92f));
            MenuUI.Place(scoutPanel.rectTransform, new Vector2(0.66f, 0.105f), new Vector2(0.985f, 0.89f), Vector2.zero, Vector2.zero);
            var scoutRule = MenuUI.Panel(scoutPanel.transform, "ScoutTopRule", state.tournamentWon ? IronFaunaPalette.HazardYellow : IronFaunaPalette.CrimsonFront);
            MenuUI.Place(scoutRule.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -5f), Vector2.zero);

            BuildScoutingCard(scoutPanel.transform, state, localPlayers, onFight, onRematch, onNewTournament, onMainMenu, onRepairBay, onGarage, onHub, onlinePlayers, onForceFight, onNextLeague);

            // Bottom Ticker Bar (last simulated results + controls hint)
            var footer = MenuUI.Panel(_contentRoot, "FooterBar", IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.92f));
            MenuUI.Place(footer.rectTransform, new Vector2(0.015f, 0.02f), new Vector2(0.985f, 0.09f), Vector2.zero, Vector2.zero);
            var footerRule = MenuUI.Panel(footer.transform, "FooterRule", IronFaunaPalette.UiButton);
            MenuUI.Place(footerRule.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -2f), Vector2.zero);

            var feed = MenuUI.Label(footer.transform, state.lastRoundFeed, 18, IronFaunaPalette.UiAccent, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(feed.rectTransform, new Vector2(0.015f, 0f), new Vector2(0.66f, 1f), Vector2.zero, Vector2.zero);
            MenuUI.Fit(feed, 11);

            var hint = MenuUI.Label(footer.transform, "ENTER: START BOUT  //  ESC: MENU  //  HITS = CREDITS", 16, IronFaunaPalette.UiTextDim, TextAnchor.MiddleRight, FontStyle.Bold);
            MenuUI.Place(hint.rectTransform, new Vector2(0.66f, 0f), new Vector2(0.985f, 1f), Vector2.zero, Vector2.zero);
            MenuUI.Fit(hint, 10);
        }

        private static void BuildColumnTitle(Transform parent, string text, float x0, float x1, bool active)
        {
            var lbl = MenuUI.Label(parent, text, 19, active ? IronFaunaPalette.HazardYellow : IronFaunaPalette.UiTextDim, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(lbl.rectTransform, new Vector2(x0, 0.915f), new Vector2(x1, 0.98f), Vector2.zero, Vector2.zero);
            MenuUI.Fit(lbl, 11);
        }

        /// <summary>One ladder row: round number, opponent, armor coverage, arena and status (CLEARED / NEXT / LOST / upcoming).</summary>
        private static void BuildRoundCard(Transform parent, TournamentState state, int round, float x0, float x1, float y0, float y1)
        {
            var m = state.rounds[round];
            var opp = m != null ? m.OpponentOfPlayer : null;
            bool cleared = m != null && m.completed;
            bool current = !state.tournamentWon && round == state.currentRound;
            bool lost = current && state.playerEliminated;
            int tier = opp != null ? opp.bossTier : 0;

            Color accent = tier == 2 ? IronFaunaPalette.HazardYellow : tier == 1 ? IronFaunaPalette.OrangeJointCore : IronFaunaPalette.UiButton;
            Color bgCol = current
                ? IronFaunaPalette.Lerp(IronFaunaPalette.DarkIron, lost ? IronFaunaPalette.CrimsonFront : IronFaunaPalette.OrangeJointCore, 0.18f)
                : tier > 0 ? IronFaunaPalette.Lerp(IronFaunaPalette.DarkIron, IronFaunaPalette.MaroonRear, 0.35f)
                : IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.90f);

            var card = MenuUI.Panel(parent, "Round_" + (round + 1), bgCol);
            MenuUI.Place(card.rectTransform, new Vector2(x0, y0), new Vector2(x1, y1), Vector2.zero, Vector2.zero);
            var stripe = MenuUI.Panel(card.transform, "Edge", cleared ? IronFaunaPalette.CyanEnergy : current ? IronFaunaPalette.HazardYellow : accent);
            MenuUI.Place(stripe.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(7f, 0f));

            var num = MenuUI.Label(card.transform, $"R{round + 1}", 34, tier > 0 ? accent : IronFaunaPalette.UiTextDim, TextAnchor.MiddleCenter, FontStyle.Bold);
            MenuUI.Place(num.rectTransform, new Vector2(0.01f, 0f), new Vector2(0.11f, 1f), Vector2.zero, Vector2.zero);
            MenuUI.Fit(num, 14);

            string name = opp != null ? opp.callsign : "TBD";
            Color nameCol = cleared ? IronFaunaPalette.UiTextDim : tier > 0 ? accent : IronFaunaPalette.UiText;
            var nameLbl = MenuUI.Label(card.transform, name, 24, nameCol, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(nameLbl.rectTransform, new Vector2(0.12f, 0.48f), new Vector2(0.56f, 0.96f), Vector2.zero, Vector2.zero);
            MenuUI.Fit(nameLbl, 12);

            // Individual Bot Rank & Power Rating pill for EVERY rival on the bracket!
            if (opp != null)
            {
                Color rCol = opp.rankInfo.color;
                var rPill = MenuUI.Panel(card.transform, "BotRankBadge", IronFaunaPalette.WithAlpha(rCol, 0.24f));
                MenuUI.Place(rPill.rectTransform, new Vector2(0.57f, 0.54f), new Vector2(0.81f, 0.92f), Vector2.zero, Vector2.zero);
                var rTxt = MenuUI.Label(rPill.transform, opp.rankInfo.ShortBadge, 15, rCol, TextAnchor.MiddleCenter, FontStyle.Bold);
                MenuUI.Fill(rTxt.rectTransform);
                MenuUI.Fit(rTxt, 10);
            }

            string armorTag = opp != null ? opp.ArmorLabel : "";
            string sub = (tier == 2 ? "FINAL BOSS" : tier == 1 ? "LEAGUE BOSS" : opp != null ? $"{opp.styleTitle} · {ShortWeight(opp.weightTag)}" : "")
                + $"  ·  {armorTag}  ·  {BrawlTerrain.StageName(state.StageForRound(round))}";
            var subLbl = MenuUI.Label(card.transform, sub, 16, IronFaunaPalette.UiTextDim, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(subLbl.rectTransform, new Vector2(0.12f, 0.06f), new Vector2(0.82f, 0.48f), Vector2.zero, Vector2.zero);
            MenuUI.Fit(subLbl, 10);

            string status = cleared ? "CLEARED" : lost ? "LOST" : current ? "NEXT" : (tier > 0 ? "BOSS" : "");
            if (status.Length > 0)
            {
                Color sCol = cleared ? IronFaunaPalette.CyanEnergy : lost ? IronFaunaPalette.CrimsonFront : current ? IronFaunaPalette.HazardYellow : IronFaunaPalette.OrangeJointCore;
                var badge = MenuUI.Panel(card.transform, "Status", sCol);
                MenuUI.Place(badge.rectTransform, new Vector2(0.83f, 0.22f), new Vector2(0.985f, 0.78f), Vector2.zero, Vector2.zero);
                var bTxt = MenuUI.Label(badge.transform, status, 16, IronFaunaPalette.DarkIron, TextAnchor.MiddleCenter, FontStyle.Bold);
                MenuUI.Fill(bTxt.rectTransform);
                MenuUI.Fit(bTxt, 10);
            }
        }

        private static void BuildScoutingCard(
            Transform parent,
            TournamentState state,
            int localPlayers,
            UnityAction onFight,
            UnityAction onRematch,
            UnityAction onNewTournament,
            UnityAction onMainMenu,
            UnityAction onRepairBay,
            UnityAction onGarage,
            System.Action<int> onHub = null,
            List<BrawlLobbyOverlay.LobbyPlayerEntry> onlinePlayers = null,
            UnityAction onForceFight = null,
            UnityAction onNextLeague = null)
        {
            var stack = MenuUI.NewRect(parent, "ScoutStack");
            MenuUI.Place(stack, Vector2.zero, Vector2.one, new Vector2(18f, 18f), new Vector2(-18f, -18f));
            MenuUI.VStack(stack.gameObject, 8f, 0);

            if (state.tournamentWon)
            {
                bool hasNextLeague = state.leagueIndex + 1 < LeagueProgression.LeagueCount;
                var crown = MenuUI.Label(stack, $"{state.League.shortCode} CHAMPION!", 34, IronFaunaPalette.HazardYellow, TextAnchor.MiddleLeft, FontStyle.Bold);
                MenuUI.Size(crown, 44f);
                MenuUI.Fit(crown, 18);

                string rewardMsg = !string.IsNullOrEmpty(state.leagueRewardBanner)
                    ? state.leagueRewardBanner
                    : state.League.unlockRewardSummary;
                var desc = MenuUI.Label(stack,
                    $"{state.League.name} CLEARED (5/5 WINS)!\n\n{rewardMsg}\n\nOPEN THE SHOP OR LOCKER TO BOLT YOUR NEW ARMOR PARTS ONTO YOUR CHASSIS BEFORE THE NEXT LEAGUE!",
                    18, IronFaunaPalette.UiText, TextAnchor.UpperLeft, FontStyle.Bold);
                MenuUI.Size(desc, 220f);

                MenuUI.Spacer(stack, 0f, flexible: true);
                if (hasNextLeague && onNextLeague != null)
                {
                    var nextDef = LeagueProgression.Get(state.leagueIndex + 1);
                    AddActionButton(stack, $"NEXT RANKED BRACKET ({nextDef.shortCode})", IronFaunaPalette.HazardYellow, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.DarkIron, onNextLeague, 52f);
                }
                else if (onNextLeague != null)
                {
                    int nextDiv = Mathf.Min(state.weightDivision + 1, LeagueProgression.WeightDivisionCount - 1);
                    string nextBtnLabel = state.weightDivision < LeagueProgression.WeightDivisionCount - 1
                        ? $"START {LeagueProgression.WeightDivisionName(nextDiv)} DIVISION (L1)"
                        : "NEW HEAVYWEIGHT RANKED BRACKET";
                    AddActionButton(stack, nextBtnLabel, IronFaunaPalette.HazardYellow, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.DarkIron, onNextLeague, 52f);
                }
                if (onHub != null) BrawlIntermission.HubDoors(stack, onHub, 42f);
                AddActionButton(stack, $"REPLAY {state.League.shortCode}", IronFaunaPalette.UiSelect, IronFaunaPalette.CyanEnergy, IronFaunaPalette.UiText, onNewTournament, 44f);
                AddActionButton(stack, "MAIN MENU", IronFaunaPalette.UiButton, IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, onMainMenu, 44f);
                return;
            }

            var opp = state.CurrentOpponent;
            string headerText = state.playerEliminated ? "BOUT LOST // REMATCH?" : $"NEXT BOUT // {state.CurrentRoundName}";
            var hdr = MenuUI.Label(stack, headerText, 22, state.playerEliminated ? IronFaunaPalette.CrimsonFront : IronFaunaPalette.OrangeJointCore, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Size(hdr, 30f);
            MenuUI.Fit(hdr, 12);

            string stageStr = "ARENA: " + BrawlTerrain.StageName(state.CurrentStage);
            var stageLbl = MenuUI.Label(stack, stageStr, 18, IronFaunaPalette.UiAccent, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Size(stageLbl, 26f);
            MenuUI.Fit(stageLbl, 11);

            var rule = MenuUI.Panel(stack, "Rule", IronFaunaPalette.UiSelect);
            MenuUI.Size(rule, 3f);

            if (opp != null)
            {
                string myShort = state.playerEntrant != null ? state.playerEntrant.rankInfo.ShortBadge : "";
                string vsHeader = localPlayers > 1
                    ? $"SQUAD {myShort}  VS  {opp.callsign} {opp.rankInfo.ShortBadge}"
                    : $"YOU {myShort}  VS  {opp.callsign} {opp.rankInfo.ShortBadge}";
                var vsLbl = MenuUI.Label(stack, vsHeader, 24, opp.isBoss ? IronFaunaPalette.HazardYellow : IronFaunaPalette.UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
                MenuUI.Size(vsLbl, 38f);
                MenuUI.Fit(vsLbl, 12);

                var styleLbl = MenuUI.Label(stack, $"{opp.styleTitle}  //  {opp.ArmorLabel}", 18, IronFaunaPalette.CyanEnergy, TextAnchor.MiddleLeft, FontStyle.Bold);
                MenuUI.Size(styleLbl, 26f);
                MenuUI.Fit(styleLbl, 11);

                var notesLbl = MenuUI.Label(stack, opp.roleNote, 17, IronFaunaPalette.UiTextDim, TextAnchor.UpperLeft);
                MenuUI.Size(notesLbl, onlinePlayers != null && onlinePlayers.Count > 1 ? 56f : 78f);

                int threatPct = Mathf.RoundToInt(Mathf.Clamp01(opp.skill) * 100f);
                int hullPct = Mathf.RoundToInt(opp.hpMult * 100f);
                string formatNote = localPlayers > 1 ? $"{localPlayers}v{localPlayers} TAG" : "1v1";
                var tape = MenuUI.Label(stack,
                    $"FORMAT: {formatNote}  ·  AI: {threatPct}%  ·  HULL: {hullPct}%" + (opp.bossTier == 2 ? "\nWARNING: GRAND MASTER - FINAL BOSS" : opp.bossTier == 1 ? "\nWARNING: MINI-BOSS" : ""),
                    17, IronFaunaPalette.UiText, TextAnchor.UpperLeft, FontStyle.Bold);
                MenuUI.Size(tape, opp.bossTier > 0 ? 52f : 30f);
                MenuUI.Fit(tape, 11);
            }

            // Live Online Squad Ready-Up Check Panel (before every round!)
            bool hasOnlineSquad = onlinePlayers != null && onlinePlayers.Count > 1;
            int readyCount = 0;
            bool allOnlineReady = true;
            if (hasOnlineSquad)
            {
                foreach (var p in onlinePlayers) if (p.isReady) readyCount++; else allOnlineReady = false;
                var readyBox = MenuUI.Panel(stack, "SquadReadyBox", IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.94f));
                int shownCount = Mathf.Min(onlinePlayers.Count, 4);
                MenuUI.Size(readyBox, 32f + shownCount * 28f);
                var rAccent = MenuUI.Panel(readyBox.transform, "ReadyAccent", allOnlineReady ? IronFaunaPalette.UiStatusGood : IronFaunaPalette.HazardYellow);
                MenuUI.Place(rAccent.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(5f, 0f));

                var rStack = MenuUI.NewRect(readyBox.transform, "ReadyStack");
                MenuUI.Place(rStack, Vector2.zero, Vector2.one, new Vector2(12f, 6f), new Vector2(-10f, -6f));
                MenuUI.VStack(rStack.gameObject, 3f, 0);

                var rHdr = MenuUI.Label(rStack,
                    allOnlineReady ? $"SQUAD READY CHECK  ({readyCount}/{onlinePlayers.Count} READY ✓)" : $"SQUAD READY CHECK  ({readyCount}/{onlinePlayers.Count} READY — WAITING)",
                    15, allOnlineReady ? IronFaunaPalette.UiStatusGood : IronFaunaPalette.HazardYellow, TextAnchor.MiddleLeft, FontStyle.Bold);
                MenuUI.Size(rHdr, 22f);
                MenuUI.Fit(rHdr, 10);

                for (int i = 0; i < shownCount; i++)
                {
                    var p = onlinePlayers[i];
                    string tag = p.isHost ? "[HOST] READY" : p.isReady ? "[✓] READY" : "[·] NOT READY";
                    Color col = p.isHost ? IronFaunaPalette.CyanEnergy : p.isReady ? IronFaunaPalette.UiStatusGood : IronFaunaPalette.OrangeJointCore;
                    var rowLbl = MenuUI.Label(rStack, $"{p.name}  —  {tag}", 15, col, TextAnchor.MiddleLeft, FontStyle.Bold);
                    MenuUI.Size(rowLbl, 24f);
                    MenuUI.Fit(rowLbl, 10);
                }
            }

            // Rig condition summary (damage carries between bouts)
            var g = state.garage;
            string rig = $"YOUR RIG: HULL {Mathf.RoundToInt(g.Condition(RigPart.Hull) * 100f)}%";
            int missing = 0, damaged = 0;
            foreach (var part in TournamentGarage.Parts)
            {
                if (part == RigPart.Hull) continue;
                if (g.IsMissing(part)) missing++;
                else if (g.Condition(part) < 0.995f) damaged++;
            }
            if (missing > 0) rig += $"  //  {missing} MISSING";
            if (damaged > 0) rig += $"  //  {damaged} DAMAGED";
            if (g.IllegalCount() > 0) rig += $"  //  {g.IllegalCount()} MOD(S)";
            var rigLbl = MenuUI.Label(stack, rig, 17, missing > 0 || g.Condition(RigPart.Hull) < 0.5f ? IronFaunaPalette.OrangeJointCore : IronFaunaPalette.CyanEnergy, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Size(rigLbl, 26f);
            MenuUI.Fit(rigLbl, 11);

            MenuUI.Spacer(stack, 0f, flexible: true);

            if (state.playerEliminated)
            {
                string rematchLbl = hasOnlineSquad && !allOnlineReady ? $"WAITING FOR READY ({readyCount}/{onlinePlayers.Count})" : "REMATCH BOUT";
                Color rematchCol = hasOnlineSquad && !allOnlineReady ? IronFaunaPalette.Lerp(IronFaunaPalette.UiButton, IronFaunaPalette.OrangeJointCore, 0.45f) : IronFaunaPalette.CrimsonFront;
                AddActionButton(stack, rematchLbl, rematchCol, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.UiText, onRematch);
                if (hasOnlineSquad && !allOnlineReady && onForceFight != null)
                    AddActionButton(stack, "FORCE REMATCH (SKIP READY)", IronFaunaPalette.UiButton, IronFaunaPalette.CrimsonFront, IronFaunaPalette.UiTextDim, onForceFight, 34f, 15);
                if (onRepairBay != null) AddActionButton(stack, $"REPAIR BAY  ({g.credits:N0} CR)", IronFaunaPalette.UiSelect, IronFaunaPalette.CyanEnergy, IronFaunaPalette.UiText, onRepairBay, 46f);
                if (onHub != null) BrawlIntermission.HubDoors(stack, onHub, 40f);
                else if (onGarage != null) AddActionButton(stack, "CUSTOMIZE IN GARAGE", IronFaunaPalette.UiButton, IronFaunaPalette.CyanEnergy, IronFaunaPalette.UiText, onGarage, 44f);
                AddActionButton(stack, "NEW TOURNAMENT", IronFaunaPalette.UiButton, IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, onNewTournament, 44f);
                AddActionButton(stack, "MAIN MENU", IronFaunaPalette.UiButton, IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, onMainMenu, 44f);
            }
            else
            {
                string fightBase = state.IsFinalRound ? "FACE THE GRAND MASTER" : state.currentRound == TournamentState.MiniBossRound ? "FIGHT THE MINI-BOSS" : "ENTER RING (FIGHT)";
                string fightLabel = hasOnlineSquad
                    ? (allOnlineReady ? $"ALL READY ({readyCount}/{onlinePlayers.Count}) — {fightBase}" : $"WAITING FOR SQUAD ({readyCount}/{onlinePlayers.Count} READY)")
                    : fightBase;
                Color fightCol = hasOnlineSquad && !allOnlineReady
                    ? IronFaunaPalette.Lerp(IronFaunaPalette.UiButton, IronFaunaPalette.OrangeJointCore, 0.45f)
                    : IronFaunaPalette.CrimsonFront;
                AddActionButton(stack, fightLabel, fightCol, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.UiText, onFight, 50f);
                if (hasOnlineSquad && !allOnlineReady && onForceFight != null)
                    AddActionButton(stack, "FORCE START (SKIP READY)", IronFaunaPalette.UiButton, IronFaunaPalette.CrimsonFront, IronFaunaPalette.UiTextDim, onForceFight, 34f, 15);
                if (onRepairBay != null) AddActionButton(stack, $"REPAIR BAY  ({g.credits:N0} CR)", IronFaunaPalette.UiSelect, IronFaunaPalette.CyanEnergy, IronFaunaPalette.UiText, onRepairBay, 46f);
                if (onHub != null) BrawlIntermission.HubDoors(stack, onHub, 40f);
                else if (onGarage != null) AddActionButton(stack, "CUSTOMIZE IN GARAGE", IronFaunaPalette.UiButton, IronFaunaPalette.CyanEnergy, IronFaunaPalette.UiText, onGarage, 44f);
                AddActionButton(stack, "MAIN MENU", IronFaunaPalette.UiButton, IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, onMainMenu, 44f);
            }
        }

        private static void AddActionButton(Transform parent, string label, Color normal, Color hover, Color textCol, UnityAction onClick, float height = 48f, int fontSize = 20)
        {
            var b = MenuUI.CreateButton(parent, label, fontSize, normal, hover, textCol, onClick);
            MenuUI.Size(b, height);
            var txt = b.GetComponentInChildren<Text>();
            if (txt != null) MenuUI.Fit(txt, 11);
        }

        private static void DrawConnector(Transform parent, float x0, float x1, float yTop, float yBot, float yMid)
        {
            Color c = IronFaunaPalette.WithAlpha(IronFaunaPalette.UiSelect, 0.7f);
            float xm = (x0 + x1) * 0.5f;

            var hTop = MenuUI.Panel(parent, "ConnTop", c);
            MenuUI.Place(hTop.rectTransform, new Vector2(x0, yTop - 0.002f), new Vector2(xm, yTop + 0.002f), Vector2.zero, Vector2.zero);

            var hBot = MenuUI.Panel(parent, "ConnBot", c);
            MenuUI.Place(hBot.rectTransform, new Vector2(x0, yBot - 0.002f), new Vector2(xm, yBot + 0.002f), Vector2.zero, Vector2.zero);

            var vert = MenuUI.Panel(parent, "ConnVert", c);
            MenuUI.Place(vert.rectTransform, new Vector2(xm - 0.0015f, yBot), new Vector2(xm + 0.0015f, yTop), Vector2.zero, Vector2.zero);

            var hOut = MenuUI.Panel(parent, "ConnOut", c);
            MenuUI.Place(hOut.rectTransform, new Vector2(xm, yMid - 0.002f), new Vector2(x1, yMid + 0.002f), Vector2.zero, Vector2.zero);
        }

        private static string ShortWeight(string weightTag)
        {
            if (string.IsNullOrEmpty(weightTag)) return "MED";
            if (weightTag == "HEAVY") return "HVY";
            if (weightTag == "MEDIUM") return "MED";
            if (weightTag == "LIGHT") return "LGT";
            return weightTag.Replace("HEAVY", "H").Replace("MEDIUM", "M").Replace("LIGHT", "L");
        }
    }
}
