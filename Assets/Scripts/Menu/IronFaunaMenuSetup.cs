using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using IronFauna.Brawl;
using IronFauna.Core;

namespace IronFauna.Menu
{
    /// <summary>
    /// Dedicated setup screens:
    ///  - TOURNAMENT CAMPAIGN: solo, local 2-4P tag, or Online Lobby 10-round gauntlet.
    ///  - CO-OP CAMPAIGN (7 ACTS) & FIGHT (BRAWL): 8P Free-For-All, 4v4 Squad Brawl, or 7-Act Co-Op Campaign,
    ///    with Arena / Act selector, local split-screen, and Online Host/Join Lobby support.
    /// Built with MenuUI, coloured from IronFaunaPalette.
    /// </summary>
    public partial class IronFaunaMenuRoot
    {
        /// <summary>A row of mutually exclusive option buttons with a highlighted selection.</summary>
        private sealed class OptionGroup
        {
            public readonly List<Button> buttons = new List<Button>();
            public readonly List<Image> edges = new List<Image>();
            public readonly List<Text> labels = new List<Text>();
            public int selected;

            public void Refresh()
            {
                for (int i = 0; i < buttons.Count; i++)
                {
                    bool on = i == selected;
                    var c = buttons[i].colors;
                    c.normalColor = on ? IronFaunaPalette.UiSelect : IronFaunaPalette.UiButton;
                    c.selectedColor = c.normalColor;
                    buttons[i].colors = c;
                    edges[i].color = on ? IronFaunaPalette.CyanEnergy : IronFaunaPalette.WithAlpha(IronFaunaPalette.UiTextDim, 0.25f);
                    labels[i].color = on ? IronFaunaPalette.UiText : IronFaunaPalette.UiTextDim;
                }
            }
        }

        private static readonly BrawlStageId[] MapOrder =
        {
            BrawlStageId.WrestlingRing, BrawlStageId.BasaltMesa, BrawlStageId.ScrapyardColosseum, BrawlStageId.FoundryCrucible, BrawlStageId.GlacierTrench,
            BrawlStageId.OrbitalDish, BrawlStageId.NeoMetroCity, BrawlStageId.RedwoodForest,
            BrawlStageId.MainStreet, BrawlStageId.ConstructionSite, BrawlStageId.SkyscraperRooftop, BrawlStageId.Aquarium,
            BrawlStageId.CarDealership, BrawlStageId.FightClub, BrawlStageId.RomanColosseum,
        };

        private static readonly string[] CoopActLabels =
        {
            "ACT I: SCRAPYARD QUALIFIERS (SCRAP KING)",
            "ACT II: BASALT MESA AMBUSH (MESA CRUSHER)",
            "ACT III: REDWOOD TIMBERLAND (TIMBER COLOSSUS)",
            "ACT IV: GLACIER TRENCH SIEGE (FROST JUGGERNAUT)",
            "ACT V: NEO-METRO CITY (NEON ENFORCER)",
            "ACT VI: FOUNDRY HEAVYWEIGHTS (CRUCIBLE ANVIL)",
            "ACT VII: ORBITAL DISH (ORBITAL APEX)",
        };

        private static readonly BrawlStageId[] CoopActStages =
        {
            BrawlStageId.ScrapyardColosseum,
            BrawlStageId.BasaltMesa,
            BrawlStageId.RedwoodForest,
            BrawlStageId.GlacierTrench,
            BrawlStageId.NeoMetroCity,
            BrawlStageId.FoundryCrucible,
            BrawlStageId.OrbitalDish,
        };

        private static string MapBlurb(BrawlStageId s)
        {
            switch (s)
            {
                case BrawlStageId.FoundryCrucible: return "STEEL DECKS OVER MOLTEN SEAMS. SMOKESTACKS, GANTRIES AND EMBERS.";
                case BrawlStageId.OrbitalDish: return "A RELAY DISH HIGH ABOVE THE PLANET. HIT WALLS HARD AND STAND YOUR GROUND.";
                case BrawlStageId.ScrapyardColosseum: return "A JUNK-BUILT ARENA RINGED BY STANDS. TYRE STACKS AND CAR HULKS FOR COVER.";
                case BrawlStageId.GlacierTrench: return "SLICK ICE BETWEEN FROZEN SPIRES UNDER THE AURORA. MIND THE RIDGE.";
                case BrawlStageId.NeoMetroCity: return "NEON STREETS AT NIGHT. SMASH THROUGH BUILDINGS AND PARKED CARS.";
                case BrawlStageId.WrestlingRing: return "A REAL WRESTLING RING IN THE COLOSSEUM. HIT THE ROPES (ROPE REBOUND) AND TAKE IT OUTSIDE.";
                case BrawlStageId.RedwoodForest: return "GIANT REDWOODS - KNOCK ONE DOWN AND WATCH IT FALL ON SOMEONE.";
                case BrawlStageId.MainStreet: return "A DOWNTOWN AVENUE AT DUSK. PARKED CARS, LAMP POSTS AND BUS SHELTERS TO SMASH.";
                case BrawlStageId.ConstructionSite: return "A HALF-BUILT TOWER, A SWINGING CRANE LOAD AND STACKS OF STEEL. HARD HATS OPTIONAL.";
                case BrawlStageId.SkyscraperRooftop: return "THE HELIPAD ON TOP OF A SKYSCRAPER, 320 M ABOVE THE CITY LIGHTS.";
                case BrawlStageId.Aquarium: return "THE GRAND TANK HALL. SHARKS AND A WHALE SHARK CIRCLE BEHIND THE GLASS.";
                case BrawlStageId.CarDealership: return "A SHOWROOM FLOOR RINGED BY FURIOUS SALES STAFF. EVERY CAR IS FOR SALE - OR SCRAP.";
                case BrawlStageId.FightClub: return "AN ILLEGAL BASEMENT FIGHT CLUB. SWINGING BULBS, SMOKE AND A CROWD ON THE CRATES.";
                case BrawlStageId.RomanColosseum: return "THE SANDS OF ROME BEFORE THE EMPEROR. THE CROWD WANTS BLOOD.";
                default: return "A WIND-SWEPT BASALT PLATEAU WITH ROCK SPIRES. THE CLASSIC ARENA.";
            }
        }

