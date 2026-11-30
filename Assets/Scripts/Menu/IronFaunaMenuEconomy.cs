using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using IronFauna.Clamshell;
using IronFauna.Core;
using IronFauna.Menu.Lobby;
using IronFauna.Pilots;

namespace IronFauna.Menu
{
    /// <summary>
    /// Dedicated 6-station Hub Architecture switched via the top navigation bar:
    ///   SHOP (Boxing Ring + Coach) | LOCKER (3D Storage Locker Room Inventory) |
    ///   FORGE (3D Crucible, Anvil & Blacksmith Robot + Interactive 3-Slot Combine) |
    ///   TRADE (Live Multiplayer Squad P2P Trading) | COACH (Identity & Upgrades) |
    ///   BLK MKT (Outside Back Alley + Shady Dealer, Refreshes Every Played Round)
    /// </summary>
    public partial class IronFaunaMenuRoot
    {
        private enum HubScreen { Shop, Locker, Forge, Dojo, Trade, Coach, BlackMarket }
        private enum LockerFilter { All, Head, Body, Arms, Legs }

        private HubScreen _hubScreen = HubScreen.Shop;
        private readonly Dictionary<HubScreen, GameObject> _hubScreenRoots = new Dictionary<HubScreen, GameObject>();
        private readonly Dictionary<HubScreen, Image> _hubNavButtons = new Dictionary<HubScreen, Image>();
        private ForgeSmithStage _forgeStage;
        private HubEnvironmentStages _hubEnvStages;

        // Shop (Garage) unified slot store refs
        private readonly Dictionary<Tab, Transform> _slotStoreContents = new Dictionary<Tab, Transform>();
        private readonly Dictionary<Tab, Text> _slotStoreHeaders = new Dictionary<Tab, Text>();
        private readonly Dictionary<Tab, Image> _slotPaintSwatches = new Dictionary<Tab, Image>();
        private readonly Dictionary<Tab, GameObject> _slotPaintDots = new Dictionary<Tab, GameObject>();
        private readonly Dictionary<Tab, ClamshellSlot> _activeSlotPerTab = new Dictionary<Tab, ClamshellSlot>();
        private readonly Dictionary<ClamshellSlot, Image> _slotPickerButtons = new Dictionary<ClamshellSlot, Image>();

        // Locker (Inventory) refs
        private LockerFilter _lockerFilter = LockerFilter.All;
        private readonly Dictionary<LockerFilter, Image> _lockerFilterButtons = new Dictionary<LockerFilter, Image>();
        private Text _lockerHeaderLabel;
        private Transform _lockerContent;

        // Interactive 3-Slot Forge Combine refs
        private readonly List<PartInstance> _forgeCrucible = new List<PartInstance>();
        private readonly Image[] _forgeSlotBg = new Image[PartForgeManager.SacrificeCount];
        private readonly Text[] _forgeSlotTitle = new Text[PartForgeManager.SacrificeCount];
        private readonly Text[] _forgeSlotSub = new Text[PartForgeManager.SacrificeCount];
        private Text _forgeHeaderLabel;
        private Button _forgeSmeltBtn;
        private Text _forgeSmeltBtnText;
        private Transform _forgePickerContent;
        private Text _forgeResultTitle;
        private Text _forgeResultDetail;

        // Trade (Multiplayer P2P) refs
        private Text _tradeHeaderLabel;
        private Transform _tradeContent;
        private bool _tradeShowMyParts;
        private Image _tradeTabBuyBtn;
        private Image _tradeTabSellBtn;
        private bool _tradeHooked;

        // Coach refs
        private Transform _coachContent;
        private bool _coachShowUpgrades;
        private Image _coachTabLookBtn;
        private Image _coachTabUpgradesBtn;

        // Black Market (Outside Back Alley) refs
        private Text _bmHeaderLabel;
        private Transform _bmContent;
        private bool _bmShowChips;
        private Image _bmTabPartsBtn;
        private Image _bmTabChipsBtn;
        private GameObject _bmCrateBoxGo;
        private Button _bmCrateBtn;
        private Text _bmCrateResult;

        // Repair Bay refs
        private Text _repairIntegrityLabel;
        private Button _repairPatchBtn;
        private Text _repairPatchText;
        private Button _repairFullBtn;
        private Text _repairFullText;

