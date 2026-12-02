using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using IronFauna.Clamshell;
using IronFauna.Core;
using IronFauna.Pilots;

namespace IronFauna.Menu
{
    /// <summary>
    /// Outside Back Alley Black Market ("Rust-Eye" Giddy's Chop Shop):
    ///   - CONTRABAND: Tiered (Light / Medium / Heavy) & Side-Coded (▲ FRONT / ▼ BACK) stolen parts
    ///   - ILLEGAL CHIPS: Tiered (Street / Syndicate / Banned) combat mods with bespoke 3D hardware models
    ///   - BARTER DESK: Trade unequipped Locker spares (boosted by Faction Rep) + Haggle against Giddy's patience
    ///   - FACTIONS: 4 Underground Factions with Reputation Ranks (OUTSIDER -> KINGPIN), pledges, tributes & discounts
    /// </summary>
    public partial class IronFaunaMenuRoot
    {
        private enum BmTab { Contraband, Chips, Barter, Factions }

        private BmTab _bmTab = BmTab.Contraband;
        private MechWeightClass _bmTier = MechWeightClass.Light;
        private LockerFilter _bmBodyFilter = LockerFilter.All;
        private LockerSideFilter _bmSideFilter = LockerSideFilter.All;

        private Text _bmHeaderLabel;
        private Transform _bmContent;
        private readonly Dictionary<BmTab, Image> _bmTabBtns = new Dictionary<BmTab, Image>();

        private GameObject _bmBodyBarGo;
        private GameObject _bmSideBarGo;
        private GameObject _bmTierBarGo;
        private readonly Dictionary<LockerFilter, Image> _bmBodyBtns = new Dictionary<LockerFilter, Image>();
        private readonly Dictionary<LockerSideFilter, Image> _bmSideBtns = new Dictionary<LockerSideFilter, Image>();
        private readonly Dictionary<LockerSideFilter, Text> _bmSideTxts = new Dictionary<LockerSideFilter, Text>();
        private readonly Dictionary<MechWeightClass, Image> _bmTierBtns = new Dictionary<MechWeightClass, Image>();

        private GameObject _bmCrateBoxGo;
        private Button _bmCrateBtn;
        private Text _bmCrateResult;

        // Live 3D Back-Alley Pedestal Caption
        private Image _bmPreviewAccent;
        private Text _bmPreviewTitle;
        private Text _bmPreviewDesc;
        private string _bmSelectedUpgradeId = "overclock";
        private string _bmFeedbackLine = "";
        private Color _bmFeedbackColor = IronFaunaPalette.HazardYellow;

        // Barter Desk State
        private PartInstance _bmBarterPart;
        private PilotChip _bmBarterChip;
        private readonly List<PartInstance> _bmBarterOffers = new List<PartInstance>();