        // tournament screen (5-League progression selector!)
        private Text _tSquadStatus;
        private Text _tStartBtnText;
        private Text _tLeagueDetail;
        private readonly List<Button> _tLeagueButtons = new List<Button>();
        private readonly List<Image> _tLeagueEdges = new List<Image>();
        private readonly List<Text> _tLeagueTitles = new List<Text>();
        private readonly List<Text> _tLeagueSubs = new List<Text>();
        // brawl / campaign screen
        private OptionGroup _bMode, _bMap;
        private RawImage _bPreview;
        private Text _bPreviewName, _bPreviewBlurb, _bSummary, _bStartBtnText, _bSquadStatus;
        private GameObject _bActRow;
        private MenuUI.Cycler _bActCycler;
        private bool _setupPartyHooked;

        private void EnsureSetupPartyHook()
        {
            if (_setupPartyHooked) return;
            var party = IronFauna.Menu.Lobby.PartySession.Existing;
            if (party == null) return;
            _setupPartyHooked = true;
            party.Changed += OnPartyChangedForSetup;
        }

        private void OnPartyChangedForSetup()
        {
            if (_tournamentSetupCanvas != null && _tournamentSetupCanvas.activeSelf) RefreshTournamentSetup();
            if (_brawlSetupCanvas != null && _brawlSetupCanvas.activeSelf) RefreshBrawlSetup();
        }

        private void SyncConfigFromParty()
        {
            _matchConfig.localPlayers = 1;
            var party = IronFauna.Menu.Lobby.PartySession.Existing;
            if (party != null && party.Online)
            {
                _matchConfig.netRole = party.IsHost ? BrawlNetRole.Host : BrawlNetRole.Client;
                _matchConfig.joinCode = party.JoinCode ?? "";
            }
            else
            {
                _matchConfig.netRole = BrawlNetRole.Offline;
            }
        }

        private static string FormatSquadStatusBanner(out Color col)
        {
            var party = IronFauna.Menu.Lobby.PartySession.Existing;
            if (party != null && party.Online)
            {
                int n = party.Members.Count;
                if (party.IsHost)
                {
                    col = IronFaunaPalette.UiStatusGood;
                    return n > 1
                        ? $"ONLINE SQUAD HOST ({n}/{IronFauna.Menu.Lobby.PartySession.MaxMembers})  ·  CODE {party.JoinCode}  —  FRIENDS AUTO-JOIN"
                        : $"SQUAD ROOM OPEN (CODE {party.JoinCode})  —  INVITE FRIENDS IN TOP-RIGHT SQUAD BAR";
                }
                col = IronFaunaPalette.HazardYellow;
                return $"IN ONLINE SQUAD ({n}/{IronFauna.Menu.Lobby.PartySession.MaxMembers})  —  THE SQUAD HOST LAUNCHES THE MATCH";
            }
            col = IronFaunaPalette.CyanEnergy;
            return "SOLO / OFFLINE  —  USE THE SQUAD BAR (TOP-RIGHT) TO HOST OR JOIN FRIENDS ONLINE";
        }

        // ================================================================ screen switching
        private void HideSetupScreens()
        {
            // every non-garage screen keeps the sparring pit behind it; only the title shows the wager bar
            if (_betting != null) _betting.SetVisible(false);
            if (_pit != null) _pit.EnterView();
            if (_pilotsCanvas != null) _pilotsCanvas.SetActive(false);
            if (_tournamentSetupCanvas != null) _tournamentSetupCanvas.SetActive(false);
            if (_brawlSetupCanvas != null) _brawlSetupCanvas.SetActive(false);
        }

        private void ShowTournamentSetup()
        {
            MenuMusic.Play("tournament");
            _inGarage = false;
            _titleCanvas.SetActive(false);
            _garageCanvas.SetActive(false);
            HideSetupScreens();
            EnsureSetupPartyHook();
            _tournamentSetupCanvas.SetActive(true);
            RefreshTournamentSetup();
        }

