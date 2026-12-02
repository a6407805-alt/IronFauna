using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using IronFauna.Combat;
using IronFauna.Core;
using IronFauna.Pilots;

namespace IronFauna.Menu
{
    /// <summary>
    /// Dedicated DOJO Hub Screen (partial IronFaunaMenuRoot):
    ///   - MY SPECIAL MOVES: Interactive Scroll Wheel live 3D demonstration card + click-and-drag reorderable
    ///     list so you can place favorite finishers first for instant access in combat!
    ///   - BUY SPECIAL MOVES: 54 purchasable martial-arts & wrestling moves across 6 fighting styles,
    ///     each with a live 3D Dojo demonstration on the right half!
    /// </summary>
    public partial class IronFaunaMenuRoot
    {
        private enum DojoTab { MySpecialMoves, BuySpecialMoves }

        private DojoStage _dojoStage;
        private DojoTab _dojoTab = DojoTab.MySpecialMoves;
        private int _dojoStyleFilter = -1; // -1 = ALL, 0..5 = FightingStyle
        private int _dojoWheelIdx = 0;

        private readonly Dictionary<DojoTab, Image> _dojoTabBtns = new Dictionary<DojoTab, Image>();
        private readonly Dictionary<int, Image> _dojoStyleBtns = new Dictionary<int, Image>();
        private GameObject _dojoStyleBarGo;
        private GameObject _dojoWheelPanelGo;
        private Text _dojoWheelPrevLbl;
        private Text _dojoWheelCurTitle;
        private Text _dojoWheelCurStats;
        private Text _dojoWheelNextLbl;
        private Image _dojoWheelCurAccent;
        private Text _dojoHeaderLabel;
        private Transform _dojoContent;
        private Text _dojoDemoBanner;
        private CombatMoveDef _lastDemoMove;

        /// <summary>Receives mouse scroll-wheel ticks over the Dojo Wheel preview card to cycle & demonstrate moves.</summary>
        private sealed class DojoScrollWheelZone : MonoBehaviour, IScrollHandler
        {
            public Action<int> onStep;

            public void OnScroll(PointerEventData eventData)
            {
                if (eventData == null || Mathf.Abs(eventData.scrollDelta.y) < 0.01f) return;
                onStep?.Invoke(eventData.scrollDelta.y > 0f ? -1 : 1);
            }
        }

        /// <summary>Click-and-drag reorder handler for owned Special Move rows inside _dojoContent.</summary>
        private sealed class ScrollMoveDragItem : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
        {
            public int itemIndex;
            public string moveTitle;
            public Color accentColor;
            public RectTransform listContainer;
            public Canvas rootCanvas;
            public Action<int, int> onReorder;

            private ScrollRect _scrollRect;
            private Image _rowImage;
            private Color _origColor;
            private GameObject _ghostGo;
            private RectTransform _ghostRt;
            private GameObject _dropLineGo;
            private RectTransform _dropLineRt;
            private int _targetIndex;
            private bool _dragging;

            private void CleanupVisuals()
            {
                if (_ghostGo != null) Destroy(_ghostGo);
                if (_dropLineGo != null) Destroy(_dropLineGo);
                _ghostGo = null;
                _dropLineGo = null;
                if (_rowImage != null && _dragging) _rowImage.color = _origColor;
                if (_scrollRect != null) _scrollRect.enabled = true;
                _dragging = false;
            }

            private void OnDisable() => CleanupVisuals();
            private void OnDestroy() => CleanupVisuals();