        private void BuildBlackMarketScreen(Transform garageRoot)
        {
            var screen = MenuUI.NewRect(garageRoot, "Screen_BlackMarket");
            MenuUI.Fill(screen);
            _hubScreenRoots[HubScreen.BlackMarket] = screen.gameObject;

            var panel = MenuUI.Panel(screen, "BmPanel", IronFaunaPalette.WithAlpha(IronFaunaPalette.UiPanel, 0.88f));
            MenuUI.Place(panel.rectTransform, Vector2.zero, new Vector2(0f, 1f), new Vector2(28f, 32f), new Vector2(1090f, -104f));

            var title = MenuUI.Label(panel.transform, "OUTSIDE BACK ALLEY  //  \"RUST-EYE\" GIDDY'S BLACK MARKET", 25, IronFaunaPalette.ContrabandRed, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(title.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(22f, -52f), new Vector2(-22f, -10f));
            MenuUI.Fit(title, 15);

            _bmHeaderLabel = MenuUI.Label(panel.transform, "", 18, IronFaunaPalette.HazardYellow, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(_bmHeaderLabel.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(22f, -84f), new Vector2(-22f, -52f));
            MenuUI.Fit(_bmHeaderLabel, 13);

            // 4 Sub-Tabs: CONTRABAND | ILLEGAL CHIPS | BARTER DESK | FACTIONS
            var tabRow = MenuUI.NewRect(panel.transform, "BmSubTabs");
            MenuUI.Place(tabRow, new Vector2(0f, 1f), Vector2.one, new Vector2(18f, -142f), new Vector2(-18f, -88f));
            var bh = MenuUI.HStack(tabRow.gameObject, 8f, 0); bh.childForceExpandWidth = true;

            (BmTab t, string lbl)[] bTabs =
            {
                (BmTab.Contraband, "CONTRABAND"),
                (BmTab.Chips,      "ILLEGAL CHIPS"),
                (BmTab.Barter,     "BARTER DESK"),
                (BmTab.Factions,   "FACTIONS"),
            };
            foreach (var item in bTabs)
            {
                var cap = item.t;
                var b = MenuUI.CreateButton(tabRow, item.lbl, 18, IronFaunaPalette.UiButton, IronFaunaPalette.ContrabandRed, IronFaunaPalette.UiText, () =>
                {
                    _bmTab = cap;
                    if (cap == BmTab.Chips) PreviewSelectedChipInAlley();
                    RefreshAll();
                });
                MenuUI.Size(b, 52f, 120f, 1f);
                var bt = b.GetComponentInChildren<Text>(); if (bt != null) MenuUI.Fit(bt, 12);
                _bmTabBtns[cap] = b.targetGraphic as Image;
            }

            // Body Filters (CONTRABAND tab)
            var bodyRow = MenuUI.NewRect(panel.transform, "BmBodyFilters");
            _bmBodyBarGo = bodyRow.gameObject;
            MenuUI.Place(bodyRow, new Vector2(0f, 1f), Vector2.one, new Vector2(18f, -190f), new Vector2(-18f, -148f));
            var bbh = MenuUI.HStack(bodyRow.gameObject, 6f, 0); bbh.childForceExpandWidth = true;
            LockerFilter[] bodies = { LockerFilter.All, LockerFilter.Head, LockerFilter.Body, LockerFilter.Arms, LockerFilter.Legs };
            foreach (var lf in bodies)
            {
                var cap = lf;
                var bb = MenuUI.CreateButton(bodyRow, lf.ToString().ToUpperInvariant(), 16, IronFaunaPalette.UiButton, IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, () =>
                {
                    _bmBodyFilter = cap;
                    RefreshAll();
                });
                MenuUI.Size(bb, 40f, 70f, 1f);
                var bbt = bb.GetComponentInChildren<Text>(); if (bbt != null) MenuUI.Fit(bbt, 11);
                _bmBodyBtns[lf] = bb.targetGraphic as Image;
            }

            // Color-Coded Side Filters (ALL SIDES | ▲ FRONT | ▼ BACK)
            var sideRow = MenuUI.NewRect(panel.transform, "BmSideFilters");
            _bmSideBarGo = sideRow.gameObject;
            MenuUI.Place(sideRow, new Vector2(0f, 1f), Vector2.one, new Vector2(18f, -238f), new Vector2(-18f, -196f));
            var bsh = MenuUI.HStack(sideRow.gameObject, 8f, 0); bsh.childForceExpandWidth = true;
            void AddBmSide(LockerSideFilter sf, string lbl, Color? stripeCol)
            {
                Color hov = stripeCol ?? IronFaunaPalette.UiSelect;
                var sb = MenuUI.CreateButton(sideRow, lbl, 16, IronFaunaPalette.UiButton, hov, IronFaunaPalette.UiText, () =>
                {
                    _bmSideFilter = sf;
                    RefreshAll();
                });
                MenuUI.Size(sb, 40f, 80f, 1f);
                var st = sb.GetComponentInChildren<Text>();
                if (stripeCol.HasValue)
                {
                    var stBar = MenuUI.Panel(sb.transform, "SideBar", stripeCol.Value);
                    stBar.raycastTarget = false;
                    MenuUI.Place(stBar.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(7f, 0f));
                    if (st != null) st.rectTransform.offsetMin = new Vector2(14f, 0f);
                }
                if (st != null) MenuUI.Fit(st, 11);
                _bmSideBtns[sf] = sb.targetGraphic as Image;
                _bmSideTxts[sf] = st;
            }
            AddBmSide(LockerSideFilter.All,   "ALL SIDES", null);
            AddBmSide(LockerSideFilter.Front, "▲ FRONT",   IronFaunaPalette.CyanEnergy);
            AddBmSide(LockerSideFilter.Back,  "▼ BACK",    IronFaunaPalette.OrangeJointCore);

            // 3 Weight / Tech Tiers (TIER I · LIGHT | TIER II · MEDIUM | TIER III · HEAVY)
            var tierRow = MenuUI.NewRect(panel.transform, "BmTierFilters");
            _bmTierBarGo = tierRow.gameObject;
            MenuUI.Place(tierRow, new Vector2(0f, 1f), Vector2.one, new Vector2(18f, -286f), new Vector2(-18f, -244f));
            var bth = MenuUI.HStack(tierRow.gameObject, 8f, 0); bth.childForceExpandWidth = true;
            MechWeightClass[] wcs = { MechWeightClass.Light, MechWeightClass.Medium, MechWeightClass.Heavy };
            foreach (var wc in wcs)
            {
                var capTier = wc;
                Color tc = BlackMarketFactions.TierColor(capTier);
                var tb = MenuUI.CreateButton(tierRow, BlackMarketFactions.TierName(capTier, false), 16, IronFaunaPalette.UiButton, tc, IronFaunaPalette.UiText, () =>
                {
                    _bmTier = capTier;
                    RefreshAll();
                });
                MenuUI.Size(tb, 40f, 90f, 1f);
                var tbt = tb.GetComponentInChildren<Text>(); if (tbt != null) MenuUI.Fit(tbt, 11);
                _bmTierBtns[capTier] = tb.targetGraphic as Image;
            }

            _bmContent = MakeScrollContent(panel.transform, "BmList", 294f, 174f);

            // Bottom Mystery Salvage Crate Box (shown on CONTRABAND tab)
            var crateBox = MenuUI.Panel(panel.transform, "BmCrateBox", IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.96f));
            _bmCrateBoxGo = crateBox.gameObject;
            MenuUI.Place(crateBox.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(18f, 16f), new Vector2(-18f, 164f));
            var cEdge = MenuUI.Panel(crateBox.transform, "Edge", IronFaunaPalette.RarityLegendary);
            MenuUI.Place(cEdge.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(8f, 0f));

            _bmCrateBtn = MenuUI.CreateButton(crateBox.transform, $"CRACK BLACK-BOX SALVAGE CRATE ({BlackMarketManager.MysteryCrateCost} CR)", 20,
                IronFaunaPalette.WithAlpha(IronFaunaPalette.RarityLegendary, 0.30f), IronFaunaPalette.RarityLegendary, IronFaunaPalette.RarityLegendary, CrackBlackMarketCrate);
            MenuUI.Place((RectTransform)_bmCrateBtn.transform, new Vector2(0f, 0.54f), Vector2.one, new Vector2(20f, 4f), new Vector2(-16f, -10f));
            var ct = _bmCrateBtn.GetComponentInChildren<Text>(); if (ct != null) MenuUI.Fit(ct, 13);

            _bmCrateResult = MenuUI.Label(crateBox.transform, "Fresh 12-part shipment every round! Faction Reputation discounts crate & contraband prices.", 17, IronFaunaPalette.UiText, TextAnchor.MiddleLeft);
            MenuUI.Place(_bmCrateResult.rectTransform, Vector2.zero, new Vector2(1f, 0.54f), new Vector2(20f, 6f), new Vector2(-16f, 0f));
            MenuUI.Fit(_bmCrateResult, 12);

            // Bottom-Right Live 3D Pedestal Showcase Card + Return to Shop Button
            var prevBox = MenuUI.Panel(screen, "Bm3dShowcaseCard", IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.90f));
            MenuUI.Place(prevBox.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-1240f, 32f), new Vector2(-396f, 124f));
            _bmPreviewAccent = MenuUI.Panel(prevBox.transform, "Accent", IronFaunaPalette.OrangeJointCore);
            MenuUI.Place(_bmPreviewAccent.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(8f, 0f));

            _bmPreviewTitle = MenuUI.Label(prevBox.transform, "3D PEDESTAL: OVERCLOCK CORE [NEON VIPERS]", 18, IronFaunaPalette.OrangeJointCore, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(_bmPreviewTitle.rectTransform, new Vector2(0f, 0.50f), Vector2.one, new Vector2(18f, 0f), new Vector2(-12f, -4f));
            MenuUI.Fit(_bmPreviewTitle, 12);

            _bmPreviewDesc = MenuUI.Label(prevBox.transform, "Click [3D] on any Contraband part or Illegal Chip to inspect its live 3D hardware model!", 15, IronFaunaPalette.UiText, TextAnchor.MiddleLeft);
            MenuUI.Place(_bmPreviewDesc.rectTransform, Vector2.zero, new Vector2(1f, 0.50f), new Vector2(18f, 4f), new Vector2(-12f, 0f));
            MenuUI.Fit(_bmPreviewDesc, 11);

            var backIn = MenuUI.CreateButton(screen, "BACK TO SHOP", 20, IronFaunaPalette.UiButton, IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, () => SelectHubScreen(HubScreen.Shop));
            MenuUI.Place((RectTransform)backIn.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-380f, 32f), new Vector2(-28f, 124f));
            var bit = backIn.GetComponentInChildren<Text>(); if (bit != null) MenuUI.Fit(bit, 13);

            screen.gameObject.SetActive(false);
        }

        private void OnEnteredBlackMarketView()
        {
            PreviewSelectedChipInAlley();
        }