        private void ShowCoopCampaignSetup()
        {
            _matchConfig.mode = BrawlGameMode.CoopCampaign;
            _matchConfig.campaignAct = Mathf.Clamp(_matchConfig.campaignAct, 0, CoopActStages.Length - 1);
            _matchConfig.stage = CoopActStages[_matchConfig.campaignAct];
            ShowBrawlSetup();
        }

        private void ShowBrawlSetup()
        {
            MenuMusic.Play("brawl");
            _inGarage = false;
            _titleCanvas.SetActive(false);
            _garageCanvas.SetActive(false);
            HideSetupScreens();
            EnsureSetupPartyHook();
            _brawlSetupCanvas.SetActive(true);
            if (_matchConfig.mode == BrawlGameMode.TournamentCampaign) _matchConfig.mode = BrawlGameMode.FreeForAll;
            _bMode.selected = _matchConfig.mode == BrawlGameMode.TeamBrawl ? 1
                : _matchConfig.mode == BrawlGameMode.CoopCampaign ? 2 : 0;
            _bMap.selected = Mathf.Max(0, Array.IndexOf(MapOrder, _matchConfig.stage));
            RefreshBrawlSetup();
        }

        // ================================================================ shared building blocks
        /// <summary>Left setup panel (wide, responsive) with a scaling vertical stack; returns the stack.</summary>
        private RectTransform BuildSetupShell(string canvasName, string title, string subtitle, Color accent, out GameObject canvasGo, float widthFraction)
        {
            var canvas = MenuUI.CreateCanvas(canvasName, 1);
            canvasGo = canvas.gameObject;
            var root = canvas.transform;

            var column = MenuUI.Panel(root, "SetupColumn", IronFaunaPalette.WithAlpha(IronFaunaPalette.UiPanel, 0.86f));
            MenuUI.Place(column.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(1100f, 0f));
            var rc = column.gameObject.AddComponent<ResponsiveColumn>();
            rc.widthFraction = widthFraction;
            rc.minWidth = 900f;
            rc.maxWidth = 1400f;
            var stripe = MenuUI.Panel(column.transform, "Edge", accent);
            MenuUI.Place(stripe.rectTransform, new Vector2(1f, 0f), Vector2.one, new Vector2(-8f, 0f), Vector2.zero);

            var viewport = MenuUI.NewRect(column.transform, "SetupViewport");
            MenuUI.Place(viewport, Vector2.zero, Vector2.one, new Vector2(64f, 36f), new Vector2(-48f, -44f));
            var content = MenuUI.NewRect(viewport, "SetupContent");
            MenuUI.VStack(content.gameObject, 10f, 0);
            var fitter = viewport.gameObject.AddComponent<FitContentToViewport>();
            fitter.content = content;
            fitter.Configure();

            var t = MenuUI.Label(content, title, 64, IronFaunaPalette.UiText, TextAnchor.LowerLeft, FontStyle.Bold);
            MenuUI.Size(t, 76f);
            MenuUI.Fit(t, 24, 0.98f);
            var barRow = MenuUI.NewRect(content, "Bar");
            MenuUI.Size(barRow, 8f);
            var bar = MenuUI.Panel(barRow, "AccentBar", accent);
            MenuUI.Place(bar.rectTransform, Vector2.zero, new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
            var sub = MenuUI.Label(content, subtitle, 22, IronFaunaPalette.UiAccent, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Size(sub, 34f);
            MenuUI.Fit(sub, 11, 0.98f);
            return content;
        }

        private static void SectionLabel(Transform parent, string text)
        {
            MenuUI.Spacer(parent, 10f);
            var l = MenuUI.Label(parent, text, 20, IronFaunaPalette.OrangeJointCore, TextAnchor.LowerLeft, FontStyle.Bold);
            MenuUI.Size(l, 28f);
            MenuUI.Fit(l, 11, 0.98f);
        }

        /// <summary>Horizontal row of option cards (title + small description).</summary>
        private static OptionGroup OptionRow(Transform parent, string[] titles, string[] subs, float height, Action<int> onPick)
        {
            var group = new OptionGroup();
            var row = MenuUI.NewRect(parent, "OptionRow");
            MenuUI.Size(row, height);
            var h = MenuUI.HStack(row.gameObject, 10f, 0);
            h.childForceExpandWidth = true;
            for (int i = 0; i < titles.Length; i++)
            {
                int idx = i;
                var btn = MenuUI.CreateButton(row, "", 22, IronFaunaPalette.UiButton, IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, () =>
                {
                    group.selected = idx;
                    group.Refresh();
                    onPick?.Invoke(idx);
                });
                MenuUI.Size(btn, height, 0f, 1f);
                var main = btn.GetComponentInChildren<Text>();
                main.text = titles[i];
                bool hasSub = subs != null && i < subs.Length && !string.IsNullOrEmpty(subs[i]);
                main.rectTransform.anchorMin = new Vector2(0f, hasSub ? 0.42f : 0f);
                main.rectTransform.anchorMax = Vector2.one;
                if (hasSub)
                {
                    var s = MenuUI.Label(btn.transform, subs[i], 14, IronFaunaPalette.UiTextDim, TextAnchor.UpperCenter, FontStyle.Bold);
                    MenuUI.Place(s.rectTransform, Vector2.zero, new Vector2(1f, 0.42f), new Vector2(8f, 4f), new Vector2(-8f, 0f));
                    MenuUI.Fit(s, 9);
                }
                var edge = MenuUI.Panel(btn.transform, "SelectEdge", IronFaunaPalette.UiTextDim);
                MenuUI.Place(edge.rectTransform, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 5f));
                group.buttons.Add(btn);
                group.edges.Add(edge);
                group.labels.Add(main);
            }
            group.Refresh();
            return group;
        }

        private static Button ActionButton(Transform parent, string label, Color normal, UnityEngine.Events.UnityAction action, float height = 70f)
        {
            var b = MenuUI.CreateButton(parent, label, 30, normal, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.UiText, action);
            MenuUI.Size(b, height);
            return b;
        }

        // ================================================================ TOURNAMENT setup
        private void BuildTournamentSetup()
        {
            var content = BuildSetupShell("TournamentSetupCanvas", "FIGHTING LEAGUES",
                "START BARE-FRAMED IN LEAGUE 1  //  CLEAR EACH LEAGUE TO UNLOCK NEW ARMOR TIERS & CRATES",
                IronFaunaPalette.CrimsonFront, out _tournamentSetupCanvas, 0.54f);

            SectionLabel(content, "SQUAD & PILOT  (MANAGE ONLINE FRIENDS IN TOP-RIGHT SQUAD BAR)");
            var tSqBox = MenuUI.Panel(content, "TourneySquadStatusBox", IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.92f));
            MenuUI.Size(tSqBox, 50f);
            var tSqAccent = MenuUI.Panel(tSqBox.transform, "Accent", IronFaunaPalette.CyanEnergy);
            MenuUI.Place(tSqAccent.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(5f, 0f));
            _tSquadStatus = MenuUI.Label(tSqBox.transform, "", 18, IronFaunaPalette.CyanEnergy, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(_tSquadStatus.rectTransform, Vector2.zero, Vector2.one, new Vector2(18f, 0f), new Vector2(-14f, 0f));
            MenuUI.Fit(_tSquadStatus, 11);

            _tPilotPickers = BuildPilotPickers(content);

            SectionLabel(content, "SELECT FIGHTING LEAGUE  (5 ROUNDS + BOSS PER LEAGUE)");
            var leagueRow = MenuUI.NewRect(content, "LeagueRow");
            MenuUI.Size(leagueRow, 175f);
            var gl = MenuUI.HStack(leagueRow.gameObject, 8f, 0);
            gl.childForceExpandWidth = true;
            _tLeagueButtons.Clear();
            _tLeagueEdges.Clear();
            _tLeagueTitles.Clear();
            _tLeagueSubs.Clear();
            for (int l = 0; l < IronFauna.Clamshell.LeagueProgression.LeagueCount; l++)
            {
                int capL = l;
                var def = IronFauna.Clamshell.LeagueProgression.Get(l);
                var btn = MenuUI.CreateButton(leagueRow, "", 18, IronFaunaPalette.UiButton, IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, () =>
                {
                    var pilot = IronFauna.Pilots.PilotStore.ForSlot(0);
                    if (!IronFauna.Clamshell.LeagueProgression.IsLeagueUnlocked(pilot, capL))
                    {
                        UiSfx.Back();
                        return;
                    }
                    _matchConfig.tournamentLeague = capL;
                    RefreshTournamentSetup();
                });
                MenuUI.Size(btn, 175f, 0f, 1f);
                var edge = MenuUI.Panel(btn.transform, "LeagueEdge", IronFauna.Clamshell.LeagueProgression.LeagueColor(capL));
                MenuUI.Place(edge.rectTransform, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 6f));
                edge.raycastTarget = false;

                var tLbl = MenuUI.Label(btn.transform, $"{def.shortCode}\n{def.name.Split(' ')[0]}", 22, IronFaunaPalette.UiText, TextAnchor.MiddleCenter, FontStyle.Bold);
                MenuUI.Place(tLbl.rectTransform, new Vector2(0f, 0.44f), Vector2.one, new Vector2(6f, 0f), new Vector2(-6f, -6f));
                MenuUI.Fit(tLbl, 12);

                var sLbl = MenuUI.Label(btn.transform, def.divisionTag, 13, IronFaunaPalette.UiTextDim, TextAnchor.UpperCenter, FontStyle.Bold);
                MenuUI.Place(sLbl.rectTransform, Vector2.zero, new Vector2(1f, 0.44f), new Vector2(6f, 10f), new Vector2(-6f, 0f));
                MenuUI.Fit(sLbl, 9);

                _tLeagueButtons.Add(btn);
                _tLeagueEdges.Add(edge);
                _tLeagueTitles.Add(tLbl);
                _tLeagueSubs.Add(sLbl);
            }

            var detailBox = MenuUI.Panel(content, "LeagueDetailBox", IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.92f));
            MenuUI.Size(detailBox, 118f);
            var dAccent = MenuUI.Panel(detailBox.transform, "DetailAccent", IronFaunaPalette.HazardYellow);
            MenuUI.Place(dAccent.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(6f, 0f));
            _tLeagueDetail = MenuUI.Label(detailBox.transform, "", 18, IronFaunaPalette.UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(_tLeagueDetail.rectTransform, Vector2.zero, Vector2.one, new Vector2(18f, 8f), new Vector2(-14f, -8f));
            MenuUI.Fit(_tLeagueDetail, 12);

            MenuUI.Spacer(content, 0f, flexible: true).GetComponent<LayoutElement>().minHeight = 10f;
            var startBtn = ActionButton(content, "ENTER LEAGUE", IronFaunaPalette.CrimsonFront, StartTournamentCampaign);
            _tStartBtnText = startBtn.GetComponentInChildren<Text>();
            ActionButton(content, "BACK", IronFaunaPalette.UiButton, ShowTitle, 56f);
            _tournamentSetupCanvas.SetActive(false);
        }

