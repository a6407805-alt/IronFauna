using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using IronFauna.Core;
using IronFauna.Menu.Lobby;
using IronFauna.Pilots;
using P = IronFauna.Core.IronFaunaPalette;

namespace IronFauna.Menu
{
    /// <summary>
    /// COACH STUDIO (owner 2026-12-01: "make a coach shop to buy clothes and accessories, it also adds stats to the robot,
    /// make tiers of items"). Left panel, three tabs:
    ///   COACH SHOP - 8 slot chips, item cards per slot (tier bar + badge, name, blurb, robot bonuses, set tag, price /
    ///                level gate, TRY ON / BUY / EQUIP), a live bonus summary with set progress and try-on deltas.
    ///   IDENTITY   - name, clan tag, skin, crew colour (dyes crew-colour items), accent, active pilot, new pilot.
    ///   UPGRADES   - the pilot upgrade tracks (unchanged).
    /// The live 3D coach on the right wears the try-on item and the camera pushes in on the slot being shopped.
    /// </summary>
    public partial class IronFaunaMenuRoot
    {
        private enum CoachTab { Shop, Identity, Upgrades }

        private Transform _coachContent;
        private CoachTab _coachTab = CoachTab.Shop;
        private CoachSlot _coachSlot = CoachSlot.Top;
        private CoachItem _coachTryOn;
        private readonly Image[] _coachTabBtns = new Image[3];
        private readonly Image[] _coachSlotBtns = new Image[CoachWardrobe.SlotCount];
        private RectTransform _coachSlotRow;
        private Text _coachScrap, _coachToast;
        private float _coachToastUntil;

        private static readonly string[] CoachTabNames = { "COACH SHOP", "IDENTITY", "PILOT UPGRADES" };

        // ------------------------------------------------------------------ build
        private void BuildCoachScreen(Transform garageRoot)
        {
            var screen = MenuUI.NewRect(garageRoot, "Screen_Coach");
            MenuUI.Fill(screen);
            _hubScreenRoots[HubScreen.Coach] = screen.gameObject;

            // left panel; the right half stays open for the live 3D coach on the podium
            var panel = MenuUI.Panel(screen, "CoachPanel", P.WithAlpha(P.UiPanel, 0.9f));
            MenuUI.Place(panel.rectTransform, Vector2.zero, new Vector2(0f, 1f), new Vector2(28f, 32f), new Vector2(1060f, -104f));
            var edge = MenuUI.Panel(panel.transform, "Edge", P.WithAlpha(P.HazardYellow, 0.85f));
            MenuUI.Place(edge.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -4f), Vector2.zero);

            var title = MenuUI.Label(panel.transform, "COACH STUDIO  //  OUTFITTERS", 28, P.HazardYellow, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(0.62f, 1f), new Vector2(22f, -58f), new Vector2(0f, -10f));
            MenuUI.Fit(title, 15);
            _coachScrap = MenuUI.Label(panel.transform, "", 24, P.ScrapGold, TextAnchor.MiddleRight, FontStyle.Bold);
            MenuUI.Place(_coachScrap.rectTransform, new Vector2(0.62f, 1f), Vector2.one, new Vector2(0f, -58f), new Vector2(-22f, -10f));
            MenuUI.Fit(_coachScrap, 13);

            var tabRow = MenuUI.NewRect(panel.transform, "CoachTabs");
            MenuUI.Place(tabRow, new Vector2(0f, 1f), Vector2.one, new Vector2(18f, -118f), new Vector2(-18f, -64f));
            var th = MenuUI.HStack(tabRow.gameObject, 10f, 0); th.childForceExpandWidth = true;
            for (int i = 0; i < CoachTabNames.Length; i++)
            {
                var tab = (CoachTab)i;
                var b = MenuUI.CreateButton(tabRow, CoachTabNames[i], 20, P.UiButton, P.UiSelect, P.UiText, () =>
                {
                    _coachTab = tab;
                    if (tab != CoachTab.Shop) ClearCoachTryOn(false);
                    _hubEnvStages?.FocusCoachSlot(tab == CoachTab.Shop ? (int)_coachSlot : -1);
                    RefreshAll();
                });
                MenuUI.Size(b, 52f, 160f, 1f);
                _coachTabBtns[i] = b.targetGraphic as Image;
            }