        private static Transform MakeScrollContent(Transform parent, string name, float topInset, float bottomInset = 0f)
        {
            var viewport = MenuUI.NewRect(parent, name + "Viewport");
            MenuUI.Place(viewport, Vector2.zero, Vector2.one, new Vector2(0f, bottomInset), new Vector2(0f, -topInset));
            viewport.gameObject.AddComponent<RectMask2D>();
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 48f;

            var content = MenuUI.NewRect(viewport, name + "Content");
            MenuUI.Place(content, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
            content.pivot = new Vector2(0.5f, 1f);
            MenuUI.VStack(content.gameObject, 8f, 6);
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = content;
            scroll.viewport = viewport;
            return content;
        }

        private void EnsureTradeHooks()
        {
            if (_tradeHooked) return;
            var party = PartySession.Existing;
            if (party == null) return;
            _tradeHooked = true;
            party.SquadTradeChanged += OnSquadTradeChanged;
        }

        private void OnSquadTradeChanged()
        {
            if (_inGarage && _hubScreen == HubScreen.Trade) RefreshAll();
        }

        private void ExitAllHubStages()
        {
            if (_forgeStage != null) _forgeStage.ExitView();
            if (_hubEnvStages != null) _hubEnvStages.ExitView();
            if (_dojoStage != null) _dojoStage.ExitView();
        }

        private void SelectHubScreen(HubScreen screen)
        {
            EnsureTradeHooks();
            _hubScreen = screen;
            _colorPicker?.Hide();

            foreach (var kv in _hubScreenRoots)
            {
                if (kv.Value != null) kv.Value.SetActive(kv.Key == screen);
            }
            foreach (var kv in _hubNavButtons)
            {
                if (kv.Value == null) continue;
                if (kv.Key == screen)
                {
                    kv.Value.color = kv.Key == HubScreen.BlackMarket ? IronFaunaPalette.ContrabandRed
                                   : kv.Key == HubScreen.Forge ? IronFaunaPalette.OrangeJointCore
                                   : kv.Key == HubScreen.Dojo ? IronFaunaPalette.CrimsonFront
                                   : kv.Key == HubScreen.Locker ? IronFaunaPalette.CyanEnergy
                                   : IronFaunaPalette.UiSelect;
                }
                else
                {
                    kv.Value.color = IronFaunaPalette.UiButton;
                }
            }

            Camera cam = _stage != null ? _stage.StageCamera : Camera.main;

            // Route camera cleanly to each station's dedicated 3D environment
            if (screen == HubScreen.Forge)
            {
                if (_forgeStage == null) _forgeStage = ForgeSmithStage.Build();
                if (_hubEnvStages != null) _hubEnvStages.ExitView();
                if (_dojoStage != null) _dojoStage.ExitView();
                if (_stage != null) { _stage.enabled = false; _stage.allowUserOrbit = false; }
                if (_pit != null) _pit.ExitView();
                _forgeStage.EnterView(cam);
            }
            else if (screen == HubScreen.Dojo)
            {
                if (_dojoStage == null) _dojoStage = DojoStage.Build();
                if (_forgeStage != null) _forgeStage.ExitView();
                if (_hubEnvStages != null) _hubEnvStages.ExitView();
                if (_stage != null) { _stage.enabled = false; _stage.allowUserOrbit = false; }
                if (_pit != null) _pit.ExitView();
                _dojoStage.EnterView(cam, _loadout);
            }
            else if (screen == HubScreen.Locker || screen == HubScreen.BlackMarket || screen == HubScreen.Trade || screen == HubScreen.Coach)
            {
                if (_hubEnvStages == null) _hubEnvStages = HubEnvironmentStages.Build();
                if (_forgeStage != null) _forgeStage.ExitView();
                if (_dojoStage != null) _dojoStage.ExitView();
                if (_stage != null) { _stage.enabled = false; _stage.allowUserOrbit = false; }
                if (_pit != null) _pit.ExitView();
                HubEnvironmentStages.Mode envMode = screen == HubScreen.Locker ? HubEnvironmentStages.Mode.LockerRoom
                                                  : screen == HubScreen.BlackMarket ? HubEnvironmentStages.Mode.BackAlley
                                                  : screen == HubScreen.Trade ? HubEnvironmentStages.Mode.TradeDesk
                                                  : HubEnvironmentStages.Mode.CoachStudio;
                _hubEnvStages.EnterView(envMode, cam);
            }
            else
            {
                if (_forgeStage != null) _forgeStage.ExitView();
                if (_hubEnvStages != null) _hubEnvStages.ExitView();
                if (_dojoStage != null) _dojoStage.ExitView();
                if (_stage != null)
                {
                    _stage.enabled = true;
                    _stage.allowUserOrbit = true;
                }
                if (_pit != null)
                {
                    if (_pitDirector != null) _pitDirector.SetGaragePause(true);
                    _pit.SetGarageSpotlightMode(true);
                    if (_stage != null) _stage.DockInPitRing(true, LobbyPitArena.DeckTop, ShowcaseOffset);
                }
                FrameCameraForTab();
                _stage?.SnapCamera();
            }

            RefreshAll();
        }

        // ------------------------------------------------------------------ 1. STORAGE LOCKER (INVENTORY SCREEN)
        private void BuildLockerScreen(Transform garageRoot)
        {
            var screen = MenuUI.NewRect(garageRoot, "Screen_Locker");
            MenuUI.Fill(screen);
            _hubScreenRoots[HubScreen.Locker] = screen.gameObject;

            // Left panel holds Inventory; right half stays OPEN showing the 3D Storage Locker Room!
            var panel = MenuUI.Panel(screen, "LockerPanel", IronFaunaPalette.WithAlpha(IronFaunaPalette.UiPanel, 0.86f));
            MenuUI.Place(panel.rectTransform, Vector2.zero, new Vector2(0f, 1f), new Vector2(28f, 32f), new Vector2(1060f, -104f));

            var title = MenuUI.Label(panel.transform, "STORAGE LOCKER  //  PART INVENTORY", 28, IronFaunaPalette.CyanEnergy, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(title.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(22f, -56f), new Vector2(-22f, -10f));
            MenuUI.Fit(title, 16);

            _lockerHeaderLabel = MenuUI.Label(panel.transform, "", 20, IronFaunaPalette.UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(_lockerHeaderLabel.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(22f, -94f), new Vector2(-22f, -56f));
            MenuUI.Fit(_lockerHeaderLabel, 14);

            // Slot Filter Row
            var filterRow = MenuUI.NewRect(panel.transform, "LockerFilters");
            MenuUI.Place(filterRow, new Vector2(0f, 1f), Vector2.one, new Vector2(18f, -152f), new Vector2(-18f, -100f));
            var fh = MenuUI.HStack(filterRow.gameObject, 8f, 0); fh.childForceExpandWidth = true;
            foreach (LockerFilter lf in Enum.GetValues(typeof(LockerFilter)))
            {
                LockerFilter cap = lf;
                var b = MenuUI.CreateButton(filterRow, lf.ToString().ToUpperInvariant(), 20, IronFaunaPalette.UiButton, IronFaunaPalette.CyanEnergy, IronFaunaPalette.UiText, () =>
                {
                    _lockerFilter = cap;
                    RefreshAll();
                });
                MenuUI.Size(b, 50f, 80f, 1f);
                var t = b.GetComponentInChildren<Text>(); if (t != null) MenuUI.Fit(t, 14);
                _lockerFilterButtons[lf] = b.targetGraphic as Image;
            }

            _lockerContent = MakeScrollContent(panel.transform, "LockerList", 162f, 16f);

            // Right-bottom quick shortcuts
            var quickRow = MenuUI.NewRect(screen, "LockerQuickBar");
            MenuUI.Place(quickRow, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-640f, 32f), new Vector2(-28f, 102f));
            var qh = MenuUI.HStack(quickRow.gameObject, 12f, 0); qh.childForceExpandWidth = true;
            var goForge = MenuUI.CreateButton(quickRow, "OPEN FORGE", 21, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.RarityLegendary, IronFaunaPalette.UiText, () => SelectHubScreen(HubScreen.Forge));
            MenuUI.Size(goForge, 68f, 160f, 1f);
            var goShop = MenuUI.CreateButton(quickRow, "BACK TO SHOP", 21, IronFaunaPalette.UiButton, IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, () => SelectHubScreen(HubScreen.Shop));
            MenuUI.Size(goShop, 68f, 160f, 1f);

            screen.gameObject.SetActive(false);
        }

        private static bool MatchesLockerFilter(ClamshellSlot slot, LockerFilter f)
        {
            if (f == LockerFilter.All) return true;
            if (f == LockerFilter.Head) return slot == ClamshellSlot.HeadFront || slot == ClamshellSlot.HeadBack;
            if (f == LockerFilter.Body) return slot == ClamshellSlot.BodyFront || slot == ClamshellSlot.BodyBack;
            if (f == LockerFilter.Arms)
                return slot == ClamshellSlot.ShoulderFront || slot == ClamshellSlot.ShoulderBack
                    || slot == ClamshellSlot.UpperArmFront || slot == ClamshellSlot.UpperArmBack
                    || slot == ClamshellSlot.LowerArmFront || slot == ClamshellSlot.LowerArmBack
                    || slot == ClamshellSlot.HandFront || slot == ClamshellSlot.HandBack;
            return slot == ClamshellSlot.ThighFront || slot == ClamshellSlot.ThighBack
                || slot == ClamshellSlot.CalfFront || slot == ClamshellSlot.CalfBack
                || slot == ClamshellSlot.FootFront || slot == ClamshellSlot.FootBack;
        }

        private void RefreshLockerScreen(PilotProfile pilot)
        {
            if (_lockerContent == null) return;
            for (int i = _lockerContent.childCount - 1; i >= 0; i--) Destroy(_lockerContent.GetChild(i).gameObject);

            foreach (var kv in _lockerFilterButtons)
            {
                if (kv.Value != null)
                    kv.Value.color = kv.Key == _lockerFilter ? IronFaunaPalette.UiSelect : IronFaunaPalette.UiButton;
            }

            int total = pilot != null && pilot.partInventory != null ? pilot.partInventory.Count : 0;
            int scrap = pilot != null ? pilot.scrap : 0;
            int lv = pilot != null ? pilot.Level : 0;
            if (_lockerHeaderLabel != null)
                _lockerHeaderLabel.text = $"LOCKER PARTS: {total}   //   PILOT LV {lv}   //   {scrap:N0} SCRAP";

            if (pilot == null || pilot.partInventory == null || pilot.partInventory.Count == 0)
            {
                var empty = MenuUI.Label(_lockerContent,
                    "YOUR STORAGE LOCKER IS EMPTY.\n\nBuy standalone armor parts in SHOP, win matches to salvage dropped parts, or crack a crate in the outside BACK ALLEY (BLK MKT).",
                    21, IronFaunaPalette.UiTextDim, TextAnchor.UpperLeft);
                MenuUI.Size(empty, 180f);
                return;
            }

            // Sort: Equipped first, then highest rarity, then highest quality
            var sorted = new List<PartInstance>();
            foreach (var p in pilot.partInventory)
            {
                if (p != null && MatchesLockerFilter(p.slot, _lockerFilter)) sorted.Add(p);
            }
            sorted.Sort((a, b) =>
            {
                bool eqA = pilot.IsPartEquipped(a.uid);
                bool eqB = pilot.IsPartEquipped(b.uid);
                if (eqA != eqB) return eqB.CompareTo(eqA);
                int r = ((int)b.rarity).CompareTo((int)a.rarity);
                return r != 0 ? r : b.qualityPercent.CompareTo(a.qualityPercent);
            });

            if (sorted.Count == 0)
            {
                var none = MenuUI.Label(_lockerContent, $"NO {_lockerFilter.ToString().ToUpperInvariant()} PARTS IN LOCKER.", 20, IronFaunaPalette.UiTextDim, TextAnchor.MiddleLeft);
                MenuUI.Size(none, 60f);
                return;
            }

            foreach (var part in sorted)
            {
                var cap = part;
                Color rCol = part.contraband ? IronFaunaPalette.ContrabandRed : ClamshellCatalog.RarityColor(part.rarity);
                bool eq = pilot.IsPartEquipped(part.uid);

                var row = MenuUI.Panel(_lockerContent, "Lkr_" + part.uid,
                    eq ? IronFaunaPalette.WithAlpha(IronFaunaPalette.UiSelect, 0.50f) : IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.94f));
                MenuUI.Size(row, 102f);

                var stripe = MenuUI.Panel(row.transform, "Stripe", rCol);
                MenuUI.Place(stripe.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(9f, 0f));

                var title = MenuUI.Label(row.transform, (eq ? "[EQUIPPED] " : "") + part.DisplayTitle, 20, rCol, TextAnchor.MiddleLeft, FontStyle.Bold);
                MenuUI.Place(title.rectTransform, new Vector2(0f, 0.54f), new Vector2(0.58f, 1f), new Vector2(18f, 0f), new Vector2(-4f, -2f));
                MenuUI.Fit(title, 14);

                string aff = part.affixes != null && part.affixes.Count > 0 ? $"  //  {part.affixes.Count} PERK{(part.affixes.Count == 1 ? "" : "S")}" : "";
                var sub = MenuUI.Label(row.transform, $"{part.CompactStats}  //  Q:{part.qualityPercent}%  //  DUR:{Mathf.RoundToInt(part.durability)}%{aff}", 17, IronFaunaPalette.UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
                MenuUI.Place(sub.rectTransform, new Vector2(0f, 0.06f), new Vector2(0.58f, 0.54f), new Vector2(18f, 0f), new Vector2(-4f, 0f));
                MenuUI.Fit(sub, 13);

                // EQUIP / UNEQUIP button
                var eqBtn = MenuUI.CreateButton(row.transform, eq ? "UNEQUIP" : "EQUIP", 17,
                    eq ? IronFaunaPalette.UiButton : IronFaunaPalette.UiSelect, IronFaunaPalette.CyanEnergy, IronFaunaPalette.UiText, () =>
                    {
                        if (eq)
                        {
                            _loadout.SetEmpty(cap.slot);
                            pilot.loadout.SetEmpty(cap.slot);
                            pilot.UnequipIfMatches(cap.uid);
                        }
                        else
                        {
                            _loadout.Set(cap.slot, cap.set);
                            pilot.loadout.Set(cap.slot, cap.set);
                            pilot.equippedPartIds[(int)cap.slot] = cap.uid;
                        }
                        PilotStore.Save();
                        Changed();
                    });
                var eqt = eqBtn.GetComponentInChildren<Text>(); if (eqt != null) MenuUI.Fit(eqt, 12);
                MenuUI.Place((RectTransform)eqBtn.transform, new Vector2(0.59f, 0.14f), new Vector2(0.72f, 0.86f), Vector2.zero, Vector2.zero);

                // SEND TO FORGE button (loads directly into Forge Crucible!)
                var fBtn = MenuUI.CreateButton(row.transform, "TO FORGE", 17,
                    eq ? IronFaunaPalette.UiPanel : IronFaunaPalette.OrangeJointCore, IronFaunaPalette.RarityLegendary, IronFaunaPalette.UiText, () =>
                    {
                        if (!eq)
                        {
                            TryAddPartToForgeCrucible(cap);
                            SelectHubScreen(HubScreen.Forge);
                        }
                    });
                fBtn.interactable = !eq && cap.rarity < PartRarity.Mythic;
                var ft = fBtn.GetComponentInChildren<Text>(); if (ft != null) MenuUI.Fit(ft, 12);
                MenuUI.Place((RectTransform)fBtn.transform, new Vector2(0.73f, 0.14f), new Vector2(0.86f, 0.86f), Vector2.zero, Vector2.zero);

                // SCRAP button
                var scBtn = MenuUI.CreateButton(row.transform, $"+{cap.SellPrice}", 17,
                    IronFaunaPalette.CrimsonFront, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.UiText, () =>
                    {
                        _forgeCrucible.Remove(cap);
                        if (TradeSessionManager.QuickSellToDealer(pilot, cap)) RefreshAll();
                    });
                var sct = scBtn.GetComponentInChildren<Text>(); if (sct != null) MenuUI.Fit(sct, 12);
                MenuUI.Place((RectTransform)scBtn.transform, new Vector2(0.87f, 0.14f), new Vector2(0.98f, 0.86f), Vector2.zero, Vector2.zero);
            }
        }

        // ------------------------------------------------------------------ 2. INTERACTIVE FORGE SCREEN (3D CRUCIBLE + ANVIL + BLACKSMITH ROBOT!)
        private void BuildForgeScreen(Transform garageRoot)
        {
            var screen = MenuUI.NewRect(garageRoot, "Screen_Forge");
            MenuUI.Fill(screen);
            _hubScreenRoots[HubScreen.Forge] = screen.gameObject;

            // Left panel: Interactive 3-Slot Combine Crucible + Spare Parts Picker; Right half stays OPEN for the 3D Crucible, Anvil & Blacksmith Robot!
            var panel = MenuUI.Panel(screen, "ForgePanel", IronFaunaPalette.WithAlpha(IronFaunaPalette.UiPanel, 0.86f));
            MenuUI.Place(panel.rectTransform, Vector2.zero, new Vector2(0f, 1f), new Vector2(28f, 32f), new Vector2(1040f, -104f));

            var title = MenuUI.Label(panel.transform, "IRON FOUNDRY  //  COMBINE 3 SAME-TIER PARTS -> 1 HIGHER TIER", 26, IronFaunaPalette.OrangeJointCore, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(title.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(22f, -54f), new Vector2(-22f, -10f));
            MenuUI.Fit(title, 15);

            _forgeHeaderLabel = MenuUI.Label(panel.transform, "", 19, IronFaunaPalette.UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(_forgeHeaderLabel.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(22f, -88f), new Vector2(-22f, -54f));
            MenuUI.Fit(_forgeHeaderLabel, 14);

            // 3 Interactive Crucible Combine Slots
            var slotsRow = MenuUI.NewRect(panel.transform, "CrucibleSlots");
            MenuUI.Place(slotsRow, new Vector2(0f, 1f), Vector2.one, new Vector2(18f, -214f), new Vector2(-18f, -96f));
            var sh = MenuUI.HStack(slotsRow.gameObject, 10f, 0); sh.childForceExpandWidth = true;

            for (int i = 0; i < PartForgeManager.SacrificeCount; i++)
            {
                int slotIdx = i;
                var slotBtn = MenuUI.CreateButton(slotsRow, "", 18, IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.96f), IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, () =>
                {
                    if (slotIdx < _forgeCrucible.Count)
                    {
                        _forgeCrucible.RemoveAt(slotIdx);
                        RefreshAll();
                    }
                });
                MenuUI.Size(slotBtn, 114f, 140f, 1f);
                _forgeSlotBg[i] = slotBtn.targetGraphic as Image;

                var edge = MenuUI.Panel(slotBtn.transform, "TopEdge", IronFaunaPalette.OrangeJointCore);
                edge.raycastTarget = false;
                MenuUI.Place(edge.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -6f), Vector2.zero);

                var st = MenuUI.Label(slotBtn.transform, $"CRUCIBLE SLOT {i + 1}", 19, IronFaunaPalette.HazardYellow, TextAnchor.MiddleCenter, FontStyle.Bold);
                st.raycastTarget = false;
                MenuUI.Place(st.rectTransform, new Vector2(0f, 0.48f), Vector2.one, new Vector2(8f, 0f), new Vector2(-8f, -8f));
                MenuUI.Fit(st, 13);
                _forgeSlotTitle[i] = st;

                var ss = MenuUI.Label(slotBtn.transform, "CLICK PART BELOW TO ADD", 16, IronFaunaPalette.UiTextDim, TextAnchor.MiddleCenter);
                ss.raycastTarget = false;
                MenuUI.Place(ss.rectTransform, Vector2.zero, new Vector2(1f, 0.48f), new Vector2(8f, 6f), new Vector2(-8f, 0f));
                MenuUI.Fit(ss, 12);
                _forgeSlotSub[i] = ss;
            }

            // Interactive Combine Action Bar: AUTO-FILL 3 | CLEAR | SMELT & FORGE!
            var actionRow = MenuUI.NewRect(panel.transform, "ForgeActions");
            MenuUI.Place(actionRow, new Vector2(0f, 1f), Vector2.one, new Vector2(18f, -284f), new Vector2(-18f, -222f));
            var ah = MenuUI.HStack(actionRow.gameObject, 10f, 0); ah.childForceExpandWidth = true;

            var autoBtn = MenuUI.CreateButton(actionRow, "AUTO-FILL 3", 19, IronFaunaPalette.UiButton, IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, AutoFillForgeCrucible);
            MenuUI.Size(autoBtn, 60f, 140f, 0.8f);
            var at = autoBtn.GetComponentInChildren<Text>(); if (at != null) MenuUI.Fit(at, 13);

            var clearBtn = MenuUI.CreateButton(actionRow, "CLEAR", 19, IronFaunaPalette.UiButton, IronFaunaPalette.CrimsonFront, IronFaunaPalette.UiText, () =>
            {
                _forgeCrucible.Clear();
                RefreshAll();
            });
            MenuUI.Size(clearBtn, 60f, 100f, 0.55f);

            _forgeSmeltBtn = MenuUI.CreateButton(actionRow, "PICK 3 SAME-TIER PARTS", 21, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.RarityLegendary, IronFaunaPalette.UiText, ExecuteInteractiveForge);
            MenuUI.Size(_forgeSmeltBtn, 60f, 240f, 1.8f);
            _forgeSmeltBtnText = _forgeSmeltBtn.GetComponentInChildren<Text>();
            if (_forgeSmeltBtnText != null) MenuUI.Fit(_forgeSmeltBtnText, 13);

            // Picker header
            var pickHdr = MenuUI.Label(panel.transform, "YOUR UNEQUIPPED SPARE PARTS (CLICK TO LOAD INTO CRUCIBLE):", 19, IronFaunaPalette.HazardYellow, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(pickHdr.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(22f, -324f), new Vector2(-22f, -290f));
            MenuUI.Fit(pickHdr, 13);

            _forgePickerContent = MakeScrollContent(panel.transform, "ForgePicker", 328f, 142f);

            // Bottom Forged Output Banner
            var resBox = MenuUI.Panel(panel.transform, "ForgeResultBox", IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.96f));
            MenuUI.Place(resBox.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(18f, 16f), new Vector2(-18f, 132f));
            var resEdge = MenuUI.Panel(resBox.transform, "Edge", IronFaunaPalette.OrangeJointCore);
            MenuUI.Place(resEdge.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(8f, 0f));

            _forgeResultTitle = MenuUI.Label(resBox.transform, "LOAD 3 SAME-TIER PARTS INTO THE CRUCIBLE ABOVE", 21, IronFaunaPalette.HazardYellow, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(_forgeResultTitle.rectTransform, new Vector2(0f, 0.54f), Vector2.one, new Vector2(20f, 0f), new Vector2(-16f, -6f));
            MenuUI.Fit(_forgeResultTitle, 14);

            _forgeResultDetail = MenuUI.Label(resBox.transform, "Tip: Combining 3 parts of the same slot (e.g. 3 Heads) favors forging that slot in the next tier up!", 18, IronFaunaPalette.UiText, TextAnchor.MiddleLeft);
            MenuUI.Place(_forgeResultDetail.rectTransform, Vector2.zero, new Vector2(1f, 0.54f), new Vector2(20f, 6f), new Vector2(-16f, 0f));
            MenuUI.Fit(_forgeResultDetail, 13);

            // Bottom-right quick return
            var backShop = MenuUI.CreateButton(screen, "RETURN TO SHOP", 22, IronFaunaPalette.UiButton, IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, () => SelectHubScreen(HubScreen.Shop));
            MenuUI.Place((RectTransform)backShop.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-340f, 32f), new Vector2(-28f, 102f));

            screen.gameObject.SetActive(false);
        }

        private void TryAddPartToForgeCrucible(PartInstance part)
        {
            if (part == null || part.rarity >= PartRarity.Mythic) return;
            if (_forgeCrucible.Contains(part)) return;
            // If user picks a different tier than what's already loaded, reset crucible to start fresh on that tier!
            if (_forgeCrucible.Count > 0 && _forgeCrucible[0] != null && _forgeCrucible[0].rarity != part.rarity)
            {
                _forgeCrucible.Clear();
            }
            if (_forgeCrucible.Count < PartForgeManager.SacrificeCount)
            {
                _forgeCrucible.Add(part);
            }
        }

        private void AutoFillForgeCrucible()
        {
            var pilot = PilotStore.GaragePilot;
            if (pilot == null) return;
            _forgeCrucible.Clear();
            for (int t = 0; t < (int)PartRarity.Mythic; t++)
            {
                var tier = (PartRarity)t;
                var cands = PartForgeManager.GetSacrificeCandidates(pilot, tier);
                if (cands.Count >= PartForgeManager.SacrificeCount)
                {
                    for (int i = 0; i < PartForgeManager.SacrificeCount; i++) _forgeCrucible.Add(cands[i]);
                    break;
                }
            }
            RefreshAll();
        }

        private void ExecuteInteractiveForge()
        {
            var pilot = PilotStore.GaragePilot;
            if (pilot == null) return;
            var forged = PartForgeManager.ForgeSelectedParts(pilot, _forgeCrucible);
            if (forged != null)
            {
                _forgeCrucible.Clear();
                Color toCol = ClamshellCatalog.RarityColor(forged.rarity);
                _forgeStage?.TriggerForgeSlam(toCol);
                if (_forgeResultTitle != null) { _forgeResultTitle.text = "FORGED: " + forged.DisplayTitle; _forgeResultTitle.color = toCol; }
                if (_forgeResultDetail != null) _forgeResultDetail.text = $"{forged.CompactStats}  //  Q:{forged.qualityPercent}%  //  {FormatAffixes(forged).Replace("\n", " | ")}";
                RefreshAll();
            }
        }

        private void RefreshForge(PilotProfile pilot)
        {
            if (_forgePickerContent == null) return;
            // Prune any crucible item no longer in inventory or now equipped
            for (int i = _forgeCrucible.Count - 1; i >= 0; i--)
            {
                var p = _forgeCrucible[i];
                if (p == null || pilot == null || pilot.partInventory == null || !pilot.partInventory.Contains(p) || pilot.IsPartEquipped(p.uid))
                    _forgeCrucible.RemoveAt(i);
            }

            int lv = pilot != null ? pilot.Level : 0;
            int cr = pilot != null ? pilot.scrap : 0;
            if (_forgeHeaderLabel != null)
                _forgeHeaderLabel.text = $"PILOT LV {lv}   //   {cr:N0} SCRAP   //   CLICK ANY 3 SPARES OF THE SAME TIER TO COMBINE";

            // Refresh 3 Crucible Slots
            for (int i = 0; i < PartForgeManager.SacrificeCount; i++)
            {
                if (i < _forgeCrucible.Count && _forgeCrucible[i] != null)
                {
                    var p = _forgeCrucible[i];
                    Color c = ClamshellCatalog.RarityColor(p.rarity);
                    if (_forgeSlotBg[i] != null) _forgeSlotBg[i].color = IronFaunaPalette.WithAlpha(c, 0.24f);
                    if (_forgeSlotTitle[i] != null) { _forgeSlotTitle[i].text = $"[{ClamshellCatalog.RarityLabel(p.rarity)}] {ClamshellCatalog.PartName(p.slot, p.set).ToUpperInvariant()}"; _forgeSlotTitle[i].color = c; }
                    if (_forgeSlotSub[i] != null) { _forgeSlotSub[i].text = $"{p.slot} // Q:{p.qualityPercent}% (CLICK TO REMOVE)"; _forgeSlotSub[i].color = IronFaunaPalette.UiText; }
                }
                else
                {
                    if (_forgeSlotBg[i] != null) _forgeSlotBg[i].color = IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.94f);
                    if (_forgeSlotTitle[i] != null) { _forgeSlotTitle[i].text = $"CRUCIBLE SLOT {i + 1}"; _forgeSlotTitle[i].color = IronFaunaPalette.UiTextDim; }
                    if (_forgeSlotSub[i] != null) { _forgeSlotSub[i].text = "EMPTY — CLICK PART BELOW"; _forgeSlotSub[i].color = IronFaunaPalette.UiTextDim; }
                }
            }

            bool canSmelt = PartForgeManager.CanForgeSelected(pilot, _forgeCrucible, out PartRarity outTier, out _, out string smeltMsg);
            if (_forgeSmeltBtn != null)
            {
                _forgeSmeltBtn.interactable = canSmelt;
                var img = _forgeSmeltBtn.targetGraphic as Image;
                if (img != null) img.color = canSmelt ? IronFaunaPalette.OrangeJointCore : IronFaunaPalette.UiButton;
            }
            if (_forgeSmeltBtnText != null) _forgeSmeltBtnText.text = smeltMsg;

            // Rebuild unequipped spare parts picker
            for (int i = _forgePickerContent.childCount - 1; i >= 0; i--) Destroy(_forgePickerContent.GetChild(i).gameObject);

            var spares = new List<PartInstance>();
            if (pilot != null && pilot.partInventory != null)
            {
                foreach (var item in pilot.partInventory)
                {
                    if (item != null && !pilot.IsPartEquipped(item.uid) && item.rarity < PartRarity.Mythic)
                        spares.Add(item);
                }
            }

            if (spares.Count == 0)
            {
                var none = MenuUI.Label(_forgePickerContent,
                    "NO UNEQUIPPED SPARE PARTS TO FORGE YET.\n\nBuy parts in SHOP or salvage loot from matches, then unequip spares in LOCKER to combine 3 into a higher tier!",
                    20, IronFaunaPalette.UiTextDim, TextAnchor.UpperLeft);
                MenuUI.Size(none, 130f);
                return;
            }

            PartRarity? activeTier = _forgeCrucible.Count > 0 ? (PartRarity?)_forgeCrucible[0].rarity : null;
            spares.Sort((a, b) =>
            {
                if (activeTier.HasValue)
                {
                    bool ma = a.rarity == activeTier.Value;
                    bool mb = b.rarity == activeTier.Value;
                    if (ma != mb) return mb.CompareTo(ma);
                }
                int r = ((int)a.rarity).CompareTo((int)b.rarity);
                return r != 0 ? r : a.qualityPercent.CompareTo(b.qualityPercent);
            });

            foreach (var part in spares)
            {
                var cap = part;
                bool inCrucible = _forgeCrucible.Contains(cap);
                bool matchesActive = !activeTier.HasValue || cap.rarity == activeTier.Value;
                Color rCol = ClamshellCatalog.RarityColor(cap.rarity);

                var row = MenuUI.Panel(_forgePickerContent, "FP_" + cap.uid,
                    inCrucible ? IronFaunaPalette.WithAlpha(IronFaunaPalette.OrangeJointCore, 0.35f)
                    : IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, matchesActive ? 0.94f : 0.65f));
                MenuUI.Size(row, 84f);

                var stripe = MenuUI.Panel(row.transform, "Stripe", rCol);
                MenuUI.Place(stripe.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(8f, 0f));

                var title = MenuUI.Label(row.transform, cap.DisplayTitle, 19, matchesActive ? rCol : IronFaunaPalette.UiTextDim, TextAnchor.MiddleLeft, FontStyle.Bold);
                MenuUI.Place(title.rectTransform, new Vector2(0f, 0.52f), new Vector2(0.75f, 1f), new Vector2(18f, 0f), new Vector2(-4f, 0f));
                MenuUI.Fit(title, 13);

                var sub = MenuUI.Label(row.transform, $"{cap.CompactStats}  //  Q:{cap.qualityPercent}%", 17, IronFaunaPalette.UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
                MenuUI.Place(sub.rectTransform, new Vector2(0f, 0.06f), new Vector2(0.75f, 0.52f), new Vector2(18f, 0f), new Vector2(-4f, 0f));
                MenuUI.Fit(sub, 13);

                string bLabel = inCrucible ? "IN CRUCIBLE" : (_forgeCrucible.Count >= PartForgeManager.SacrificeCount && matchesActive ? "FULL" : "ADD +");
                var addBtn = MenuUI.CreateButton(row.transform, bLabel, 17,
                    inCrucible ? IronFaunaPalette.UiButton : IronFaunaPalette.OrangeJointCore, IronFaunaPalette.RarityLegendary, IronFaunaPalette.UiText, () =>
                    {
                        if (inCrucible) _forgeCrucible.Remove(cap);
                        else TryAddPartToForgeCrucible(cap);
                        RefreshAll();
                    });
                var abt = addBtn.GetComponentInChildren<Text>(); if (abt != null) MenuUI.Fit(abt, 12);
                MenuUI.Place((RectTransform)addBtn.transform, new Vector2(0.77f, 0.14f), new Vector2(0.98f, 0.86f), Vector2.zero, Vector2.zero);
            }
        }

        // ------------------------------------------------------------------ 3. IRONNET TRADE SCREEN (3D COACH AT COMPUTER ON RIGHT HALF!)
        private void BuildTradeScreen(Transform garageRoot)
        {
            var screen = MenuUI.NewRect(garageRoot, "Screen_Trade");
            MenuUI.Fill(screen);
            _hubScreenRoots[HubScreen.Trade] = screen.gameObject;

            // Left panel holds IronNet P2P Trade; right half stays OPEN showing your 3D Coach using the internet computer desk!
            var panel = MenuUI.Panel(screen, "TradePanel", IronFaunaPalette.WithAlpha(IronFaunaPalette.UiPanel, 0.86f));
            MenuUI.Place(panel.rectTransform, Vector2.zero, new Vector2(0f, 1f), new Vector2(28f, 32f), new Vector2(1080f, -104f));

            var title = MenuUI.Label(panel.transform, "IRONNET TRADE TERMINAL  //  PLAYER-TO-PLAYER", 26, IronFaunaPalette.CyanEnergy, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(title.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(22f, -54f), new Vector2(-22f, -10f));
            MenuUI.Fit(title, 15);

            _tradeHeaderLabel = MenuUI.Label(panel.transform, "", 19, IronFaunaPalette.HazardYellow, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(_tradeHeaderLabel.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(22f, -90f), new Vector2(-22f, -54f));
            MenuUI.Fit(_tradeHeaderLabel, 13);

            // Two clear sub-tabs: BUY FROM PLAYERS | POST MY PARTS
            var tabRow = MenuUI.NewRect(panel.transform, "TradeSubTabs");
            MenuUI.Place(tabRow, new Vector2(0f, 1f), Vector2.one, new Vector2(18f, -152f), new Vector2(-18f, -96f));
            var th = MenuUI.HStack(tabRow.gameObject, 10f, 0); th.childForceExpandWidth = true;

            var buyTab = MenuUI.CreateButton(tabRow, "BROWSE PLAYER LISTINGS", 20, IronFaunaPalette.UiSelect, IronFaunaPalette.CyanEnergy, IronFaunaPalette.UiText, () => { _tradeShowMyParts = false; RefreshAll(); });
            MenuUI.Size(buyTab, 54f, 180f, 1f);
            _tradeTabBuyBtn = buyTab.targetGraphic as Image;

            var sellTab = MenuUI.CreateButton(tabRow, "POST MY PARTS FOR TRADE", 20, IronFaunaPalette.UiButton, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.UiText, () => { _tradeShowMyParts = true; RefreshAll(); });
            MenuUI.Size(sellTab, 54f, 180f, 1f);
            _tradeTabSellBtn = sellTab.targetGraphic as Image;

            _tradeContent = MakeScrollContent(panel.transform, "TradeList", 162f, 16f);

            var backShop = MenuUI.CreateButton(screen, "RETURN TO SHOP", 22, IronFaunaPalette.UiButton, IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, () => SelectHubScreen(HubScreen.Shop));
            MenuUI.Place((RectTransform)backShop.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-340f, 32f), new Vector2(-28f, 102f));

            screen.gameObject.SetActive(false);
        }

        private void RefreshTradeScreen(PilotProfile pilot)
        {
            if (_tradeContent == null) return;
            for (int i = _tradeContent.childCount - 1; i >= 0; i--) Destroy(_tradeContent.GetChild(i).gameObject);

            if (_tradeTabBuyBtn != null) _tradeTabBuyBtn.color = !_tradeShowMyParts ? IronFaunaPalette.UiSelect : IronFaunaPalette.UiButton;
            if (_tradeTabSellBtn != null) _tradeTabSellBtn.color = _tradeShowMyParts ? IronFaunaPalette.OrangeJointCore : IronFaunaPalette.UiButton;

            var party = PartySession.Existing;
            bool online = party != null && party.Online && party.Connected;
            int scrap = pilot != null ? pilot.scrap : 0;
            int invCount = pilot != null && pilot.partInventory != null ? pilot.partInventory.Count : 0;
            int squadCount = party != null ? party.Members.Count : 1;

            if (_tradeHeaderLabel != null)
            {
                string mode = online
                    ? $"ONLINE SQUAD ROOM {party.JoinCode} ({squadCount}/4)"
                    : "OFFLINE LOCAL TRADE (OPEN SQUAD TOP-RIGHT TO GO ONLINE)";
                _tradeHeaderLabel.text = $"{mode}   //   {scrap:N0} CR   //   MY PARTS: {invCount}";
            }

            if (party != null && party.Members.Count > 0)
            {
                var names = new List<string>();
                foreach (var m in party.Members) names.Add($"{m.name} (LV {m.level}{(m.isHost ? " HOST" : "")})");
                var squadRow = MenuUI.Label(_tradeContent, "CONNECTED: " + string.Join("  ·  ", names), 18, online ? IronFaunaPalette.UiStatusGood : IronFaunaPalette.UiAccent, TextAnchor.MiddleLeft, FontStyle.Bold);
                MenuUI.Size(squadRow, 34f);
                MenuUI.Fit(squadRow, 13);
            }

            if (!_tradeShowMyParts)
            {
                IReadOnlyList<BazaarListing> activeListings = online ? (IReadOnlyList<BazaarListing>)party.SquadTrades : TradeSessionManager.Listings;

                if (activeListings.Count == 0)
                {
                    var emptyL = MenuUI.Label(_tradeContent,
                        online
                            ? "NO SQUAD LISTINGS ONLINE YET.\n\nSwitch to POST MY PARTS FOR TRADE above to put a spare part on IronNet for your friends, or wait for a squadmate to list a part!"
                            : "NO PLAYER LISTINGS YET.\n\nClick SQUAD (1/4) in the top-right to HOST or JOIN a multiplayer room so your Coach can trade live over IronNet with friends — or switch to POST MY PARTS FOR TRADE to trade with local pilots.",
                        20, IronFaunaPalette.UiTextDim, TextAnchor.UpperLeft);
                    MenuUI.Size(emptyL, 190f);
                    return;
                }

                foreach (var listing in activeListings)
                {
                    if (listing == null || listing.part == null) continue;
                    var cap = listing;
                    Color rCol = ClamshellCatalog.RarityColor(listing.part.rarity);
                    bool mine = online
                        ? listing.sellerMemberId == party.LocalId
                        : (pilot != null && string.Equals(listing.sellerName, pilot.name, StringComparison.OrdinalIgnoreCase));

                    var row = MenuUI.Panel(_tradeContent, "Trade_" + listing.listingId, IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.94f));
                    MenuUI.Size(row, 98f);

                    var stripe = MenuUI.Panel(row.transform, "RStripe", rCol);
                    MenuUI.Place(stripe.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(8f, 0f));

                    var title = MenuUI.Label(row.transform, $"{listing.part.DisplayTitle}  //  SELLER: {listing.sellerName}", 20, rCol, TextAnchor.MiddleLeft, FontStyle.Bold);
                    MenuUI.Place(title.rectTransform, new Vector2(0f, 0.52f), new Vector2(0.73f, 1f), new Vector2(18f, 0f), new Vector2(-4f, 0f));
                    MenuUI.Fit(title, 14);

                    var sub = MenuUI.Label(row.transform, $"{listing.part.CompactStats}  //  Q:{listing.part.qualityPercent}%", 18, IronFaunaPalette.UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
                    MenuUI.Place(sub.rectTransform, new Vector2(0f, 0.06f), new Vector2(0.73f, 0.52f), new Vector2(18f, 0f), new Vector2(-4f, 0f));
                    MenuUI.Fit(sub, 13);

                    int reqLv = ClamshellCatalog.RequiredLevel(listing.part.rarity);
                    bool lvLocked = !mine && pilot != null && pilot.Level < reqLv;
                    string actLabel = mine ? "CANCEL" : (lvLocked ? $"LV {reqLv}" : $"BUY {listing.askScrap}");
                    var actBtn = MenuUI.CreateButton(row.transform, actLabel, 18,
                        (mine || lvLocked) ? IronFaunaPalette.UiButton : IronFaunaPalette.UiSelect, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.UiText, () =>
                        {
                            if (lvLocked) return;
                            bool ok = online
                                ? (mine ? party.CancelSquadTrade(cap.listingId, pilot) : party.BuySquadTrade(cap.listingId, pilot))
                                : TradeSessionManager.BuyListing(pilot, cap);
                            if (ok) RefreshAll();
                        });
                    actBtn.interactable = mine || (!lvLocked && pilot != null && pilot.scrap >= listing.askScrap);
                    MenuUI.Place((RectTransform)actBtn.transform, new Vector2(0.75f, 0.14f), new Vector2(0.98f, 0.86f), Vector2.zero, Vector2.zero);
                }
            }
            else
            {
                if (pilot == null || pilot.partInventory == null || pilot.partInventory.Count == 0)
                {
                    var emptyR = MenuUI.Label(_tradeContent,
                        "NO SPARE PARTS IN LOCKER TO POST.\n\nWin matches to salvage dropped parts or buy parts in SHOP, then post them here to trade with other players!",
                        20, IronFaunaPalette.UiTextDim, TextAnchor.UpperLeft);
                    MenuUI.Size(emptyR, 150f);
                    return;
                }

                foreach (var part in new List<PartInstance>(pilot.partInventory))
                {
                    if (part == null) continue;
                    var cap = part;
                    Color rCol = ClamshellCatalog.RarityColor(part.rarity);
                    bool eq = pilot.IsPartEquipped(part.uid);

                    var row = MenuUI.Panel(_tradeContent, "Inv_" + part.uid, IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.94f));
                    MenuUI.Size(row, 98f);

                    var stripe = MenuUI.Panel(row.transform, "RStripe", rCol);
                    MenuUI.Place(stripe.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(8f, 0f));

                    var title = MenuUI.Label(row.transform, (eq ? "[EQUIPPED] " : "") + part.DisplayTitle, 19, rCol, TextAnchor.MiddleLeft, FontStyle.Bold);
                    MenuUI.Place(title.rectTransform, new Vector2(0f, 0.52f), new Vector2(0.54f, 1f), new Vector2(18f, 0f), new Vector2(-4f, 0f));
                    MenuUI.Fit(title, 13);

                    var sub = MenuUI.Label(row.transform, $"{part.CompactStats}  //  Q:{part.qualityPercent}%", 17, IronFaunaPalette.UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
                    MenuUI.Place(sub.rectTransform, new Vector2(0f, 0.06f), new Vector2(0.54f, 0.52f), new Vector2(18f, 0f), new Vector2(-4f, 0f));
                    MenuUI.Fit(sub, 13);

                    int askLow = Mathf.Max(25, Mathf.RoundToInt(cap.valueScrap * 0.65f));
                    int askMid = Mathf.Max(50, Mathf.RoundToInt(cap.valueScrap * 0.95f));
                    int askHigh = Mathf.Max(75, Mathf.RoundToInt(cap.valueScrap * 1.25f));

                    void PostAt(int price)
                    {
                        _forgeCrucible.Remove(cap);
                        bool ok = online
                            ? party.ListPartInSquadTrade(pilot, cap, price)
                            : TradeSessionManager.ListPartForSale(pilot, cap, price);
                        if (ok) { _tradeShowMyParts = false; RefreshAll(); }
                    }

                    var bLow = MenuUI.CreateButton(row.transform, $"POST {askLow}", 16, IronFaunaPalette.UiSelect, IronFaunaPalette.RarityLegendary, IronFaunaPalette.UiText, () => PostAt(askLow));
                    var tl = bLow.GetComponentInChildren<Text>(); if (tl != null) MenuUI.Fit(tl, 12);
                    MenuUI.Place((RectTransform)bLow.transform, new Vector2(0.55f, 0.14f), new Vector2(0.69f, 0.86f), Vector2.zero, Vector2.zero);

                    var bMid = MenuUI.CreateButton(row.transform, $"POST {askMid}", 16, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.RarityLegendary, IronFaunaPalette.UiText, () => PostAt(askMid));
                    var tm = bMid.GetComponentInChildren<Text>(); if (tm != null) MenuUI.Fit(tm, 12);
                    MenuUI.Place((RectTransform)bMid.transform, new Vector2(0.70f, 0.14f), new Vector2(0.84f, 0.86f), Vector2.zero, Vector2.zero);

                    var bHigh = MenuUI.CreateButton(row.transform, $"POST {askHigh}", 16, IronFaunaPalette.CrimsonFront, IronFaunaPalette.RarityLegendary, IronFaunaPalette.UiText, () => PostAt(askHigh));
                    var th = bHigh.GetComponentInChildren<Text>(); if (th != null) MenuUI.Fit(th, 12);
                    MenuUI.Place((RectTransform)bHigh.transform, new Vector2(0.85f, 0.14f), new Vector2(0.98f, 0.86f), Vector2.zero, Vector2.zero);
                }
            }
        }

        // ------------------------------------------------------------------ 4. DEDICATED COACH CUSTOMIZATION STUDIO (LIVE 3D COACH ON RIGHT HALF!)
        private void BuildCoachScreen(Transform garageRoot)
        {
            var screen = MenuUI.NewRect(garageRoot, "Screen_Coach");
            MenuUI.Fill(screen);
            _hubScreenRoots[HubScreen.Coach] = screen.gameObject;

            // Left panel holds Coach Appearance + Pilot Upgrades; right half stays completely OPEN showing your live 3D Coach!
            var panel = MenuUI.Panel(screen, "CoachPanel", IronFaunaPalette.WithAlpha(IronFaunaPalette.UiPanel, 0.86f));
            MenuUI.Place(panel.rectTransform, Vector2.zero, new Vector2(0f, 1f), new Vector2(28f, 32f), new Vector2(1060f, -104f));

            var title = MenuUI.Label(panel.transform, "COACH STUDIO  //  CUSTOMIZE YOUR RINGSIDE COACH", 26, IronFaunaPalette.HazardYellow, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(title.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(22f, -54f), new Vector2(-22f, -10f));
            MenuUI.Fit(title, 15);

            var tabRow = MenuUI.NewRect(panel.transform, "CoachSubTabs");
            MenuUI.Place(tabRow, new Vector2(0f, 1f), Vector2.one, new Vector2(18f, -118f), new Vector2(-18f, -62f));
            var ch = MenuUI.HStack(tabRow.gameObject, 10f, 0); ch.childForceExpandWidth = true;

            var lookTab = MenuUI.CreateButton(tabRow, "APPEARANCE & IDENTITY", 20, IronFaunaPalette.UiSelect, IronFaunaPalette.HazardYellow, IronFaunaPalette.UiText, () => { _coachShowUpgrades = false; RefreshAll(); });
            MenuUI.Size(lookTab, 54f, 180f, 1f);
            _coachTabLookBtn = lookTab.targetGraphic as Image;

            var upgTab = MenuUI.CreateButton(tabRow, "PILOT UPGRADES & STATS", 20, IronFaunaPalette.UiButton, IronFaunaPalette.CyanEnergy, IronFaunaPalette.UiText, () => { _coachShowUpgrades = true; RefreshAll(); });
            MenuUI.Size(upgTab, 54f, 180f, 1f);
            _coachTabUpgradesBtn = upgTab.targetGraphic as Image;

            _coachContent = MakeScrollContent(panel.transform, "CoachContent", 128f, 16f);

            var backShop = MenuUI.CreateButton(screen, "RETURN TO SHOP", 22, IronFaunaPalette.UiButton, IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, () => SelectHubScreen(HubScreen.Shop));
            MenuUI.Place((RectTransform)backShop.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-340f, 32f), new Vector2(-28f, 102f));

            screen.gameObject.SetActive(false);
        }

        private void ApplyCoachLookChange(PilotProfile pilot)
        {
            PilotStore.Save();
            _hubEnvStages?.SyncCoachAppearance(pilot);
            PartySession.Existing?.NotifyLocalProfileChanged();
            RefreshAll();
        }

        private void RefreshCoachScreen(PilotProfile pilot)
        {
            if (_coachContent == null || pilot == null) return;
            for (int i = _coachContent.childCount - 1; i >= 0; i--) Destroy(_coachContent.GetChild(i).gameObject);

            if (_coachTabLookBtn != null) _coachTabLookBtn.color = !_coachShowUpgrades ? IronFaunaPalette.UiSelect : IronFaunaPalette.UiButton;
            if (_coachTabUpgradesBtn != null) _coachTabUpgradesBtn.color = _coachShowUpgrades ? IronFaunaPalette.OrangeJointCore : IronFaunaPalette.UiButton;

            if (!_coachShowUpgrades)
            {
                var nameLbl = MenuUI.Label(_coachContent, "COACH / PILOT NAME:", 19, IronFaunaPalette.UiTextDim, TextAnchor.MiddleLeft, FontStyle.Bold);
                MenuUI.Size(nameLbl, 30f);
                var nameField = BuildInputField(_coachContent, pilot.name);
                MenuUI.Size((RectTransform)nameField.transform, 54f);
                nameField.characterLimit = 16;
                nameField.onEndEdit.AddListener(v =>
                {
                    if (!string.IsNullOrWhiteSpace(v))
                    {
                        pilot.name = v.Trim().ToUpperInvariant();
                        ApplyCoachLookChange(pilot);
                    }
                });

                var clanLbl = MenuUI.Label(_coachContent, "TEAM / CLAN TAG (SHOWN ABOVE COACH IN RING, MAX 6):", 19, IronFaunaPalette.UiTextDim, TextAnchor.MiddleLeft, FontStyle.Bold);
                MenuUI.Size(clanLbl, 30f);
                var clanField = BuildInputField(_coachContent, pilot.clan);
                MenuUI.Size((RectTransform)clanField.transform, 54f);
                clanField.characterLimit = 6;
                clanField.onEndEdit.AddListener(v =>
                {
                    pilot.clan = (v ?? "").Trim().ToUpperInvariant();
                    ApplyCoachLookChange(pilot);
                });

                int suitCount = IronFaunaPalette.CoachSuits.Length;
                var suitCycler = MenuUI.CreateCycler(_coachContent, "Suit color",
                    () => { pilot.coachSuit = ((pilot.coachSuit - 1) % suitCount + suitCount) % suitCount; ApplyCoachLookChange(pilot); },
                    () => { pilot.coachSuit = (pilot.coachSuit + 1) % suitCount; ApplyCoachLookChange(pilot); });
                suitCycler.Value.text = IronFaunaPalette.CoachSuitNames[Mathf.Abs(pilot.coachSuit) % suitCount];

                int skinCount = IronFaunaPalette.CoachSkins.Length;
                var skinCycler = MenuUI.CreateCycler(_coachContent, "Skin / Frame",
                    () => { pilot.coachSkin = ((pilot.coachSkin - 1) % skinCount + skinCount) % skinCount; ApplyCoachLookChange(pilot); },
                    () => { pilot.coachSkin = (pilot.coachSkin + 1) % skinCount; ApplyCoachLookChange(pilot); });
                skinCycler.Value.text = IronFaunaPalette.CoachSkinNames[Mathf.Abs(pilot.coachSkin) % skinCount];

                int hatCount = IronFaunaPalette.CoachHatNames.Length;
                var hatCycler = MenuUI.CreateCycler(_coachContent, "Headgear",
                    () => { pilot.coachHat = ((pilot.coachHat - 1) % hatCount + hatCount) % hatCount; ApplyCoachLookChange(pilot); },
                    () => { pilot.coachHat = (pilot.coachHat + 1) % hatCount; ApplyCoachLookChange(pilot); });
                hatCycler.Value.text = IronFaunaPalette.CoachHatNames[Mathf.Abs(pilot.coachHat) % hatCount];

                int eyeCount = IronFaunaPalette.CoachEyewearNames.Length;
                var eyeCycler = MenuUI.CreateCycler(_coachContent, "Eyewear",
                    () => { pilot.coachEyewear = ((pilot.coachEyewear - 1) % eyeCount + eyeCount) % eyeCount; ApplyCoachLookChange(pilot); },
                    () => { pilot.coachEyewear = (pilot.coachEyewear + 1) % eyeCount; ApplyCoachLookChange(pilot); });
                eyeCycler.Value.text = IronFaunaPalette.CoachEyewearNames[Mathf.Abs(pilot.coachEyewear) % eyeCount];

                int gearCount = IronFaunaPalette.CoachGearNames.Length;
                var gearCycler = MenuUI.CreateCycler(_coachContent, "Outerwear",
                    () => { pilot.coachGear = ((pilot.coachGear - 1) % gearCount + gearCount) % gearCount; ApplyCoachLookChange(pilot); },
                    () => { pilot.coachGear = (pilot.coachGear + 1) % gearCount; ApplyCoachLookChange(pilot); });
                gearCycler.Value.text = IronFaunaPalette.CoachGearNames[Mathf.Abs(pilot.coachGear) % gearCount];

                int accCount = IronFaunaPalette.CoachAccents.Length;
                var accCycler = MenuUI.CreateCycler(_coachContent, "Accent trim",
                    () => { pilot.coachAccent = ((pilot.coachAccent - 1) % accCount + accCount) % accCount; ApplyCoachLookChange(pilot); },
                    () => { pilot.coachAccent = (pilot.coachAccent + 1) % accCount; ApplyCoachLookChange(pilot); });
                accCycler.Value.text = IronFaunaPalette.CoachAccentNames[Mathf.Abs(pilot.coachAccent) % accCount];

                var switchPilot = MenuUI.CreateCycler(_coachContent, "Active pilot",
                    () => { PilotStore.GaragePilotIndex = (PilotStore.GaragePilotIndex - 1 + PilotStore.Count) % PilotStore.Count; _loadout = PilotStore.GaragePilot.loadout.Clone(); _forgeCrucible.Clear(); RebuildMech(); _hubEnvStages?.SyncCoachAppearance(PilotStore.GaragePilot); RefreshAll(); },
                    () => { PilotStore.GaragePilotIndex = (PilotStore.GaragePilotIndex + 1) % PilotStore.Count; _loadout = PilotStore.GaragePilot.loadout.Clone(); _forgeCrucible.Clear(); RebuildMech(); _hubEnvStages?.SyncCoachAppearance(PilotStore.GaragePilot); RefreshAll(); });
                switchPilot.Value.text = $"{pilot.name} ({PilotStore.GaragePilotIndex + 1}/{PilotStore.Count})";

                if (PilotStore.Count < PilotStore.MaxPilots)
                {
                    var newPilot = MenuUI.CreateButton(_coachContent, "+ CREATE NEW LV 0 PILOT", 21, IronFaunaPalette.CrimsonFront, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.UiText, () =>
                    {
                        PilotStore.Create();
                        PilotStore.GaragePilotIndex = PilotStore.Count - 1;
                        _loadout = PilotStore.GaragePilot.loadout.Clone();
                        _forgeCrucible.Clear();
                        RebuildMech();
                        _hubEnvStages?.SyncCoachAppearance(PilotStore.GaragePilot);
                        RefreshAll();
                    });
                    MenuUI.Size(newPilot, 58f);
                }
            }
            else
            {
                int lv = pilot.Level;
                int xpNow = pilot.xp - PilotUpgrades.XpForLevel(lv);
                int xpNeed = PilotUpgrades.XpForLevel(lv + 1) - PilotUpgrades.XpForLevel(lv);
                var hdrR = MenuUI.Label(_coachContent, $"PILOT LV {lv} (XP {xpNow}/{xpNeed})  //  {pilot.wins}W - {pilot.matches - pilot.wins}L ({pilot.knockouts} KOs)  //  {pilot.scrap:N0} CR", 21, IronFaunaPalette.CyanEnergy, TextAnchor.MiddleLeft, FontStyle.Bold);
                MenuUI.Size(hdrR, 44f);
                MenuUI.Fit(hdrR, 14);

                for (int t = 0; t < PilotUpgrades.TrackCount; t++)
                {
                    int track = t;
                    int cur = pilot.UpgradeLevel(track);
                    int cost = PilotUpgrades.NextTierCost(pilot, track);
                    int needLv = PilotUpgrades.NextTierLevelNeeded(pilot, track);
                    bool can = PilotUpgrades.CanUpgrade(pilot, track);

                    var row = MenuUI.Panel(_coachContent, "Track_" + track, IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.94f));
                    MenuUI.Size(row, 86f);

                    var tl = MenuUI.Label(row.transform, $"{PilotUpgrades.TrackNames[track]}  (TIER {cur}/{PilotUpgrades.MaxTier})", 21, IronFaunaPalette.UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
                    MenuUI.Place(tl.rectTransform, new Vector2(0f, 0.52f), new Vector2(0.68f, 1f), new Vector2(16f, 0f), Vector2.zero);
                    MenuUI.Fit(tl, 14);

                    var sub = MenuUI.Label(row.transform, $"{PilotUpgrades.TrackPerTier[track]} PER TIER", 18, IronFaunaPalette.UiAccent, TextAnchor.MiddleLeft);
                    MenuUI.Place(sub.rectTransform, new Vector2(0f, 0.06f), new Vector2(0.68f, 0.52f), new Vector2(16f, 0f), Vector2.zero);
                    MenuUI.Fit(sub, 13);

                    string bTxt = cur >= PilotUpgrades.MaxTier ? "MAXED" : (pilot.Level < needLv ? $"LV {needLv}" : $"BUY {cost} CR");
                    var ub = MenuUI.CreateButton(row.transform, bTxt, 18, can ? IronFaunaPalette.OrangeJointCore : IronFaunaPalette.UiButton, IronFaunaPalette.RarityLegendary, IronFaunaPalette.UiText, () =>
                    {
                        if (PilotUpgrades.Upgrade(pilot, track)) { RebuildMech(); RefreshAll(); }
                    });
                    ub.interactable = can;
                    MenuUI.Place((RectTransform)ub.transform, new Vector2(0.70f, 0.14f), new Vector2(0.98f, 0.86f), Vector2.zero, Vector2.zero);
                }

                var chipHint = MenuUI.Label(_coachContent, "Looking for Illegal Black Market Chips? Visit BLK MKT -> ILLEGAL CHIPS outside in the back alley!", 18, IronFaunaPalette.ContrabandRed, TextAnchor.MiddleLeft, FontStyle.Bold);
                MenuUI.Size(chipHint, 46f);
                MenuUI.Fit(chipHint, 13);
            }
        }

        // ------------------------------------------------------------------ 5. OUTSIDE BACK ALLEY BLACK MARKET (CONTRABAND PARTS + ILLEGAL CHIPS!)
        private void BuildBlackMarketScreen(Transform garageRoot)
        {
            var screen = MenuUI.NewRect(garageRoot, "Screen_BlackMarket");
            MenuUI.Fill(screen);
            _hubScreenRoots[HubScreen.BlackMarket] = screen.gameObject;

            // Left half: Contraband stock & Illegal Chips; Right half stays OPEN showing the 3D Outside Back Alley & shady dealer "Rust-Eye" Giddy!
            var panel = MenuUI.Panel(screen, "BmPanel", IronFaunaPalette.WithAlpha(IronFaunaPalette.UiPanel, 0.86f));
            MenuUI.Place(panel.rectTransform, Vector2.zero, new Vector2(0f, 1f), new Vector2(28f, 32f), new Vector2(1080f, -104f));

            var title = MenuUI.Label(panel.transform, "OUTSIDE BACK ALLEY  //  \"RUST-EYE\" GIDDY'S BLACK MARKET", 26, IronFaunaPalette.ContrabandRed, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(title.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(22f, -54f), new Vector2(-22f, -10f));
            MenuUI.Fit(title, 15);

            _bmHeaderLabel = MenuUI.Label(panel.transform, "", 19, IronFaunaPalette.HazardYellow, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(_bmHeaderLabel.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(22f, -88f), new Vector2(-22f, -54f));
            MenuUI.Fit(_bmHeaderLabel, 14);

            // Sub-tabs: CONTRABAND PARTS (rotates every round) | ILLEGAL CHIPS (permanent combat hardware with trade-offs)
            var tabRow = MenuUI.NewRect(panel.transform, "BmSubTabs");
            MenuUI.Place(tabRow, new Vector2(0f, 1f), Vector2.one, new Vector2(18f, -150f), new Vector2(-18f, -94f));
            var bh = MenuUI.HStack(tabRow.gameObject, 10f, 0); bh.childForceExpandWidth = true;

            var partsTab = MenuUI.CreateButton(tabRow, "CONTRABAND PARTS (ROTATES EVERY ROUND)", 19, IronFaunaPalette.ContrabandRed, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.UiText, () => { _bmShowChips = false; RefreshAll(); });
            MenuUI.Size(partsTab, 54f, 180f, 1f);
            var pt = partsTab.GetComponentInChildren<Text>(); if (pt != null) MenuUI.Fit(pt, 13);
            _bmTabPartsBtn = partsTab.targetGraphic as Image;

            var chipsTab = MenuUI.CreateButton(tabRow, "ILLEGAL CHIPS (BLACK MARKET MODS)", 19, IronFaunaPalette.UiButton, IronFaunaPalette.ContrabandRed, IronFaunaPalette.UiText, () => { _bmShowChips = true; RefreshAll(); });
            MenuUI.Size(chipsTab, 54f, 180f, 1f);
            var cht = chipsTab.GetComponentInChildren<Text>(); if (cht != null) MenuUI.Fit(cht, 13);
            _bmTabChipsBtn = chipsTab.targetGraphic as Image;

            _bmContent = MakeScrollContent(panel.transform, "BmList", 160f, 188f);

            // Bottom Mystery Salvage Crate box inside left panel
            var crateBox = MenuUI.Panel(panel.transform, "BmCrateBox", IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.96f));
            _bmCrateBoxGo = crateBox.gameObject;
            MenuUI.Place(crateBox.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(18f, 16f), new Vector2(-18f, 178f));
            var cEdge = MenuUI.Panel(crateBox.transform, "Edge", IronFaunaPalette.RarityLegendary);
            MenuUI.Place(cEdge.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(8f, 0f));

            _bmCrateBtn = MenuUI.CreateButton(crateBox.transform, $"CRACK BLACK-BOX SALVAGE CRATE ({BlackMarketManager.MysteryCrateCost} CR)", 21,
                IronFaunaPalette.WithAlpha(IronFaunaPalette.RarityLegendary, 0.30f), IronFaunaPalette.RarityLegendary, IronFaunaPalette.RarityLegendary, CrackBlackMarketCrate);
            MenuUI.Place((RectTransform)_bmCrateBtn.transform, new Vector2(0f, 0.54f), Vector2.one, new Vector2(20f, 4f), new Vector2(-16f, -10f));
            var ct = _bmCrateBtn.GetComponentInChildren<Text>(); if (ct != null) MenuUI.Fit(ct, 14);

            _bmCrateResult = MenuUI.Label(crateBox.transform, "Fresh stolen shipment after EVERY round you finish! Crate guarantees Rare -> Mythic standalone part.", 18, IronFaunaPalette.UiText, TextAnchor.MiddleLeft);
            MenuUI.Place(_bmCrateResult.rectTransform, Vector2.zero, new Vector2(1f, 0.54f), new Vector2(20f, 6f), new Vector2(-16f, 0f));
            MenuUI.Fit(_bmCrateResult, 13);

            // Bottom-right quick return inside the building
            var backIn = MenuUI.CreateButton(screen, "BACK INSIDE TO SHOP", 21, IronFaunaPalette.UiButton, IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, () => SelectHubScreen(HubScreen.Shop));
            MenuUI.Place((RectTransform)backIn.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-380f, 32f), new Vector2(-28f, 102f));

            screen.gameObject.SetActive(false);
        }

        private void RefreshBlackMarketScreen(PilotProfile pilot)
        {
            if (_bmContent == null) return;
            for (int i = _bmContent.childCount - 1; i >= 0; i--) Destroy(_bmContent.GetChild(i).gameObject);

            if (_bmTabPartsBtn != null) _bmTabPartsBtn.color = !_bmShowChips ? IronFaunaPalette.ContrabandRed : IronFaunaPalette.UiButton;
            if (_bmTabChipsBtn != null) _bmTabChipsBtn.color = _bmShowChips ? IronFaunaPalette.ContrabandRed : IronFaunaPalette.UiButton;
            if (_bmCrateBoxGo != null) _bmCrateBoxGo.SetActive(!_bmShowChips);

            int scrap = pilot != null ? pilot.scrap : 0;
            int lv = pilot != null ? pilot.Level : 0;
            if (_bmHeaderLabel != null)
            {
                _bmHeaderLabel.text = _bmShowChips
                    ? $"ILLEGAL COMBAT HARDWARE (VISIBLE ON MECH, REAL TRADE-OFFS)   //   LV {lv}   //   {scrap:N0} CR"
                    : $"{BlackMarketManager.RefreshStatusText}   //   LV {lv}   //   {scrap:N0} CR";
            }

            if (_bmShowChips)
            {
                foreach (var chip in PilotUpgrades.Chips)
                {
                    var cap = chip;
                    bool owned = pilot != null && pilot.chips != null && pilot.chips.Contains(chip.id);
                    bool active = owned && pilot.IsChipActive(chip.id);
                    bool lvLocked = !owned && lv < chip.minLevel;
                    bool canBuy = !owned && !lvLocked && scrap >= chip.cost;

                    var row = MenuUI.Panel(_bmContent, "Chip_" + chip.id,
                        active ? IronFaunaPalette.WithAlpha(IronFaunaPalette.ContrabandRed, 0.30f) : IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.94f));
                    MenuUI.Size(row, 96f);

                    var stripe = MenuUI.Panel(row.transform, "RStripe", active ? IronFaunaPalette.UiStatusGood : IronFaunaPalette.ContrabandRed);
                    MenuUI.Place(stripe.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(9f, 0f));

                    string tag = owned ? (active ? " [ACTIVE]" : " [OFF]") : $" [LV {chip.minLevel}]";
                    var title = MenuUI.Label(row.transform, chip.name + tag, 21, active ? IronFaunaPalette.HazardYellow : IronFaunaPalette.UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
                    MenuUI.Place(title.rectTransform, new Vector2(0f, 0.54f), new Vector2(0.75f, 1f), new Vector2(18f, 0f), new Vector2(-4f, -2f));
                    MenuUI.Fit(title, 14);

                    var desc = MenuUI.Label(row.transform, chip.desc, 17, IronFaunaPalette.OrangeJointCore, TextAnchor.MiddleLeft, FontStyle.Bold);
                    MenuUI.Place(desc.rectTransform, new Vector2(0f, 0.06f), new Vector2(0.75f, 0.54f), new Vector2(18f, 0f), new Vector2(-4f, 0f));
                    MenuUI.Fit(desc, 12);

                    string bLbl = owned ? (active ? "TURN OFF" : "TURN ON") : (lvLocked ? $"LV {chip.minLevel}" : $"BUY {chip.cost}");
                    Color bCol = owned ? (active ? IronFaunaPalette.UiStatusGood : IronFaunaPalette.UiButton)
                                       : (canBuy ? IronFaunaPalette.ContrabandRed : IronFaunaPalette.UiButton);
                    Color tCol = (owned && active) ? IronFaunaPalette.DarkIron : IronFaunaPalette.UiText;

                    var btn = MenuUI.CreateButton(row.transform, bLbl, 18, bCol, IronFaunaPalette.OrangeJointCore, tCol, () =>
                    {
                        if (pilot == null) return;
                        if (owned)
                        {
                            PilotUpgrades.ToggleChip(pilot, cap.id);
                            RebuildMech();
                            RefreshAll();
                        }
                        else if (PilotUpgrades.BuyChip(pilot, cap))
                        {
                            RebuildMech();
                            RefreshAll();
                        }
                    });
                    btn.interactable = owned || canBuy;
                    MenuUI.Place((RectTransform)btn.transform, new Vector2(0.77f, 0.14f), new Vector2(0.98f, 0.86f), Vector2.zero, Vector2.zero);
                }
                return;
            }

            if (_bmCrateBtn != null)
                _bmCrateBtn.interactable = pilot != null && pilot.scrap >= BlackMarketManager.MysteryCrateCost;

            foreach (var item in BlackMarketManager.GetStock())
            {
                var captured = item;
                bool sold = BlackMarketManager.IsSold(item.uid);
                Color rCol = item.contraband ? IronFaunaPalette.ContrabandRed : ClamshellCatalog.RarityColor(item.rarity);

                var row = MenuUI.Panel(_bmContent, "BM_" + item.uid, IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.94f));
                MenuUI.Size(row, 102f);

                var stripe = MenuUI.Panel(row.transform, "RStripe", rCol);
                MenuUI.Place(stripe.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(9f, 0f));

                var title = MenuUI.Label(row.transform, item.DisplayTitle, 21, rCol, TextAnchor.MiddleLeft, FontStyle.Bold);
                MenuUI.Place(title.rectTransform, new Vector2(0f, 0.54f), new Vector2(0.75f, 1f), new Vector2(18f, 0f), new Vector2(-4f, -2f));
                MenuUI.Fit(title, 14);

                var stats = MenuUI.Label(row.transform, $"{item.CompactStats}  //  Q:{item.qualityPercent}%  //  {FormatAffixes(item).Replace("\n", " | ")}", 17, IronFaunaPalette.UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
                MenuUI.Place(stats.rectTransform, new Vector2(0f, 0.06f), new Vector2(0.75f, 0.54f), new Vector2(18f, 0f), new Vector2(-4f, 0f));
                MenuUI.Fit(stats, 12);

                int reqLv = ClamshellCatalog.RequiredLevel(item.rarity);
                bool lvLocked = pilot != null && pilot.Level < reqLv;
                string buyLabel = sold ? "SOLD" : (lvLocked ? $"LV {reqLv}" : $"BUY {item.valueScrap}");
                var buyBtn = MenuUI.CreateButton(row.transform, buyLabel, 18,
                    (sold || lvLocked) ? IronFaunaPalette.UiButton : IronFaunaPalette.ContrabandRed, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.UiText, () =>
                    {
                        if (BlackMarketManager.BuyContraband(pilot, captured))
                        {
                            _loadout.Set(captured.slot, captured.set);
                            if (_bmCrateResult != null) { _bmCrateResult.text = $"BOUGHT & EQUIPPED: {captured.DisplayTitle}  ({captured.CompactStats})"; _bmCrateResult.color = rCol; }
                            Changed();
                        }
                    });
                buyBtn.interactable = !sold && !lvLocked && pilot != null && pilot.scrap >= item.valueScrap;
                MenuUI.Place((RectTransform)buyBtn.transform, new Vector2(0.77f, 0.14f), new Vector2(0.98f, 0.86f), Vector2.zero, Vector2.zero);
            }
        }

        // ------------------------------------------------------------------ 6. SHOP SCREEN: UNIFIED SLOT PART BROWSER
        private void BuildUnifiedSlotStorePage(Transform pages, Tab tab, SlotRow[] rows)
        {
            var page = MenuUI.NewRect(pages, "Page_" + tab);
            MenuUI.Fill(page);
            _tabPages[tab] = page.gameObject;
            if (rows.Length > 0) _activeSlotPerTab[tab] = rows[0].slot;

            bool twoRows = rows.Length > 4;
            float pickerH = twoRows ? 98f : 52f;
            var pickerBox = MenuUI.NewRect(page, "SlotPicker");
            MenuUI.Place(pickerBox, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -pickerH), Vector2.zero);

            if (twoRows)
            {
                int half = (rows.Length + 1) / 2;
                var rowA = MenuUI.NewRect(pickerBox, "RowA");
                MenuUI.Place(rowA, new Vector2(0f, 0.52f), Vector2.one, Vector2.zero, Vector2.zero);
                var hA = MenuUI.HStack(rowA.gameObject, 6f, 0); hA.childForceExpandWidth = true;
                var rowB = MenuUI.NewRect(pickerBox, "RowB");
                MenuUI.Place(rowB, Vector2.zero, new Vector2(1f, 0.48f), Vector2.zero, Vector2.zero);
                var hB = MenuUI.HStack(rowB.gameObject, 6f, 0); hB.childForceExpandWidth = true;
                for (int i = 0; i < rows.Length; i++)
                {
                    var r = rows[i];
                    var parent = i < half ? rowA : rowB;
                    var btn = MenuUI.CreateButton(parent, r.label.ToUpperInvariant(), 18, IronFaunaPalette.UiButton, IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, () => FocusSlotInTab(tab, r.slot));
                    MenuUI.Size(btn, 46f, 40f, 1f);
                    var t = btn.GetComponentInChildren<Text>(); if (t != null) MenuUI.Fit(t, 13);
                    _slotPickerButtons[r.slot] = btn.targetGraphic as Image;
                }
            }
            else
            {
                var h = MenuUI.HStack(pickerBox.gameObject, 8f, 0); h.childForceExpandWidth = true;
                foreach (var r in rows)
                {
                    var cap = r;
                    var btn = MenuUI.CreateButton(pickerBox, cap.label.ToUpperInvariant(), 21, IronFaunaPalette.UiButton, IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, () => FocusSlotInTab(tab, cap.slot));
                    MenuUI.Size(btn, 50f, 60f, 1f);
                    var t = btn.GetComponentInChildren<Text>(); if (t != null) MenuUI.Fit(t, 14);
                    _slotPickerButtons[cap.slot] = btn.targetGraphic as Image;
                }
            }

            float barTop = pickerH + 8f;
            var bar = MenuUI.NewRect(page, "ActiveSlotBar");
            MenuUI.Place(bar, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -(barTop + 46f)), new Vector2(0f, -barTop));

            var headerLbl = MenuUI.Label(bar, "", 20, IronFaunaPalette.HazardYellow, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(headerLbl.rectTransform, Vector2.zero, new Vector2(0.82f, 1f), new Vector2(4f, 0f), Vector2.zero);
            MenuUI.Fit(headerLbl, 14);
            _slotStoreHeaders[tab] = headerLbl;

            var paintBtn = MenuUI.CreateButton(bar, "TINT", 18, IronFaunaPalette.CrimsonFront, IronFaunaPalette.OffWhitePanel, IronFaunaPalette.UiText, () =>
            {
                var sl = _activeSlotPerTab[tab];
                OpenSlotColorWheel(sl, sl.ToString(), tab);
            });
            MenuUI.Place((RectTransform)paintBtn.transform, new Vector2(0.83f, 0f), Vector2.one, Vector2.zero, Vector2.zero);
            _slotPaintSwatches[tab] = paintBtn.targetGraphic as Image;
            var dot = MenuUI.Panel(paintBtn.transform, "CustomDot", IronFaunaPalette.CyanEnergy);
            dot.raycastTarget = false;
            MenuUI.Place(dot.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, -12f), new Vector2(-2f, -2f));
            dot.gameObject.SetActive(false);
            _slotPaintDots[tab] = dot.gameObject;

            _slotStoreContents[tab] = MakeScrollContent(page, "SlotStore_" + tab, barTop + 54f);
        }