        private void RefreshTournamentSetup()
        {
            SyncConfigFromParty();
            var pilot = IronFauna.Pilots.PilotStore.ForSlot(0);
            int maxUnlocked = IronFauna.Clamshell.LeagueProgression.ActiveLeagueIndex(pilot);
            if (!IronFauna.Clamshell.LeagueProgression.IsLeagueUnlocked(pilot, _matchConfig.tournamentLeague))
                _matchConfig.tournamentLeague = maxUnlocked;

            if (_tSquadStatus != null)
            {
                _tSquadStatus.text = FormatSquadStatusBanner(out Color col);
                _tSquadStatus.color = col;
            }
            RefreshPilotPickers(_tPilotPickers);

            for (int l = 0; l < _tLeagueButtons.Count; l++)
            {
                var def = IronFauna.Clamshell.LeagueProgression.Get(l);
                bool unlocked = IronFauna.Clamshell.LeagueProgression.IsLeagueUnlocked(pilot, l);
                bool cleared = IronFauna.Clamshell.LeagueProgression.IsLeagueCleared(pilot, l);
                bool sel = l == _matchConfig.tournamentLeague;
                Color lc = IronFauna.Clamshell.LeagueProgression.LeagueColor(l);

                var btn = _tLeagueButtons[l];
                btn.interactable = unlocked;
                var cols = btn.colors;
                cols.normalColor = sel ? IronFaunaPalette.UiSelect : unlocked ? IronFaunaPalette.UiButton : IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.7f);
                cols.selectedColor = cols.normalColor;
                btn.colors = cols;
                _tLeagueEdges[l].color = sel ? IronFaunaPalette.HazardYellow : cleared ? IronFaunaPalette.UiStatusGood : unlocked ? lc : IronFaunaPalette.WithAlpha(IronFaunaPalette.UiTextDim, 0.2f);
                _tLeagueTitles[l].color = unlocked ? (sel ? IronFaunaPalette.HazardYellow : IronFaunaPalette.UiText) : IronFaunaPalette.UiTextDim;
                _tLeagueSubs[l].text = cleared ? $"{def.divisionTag}\n[CLEARED ✓]"
                    : unlocked ? $"{def.divisionTag}\n[OPEN]"
                    : $"LOCKED\nCLEAR L{l}";
                _tLeagueSubs[l].color = cleared ? IronFaunaPalette.UiStatusGood : unlocked ? IronFaunaPalette.CyanEnergy : IronFaunaPalette.UiStatusBad;
            }

