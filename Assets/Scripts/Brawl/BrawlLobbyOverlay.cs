using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using IronFauna.Core;
using IronFauna.Menu;

namespace IronFauna.Brawl
{
    /// <summary>
    /// Full-screen Online Waiting Lobby overlay built with MenuUI + IronFaunaPalette.
    /// Shows the live connected players roster (1-8 slots), ready status, live join/leave activity feed,
    /// room join code / direct IP with one-click copy, and host match controls before a match starts.
    /// </summary>
    public sealed class BrawlLobbyOverlay
    {
        public sealed class LobbyPlayerEntry
        {
            public string name;
            public int level;
            public string weightTag;
            public string paintName;
            public bool isHost;
            public bool isReady;
            public int clientId;
        }

        public sealed class LobbyViewState
        {
            public bool isHost;
            public bool roomReady;
            public bool failed;
            public bool isDirectFallback;
            public string joinCode = "";
            public string statusText = "";
            public string directHint = "";
            public BrawlGameMode mode;
            public BrawlStageId stage;
            public int campaignAct;
            public bool localReady;
            public int localClientId = -1;
            public string waitingBanner = "";
            public readonly List<LobbyPlayerEntry> players = new List<LobbyPlayerEntry>();
            public readonly List<string> notifications = new List<string>();
        }

        private Canvas _canvas;
        private Transform _contentRoot;
        private Text _codeLabel;
        private Button _copyBtn;
        private Text _copyBtnLabel;
        private Text _connBadgeText;
        private Image _connBadgeBg;
        private Button _startBtn;
        private Text _startBtnLabel;
        private Text _hintLabel;

        public bool IsVisible => _canvas != null && _canvas.gameObject.activeSelf;

        public void Build(Transform parent)
        {
            MenuUI.EnsureEventSystem();
            _canvas = MenuUI.CreateCanvas("OnlineLobbyCanvas", 25);
            _canvas.transform.SetParent(parent, false);
            _contentRoot = _canvas.transform;
            _canvas.gameObject.SetActive(false);
        }

        public void Hide()
        {
            if (_canvas != null) _canvas.gameObject.SetActive(false);
        }

        public void Show(
            LobbyViewState state,
            Action<int> onCycleMode,
            Action<int> onCycleArenaOrAct,
            UnityAction onStartMatch,
            UnityAction onToggleReady,
            UnityAction onOpenGarage,
            UnityAction onOpenPilots,
            UnityAction onLeave,
            UnityAction onForceStart = null)
        {
            if (_canvas == null || state == null) return;

            for (int i = _contentRoot.childCount - 1; i >= 0; i--)
                UnityEngine.Object.Destroy(_contentRoot.GetChild(i).gameObject);

            _canvas.gameObject.SetActive(true);
            _startBtn = null;
            _startBtnLabel = null;
            _hintLabel = null;

            // Backdrop
            var bg = MenuUI.Panel(_contentRoot, "LobbyBackdrop", IronFaunaPalette.WithAlpha(IronFaunaPalette.StudioBackdrop, 0.95f));
            MenuUI.Fill(bg.rectTransform);

            // Header Bar
            var header = MenuUI.Panel(_contentRoot, "LobbyHeader", IronFaunaPalette.WithAlpha(IronFaunaPalette.UiPanel, 0.96f));
            MenuUI.Place(header.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -110f), Vector2.zero);
            var headerRule = MenuUI.Panel(header.transform, "HeaderRule", state.isHost ? IronFaunaPalette.CyanEnergy : IronFaunaPalette.OrangeJointCore);
            MenuUI.Place(headerRule.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 5f));