        private void FocusSlotInTab(Tab tab, ClamshellSlot slot)
        {
            _activeSlotPerTab[tab] = slot;
            _focusedSlot = slot;
            _colorPicker?.Hide();
            if (_loadout.IsSlotEmpty(slot))
            {
                _selectedTitle.text = $"{slot.ToString().ToUpperInvariant()}  [ENDOSKELETON]";
                _selectedTitle.color = IronFaunaPalette.UiText;
                if (_selectedAttrs != null) _selectedAttrs.text = "UNARMORED SOCKET (0 ARM · 0 SPD · 0 PWR · 0 STA)";
                _selectedPerk.text = "Bare endoskeleton joint. Pick any individual part on the left to preview, buy, and bolt onto your chassis.";
            }
            else
            {
                ShowSelected(slot, _loadout.Get(slot));
            }
            RefreshAll();
        }

        private void RefreshUnifiedSlotStore(PilotProfile pilot)
        {
            if (!_slotStoreContents.TryGetValue(_tab, out var content) || content == null) return;
            if (!_activeSlotPerTab.TryGetValue(_tab, out var slot)) return;
            _focusedSlot = slot;

            if (TabSlots.TryGetValue(_tab, out var rows))
            {
                foreach (var r in rows)
                {
                    if (_slotPickerButtons.TryGetValue(r.slot, out var img) && img != null)
                        img.color = r.slot == slot ? IronFaunaPalette.UiSelect : IronFaunaPalette.UiButton;
                }
            }

            var paint = IronFaunaPalette.GetPaint(_loadout.paintScheme);
            if (_slotPaintSwatches.TryGetValue(_tab, out var sw) && sw != null)
                sw.color = _loadout.GetSlotColor(slot, paint.front, paint.rear);
            if (_slotPaintDots.TryGetValue(_tab, out var dot) && dot != null)
                dot.SetActive(_loadout.HasCustomColor(slot));
            if (_slotStoreHeaders.TryGetValue(_tab, out var hdr) && hdr != null)
            {
                int lv = pilot != null ? pilot.Level : 0;
                int cr = pilot != null ? pilot.scrap : 0;
                string maxTier = lv < 3 ? "RARE" : lv < 5 ? "SUPERIOR" : lv < 8 ? "EPIC" : lv < 12 ? "EXOTIC" : lv < 18 ? "LEGENDARY" : "MYTHIC";
                hdr.text = $"{slot.ToString().ToUpperInvariant()}  //  LV {lv} (UP TO {maxTier})  //  {cr:N0} CR";
            }

            for (int i = content.childCount - 1; i >= 0; i--) Destroy(content.GetChild(i).gameObject);

            bool isBare = _loadout.IsSlotEmpty(slot);
            var bareRow = MenuUI.Panel(content, "Item_Endoskeleton", IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.90f));
            MenuUI.Size(bareRow, 68f);
            var wStripe = MenuUI.Panel(bareRow.transform, "Stripe", IronFaunaPalette.SteelBare);
            MenuUI.Place(wStripe.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(7f, 0f));
            var wLbl = MenuUI.Label(bareRow.transform, "[ENDOSKELETON] BARE UNARMORED SOCKET", 20, IronFaunaPalette.UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(wLbl.rectTransform, Vector2.zero, new Vector2(0.72f, 1f), new Vector2(16f, 0f), Vector2.zero);
            MenuUI.Fit(wLbl, 14);
            var wBtn = MenuUI.CreateButton(bareRow.transform, isBare ? "EQUIPPED" : "UNEQUIP", 18,
                isBare ? IronFaunaPalette.UiSelect : IronFaunaPalette.UiButton, IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, () =>
                {
                    _loadout.SetEmpty(slot);
                    FocusSlotInTab(_tab, slot);
                    Changed();
                });
            MenuUI.Place((RectTransform)wBtn.transform, new Vector2(0.74f, 0.14f), new Vector2(0.98f, 0.86f), Vector2.zero, Vector2.zero);

            var styles = new List<ClamshellSetArchetype>(ClamshellCatalog.SetCount);
            for (int i = 0; i < ClamshellCatalog.SetCount; i++) styles.Add((ClamshellSetArchetype)i);
            styles.Sort((a, b) =>
            {
                int ra = (int)ClamshellCatalog.RarityForPart(slot, a);
                int rb = (int)ClamshellCatalog.RarityForPart(slot, b);
                if (ra != rb) return ra.CompareTo(rb);
                return PilotUpgrades.ComponentCost(slot, a).CompareTo(PilotUpgrades.ComponentCost(slot, b));
            });

            foreach (var style in styles)
            {
                var capStyle = style;
                PartRarity rarity = ClamshellCatalog.RarityForPart(slot, capStyle);
                Color rCol = ClamshellCatalog.RarityColor(rarity);
                string rTag = ClamshellCatalog.RarityLabel(rarity);
                string partName = ClamshellCatalog.PartName(slot, capStyle).ToUpperInvariant();
                bool owned = PilotUpgrades.IsComponentUnlocked(pilot, slot, capStyle);
                bool equipped = !isBare && _loadout.Get(slot) == capStyle;
                int reqLv = PilotUpgrades.ComponentRequiredLevel(slot, capStyle);
                int cost = PilotUpgrades.ComponentCost(slot, capStyle);
                bool canBuy = PilotUpgrades.CanBuyComponent(pilot, slot, capStyle, out string statusLabel);
                bool lvLocked = !owned && !PilotUpgrades.MeetsLevelForComponent(pilot, slot, capStyle);

                var row = MenuUI.Panel(content, "Part_" + capStyle,
                    equipped ? IronFaunaPalette.WithAlpha(IronFaunaPalette.UiSelect, 0.55f) : IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.92f));
                MenuUI.Size(row, 92f);

                var stripe = MenuUI.Panel(row.transform, "RStripe", rCol);
                MenuUI.Place(stripe.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(8f, 0f));

                string lvTag = reqLv > 0 ? $" [LV {reqLv}]" : "";
                var title = MenuUI.Label(row.transform, $"[{rTag}] {partName}{lvTag}", 21, lvLocked ? IronFaunaPalette.UiTextDim : rCol, TextAnchor.MiddleLeft, FontStyle.Bold);
                MenuUI.Place(title.rectTransform, new Vector2(0f, 0.52f), new Vector2(0.62f, 1f), new Vector2(18f, 0f), new Vector2(-4f, -2f));
                MenuUI.Fit(title, 14);

                var sub = MenuUI.Label(row.transform, ClamshellCatalog.StatSummary(slot, capStyle, MechLoadout.SlotMultiplicity(slot)), 17, IronFaunaPalette.UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
                MenuUI.Place(sub.rectTransform, new Vector2(0f, 0.06f), new Vector2(0.62f, 0.52f), new Vector2(18f, 0f), new Vector2(-4f, 0f));
                MenuUI.Fit(sub, 13);

                var viewBtn = MenuUI.CreateButton(row.transform, "VIEW", 17, IronFaunaPalette.UiButton, IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, () =>
                {
                    _loadout.Set(slot, capStyle);
                    ShowSelected(slot, capStyle);
                    Changed();
                });
                MenuUI.Place((RectTransform)viewBtn.transform, new Vector2(0.63f, 0.14f), new Vector2(0.75f, 0.86f), Vector2.zero, Vector2.zero);

                string btnText = equipped ? "EQUIPPED" : (owned ? "EQUIP" : statusLabel);
                Color btnCol = equipped ? IronFaunaPalette.CyanEnergy
                             : owned ? IronFaunaPalette.UiSelect
                             : lvLocked ? IronFaunaPalette.UiPanel
                             : canBuy ? IronFaunaPalette.OrangeJointCore
                             : IronFaunaPalette.UiButton;
                Color txtCol = equipped ? IronFaunaPalette.DarkIron : (lvLocked ? IronFaunaPalette.UiStatusBad : IronFaunaPalette.UiText);

                var actBtn = MenuUI.CreateButton(row.transform, btnText, 17, btnCol, IronFaunaPalette.UiSelect, txtCol, () =>
                {
                    if (owned)
                    {
                        _loadout.Set(slot, capStyle);
                        ShowSelected(slot, capStyle);
                        SpawnGarageWeldSparks(rCol);
                        Changed();
                    }
                    else if (PilotUpgrades.BuyComponent(pilot, slot, capStyle))
                    {
                        _loadout.Set(slot, capStyle);
                        ShowSelected(slot, capStyle);
                        SpawnGarageWeldSparks(rCol);
                        if (_saveStatus != null) _saveStatus.text = $"BOUGHT & EQUIPPED [{rTag}] {partName}!";
                        Changed();
                        Save();
                    }
                    else
                    {
                        if (_saveStatus != null) _saveStatus.text = lvLocked ? $"REQUIRES PILOT LEVEL {reqLv}" : $"NEED {cost} SCRAP";
                    }
                });
                actBtn.interactable = !equipped && (owned || canBuy);
                var actTxt = actBtn.GetComponentInChildren<Text>(); if (actTxt != null) MenuUI.Fit(actTxt, 12);
                MenuUI.Place((RectTransform)actBtn.transform, new Vector2(0.76f, 0.14f), new Vector2(0.98f, 0.86f), Vector2.zero, Vector2.zero);
            }
        }