            var activeDef = IronFauna.Clamshell.LeagueProgression.Get(_matchConfig.tournamentLeague);
            var myRank = IronFauna.Clamshell.MechRankSystem.EvaluatePilot(pilot);
            int curDiv = IronFauna.Clamshell.LeagueProgression.CurrentWeightDivision(pilot);
            string divLabel = IronFauna.Clamshell.LeagueProgression.WeightDivisionName(curDiv);
            if (_tLeagueDetail != null)
            {
                string nextRankHint = myRank.nextTierPower > 0
                    ? $"  (+{Mathf.Max(0, myRank.nextTierPower - myRank.powerRating)} PWR TO [{IronFauna.Clamshell.MechRankSystem.LetterFor(myRank.tier + 1)}])"
                    : "  (MAX RANK!)";
                string divUnlockNote = curDiv == 0
                    ? "WIN L5 APEX TO UNLOCK MIDDLEWEIGHT DIVISION & RESTART L1-L5 (BUY CHASSIS IN LOCKER -> FRAME)"
                    : curDiv == 1
                    ? "WIN L5 APEX TO UNLOCK HEAVYWEIGHT DIVISION & RESTART L1-L5 (BUY CHASSIS IN LOCKER -> FRAME)"
                    : "FINAL WEIGHT CLASS: WIN L5 APEX TO BECOME HEAVYWEIGHT GRAND CHAMPION!";
                _tLeagueDetail.text =
                    $"DIVISION: {divLabel}  //  BOT RANK: {myRank.Badge} · {myRank.powerRating} PWR{nextRankHint}  ({myRank.armorSlots}/18 PLATES)\n" +
                    $"• {divLabel} {activeDef.shortCode}: {activeDef.name} — {activeDef.unlockRewardSummary}\n" +
                    $"• CAREER PATH: {divUnlockNote}";
            }