            string modeLabel = ModeDisplayName(state.mode);
            var title = MenuUI.Label(header.transform, $"ONLINE WAITING LOBBY  //  {modeLabel}", 40, IronFaunaPalette.UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(title.rectTransform, new Vector2(0f, 0f), new Vector2(0.56f, 1f), new Vector2(40f, 6f), Vector2.zero);
            MenuUI.Fit(title, 18);

            // Top-right join code + copy button
            var codePanel = MenuUI.Panel(header.transform, "JoinCodePanel", IronFaunaPalette.DarkIron);
            MenuUI.Place(codePanel.rectTransform, new Vector2(0.57f, 0.14f), new Vector2(0.87f, 0.86f), Vector2.zero, new Vector2(-10f, 0f));
            string codePrefix = state.isDirectFallback ? "DIRECT IP: " : "JOIN CODE: ";
            string codeVal = string.IsNullOrEmpty(state.joinCode) ? (state.failed ? "UNAVAILABLE" : "GENERATING...") : state.joinCode;
            _codeLabel = MenuUI.Label(codePanel.transform, codePrefix + codeVal, 24, IronFaunaPalette.HazardYellow, TextAnchor.MiddleCenter, FontStyle.Bold);
            MenuUI.Fill(_codeLabel.rectTransform);
            MenuUI.Fit(_codeLabel, 11);

            var copyBtn = MenuUI.CreateButton(header.transform, "COPY CODE", 20, IronFaunaPalette.UiSelect, IronFaunaPalette.CyanEnergy, IronFaunaPalette.UiText, () =>
            {
                if (!string.IsNullOrEmpty(state.joinCode))
                {
                    GUIUtility.systemCopyBuffer = state.joinCode;
                    if (_copyBtnLabel != null) _copyBtnLabel.text = "COPIED!";
                }
            });
            MenuUI.Place((RectTransform)copyBtn.transform, new Vector2(0.87f, 0.14f), new Vector2(0.98f, 0.86f), Vector2.zero, Vector2.zero);
            _copyBtn = copyBtn;
            _copyBtnLabel = copyBtn.GetComponentInChildren<Text>();
            copyBtn.interactable = !string.IsNullOrEmpty(state.joinCode);

            // Left / Center Panel: 8-Slot Roster + Live Activity Feed (x: 0.02..0.64)
            var leftPanel = MenuUI.Panel(_contentRoot, "RosterPanel", IronFaunaPalette.WithAlpha(IronFaunaPalette.UiPanel, 0.90f));
            MenuUI.Place(leftPanel.rectTransform, new Vector2(0.02f, 0.11f), new Vector2(0.64f, 0.89f), Vector2.zero, Vector2.zero);
            var leftRule = MenuUI.Panel(leftPanel.transform, "RosterRule", IronFaunaPalette.UiSelect);
            MenuUI.Place(leftRule.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -4f), Vector2.zero);

            // Roster Header & Connection Pill
            int count = state.players.Count;
            var rHeader = MenuUI.Label(leftPanel.transform, $"CONNECTED PLAYERS  ({count} / 8)", 26, IronFaunaPalette.CyanEnergy, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(rHeader.rectTransform, new Vector2(0.025f, 0.90f), new Vector2(0.55f, 0.98f), Vector2.zero, Vector2.zero);
            MenuUI.Fit(rHeader, 14);

            Color pillCol = state.failed ? IronFaunaPalette.CrimsonFront
                : state.roomReady ? IronFaunaPalette.UiStatusGood
                : IronFaunaPalette.OrangeJointCore;
            _connBadgeBg = MenuUI.Panel(leftPanel.transform, "ConnBadge", IronFaunaPalette.WithAlpha(pillCol, 0.28f));
            MenuUI.Place(_connBadgeBg.rectTransform, new Vector2(0.56f, 0.91f), new Vector2(0.975f, 0.97f), Vector2.zero, Vector2.zero);
            _connBadgeText = MenuUI.Label(_connBadgeBg.transform, FormatConnStatus(state), 16, pillCol, TextAnchor.MiddleCenter, FontStyle.Bold);
            MenuUI.Fill(_connBadgeText.rectTransform);
            MenuUI.Fit(_connBadgeText, 9);

            // 8 Roster Rows (y: 0.25..0.89)
            bool tournament = state.mode == BrawlGameMode.TournamentCampaign;
            float topY = 0.89f;
            float rowH = 0.072f;
            float gapY = 0.007f;
            for (int i = 0; i < 8; i++)
            {
                float y1 = topY - i * (rowH + gapY);
                float y0 = y1 - rowH;
                var entry = i < count ? state.players[i] : null;
                bool isLocalRow = entry != null && ((state.isHost && i == 0) || (!state.isHost && state.localClientId >= 0 && entry.clientId == state.localClientId));
                BuildRosterRow(leftPanel.transform, i, entry, tournament, isLocalRow, onOpenGarage, y0, y1);
            }

            // Live Notification Feed (y: 0.02..0.23)
            var feedPanel = MenuUI.Panel(leftPanel.transform, "ActivityFeed", IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.92f));
            MenuUI.Place(feedPanel.rectTransform, new Vector2(0.02f, 0.02f), new Vector2(0.98f, 0.23f), Vector2.zero, Vector2.zero);
            var feedAccent = MenuUI.Panel(feedPanel.transform, "FeedEdge", IronFaunaPalette.HazardYellow);
            MenuUI.Place(feedAccent.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(5f, 0f));