            // slot chips (shop tab only)
            _coachSlotRow = MenuUI.NewRect(panel.transform, "SlotChips");
            MenuUI.Place(_coachSlotRow, new Vector2(0f, 1f), Vector2.one, new Vector2(18f, -178f), new Vector2(-18f, -128f));
            var sh = MenuUI.HStack(_coachSlotRow.gameObject, 6f, 0); sh.childForceExpandWidth = true;
            for (int s = 0; s < CoachWardrobe.SlotCount; s++)
            {
                var slot = (CoachSlot)s;
                var b = MenuUI.CreateButton(_coachSlotRow, CoachWardrobe.SlotNames[s], 17, P.UiButton, P.UiSelect, P.UiText, () =>
                {
                    _coachSlot = slot;
                    ClearCoachTryOn(false);
                    _hubEnvStages?.FocusCoachSlot((int)slot);
                    RefreshAll();
                });
                MenuUI.Size(b, 50f, 90f, 1f);
                _coachSlotBtns[s] = b.targetGraphic as Image;
            }

            _coachContent = MakeScrollContent(panel.transform, "CoachContent", 188f, 60f);

            _coachToast = MenuUI.Label(panel.transform, "", 19, P.UiStatusGood, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(_coachToast.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(22f, 10f), new Vector2(-22f, 54f));
            MenuUI.Fit(_coachToast, 12);

            var backShop = MenuUI.CreateButton(screen, "RETURN TO SHOP", 22, P.UiButton, P.UiSelect, P.UiText, () =>
            {
                ClearCoachTryOn(false);
                SelectHubScreen(HubScreen.Shop);
            });
            MenuUI.Place((RectTransform)backShop.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-340f, 32f), new Vector2(-28f, 102f));

            screen.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ actions
        private void ApplyCoachLookChange(PilotProfile pilot)
        {
            PilotStore.Save();
            _hubEnvStages?.SyncCoachAppearance(pilot, _coachTryOn);
            PartySession.Existing?.NotifyLocalProfileChanged();
            RefreshAll();
        }

        private void ClearCoachTryOn(bool resync)
        {
            if (_coachTryOn == null) return;
            _coachTryOn = null;
            if (resync) _hubEnvStages?.SyncCoachAppearance(PilotStore.GaragePilot, null);
        }

        private void CoachToast(string text, Color color)
        {
            if (_coachToast == null) return;
            _coachToast.text = text;
            _coachToast.color = color;
            _coachToastUntil = Time.unscaledTime + 4f;
        }

        private void TryOnCoachItem(PilotProfile pilot, CoachItem item)
        {
            _coachTryOn = _coachTryOn == item || CoachWardrobe.Wears(pilot, item) ? null : item;
            _hubEnvStages?.SyncCoachAppearance(pilot, _coachTryOn);
            RefreshAll();
        }

        private void BuyCoachItem(PilotProfile pilot, CoachItem item)
        {
            if (!CoachWardrobe.Buy(pilot, item)) return;
            _coachTryOn = null;
            UiSfx.Select();
            CoachToast($"BOUGHT {item.name}  -{item.price:N0} SCRAP  //  {item.stats.Describe()} TO YOUR ROBOT", P.WardrobeTier((int)item.tier));
            RebuildMech();
            ApplyCoachLookChange(pilot);
        }

        private void EquipCoachItem(PilotProfile pilot, CoachItem item)
        {
            if (!CoachWardrobe.Equip(pilot, item)) return;
            _coachTryOn = null;
            CoachToast($"EQUIPPED {item.name}", P.UiAccent);
            RebuildMech();
            ApplyCoachLookChange(pilot);
        }