            if (_tStartBtnText != null)
            {
                var party = IronFauna.Menu.Lobby.PartySession.Existing;
                int n = party != null && party.Online ? party.Members.Count : 1;
                string divShort = IronFauna.Clamshell.LeagueProgression.WeightDivisionShort(curDiv);
                _tStartBtnText.text = _matchConfig.netRole == BrawlNetRole.Host ? $"START [{divShort}] {activeDef.shortCode}: {activeDef.name} ({n}P)"
                    : _matchConfig.netRole == BrawlNetRole.Client ? "WAITING FOR SQUAD HOST..."
                    : $"ENTER [{divShort}] {activeDef.shortCode}: {activeDef.name}";
            }
        }

        // ================================================================ BRAWL & CO-OP CAMPAIGN setup
        private void BuildBrawlSetup()
        {
            var content = BuildSetupShell("BrawlSetupCanvas", "FIGHT  //  BRAWL & CO-OP",
                "PICK A MODE, AN ARENA OR CAMPAIGN ACT, AND WHO'S PLAYING",
                IronFaunaPalette.CyanEnergy, out _brawlSetupCanvas, 0.62f);

            SectionLabel(content, "MODE");
            _bMode = OptionRow(content,
                new[] { "8-PLAYER FREE-FOR-ALL", "4v4 SQUAD BRAWL", "7-ACT CO-OP CAMPAIGN" },
                new[] { "EVERY ROBOT FOR ITSELF", "TWO TEAMS OF FOUR", "ALLIES VS 7 ACTS + BOSSES" },
                82f, i =>
                {
                    _matchConfig.mode = i == 1 ? BrawlGameMode.TeamBrawl
                        : i == 2 ? BrawlGameMode.CoopCampaign
                        : BrawlGameMode.FreeForAll;
                    if (_matchConfig.mode == BrawlGameMode.CoopCampaign)
                    {
                        _matchConfig.campaignAct = Mathf.Clamp(_matchConfig.campaignAct, 0, CoopActStages.Length - 1);
                        _matchConfig.stage = CoopActStages[_matchConfig.campaignAct];
                        _bMap.selected = Mathf.Max(0, Array.IndexOf(MapOrder, _matchConfig.stage));
                    }
                    RefreshBrawlSetup();
                });

            // Campaign Act Selector (shown when Mode == CoopCampaign)
            var actRow = MenuUI.NewRect(content, "CoopActRow");
            MenuUI.Size(actRow, 48f);
            MenuUI.VStack(actRow.gameObject, 0f, 0);
            _bActRow = actRow.gameObject;
            _bActCycler = MenuUI.CreateCycler(actRow, "CAMPAIGN ACT", () => CycleCampaignAct(-1), () => CycleCampaignAct(1));

            SectionLabel(content, "ARENA");
            // map tiles (left) + big preview (right)
            var mapRow = MenuUI.NewRect(content, "MapRow");
            MenuUI.Size(mapRow, 310f);
            var tiles = MenuUI.NewRect(mapRow, "Tiles");
            MenuUI.Place(tiles, Vector2.zero, new Vector2(0.56f, 1f), Vector2.zero, new Vector2(-8f, 0f));
            var grid = tiles.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(124f, 94f);   // 15 stages: 5 x 3
            grid.spacing = new Vector2(6f, 6f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 5;
            _bMap = new OptionGroup();
            for (int i = 0; i < MapOrder.Length; i++)
            {
                int idx = i;
                var stage = MapOrder[i];
                var btn = MenuUI.CreateButton(tiles, "", 13, IronFaunaPalette.UiButton, IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, () =>
                {
                    _bMap.selected = idx;
                    _matchConfig.stage = MapOrder[idx];
                    if (_matchConfig.mode == BrawlGameMode.CoopCampaign)
                    {
                        int found = Array.IndexOf(CoopActStages, _matchConfig.stage);
                        if (found >= 0) _matchConfig.campaignAct = found;
                    }
                    _bMap.Refresh();
                    RefreshBrawlSetup();
                });
                var thumb = new GameObject("Thumb", typeof(RectTransform)).AddComponent<RawImage>();
                thumb.transform.SetParent(btn.transform, false);
                thumb.texture = BrawlStageLook.PreviewTexture(stage);
                thumb.raycastTarget = false;
                MenuUI.Place(thumb.rectTransform, new Vector2(0f, 0.26f), Vector2.one, new Vector2(4f, 0f), new Vector2(-4f, -4f));
                var label = btn.GetComponentInChildren<Text>();
                label.text = BrawlTerrain.StageName(stage);
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = new Vector2(1f, 0.26f);
                label.transform.SetAsLastSibling();
                var edge = MenuUI.Panel(btn.transform, "SelectEdge", IronFaunaPalette.UiTextDim);
                MenuUI.Place(edge.rectTransform, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 4f));
                _bMap.buttons.Add(btn);
                _bMap.edges.Add(edge);
                _bMap.labels.Add(label);
            }

            var previewPanel = MenuUI.Panel(mapRow, "Preview", IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.92f));
            MenuUI.Place(previewPanel.rectTransform, new Vector2(0.56f, 0f), Vector2.one, new Vector2(8f, 0f), Vector2.zero);
            _bPreview = new GameObject("PreviewImage", typeof(RectTransform)).AddComponent<RawImage>();
            _bPreview.transform.SetParent(previewPanel.transform, false);
            _bPreview.raycastTarget = false;
            MenuUI.Place(_bPreview.rectTransform, new Vector2(0f, 0.32f), Vector2.one, new Vector2(8f, 0f), new Vector2(-8f, -8f));
            _bPreviewName = MenuUI.Label(previewPanel.transform, "", 24, IronFaunaPalette.UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(_bPreviewName.rectTransform, new Vector2(0f, 0.20f), new Vector2(1f, 0.32f), new Vector2(12f, 0f), new Vector2(-8f, 0f));
            MenuUI.Fit(_bPreviewName, 12);
            _bPreviewBlurb = MenuUI.Label(previewPanel.transform, "", 14, IronFaunaPalette.UiTextDim, TextAnchor.UpperLeft, FontStyle.Bold);
            MenuUI.Place(_bPreviewBlurb.rectTransform, Vector2.zero, new Vector2(1f, 0.20f), new Vector2(12f, 6f), new Vector2(-8f, 0f));

            SectionLabel(content, "SQUAD & PILOT  (MANAGE ONLINE FRIENDS IN TOP-RIGHT SQUAD BAR)");
            var bSqBox = MenuUI.Panel(content, "BrawlSquadStatusBox", IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.92f));
            MenuUI.Size(bSqBox, 48f);
            var bSqAccent = MenuUI.Panel(bSqBox.transform, "Accent", IronFaunaPalette.CyanEnergy);
            MenuUI.Place(bSqAccent.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(5f, 0f));
            _bSquadStatus = MenuUI.Label(bSqBox.transform, "", 18, IronFaunaPalette.CyanEnergy, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(_bSquadStatus.rectTransform, Vector2.zero, Vector2.one, new Vector2(18f, 0f), new Vector2(-14f, 0f));
            MenuUI.Fit(_bSquadStatus, 11);

            _bPilotPickers = BuildPilotPickers(content);

            _bSummary = MenuUI.Label(content, "", 18, IronFaunaPalette.UiAccent, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Size(_bSummary, 30f);
            MenuUI.Fit(_bSummary, 10, 0.98f);

            MenuUI.Spacer(content, 0f, flexible: true).GetComponent<LayoutElement>().minHeight = 8f;
            var bStart = ActionButton(content, "START FIGHT", IronFaunaPalette.CrimsonFront, StartBrawl);
            _bStartBtnText = bStart.GetComponentInChildren<Text>();
            ActionButton(content, "BACK", IronFaunaPalette.UiButton, ShowTitle, 56f);
            _brawlSetupCanvas.SetActive(false);
        }

        private void CycleCampaignAct(int delta)
        {
            int n = CoopActStages.Length;
            _matchConfig.campaignAct = ((_matchConfig.campaignAct + delta) % n + n) % n;
            _matchConfig.stage = CoopActStages[_matchConfig.campaignAct];
            _bMap.selected = Mathf.Max(0, Array.IndexOf(MapOrder, _matchConfig.stage));
            RefreshBrawlSetup();
        }

        private static InputField BuildInputField(Transform parent, string value)
        {
            var rt = MenuUI.NewRect(parent, "InputField");
            var bg = rt.gameObject.AddComponent<Image>();
            bg.color = IronFaunaPalette.DarkIron;
            var field = rt.gameObject.AddComponent<InputField>();
            var text = MenuUI.Label(rt, "", 20, IronFaunaPalette.UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(text.rectTransform, Vector2.zero, Vector2.one, new Vector2(12f, 2f), new Vector2(-12f, -2f));
            text.supportRichText = false;
            var ph = MenuUI.Label(rt, "JOIN CODE OR IP (E.G. K7QX2M OR 192.168.1.5)", 17, IronFaunaPalette.UiTextDim, TextAnchor.MiddleLeft, FontStyle.Italic);
            MenuUI.Place(ph.rectTransform, Vector2.zero, Vector2.one, new Vector2(12f, 2f), new Vector2(-12f, -2f));
            MenuUI.Fit(ph, 10);
            field.textComponent = text;
            field.placeholder = ph;
            field.targetGraphic = bg;
            field.characterLimit = 48;
            field.characterValidation = InputField.CharacterValidation.None;
            field.text = value;
            return field;
        }

        // ---------------------------------------------------------------- per-player pilot pickers
        private sealed class PilotPicker { public GameObject root; public Text value; }
        private List<PilotPicker> _tPilotPickers, _bPilotPickers;

        private List<PilotPicker> BuildPilotPickers(Transform parent)
        {
            var list = new List<PilotPicker>();
            var row = MenuUI.NewRect(parent, "PilotPickers");
            MenuUI.Size(row, 50f);
            var h = MenuUI.HStack(row.gameObject, 10f, 0);
            h.childForceExpandWidth = true;
            for (int slot = 0; slot < 4; slot++)
            {
                int s = slot;
                var cell = MenuUI.Panel(row, "Pilot_P" + (slot + 1), IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.9f));
                MenuUI.Size(cell, 50f, 0f, 1f);
                var prev = MenuUI.CreateButton(cell.transform, "<", 20, IronFaunaPalette.UiButton, IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, () => CycleSlotPilot(s, -1));
                MenuUI.Place((RectTransform)prev.transform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(36f, 0f));
                var next = MenuUI.CreateButton(cell.transform, ">", 20, IronFaunaPalette.UiButton, IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, () => CycleSlotPilot(s, 1));
                MenuUI.Place((RectTransform)next.transform, new Vector2(1f, 0f), Vector2.one, new Vector2(-36f, 0f), Vector2.zero);
                var val = MenuUI.Label(cell.transform, "", 17, IronFaunaPalette.UiText, TextAnchor.MiddleCenter, FontStyle.Bold);
                MenuUI.Place(val.rectTransform, Vector2.zero, Vector2.one, new Vector2(40f, 0f), new Vector2(-40f, 0f));
                MenuUI.Fit(val, 9);
                list.Add(new PilotPicker { root = cell.gameObject, value = val });
            }
            return list;
        }

        private void CycleSlotPilot(int slot, int d)
        {
            int n = IronFauna.Pilots.PilotStore.Count;
            int cur = IronFauna.Pilots.PilotStore.SlotPilotIndex(slot);
            if (cur < 0) cur = 0;
            IronFauna.Pilots.PilotStore.SetSlotPilot(slot, ((cur + d) % n + n) % n);
            RefreshPilotPickers(_tPilotPickers);
            RefreshPilotPickers(_bPilotPickers);
        }

        private void RefreshPilotPickers(List<PilotPicker> pickers)
        {
            if (pickers == null) return;
            for (int slot = 0; slot < pickers.Count; slot++)
            {
                bool on = slot < _matchConfig.localPlayers;
                pickers[slot].root.SetActive(on);
                if (!on) continue;
                var p = IronFauna.Pilots.PilotStore.ForSlot(slot);
                pickers[slot].value.text = p != null ? $"P{slot + 1}: {p.name}  (LV {p.Level})" : $"P{slot + 1}: PRESET ROBOT";
            }
        }

        private void RefreshBrawlSetup()
        {
            if (_bMode == null) return;
            SyncConfigFromParty();
            _bMode.Refresh();
            _bMap.Refresh();

            if (_bSquadStatus != null)
            {
                _bSquadStatus.text = FormatSquadStatusBanner(out Color col);
                _bSquadStatus.color = col;
            }

            bool isCoop = _matchConfig.mode == BrawlGameMode.CoopCampaign;
            if (_bActRow != null) _bActRow.SetActive(isCoop);
            if (isCoop && _bActCycler != null)
            {
                int act = Mathf.Clamp(_matchConfig.campaignAct, 0, CoopActLabels.Length - 1);
                _matchConfig.stage = CoopActStages[act];
                _bMap.selected = Mathf.Max(0, Array.IndexOf(MapOrder, _matchConfig.stage));
                _bMap.Refresh();
                int best = PlayerPrefs.GetInt("IronFauna.CoopMaxAct", 0);
                string clr = act <= best ? "" : " [NEW]";
                _bActCycler.Value.text = CoopActLabels[act] + clr;
            }

            var stage = MapOrder[Mathf.Clamp(_bMap.selected, 0, MapOrder.Length - 1)];
            _matchConfig.stage = stage;
            if (_bPreview != null) _bPreview.texture = BrawlStageLook.PreviewTexture(stage);
            if (_bPreviewName != null) _bPreviewName.text = isCoop ? CoopActLabels[Mathf.Clamp(_matchConfig.campaignAct, 0, CoopActLabels.Length - 1)] : BrawlTerrain.StageName(stage);
            if (_bPreviewBlurb != null) _bPreviewBlurb.text = MapBlurb(stage);
            RefreshPilotPickers(_bPilotPickers);

            var party = IronFauna.Menu.Lobby.PartySession.Existing;
            int squadCount = party != null && party.Online ? party.Members.Count : 1;
            if (_bStartBtnText != null)
            {
                _bStartBtnText.text = _matchConfig.netRole == BrawlNetRole.Host ? $"START ONLINE MATCH ({squadCount}P)"
                    : _matchConfig.netRole == BrawlNetRole.Client ? "WAITING FOR SQUAD HOST..."
                    : isCoop ? "START CO-OP CAMPAIGN"
                    : "START FIGHT";
            }

            string mode = isCoop ? $"7-ACT CO-OP CAMPAIGN (ACT {_matchConfig.campaignAct + 1}/7)"
                : _matchConfig.mode == BrawlGameMode.TeamBrawl ? "4v4 SQUAD BRAWL"
                : "8P FREE-FOR-ALL";
            string net = _matchConfig.netRole == BrawlNetRole.Host ? $"ONLINE SQUAD ({squadCount}P)"
                : _matchConfig.netRole == BrawlNetRole.Client ? "IN SQUAD (HOST STARTS)"
                : "OFFLINE / SOLO";
            if (_bSummary != null) _bSummary.text = $"{mode}  //  {BrawlTerrain.StageName(stage)}  //  {net}";
        }
    }
}