            var feedTitle = MenuUI.Label(feedPanel.transform, "LOBBY NOTIFICATIONS & ACTIVITY FEED", 15, IronFaunaPalette.HazardYellow, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(feedTitle.rectTransform, new Vector2(0.02f, 0.78f), new Vector2(0.98f, 0.98f), Vector2.zero, Vector2.zero);

            int feedCount = state.notifications.Count;
            int shown = 0;
            for (int i = Mathf.Max(0, feedCount - 4); i < feedCount; i++)
            {
                bool newest = i == feedCount - 1;
                var line = MenuUI.Label(feedPanel.transform, state.notifications[i], 15, newest ? IronFaunaPalette.CyanEnergy : IronFaunaPalette.UiTextDim, TextAnchor.MiddleLeft, newest ? FontStyle.Bold : FontStyle.Normal);
                float ly1 = 0.76f - shown * 0.18f;
                MenuUI.Place(line.rectTransform, new Vector2(0.02f, ly1 - 0.17f), new Vector2(0.98f, ly1), Vector2.zero, Vector2.zero);
                MenuUI.Fit(line, 9);
                shown++;
            }

            // Right Panel: Match Setup & Controls (x: 0.66..0.98)
            var rightPanel = MenuUI.Panel(_contentRoot, "ControlPanel", IronFaunaPalette.WithAlpha(IronFaunaPalette.UiPanel, 0.92f));
            MenuUI.Place(rightPanel.rectTransform, new Vector2(0.66f, 0.11f), new Vector2(0.98f, 0.89f), Vector2.zero, Vector2.zero);
            var rightRule = MenuUI.Panel(rightPanel.transform, "ControlRule", state.isHost ? IronFaunaPalette.CrimsonFront : IronFaunaPalette.HazardYellow);
            MenuUI.Place(rightRule.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -5f), Vector2.zero);

            var stack = MenuUI.NewRect(rightPanel.transform, "ControlStack");
            MenuUI.Place(stack, Vector2.zero, Vector2.one, new Vector2(24f, 22f), new Vector2(-24f, -22f));
            MenuUI.VStack(stack.gameObject, 10f, 0);