        private void PreviewSelectedChipInAlley()
        {
            var chip = PilotUpgrades.Chip(_bmSelectedUpgradeId) ?? PilotUpgrades.Chips[0];
            _bmSelectedUpgradeId = chip.id;
            var fac = BlackMarketFactions.Get(BlackMarketFactions.FactionForChip(chip.id));
            _hubEnvStages?.ShowAlleyUpgradePreview(chip.id, fac.color);
            if (_bmPreviewAccent != null) _bmPreviewAccent.color = fac.color;
            if (_bmPreviewTitle != null)
            {
                _bmPreviewTitle.text = $"3D HARDWARE: {chip.name} [{fac.shortTag}]";
                _bmPreviewTitle.color = fac.color;
            }
            if (_bmPreviewDesc != null)
                _bmPreviewDesc.text = string.IsNullOrEmpty(_bmFeedbackLine) ? chip.desc : _bmFeedbackLine;
        }

        private void PreviewPartInAlley(PartInstance item)
        {
            if (item == null) return;
            var fac = BlackMarketFactions.Get(BlackMarketFactions.FactionForPart(item.slot, item.set));
            Color col = item.contraband ? IronFaunaPalette.ContrabandRed : ClamshellCatalog.RarityColor(item.rarity);
            _hubEnvStages?.ShowAlleyPartPreview(item.slot, item.set, col, item.contraband);
            if (_bmPreviewAccent != null) _bmPreviewAccent.color = col;
            if (_bmPreviewTitle != null)
            {
                _bmPreviewTitle.text = $"3D MODEL: {item.DisplayTitle} [{fac.shortTag}]";
                _bmPreviewTitle.color = col;
            }
            if (_bmPreviewDesc != null)
                _bmPreviewDesc.text = $"{item.CompactStats}  //  Q:{item.qualityPercent}%";
        }

        private void SetBmFeedback(string msg, Color col)
        {
            _bmFeedbackLine = msg;
            _bmFeedbackColor = col;
            if (_bmPreviewDesc != null && !string.IsNullOrEmpty(msg))
            {
                _bmPreviewDesc.text = msg;
                _bmPreviewDesc.color = col;
            }
        }

        private void RefreshBlackMarketScreen(PilotProfile pilot)
        {
            if (_bmContent == null) return;
            for (int i = _bmContent.childCount - 1; i >= 0; i--) Destroy(_bmContent.GetChild(i).gameObject);

            if (pilot != null) pilot.EnsureSize();
            int scrap = pilot != null ? pilot.scrap : 0;
            int lv = pilot != null ? pilot.Level : 0;
            var pledged = pilot != null ? (UndergroundFaction)pilot.activeFaction : UndergroundFaction.IronJackals;
            var pledgedDef = BlackMarketFactions.Get(pledged);
            int pledgedRep = BlackMarketFactions.GetRep(pilot, pledged);
            string pledgedRank = BlackMarketFactions.RankName(BlackMarketFactions.RankForRep(pledgedRep));

            if (_bmHeaderLabel != null)
                _bmHeaderLabel.text = $"PLEDGED: {pledgedDef.shortTag} ({pledgedRank} · {pledgedRep} REP)  //  LV {lv}  //  {scrap:N0} CR";

            // Style 4 Sub-Tabs
            foreach (var kv in _bmTabBtns)
            {
                if (kv.Value == null) continue;
                bool active = kv.Key == _bmTab;
                Color actCol = kv.Key == BmTab.Barter ? IronFaunaPalette.OrangeJointCore
                             : kv.Key == BmTab.Factions ? IronFaunaPalette.HazardYellow
                             : IronFaunaPalette.ContrabandRed;
                MenuUI.SetButtonColors(kv.Value, active ? actCol : IronFaunaPalette.UiButton, actCol);
                var tt = kv.Value.GetComponentInChildren<Text>();
                if (tt != null) tt.color = (active && kv.Key == BmTab.Factions) ? IronFaunaPalette.DarkIron : IronFaunaPalette.UiText;
            }

            // Dynamic Filter Bars + Scroll Viewport Positioning
            bool showContrabandFilters = _bmTab == BmTab.Contraband;
            bool showTierBar = _bmTab == BmTab.Contraband || _bmTab == BmTab.Chips;
            if (_bmBodyBarGo != null) _bmBodyBarGo.SetActive(showContrabandFilters);
            if (_bmSideBarGo != null) _bmSideBarGo.SetActive(showContrabandFilters);
            if (_bmTierBarGo != null)
            {
                _bmTierBarGo.SetActive(showTierBar);
                var tierRt = (RectTransform)_bmTierBarGo.transform;
                float topY = _bmTab == BmTab.Chips ? -148f : -244f;
                MenuUI.Place(tierRt, new Vector2(0f, 1f), Vector2.one, new Vector2(18f, topY - 42f), new Vector2(-18f, topY));
            }
            if (_bmCrateBoxGo != null) _bmCrateBoxGo.SetActive(_bmTab == BmTab.Contraband);

            var vp = _bmContent.parent as RectTransform;
            if (vp != null)
            {
                float topCut = _bmTab == BmTab.Contraband ? -294f : (_bmTab == BmTab.Chips ? -198f : -150f);
                float botCut = _bmTab == BmTab.Contraband ? 174f : 16f;
                MenuUI.Place(vp, Vector2.zero, Vector2.one, new Vector2(0f, botCut), new Vector2(0f, topCut));
            }

            if (showContrabandFilters)
            {
                foreach (var kv in _bmBodyBtns)
                {
                    if (kv.Value != null)
                        MenuUI.SetButtonColors(kv.Value, kv.Key == _bmBodyFilter ? IronFaunaPalette.UiSelect : IronFaunaPalette.UiButton, IronFaunaPalette.CyanEnergy);
                }
                foreach (var kv in _bmSideBtns)
                {
                    if (kv.Value == null) continue;
                    bool active = kv.Key == _bmSideFilter;
                    Color sideCol = kv.Key == LockerSideFilter.Front ? IronFaunaPalette.CyanEnergy
                                  : kv.Key == LockerSideFilter.Back ? IronFaunaPalette.OrangeJointCore
                                  : IronFaunaPalette.UiSelect;
                    Color idleBg = kv.Key == LockerSideFilter.All ? IronFaunaPalette.UiButton : IronFaunaPalette.Lerp(IronFaunaPalette.DarkIron, sideCol, 0.24f);
                    MenuUI.SetButtonColors(kv.Value, active ? sideCol : idleBg, sideCol);
                    if (_bmSideTxts.TryGetValue(kv.Key, out var st) && st != null)
                        st.color = (active && kv.Key != LockerSideFilter.All) ? IronFaunaPalette.DarkIron : IronFaunaPalette.UiText;
                }
            }

            if (showTierBar)
            {
                bool chipMode = _bmTab == BmTab.Chips;
                foreach (var kv in _bmTierBtns)
                {
                    if (kv.Value == null) continue;
                    bool active = kv.Key == _bmTier;
                    bool unlocked = BlackMarketFactions.IsBlackMarketTierUnlocked(pilot, kv.Key);
                    Color tc = BlackMarketFactions.TierColor(kv.Key);
                    var tt = kv.Value.GetComponentInChildren<Text>();
                    string tLbl = BlackMarketFactions.TierName(kv.Key, chipMode);
                    if (unlocked)
                    {
                        MenuUI.SetButtonColors(kv.Value, active ? tc : IronFaunaPalette.Lerp(IronFaunaPalette.DarkIron, tc, 0.18f), tc);
                        if (tt != null) { tt.text = tLbl; tt.color = active ? IronFaunaPalette.DarkIron : IronFaunaPalette.UiText; }
                    }
                    else
                    {
                        Color lBg = active ? IronFaunaPalette.Lerp(IronFaunaPalette.UiPanel, IronFaunaPalette.ContrabandRed, 0.30f) : IronFaunaPalette.UiPanel;
                        MenuUI.SetButtonColors(kv.Value, lBg, IronFaunaPalette.ContrabandRed);
                        if (tt != null) { tt.text = tLbl + " [LOCKED]"; tt.color = active ? IronFaunaPalette.ContrabandRed : IronFaunaPalette.UiStatusBad; }
                    }
                }
            }

            if (_bmTab == BmTab.Contraband) RefreshBmContrabandTab(pilot, scrap, lv, pledged);
            else if (_bmTab == BmTab.Chips) RefreshBmChipsTab(pilot, scrap, lv);
            else if (_bmTab == BmTab.Barter) RefreshBmBarterTab(pilot, scrap, lv);
            else RefreshBmFactionsTab(pilot, scrap);
        }

