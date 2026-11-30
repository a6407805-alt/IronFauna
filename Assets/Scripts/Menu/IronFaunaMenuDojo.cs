using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using IronFauna.Combat;
using IronFauna.Core;
using IronFauna.Pilots;

namespace IronFauna.Menu
{
    /// <summary>
    /// Dedicated DOJO Hub Screen (partial IronFaunaMenuRoot):
    ///   - BUY MOVES: 54 purchasable moves across Wrestling, Boxing, Muay Thai, Karate/TKD, Judo/BJJ & Street/Mech
    ///     with live 3D demonstration of EVERY move on the right half!
    ///   - MY SPECIAL MENU: Configure your 4 combat Special Slots ([1] [2] [3] [4]) + Pin-Down ([E])!
    ///   - CREATE SPECIAL: Build & name your own 3-stage Custom Special Move (Opener -> Link -> Finisher + VFX),
    ///     watch it performed live in 3D, save it, and equip it for fights!
    /// </summary>
    public partial class IronFaunaMenuRoot
    {
        private enum DojoTab { BuyMoves, SpecialMenu, CreateSpecial }

        private DojoStage _dojoStage;
        private DojoTab _dojoTab = DojoTab.BuyMoves;
        private int _dojoStyleFilter = -1; // -1 = ALL, 0..5 = FightingStyle
        private int _dojoSelectedSlot = 0; // 0..3 for My Special Menu

        private readonly Dictionary<DojoTab, Image> _dojoTabBtns = new Dictionary<DojoTab, Image>();
        private readonly Dictionary<int, Image> _dojoStyleBtns = new Dictionary<int, Image>();
        private GameObject _dojoStyleBarGo;
        private Text _dojoHeaderLabel;
        private Transform _dojoContent;
        private Text _dojoDemoBanner;

        // Create-A-Special live draft state
        private string _draftSpecName = "IRON APOCALYPSE";
        private string _draftOpenerId = "flying_knee";
        private string _draftLinkId = "dempsey_roll";
        private string _draftFinisherId = "suplex";
        private int _draftVfxStyle = 0;
        private CombatMoveDef _lastDemoMove;
        private CustomSpecialMove _lastDemoCustom;