            var ctrlHdr = MenuUI.Label(stack, state.isHost ? "HOST CONTROLS" : "JOINED SESSION", 26, state.isHost ? IronFaunaPalette.OrangeJointCore : IronFaunaPalette.CyanEnergy, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Size(ctrlHdr, 38f);

            var rule1 = MenuUI.Panel(stack, "Rule1", IronFaunaPalette.UiSelect);
            MenuUI.Size(rule1, 3f);

            if (state.isHost)
            {
                var modeCycler = MenuUI.CreateCycler(stack, "MODE", () => onCycleMode?.Invoke(-1), () => onCycleMode?.Invoke(1));
                modeCycler.Value.text = modeLabel;

                if (state.mode == BrawlGameMode.CoopCampaign)
                {
                    var actCycler = MenuUI.CreateCycler(stack, "ACT", () => onCycleArenaOrAct?.Invoke(-1), () => onCycleArenaOrAct?.Invoke(1));
                    actCycler.Value.text = $"ACT {state.campaignAct + 1}: {BrawlTerrain.StageName(state.stage)}";
                }
                else if (state.mode != BrawlGameMode.TournamentCampaign)
                {
                    var stageCycler = MenuUI.CreateCycler(stack, "ARENA", () => onCycleArenaOrAct?.Invoke(-1), () => onCycleArenaOrAct?.Invoke(1));
                    stageCycler.Value.text = BrawlTerrain.StageName(state.stage);
                }
                else
                {
                    var tourneyNote = MenuUI.Label(stack, "FORMAT: 5-LEAGUE CHAMPIONSHIP (BARE FRAMES TO MYTHIC — NEW PARTS UNLOCK EACH LEAGUE!)", 16, IronFaunaPalette.UiAccent, TextAnchor.MiddleLeft, FontStyle.Bold);
                    MenuUI.Size(tourneyNote, 48f);
                }
            }
            else
            {
                var cMode = MenuUI.Label(stack, $"MODE:   {modeLabel}", 22, IronFaunaPalette.UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
                MenuUI.Size(cMode, 34f);
                MenuUI.Fit(cMode, 11);

                string arenaTxt = state.mode == BrawlGameMode.CoopCampaign
                    ? $"MISSION:  ACT {state.campaignAct + 1} · {BrawlTerrain.StageName(state.stage)}"
                    : state.mode == BrawlGameMode.TournamentCampaign
                    ? "FORMAT:   10-ROUND ONLINE TOURNAMENT"
                    : $"ARENA:    {BrawlTerrain.StageName(state.stage)}";
                var cArena = MenuUI.Label(stack, arenaTxt, 19, IronFaunaPalette.UiAccent, TextAnchor.MiddleLeft, FontStyle.Bold);
                MenuUI.Size(cArena, 32f);
                MenuUI.Fit(cArena, 10);

                if (!string.IsNullOrEmpty(state.waitingBanner))
                {
                    var waitBox = MenuUI.Panel(stack, "WaitingBox", IronFaunaPalette.WithAlpha(IronFaunaPalette.HazardYellow, 0.16f));
                    MenuUI.Size(waitBox, 64f);
                    var waitTxt = MenuUI.Label(waitBox.transform, state.waitingBanner, 17, IronFaunaPalette.HazardYellow, TextAnchor.MiddleCenter, FontStyle.Bold);
                    MenuUI.Fill(waitTxt.rectTransform);
                    MenuUI.Fit(waitTxt, 10);
                }
            }

            // Instructions / Direct UDP Fallback hint
            string hintBody = !string.IsNullOrEmpty(state.directHint)
                ? state.directHint
                : state.isHost
                    ? "SHARE THE JOIN CODE AT THE TOP RIGHT WITH YOUR FRIENDS.\n\nPLAYERS APPEAR IN THE ROSTER AS SOON AS THEY CONNECT."
                    : "CLICK READY UP TO NOTIFY THE HOST YOU ARE READY.\n\nTHE MATCH LAUNCHES AUTOMATICALLY WHEN THE HOST STARTS.";
            Color hintColor = !string.IsNullOrEmpty(state.directHint) ? IronFaunaPalette.HazardYellow : IronFaunaPalette.UiTextDim;
            _hintLabel = MenuUI.Label(stack, hintBody, 15, hintColor, TextAnchor.UpperLeft, FontStyle.Bold);
            MenuUI.Size(_hintLabel, 90f);

            var garageBtn = MenuUI.CreateButton(stack, "CUSTOMIZE ROBOT  //  GARAGE", 20, IronFaunaPalette.UiSelect, IronFaunaPalette.CyanEnergy, IronFaunaPalette.UiText, onOpenGarage);
            MenuUI.Size(garageBtn, 52f);

            var pilotsBtn = MenuUI.CreateButton(stack, "PILOTS & UPGRADES  //  CHIPS", 18, IronFaunaPalette.UiButton, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.UiText, onOpenPilots);
            MenuUI.Size(pilotsBtn, 44f);

            MenuUI.Spacer(stack, 0f, flexible: true).GetComponent<LayoutElement>().minHeight = 4f;

            if (state.isHost)
            {
                if (!string.IsNullOrEmpty(state.waitingBanner))
                {
                    var hostWait = MenuUI.Panel(stack, "HostRoundBanner", IronFaunaPalette.WithAlpha(IronFaunaPalette.HazardYellow, 0.16f));
                    MenuUI.Size(hostWait, 54f);
                    var hwTxt = MenuUI.Label(hostWait.transform, state.waitingBanner, 16, IronFaunaPalette.HazardYellow, TextAnchor.MiddleCenter, FontStyle.Bold);
                    MenuUI.Fill(hwTxt.rectTransform);
                    MenuUI.Fit(hwTxt, 10);
                }

                int readyCount = 0;
                foreach (var p in state.players) if (p.isReady) readyCount++;
                bool allReady = count <= 1 || readyCount >= count;
                string startLabel = !state.roomReady
                    ? "OPENING ROOM..."
                    : state.mode == BrawlGameMode.TournamentCampaign
                        ? "OPEN TOURNAMENT BRACKET"
                        : count > 1
                            ? (allReady ? $"ALL READY ({readyCount}/{count}) — START MATCH!" : $"WAITING FOR READY ({readyCount}/{count})")
                            : "START MATCH (WITH BOTS)";

                Color startBg = allReady ? IronFaunaPalette.CrimsonFront : IronFaunaPalette.Lerp(IronFaunaPalette.UiButton, IronFaunaPalette.OrangeJointCore, 0.45f);
                _startBtn = MenuUI.CreateButton(stack, startLabel, 22, startBg, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.UiText, onStartMatch);
                MenuUI.Size(_startBtn, 64f);
                _startBtnLabel = _startBtn.GetComponentInChildren<Text>();
                if (_startBtnLabel != null) MenuUI.Fit(_startBtnLabel, 12);
                _startBtn.interactable = state.roomReady;

                if (state.roomReady && count > 1 && !allReady && state.mode != BrawlGameMode.TournamentCampaign && onForceStart != null)
                {
                    var forceBtn = MenuUI.CreateButton(stack, "FORCE START (SKIP READY)", 15, IronFaunaPalette.UiButton, IronFaunaPalette.CrimsonFront, IronFaunaPalette.UiTextDim, onForceStart);
                    MenuUI.Size(forceBtn, 36f);
                }
            }
            else
            {
                string rText = state.localReady ? "READY ✓  (CLICK TO UNREADY)" : "READY UP";
                Color rCol = state.localReady ? IronFaunaPalette.UiStatusGood : IronFaunaPalette.UiSelect;
                var readyBtn = MenuUI.CreateButton(stack, rText, 22, rCol, IronFaunaPalette.CyanEnergy, state.localReady ? IronFaunaPalette.DarkIron : IronFaunaPalette.UiText, onToggleReady);
                MenuUI.Size(readyBtn, 68f);
                readyBtn.interactable = state.roomReady;
                _startBtn = readyBtn;
                _startBtnLabel = readyBtn.GetComponentInChildren<Text>();
            }

            var leaveBtn = MenuUI.CreateButton(stack, state.isHost ? "CLOSE ROOM  //  MAIN MENU" : "LEAVE LOBBY", 20, IronFaunaPalette.UiButton, IronFaunaPalette.CrimsonFront, IronFaunaPalette.UiText, onLeave);
            MenuUI.Size(leaveBtn, 56f);

            // Footer bar
            var footer = MenuUI.Panel(_contentRoot, "LobbyFooter", IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.92f));
            MenuUI.Place(footer.rectTransform, new Vector2(0.02f, 0.02f), new Vector2(0.98f, 0.09f), Vector2.zero, Vector2.zero);
            var footerTxt = MenuUI.Label(footer.transform,
                state.isHost
                    ? "TIP: WHILE FIGHTING, OPEN PAUSE (ESC) TO RETURN EVERYONE TO THIS LOBBY OR SHARE YOUR CODE ANYTIME."
                    : "YOUR SAVED PILOT LOADOUT, UPGRADES & CHIPS ARE SENT TO THE HOST AUTOMATICALLY.",
                17, IronFaunaPalette.UiAccent, TextAnchor.MiddleCenter, FontStyle.Bold);
            MenuUI.Fill(footerTxt.rectTransform);
            MenuUI.Fit(footerTxt, 10);
        }