            public void OnBeginDrag(PointerEventData eventData)
            {
                if (listContainer == null || listContainer.childCount <= 1) return;
                _dragging = true;
                _targetIndex = itemIndex;
                _rowImage = GetComponent<Image>();
                if (_rowImage != null)
                {
                    _origColor = _rowImage.color;
                    _rowImage.color = IronFaunaPalette.WithAlpha(_origColor, 0.30f);
                }

                _scrollRect = GetComponentInParent<ScrollRect>();
                if (_scrollRect != null) _scrollRect.enabled = false;

                if (rootCanvas == null) rootCanvas = GetComponentInParent<Canvas>();
                if (rootCanvas != null)
                {
                    var ghostImg = MenuUI.Panel(rootCanvas.transform, "DragMoveGhost", IronFaunaPalette.WithAlpha(IronFaunaPalette.UiSelect, 0.94f));
                    ghostImg.raycastTarget = false;
                    _ghostGo = ghostImg.gameObject;
                    _ghostRt = ghostImg.rectTransform;
                    _ghostRt.sizeDelta = new Vector2(640f, 64f);
                    _ghostRt.position = eventData.position;

                    var bar = MenuUI.Panel(_ghostRt, "Accent", IronFaunaPalette.HazardYellow);
                    bar.raycastTarget = false;
                    MenuUI.Place(bar.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(8f, 0f));

                    var lbl = MenuUI.Label(_ghostRt, $"≡  #{itemIndex + 1}  {moveTitle}   (DRAG TO REORDER)", 19, IronFaunaPalette.UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
                    MenuUI.Place(lbl.rectTransform, Vector2.zero, Vector2.one, new Vector2(18f, 0f), new Vector2(-12f, 0f));
                    MenuUI.Fit(lbl, 12);
                }

                var dropImg = MenuUI.Panel(listContainer, "DropIndicatorLine", IronFaunaPalette.HazardYellow);
                dropImg.raycastTarget = false;
                var le = dropImg.gameObject.AddComponent<LayoutElement>();
                le.ignoreLayout = true;
                _dropLineGo = dropImg.gameObject;
                _dropLineRt = dropImg.rectTransform;
                _dropLineRt.anchorMin = new Vector2(0f, 1f);
                _dropLineRt.anchorMax = new Vector2(1f, 1f);
                _dropLineRt.pivot = new Vector2(0.5f, 0.5f);
                _dropLineRt.sizeDelta = new Vector2(0f, 6f);
                UpdateDropTarget(eventData);
            }

            public void OnDrag(PointerEventData eventData)
            {
                if (!_dragging) return;
                if (_ghostRt != null) _ghostRt.position = eventData.position;
                UpdateDropTarget(eventData);
            }

            private void UpdateDropTarget(PointerEventData eventData)
            {
                if (listContainer == null) return;
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(listContainer, eventData.position, eventData.pressEventCamera, out Vector2 localPt))
                    return;

                var rows = new List<RectTransform>();
                for (int i = 0; i < listContainer.childCount; i++)
                {
                    var ch = listContainer.GetChild(i) as RectTransform;
                    if (ch != null && ch.GetComponent<ScrollMoveDragItem>() != null) rows.Add(ch);
                }
                if (rows.Count == 0) return;

                int idx = rows.Count - 1;
                float lineY = rows[rows.Count - 1].anchoredPosition.y - rows[rows.Count - 1].rect.height;
                for (int i = 0; i < rows.Count; i++)
                {
                    var rt = rows[i];
                    float topY = rt.anchoredPosition.y;
                    float midY = topY - rt.rect.height * 0.5f;
                    if (localPt.y >= midY)
                    {
                        idx = i;
                        lineY = (i == 0) ? topY + 2f : topY + 4f;
                        break;
                    }
                }
                _targetIndex = idx;
                if (_dropLineRt != null)
                    _dropLineRt.anchoredPosition = new Vector2(0f, lineY);
            }

            public void OnEndDrag(PointerEventData eventData)
            {
                if (!_dragging) return;
                int finalTarget = _targetIndex;
                CleanupVisuals();
                if (finalTarget != itemIndex)
                    onReorder?.Invoke(itemIndex, finalTarget);
            }

            public void OnScroll(PointerEventData eventData)
            {
                var sr = GetComponentInParent<ScrollRect>();
                if (sr != null) sr.OnScroll(eventData);
            }
        }