        private void BuildDojoScreen(Transform garageRoot)
        {
            var screen = MenuUI.NewRect(garageRoot, "Screen_Dojo");
            MenuUI.Fill(screen);
            _hubScreenRoots[HubScreen.Dojo] = screen.gameObject;

            // Left half: Dojo Shop, Special Menu & Custom Special Creator; Right half stays wide OPEN for the live 3D Dojo!
            var panel = MenuUI.Panel(screen, "DojoPanel", IronFaunaPalette.WithAlpha(IronFaunaPalette.UiPanel, 0.88f));
            MenuUI.Place(panel.rectTransform, Vector2.zero, new Vector2(0f, 1f), new Vector2(28f, 32f), new Vector2(1090f, -104f));

            var title = MenuUI.Label(panel.transform, "IRON DOJO  //  MARTIAL ARTS, WRESTLING & CUSTOM SPECIALS", 25, IronFaunaPalette.HazardYellow, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(title.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(22f, -52f), new Vector2(-22f, -10f));
            MenuUI.Fit(title, 15);

            _dojoHeaderLabel = MenuUI.Label(panel.transform, "", 18, IronFaunaPalette.CyanEnergy, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(_dojoHeaderLabel.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(22f, -84f), new Vector2(-22f, -52f));
            MenuUI.Fit(_dojoHeaderLabel, 13);

            // 3 Sub-Tabs: BUY MOVES | MY SPECIAL MENU | CREATE SPECIAL
            var tabRow = MenuUI.NewRect(panel.transform, "DojoSubTabs");
            MenuUI.Place(tabRow, new Vector2(0f, 1f), Vector2.one, new Vector2(18f, -144f), new Vector2(-18f, -90f));
            var th = MenuUI.HStack(tabRow.gameObject, 8f, 0); th.childForceExpandWidth = true;

            (DojoTab dt, string label)[] dTabs =
            {
                (DojoTab.BuyMoves,      "BUY MOVES (54)"),
                (DojoTab.SpecialMenu,   "MY SPECIAL MENU"),
                (DojoTab.CreateSpecial, "CREATE SPECIAL"),
            };
            foreach (var item in dTabs)
            {
                var cap = item.dt;
                var b = MenuUI.CreateButton(tabRow, item.label, 19, IronFaunaPalette.UiButton, IronFaunaPalette.HazardYellow, IronFaunaPalette.UiText, () =>
                {
                    _dojoTab = cap;
                    RefreshAll();
                });
                MenuUI.Size(b, 52f, 140f, 1f);
                var bt = b.GetComponentInChildren<Text>(); if (bt != null) MenuUI.Fit(bt, 13);
                _dojoTabBtns[cap] = b.targetGraphic as Image;
            }

            // Style Filter Bar (visible on BUY MOVES tab)
            var styleRow = MenuUI.NewRect(panel.transform, "DojoStyleFilters");
            _dojoStyleBarGo = styleRow.gameObject;
            MenuUI.Place(styleRow, new Vector2(0f, 1f), Vector2.one, new Vector2(18f, -198f), new Vector2(-18f, -150f));
            var sh = MenuUI.HStack(styleRow.gameObject, 6f, 0); sh.childForceExpandWidth = true;

            void AddStyleBtn(int idx, string txt)
            {
                var b = MenuUI.CreateButton(styleRow, txt, 15, IronFaunaPalette.UiButton, IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, () =>
                {
                    _dojoStyleFilter = idx;
                    RefreshAll();
                });
                MenuUI.Size(b, 46f, 60f, 1f);
                var t = b.GetComponentInChildren<Text>(); if (t != null) MenuUI.Fit(t, 11);
                _dojoStyleBtns[idx] = b.targetGraphic as Image;
            }
            AddStyleBtn(-1, "ALL");
            AddStyleBtn(0, "WRESTLING");
            AddStyleBtn(1, "BOXING");
            AddStyleBtn(2, "MUAY THAI");
            AddStyleBtn(3, "KARATE");
            AddStyleBtn(4, "JUDO/BJJ");
            AddStyleBtn(5, "STREET");

            _dojoContent = MakeScrollContent(panel.transform, "DojoList", 206f, 16f);

            // Bottom-Right Live 3D Demo Caption & Replay Bar
            var demoBar = MenuUI.Panel(screen, "DojoDemoBar", IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.88f));
            MenuUI.Place(demoBar.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-1240f, 32f), new Vector2(-28f, 104f));
            var dEdge = MenuUI.Panel(demoBar.transform, "Edge", IronFaunaPalette.HazardYellow);
            MenuUI.Place(dEdge.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(7f, 0f));

            _dojoDemoBanner = MenuUI.Label(demoBar.transform, "3D DOJO DEMO: VERTICAL SUPLEX [WRESTLING]", 20, IronFaunaPalette.HazardYellow, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(_dojoDemoBanner.rectTransform, Vector2.zero, new Vector2(0.62f, 1f), new Vector2(18f, 0f), Vector2.zero);
            MenuUI.Fit(_dojoDemoBanner, 13);

            var replayBtn = MenuUI.CreateButton(demoBar.transform, "REPLAY DEMO", 18, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.RarityLegendary, IronFaunaPalette.UiText, () =>
            {
                if (_lastDemoCustom != null) _dojoStage?.PlayCustomDemo(_lastDemoCustom);
                else if (_lastDemoMove != null) _dojoStage?.PlayDemo(_lastDemoMove);
            });
            MenuUI.Place((RectTransform)replayBtn.transform, new Vector2(0.63f, 0.14f), new Vector2(0.81f, 0.86f), Vector2.zero, Vector2.zero);

            var backBtn = MenuUI.CreateButton(demoBar.transform, "SHOP", 18, IronFaunaPalette.UiButton, IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, () => SelectHubScreen(HubScreen.Shop));
            MenuUI.Place((RectTransform)backBtn.transform, new Vector2(0.82f, 0.14f), new Vector2(0.98f, 0.86f), Vector2.zero, Vector2.zero);

            screen.gameObject.SetActive(false);
        }

        private void TriggerDojoMoveDemo(CombatMoveDef move)
        {
            if (move == null) return;
            _lastDemoMove = move;
            _lastDemoCustom = null;
            _dojoStage?.PlayDemo(move);
            if (_dojoDemoBanner != null)
            {
                _dojoDemoBanner.text = $"3D DEMO: {move.name}  [{CombatMoveCatalog.StyleNames[(int)move.style]}]";
                _dojoDemoBanner.color = CombatMoveCatalog.StyleColor(move.style);
            }
        }

        private void TriggerDojoCustomDemo(CustomSpecialMove custom)
        {
            if (custom == null) return;
            _lastDemoCustom = custom;
            _lastDemoMove = null;
            _dojoStage?.PlayCustomDemo(custom);
            if (_dojoDemoBanner != null)
            {
                _dojoDemoBanner.text = $"3D CUSTOM COMBO: {custom.name}";
                _dojoDemoBanner.color = CombatMoveCatalog.VfxColor(custom.vfxStyle);
            }
        }

        private void RefreshDojoScreen(PilotProfile pilot)
        {
            if (_dojoContent == null || pilot == null) return;
            pilot.EnsureSize();

            foreach (var kv in _dojoTabBtns)
            {
                if (kv.Value == null) continue;
                kv.Value.color = kv.Key == _dojoTab
                    ? (kv.Key == DojoTab.CreateSpecial ? IronFaunaPalette.OrangeJointCore : IronFaunaPalette.UiSelect)
                    : IronFaunaPalette.UiButton;
            }
            if (_dojoStyleBarGo != null) _dojoStyleBarGo.SetActive(_dojoTab == DojoTab.BuyMoves);
            foreach (var kv in _dojoStyleBtns)
            {
                if (kv.Value != null)
                    kv.Value.color = kv.Key == _dojoStyleFilter ? IronFaunaPalette.UiSelect : IronFaunaPalette.UiButton;
            }

            // Adjust scroll viewport top cleanly depending on whether style filter row is shown
            var vp = _dojoContent.parent as RectTransform;
            if (vp != null) MenuUI.Place(vp, Vector2.zero, Vector2.one, new Vector2(0f, 16f), new Vector2(0f, _dojoTab == DojoTab.BuyMoves ? -206f : -154f));

            if (_dojoHeaderLabel != null)
                _dojoHeaderLabel.text = $"OWNED MOVES: {pilot.unlockedMoves.Count}/{CombatMoveCatalog.AllMoves.Length}  //  LV {pilot.Level}  //  {pilot.scrap:N0} CR  //  [E] PINS DOWNED FOES!";

            for (int i = _dojoContent.childCount - 1; i >= 0; i--) Destroy(_dojoContent.GetChild(i).gameObject);

            if (_dojoTab == DojoTab.BuyMoves) RefreshDojoBuyMoves(pilot);
            else if (_dojoTab == DojoTab.SpecialMenu) RefreshDojoSpecialMenu(pilot);
            else RefreshDojoCreateSpecial(pilot);
        }

        private void RefreshDojoBuyMoves(PilotProfile pilot)
        {
            foreach (var move in CombatMoveCatalog.AllMoves)
            {
                if (_dojoStyleFilter >= 0 && (int)move.style != _dojoStyleFilter) continue;
                var cap = move;
                bool owned = PilotUpgrades.IsMoveUnlocked(pilot, move.id);
                bool lvLocked = !owned && pilot.Level < move.minLevel;
                bool canBuy = !owned && !lvLocked && pilot.scrap >= move.cost;
                Color sCol = CombatMoveCatalog.StyleColor(move.style);

                var row = MenuUI.Panel(_dojoContent, "Move_" + move.id,
                    owned ? IronFaunaPalette.WithAlpha(IronFaunaPalette.UiSelect, 0.30f) : IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.94f));
                MenuUI.Size(row, 102f);

                var stripe = MenuUI.Panel(row.transform, "Stripe", sCol);
                MenuUI.Place(stripe.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(9f, 0f));

                string badges = move.isPinAction ? " [1-2-3 PIN]" : move.isSubmission ? " [SUBMISSION]" : move.setsUpPin ? " [PIN SETUP]" : "";
                var title = MenuUI.Label(row.transform, $"[{CombatMoveCatalog.StyleNames[(int)move.style]}] {move.name}{badges}", 20, sCol, TextAnchor.MiddleLeft, FontStyle.Bold);
                MenuUI.Place(title.rectTransform, new Vector2(0f, 0.56f), new Vector2(0.66f, 1f), new Vector2(18f, 0f), new Vector2(-4f, -2f));
                MenuUI.Fit(title, 13);

                var sub = MenuUI.Label(row.transform, $"DMG {Mathf.RoundToInt(move.damage)} · STA {Mathf.RoundToInt(move.staminaCost)} · KD {move.knockdownSec:0.0}s  //  {move.desc}", 16, IronFaunaPalette.UiText, TextAnchor.MiddleLeft);
                MenuUI.Place(sub.rectTransform, new Vector2(0f, 0.06f), new Vector2(0.66f, 0.56f), new Vector2(18f, 0f), new Vector2(-4f, 0f));
                MenuUI.Fit(sub, 12);

                // DEMO button (live 3D demo!)
                var demoBtn = MenuUI.CreateButton(row.transform, "DEMO", 17, IronFaunaPalette.UiButton, IronFaunaPalette.CyanEnergy, IronFaunaPalette.UiText, () => TriggerDojoMoveDemo(cap));
                MenuUI.Place((RectTransform)demoBtn.transform, new Vector2(0.67f, 0.14f), new Vector2(0.79f, 0.86f), Vector2.zero, Vector2.zero);

                // BUY / OWNED button
                string bLbl = owned ? "OWNED" : (lvLocked ? $"LV {move.minLevel}" : $"BUY {move.cost}");
                Color bCol = owned ? IronFaunaPalette.PartyReady : (canBuy ? IronFaunaPalette.OrangeJointCore : IronFaunaPalette.UiButton);
                Color tCol = owned ? IronFaunaPalette.DarkIron : IronFaunaPalette.UiText;
                var buyBtn = MenuUI.CreateButton(row.transform, bLbl, 17, bCol, IronFaunaPalette.RarityLegendary, tCol, () =>
                {
                    TriggerDojoMoveDemo(cap);
                    if (!owned && PilotUpgrades.BuyMove(pilot, cap)) RefreshAll();
                });
                buyBtn.interactable = !owned && canBuy;
                var bt = buyBtn.GetComponentInChildren<Text>(); if (bt != null) MenuUI.Fit(bt, 12);
                MenuUI.Place((RectTransform)buyBtn.transform, new Vector2(0.80f, 0.14f), new Vector2(0.98f, 0.86f), Vector2.zero, Vector2.zero);
            }
        }