        public void UpdateConnectionStatus(LobbyViewState state)
        {
            if (_canvas == null || !_canvas.gameObject.activeSelf || state == null) return;
            if (_codeLabel != null)
            {
                string prefix = state.isDirectFallback ? "DIRECT IP: " : "JOIN CODE: ";
                _codeLabel.text = prefix + (string.IsNullOrEmpty(state.joinCode) ? (state.failed ? "UNAVAILABLE" : "GENERATING...") : state.joinCode);
            }
            if (_connBadgeText != null) _connBadgeText.text = FormatConnStatus(state);
            if (_connBadgeBg != null)
            {
                Color pillCol = state.failed ? IronFaunaPalette.CrimsonFront
                    : state.roomReady ? IronFaunaPalette.UiStatusGood
                    : IronFaunaPalette.OrangeJointCore;
                _connBadgeBg.color = IronFaunaPalette.WithAlpha(pillCol, 0.28f);
                if (_connBadgeText != null) _connBadgeText.color = pillCol;
            }
            if (_hintLabel != null && !string.IsNullOrEmpty(state.directHint))
            {
                _hintLabel.text = state.directHint;
                _hintLabel.color = IronFaunaPalette.HazardYellow;
            }
            if (_startBtn != null) _startBtn.interactable = state.roomReady;
            if (_copyBtn != null) _copyBtn.interactable = !string.IsNullOrEmpty(state.joinCode);
        }