        private void BuildDojoScreen(Transform garageRoot)
        {
            var screen = MenuUI.NewRect(garageRoot, "Screen_Dojo");
            MenuUI.Fill(screen);
            _hubScreenRoots[HubScreen.Dojo] = screen.gameObject;

            // Left half: My Special Moves (Scroll Wheel + Drag Order) & Buy Special Moves; Right half stays wide OPEN for the live 3D Dojo!
            var panel = MenuUI.Panel(screen, "DojoPanel", IronFaunaPalette.WithAlpha(IronFaunaPalette.UiPanel, 0.88f));
            MenuUI.Place(panel.rectTransform, Vector2.zero, new Vector2(0f, 1f), new Vector2(28f, 32f), new Vector2(1090f, -104f));

            var title = MenuUI.Label(panel.transform, "IRON DOJO  //  MY SPECIAL MOVES & SCROLL WHEEL", 25, IronFaunaPalette.HazardYellow, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(title.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(22f, -52f), new Vector2(-22f, -10f));
            MenuUI.Fit(title, 15);

            _dojoHeaderLabel = MenuUI.Label(panel.transform, "", 18, IronFaunaPalette.CyanEnergy, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(_dojoHeaderLabel.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(22f, -84f), new Vector2(-22f, -52f));
            MenuUI.Fit(_dojoHeaderLabel, 13);

            // 2 Sub-Tabs ONLY: MY SPECIAL MOVES | BUY SPECIAL MOVES (Create Special removed!)
            var tabRow = MenuUI.NewRect(panel.transform, "DojoSubTabs");
            MenuUI.Place(tabRow, new Vector2(0f, 1f), Vector2.one, new Vector2(18f, -144f), new Vector2(-18f, -90f));
            var th = MenuUI.HStack(tabRow.gameObject, 10f, 0); th.childForceExpandWidth = true;

            (DojoTab dt, string label)[] dTabs =
            {
                (DojoTab.MySpecialMoves,  "MY SPECIAL MOVES"),
                (DojoTab.BuySpecialMoves, $"BUY SPECIAL MOVES ({CombatMoveCatalog.AllMoves.Length})"),
            };
            foreach (var item in dTabs)
            {
                var cap = item.dt;
                var b = MenuUI.CreateButton(tabRow, item.label, 20, IronFaunaPalette.UiButton, IronFaunaPalette.HazardYellow, IronFaunaPalette.UiText, () =>
                {
                    _dojoTab = cap;
                    RefreshAll();
                });
                MenuUI.Size(b, 52f, 180f, 1f);
                var bt = b.GetComponentInChildren<Text>(); if (bt != null) MenuUI.Fit(bt, 13);
                _dojoTabBtns[cap] = b.targetGraphic as Image;
            }

            // Interactive Combat Scroll Wheel Demo Card (visible on MY SPECIAL MOVES)
            var wheelBox = MenuUI.Panel(panel.transform, "DojoScrollWheelCard", IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.96f));
            _dojoWheelPanelGo = wheelBox.gameObject;
            MenuUI.Place(wheelBox.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(18f, -310f), new Vector2(-18f, -154f));
            var wheelZone = wheelBox.gameObject.AddComponent<DojoScrollWheelZone>();
            wheelZone.onStep = StepDojoScrollWheel;

            _dojoWheelCurAccent = MenuUI.Panel(wheelBox.transform, "WheelAccent", IronFaunaPalette.HazardYellow);
            _dojoWheelCurAccent.raycastTarget = false;
            MenuUI.Place(_dojoWheelCurAccent.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(8f, 0f));

            var wHdr = MenuUI.Label(wheelBox.transform, "SCROLL WHEEL DEMO  //  ROLL MOUSE WHEEL HERE (OR CLICK ▲/▼) · PRESS [SPACE] IN FIGHT", 15, IronFaunaPalette.HazardYellow, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(wHdr.rectTransform, new Vector2(0f, 0.80f), new Vector2(0.84f, 1f), new Vector2(18f, 0f), new Vector2(-4f, -2f));
            MenuUI.Fit(wHdr, 11);

            var prevBtn = MenuUI.CreateButton(wheelBox.transform, "", 15, IronFaunaPalette.WithAlpha(IronFaunaPalette.UiButton, 0.45f), IronFaunaPalette.UiSelect, IronFaunaPalette.UiTextDim, () => StepDojoScrollWheel(-1));
            MenuUI.Place((RectTransform)prevBtn.transform, new Vector2(0.02f, 0.58f), new Vector2(0.83f, 0.79f), Vector2.zero, Vector2.zero);
            _dojoWheelPrevLbl = prevBtn.GetComponentInChildren<Text>();
            if (_dojoWheelPrevLbl != null)
            {
                _dojoWheelPrevLbl.alignment = TextAnchor.MiddleLeft;
                MenuUI.Fit(_dojoWheelPrevLbl, 11);
            }

            var curBox = MenuUI.Panel(wheelBox.transform, "WheelCurSlot", IronFaunaPalette.WithAlpha(IronFaunaPalette.UiSelect, 0.45f));
            curBox.raycastTarget = false;
            MenuUI.Place(curBox.rectTransform, new Vector2(0.02f, 0.25f), new Vector2(0.83f, 0.57f), Vector2.zero, Vector2.zero);

            _dojoWheelCurTitle = MenuUI.Label(curBox.transform, "", 20, IronFaunaPalette.HazardYellow, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(_dojoWheelCurTitle.rectTransform, new Vector2(0f, 0.44f), Vector2.one, new Vector2(12f, 0f), new Vector2(-8f, -2f));
            MenuUI.Fit(_dojoWheelCurTitle, 13);

            _dojoWheelCurStats = MenuUI.Label(curBox.transform, "", 14, IronFaunaPalette.UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(_dojoWheelCurStats.rectTransform, Vector2.zero, new Vector2(1f, 0.46f), new Vector2(12f, 2f), new Vector2(-8f, 0f));
            MenuUI.Fit(_dojoWheelCurStats, 11);

            var nextBtn = MenuUI.CreateButton(wheelBox.transform, "", 15, IronFaunaPalette.WithAlpha(IronFaunaPalette.UiButton, 0.45f), IronFaunaPalette.UiSelect, IronFaunaPalette.UiTextDim, () => StepDojoScrollWheel(1));
            MenuUI.Place((RectTransform)nextBtn.transform, new Vector2(0.02f, 0.03f), new Vector2(0.83f, 0.24f), Vector2.zero, Vector2.zero);
            _dojoWheelNextLbl = nextBtn.GetComponentInChildren<Text>();
            if (_dojoWheelNextLbl != null)
            {
                _dojoWheelNextLbl.alignment = TextAnchor.MiddleLeft;
                MenuUI.Fit(_dojoWheelNextLbl, 11);
            }

            var scrollUpBtn = MenuUI.CreateButton(wheelBox.transform, "▲\nSCROLL", 16, IronFaunaPalette.UiButton, IronFaunaPalette.CyanEnergy, IronFaunaPalette.UiText, () => StepDojoScrollWheel(-1));
            MenuUI.Place((RectTransform)scrollUpBtn.transform, new Vector2(0.845f, 0.52f), new Vector2(0.985f, 0.94f), Vector2.zero, Vector2.zero);
            var sut = scrollUpBtn.GetComponentInChildren<Text>(); if (sut != null) MenuUI.Fit(sut, 11);

            var scrollDnBtn = MenuUI.CreateButton(wheelBox.transform, "▼\nSCROLL", 16, IronFaunaPalette.UiButton, IronFaunaPalette.CyanEnergy, IronFaunaPalette.UiText, () => StepDojoScrollWheel(1));
            MenuUI.Place((RectTransform)scrollDnBtn.transform, new Vector2(0.845f, 0.06f), new Vector2(0.985f, 0.48f), Vector2.zero, Vector2.zero);
            var sdt = scrollDnBtn.GetComponentInChildren<Text>(); if (sdt != null) MenuUI.Fit(sdt, 11);

            // Style Filter Bar (visible on BUY SPECIAL MOVES tab)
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

            _dojoContent = MakeScrollContent(panel.transform, "DojoList", 320f, 16f);

            // Bottom-Right Live 3D Demo Caption & Replay Bar
            var demoBar = MenuUI.Panel(screen, "DojoDemoBar", IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.88f));
            MenuUI.Place(demoBar.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-1240f, 32f), new Vector2(-28f, 104f));
            var dEdge = MenuUI.Panel(demoBar.transform, "Edge", IronFaunaPalette.HazardYellow);
            MenuUI.Place(dEdge.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(7f, 0f));

            _dojoDemoBanner = MenuUI.Label(demoBar.transform, "3D DOJO DEMO: LIGHTNING 1-2-3 COMBO [BOXING]", 20, IronFaunaPalette.HazardYellow, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(_dojoDemoBanner.rectTransform, Vector2.zero, new Vector2(0.62f, 1f), new Vector2(18f, 0f), Vector2.zero);
            MenuUI.Fit(_dojoDemoBanner, 13);

            var replayBtn = MenuUI.CreateButton(demoBar.transform, "REPLAY DEMO", 18, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.RarityLegendary, IronFaunaPalette.UiText, () =>
            {
                if (_lastDemoMove != null) _dojoStage?.PlayDemo(_lastDemoMove);
            });
            MenuUI.Place((RectTransform)replayBtn.transform, new Vector2(0.63f, 0.14f), new Vector2(0.81f, 0.86f), Vector2.zero, Vector2.zero);

            var backBtn = MenuUI.CreateButton(demoBar.transform, "SHOP", 18, IronFaunaPalette.UiButton, IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, () => SelectHubScreen(HubScreen.Shop));
            MenuUI.Place((RectTransform)backBtn.transform, new Vector2(0.82f, 0.14f), new Vector2(0.98f, 0.86f), Vector2.zero, Vector2.zero);

            screen.gameObject.SetActive(false);
        }

        private void StepDojoScrollWheel(int delta)
        {
            var pilot = PilotStore.GaragePilot;
            var ordered = PilotUpgrades.GetOrderedSpecialMoves(pilot);
            if (ordered.Count == 0) return;
            _dojoWheelIdx = ((_dojoWheelIdx + delta) % ordered.Count + ordered.Count) % ordered.Count;
            var mv = CombatMoveCatalog.Find(ordered[_dojoWheelIdx]);
            if (mv != null) TriggerDojoMoveDemo(mv);
            UiSfx.Hover();
            RefreshDojoWheelCard(pilot, ordered);
        }

        private void TriggerDojoMoveDemo(CombatMoveDef move)
        {
            if (move == null) return;
            _lastDemoMove = move;
            _dojoStage?.PlayDemo(move);
            if (_dojoDemoBanner != null)
            {
                _dojoDemoBanner.text = $"3D DEMO: {move.name}  [{CombatMoveCatalog.StyleNames[(int)move.style]}]";
                _dojoDemoBanner.color = CombatMoveCatalog.StyleColor(move.style);
            }
        }

        private void RefreshDojoWheelCard(PilotProfile pilot, List<string> ordered)
        {
            if (_dojoWheelPanelGo == null || ordered == null || ordered.Count == 0) return;
            int n = ordered.Count;
            _dojoWheelIdx = ((_dojoWheelIdx % n) + n) % n;

            int prevIdx = (_dojoWheelIdx - 1 + n) % n;
            int nextIdx = (_dojoWheelIdx + 1) % n;
            var prevMove = n > 1 ? CombatMoveCatalog.Find(ordered[prevIdx]) : null;
            var curMove = CombatMoveCatalog.Find(ordered[_dojoWheelIdx]);
            var nextMove = n > 1 ? CombatMoveCatalog.Find(ordered[nextIdx]) : null;

            if (_dojoWheelPrevLbl != null)
                _dojoWheelPrevLbl.text = prevMove != null ? $"  ▲  PREV  #{prevIdx + 1}:  {prevMove.name}" : "  ▲  BUY MORE MOVES IN 'BUY SPECIAL MOVES'";
            if (_dojoWheelNextLbl != null)
                _dojoWheelNextLbl.text = nextMove != null ? $"  ▼  NEXT  #{nextIdx + 1}:  {nextMove.name}" : "  ▼  SCROLL WHEEL CYCLES ALL OWNED SPECIALS";

            if (curMove != null)
            {
                Color sCol = CombatMoveCatalog.StyleColor(curMove.style);
                if (_dojoWheelCurAccent != null) _dojoWheelCurAccent.color = sCol;
                if (_dojoWheelCurTitle != null)
                {
                    _dojoWheelCurTitle.text = $"▶  #{_dojoWheelIdx + 1}/{n}  {curMove.name}   [{CombatMoveCatalog.StyleNames[(int)curMove.style]}]";
                    _dojoWheelCurTitle.color = sCol;
                }
                if (_dojoWheelCurStats != null)
                    _dojoWheelCurStats.text = $"DMG {Mathf.RoundToInt(curMove.damage)} · STA {Mathf.RoundToInt(curMove.staminaCost)} · KD {curMove.knockdownSec:0.0}s   //   PERFORMING LIVE ON DOJO STAGE";
            }
        }

        private void RefreshDojoScreen(PilotProfile pilot)
        {
            if (_dojoContent == null || pilot == null) return;
            pilot.EnsureSize();

            foreach (var kv in _dojoTabBtns)
            {
                if (kv.Value == null) continue;
                bool active = kv.Key == _dojoTab;
                Color actCol = kv.Key == DojoTab.BuySpecialMoves ? IronFaunaPalette.OrangeJointCore : IronFaunaPalette.UiSelect;
                MenuUI.SetButtonColors(kv.Value, active ? actCol : IronFaunaPalette.UiButton, IronFaunaPalette.HazardYellow);
            }
            if (_dojoWheelPanelGo != null) _dojoWheelPanelGo.SetActive(_dojoTab == DojoTab.MySpecialMoves);
            if (_dojoStyleBarGo != null) _dojoStyleBarGo.SetActive(_dojoTab == DojoTab.BuySpecialMoves);
            foreach (var kv in _dojoStyleBtns)
            {
                if (kv.Value != null)
                {
                    bool active = kv.Key == _dojoStyleFilter;
                    MenuUI.SetButtonColors(kv.Value, active ? IronFaunaPalette.UiSelect : IronFaunaPalette.UiButton, IronFaunaPalette.CyanEnergy);
                }
            }

            // Adjust scroll viewport cleanly for Wheel Demo card vs Style Filter bar
            var vp = _dojoContent.parent as RectTransform;
            if (vp != null)
            {
                float topCut = _dojoTab == DojoTab.MySpecialMoves ? -318f : -206f;
                MenuUI.Place(vp, Vector2.zero, Vector2.one, new Vector2(0f, 16f), new Vector2(0f, topCut));
            }

            if (_dojoHeaderLabel != null)
                _dojoHeaderLabel.text = $"OWNED MOVES: {pilot.unlockedMoves.Count}/{CombatMoveCatalog.AllMoves.Length}  //  LV {pilot.Level}  //  {pilot.scrap:N0} CR  //  [E] PINS DOWNED FOES!";

            for (int i = _dojoContent.childCount - 1; i >= 0; i--) Destroy(_dojoContent.GetChild(i).gameObject);

            if (_dojoTab == DojoTab.MySpecialMoves) RefreshDojoMySpecialMoves(pilot);
            else RefreshDojoBuyMoves(pilot);
        }

        private void RefreshDojoMySpecialMoves(PilotProfile pilot)
        {
            var ordered = PilotUpgrades.GetOrderedSpecialMoves(pilot);
            RefreshDojoWheelCard(pilot, ordered);

            var tip = MenuUI.Label(_dojoContent, "CLICK & DRAG ANY MOVE BELOW TO REORDER YOUR SCROLL WHEEL (TOP SLOTS ARE FASTEST TO REACH):", 17, IronFaunaPalette.CyanEnergy, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Size(tip, 34f);
            MenuUI.Fit(tip, 12);

            var rootCanvas = _dojoContent.GetComponentInParent<Canvas>();
            var contentRt = _dojoContent as RectTransform;

            for (int idx = 0; idx < ordered.Count; idx++)
            {
                int capIdx = idx;
                var move = CombatMoveCatalog.Find(ordered[idx]);
                if (move == null) continue;
                var cap = move;
                Color sCol = CombatMoveCatalog.StyleColor(move.style);
                bool isWheelActive = idx == _dojoWheelIdx;

                var row = MenuUI.Panel(_dojoContent, $"MyMove_{idx}_{move.id}",
                    isWheelActive ? IronFaunaPalette.WithAlpha(IronFaunaPalette.UiSelect, 0.50f) : IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.94f));
                MenuUI.Size(row, 84f);

                var st = MenuUI.Panel(row.transform, "Stripe", sCol);
                st.raycastTarget = false;
                MenuUI.Place(st.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(8f, 0f));

                // Drag grip + priority order number (#1..#4 gold for quick-reach!)
                Color orderCol = idx < 4 ? IronFaunaPalette.HazardYellow : IronFaunaPalette.CyanEnergy;
                var grip = MenuUI.Panel(row.transform, "DragGrip", IronFaunaPalette.WithAlpha(orderCol, 0.16f));
                grip.raycastTarget = false;
                MenuUI.Place(grip.rectTransform, new Vector2(0.015f, 0.12f), new Vector2(0.115f, 0.88f), Vector2.zero, Vector2.zero);
                var gripLbl = MenuUI.Label(grip.transform, $"≡  #{idx + 1}", 19, orderCol, TextAnchor.MiddleCenter, FontStyle.Bold);
                MenuUI.Fill(gripLbl.rectTransform);
                MenuUI.Fit(gripLbl, 12);

                string badges = move.isPinAction ? " [1-2-3 PIN]" : move.isSubmission ? " [SUBMISSION]" : move.setsUpPin ? " [PIN SETUP]" : "";
                var tl = MenuUI.Label(row.transform, $"[{CombatMoveCatalog.StyleNames[(int)move.style]}] {move.name}{badges}", 19, sCol, TextAnchor.MiddleLeft, FontStyle.Bold);
                MenuUI.Place(tl.rectTransform, new Vector2(0.125f, 0.52f), new Vector2(0.67f, 1f), Vector2.zero, new Vector2(-4f, -2f));
                MenuUI.Fit(tl, 12);

                var sb = MenuUI.Label(row.transform, $"DMG {Mathf.RoundToInt(move.damage)} · STA {Mathf.RoundToInt(move.staminaCost)} · KD {move.knockdownSec:0.0}s  //  Drag row to reorder", 15, IronFaunaPalette.UiText, TextAnchor.MiddleLeft);
                MenuUI.Place(sb.rectTransform, new Vector2(0.125f, 0.06f), new Vector2(0.67f, 0.52f), Vector2.zero, new Vector2(-4f, 0f));
                MenuUI.Fit(sb, 11);

                // DEMO button selects this slot on the Scroll Wheel & performs it live in 3D
                var dm = MenuUI.CreateButton(row.transform, "DEMO", 16, IronFaunaPalette.UiButton, IronFaunaPalette.CyanEnergy, IronFaunaPalette.UiText, () =>
                {
                    _dojoWheelIdx = capIdx;
                    TriggerDojoMoveDemo(cap);
                    RefreshAll();
                });
                var dmt = dm.GetComponentInChildren<Text>(); if (dmt != null) MenuUI.Fit(dmt, 11);
                MenuUI.Place((RectTransform)dm.transform, new Vector2(0.68f, 0.14f), new Vector2(0.79f, 0.86f), Vector2.zero, Vector2.zero);

                // Nudge Up / Down buttons (single-click backup to drag-and-drop)
                var upBtn = MenuUI.CreateButton(row.transform, "▲", 16, IronFaunaPalette.UiButton, IronFaunaPalette.HazardYellow, IronFaunaPalette.UiText, () =>
                {
                    if (PilotUpgrades.MoveSpecialInOrder(pilot, capIdx, capIdx - 1))
                    {
                        _dojoWheelIdx = capIdx - 1;
                        TriggerDojoMoveDemo(cap);
                        RefreshAll();
                    }
                });
                upBtn.interactable = idx > 0;
                MenuUI.Place((RectTransform)upBtn.transform, new Vector2(0.80f, 0.14f), new Vector2(0.885f, 0.86f), Vector2.zero, Vector2.zero);

                var dnBtn = MenuUI.CreateButton(row.transform, "▼", 16, IronFaunaPalette.UiButton, IronFaunaPalette.HazardYellow, IronFaunaPalette.UiText, () =>
                {
                    if (PilotUpgrades.MoveSpecialInOrder(pilot, capIdx, capIdx + 1))
                    {
                        _dojoWheelIdx = capIdx + 1;
                        TriggerDojoMoveDemo(cap);
                        RefreshAll();
                    }
                });
                dnBtn.interactable = idx < ordered.Count - 1;
                MenuUI.Place((RectTransform)dnBtn.transform, new Vector2(0.895f, 0.14f), new Vector2(0.98f, 0.86f), Vector2.zero, Vector2.zero);

                // Attach Click-and-Drag reorder component
                var drag = row.gameObject.AddComponent<ScrollMoveDragItem>();
                drag.itemIndex = idx;
                drag.moveTitle = move.name;
                drag.accentColor = sCol;
                drag.listContainer = contentRt;
                drag.rootCanvas = rootCanvas;
                drag.onReorder = (from, to) =>
                {
                    if (PilotUpgrades.MoveSpecialInOrder(pilot, from, to))
                    {
                        _dojoWheelIdx = to;
                        var refreshed = PilotUpgrades.GetOrderedSpecialMoves(pilot);
                        if (to >= 0 && to < refreshed.Count)
                            TriggerDojoMoveDemo(CombatMoveCatalog.Find(refreshed[to]));
                        UiSfx.Select();
                        RefreshAll();
                    }
                };
            }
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
    }
}