        // ------------------------------------------------------------------ refresh
        private void RefreshCoachScreen(PilotProfile pilot)
        {
            if (_coachContent == null || pilot == null) return;
            CoachWardrobe.Ensure(pilot);
            for (int i = _coachContent.childCount - 1; i >= 0; i--) Destroy(_coachContent.GetChild(i).gameObject);

            for (int i = 0; i < _coachTabBtns.Length; i++)
                if (_coachTabBtns[i] != null)
                    MenuUI.SetButtonColors(_coachTabBtns[i], (int)_coachTab == i ? (i == 2 ? P.OrangeJointCore : P.UiSelect) : P.UiButton, P.UiSelect);
            if (_coachSlotRow != null) _coachSlotRow.gameObject.SetActive(_coachTab == CoachTab.Shop);
            for (int s = 0; s < _coachSlotBtns.Length; s++)
            {
                if (_coachSlotBtns[s] == null) continue;
                var worn = CoachWardrobe.Worn(pilot, (CoachSlot)s);
                Color wornTier = worn != null && worn.tier > CoachTier.Standard ? P.WithAlpha(P.WardrobeTier((int)worn.tier), 0.55f) : P.UiButton;
                MenuUI.SetButtonColors(_coachSlotBtns[s], (int)_coachSlot == s ? P.UiSelect : wornTier, P.UiSelect);
            }
            if (_coachScrap != null) _coachScrap.text = $"{pilot.name}  //  LV {pilot.Level}  //  {pilot.scrap:N0} SCRAP";
            if (_coachToast != null && Time.unscaledTime > _coachToastUntil) _coachToast.text = "";

            switch (_coachTab)
            {
                case CoachTab.Shop: BuildCoachShopList(pilot); break;
                case CoachTab.Identity: BuildCoachIdentity(pilot); break;
                default: BuildCoachUpgrades(pilot); break;
            }
        }