        private static void BuildRosterRow(Transform parent, int index, LobbyPlayerEntry entry, bool tournament, bool isLocalRow, UnityAction onOpenGarage, float y0, float y1)
        {
            bool occupied = entry != null;
            Color bg = occupied
                ? IronFaunaPalette.Lerp(IronFaunaPalette.DarkIron, entry.isHost ? IronFaunaPalette.UiSelect : IronFaunaPalette.CyanEnergy, 0.14f)
                : IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.45f);

            var row = MenuUI.Panel(parent, "Slot_" + (index + 1), bg);
            MenuUI.Place(row.rectTransform, new Vector2(0.02f, y0), new Vector2(0.98f, y1), Vector2.zero, Vector2.zero);

            Color stripeCol = !occupied ? IronFaunaPalette.WithAlpha(IronFaunaPalette.UiTextDim, 0.25f)
                : entry.isHost ? IronFaunaPalette.CyanEnergy
                : entry.isReady ? IronFaunaPalette.UiStatusGood
                : IronFaunaPalette.HazardYellow;
            var stripe = MenuUI.Panel(row.transform, "Stripe", stripeCol);
            MenuUI.Place(stripe.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(6f, 0f));

            var num = MenuUI.Label(row.transform, (index + 1).ToString(), 22, occupied ? IronFaunaPalette.UiText : IronFaunaPalette.UiTextDim, TextAnchor.MiddleCenter, FontStyle.Bold);
            MenuUI.Place(num.rectTransform, new Vector2(0.01f, 0f), new Vector2(0.07f, 1f), Vector2.zero, Vector2.zero);

