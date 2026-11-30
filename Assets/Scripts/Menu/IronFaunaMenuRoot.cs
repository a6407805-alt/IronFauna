using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using IronFauna.Clamshell;
using IronFauna.Core;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace IronFauna.Menu
{
    /// <summary>
    /// Title screen + garage for the mech brawler, built entirely at runtime on top of a 3D mech showcase stage.
    /// FIGHT starts a brawl (IronFauna.Brawl.MechBrawlMatch) in this scene; Escape in the brawl reloads it.
    /// Drop this on one GameObject in an otherwise empty scene (IronFauna > Setup Menu Scene does it for you).
    /// </summary>
    public partial class IronFaunaMenuRoot : MonoBehaviour
    {
        [Tooltip("Open straight into the garage instead of the title screen.")]
        public bool startInGarage;

        private enum Tab { Frame, Head, Body, Arms, Legs }

        private struct SlotRow
        {
            public readonly string label;
            public readonly ClamshellSlot slot;

            public SlotRow(string label, ClamshellSlot slot)
            {
                this.label = label;
                this.slot = slot;
            }
        }

        private static readonly Dictionary<Tab, SlotRow[]> TabSlots = new Dictionary<Tab, SlotRow[]>
        {
            { Tab.Head, new[] { new SlotRow("Head front", ClamshellSlot.HeadFront), new SlotRow("Head back", ClamshellSlot.HeadBack) } },
            { Tab.Body, new[] { new SlotRow("Body front", ClamshellSlot.BodyFront), new SlotRow("Body back", ClamshellSlot.BodyBack) } },
            {
                Tab.Arms, new[]
                {
                    new SlotRow("Shoulder top", ClamshellSlot.ShoulderFront), new SlotRow("Shoulder under", ClamshellSlot.ShoulderBack),
                    new SlotRow("Upper arm front", ClamshellSlot.UpperArmFront), new SlotRow("Upper arm back", ClamshellSlot.UpperArmBack),
                    new SlotRow("Forearm front", ClamshellSlot.LowerArmFront), new SlotRow("Forearm back", ClamshellSlot.LowerArmBack),
                    new SlotRow("Hand front", ClamshellSlot.HandFront), new SlotRow("Hand back", ClamshellSlot.HandBack),
                }
            },
            {
                Tab.Legs, new[]
                {
                    new SlotRow("Thigh front", ClamshellSlot.ThighFront), new SlotRow("Thigh back", ClamshellSlot.ThighBack),
                    new SlotRow("Calf front", ClamshellSlot.CalfFront), new SlotRow("Calf back", ClamshellSlot.CalfBack),
                    new SlotRow("Toe", ClamshellSlot.FootFront), new SlotRow("Heel", ClamshellSlot.FootBack),
                }
            },
        };

        private MechShowcaseStage _stage;
        private MechLoadout _loadout;
        private readonly IronFauna.Brawl.BrawlMatchConfig _matchConfig = new IronFauna.Brawl.BrawlMatchConfig();
        private int _presetIndex;

        private GameObject _titleCanvas;
        private GameObject _garageCanvas;
        private RectTransform _garageLeftRect;
        private RectTransform _garageRightRect;
        private RectTransform _garageBottomRect;
        private RectTransform _garageStatusRect;
        private RectTransform _garageHintRect;
        private float _lastGarageCanvasWidth = -1f;

        private readonly Dictionary<Tab, GameObject> _tabPages = new Dictionary<Tab, GameObject>();
        private readonly Dictionary<Tab, Image> _tabButtons = new Dictionary<Tab, Image>();
        private readonly List<(ClamshellSlot slot, MenuUI.Cycler cycler, Image swatch, GameObject customDot)> _slotRows = new List<(ClamshellSlot, MenuUI.Cycler, Image, GameObject)>();
        private readonly List<(ClamshellSetArchetype set, Button equipBtn, Button buyBtn, Text buyText, Text rowTitle)> _shopRows = new List<(ClamshellSetArchetype, Button, Button, Text, Text)>();
        private ColorWheelPicker _colorPicker;
        private ClamshellSlot? _focusedSlot;
        private MenuUI.Cycler _presetCycler;
        private MenuUI.Cycler _paintCycler;
        private MenuUI.Cycler _torsoWeightCycler;
        private MenuUI.Cycler _legWeightCycler;
        private MenuUI.Cycler _viewCycler;
        private GameObject _fullSetBar;
        private GameObject _applySetRow;
        private Button _buySelectedBtn;
        private Text _buySelectedText;
        private Text _selectedAttrs;
        private Text _shopScrapLabel;
        private GameObject _tournamentSetupCanvas;
        private GameObject _pilotsCanvas;
        private GameObject _brawlSetupCanvas;
        private bool _skeletonView;
        private MenuUI.Cycler _fullSetCycler;
        private Text _headerInfo;
        private Text _selectedTitle;
        private Text _selectedPerk;
        private Text _setEffectsLine;
        private Text _saveStatus;
        private Text _titleFooter;
        private readonly Dictionary<string, KeyValuePair<RectTransform, Text>> _statBars = new Dictionary<string, KeyValuePair<RectTransform, Text>>();
        private Tab _tab = Tab.Frame;
        private ClamshellSetArchetype _fullSet = ClamshellSetArchetype.Set01_Ironclad;
        private bool _inGarage;
        private bool _dirty;
        private Action<MechLoadout> _onReturnToMatch;
        private Text _garageBackBtnText;
        private Text _garageFightBtnText;

        private void Start()
        {
            _loadout = IronFauna.Pilots.PilotStore.GaragePilot.loadout.Clone();   // the garage edits the selected pilot's robot
            _loadout.legPose = LegPosePreset.Pose1_HumanLeg;   // fighters stand on human legs

            _stage = new GameObject("MechShowcaseStage").AddComponent<MechShowcaseStage>();
            _stage.transform.position = ShowcaseOffset;   // the garage hangar; the sparring pit owns the origin
            _stage.Build();
            RebuildMech();

            // title backdrop (owner 2026-11-29): the squad hub, the underground sparring pit, ringside coaches, wagers
            var party = IronFauna.Menu.Lobby.PartySession.Instance;
            party.RebuildRoster();
            _pit = IronFauna.Menu.Lobby.LobbyPitArena.Build(null, _stage.StageCamera);
            _pitDirector = IronFauna.Menu.Lobby.LobbyPitDirector.Create(_pit);
            _betting = IronFauna.Menu.Lobby.LobbyBettingManager.Create(_pitDirector);

            MenuUI.EnsureEventSystem();
            BuildTitle();
            BuildGarage();
            BuildTournamentSetup();
            BuildBrawlSetup();
            BuildPilots();
            var settingsCanvas = MenuUI.CreateCanvas("IronFauna_Settings", 400);
            settingsCanvas.transform.SetParent(transform, false);
            _settings = GameSettingsPanel.Build(settingsCanvas.transform, MenuMusic.CloseOverlay);

            if (startInGarage) ShowGarage(); else ShowTitle();
        }

        private GameSettingsPanel _settings;
        private static readonly Vector3 ShowcaseOffset = new Vector3(0f, 0f, -400f);
        private IronFauna.Menu.Lobby.LobbyPitArena _pit;
        private IronFauna.Menu.Lobby.LobbyPitDirector _pitDirector;
        private IronFauna.Menu.Lobby.LobbyBettingManager _betting;
        private bool _joiningPartyMatch;

        /// <summary>The squad host started a fight: follow them into its waiting lobby (called by PartySession).</summary>
        public void JoinPartyMatch()
        {
            var party = IronFauna.Menu.Lobby.PartySession.Existing;
            if (party == null || !party.IsMember || !party.Connected) return;
            if (_onReturnToMatch != null) return;
            _joiningPartyMatch = true;
            _matchConfig.netRole = IronFauna.Brawl.BrawlNetRole.Client;
            _matchConfig.joinCode = party.JoinCode;
            _matchConfig.localPlayers = 1;
            StartBrawl();
            _joiningPartyMatch = false;
        }

        /// <summary>The fight builds its arena at the origin this frame: the pit goes now, not at the end of the frame.</summary>
        private void DestroyPit()
        {
            if (_pit == null) return;
            _pit.ExitView();
            if (_pitDirector != null) _pitDirector.Shutdown();
            _pit.gameObject.SetActive(false);
            Destroy(_pit.gameObject);
            _pit = null;
            _pitDirector = null;
            _betting = null;
        }

        private void OpenSettings()
        {
            if (_settings == null) return;
            MenuMusic.OpenOverlay("settings");
            _settings.Open();
        }

        private void Update()
        {
            bool back = false;
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) back = true;
            if (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame) back = true;
#else
            back = Input.GetKeyDown(KeyCode.Escape);
#endif
            if (back && _colorPicker != null && _colorPicker.IsOpen) { UiSfx.Back(); _colorPicker.Hide(); return; }
            if (back && _settings != null && _settings.IsOpen) { UiSfx.Back(); _settings.Close(); return; }
            if (back && (_inGarage || (_pilotsCanvas != null && _pilotsCanvas.activeSelf) || (_tournamentSetupCanvas != null && _tournamentSetupCanvas.activeSelf)
                         || (_brawlSetupCanvas != null && _brawlSetupCanvas.activeSelf)))
            {
                UiSfx.Back();
                if (_onReturnToMatch != null && (_inGarage || (_pilotsCanvas != null && _pilotsCanvas.activeSelf)))
                    ReturnToMatchFromGarage();
                else
                    ShowTitle();
            }

            if (_inGarage)
            {
                UpdateGarageResponsiveLayout();
                UpdateEconomyTimers();
            }
        }

        private void UpdateGarageResponsiveLayout()
        {
            if (_garageCanvas == null || _garageLeftRect == null || _garageRightRect == null) return;
            float w = ((RectTransform)_garageCanvas.transform).rect.width;
            if (w <= 1f || Mathf.Abs(w - _lastGarageCanvasWidth) < 2f) return;
            _lastGarageCanvasWidth = w;

            if (w < 1360f)
            {
                // Narrow / portrait window: size columns proportionally and span bottom bar cleanly
                MenuUI.Place(_garageLeftRect, new Vector2(0f, 0f), new Vector2(0.55f, 1f), new Vector2(20f, 180f), new Vector2(-8f, -100f));
                MenuUI.Place(_garageRightRect, new Vector2(0.55f, 0f), new Vector2(1f, 1f), new Vector2(8f, 180f), new Vector2(-20f, -100f));
                if (_garageBottomRect != null) MenuUI.Place(_garageBottomRect, Vector2.zero, new Vector2(1f, 0f), new Vector2(20f, 24f), new Vector2(-20f, 96f));
                if (_garageStatusRect != null) MenuUI.Place(_garageStatusRect, Vector2.zero, new Vector2(1f, 0f), new Vector2(20f, 100f), new Vector2(-20f, 132f));
                if (_garageHintRect != null) MenuUI.Place(_garageHintRect, Vector2.zero, new Vector2(1f, 0f), new Vector2(20f, 132f), new Vector2(-20f, 164f));
            }
            else
            {
                MenuUI.Place(_garageLeftRect, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(28f, 120f), new Vector2(828f, -104f));
                MenuUI.Place(_garageRightRect, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-580f, 175f), new Vector2(-28f, -104f));
                if (_garageBottomRect != null) MenuUI.Place(_garageBottomRect, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-1180f, 32f), new Vector2(-32f, 104f));
                if (_garageStatusRect != null) MenuUI.Place(_garageStatusRect, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-1180f, 108f), new Vector2(-32f, 140f));
                if (_garageHintRect != null) MenuUI.Place(_garageHintRect, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-1180f, 140f), new Vector2(-32f, 172f));
            }
        }

        // ------------------------------------------------------------------
        // Screens
        // ------------------------------------------------------------------

        private void OnDestroy()
        {
            if (_tradeHooked && IronFauna.Menu.Lobby.PartySession.Existing != null)
            {
                IronFauna.Menu.Lobby.PartySession.Existing.SquadTradeChanged -= OnSquadTradeChanged;
                _tradeHooked = false;
            }
        }

        private void ShowTitle()
        {
            MenuMusic.Play("menu_theme");
            _colorPicker?.Hide();
            ExitAllHubStages();
            _inGarage = false;
            _titleCanvas.SetActive(true);
            _garageCanvas.SetActive(false);
            if (_stage != null) _stage.enabled = true;
            if (_pit != null) _pit.SetGarageSpotlightMode(false);
            if (_pitDirector != null) _pitDirector.SetGaragePause(false);
            if (_stage != null) _stage.DockInPitRing(false, 0f, ShowcaseOffset);
            HideSetupScreens();
            if (_betting != null) _betting.SetVisible(true);
            _stage.autoSpin = true;
            _stage.allowUserOrbit = false;
            _stage.Frame(_stage.Mech.HipHeight + 0.6f, 10.5f, 2.2f);
            _titleFooter.text = MechLoadoutStore.HasSaved ? "v0.1 prototype   //   saved loadout ready" : "v0.1 prototype   //   no saved loadout yet";
        }

        /// <summary>Mech brawl (active ragdolls): hides the menu and turntable and builds the arena in this scene
        /// (Esc reloads the menu).</summary>
        public void StartBrawl()
        {
            // an online squad fights together: the host opens the fight for everyone, members follow the host
            var party = IronFauna.Menu.Lobby.PartySession.Existing;
            if (party != null && party.Online && _onReturnToMatch == null)
            {
                if (party.IsMember && !_joiningPartyMatch)
                {
                    UiSfx.Back();
                    party.Say("YOU'RE IN A SQUAD - THE HOST STARTS THE FIGHT (OR LEAVE THE SQUAD)", 5f);
                    return;
                }
                if (party.IsHost)
                {
                    if (!party.Connected)
                    {
                        UiSfx.Back();
                        party.Say("YOUR SQUAD ROOM IS STILL OPENING - TRY AGAIN IN A MOMENT", 4f);
                        return;
                    }
                    _matchConfig.netRole = IronFauna.Brawl.BrawlNetRole.Host;
                    party.HostStartingMatch();   // refunds open wagers, pulls members into the waiting lobby
                }
            }
            _colorPicker?.Hide();
            ExitAllHubStages();
            RevertLockedSlots(false);
            // the tournament keeps its music through the bracket; a brawl's fight music starts with the round
            if (_matchConfig.mode == IronFauna.Brawl.BrawlGameMode.TournamentCampaign) MenuMusic.Play("tournament");
            _titleCanvas.SetActive(false);
            _garageCanvas.SetActive(false);
            HideSetupScreens();
            DestroyPit();
            if (_stage != null)
            {
                _stage.enabled = false;
                foreach (string n in new[] { "Turntable", "TurntableHazardRing" })
                {
                    var t = _stage.transform.Find(n);
                    if (t != null) t.gameObject.SetActive(false);
                }
            }
            IronFauna.Brawl.MechBrawlMatch.Begin(_loadout, _stage != null ? _stage.StageCamera : Camera.main, _matchConfig);
            enabled = false;
        }

        public void StartTournamentCampaign()
        {
            _matchConfig.mode = IronFauna.Brawl.BrawlGameMode.TournamentCampaign;
            StartBrawl();
        }

        // Not on the title screen any more; kept for the IronFauna editor menu's play-mode test shortcuts.
        public void StartCampaign()
        {
            _matchConfig.mode = IronFauna.Brawl.BrawlGameMode.CoopCampaign;
            _matchConfig.campaignAct = 0;
            StartBrawl();
        }

        public void StartStage(IronFauna.Brawl.BrawlStageId stage)
        {
            _matchConfig.mode = IronFauna.Brawl.BrawlGameMode.FreeForAll;
            _matchConfig.stage = stage;
            StartBrawl();
        }

        /// <summary>Opens the 3D Garage (or Pilots & Upgrades) temporarily from an active Waiting Lobby / Bracket.</summary>
        public void OpenFromMatch(Action<MechLoadout> onReturn, bool openPilotsFirst = false)
        {
            _onReturnToMatch = onReturn;
            enabled = true;
            if (_stage != null)
            {
                _stage.gameObject.SetActive(true);
                _stage.enabled = true;
                _stage.RestoreForGarage();
            }
            if (_garageBackBtnText != null) _garageBackBtnText.text = "BACK TO LOBBY";
            if (_garageFightBtnText != null) _garageFightBtnText.text = "SAVE & LOBBY";
            if (openPilotsFirst) ShowPilots(); else ShowGarage();
        }

        /// <summary>
        /// Between rounds (owner 2026-11-29: "in between rounds you should be able to access the garage with shop,
        /// locker, forge, trade, coach and blk mkt"): opens the garage straight on one hub screen.
        /// hubScreen: -1 = the garage build itself, 0 SHOP, 1 LOCKER, 2 FORGE, 3 TRADE, 4 COACH, 5 BLK MKT.
        /// </summary>
        public void OpenFromMatchAt(Action<MechLoadout> onReturn, int hubScreen, string backLabel, string fightLabel)
        {
            OpenFromMatch(onReturn, false);
            if (_garageBackBtnText != null && !string.IsNullOrEmpty(backLabel)) _garageBackBtnText.text = backLabel;
            if (_garageFightBtnText != null && !string.IsNullOrEmpty(fightLabel)) _garageFightBtnText.text = fightLabel;
            if (hubScreen >= 0 && hubScreen <= (int)HubScreen.BlackMarket) SelectHubScreen((HubScreen)hubScreen);
        }

        public void ForceCloseLobbyGarage()
        {
            if (_onReturnToMatch == null) return;
            Save();
            _colorPicker?.Hide();
            ExitAllHubStages();
            _inGarage = false;
            if (_garageCanvas != null) _garageCanvas.SetActive(false);
            if (_titleCanvas != null) _titleCanvas.SetActive(false);
            HideSetupScreens();
            if (_stage != null)
            {
                _stage.enabled = false;
                foreach (string n in new[] { "Turntable", "TurntableHazardRing" })
                {
                    var t = _stage.transform.Find(n);
                    if (t != null) t.gameObject.SetActive(false);
                }
            }
            if (_garageBackBtnText != null) _garageBackBtnText.text = "BACK";
            if (_garageFightBtnText != null) _garageFightBtnText.text = "FIGHT";
            _onReturnToMatch = null;
            enabled = false;
        }

        private void ReturnToMatchFromGarage()
        {
            Save();
            _colorPicker?.Hide();
            ExitAllHubStages();
            _inGarage = false;
            if (_garageCanvas != null) _garageCanvas.SetActive(false);
            if (_titleCanvas != null) _titleCanvas.SetActive(false);
            HideSetupScreens();
            if (_stage != null)
            {
                _stage.enabled = false;
                foreach (string n in new[] { "Turntable", "TurntableHazardRing" })
                {
                    var t = _stage.transform.Find(n);
                    if (t != null) t.gameObject.SetActive(false);
                }
            }
            if (_garageBackBtnText != null) _garageBackBtnText.text = "BACK";
            if (_garageFightBtnText != null) _garageFightBtnText.text = "FIGHT";
            var cb = _onReturnToMatch;
            _onReturnToMatch = null;
            enabled = false;
            cb?.Invoke(_loadout != null ? _loadout.Clone() : MechLoadout.Default());
        }

        private void ShowGarage()
        {
            MenuMusic.Play("garage");
            _inGarage = true;
            _lastGarageCanvasWidth = -1f;
            var gp = IronFauna.Pilots.PilotStore.GaragePilot;
            if (gp != null) _loadout = gp.loadout.Clone();
            RebuildMech();
            _titleCanvas.SetActive(false);
            HideSetupScreens();
            if (_betting != null) _betting.SetVisible(false);
            // Put the Garage mech right inside the Title Screen's Boxing Ring with overhead spotlights!
            if (_pit != null)
            {
                if (_pitDirector != null) _pitDirector.SetGaragePause(true);
                _pit.SetGarageSpotlightMode(true);
                _stage.DockInPitRing(true, IronFauna.Menu.Lobby.LobbyPitArena.DeckTop, ShowcaseOffset);
            }
            else
            {
                _stage.DockInPitRing(false, 0f, ShowcaseOffset);
            }
            _garageCanvas.SetActive(true);
            UpdateGarageResponsiveLayout();
            _stage.autoSpin = false;
            _stage.allowUserOrbit = true;
            _stage.ResetTurntable();
            SelectTab(_tab);
            SelectHubScreen(HubScreen.Shop);
            _stage.SnapCamera();
            RefreshAll();
            CaptureMechPortrait();
        }

        // ------------------------------------------------------------------
        // Title
        // ------------------------------------------------------------------

        private void BuildTitle()
        {
            var canvas = MenuUI.CreateCanvas("TitleCanvas", 0);
            _titleCanvas = canvas.gameObject;
            var root = canvas.transform;

            // Side column: width follows the window (full width on narrow / portrait windows).
            var column = MenuUI.Panel(root, "TitleColumn", IronFaunaPalette.WithAlpha(IronFaunaPalette.UiPanel, 0.72f));
            MenuUI.Place(column.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(760f, 0f));
            column.gameObject.AddComponent<ResponsiveColumn>();
            var stripe = MenuUI.Panel(column.transform, "HazardEdge", IronFaunaPalette.UiAccent);
            MenuUI.Place(stripe.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-8f, 0f), Vector2.zero);

            // Everything stacks top-to-bottom in one layout; the viewport scales it down on short windows.
            var viewport = MenuUI.NewRect(column.transform, "TitleViewport");
            MenuUI.Place(viewport, Vector2.zero, Vector2.one, new Vector2(72f, 40f), new Vector2(-48f, -56f));
            var content = MenuUI.NewRect(viewport, "TitleContent");
            var stack = MenuUI.VStack(content.gameObject, 10f, 0);
            stack.childAlignment = TextAnchor.UpperLeft;
            var fitter = viewport.gameObject.AddComponent<FitContentToViewport>();
            fitter.content = content;
            fitter.Configure();

            MenuUI.Spacer(content, 80f, flexible: true).GetComponent<LayoutElement>().minHeight = 20f;

            var title = MenuUI.Label(content, "IRONFAUNA", 150, IronFaunaPalette.UiText, TextAnchor.LowerLeft, FontStyle.Bold);
            MenuUI.Size(title, 150f);
            MenuUI.Fit(title, 40, 0.98f);

            var barRow = MenuUI.NewRect(content, "TitleBarRow");
            MenuUI.Size(barRow, 12f);
            var bar = MenuUI.Panel(barRow, "TitleBar", IronFaunaPalette.UiSelect);
            MenuUI.Place(bar.rectTransform, Vector2.zero, new Vector2(0.8f, 1f), Vector2.zero, Vector2.zero);

            var tagline = MenuUI.Label(content, "BUILD IT. BREAK THEM. TEAR THEM APART.", 30, IronFaunaPalette.UiAccent, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Size(tagline, 44f);
            MenuUI.Fit(tagline, 12, 0.98f);

            MenuUI.Spacer(content, 18f);

            // owner 2026-11-29: five entries; the co-op campaign lives in FIGHT (BRAWL), pilots & upgrades in the GARAGE
            AddTitleButton(content, "TOURNAMENT CAMPAIGN", ShowTournamentSetup, IronFaunaPalette.CrimsonFront);
            AddTitleButton(content, "FIGHT (BRAWL)", ShowBrawlSetup);
            AddTitleButton(content, "GARAGE", ShowGarage);
            AddTitleButton(content, "SETTINGS", OpenSettings);
            AddTitleButton(content, "QUIT", Quit);

            MenuUI.Spacer(content, 24f);

            MenuUI.Spacer(content, 80f, flexible: true).GetComponent<LayoutElement>().minHeight = 16f;

            _titleFooter = MenuUI.Label(content, "", 18, IronFaunaPalette.UiTextDim, TextAnchor.LowerLeft);
            MenuUI.Size(_titleFooter, 28f);
            MenuUI.Fit(_titleFooter, 10, 0.98f);
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private static void AddTitleButton(Transform parent, string label, UnityEngine.Events.UnityAction action, Color? normalOverride = null)
        {
            Color normal = normalOverride ?? IronFaunaPalette.UiButton;
            var b = MenuUI.CreateButton(parent, label, 28, normal, IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, action);
            MenuUI.Size(b, 64f);
        }

        // ------------------------------------------------------------------
        // Garage
        // ------------------------------------------------------------------

        private void BuildGarage()
        {
            var canvas = MenuUI.CreateCanvas("GarageCanvas", 0);
            _garageCanvas = canvas.gameObject;
            var root = canvas.transform;

            // Top Hub Navigation Bar: SHOP | LOCKER | FORGE | TRADE | COACH | BLK MKT + Pilot LV/CR (leaves right 620px clear for SQUAD widget!)
            var header = MenuUI.Panel(root, "Header", IronFaunaPalette.WithAlpha(IronFaunaPalette.UiPanel, 0.90f));
            MenuUI.Place(header.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -84f), Vector2.zero);

            var navRow = MenuUI.NewRect(header.transform, "HubNavBar");
            MenuUI.Place(navRow, Vector2.zero, new Vector2(0f, 1f), new Vector2(20f, 12f), new Vector2(1380f, -12f));
            var navLayout = MenuUI.HStack(navRow.gameObject, 8f, 0);
            navLayout.childForceExpandWidth = true;

            (HubScreen screen, string label)[] navItems =
            {
                (HubScreen.Shop,        "SHOP"),
                (HubScreen.Locker,      "LOCKER"),
                (HubScreen.Forge,       "FORGE"),
                (HubScreen.Dojo,        "DOJO"),
                (HubScreen.Trade,       "TRADE"),
                (HubScreen.Coach,       "COACH"),
                (HubScreen.BlackMarket, "BLK MKT"),
            };
            foreach (var item in navItems)
            {
                var cap = item.screen;
                var nb = MenuUI.CreateButton(navRow, item.label, 21, IronFaunaPalette.UiButton, IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, () => SelectHubScreen(cap));
                MenuUI.Size(nb, 60f, 100f, 1f);
                var nt = nb.GetComponentInChildren<Text>(); if (nt != null) MenuUI.Fit(nt, 13);
                _hubNavButtons[cap] = nb.targetGraphic as Image;
            }

            _headerInfo = MenuUI.Label(header.transform, "", 22, IronFaunaPalette.UiAccent, TextAnchor.MiddleRight, FontStyle.Bold);
            MenuUI.Place(_headerInfo.rectTransform, new Vector2(0f, 0f), Vector2.one, new Vector2(1392f, 0f), new Vector2(-620f, 0f));
            MenuUI.Fit(_headerInfo, 13);

            var headerEdge = MenuUI.Panel(header.transform, "HazardEdge", IronFaunaPalette.UiAccent);
            MenuUI.Place(headerEdge.rectTransform, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 6f));

            // Dedicated SHOP screen container (Boxing Ring + Your Coach + Individual Part Store + Stats + Repair Bay)
            var shopScreen = MenuUI.NewRect(root, "Screen_Shop");
            MenuUI.Fill(shopScreen);
            _hubScreenRoots[HubScreen.Shop] = shopScreen.gameObject;

            // Left column: clean single-row big-font body slot tabs + unified individual part browser
            var left = MenuUI.Panel(shopScreen, "PartsColumn", IronFaunaPalette.WithAlpha(IronFaunaPalette.UiPanel, 0.80f));
            _garageLeftRect = left.rectTransform;
            MenuUI.Place(left.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(28f, 120f), new Vector2(828f, -104f));

            var tabsRow = MenuUI.NewRect(left.transform, "TabsRow");
            MenuUI.Place(tabsRow, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -74f), new Vector2(-16f, -14f));
            var h1 = MenuUI.HStack(tabsRow.gameObject, 8f, 0); h1.childForceExpandWidth = true;
            foreach (Tab t in Enum.GetValues(typeof(Tab)))
            {
                Tab captured = t;
                var b = MenuUI.CreateButton(tabsRow, t.ToString().ToUpperInvariant(), 22, IronFaunaPalette.UiNeutral, IronFaunaPalette.UiNeutral, IronFaunaPalette.UiText, () => SelectTab(captured));
                MenuUI.Size(b, 58f, 60f, 1f);
                var bTxt = b.GetComponentInChildren<Text>(); if (bTxt != null) MenuUI.Fit(bTxt, 14);
                _tabButtons[t] = b.targetGraphic as Image;
            }

            var pages = MenuUI.NewRect(left.transform, "Pages");
            MenuUI.Place(pages, Vector2.zero, Vector2.one, new Vector2(16f, 16f), new Vector2(-16f, -86f));
            BuildFramePage(pages);
            foreach (var kv in TabSlots) BuildUnifiedSlotStorePage(pages, kv.Key, kv.Value);

            // Right column: large readable stats + selected part inspector + repair bay
            var right = MenuUI.Panel(shopScreen, "StatsColumn", IronFaunaPalette.WithAlpha(IronFaunaPalette.UiPanel, 0.80f));
            _garageRightRect = right.rectTransform;
            MenuUI.Place(right.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-580f, 175f), new Vector2(-28f, -104f));
            var statsStack = MenuUI.NewRect(right.transform, "Stats");
            MenuUI.Fill(statsStack);
            MenuUI.VStack(statsStack.gameObject, 10f, 22);
            var statsTitle = MenuUI.Label(statsStack, "LOADOUT STATS", 28, IronFaunaPalette.UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Size(statsTitle, 40f);
            AddStat(statsStack, "Armor");
            AddStat(statsStack, "Speed");
            AddStat(statsStack, "Power");
            AddStat(statsStack, "Stamina");
            // armor-set fight effects of this build and how strong each is (owner 2026-11-29)
            _setEffectsLine = MenuUI.Label(statsStack, "", 17, IronFaunaPalette.HazardYellow, TextAnchor.UpperLeft, FontStyle.Bold);
            MenuUI.Size(_setEffectsLine, 50f);
            var gap = MenuUI.NewRect(statsStack, "Gap");
            MenuUI.Size(gap, 8f);
            _selectedTitle = MenuUI.Label(statsStack, "SELECTED PART", 24, IronFaunaPalette.UiAccent, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Size(_selectedTitle, 38f);
            MenuUI.Fit(_selectedTitle, 15);
            _selectedAttrs = MenuUI.Label(statsStack, "", 20, IronFaunaPalette.CyanEnergy, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Size(_selectedAttrs, 32f);
            MenuUI.Fit(_selectedAttrs, 13);
            _selectedPerk = MenuUI.Label(statsStack, "Pick HEAD, BODY, ARMS, or LEGS to buy & bolt parts onto your Endoskeleton. Visit LOCKER, FORGE, TRADE, COACH, or BLK MKT along the top bar!", 20, IronFaunaPalette.UiText, TextAnchor.UpperLeft);
            MenuUI.Size(_selectedPerk, 104f);
            _buySelectedBtn = MenuUI.CreateButton(statsStack, "OWNED", 21, IronFaunaPalette.UiSelect, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.UiText, BuyFocusedOrFullSet);
            MenuUI.Size(_buySelectedBtn, 54f);
            _buySelectedText = _buySelectedBtn.GetComponentInChildren<Text>();
            _buySelectedBtn.gameObject.SetActive(false);

            BuildRepairBaySection(statsStack);

            // Bottom bar (SHOP screen)
            var bottom = MenuUI.NewRect(shopScreen, "BottomBar");
            _garageBottomRect = bottom;
            MenuUI.Place(bottom, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-1180f, 32f), new Vector2(-32f, 104f));
            var bottomLayout = MenuUI.HStack(bottom.gameObject, 12f, 0);
            bottomLayout.childForceExpandWidth = true;
            var backBtn = AddBarButton(bottom, "BACK", () => { if (_onReturnToMatch != null) ReturnToMatchFromGarage(); else ShowTitle(); }, IronFaunaPalette.UiButton);
            _garageBackBtnText = backBtn.GetComponentInChildren<Text>();
            AddBarButton(bottom, "RESET", ResetLoadout, IronFaunaPalette.UiButton);
            AddBarButton(bottom, "SAVE", Save, IronFaunaPalette.UiButton);
            var fightBtn = AddBarButton(bottom, "FIGHT", () => { Save(); if (_onReturnToMatch != null) ReturnToMatchFromGarage(); else StartBrawl(); }, IronFaunaPalette.CrimsonFront);
            _garageFightBtnText = fightBtn.GetComponentInChildren<Text>();

            _saveStatus = MenuUI.Label(shopScreen, "", 18, IronFaunaPalette.UiTextDim, TextAnchor.LowerRight);
            _garageStatusRect = _saveStatus.rectTransform;
            MenuUI.Place(_saveStatus.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-1180f, 108f), new Vector2(-32f, 140f));

            var hint = MenuUI.Label(shopScreen, "DRAG TO ROTATE   //   SCROLL TO ZOOM   //   ESC FOR TITLE", 18, IronFaunaPalette.UiTextDim, TextAnchor.LowerRight);
            _garageHintRect = hint.rectTransform;
            MenuUI.Place(hint.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-1180f, 140f), new Vector2(-32f, 172f));

            // Dedicated Full-Screen Hub Stations
            BuildLockerScreen(root);
            BuildForgeScreen(root);
            BuildDojoScreen(root);
            BuildTradeScreen(root);
            BuildCoachScreen(root);
            BuildBlackMarketScreen(root);

            // Keep Color Wheel on top of all screens
            _colorPicker = ColorWheelPicker.Build(root);
        }

        private Button AddBarButton(Transform parent, string label, UnityEngine.Events.UnityAction action, Color normal)
        {
            var b = MenuUI.CreateButton(parent, label, 24, normal, IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, action);
            MenuUI.Size(b, 72f, 160f, 1f);
            return b;
        }

        private void AddStat(Transform parent, string name)
        {
            var fill = MenuUI.StatBar(parent, name, out Text value);
            _statBars[name] = new KeyValuePair<RectTransform, Text>(fill, value);
        }

        private GameObject NewPage(Transform pages, Tab tab)
        {
            var page = MenuUI.NewRect(pages, "Page_" + tab);
            MenuUI.Fill(page);
            MenuUI.VStack(page.gameObject, 8f, 0);
            _tabPages[tab] = page.gameObject;
            return page.gameObject;
        }

        private void BuildFramePage(Transform pages)
        {
            var page = NewPage(pages, Tab.Frame);
            _paintCycler = MenuUI.CreateCycler(page.transform, "Base paint", () => CyclePaint(-1), () => CyclePaint(1));
            _torsoWeightCycler = MenuUI.CreateCycler(page.transform, "Torso weight", () => CycleTorsoWeight(-1), () => CycleTorsoWeight(1));
            _legWeightCycler = MenuUI.CreateCycler(page.transform, "Leg weight", () => CycleLegWeight(-1), () => CycleLegWeight(1));
            var clearTints = MenuUI.CreateButton(page.transform, "CLEAR CUSTOM PART COLORS", 21, IronFaunaPalette.UiButton, IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, () =>
            {
                _loadout.ClearAllSlotColors();
                _colorPicker?.Hide();
                Changed();
            });
            MenuUI.Size(clearTints, 54f);
            var stripWire = MenuUI.CreateButton(page.transform, "STRIP TO BARE ENDOSKELETON", 21, IronFaunaPalette.UiButton, IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, () =>
            {
                for (int i = 0; i < MechLoadout.SlotCount; i++) _loadout.SetEmpty((ClamshellSlot)i);
                _focusedSlot = null;
                if (_saveStatus != null) _saveStatus.text = "STRIPPED TO BARE ENDOSKELETON — BUY & BOLT ON PARTS PIECE BY PIECE!";
                Changed();
            });
            MenuUI.Size(stripWire, 54f);
            var note = MenuUI.Label(page.transform,
                "LIGHT: +34% speed, rapid combos & agile footwork.\nMEDIUM: Balanced MMA striker & grappler.\nHEAVY: +38% hull/poise, hyper-armor wind-ups & slams.\n\nUse HEAD / BODY / ARMS / LEGS to buy individual parts.\nUse FORGE to sacrifice 3 spares for a higher tier!",
                21, IronFaunaPalette.UiText, TextAnchor.UpperLeft);
            MenuUI.Size(note, 200f);
        }

        private void CyclePreset(int delta)
        {
            _presetIndex = ((_presetIndex + delta) % MechLoadout.PresetCount + MechLoadout.PresetCount) % MechLoadout.PresetCount;
            _loadout = MechLoadout.CreatePreset(_presetIndex, out string title, out string roleNote);
            _focusedSlot = null;
            _selectedTitle.text = title;
            _selectedAttrs.text = "";
            _selectedPerk.text = roleNote;
            Changed();
        }

        private void BuildSlotPage(Transform pages, Tab tab, SlotRow[] rows)
        {
            var page = NewPage(pages, tab);
            Tab capturedTab = tab;
            foreach (var row in rows)
            {
                ClamshellSlot slot = row.slot;
                string slotLabel = row.label;

                var hRow = MenuUI.NewRect(page.transform, "SlotRow_" + slot);
                MenuUI.Size(hRow, 46f);
                MenuUI.HStack(hRow.gameObject, 6f, 0);

                var cycler = MenuUI.CreateCycler(hRow, slotLabel, () => CycleSlot(slot, -1), () => CycleSlot(slot, 1));
                MenuUI.Size(cycler.Root.GetComponent<RectTransform>(), 46f, 200f, 1f);

                var paintBtn = MenuUI.CreateButton(hRow, "", 12, IronFaunaPalette.CrimsonFront, IronFaunaPalette.OffWhitePanel, IronFaunaPalette.UiText, () => OpenSlotColorWheel(slot, slotLabel, capturedTab));
                MenuUI.Size(paintBtn, 46f, 48f, 0f);
                var swatchImg = paintBtn.targetGraphic as Image;
                var dot = MenuUI.Panel(paintBtn.transform, "CustomDot", IronFaunaPalette.CyanEnergy);
                dot.raycastTarget = false;
                MenuUI.Place(dot.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-10f, -10f), new Vector2(-2f, -2f));
                dot.gameObject.SetActive(false);

                _slotRows.Add((slot, cycler, swatchImg, dot.gameObject));
            }
        }

        // ------------------------------------------------------------------
        // Actions
        // ------------------------------------------------------------------

        private void SelectTab(Tab tab)
        {
            _tab = tab;
            _colorPicker?.Hide();
            foreach (var kv in _tabPages) kv.Value.SetActive(kv.Key == tab);
            foreach (var kv in _tabButtons)
            {
                if (kv.Value != null) kv.Value.color = kv.Key == tab ? IronFaunaPalette.UiSelect : IronFaunaPalette.UiButton;
            }
            if (_activeSlotPerTab.TryGetValue(tab, out var activeSl)) _focusedSlot = activeSl;
            else _focusedSlot = null;
            FrameCameraForTab();
            RefreshAll();
        }

        private void FrameCameraForTab()
        {
            var mech = _stage.Mech;
            bool inRing = _pit != null;
            // Center the robot dead-center in the open gap between PartsColumn (800px left) and StatsColumn (552px right)
            switch (_tab)
            {
                case Tab.Head: _stage.Frame(mech.NeckHeight + 0.3f, inRing ? 4.0f : 4.2f, 0.14f); break;
                case Tab.Body: _stage.Frame(mech.ChestHeight - 0.3f, inRing ? 5.4f : 6.0f, 0.18f); break;
                case Tab.Arms: _stage.Frame(mech.ChestHeight - 0.5f, inRing ? 5.6f : 6.0f, 0.18f); break;
                case Tab.Legs: _stage.Frame(mech.HipHeight * 0.52f, inRing ? 5.8f : 6.5f, 0.18f); break;
                default: _stage.Frame(mech.HipHeight + 0.50f, inRing ? 7.8f : 9.8f, 0.22f); break;
            }
        }

        private void OpenSlotColorWheel(ClamshellSlot slot, string slotLabel, Tab tab)
        {
            if (_colorPicker == null) return;
            var paint = IronFaunaPalette.GetPaint(_loadout.paintScheme);
            Color cur = _loadout.GetSlotColor(slot, paint.front, paint.rear);
            _focusedSlot = slot;
            _colorPicker.Open(
                slotLabel,
                cur,
                col => { _loadout.SetSlotColor(slot, col); Changed(); },
                col =>
                {
                    if (TabSlots.TryGetValue(tab, out var rows))
                    {
                        foreach (var r in rows) _loadout.SetSlotColor(r.slot, col);
                        Changed();
                    }
                },
                () => { _loadout.ClearSlotColor(slot); Changed(); });
        }

        private void CycleSlot(ClamshellSlot slot, int delta)
        {
            _focusedSlot = slot;
            // Include EmptySlot (-1 = Wireframe) in the cycle ring: -1 .. SetCount-1
            int totalStates = ClamshellCatalog.SetCount + 1;
            int cur = _loadout.IsSlotEmpty(slot) ? 0 : (int)_loadout.Get(slot) + 1;
            int next = ((cur + delta) % totalStates + totalStates) % totalStates;
            if (next == 0)
            {
                _loadout.SetEmpty(slot);
                _selectedTitle.text = $"{slot.ToString().ToUpperInvariant()}  [WIREFRAME]";
                _selectedTitle.color = IronFaunaPalette.WireframeHolo;
                if (_selectedAttrs != null) _selectedAttrs.text = "EMPTY ENDOSKELETON SOCKET  (0 ARM · 0 SPD · 0 PWR · 0 STA)";
                _selectedPerk.text = "Bare wireframe socket. Buy or trade for a part to bolt physical armor onto this joint.";
                RefreshBuyButton();
            }
            else
            {
                var set = (ClamshellSetArchetype)(next - 1);
                _loadout.Set(slot, set);
                ShowSelected(slot, set);
            }
            Changed();
        }

        private void CycleFullSet(int delta)
        {
            _focusedSlot = null;
            _fullSet = ClamshellCatalog.Cycle(_fullSet, delta);
            _fullSetCycler.Value.text = ClamshellCatalog.SetName(_fullSet).ToUpperInvariant();
            _selectedTitle.text = ClamshellCatalog.SetName(_fullSet).ToUpperInvariant() + " SET";
            _selectedAttrs.text = ClamshellCatalog.StatSummary(_fullSet, 1) + " PER HALF";
            _selectedPerk.text = ClamshellCatalog.Perk(_fullSet);
            RefreshBuyButton();
        }

        private void PreviewSetFromShop(ClamshellSetArchetype set)
        {
            _focusedSlot = null;
            _fullSet = set;
            for (int i = 0; i < MechLoadout.SlotCount; i++) _loadout.Set((ClamshellSlot)i, set);
            _selectedTitle.text = ClamshellCatalog.SetName(set).ToUpperInvariant() + " SET";
            _selectedAttrs.text = ClamshellCatalog.StatSummary(set, 1) + " PER HALF";
            _selectedPerk.text = ClamshellCatalog.Perk(set);
            Changed();
        }

        private void BuyOrEquipSetFromShop(ClamshellSetArchetype set)
        {
            var pilot = IronFauna.Pilots.PilotStore.GaragePilot;
            if (pilot == null) return;
            if (!IronFauna.Pilots.PilotUpgrades.IsSetFullyUnlocked(pilot, set))
            {
                if (!IronFauna.Pilots.PilotUpgrades.BuySet(pilot, set))
                {
                    _saveStatus.text = $"NEED {IronFauna.Pilots.PilotUpgrades.SetBundleCost(pilot, set)} SCRAP TO BUY {ClamshellCatalog.SetName(set).ToUpperInvariant()} SET";
                    return;
                }
                SpawnGarageWeldSparks(ClamshellCatalog.RarityColor(set));
            }
            PreviewSetFromShop(set);
            Save();
        }

        private void BuyFocusedOrFullSet()
        {
            var pilot = IronFauna.Pilots.PilotStore.GaragePilot;
            if (pilot == null || !_focusedSlot.HasValue) return;
            var slot = _focusedSlot.Value;
            if (_loadout.IsSlotEmpty(slot)) return;
            var set = _loadout.Get(slot);
            if (IronFauna.Pilots.PilotUpgrades.BuyComponent(pilot, slot, set))
            {
                SpawnGarageWeldSparks(ClamshellCatalog.RarityColor(slot, set));
                _saveStatus.text = $"BOUGHT [{ClamshellCatalog.RarityLabel(slot, set)}] {ClamshellCatalog.PartName(slot, set).ToUpperInvariant()}!";
                RefreshAll();
                Save();
            }
            else if (!IronFauna.Pilots.PilotUpgrades.MeetsLevelForComponent(pilot, slot, set))
            {
                int req = IronFauna.Pilots.PilotUpgrades.ComponentRequiredLevel(slot, set);
                _saveStatus.text = $"LOCKED — REQUIRES PILOT LEVEL {req} (YOU ARE LV {pilot.Level})!";
            }
            else
            {
                _saveStatus.text = $"NEED {IronFauna.Pilots.PilotUpgrades.ComponentCost(slot, set)} SCRAP!";
            }
        }

        private bool RevertLockedSlots(bool notify)
        {
            var pilot = IronFauna.Pilots.PilotStore.GaragePilot;
            if (pilot == null) return false;
            pilot.EnsureSize();
            bool reverted = false;
            for (int i = 0; i < MechLoadout.SlotCount; i++)
            {
                var slot = (ClamshellSlot)i;
                if (_loadout.IsSlotEmpty(slot)) continue;
                var set = _loadout.Get(slot);
                if (!IronFauna.Pilots.PilotUpgrades.IsComponentUnlocked(pilot, slot, set))
                {
                    if (pilot.loadout != null && !pilot.loadout.IsSlotEmpty(slot) &&
                        IronFauna.Pilots.PilotUpgrades.IsComponentUnlocked(pilot, slot, pilot.loadout.Get(slot)))
                    {
                        _loadout.Set(slot, pilot.loadout.Get(slot));
                    }
                    else
                    {
                        _loadout.SetEmpty(slot);
                    }
                    reverted = true;
                }
            }
            if (reverted)
            {
                RebuildMech();
                if (notify && _saveStatus != null) _saveStatus.text = "LOCKED PREVIEW PARTS REVERTED (BUY THEM IN SHOP TO EQUIP)";
            }
            return reverted;
        }

        private void ApplyFullSetToTab()
        {
            if (_tab == Tab.Frame)
            {
                for (int i = 0; i < MechLoadout.SlotCount; i++) _loadout.Set((ClamshellSlot)i, _fullSet);
            }
            else if (TabSlots.TryGetValue(_tab, out var rows))
            {
                foreach (var row in rows) _loadout.Set(row.slot, _fullSet);
            }
            Changed();
        }

        private void CycleTorsoWeight(int delta)
        {
            _loadout.torsoWeight = MechFrameSpec.Cycle(_loadout.torsoWeight, delta);
            Changed();
        }

        private void CycleLegWeight(int delta)
        {
            _loadout.legWeight = MechFrameSpec.Cycle(_loadout.legWeight, delta);
            Changed();
        }

        /// <summary>Garage-only: hide the armor to inspect the bare skeleton and its weapon sockets.</summary>
        private void ToggleSkeletonView()
        {
            _skeletonView = !_skeletonView;
            RebuildMech();
            RefreshAll();
        }

        private void CyclePaint(int delta)
        {
            _loadout.paintScheme += delta;
            int count = IronFaunaPalette.PaintSchemes.Length;
            _loadout.paintScheme = ((_loadout.paintScheme % count) + count) % count;
            Changed();
        }

        private void Randomize()
        {
            var pilot = IronFauna.Pilots.PilotStore.GaragePilot;
            var pool = new List<ClamshellSetArchetype>();
            for (int i = 0; i < MechLoadout.SlotCount; i++)
            {
                var slot = (ClamshellSlot)i;
                pool.Clear();
                for (int s = 0; s < ClamshellCatalog.SetCount; s++)
                {
                    var st = (ClamshellSetArchetype)s;
                    if (IronFauna.Pilots.PilotUpgrades.IsComponentUnlocked(pilot, slot, st)) pool.Add(st);
                }
                _loadout.Set(slot, pool.Count > 0 ? pool[UnityEngine.Random.Range(0, pool.Count)] : ClamshellSetArchetype.Set01_Ironclad);
            }
            _loadout.paintScheme = UnityEngine.Random.Range(0, IronFaunaPalette.PaintSchemes.Length);
            Changed();
        }

        private void ResetLoadout()
        {
            _loadout = MechLoadout.CreateWireframeStarter();
            _skeletonView = false;
            _focusedSlot = null;
            _colorPicker?.Hide();
            Changed();
        }

        private void Save()
        {
            bool reverted = RevertLockedSlots(false);
            MechLoadoutStore.Save(_loadout);
            var pilot = IronFauna.Pilots.PilotStore.GaragePilot;
            if (pilot != null) { pilot.loadout = _loadout.Clone(); IronFauna.Pilots.PilotStore.Save(); }
            _dirty = false;
            RefreshAll();
            CaptureMechPortrait();
            if (reverted && _saveStatus != null) _saveStatus.text = "SAVED (LOCKED PREVIEW PARTS REVERTED)";
            IronFauna.Menu.Lobby.PartySession.Existing?.NotifyLocalProfileChanged();   // the squad (and the pit) see the new build
        }

        private void CaptureMechPortrait()
        {
            Camera cam = _stage != null ? _stage.StageCamera : null;
            if (cam == null) return;
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IronFauna");
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, "latest-mech.png");
                const int w = 512, h = 512;
                var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 2 };
                RenderTexture prevTarget = cam.targetTexture, prevActive = RenderTexture.active;
                Rect prevRect = cam.rect;
                try
                {
                    cam.rect = new Rect(0f, 0f, 1f, 1f);
                    cam.targetTexture = rt;
                    cam.Render();
                    RenderTexture.active = rt;
                    var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    tex.Apply();
                    File.WriteAllBytes(path, tex.EncodeToPNG());
                    Destroy(tex);
                }
                finally
                {
                    cam.targetTexture = prevTarget;
                    cam.rect = prevRect;
                    RenderTexture.active = prevActive;
                    rt.Release();
                    Destroy(rt);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
        }

        private void Changed()
        {
            _dirty = true;
            RebuildMech();
            RefreshAll();
        }

        private void RebuildMech()
        {
            var gp = IronFauna.Pilots.PilotStore.GaragePilot;
            if (_loadout.visualMods == null) _loadout.visualMods = new List<string>();
            _loadout.visualMods.Clear();
            IronFauna.Pilots.PilotUpgrades.CollectVisualMods(gp, _loadout.visualMods);

            _stage.Mech.ApplyLoadout(_loadout);
            _stage.Mech.showArmor = !_skeletonView;
            _stage.Mech.RebuildMech();
        }

        private void ShowSelected(ClamshellSlot slot, ClamshellSetArchetype set)
        {
            var pilot = IronFauna.Pilots.PilotStore.GaragePilot;
            bool owned = IronFauna.Pilots.PilotUpgrades.IsComponentUnlocked(pilot, slot, set);
            int reqLv = IronFauna.Pilots.PilotUpgrades.ComponentRequiredLevel(slot, set);
            string rTag = ClamshellCatalog.RarityLabel(slot, set);
            _selectedTitle.text = $"[{rTag}] {ClamshellCatalog.PartName(slot, set).ToUpperInvariant()}" + (owned ? "" : $"  [LV {reqLv}]");
            _selectedTitle.color = ClamshellCatalog.RarityColor(slot, set);
            if (_selectedAttrs != null)
            {
                string priceTag = owned ? "OWNED" : $"{IronFauna.Pilots.PilotUpgrades.ComponentCost(slot, set)} SCRAP · REQ LV {reqLv}";
                _selectedAttrs.text = ClamshellCatalog.StatSummary(slot, set, MechLoadout.SlotMultiplicity(slot)) + $"  ({priceTag})";
            }
            _selectedPerk.text = ClamshellCatalog.UniqueTrait(set) + "\n" + ClamshellCatalog.Perk(set);
            RefreshBuyButton();
        }

        private void RefreshBuyButton()
        {
            if (_buySelectedBtn == null || _buySelectedText == null) return;
            var pilot = IronFauna.Pilots.PilotStore.GaragePilot;
            if (pilot == null || !_focusedSlot.HasValue) { _buySelectedBtn.gameObject.SetActive(false); return; }

            var slot = _focusedSlot.Value;
            if (_loadout.IsSlotEmpty(slot))
            {
                _buySelectedBtn.gameObject.SetActive(false);
                return;
            }
            var set = _loadout.Get(slot);
            if (IronFauna.Pilots.PilotUpgrades.IsComponentUnlocked(pilot, slot, set))
            {
                _buySelectedBtn.gameObject.SetActive(false);
                return;
            }
            bool canBuy = IronFauna.Pilots.PilotUpgrades.CanBuyComponent(pilot, slot, set, out string reason);
            _buySelectedBtn.gameObject.SetActive(true);
            _buySelectedBtn.interactable = canBuy;
            _buySelectedText.text = canBuy ? $"BUY PART  //  {reason}" : reason;
        }

        // ------------------------------------------------------------------
        // Refresh
        // ------------------------------------------------------------------

        private void RefreshAll()
        {
            if (_garageCanvas == null) return;
            var pilot = IronFauna.Pilots.PilotStore.GaragePilot;
            if (_paintCycler.Value != null) _paintCycler.Value.text = IronFaunaPalette.GetPaint(_loadout.paintScheme).name.ToUpperInvariant();
            if (_torsoWeightCycler.Value != null) _torsoWeightCycler.Value.text = _loadout.torsoWeight.ToString().ToUpperInvariant();
            if (_legWeightCycler.Value != null) _legWeightCycler.Value.text = _loadout.legWeight.ToString().ToUpperInvariant();

            var paint = IronFaunaPalette.GetPaint(_loadout.paintScheme);
            RefreshBuyButton();
            RefreshEconomyPanels();

            var stats = _loadout.ComputeStats();
            SetStat("Armor", stats.armor, 360f);
            SetStat("Speed", stats.speed, 260f);
            SetStat("Power", stats.firepower, 260f);
            SetStat("Stamina", stats.cooling, 260f);
            if (_setEffectsLine != null)
            {
                string fx = SetTraitCatalog.ActiveSummary(_loadout, 3);
                _setEffectsLine.text = string.IsNullOrEmpty(fx) ? "ARMOR EFFECTS: none (bare endoskeleton)" : "ARMOR EFFECTS: " + fx;
            }

            int scrap = pilot != null ? pilot.scrap : 0;
            int lv = pilot != null ? pilot.Level : 0;
            _headerInfo.text = $"{pilot?.name} LV {lv}  //  {scrap:N0} CR";
            _saveStatus.text = _dirty ? "UNSAVED CHANGES" : "LOADOUT SAVED";
        }

        private void SetStat(string name, int value, float max)
        {
            if (!_statBars.TryGetValue(name, out var bar)) return;
            float t = Mathf.Clamp01(value / max);
            bar.Key.anchorMax = new Vector2(t, 1f);
            bar.Value.text = value.ToString();
        }
    }
}