        private void RefreshDojoSpecialMenu(PilotProfile pilot)
        {
            var tip = MenuUI.Label(_dojoContent, "CLICK A SPECIAL SLOT BELOW, THEN PICK ANY OWNED MOVE OR CUSTOM FINISHER TO EQUIP IT FOR FIGHTS ([1] [2] [3] [4] / D-PAD):", 18, IronFaunaPalette.HazardYellow, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Size(tip, 44f);
            MenuUI.Fit(tip, 13);

            // 4 Active Combat Special Slots Row
            var slotRow = MenuUI.NewRect(_dojoContent, "SpecialSlotsRow");
            MenuUI.Size(slotRow, 108f);
            var sh = MenuUI.HStack(slotRow.gameObject, 8f, 0); sh.childForceExpandWidth = true;

            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                string id = pilot.equippedSpecials[i];
                var custom = PilotUpgrades.FindCustomSpecial(pilot, id);
                var single = custom == null ? CombatMoveCatalog.Find(id) : null;
                string sName = custom != null ? custom.name : (single != null ? single.name : "EMPTY");
                bool sel = idx == _dojoSelectedSlot;
                Color accent = custom != null ? CombatMoveCatalog.VfxColor(custom.vfxStyle)
                             : (single != null ? CombatMoveCatalog.StyleColor(single.style) : IronFaunaPalette.UiButton);

                var btn = MenuUI.CreateButton(slotRow, "", 16,
                    sel ? IronFaunaPalette.WithAlpha(accent, 0.36f) : IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.94f),
                    IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, () =>
                    {
                        _dojoSelectedSlot = idx;
                        if (custom != null) TriggerDojoCustomDemo(custom);
                        else if (single != null) TriggerDojoMoveDemo(single);
                        RefreshAll();
                    });
                MenuUI.Size(btn, 104f, 120f, 1f);

                var topBar = MenuUI.Panel(btn.transform, "Top", sel ? IronFaunaPalette.HazardYellow : accent);
                topBar.raycastTarget = false;
                MenuUI.Place(topBar.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -6f), Vector2.zero);