        private void AddLockedTierBanner(string label, MechWeightClass tier)
        {
            string gate = BlackMarketFactions.TierGateLabel(tier);
            var lockCard = MenuUI.Panel(_bmContent, "BmTierLock", IronFaunaPalette.WithAlpha(IronFaunaPalette.ContrabandRed, 0.22f));
            MenuUI.Size(lockCard, 74f);
            var ls = MenuUI.Panel(lockCard.transform, "Stripe", IronFaunaPalette.ContrabandRed);
            MenuUI.Place(ls.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(8f, 0f));
            var lt = MenuUI.Label(lockCard.transform, $"{label} LOCKED  //  {gate}", 19, IronFaunaPalette.ContrabandRed, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(lt.rectTransform, new Vector2(0f, 0.50f), Vector2.one, new Vector2(18f, 0f), new Vector2(-12f, -4f));
            MenuUI.Fit(lt, 12);
            var ld = MenuUI.Label(lockCard.transform, "Build Reputation in FACTIONS (Rank 2 / Rank 3) OR win the Apex Championship to unlock this underground tier!", 14, IronFaunaPalette.UiText, TextAnchor.MiddleLeft);
            MenuUI.Place(ld.rectTransform, Vector2.zero, new Vector2(1f, 0.50f), new Vector2(18f, 4f), new Vector2(-12f, 0f));
            MenuUI.Fit(ld, 11);
        }

        private void RefreshBmContrabandTab(PilotProfile pilot, int scrap, int lv, UndergroundFaction pledged)
        {
            bool tierUnlocked = BlackMarketFactions.IsBlackMarketTierUnlocked(pilot, _bmTier);
            if (!tierUnlocked)
                AddLockedTierBanner(BlackMarketFactions.TierName(_bmTier, false), _bmTier);

            // Pledged faction discount applies to the Black-Box Salvage Crate too
            int crateCost = BlackMarketBarter.EffectivePrice(pilot, BlackMarketManager.MysteryCrateCost, pledged, null);
            if (_bmCrateBtn != null)
            {
                _bmCrateBtn.interactable = pilot != null && scrap >= crateCost;
                var ct = _bmCrateBtn.GetComponentInChildren<Text>();
                if (ct != null) ct.text = $"CRACK BLACK-BOX SALVAGE CRATE ({crateCost} CR · {BlackMarketFactions.Get(pledged).shortTag})";
            }

            int shown = 0;
            foreach (var item in BlackMarketManager.GetStock())
            {
                if (item == null) continue;
                if (ClamshellCatalog.WeightTier(item.set) != _bmTier) continue;
                if (!MatchesLockerFilter(item.slot, _bmBodyFilter)) continue;
                bool isFront = MechLoadout.IsFrontSlot(item.slot);
                if (_bmSideFilter == LockerSideFilter.Front && !isFront) continue;
                if (_bmSideFilter == LockerSideFilter.Back && isFront) continue;

                shown++;
                var cap = item;
                var fac = BlackMarketFactions.FactionForPart(item.slot, item.set);
                var facDef = BlackMarketFactions.Get(fac);
                bool sold = BlackMarketManager.IsSold(item.uid);
                Color rCol = item.contraband ? IronFaunaPalette.ContrabandRed : ClamshellCatalog.RarityColor(item.rarity);
                int reqLv = ClamshellCatalog.RequiredLevel(item.rarity);
                bool lvLocked = lv < reqLv;
                int effPrice = BlackMarketBarter.EffectivePrice(pilot, item.valueScrap, fac, item.uid);
                bool canBuy = !sold && tierUnlocked && !lvLocked && scrap >= effPrice;

                var row = MenuUI.Panel(_bmContent, "BM_" + item.uid, IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.94f));
                MenuUI.Size(row, 98f);
                var stripe = MenuUI.Panel(row.transform, "RStripe", rCol);
                MenuUI.Place(stripe.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(9f, 0f));

                string sideTag = isFront ? "<color=#24E5FF>[FRONT]</color>" : "<color=#FF7A1A>[BACK]</color>";
                var title = MenuUI.Label(row.transform, $"[{facDef.shortTag}] {item.DisplayTitle}", 19, rCol, TextAnchor.MiddleLeft, FontStyle.Bold);
                MenuUI.Place(title.rectTransform, new Vector2(0f, 0.54f), new Vector2(0.58f, 1f), new Vector2(18f, 0f), new Vector2(-4f, -2f));
                MenuUI.Fit(title, 12);

                var stats = MenuUI.Label(row.transform, $"{sideTag}  {item.CompactStats}  //  Q:{item.qualityPercent}%  //  {FormatAffixes(item).Replace("\n", " | ")}", 15, IronFaunaPalette.UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
                MenuUI.Place(stats.rectTransform, new Vector2(0f, 0.06f), new Vector2(0.58f, 0.54f), new Vector2(18f, 0f), new Vector2(-4f, 0f));
                MenuUI.Fit(stats, 11);

                var dBtn = MenuUI.CreateButton(row.transform, "3D", 16, IronFaunaPalette.UiButton, IronFaunaPalette.CyanEnergy, IronFaunaPalette.UiText, () => PreviewPartInAlley(cap));
                MenuUI.Place((RectTransform)dBtn.transform, new Vector2(0.59f, 0.14f), new Vector2(0.675f, 0.86f), Vector2.zero, Vector2.zero);

                var barBtn = MenuUI.CreateButton(row.transform, "BARTER", 15, IronFaunaPalette.UiSelect, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.UiText, () =>
                {
                    _bmBarterPart = cap;
                    _bmBarterChip = null;
                    PreviewPartInAlley(cap);
                    _bmTab = BmTab.Barter;
                    RefreshAll();
                });
                barBtn.interactable = !sold && tierUnlocked && !lvLocked;
                var bt = barBtn.GetComponentInChildren<Text>(); if (bt != null) MenuUI.Fit(bt, 11);
                MenuUI.Place((RectTransform)barBtn.transform, new Vector2(0.685f, 0.14f), new Vector2(0.805f, 0.86f), Vector2.zero, Vector2.zero);

                string buyLbl = sold ? "SOLD" : (!tierUnlocked ? "LOCKED" : (lvLocked ? $"LV {reqLv}" : $"BUY {effPrice}"));
                var buyBtn = MenuUI.CreateButton(row.transform, buyLbl, 16,
                    canBuy ? IronFaunaPalette.ContrabandRed : IronFaunaPalette.UiButton, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.UiText, () =>
                    {
                        if (BlackMarketManager.BuyContrabandWithPrice(pilot, cap, effPrice))
                        {
                            _loadout.Set(cap.slot, cap.set);
                            BlackMarketFactions.AddReputation(pilot, fac, 12, out bool up);
                            PreviewPartInAlley(cap);
                            _hubEnvStages?.TriggerAlleyDealFlash(rCol);
                            SetBmFeedback($"BOUGHT {cap.DisplayTitle}! +12 {facDef.shortTag} REP" + (up ? " (RANK UP!)" : ""), rCol);
                            if (_bmCrateResult != null) { _bmCrateResult.text = _bmFeedbackLine; _bmCrateResult.color = rCol; }
                            Changed();
                        }
                    });
                buyBtn.interactable = canBuy;
                var byt = buyBtn.GetComponentInChildren<Text>(); if (byt != null) MenuUI.Fit(byt, 11);
                MenuUI.Place((RectTransform)buyBtn.transform, new Vector2(0.815f, 0.14f), new Vector2(0.985f, 0.86f), Vector2.zero, Vector2.zero);
            }

            if (shown == 0)
            {
                var empty = MenuUI.Label(_bmContent, "NO CONTRABAND MATCHES THIS BODY / SIDE / TIER FILTER.\nTry switching Body tab, Side filter, or playing another round to rotate fresh Chop Shop stock!", 18, IronFaunaPalette.UiTextDim, TextAnchor.UpperLeft);
                MenuUI.Size(empty, 90f);
            }
        }

        private void RefreshBmChipsTab(PilotProfile pilot, int scrap, int lv)
        {
            bool tierUnlocked = BlackMarketFactions.IsBlackMarketTierUnlocked(pilot, _bmTier);
            if (!tierUnlocked)
                AddLockedTierBanner(BlackMarketFactions.TierName(_bmTier, true), _bmTier);

            foreach (var chip in PilotUpgrades.Chips)
            {
                if (BlackMarketFactions.ChipTier(chip.id) != _bmTier) continue;
                var cap = chip;
                var fac = BlackMarketFactions.FactionForChip(chip.id);
                var facDef = BlackMarketFactions.Get(fac);
                bool owned = pilot != null && pilot.chips != null && pilot.chips.Contains(chip.id);
                bool active = owned && pilot.IsChipActive(chip.id);
                bool lvLocked = !owned && lv < chip.minLevel;
                int effPrice = BlackMarketBarter.EffectivePrice(pilot, chip.cost, fac, "chip_" + chip.id);
                bool canBuy = !owned && tierUnlocked && !lvLocked && scrap >= effPrice;

                var row = MenuUI.Panel(_bmContent, "Chip_" + chip.id,
                    active ? IronFaunaPalette.WithAlpha(facDef.color, 0.25f) : IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.94f));
                MenuUI.Size(row, 96f);

                var stripe = MenuUI.Panel(row.transform, "RStripe", active ? IronFaunaPalette.UiStatusGood : facDef.color);
                MenuUI.Place(stripe.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(9f, 0f));

                string tag = owned ? (active ? " [ACTIVE]" : " [OFF]") : $" [LV {chip.minLevel}]";
                var title = MenuUI.Label(row.transform, $"[{facDef.shortTag}] {chip.name}{tag}", 19, active ? IronFaunaPalette.HazardYellow : facDef.color, TextAnchor.MiddleLeft, FontStyle.Bold);
                MenuUI.Place(title.rectTransform, new Vector2(0f, 0.54f), new Vector2(0.58f, 1f), new Vector2(18f, 0f), new Vector2(-4f, -2f));
                MenuUI.Fit(title, 12);

                var desc = MenuUI.Label(row.transform, chip.desc, 16, IronFaunaPalette.UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
                MenuUI.Place(desc.rectTransform, new Vector2(0f, 0.06f), new Vector2(0.58f, 0.54f), new Vector2(18f, 0f), new Vector2(-4f, 0f));
                MenuUI.Fit(desc, 11);

                var dBtn = MenuUI.CreateButton(row.transform, "3D", 16, IronFaunaPalette.UiButton, IronFaunaPalette.CyanEnergy, IronFaunaPalette.UiText, () =>
                {
                    _bmSelectedUpgradeId = cap.id;
                    _bmFeedbackLine = "";
                    PreviewSelectedChipInAlley();
                });
                MenuUI.Place((RectTransform)dBtn.transform, new Vector2(0.59f, 0.14f), new Vector2(0.675f, 0.86f), Vector2.zero, Vector2.zero);

                var barBtn = MenuUI.CreateButton(row.transform, "BARTER", 15, IronFaunaPalette.UiSelect, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.UiText, () =>
                {
                    _bmBarterChip = cap;
                    _bmBarterPart = null;
                    _bmSelectedUpgradeId = cap.id;
                    PreviewSelectedChipInAlley();
                    _bmTab = BmTab.Barter;
                    RefreshAll();
                });
                barBtn.interactable = !owned && tierUnlocked && !lvLocked;
                var bt = barBtn.GetComponentInChildren<Text>(); if (bt != null) MenuUI.Fit(bt, 11);
                MenuUI.Place((RectTransform)barBtn.transform, new Vector2(0.685f, 0.14f), new Vector2(0.805f, 0.86f), Vector2.zero, Vector2.zero);

                string bLbl = owned ? (active ? "TURN OFF" : "TURN ON")
                            : (!tierUnlocked ? "LOCKED" : (lvLocked ? $"LV {chip.minLevel}" : $"BUY {effPrice}"));
                Color bCol = owned ? (active ? IronFaunaPalette.UiStatusGood : IronFaunaPalette.UiButton)
                                   : (canBuy ? IronFaunaPalette.ContrabandRed : IronFaunaPalette.UiButton);
                Color tCol = (owned && active) ? IronFaunaPalette.DarkIron : IronFaunaPalette.UiText;

                var btn = MenuUI.CreateButton(row.transform, bLbl, 16, bCol, IronFaunaPalette.OrangeJointCore, tCol, () =>
                {
                    if (pilot == null) return;
                    _bmSelectedUpgradeId = cap.id;
                    if (owned)
                    {
                        PilotUpgrades.ToggleChip(pilot, cap.id);
                        PreviewSelectedChipInAlley();
                        RebuildMech();
                        RefreshAll();
                    }
                    else if (tierUnlocked && PilotUpgrades.BuyChipWithPrice(pilot, cap, effPrice))
                    {
                        BlackMarketFactions.AddReputation(pilot, fac, 20, out bool up);
                        _hubEnvStages?.TriggerAlleyDealFlash(facDef.color);
                        SetBmFeedback($"INSTALLED {cap.name}! +20 {facDef.shortTag} REP" + (up ? " (RANK UP!)" : ""), facDef.color);
                        PreviewSelectedChipInAlley();
                        RebuildMech();
                        RefreshAll();
                    }
                });
                btn.interactable = owned || canBuy;
                var abt = btn.GetComponentInChildren<Text>(); if (abt != null) MenuUI.Fit(abt, 11);
                MenuUI.Place((RectTransform)btn.transform, new Vector2(0.815f, 0.14f), new Vector2(0.985f, 0.86f), Vector2.zero, Vector2.zero);
            }
        }

        private void RefreshBmBarterTab(PilotProfile pilot, int scrap, int lv)
        {
            // Auto-pick first available buyable chip or part if none selected yet
            if (_bmBarterChip == null && (_bmBarterPart == null || BlackMarketManager.IsSold(_bmBarterPart.uid)))
            {
                _bmBarterPart = null;
                foreach (var c in PilotUpgrades.Chips)
                {
                    if (pilot == null || pilot.chips == null || !pilot.chips.Contains(c.id))
                    {
                        _bmBarterChip = c;
                        break;
                    }
                }
            }

            // Prune invalid/equipped spare offers
            for (int i = _bmBarterOffers.Count - 1; i >= 0; i--)
            {
                var o = _bmBarterOffers[i];
                if (o == null || pilot == null || pilot.partInventory == null || !pilot.partInventory.Contains(o) || pilot.IsPartEquipped(o.uid))
                    _bmBarterOffers.RemoveAt(i);
            }

            if (_bmBarterPart == null && _bmBarterChip == null)
            {
                var done = MenuUI.Label(_bmContent, "YOU ALREADY OWN ALL ILLEGAL CHIPS AND NO UNSOLD CONTRABAND IS TARGETED.\nClick [BARTER] on any item in CONTRABAND or ILLEGAL CHIPS!", 18, IronFaunaPalette.UiTextDim, TextAnchor.UpperLeft);
                MenuUI.Size(done, 90f);
                return;
            }

            bool isPart = _bmBarterPart != null;
            UndergroundFaction fac = isPart
                ? BlackMarketFactions.FactionForPart(_bmBarterPart.slot, _bmBarterPart.set)
                : BlackMarketFactions.FactionForChip(_bmBarterChip.id);
            var facDef = BlackMarketFactions.Get(fac);
            string itemKey = isPart ? _bmBarterPart.uid : ("chip_" + _bmBarterChip.id);
            string targetName = isPart ? _bmBarterPart.DisplayTitle : _bmBarterChip.name;
            int baseCost = isPart ? _bmBarterPart.valueScrap : _bmBarterChip.cost;
            int askPrice = BlackMarketBarter.EffectivePrice(pilot, baseCost, fac, itemKey);
            int offerTotal = BlackMarketBarter.TotalBarterOfferValue(pilot, _bmBarterOffers, fac);
            int cashDue = Mathf.Max(0, askPrice - offerTotal);
            int rep = BlackMarketFactions.GetRep(pilot, fac);
            int hagglePct = BlackMarketBarter.GetHaggleDiscountPct(itemKey);
            int patience = BlackMarketBarter.GetPatienceLeft(itemKey);

            // 1. Target Item + Haggle Card
            var tCard = MenuUI.Panel(_bmContent, "BarterTargetCard", IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.96f));
            MenuUI.Size(tCard, 118f);
            var tStripe = MenuUI.Panel(tCard.transform, "Stripe", facDef.color);
            MenuUI.Place(tStripe.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(9f, 0f));

            var tTitle = MenuUI.Label(tCard.transform, $"BARTER TARGET: {targetName}  [{facDef.shortTag}]", 20, facDef.color, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(tTitle.rectTransform, new Vector2(0f, 0.62f), new Vector2(0.72f, 1f), new Vector2(18f, 0f), new Vector2(-4f, -4f));
            MenuUI.Fit(tTitle, 13);

            int facPct = Mathf.RoundToInt(BlackMarketFactions.DiscountRate(rep) * 100f);
            var tSub = MenuUI.Label(tCard.transform, $"BASE {baseCost} CR · FACTION -{facPct}% · HAGGLE -{hagglePct}%  ->  ASK: {askPrice} CR\nPATIENCE: {patience}/3 ATTEMPTS LEFT", 15, IronFaunaPalette.UiText, TextAnchor.MiddleLeft);
            MenuUI.Place(tSub.rectTransform, new Vector2(0f, 0.08f), new Vector2(0.72f, 0.62f), new Vector2(18f, 0f), new Vector2(-4f, 0f));
            MenuUI.Fit(tSub, 11);

            var hagBtn = MenuUI.CreateButton(tCard.transform, patience > 0 && hagglePct < 36 ? "HAGGLE\n-12% CUT" : "MAX / DONE", 16,
                patience > 0 && hagglePct < 36 ? IronFaunaPalette.HazardYellow : IronFaunaPalette.UiButton,
                IronFaunaPalette.OrangeJointCore,
                patience > 0 && hagglePct < 36 ? IronFaunaPalette.DarkIron : IronFaunaPalette.UiText, () =>
                {
                    bool ok = BlackMarketBarter.TryHaggle(pilot, itemKey, fac, out string msg);
                    SetBmFeedback(msg, ok ? IronFaunaPalette.UiStatusGood : IronFaunaPalette.ContrabandRed);
                    if (ok) UiSfx.Select(); else UiSfx.Back();
                    RefreshAll();
                });
            hagBtn.interactable = patience > 0 && hagglePct < 36;
            var hbt = hagBtn.GetComponentInChildren<Text>(); if (hbt != null) MenuUI.Fit(hbt, 11);
            MenuUI.Place((RectTransform)hagBtn.transform, new Vector2(0.74f, 0.14f), new Vector2(0.98f, 0.86f), Vector2.zero, Vector2.zero);

            // 2. Barter Deal Summary & Close Deal Bar
            var dCard = MenuUI.Panel(_bmContent, "BarterDealBar", IronFaunaPalette.WithAlpha(IronFaunaPalette.UiSelect, 0.35f));
            MenuUI.Size(dCard, 86f);
            var dTxt = MenuUI.Label(dCard.transform,
                $"TRADE-IN VALUE: +{offerTotal:N0} CR ({_bmBarterOffers.Count} PARTS)   //   CASH NEEDED: {cashDue:N0} CR\n" +
                $"YOUR SCRAP: {scrap:N0} CR  {(scrap >= cashDue ? "— READY TO DEAL!" : $"— NEED {cashDue - scrap:N0} MORE CR OR ADD PARTS")}",
                16, cashDue <= scrap ? IronFaunaPalette.UiStatusGood : IronFaunaPalette.HazardYellow, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(dTxt.rectTransform, Vector2.zero, new Vector2(0.62f, 1f), new Vector2(16f, 0f), new Vector2(-4f, 0f));
            MenuUI.Fit(dTxt, 11);

            var clrBtn = MenuUI.CreateButton(dCard.transform, "CLEAR", 15, IronFaunaPalette.UiButton, IronFaunaPalette.CrimsonFront, IronFaunaPalette.UiText, () =>
            {
                _bmBarterOffers.Clear();
                RefreshAll();
            });
            MenuUI.Place((RectTransform)clrBtn.transform, new Vector2(0.63f, 0.16f), new Vector2(0.75f, 0.84f), Vector2.zero, Vector2.zero);

            bool tierOk = BlackMarketFactions.IsBlackMarketTierUnlocked(pilot, isPart ? ClamshellCatalog.WeightTier(_bmBarterPart.set) : BlackMarketFactions.ChipTier(_bmBarterChip.id));
            int reqLv = isPart ? ClamshellCatalog.RequiredLevel(_bmBarterPart.rarity) : _bmBarterChip.minLevel;
            bool dealReady = tierOk && lv >= reqLv && scrap >= cashDue;

            var closeBtn = MenuUI.CreateButton(dCard.transform, dealReady ? $"CLOSE DEAL ({cashDue} CR)" : "CANNOT DEAL", 16,
                dealReady ? IronFaunaPalette.PartyReady : IronFaunaPalette.UiButton,
                IronFaunaPalette.CyanEnergy,
                dealReady ? IronFaunaPalette.DarkIron : IronFaunaPalette.UiText, () =>
                {
                    string msg;
                    bool ok = isPart
                        ? BlackMarketBarter.ExecuteBarterPart(pilot, _bmBarterPart, _bmBarterOffers, fac, out msg)
                        : BlackMarketBarter.ExecuteBarterChip(pilot, _bmBarterChip, _bmBarterOffers, fac, out msg);
                    SetBmFeedback(msg, ok ? IronFaunaPalette.UiStatusGood : IronFaunaPalette.ContrabandRed);
                    if (ok)
                    {
                        if (isPart) _loadout.Set(_bmBarterPart.slot, _bmBarterPart.set);
                        _bmBarterPart = null;
                        _bmBarterChip = null;
                        _bmBarterOffers.Clear();
                        _hubEnvStages?.TriggerAlleyDealFlash(facDef.color);
                        Changed();
                    }
                    else RefreshAll();
                });
            closeBtn.interactable = dealReady;
            var cbt = closeBtn.GetComponentInChildren<Text>(); if (cbt != null) MenuUI.Fit(cbt, 11);
            MenuUI.Place((RectTransform)closeBtn.transform, new Vector2(0.76f, 0.16f), new Vector2(0.985f, 0.84f), Vector2.zero, Vector2.zero);

            // 3. Spare Locker Parts Picker
            var hdr = MenuUI.Label(_bmContent, $"OFFER UNEQUIPPED LOCKER PARTS ({facDef.shortTag} PAY +20% EXTRA FOR {ClamshellCatalog.WeightTierLabel(facDef.favoredWeight)} PARTS):", 16, IronFaunaPalette.CyanEnergy, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Size(hdr, 32f);
            MenuUI.Fit(hdr, 11);

            int spareCount = 0;
            if (pilot != null && pilot.partInventory != null)
            {
                foreach (var sp in pilot.partInventory)
                {
                    if (sp == null || pilot.IsPartEquipped(sp.uid)) continue;
                    spareCount++;
                    var capSp = sp;
                    bool offered = _bmBarterOffers.Contains(sp);
                    int bVal = BlackMarketBarter.PartBarterValue(pilot, sp, fac);
                    bool fav = ClamshellCatalog.WeightTier(sp.set) == facDef.favoredWeight;
                    Color rCol = ClamshellCatalog.RarityColor(sp.rarity);

                    var row = MenuUI.Panel(_bmContent, "Offer_" + sp.uid,
                        offered ? IronFaunaPalette.WithAlpha(IronFaunaPalette.OrangeJointCore, 0.30f) : IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.92f));
                    MenuUI.Size(row, 78f);
                    var st = MenuUI.Panel(row.transform, "Stripe", rCol);
                    MenuUI.Place(st.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(8f, 0f));

                    var tl = MenuUI.Label(row.transform, sp.DisplayTitle + (fav ? "  [FAVORED +20%]" : ""), 18, rCol, TextAnchor.MiddleLeft, FontStyle.Bold);
                    MenuUI.Place(tl.rectTransform, new Vector2(0f, 0.52f), new Vector2(0.74f, 1f), new Vector2(18f, 0f), new Vector2(-4f, 0f));
                    MenuUI.Fit(tl, 12);

                    var sb = MenuUI.Label(row.transform, $"{sp.CompactStats}  //  BARTER VALUE: +{bVal} CR", 15, IronFaunaPalette.UiText, TextAnchor.MiddleLeft);
                    MenuUI.Place(sb.rectTransform, new Vector2(0f, 0.06f), new Vector2(0.74f, 0.52f), new Vector2(18f, 0f), new Vector2(-4f, 0f));
                    MenuUI.Fit(sb, 11);

                    var ob = MenuUI.CreateButton(row.transform, offered ? "REMOVE" : $"+ OFFER (+{bVal})", 15,
                        offered ? IronFaunaPalette.UiButton : IronFaunaPalette.OrangeJointCore, IronFaunaPalette.CyanEnergy, IronFaunaPalette.UiText, () =>
                        {
                            if (offered) _bmBarterOffers.Remove(capSp);
                            else _bmBarterOffers.Add(capSp);
                            RefreshAll();
                        });
                    var obt = ob.GetComponentInChildren<Text>(); if (obt != null) MenuUI.Fit(obt, 11);
                    MenuUI.Place((RectTransform)ob.transform, new Vector2(0.76f, 0.14f), new Vector2(0.985f, 0.86f), Vector2.zero, Vector2.zero);
                }
            }
            if (spareCount == 0)
            {
                var none = MenuUI.Label(_bmContent, "NO UNEQUIPPED SPARE PARTS IN LOCKER — UNEQUIP PARTS IN LOCKER OR WIN MATCHES FOR SALVAGE!", 17, IronFaunaPalette.UiTextDim, TextAnchor.MiddleLeft);
                MenuUI.Size(none, 52f);
                MenuUI.Fit(none, 12);
            }
        }

        private void RefreshBmFactionsTab(PilotProfile pilot, int scrap)
        {
            var intro = MenuUI.Label(_bmContent, "PLEDGE TO AN UNDERGROUND FACTION TO EARN MATCH REP, UNLOCK HIGHER BLACK MARKET TIERS & BOOST BARTER RATES:", 16, IronFaunaPalette.HazardYellow, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Size(intro, 38f);
            MenuUI.Fit(intro, 11);

            for (int i = 0; i < BlackMarketFactions.FactionCount; i++)
            {
                var def = BlackMarketFactions.Factions[i];
                var capFac = def.faction;
                int rep = BlackMarketFactions.GetRep(pilot, capFac);
                int rank = BlackMarketFactions.RankForRep(rep);
                int floor = BlackMarketFactions.CurrentRankFloor(rank);
                int next = BlackMarketFactions.NextRankThreshold(rank);
                float prog = rank >= BlackMarketFactions.RankCount - 1 ? 1f : Mathf.Clamp01((rep - floor) / (float)Mathf.Max(1, next - floor));
                int discPct = Mathf.RoundToInt(BlackMarketFactions.DiscountRate(rep) * 100f);
                int bartPct = Mathf.RoundToInt(BlackMarketFactions.BarterBonusRate(rep) * 100f);
                bool pledged = pilot != null && pilot.activeFaction == (int)capFac;

                var card = MenuUI.Panel(_bmContent, "Faction_" + def.id,
                    pledged ? IronFaunaPalette.WithAlpha(def.color, 0.22f) : IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.94f));
                MenuUI.Size(card, 142f);

                var st = MenuUI.Panel(card.transform, "Stripe", def.color);
                MenuUI.Place(st.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(9f, 0f));

                string badge = pledged ? "  [PLEDGED ✓]" : "";
                var ft = MenuUI.Label(card.transform, $"{def.name}{badge}   //   RANK {rank}: {BlackMarketFactions.RankName(rank)} ({rep} REP)", 19, def.color, TextAnchor.MiddleLeft, FontStyle.Bold);
                MenuUI.Place(ft.rectTransform, new Vector2(0f, 0.72f), Vector2.one, new Vector2(18f, 0f), new Vector2(-12f, -4f));
                MenuUI.Fit(ft, 12);

                // Rep Progress Bar
                var barBg = MenuUI.Panel(card.transform, "RepBg", IronFaunaPalette.SteelBlack);
                MenuUI.Place(barBg.rectTransform, new Vector2(0.02f, 0.56f), new Vector2(0.98f, 0.68f), Vector2.zero, Vector2.zero);
                var barFill = MenuUI.Panel(barBg.transform, "RepFill", def.color);
                MenuUI.Place(barFill.rectTransform, Vector2.zero, new Vector2(prog, 1f), Vector2.zero, Vector2.zero);

                var perkLbl = MenuUI.Label(card.transform, $"DISCOUNT -{discPct}%  ·  BARTER +{bartPct}%   //   \"{def.motto}\"\n{def.perkNote}", 14, IronFaunaPalette.UiText, TextAnchor.UpperLeft);
                MenuUI.Place(perkLbl.rectTransform, new Vector2(0f, 0.30f), new Vector2(1f, 0.55f), new Vector2(18f, 0f), new Vector2(-12f, 0f));
                MenuUI.Fit(perkLbl, 10);

                // Actions Row: PLEDGE | DONATE SPARE | TRIBUTE 250 CR
                var actRow = MenuUI.NewRect(card.transform, "FacActions");
                MenuUI.Place(actRow, new Vector2(0.02f, 0.06f), new Vector2(0.98f, 0.29f), Vector2.zero, Vector2.zero);
                var ah = MenuUI.HStack(actRow.gameObject, 8f, 0); ah.childForceExpandWidth = true;

                var pBtn = MenuUI.CreateButton(actRow, pledged ? "ACTIVE FACTION ✓" : "PLEDGE ALLEGIANCE", 14,
                    pledged ? def.color : IronFaunaPalette.UiSelect, def.color, pledged ? IronFaunaPalette.DarkIron : IronFaunaPalette.UiText, () =>
                    {
                        BlackMarketFactions.PledgeFaction(pilot, capFac);
                        SetBmFeedback($"PLEDGED ALLEGIANCE TO {def.name}! MATCHES EARN +{def.shortTag} REP.", def.color);
                        RefreshAll();
                    });
                pBtn.interactable = !pledged;
                MenuUI.Size(pBtn, 32f, 100f, 1f);

                var donBtn = MenuUI.CreateButton(actRow, "DONATE SPARE (+REP)", 14, IronFaunaPalette.UiButton, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.UiText, () =>
                {
                    if (BlackMarketFactions.DonateLowestSpare(pilot, capFac, out string msg))
                    {
                        _hubEnvStages?.TriggerAlleyDealFlash(def.color);
                        SetBmFeedback(msg, def.color);
                        RefreshAll();
                    }
                    else SetBmFeedback(msg, IronFaunaPalette.ContrabandRed);
                });
                MenuUI.Size(donBtn, 32f, 100f, 1f);

                var tribBtn = MenuUI.CreateButton(actRow, $"TRIBUTE {BlackMarketFactions.TributeScrapCost} CR (+{BlackMarketFactions.TributeRepGain} REP)", 14,
                    scrap >= BlackMarketFactions.TributeScrapCost ? IronFaunaPalette.ContrabandRed : IronFaunaPalette.UiButton,
                    def.color, IronFaunaPalette.UiText, () =>
                    {
                        if (BlackMarketFactions.PayTribute(pilot, capFac, out string msg))
                        {
                            _hubEnvStages?.TriggerAlleyDealFlash(def.color);
                            SetBmFeedback(msg, def.color);
                            RefreshAll();
                        }
                        else SetBmFeedback(msg, IronFaunaPalette.ContrabandRed);
                    });
                tribBtn.interactable = scrap >= BlackMarketFactions.TributeScrapCost;
                MenuUI.Size(tribBtn, 32f, 110f, 1f);
            }
        }

        private void CrackBlackMarketCrate()
        {
            var pilot = PilotStore.GaragePilot;
            if (pilot == null) return;
            var pledged = (UndergroundFaction)Mathf.Clamp(pilot.activeFaction, 0, BlackMarketFactions.FactionCount - 1);
            int cost = BlackMarketBarter.EffectivePrice(pilot, BlackMarketManager.MysteryCrateCost, pledged, null);
            var rolled = BlackMarketManager.BuyMysteryCrate(pilot, cost);
            if (rolled == null) return;
            _loadout.Set(rolled.slot, rolled.set);
            pilot.loadout.Set(rolled.slot, rolled.set);
            pilot.equippedPartIds[(int)rolled.slot] = rolled.uid;
            BlackMarketFactions.AddReputation(pilot, pledged, 25, out _);
            PilotStore.Save();
            Color rCol = ClamshellCatalog.RarityColor(rolled.rarity);
            PreviewPartInAlley(rolled);
            _hubEnvStages?.TriggerAlleyDealFlash(rCol);
            if (_bmCrateResult != null)
            {
                _bmCrateResult.text = $"CRATE OPENED! {rolled.DisplayTitle}  //  {rolled.CompactStats}  //  Q:{rolled.qualityPercent}% (+25 REP)";
                _bmCrateResult.color = rCol;
            }
            Changed();
        }
    }
}