            if (!occupied)
            {
                string emptyLabel = tournament ? "OPEN CO-OP SLOT" : "OPEN SLOT  //  BOT FILL";
                var empty = MenuUI.Label(row.transform, emptyLabel, 17, IronFaunaPalette.WithAlpha(IronFaunaPalette.UiTextDim, 0.65f), TextAnchor.MiddleLeft, FontStyle.Italic);
                MenuUI.Place(empty.rectTransform, new Vector2(0.08f, 0f), new Vector2(0.95f, 1f), Vector2.zero, Vector2.zero);
                return;
            }

            float nameMaxX = isLocalRow ? 0.56f : 0.72f;
            var nameLbl = MenuUI.Label(row.transform, $"{entry.name}   (LV {Mathf.Max(1, entry.level)})", 21, IronFaunaPalette.UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(nameLbl.rectTransform, new Vector2(0.08f, 0.44f), new Vector2(nameMaxX, 0.98f), Vector2.zero, Vector2.zero);
            MenuUI.Fit(nameLbl, 11);

            string detail = $"{entry.weightTag} FRAME  ·  {entry.paintName}";
            var detLbl = MenuUI.Label(row.transform, detail, 14, IronFaunaPalette.UiTextDim, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(detLbl.rectTransform, new Vector2(0.08f, 0.04f), new Vector2(nameMaxX, 0.46f), Vector2.zero, Vector2.zero);
            MenuUI.Fit(detLbl, 9);

            if (isLocalRow && onOpenGarage != null)
            {
                var editBtn = MenuUI.CreateButton(row.transform, "GARAGE", 14, IronFaunaPalette.UiButton, IronFaunaPalette.CyanEnergy, IronFaunaPalette.CyanEnergy, onOpenGarage);
                MenuUI.Place((RectTransform)editBtn.transform, new Vector2(0.58f, 0.16f), new Vector2(0.73f, 0.84f), Vector2.zero, Vector2.zero);
            }

            string badgeStr = entry.isHost ? "HOST" : entry.isReady ? "READY ✓" : "WAITING";
            Color badgeTextCol = entry.isHost ? IronFaunaPalette.DarkIron : entry.isReady ? IronFaunaPalette.DarkIron : IronFaunaPalette.UiText;
            var badge = MenuUI.Panel(row.transform, "StatusBadge", stripeCol);
            MenuUI.Place(badge.rectTransform, new Vector2(0.75f, 0.16f), new Vector2(0.98f, 0.84f), Vector2.zero, Vector2.zero);
            var bTxt = MenuUI.Label(badge.transform, badgeStr, 15, badgeTextCol, TextAnchor.MiddleCenter, FontStyle.Bold);
            MenuUI.Fill(bTxt.rectTransform);
            MenuUI.Fit(bTxt, 9);
        }

        private static string FormatConnStatus(LobbyViewState s)
        {
            if (s.failed) return string.IsNullOrEmpty(s.statusText) ? "CONNECTION FAILED" : s.statusText;
            if (!s.roomReady) return string.IsNullOrEmpty(s.statusText) ? "CONNECTING..." : s.statusText;
            return s.isHost
                ? (s.isDirectFallback ? "ROOM OPEN (DIRECT IP)" : "ROOM OPEN (RELAY)")
                : "CONNECTED TO HOST";
        }

        public static string ModeDisplayName(BrawlGameMode mode)
        {
            switch (mode)
            {
                case BrawlGameMode.TeamBrawl: return "4v4 SQUAD BRAWL";
                case BrawlGameMode.CoopCampaign: return "7-ACT CO-OP CAMPAIGN";
                case BrawlGameMode.TournamentCampaign: return "FIGHTING LEAGUES";
                default: return "8P FREE-FOR-ALL";
            }
        }
    }
}