        // ------------------------------------------------------------------ REPAIR BAY & HELPERS
        private void BuildRepairBaySection(Transform statsStack)
        {
            var sep = MenuUI.Panel(statsStack, "RepairDivider", IronFaunaPalette.WithAlpha(IronFaunaPalette.UiAccent, 0.35f));
            MenuUI.Size(sep, 2f);

            _repairIntegrityLabel = MenuUI.Label(statsStack, "REPAIR BAY  //  100% [CLEAN]", 22, IronFaunaPalette.UiStatusGood, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Size(_repairIntegrityLabel, 34f);
            MenuUI.Fit(_repairIntegrityLabel, 14);

            var row = MenuUI.NewRect(statsStack, "RepairButtonsRow");
            MenuUI.Size(row, 54f);
            var h = MenuUI.HStack(row.gameObject, 8f, 0);
            h.childForceExpandWidth = true;

            _repairPatchBtn = MenuUI.CreateButton(row, "PATCH 75%", 18, IronFaunaPalette.UiButton, IronFaunaPalette.HazardYellow, IronFaunaPalette.UiText, DoFieldPatch);
            MenuUI.Size(_repairPatchBtn, 54f, 120f, 1f);
            _repairPatchText = _repairPatchBtn.GetComponentInChildren<Text>();
            if (_repairPatchText != null) MenuUI.Fit(_repairPatchText, 13);

            _repairFullBtn = MenuUI.CreateButton(row, "OVERHAUL 100%", 18, IronFaunaPalette.UiSelect, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.UiText, DoFullOverhaul);
            MenuUI.Size(_repairFullBtn, 54f, 120f, 1f);
            _repairFullText = _repairFullBtn.GetComponentInChildren<Text>();
            if (_repairFullText != null) MenuUI.Fit(_repairFullText, 13);
        }

        private void DoFieldPatch()
        {
            var pilot = PilotStore.GaragePilot;
            if (pilot == null) return;
            if (MechConditionManager.FieldPatchAll(pilot))
            {
                SpawnGarageWeldSparks(IronFaunaPalette.HazardYellow);
                if (_saveStatus != null) _saveStatus.text = "FIELD PATCH APPLIED (75% INTEGRITY)";
                RefreshAll();
            }
        }

        private void DoFullOverhaul()
        {
            var pilot = PilotStore.GaragePilot;
            if (pilot == null) return;
            if (MechConditionManager.FullOverhaulAll(pilot))
            {
                SpawnGarageWeldSparks(IronFaunaPalette.CyanEnergy);
                if (_saveStatus != null) _saveStatus.text = "FULL OVERHAUL COMPLETE (100% INTEGRITY)";
                RefreshAll();
            }
        }

        private void CrackBlackMarketCrate()
        {
            var pilot = PilotStore.GaragePilot;
            if (pilot == null) return;
            var rolled = BlackMarketManager.BuyMysteryCrate(pilot);
            if (rolled == null) return;
            _loadout.Set(rolled.slot, rolled.set);
            pilot.loadout.Set(rolled.slot, rolled.set);
            pilot.equippedPartIds[(int)rolled.slot] = rolled.uid;
            PilotStore.Save();
            Color rCol = ClamshellCatalog.RarityColor(rolled.rarity);
            if (_bmCrateResult != null)
            {
                _bmCrateResult.text = $"CRATE OPENED! {rolled.DisplayTitle}  //  {rolled.CompactStats}  //  Q:{rolled.qualityPercent}%";
                _bmCrateResult.color = rCol;
            }
            Changed();
        }

        private void SpawnGarageWeldSparks(Color tint)
        {
            if (_stage == null || _stage.Mech == null) return;
            Vector3 p = _stage.Mech.transform.position + Vector3.up * (_stage.Mech.ChestHeight > 0.5f ? _stage.Mech.ChestHeight : 2.0f);
            ClamshellPartVfx.SpawnWeldBurst(p, tint, 48);
        }

        private static string FormatAffixes(PartInstance part)
        {
            if (part == null || part.affixes == null || part.affixes.Count == 0)
                return ClamshellCatalog.Perk(part != null ? part.set : ClamshellSetArchetype.Set01_Ironclad);
            var lines = new List<string>();
            foreach (var a in part.affixes)
            {
                if (a == null) continue;
                lines.Add((a.isCurse ? "[CURSE] " : "* ") + a.name + ": " + a.desc);
            }
            return string.Join("\n", lines);
        }

        private void RefreshEconomyPanels()
        {
            var pilot = PilotStore.GaragePilot;
            RefreshRepairBay(pilot);
            if (_hubScreen == HubScreen.Shop && _slotStoreContents.ContainsKey(_tab)) RefreshUnifiedSlotStore(pilot);
            else if (_hubScreen == HubScreen.Locker) RefreshLockerScreen(pilot);
            else if (_hubScreen == HubScreen.Forge) RefreshForge(pilot);
            else if (_hubScreen == HubScreen.Dojo) RefreshDojoScreen(pilot);
            else if (_hubScreen == HubScreen.Trade) RefreshTradeScreen(pilot);
            else if (_hubScreen == HubScreen.Coach) RefreshCoachScreen(pilot);
            else if (_hubScreen == HubScreen.BlackMarket) RefreshBlackMarketScreen(pilot);
        }

        private void UpdateEconomyTimers()
        {
            // Black Market refreshes after every played round (via BlackMarketManager.OnRoundPlayed).
        }

        private void RefreshRepairBay(PilotProfile pilot)
        {
            if (_repairIntegrityLabel == null || pilot == null) return;
            float integrity = MechConditionManager.GetOverallIntegrity(pilot);
            int patchCost = MechConditionManager.FieldPatchCost(pilot);
            int fullCost = MechConditionManager.FullOverhaulCost(pilot);

            string penalty = integrity < 30f ? " [-35% CRIT]" : (integrity < 75f ? " [-15% WORN]" : " [CLEAN]");
            _repairIntegrityLabel.text = $"REPAIR BAY  //  {Mathf.RoundToInt(integrity)}%{penalty}";
            _repairIntegrityLabel.color = integrity < 30f ? IronFaunaPalette.UiStatusBad
                : (integrity < 75f ? IronFaunaPalette.UiStatusHurt : IronFaunaPalette.UiStatusGood);

            if (_repairPatchBtn != null && _repairPatchText != null)
            {
                _repairPatchBtn.interactable = patchCost > 0 && pilot.scrap >= patchCost;
                _repairPatchText.text = patchCost > 0 ? $"PATCH 75% ({patchCost})" : "PATCH N/A";
            }
            if (_repairFullBtn != null && _repairFullText != null)
            {
                _repairFullBtn.interactable = fullCost > 0 && pilot.scrap >= fullCost;
                _repairFullText.text = fullCost > 0 ? $"OVERHAUL ({fullCost})" : "100% CLEAN";
            }
        }
    }
}