        private void BuildCoachShopList(PilotProfile pilot)
        {
            // bonus summary: what the coach's outfit gives the robot right now (and with the try-on)
            var now = CoachWardrobe.TotalStats(pilot);
            var withTry = _coachTryOn != null ? CoachWardrobe.TotalStats(pilot, _coachTryOn) : now;
            var sum = MenuUI.Panel(_coachContent, "BonusSummary", P.WithAlpha(P.DarkIron, 0.94f));
            MenuUI.Size(sum, 104f);
            var sumHdr = MenuUI.Label(sum.transform, "COACH BONUSES TO YOUR ROBOT", 17, P.UiTextDim, TextAnchor.UpperLeft, FontStyle.Bold);
            MenuUI.Place(sumHdr.rectTransform, new Vector2(0f, 0.66f), new Vector2(1f, 1f), new Vector2(16f, 0f), new Vector2(-16f, -6f));
            string stats = now.Describe("   ");
            if (_coachTryOn != null)
            {
                string delta = Delta(now, withTry);
                stats = withTry.Describe("   ") + (string.IsNullOrEmpty(delta) ? "" : $"   <color=#{ColorUtility.ToHtmlStringRGB(P.UiStatusGood)}>({delta})</color>");
            }
            var sumStats = MenuUI.Label(sum.transform, stats, 21, P.UiAccent, TextAnchor.MiddleLeft, FontStyle.Bold);
            sumStats.supportRichText = true;
            MenuUI.Place(sumStats.rectTransform, new Vector2(0f, 0.34f), new Vector2(1f, 0.7f), new Vector2(16f, 0f), new Vector2(-16f, 0f));
            MenuUI.Fit(sumStats, 12);
            var sets = MenuUI.Label(sum.transform, SetLine(pilot), 17, P.UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
            sets.supportRichText = true;
            MenuUI.Place(sets.rectTransform, new Vector2(0f, 0.02f), new Vector2(1f, 0.36f), new Vector2(16f, 0f), new Vector2(-16f, 0f));
            MenuUI.Fit(sets, 11);

            var items = new List<CoachItem>(CoachWardrobe.ForSlot(_coachSlot));
            items.Sort((a, b) => a.tier != b.tier ? a.tier.CompareTo(b.tier) : a.price.CompareTo(b.price));
            foreach (var it in items) BuildCoachCard(pilot, it);

            var hint = MenuUI.Label(_coachContent, "Bonuses apply to every robot this pilot fights with. Complete a 3-piece set for its set bonus. Crew-colour items take your IDENTITY crew colour.",
                16, P.UiTextDim, TextAnchor.MiddleLeft);
            MenuUI.Size(hint, 44f);
            MenuUI.Fit(hint, 11);
        }

        private void BuildCoachCard(PilotProfile pilot, CoachItem it)
        {
            bool owned = CoachWardrobe.Owns(pilot, it);
            bool worn = CoachWardrobe.Wears(pilot, it);
            bool trying = _coachTryOn == it;
            bool canBuy = CoachWardrobe.CanBuy(pilot, it, out string why);
            Color tier = P.WardrobeTier((int)it.tier);

            var card = MenuUI.Panel(_coachContent, "Item_" + it.id, P.WithAlpha(P.Lerp(P.DarkIron, tier, it.tier == CoachTier.Standard ? 0.04f : 0.12f), 0.96f));
            MenuUI.Size(card, 128f);
            if (trying || worn)
            {
                var ring = MenuUI.Panel(card.transform, "Outline", P.WithAlpha(trying ? P.UiAccent : tier, trying ? 0.9f : 0.55f));
                MenuUI.Fill(ring.rectTransform);
                var inner = MenuUI.Panel(ring.transform, "Inner", P.WithAlpha(P.Lerp(P.DarkIron, tier, 0.1f), 1f));
                MenuUI.Place(inner.rectTransform, Vector2.zero, Vector2.one, new Vector2(2f, 2f), new Vector2(-2f, -2f));
            }
            // clicking the card body previews the item on the 3D coach
            var hit = card.gameObject.AddComponent<Button>();
            hit.transition = Selectable.Transition.None;
            hit.onClick.AddListener(() => TryOnCoachItem(pilot, it));

            var bar = MenuUI.Panel(card.transform, "TierBar", tier);
            MenuUI.Place(bar.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(8f, 0f));

            string badge = CoachWardrobe.TierNames[(int)it.tier] + (string.IsNullOrEmpty(it.set) ? "" : "  //  SET: " + it.set) + (it.dyeMain ? "  //  CREW COLOUR" : "");
            var tierLbl = MenuUI.Label(card.transform, badge, 15, tier, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(tierLbl.rectTransform, new Vector2(0f, 0.76f), new Vector2(0.66f, 1f), new Vector2(22f, 0f), new Vector2(0f, -4f));
            MenuUI.Fit(tierLbl, 10);

            var name = MenuUI.Label(card.transform, it.name, 25, P.UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(name.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.66f, 0.78f), new Vector2(22f, 0f), Vector2.zero);
            MenuUI.Fit(name, 13);

            var blurb = MenuUI.Label(card.transform, it.blurb, 15, P.UiTextDim, TextAnchor.MiddleLeft);
            MenuUI.Place(blurb.rectTransform, new Vector2(0f, 0.28f), new Vector2(0.66f, 0.5f), new Vector2(22f, 0f), Vector2.zero);
            MenuUI.Fit(blurb, 10);

            var stats = MenuUI.Label(card.transform, it.stats.Describe("  "), 18, it.stats.Total > 0.01f ? P.UiStatusGood : P.UiTextDim, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(stats.rectTransform, new Vector2(0f, 0.04f), new Vector2(0.66f, 0.28f), new Vector2(22f, 0f), Vector2.zero);
            MenuUI.Fit(stats, 10);

            // right column: price / level, then the action
            string price = owned ? (it.price == 0 ? "STARTER" : "OWNED") : $"{it.price:N0} SCRAP";
            Color priceCol = owned ? P.UiTextDim : pilot.scrap >= it.price ? P.ScrapGold : P.UiStatusBad;
            var priceLbl = MenuUI.Label(card.transform, price, 20, priceCol, TextAnchor.MiddleRight, FontStyle.Bold);
            MenuUI.Place(priceLbl.rectTransform, new Vector2(0.66f, 0.7f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-14f, -4f));
            MenuUI.Fit(priceLbl, 11);
            if (!owned && it.level > 1)
            {
                var lv = MenuUI.Label(card.transform, $"REQ PILOT LV {it.level}", 15, pilot.Level >= it.level ? P.UiTextDim : P.UiStatusBad, TextAnchor.MiddleRight, FontStyle.Bold);
                MenuUI.Place(lv.rectTransform, new Vector2(0.66f, 0.5f), new Vector2(1f, 0.72f), Vector2.zero, new Vector2(-14f, 0f));
                MenuUI.Fit(lv, 10);
            }

            var btnRow = MenuUI.NewRect(card.transform, "Actions");
            MenuUI.Place(btnRow, new Vector2(0.66f, 0.08f), new Vector2(1f, 0.48f), new Vector2(6f, 0f), new Vector2(-12f, 0f));
            var bh = MenuUI.HStack(btnRow.gameObject, 6f, 0); bh.childForceExpandWidth = true;
            if (!worn)
            {
                var tryBtn = MenuUI.CreateButton(btnRow, trying ? "TAKE OFF" : "TRY ON", 16, trying ? P.UiSelect : P.UiButton, P.UiSelect, P.UiText, () => TryOnCoachItem(pilot, it));
                MenuUI.Size(tryBtn, 44f, 80f, 1f);
            }
            if (worn)
            {
                var eq = MenuUI.CreateButton(btnRow, "EQUIPPED", 16, P.WithAlpha(tier, 0.45f), P.WithAlpha(tier, 0.45f), P.UiText, null);
                eq.interactable = false;
                MenuUI.Size(eq, 44f, 120f, 1f);
            }
            else if (owned)
            {
                var eq = MenuUI.CreateButton(btnRow, "EQUIP", 17, P.UiSelect, P.UiAccent, P.UiText, () => EquipCoachItem(pilot, it));
                MenuUI.Size(eq, 44f, 90f, 1f);
            }
            else
            {
                var buy = MenuUI.CreateButton(btnRow, canBuy ? "BUY" : why, 16, canBuy ? P.Lerp(P.UiButton, tier, 0.55f) : P.UiButton, tier, P.UiText, () => BuyCoachItem(pilot, it));
                buy.interactable = canBuy;
                MenuUI.Size(buy, 44f, 90f, 1f);
            }
        }

        private static string Delta(CoachStats a, CoachStats b)
        {
            var parts = new List<string>();
            void D(float x, float y, string n) { float d = y - x; if (Mathf.Abs(d) > 0.01f) parts.Add((d > 0 ? "+" : "") + d.ToString("0") + "% " + n); }
            D(a.hull, b.hull, "HULL"); D(a.power, b.power, "POWER"); D(a.speed, b.speed, "SPEED"); D(a.stamina, b.stamina, "STAMINA");
            D(a.regen, b.regen, "REGEN"); D(a.poise, b.poise, "POISE"); D(a.limbs, b.limbs, "LIMBS"); D(a.guard, b.guard, "GUARD");
            return string.Join("  ", parts);
        }

        private string SetLine(PilotProfile pilot)
        {
            var parts = new List<string>();
            foreach (var set in new[] { CoachWardrobe.SetChampion, CoachWardrobe.SetNeon, CoachWardrobe.SetFoundry })
            {
                int n = CoachWardrobe.SetCount(pilot, set);
                if (_coachTryOn != null)
                {
                    var cur = CoachWardrobe.Worn(pilot, _coachTryOn.slot);
                    if (cur != null && cur.set == set) n--;
                    if (_coachTryOn.set == set) n++;
                }
                bool done = n >= CoachWardrobe.SetPieces;
                string col = ColorUtility.ToHtmlStringRGB(done ? P.RarityLegendary : n > 0 ? P.UiText : P.UiTextDim);
                parts.Add($"<color=#{col}>{set} {Mathf.Min(n, CoachWardrobe.SetPieces)}/{CoachWardrobe.SetPieces}{(done ? "  " + CoachWardrobe.SetBonus(set).Describe(" ") : "")}</color>");
            }
            return "SETS:  " + string.Join("   //   ", parts);
        }

        private void BuildCoachIdentity(PilotProfile pilot)
        {
            var nameLbl = MenuUI.Label(_coachContent, "COACH / PILOT NAME:", 19, P.UiTextDim, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Size(nameLbl, 30f);
            var nameField = BuildInputField(_coachContent, pilot.name);
            MenuUI.Size((RectTransform)nameField.transform, 54f);
            nameField.characterLimit = 16;
            nameField.onEndEdit.AddListener(v =>
            {
                if (!string.IsNullOrWhiteSpace(v)) { pilot.name = v.Trim().ToUpperInvariant(); ApplyCoachLookChange(pilot); }
            });

            var clanLbl = MenuUI.Label(_coachContent, "TEAM / CLAN TAG (SHOWN ABOVE COACH IN RING, MAX 6):", 19, P.UiTextDim, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Size(clanLbl, 30f);
            var clanField = BuildInputField(_coachContent, pilot.clan);
            MenuUI.Size((RectTransform)clanField.transform, 54f);
            clanField.characterLimit = 6;
            clanField.onEndEdit.AddListener(v => { pilot.clan = (v ?? "").Trim().ToUpperInvariant(); ApplyCoachLookChange(pilot); });

            var body = MenuUI.CreateCycler(_coachContent, "Body",
                () => { pilot.coachBody = pilot.coachBody == 1 ? 0 : 1; ApplyCoachLookChange(pilot); },
                () => { pilot.coachBody = pilot.coachBody == 1 ? 0 : 1; ApplyCoachLookChange(pilot); });
            body.Value.text = CoachWardrobe.BodyNames[pilot.coachBody == 1 ? 1 : 0];

            var styles = CoachWardrobe.HairStyleNames(pilot.coachBody == 1);
            int hs = CoachWardrobe.HairStyleCount;
            var hair = MenuUI.CreateCycler(_coachContent, "Hairstyle",
                () => { pilot.coachHairStyle = ((pilot.coachHairStyle - 1) % hs + hs) % hs; ApplyCoachLookChange(pilot); },
                () => { pilot.coachHairStyle = (pilot.coachHairStyle + 1) % hs; ApplyCoachLookChange(pilot); });
            hair.Value.text = styles[Mathf.Abs(pilot.coachHairStyle) % hs];

            int hc = P.CoachHairColors.Length + 1;   // 0 = match skin
            var hairCol = MenuUI.CreateCycler(_coachContent, "Hair colour",
                () => { pilot.coachHairColor = ((pilot.coachHairColor - 1) % hc + hc) % hc; ApplyCoachLookChange(pilot); },
                () => { pilot.coachHairColor = (pilot.coachHairColor + 1) % hc; ApplyCoachLookChange(pilot); });
            int hci = Mathf.Abs(pilot.coachHairColor) % hc;
            hairCol.Value.text = hci == 0 ? "NATURAL (MATCH SKIN)" : P.CoachHairColorNames[hci - 1];

            int skinCount = P.CoachSkins.Length;
            var skin = MenuUI.CreateCycler(_coachContent, "Skin / Frame",
                () => { pilot.coachSkin = ((pilot.coachSkin - 1) % skinCount + skinCount) % skinCount; ApplyCoachLookChange(pilot); },
                () => { pilot.coachSkin = (pilot.coachSkin + 1) % skinCount; ApplyCoachLookChange(pilot); });
            skin.Value.text = P.CoachSkinNames[Mathf.Abs(pilot.coachSkin) % skinCount];

            int suitCount = P.CoachSuits.Length;
            var suit = MenuUI.CreateCycler(_coachContent, "Crew colour",
                () => { pilot.coachSuit = ((pilot.coachSuit - 1) % suitCount + suitCount) % suitCount; ApplyCoachLookChange(pilot); },
                () => { pilot.coachSuit = (pilot.coachSuit + 1) % suitCount; ApplyCoachLookChange(pilot); });
            suit.Value.text = P.CoachSuitNames[Mathf.Abs(pilot.coachSuit) % suitCount];

            int accCount = P.CoachAccents.Length;
            var acc = MenuUI.CreateCycler(_coachContent, "Accent trim",
                () => { pilot.coachAccent = ((pilot.coachAccent - 1) % accCount + accCount) % accCount; ApplyCoachLookChange(pilot); },
                () => { pilot.coachAccent = (pilot.coachAccent + 1) % accCount; ApplyCoachLookChange(pilot); });
            acc.Value.text = P.CoachAccentNames[Mathf.Abs(pilot.coachAccent) % accCount];

            var dyeHint = MenuUI.Label(_coachContent, "Crew colour dyes the CREW CAP, CREW TEE, CORNER HOODIE, TRACK JACKET, TRACK PANTS and FIGHT SHORTS. Accent colours patches, logos and optics.",
                16, P.UiTextDim, TextAnchor.MiddleLeft);
            MenuUI.Size(dyeHint, 44f);
            MenuUI.Fit(dyeHint, 11);

            var switchPilot = MenuUI.CreateCycler(_coachContent, "Active pilot",
                () => SwitchCoachPilot(-1), () => SwitchCoachPilot(1));
            switchPilot.Value.text = $"{pilot.name} ({PilotStore.GaragePilotIndex + 1}/{PilotStore.Count})";

            if (PilotStore.Count < PilotStore.MaxPilots)
            {
                var newPilot = MenuUI.CreateButton(_coachContent, "+ CREATE NEW LV 0 PILOT", 21, P.CrimsonFront, P.OrangeJointCore, P.UiText, () =>
                {
                    PilotStore.Create();
                    PilotStore.GaragePilotIndex = PilotStore.Count - 1;
                    _loadout = PilotStore.GaragePilot.loadout.Clone();
                    _forgeCrucible.Clear();
                    _coachTryOn = null;
                    RebuildMech();
                    _hubEnvStages?.SyncCoachAppearance(PilotStore.GaragePilot, null);
                    RefreshAll();
                });
                MenuUI.Size(newPilot, 58f);
            }
        }

        private void SwitchCoachPilot(int dir)
        {
            PilotStore.GaragePilotIndex = (PilotStore.GaragePilotIndex + dir + PilotStore.Count) % PilotStore.Count;
            _loadout = PilotStore.GaragePilot.loadout.Clone();
            _forgeCrucible.Clear();
            _coachTryOn = null;
            RebuildMech();
            _hubEnvStages?.SyncCoachAppearance(PilotStore.GaragePilot, null);
            RefreshAll();
        }

        private void BuildCoachUpgrades(PilotProfile pilot)
        {
            int lv = pilot.Level;
            int xpNow = pilot.xp - PilotUpgrades.XpForLevel(lv);
            int xpNeed = PilotUpgrades.XpForLevel(lv + 1) - PilotUpgrades.XpForLevel(lv);
            var hdrR = MenuUI.Label(_coachContent, $"PILOT LV {lv} (XP {xpNow}/{xpNeed})  //  {pilot.wins}W - {pilot.matches - pilot.wins}L ({pilot.knockouts} KOs)  //  {pilot.scrap:N0} CR", 21, P.CyanEnergy, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Size(hdrR, 44f);
            MenuUI.Fit(hdrR, 14);

            for (int t = 0; t < PilotUpgrades.TrackCount; t++)
            {
                int track = t;
                int cur = pilot.UpgradeLevel(track);
                int cost = PilotUpgrades.NextTierCost(pilot, track);
                int needLv = PilotUpgrades.NextTierLevelNeeded(pilot, track);
                bool can = PilotUpgrades.CanUpgrade(pilot, track);

                var row = MenuUI.Panel(_coachContent, "Track_" + track, P.WithAlpha(P.DarkIron, 0.94f));
                MenuUI.Size(row, 86f);

                var tl = MenuUI.Label(row.transform, $"{PilotUpgrades.TrackNames[track]}  (TIER {cur}/{PilotUpgrades.MaxTier})", 21, P.UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
                MenuUI.Place(tl.rectTransform, new Vector2(0f, 0.52f), new Vector2(0.68f, 1f), new Vector2(16f, 0f), Vector2.zero);
                MenuUI.Fit(tl, 14);

                var sub = MenuUI.Label(row.transform, $"{PilotUpgrades.TrackPerTier[track]} PER TIER", 18, P.UiAccent, TextAnchor.MiddleLeft);
                MenuUI.Place(sub.rectTransform, new Vector2(0f, 0.06f), new Vector2(0.68f, 0.52f), new Vector2(16f, 0f), Vector2.zero);
                MenuUI.Fit(sub, 13);

                string bTxt = cur >= PilotUpgrades.MaxTier ? "MAXED" : (pilot.Level < needLv ? $"LV {needLv}" : $"BUY {cost} CR");
                var ub = MenuUI.CreateButton(row.transform, bTxt, 18, can ? P.OrangeJointCore : P.UiButton, P.RarityLegendary, P.UiText, () =>
                {
                    if (PilotUpgrades.Upgrade(pilot, track)) { RebuildMech(); RefreshAll(); }
                });
                ub.interactable = can;
                MenuUI.Place((RectTransform)ub.transform, new Vector2(0.70f, 0.14f), new Vector2(0.98f, 0.86f), Vector2.zero, Vector2.zero);
            }

            var chipHint = MenuUI.Label(_coachContent, "Looking for Illegal Black Market Chips? Visit BLK MKT -> ILLEGAL CHIPS outside in the back alley!", 18, P.ContrabandRed, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Size(chipHint, 46f);
            MenuUI.Fit(chipHint, 13);
        }
    }
}