                var t1 = MenuUI.Label(btn.transform, $"SLOT {i + 1}  [KEY {i + 1}]", 16, IronFaunaPalette.UiAccent, TextAnchor.MiddleCenter, FontStyle.Bold);
                t1.raycastTarget = false;
                MenuUI.Place(t1.rectTransform, new Vector2(0f, 0.56f), Vector2.one, new Vector2(6f, 0f), new Vector2(-6f, -8f));
                MenuUI.Fit(t1, 12);

                var t2 = MenuUI.Label(btn.transform, sName, 18, sel ? IronFaunaPalette.HazardYellow : IronFaunaPalette.UiText, TextAnchor.MiddleCenter, FontStyle.Bold);
                t2.raycastTarget = false;
                MenuUI.Place(t2.rectTransform, Vector2.zero, new Vector2(1f, 0.56f), new Vector2(6f, 6f), new Vector2(-6f, 0f));
                MenuUI.Fit(t2, 12);
            }

            // Custom Specials first!
            if (pilot.customSpecials != null && pilot.customSpecials.Count > 0)
            {
                var cHdr = MenuUI.Label(_dojoContent, "MY CUSTOM CREATED SPECIALS:", 19, IronFaunaPalette.OrangeJointCore, TextAnchor.MiddleLeft, FontStyle.Bold);
                MenuUI.Size(cHdr, 34f);

                foreach (var c in pilot.customSpecials)
                {
                    if (c == null) continue;
                    var cap = c;
                    CombatMoveCatalog.ComputeCustomStats(c, out float dmg, out float sta, out float kd, out _);
                    Color vc = CombatMoveCatalog.VfxColor(c.vfxStyle);
                    var row = MenuUI.Panel(_dojoContent, "Cust_" + c.id, IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.94f));
                    MenuUI.Size(row, 86f);
                    var st = MenuUI.Panel(row.transform, "Stripe", vc);
                    MenuUI.Place(st.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(9f, 0f));

                    var tl = MenuUI.Label(row.transform, $"[CUSTOM 3-HIT] {c.name}", 20, vc, TextAnchor.MiddleLeft, FontStyle.Bold);
                    MenuUI.Place(tl.rectTransform, new Vector2(0f, 0.52f), new Vector2(0.65f, 1f), new Vector2(18f, 0f), Vector2.zero);
                    MenuUI.Fit(tl, 13);

                    var m1 = CombatMoveCatalog.Find(c.openerId)?.name ?? "?";
                    var m2 = CombatMoveCatalog.Find(c.linkId)?.name ?? "?";
                    var m3 = CombatMoveCatalog.Find(c.finisherId)?.name ?? "?";
                    var sb = MenuUI.Label(row.transform, $"DMG {Mathf.RoundToInt(dmg)} · STA {Mathf.RoundToInt(sta)}  //  {m1} -> {m2} -> {m3}", 15, IronFaunaPalette.UiText, TextAnchor.MiddleLeft);
                    MenuUI.Place(sb.rectTransform, new Vector2(0f, 0.06f), new Vector2(0.65f, 0.52f), new Vector2(18f, 0f), Vector2.zero);
                    MenuUI.Fit(sb, 11);

                    var dm = MenuUI.CreateButton(row.transform, "DEMO", 16, IronFaunaPalette.UiButton, IronFaunaPalette.CyanEnergy, IronFaunaPalette.UiText, () => TriggerDojoCustomDemo(cap));
                    MenuUI.Place((RectTransform)dm.transform, new Vector2(0.66f, 0.14f), new Vector2(0.78f, 0.86f), Vector2.zero, Vector2.zero);

                    var eq = MenuUI.CreateButton(row.transform, $"SET SLOT {_dojoSelectedSlot + 1}", 16, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.RarityLegendary, IronFaunaPalette.UiText, () =>
                    {
                        PilotUpgrades.EquipSpecialSlot(pilot, _dojoSelectedSlot, cap.id);
                        TriggerDojoCustomDemo(cap);
                        RefreshAll();
                    });
                    MenuUI.Place((RectTransform)eq.transform, new Vector2(0.79f, 0.14f), new Vector2(0.98f, 0.86f), Vector2.zero, Vector2.zero);
                }
            }

            var oHdr = MenuUI.Label(_dojoContent, "MY OWNED MARTIAL ARTS & WRESTLING MOVES:", 19, IronFaunaPalette.CyanEnergy, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Size(oHdr, 34f);

            foreach (var move in CombatMoveCatalog.AllMoves)
            {
                if (!PilotUpgrades.IsMoveUnlocked(pilot, move.id)) continue;
                var cap = move;
                Color sCol = CombatMoveCatalog.StyleColor(move.style);
                var row = MenuUI.Panel(_dojoContent, "Own_" + move.id, IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.92f));
                MenuUI.Size(row, 82f);
                var st = MenuUI.Panel(row.transform, "Stripe", sCol);
                MenuUI.Place(st.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(8f, 0f));

                var tl = MenuUI.Label(row.transform, $"[{CombatMoveCatalog.StyleNames[(int)move.style]}] {move.name}", 19, sCol, TextAnchor.MiddleLeft, FontStyle.Bold);
                MenuUI.Place(tl.rectTransform, new Vector2(0f, 0.52f), new Vector2(0.65f, 1f), new Vector2(18f, 0f), Vector2.zero);
                MenuUI.Fit(tl, 13);

                var sb = MenuUI.Label(row.transform, $"DMG {Mathf.RoundToInt(move.damage)} · STA {Mathf.RoundToInt(move.staminaCost)} · KD {move.knockdownSec:0.0}s", 16, IronFaunaPalette.UiText, TextAnchor.MiddleLeft);
                MenuUI.Place(sb.rectTransform, new Vector2(0f, 0.06f), new Vector2(0.65f, 0.52f), new Vector2(18f, 0f), Vector2.zero);
                MenuUI.Fit(sb, 12);

                var dm = MenuUI.CreateButton(row.transform, "DEMO", 16, IronFaunaPalette.UiButton, IronFaunaPalette.CyanEnergy, IronFaunaPalette.UiText, () => TriggerDojoMoveDemo(cap));
                MenuUI.Place((RectTransform)dm.transform, new Vector2(0.66f, 0.14f), new Vector2(0.78f, 0.86f), Vector2.zero, Vector2.zero);

                var eq = MenuUI.CreateButton(row.transform, $"SET SLOT {_dojoSelectedSlot + 1}", 16, IronFaunaPalette.UiSelect, IronFaunaPalette.HazardYellow, IronFaunaPalette.UiText, () =>
                {
                    PilotUpgrades.EquipSpecialSlot(pilot, _dojoSelectedSlot, cap.id);
                    TriggerDojoMoveDemo(cap);
                    RefreshAll();
                });
                MenuUI.Place((RectTransform)eq.transform, new Vector2(0.79f, 0.14f), new Vector2(0.98f, 0.86f), Vector2.zero, Vector2.zero);
            }
        }

        private void RefreshDojoCreateSpecial(PilotProfile pilot)
        {
            var ownedList = new List<CombatMoveDef>();
            foreach (var m in CombatMoveCatalog.AllMoves)
                if (!m.isPinAction && PilotUpgrades.IsMoveUnlocked(pilot, m.id)) ownedList.Add(m);
            if (ownedList.Count == 0) ownedList.Add(CombatMoveCatalog.AllMoves[1]);

            int FindIdx(string id)
            {
                int k = ownedList.FindIndex(x => x.id == id);
                return k >= 0 ? k : 0;
            }
            int i1 = FindIdx(_draftOpenerId); _draftOpenerId = ownedList[i1].id;
            int i2 = FindIdx(_draftLinkId);   _draftLinkId = ownedList[i2].id;
            int i3 = FindIdx(_draftFinisherId); _draftFinisherId = ownedList[i3].id;

            var hdr = MenuUI.Label(_dojoContent, "CHAIN ANY 3 OWNED MOVES INTO YOUR OWN SIGNATURE SPECIAL COMBO:", 19, IronFaunaPalette.OrangeJointCore, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Size(hdr, 36f);
            MenuUI.Fit(hdr, 13);

            var nameLbl = MenuUI.Label(_dojoContent, "CUSTOM SPECIAL NAME:", 18, IronFaunaPalette.UiTextDim, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Size(nameLbl, 28f);
            var nameField = BuildInputField(_dojoContent, _draftSpecName);
            MenuUI.Size((RectTransform)nameField.transform, 54f);
            nameField.characterLimit = 22;
            nameField.onEndEdit.AddListener(v => { if (!string.IsNullOrWhiteSpace(v)) _draftSpecName = v.Trim().ToUpperInvariant(); });

            var c1 = MenuUI.CreateCycler(_dojoContent, "1. Opener",
                () => { _draftOpenerId = ownedList[(i1 - 1 + ownedList.Count) % ownedList.Count].id; RefreshAll(); },
                () => { _draftOpenerId = ownedList[(i1 + 1) % ownedList.Count].id; RefreshAll(); });
            c1.Value.text = ownedList[i1].name;

            var c2 = MenuUI.CreateCycler(_dojoContent, "2. Link hit",
                () => { _draftLinkId = ownedList[(i2 - 1 + ownedList.Count) % ownedList.Count].id; RefreshAll(); },
                () => { _draftLinkId = ownedList[(i2 + 1) % ownedList.Count].id; RefreshAll(); });
            c2.Value.text = ownedList[i2].name;

            var c3 = MenuUI.CreateCycler(_dojoContent, "3. Finisher",
                () => { _draftFinisherId = ownedList[(i3 - 1 + ownedList.Count) % ownedList.Count].id; RefreshAll(); },
                () => { _draftFinisherId = ownedList[(i3 + 1) % ownedList.Count].id; RefreshAll(); });
            c3.Value.text = ownedList[i3].name;

            int vfxCount = CombatMoveCatalog.VfxNames.Length;
            var cv = MenuUI.CreateCycler(_dojoContent, "Impact VFX",
                () => { _draftVfxStyle = ((_draftVfxStyle - 1) % vfxCount + vfxCount) % vfxCount; RefreshAll(); },
                () => { _draftVfxStyle = (_draftVfxStyle + 1) % vfxCount; RefreshAll(); });
            cv.Value.text = CombatMoveCatalog.VfxNames[_draftVfxStyle];

            var draft = new CustomSpecialMove
            {
                id = "draft",
                name = _draftSpecName,
                openerId = _draftOpenerId,
                linkId = _draftLinkId,
                finisherId = _draftFinisherId,
                vfxStyle = _draftVfxStyle,
            };
            CombatMoveCatalog.ComputeCustomStats(draft, out float totalDmg, out float totalSta, out float maxKd, out bool pinSetup);

            var statBox = MenuUI.Panel(_dojoContent, "DraftStats", IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.94f));
            MenuUI.Size(statBox, 64f);
            var statLbl = MenuUI.Label(statBox.transform,
                $"COMBO STATS:  DMG {Mathf.RoundToInt(totalDmg)}  ·  STAMINA {Mathf.RoundToInt(totalSta)}  ·  KNOCKDOWN {maxKd:0.0}s{(pinSetup ? "  ·  [PIN SETUP!]" : "")}",
                19, CombatMoveCatalog.VfxColor(_draftVfxStyle), TextAnchor.MiddleCenter, FontStyle.Bold);
            MenuUI.Fill(statLbl.rectTransform);
            MenuUI.Fit(statLbl, 13);

            // Action Buttons: WATCH 3D DEMO | SAVE & EQUIP TO SLOT 1
            var actRow = MenuUI.NewRect(_dojoContent, "DraftActions");
            MenuUI.Size(actRow, 62f);
            var ah = MenuUI.HStack(actRow.gameObject, 10f, 0); ah.childForceExpandWidth = true;

            var demoBtn = MenuUI.CreateButton(actRow, "WATCH LIVE 3D DEMO", 20, IronFaunaPalette.UiSelect, IronFaunaPalette.CyanEnergy, IronFaunaPalette.UiText, () => TriggerDojoCustomDemo(draft));
            MenuUI.Size(demoBtn, 60f, 180f, 1f);

            var saveBtn = MenuUI.CreateButton(actRow, "SAVE & EQUIP TO SLOT 1", 20, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.RarityLegendary, IronFaunaPalette.UiText, () =>
            {
                var saved = PilotUpgrades.SaveCustomSpecial(pilot, _draftSpecName, _draftOpenerId, _draftLinkId, _draftFinisherId, _draftVfxStyle);
                if (saved != null)
                {
                    PilotUpgrades.EquipSpecialSlot(pilot, 0, saved.id);
                    TriggerDojoCustomDemo(saved);
                    _dojoTab = DojoTab.SpecialMenu;
                    RefreshAll();
                }
            });
            MenuUI.Size(saveBtn, 60f, 180f, 1f);
        }
    }
}
