using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using IronFauna.Core;
using IronFauna.Pilots;

namespace IronFauna.Menu.Lobby
{
    /// <summary>
    /// Scrap wagers on the title-screen pit (owner 2026-11-29).
    ///  - Quick-wager bar: pick a robot, stake 25 / 50 / 100 / CUSTOM, PLACE WAGER. One wager per member per round;
    ///    CANCEL refunds it while bets are open.
    ///  - Odds are decimal (x1.85 = a 100 stake pays 185) and move with the bout: each robot's gear score (parts,
    ///    upgrades, chips, level) times its remaining hull, with a small house edge. A wager keeps the odds it was
    ///    placed at.
    ///  - Bets close for the last <see cref="LobbyPitDirector.LockSeconds"/> s of a round. A knockdown pays everyone who
    ///    backed the robot that scored it; a round that goes the distance refunds every wager. Wagers are refunded
    ///    when the host starts a fight (matchmaking), and each PC refunds its own open stake if the book it bet into
    ///    disappears (host left, kicked, promoted).
    ///  - Host-authoritative book: members send requests, the host answers, settles and broadcasts the book; each PC
    ///    moves SCRAP on its own P1 pilot.
    /// </summary>
    public sealed class LobbyBettingManager : MonoBehaviour
    {
        public static LobbyBettingManager Current { get; private set; }

        private static readonly int[] QuickStakes = { 25, 50, 100 };

        private sealed class Bet { public int memberId; public int pick; public int stake; public float odds; }

        private LobbyPitDirector _pit;
        private PartySession _party;
        private readonly Dictionary<int, Bet> _book = new Dictionary<int, Bet>();   // host: every open wager; member: copy from the host
        private float[] _odds = new float[0];
        private float _bookT;
        private string _lastBookKey = "";

        // this PC's wager
        private int _myStake, _myPick = -1;
        private float _myOdds;
        private int _myEpoch;
        private bool _awaitingReply;
        private int _selPick = -1, _selStake = 50;
        private string _line = "";

        // UI
        private GameObject _canvasGo, _panel;
        private Text _header, _phase, _balance, _status, _placeText;
        private readonly List<(Button b, Image stripe, Text label)> _pickButtons = new List<(Button, Image, Text)>();
        private readonly List<(Button b, int stake)> _stakeButtons = new List<(Button, int)>();
        private InputField _custom;
        private Button _place, _cancel;
        private bool _visible = true;

        public static LobbyBettingManager Create(LobbyPitDirector pit)
        {
            var go = new GameObject("LobbyBetting");
            go.transform.SetParent(pit.transform, false);
            var m = go.AddComponent<LobbyBettingManager>();
            m._pit = pit;
            return m;
        }

        public int StakeOf(int memberId) => _book.TryGetValue(memberId, out var b) ? b.stake : 0;
        public int PickOf(int memberId) => _book.TryGetValue(memberId, out var b) ? b.pick : -1;

        /// <summary>The wager bar shows only on screens where the pit is the backdrop (title, setups).</summary>
        public void SetVisible(bool on)
        {
            _visible = on;
            if (_canvasGo != null) _canvasGo.SetActive(on);
        }

        private void Start()
        {
            Current = this;
            _party = PartySession.Instance;
            _myEpoch = _party.BookEpoch;
            _party.PartyPacket += OnPartyPacket;
            _party.MemberRequest += OnMemberRequest;
            _party.MemberLeft += OnMemberLeft;
            _party.MatchStarting += OnMatchStarting;
            _pit.Knockdown += OnKnockdown;
            _pit.TimeUp += OnTimeUp;
            _pit.RoundSetup += OnRoundSetup;
            BuildUi();
            SetVisible(_visible);
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
            if (_party != null)
            {
                _party.PartyPacket -= OnPartyPacket;
                _party.MemberRequest -= OnMemberRequest;
                _party.MemberLeft -= OnMemberLeft;
                _party.MatchStarting -= OnMatchStarting;
            }
            if (_pit != null)
            {
                _pit.Knockdown -= OnKnockdown;
                _pit.TimeUp -= OnTimeUp;
                _pit.RoundSetup -= OnRoundSetup;
            }
            if (_canvasGo != null) Destroy(_canvasGo);
        }

        private static PilotProfile Wallet => PilotStore.ForSlot(0);
        private int LocalId => _party.LocalId;

        // ------------------------------------------------------------------ odds
        private void ComputeOdds()
        {
            int n = _pit.Fighters.Count;
            if (_odds.Length != n) _odds = new float[n];
            if (n < 2) return;
            float sum = 0f;
            var s = new float[n];
            for (int i = 0; i < n; i++)
            {
                var f = _pit.Fighters[i];
                float strength = Mathf.Max(0.05f, f.gear * (0.35f + 0.65f * f.hull01));
                s[i] = strength * strength * strength;
                sum += s[i];
            }
            for (int i = 0; i < n; i++)
            {
                float p = s[i] / Mathf.Max(1e-4f, sum);
                float o = Mathf.Clamp(0.92f / Mathf.Max(0.02f, p), 1.1f, 8f);
                _odds[i] = Mathf.Round(o * 20f) / 20f;
            }
        }

        public float OddsOf(int pick) => pick >= 0 && pick < _odds.Length ? _odds[pick] : 0f;

        // ------------------------------------------------------------------ placing
        private void Place()
        {
            if (_awaitingReply) return;
            if (!_pit.BetsOpen) { _line = "BETS ARE CLOSED - WAIT FOR THE NEXT ROUND"; return; }
            if (_myStake > 0) { _line = "YOU ALREADY HAVE A WAGER THIS ROUND (CANCEL IT TO CHANGE)"; return; }
            if (_selPick < 0 || _selPick >= _pit.Fighters.Count) { _line = "PICK A ROBOT FIRST"; return; }
            int stake = _selStake;
            var wallet = Wallet;
            if (wallet == null || stake <= 0) return;
            if (wallet.scrap < stake) { _line = $"NOT ENOUGH SCRAP (YOU HAVE {wallet.scrap})"; return; }

            if (_party.IsHost)
            {
                float odds = OddsOf(_selPick);
                Accept(LocalId, _selPick, stake, odds);
                Debit(stake, _selPick, odds);
                BroadcastBook(true);
            }
            else
            {
                _awaitingReply = true;
                int pick = _selPick, round = _pit.Round;
                _party.SendToHost(PartyMsg.UpBet, w => { w.Write(round); w.Write((sbyte)pick); w.Write(stake); });
                _line = "SENDING WAGER TO THE HOST...";
            }
        }

        private void CancelMine()
        {
            if (_myStake <= 0 || _awaitingReply) return;
            if (!_pit.BetsOpen) { _line = "BETS ARE LOCKED - IT RIDES"; return; }
            if (_party.IsHost)
            {
                _book.Remove(LocalId);
                Credit(_myStake, $"WAGER CANCELLED, {_myStake} SCRAP BACK", null);
                BroadcastBook(true);
            }
            else
            {
                _awaitingReply = true;
                _party.SendToHost(PartyMsg.UpCancelBet, null);
            }
        }

        private void Accept(int memberId, int pick, int stake, float odds)
        {
            _book[memberId] = new Bet { memberId = memberId, pick = pick, stake = stake, odds = odds };
        }

        private void Debit(int stake, int pick, float odds)
        {
            var w = Wallet;
            if (w == null) return;
            w.scrap = Mathf.Max(0, w.scrap - stake);
            PilotStore.Save();
            _myStake = stake;
            _myPick = pick;
            _myOdds = odds;
            _myEpoch = _party.BookEpoch;
            string who = pick >= 0 && pick < _pit.Fighters.Count ? _pit.Fighters[pick].name : "?";
            _line = $"{stake} SCRAP ON {who} @ x{odds:0.00}  (PAYS {Mathf.RoundToInt(stake * odds)})";
            UiSfx.Select();
        }

        /// <summary>Money back onto this PC's pilot (winnings or a refund); won: true / false records the bet, null for refunds.</summary>
        private void Credit(int amount, string line, bool? won)
        {
            var w = Wallet;
            if (w != null)
            {
                w.scrap += Mathf.Max(0, amount);
                if (won == true) w.betsWon++;
                else if (won == false) w.betsLost++;
                PilotStore.Save();
            }
            _myStake = 0;
            _myPick = -1;
            _line = line;
            if (_party != null) _party.Say(line);
        }

        // ------------------------------------------------------------------ host: requests & settlement
        private void OnMemberRequest(int memberId, byte sub, byte[] body)
        {
            if (!_party.IsHost) return;
            using (var r = new BinaryReader(new MemoryStream(body)))
            {
                try
                {
                    if (sub == PartyMsg.UpBet)
                    {
                        int round = r.ReadInt32();
                        int pick = r.ReadSByte();
                        int stake = r.ReadInt32();
                        string why = null;
                        if (round != _pit.Round || !_pit.BetsOpen) why = "BETS ARE CLOSED";
                        else if (_book.ContainsKey(memberId)) why = "YOU ALREADY HAVE A WAGER THIS ROUND";
                        else if (pick < 0 || pick >= _pit.Fighters.Count) why = "THAT ROBOT ISN'T IN THE RING";
                        else if (stake <= 0 || stake > 1000000) why = "BAD STAKE";
                        float odds = OddsOf(pick);
                        if (why == null) Accept(memberId, pick, stake, odds);
                        _party.SendToMember(memberId, PartyMsg.BetReply, w =>
                        {
                            w.Write(why == null);
                            w.Write(why ?? "");
                            w.Write((sbyte)pick);
                            w.Write(stake);
                            w.Write(odds);
                        });
                        if (why == null) BroadcastBook(true);
                    }
                    else if (sub == PartyMsg.UpCancelBet)
                    {
                        if (_book.TryGetValue(memberId, out var b) && _pit.BetsOpen)
                        {
                            _book.Remove(memberId);
                            int refund = b.stake;
                            _party.SendToMember(memberId, PartyMsg.Payout, w => { w.Write(refund); w.Write($"WAGER CANCELLED, {refund} SCRAP BACK"); w.Write((byte)0); });
                            BroadcastBook(true);
                        }
                        else _party.SendToMember(memberId, PartyMsg.BetReply, w => { w.Write(false); w.Write("BETS ARE LOCKED - IT RIDES"); w.Write((sbyte)-1); w.Write(0); w.Write(0f); });
                    }
                }
                catch (EndOfStreamException) { }
            }
        }

        private void OnKnockdown(int scorer, int victim, bool tko)
        {
            string sn = scorer >= 0 && scorer < _pit.Fighters.Count ? _pit.Fighters[scorer].name : "?";
            Settle(b => b.pick == scorer
                ? (Mathf.RoundToInt(b.stake * b.odds), $"{(tko ? "TKO" : "KNOCKDOWN")}! YOUR {b.stake} ON {sn} PAYS {Mathf.RoundToInt(b.stake * b.odds)} SCRAP", (byte)1)
                : (0, $"{sn} SCORED - YOUR {b.stake} SCRAP IS GONE", (byte)2));
        }

        private void OnTimeUp() => Settle(b => (b.stake, $"NO KNOCKDOWN - {b.stake} SCRAP REFUNDED", (byte)0));

        private void OnMatchStarting() => Settle(b => (b.stake, $"FIGHT STARTING - {b.stake} SCRAP REFUNDED", (byte)0));

        private void OnRoundSetup()
        {
            _selPick = -1;
            // anything still open from an interrupted round goes back
            if (_party.IsHost && _book.Count > 0) Settle(b => (b.stake, $"ROUND RESET - {b.stake} SCRAP REFUNDED", (byte)0));
            ComputeOdds();
            RefreshPickButtons();
        }

        private void OnMemberLeft(int memberId) { if (_book.Remove(memberId)) BroadcastBook(true); }

        /// <summary>Host: pays or refunds every open wager (amount, line, 1 won / 2 lost / 0 refund) and clears the book.</summary>
        private void Settle(System.Func<Bet, (int credit, string line, byte kind)> rule)
        {
            if (!_party.IsHost) return;
            foreach (var b in new List<Bet>(_book.Values))
            {
                var (credit, line, kind) = rule(b);
                if (b.memberId == LocalId) Credit(credit, line, kind == 1 ? true : kind == 2 ? false : (bool?)null);
                else _party.SendToMember(b.memberId, PartyMsg.Payout, w => { w.Write(credit); w.Write(line); w.Write(kind); });
            }
            _book.Clear();
            BroadcastBook(true);
        }

        private void BroadcastBook(bool force)
        {
            if (!_party.IsHost) return;
            string key = BookKey();
            if (!force && key == _lastBookKey) return;
            _lastBookKey = key;
            var odds = (float[])_odds.Clone();
            var bets = new List<Bet>(_book.Values);
            int round = _pit.Round;
            _party.SendToMembers(PartyMsg.Book, w =>
            {
                w.Write(round);
                w.Write((byte)odds.Length);
                foreach (float o in odds) w.Write(o);
                w.Write((byte)bets.Count);
                foreach (var b in bets) { w.Write(b.memberId); w.Write((sbyte)b.pick); w.Write(b.stake); w.Write(b.odds); }
            });
        }

        private string BookKey()
        {
            var sb = new System.Text.StringBuilder();
            foreach (float o in _odds) sb.Append(o.ToString("0.00")).Append(',');
            foreach (var b in _book.Values) sb.Append(b.memberId).Append('/').Append(b.pick).Append('/').Append(b.stake).Append(';');
            return sb.ToString();
        }

        // ------------------------------------------------------------------ member: replies & book
        private void OnPartyPacket(byte sub, byte[] body)
        {
            if (_party.IsHost) return;
            using (var r = new BinaryReader(new MemoryStream(body)))
            {
                try
                {
                    switch (sub)
                    {
                        case PartyMsg.Book:
                        {
                            r.ReadInt32();
                            int n = r.ReadByte();
                            _odds = new float[n];
                            for (int i = 0; i < n; i++) _odds[i] = r.ReadSingle();
                            int bets = r.ReadByte();
                            _book.Clear();
                            for (int i = 0; i < bets; i++)
                            {
                                var b = new Bet { memberId = r.ReadInt32(), pick = r.ReadSByte(), stake = r.ReadInt32(), odds = r.ReadSingle() };
                                _book[b.memberId] = b;
                            }
                            RefreshPickButtons();
                            break;
                        }
                        case PartyMsg.BetReply:
                        {
                            _awaitingReply = false;
                            bool ok = r.ReadBoolean();
                            string why = r.ReadString();
                            int pick = r.ReadSByte();
                            int stake = r.ReadInt32();
                            float odds = r.ReadSingle();
                            if (ok) Debit(stake, pick, odds);
                            else _line = why;
                            break;
                        }
                        case PartyMsg.Payout:
                        {
                            _awaitingReply = false;
                            int credit = r.ReadInt32();
                            string line = r.ReadString();
                            byte kind = r.ReadByte();
                            Credit(credit, line, kind == 1 ? true : kind == 2 ? false : (bool?)null);
                            if (kind == 1) UiSfx.Select();
                            break;
                        }
                    }
                }
                catch (EndOfStreamException) { }
            }
        }

        // ------------------------------------------------------------------ loop
        private void Update()
        {
            // the book this PC bet into is gone (left, kicked, new host): take the open stake back ourselves
            if (_party.BookEpoch != _myEpoch)
            {
                _myEpoch = _party.BookEpoch;
                _book.Clear();
                _awaitingReply = false;
                if (_myStake > 0) Credit(_myStake, $"SQUAD CHANGED - {_myStake} SCRAP REFUNDED", null);
            }
            if (_party.IsHost)
            {
                _bookT -= Time.unscaledDeltaTime;
                if (_bookT <= 0f)
                {
                    _bookT = 1f;
                    ComputeOdds();
                    BroadcastBook(false);
                }
            }
            if (_visible) RefreshUi();
        }

        // ------------------------------------------------------------------ UI
        private void BuildUi()
        {
            var canvas = MenuUI.CreateCanvas("PitWagerCanvas", 3);
            _canvasGo = canvas.gameObject;
            var panel = MenuUI.Panel(canvas.transform, "WagerBar", IronFaunaPalette.WithAlpha(IronFaunaPalette.UiPanel, 0.86f));
            _panel = panel.gameObject;
            var rt = panel.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-28f, 28f);
            rt.sizeDelta = new Vector2(760f, 300f);
            var edge = MenuUI.Panel(rt, "Edge", IronFaunaPalette.ScrapGold);
            MenuUI.Place(edge.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -4f), Vector2.zero);

            var coin = MenuUI.Panel(rt, "Coin", IronFaunaPalette.ScrapGold);
            coin.sprite = LobbyIcons.Get(LobbyIcons.Icon.Coin);
            coin.preserveAspect = true;
            MenuUI.Place(coin.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -50f), new Vector2(52f, -14f));
            _header = MenuUI.Label(rt, "PIT WAGERS", 26, IronFaunaPalette.UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(_header.rectTransform, new Vector2(0f, 1f), new Vector2(0.55f, 1f), new Vector2(60f, -52f), new Vector2(0f, -12f));
            MenuUI.Fit(_header, 12);
            _phase = MenuUI.Label(rt, "", 20, IronFaunaPalette.HazardYellow, TextAnchor.MiddleRight, FontStyle.Bold);
            _phase.supportRichText = false;
            MenuUI.Place(_phase.rectTransform, new Vector2(0.45f, 1f), new Vector2(1f, 1f), new Vector2(0f, -52f), new Vector2(-16f, -12f));
            MenuUI.Fit(_phase, 10);

            // robot picks
            var picks = MenuUI.NewRect(rt, "Picks");
            MenuUI.Place(picks, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -132f), new Vector2(-16f, -60f));
            var pl = MenuUI.HStack(picks.gameObject, 8f, 0);
            pl.childForceExpandWidth = true;
            for (int i = 0; i < PartySession.MaxMembers; i++)
            {
                int idx = i;
                var b = MenuUI.CreateButton(picks, "", 18, IronFaunaPalette.UiButton, IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, () => { _selPick = idx; RefreshPickButtons(); });
                MenuUI.Size(b, 72f, 120f, 1f);
                var label = b.GetComponentInChildren<Text>();
                label.supportRichText = false;
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                var stripe = MenuUI.Panel(b.transform, "Corner", IronFaunaPalette.CornerColor(i));
                MenuUI.Place(stripe.rectTransform, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 5f));
                stripe.raycastTarget = false;
                _pickButtons.Add((b, stripe, label));
            }

            // stakes
            var stakes = MenuUI.NewRect(rt, "Stakes");
            MenuUI.Place(stakes, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -192f), new Vector2(-16f, -142f));
            var sl = MenuUI.HStack(stakes.gameObject, 8f, 0);
            sl.childForceExpandWidth = false;
            foreach (int q in QuickStakes)
            {
                int stake = q;
                var b = MenuUI.CreateButton(stakes, q.ToString(), 21, IronFaunaPalette.UiButton, IronFaunaPalette.UiSelect, IronFaunaPalette.ScrapGold, () => { _selStake = stake; if (_custom != null) _custom.text = ""; });
                MenuUI.Size(b, 50f, 110f);
                _stakeButtons.Add((b, stake));
            }
            _custom = BuildField(stakes);
            MenuUI.Size(_custom, 50f, 190f, 1f);
            _custom.contentType = InputField.ContentType.IntegerNumber;
            _custom.characterLimit = 7;
            _custom.onValueChanged.AddListener(v => { if (int.TryParse(v, out int x) && x > 0) _selStake = x; });
            _balance = MenuUI.Label(stakes, "", 18, IronFaunaPalette.UiTextDim, TextAnchor.MiddleRight, FontStyle.Bold);
            _balance.supportRichText = false;
            MenuUI.Size(_balance, 50f, 160f, 1f);
            MenuUI.Fit(_balance, 9);

            // place / cancel
            var acts = MenuUI.NewRect(rt, "Actions");
            MenuUI.Place(acts, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -252f), new Vector2(-16f, -202f));
            var al = MenuUI.HStack(acts.gameObject, 8f, 0);
            al.childForceExpandWidth = false;
            _place = MenuUI.CreateButton(acts, "PLACE WAGER", 21, IronFaunaPalette.CrimsonFront, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.UiText, Place);
            MenuUI.Size(_place, 50f, 470f, 1f);
            _placeText = _place.GetComponentInChildren<Text>();
            _cancel = MenuUI.CreateButton(acts, "CANCEL", 19, IronFaunaPalette.UiButton, IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, CancelMine);
            MenuUI.Size(_cancel, 50f, 220f);

            _status = MenuUI.Label(rt, "", 17, IronFaunaPalette.UiAccent, TextAnchor.MiddleLeft, FontStyle.Bold);
            _status.supportRichText = false;
            MenuUI.Place(_status.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(16f, 8f), new Vector2(-16f, 42f));
            MenuUI.Fit(_status, 9, 0.98f);
        }

        private static InputField BuildField(Transform parent)
        {
            var rt = MenuUI.NewRect(parent, "CustomStake");
            var bg = rt.gameObject.AddComponent<Image>();
            bg.color = IronFaunaPalette.ShadowSlate;
            var field = rt.gameObject.AddComponent<InputField>();
            var text = MenuUI.Label(rt, "", 20, IronFaunaPalette.ScrapGold, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(text.rectTransform, Vector2.zero, Vector2.one, new Vector2(12f, 2f), new Vector2(-12f, -2f));
            text.supportRichText = false;
            var ph = MenuUI.Label(rt, "CUSTOM", 18, IronFaunaPalette.UiTextDim, TextAnchor.MiddleLeft, FontStyle.Italic);
            MenuUI.Place(ph.rectTransform, Vector2.zero, Vector2.one, new Vector2(12f, 2f), new Vector2(-12f, -2f));
            field.textComponent = text;
            field.placeholder = ph;
            field.targetGraphic = bg;
            return field;
        }

        private void RefreshPickButtons()
        {
            int n = _pit.Fighters.Count;
            for (int i = 0; i < _pickButtons.Count; i++)
            {
                var (b, stripe, label) = _pickButtons[i];
                bool on = i < n;
                b.gameObject.SetActive(on);
                if (!on) continue;
                var f = _pit.Fighters[i];
                string nm = f.name.StartsWith("HOUSE: ") ? f.name.Substring(7) : f.name;
                float o = OddsOf(i);
                label.text = o > 0f ? $"{nm}\nx{o:0.00}" : nm;
                stripe.color = IronFaunaPalette.CornerColor(f.corner);
                var img = b.GetComponent<Image>();
                bool sel = i == _selPick || (_myStake > 0 && i == _myPick);
                img.color = sel ? IronFaunaPalette.Lerp(IronFaunaPalette.UiSelect, IronFaunaPalette.CornerColor(f.corner), 0.35f) : IronFaunaPalette.UiNeutral;
            }
        }

        private float _uiT;

        private void RefreshUi()
        {
            _uiT -= Time.unscaledDeltaTime;
            if (_uiT > 0f) return;
            _uiT = 0.2f;
            if (!_party.IsHost) { /* odds come from the host's book */ } else ComputeOdds();
            RefreshPickButtons();

            bool open = _pit.BetsOpen;
            var ph = _pit.CurrentPhase;
            float left = _pit.TimeLeft;
            _header.text = _pit.Round > 0 ? $"PIT WAGERS  //  ROUND {_pit.Round}" : "PIT WAGERS";
            if (_pit.Fighters.Count < 2) _phase.text = _party.IsMember && _party.HostInMatch ? "HOST IS IN A FIGHT" : "WAITING FOR THE BELL";
            else if (ph == LobbyPitDirector.Phase.Fight)
                _phase.text = open ? $"BETS OPEN  {Mathf.CeilToInt(left - LobbyPitDirector.LockSeconds)}s" : $"LOCKED  //  {Mathf.CeilToInt(left)}s LEFT";
            else if (ph == LobbyPitDirector.Phase.Result) _phase.text = "SETTLING";
            else _phase.text = "BETS OPEN";
            _phase.color = open ? IronFaunaPalette.PartyReady : IronFaunaPalette.HazardYellow;

            var wallet = Wallet;
            int scrap = wallet != null ? wallet.scrap : 0;
            _balance.text = $"YOU: {scrap:N0} SCRAP";
            foreach (var (b, stake) in _stakeButtons)
            {
                b.GetComponent<Image>().color = stake == _selStake && string.IsNullOrEmpty(_custom.text) ? IronFaunaPalette.Lerp(IronFaunaPalette.UiSelect, IronFaunaPalette.ScrapGold, 0.25f) : IronFaunaPalette.UiNeutral;
                b.interactable = stake <= scrap;
            }

            bool can = open && _myStake <= 0 && !_awaitingReply && _selPick >= 0 && _selPick < _pit.Fighters.Count && _selStake > 0 && _selStake <= scrap;
            _place.interactable = can;
            if (_myStake > 0)
            {
                string who = _myPick >= 0 && _myPick < _pit.Fighters.Count ? _pit.Fighters[_myPick].name : "?";
                if (who.StartsWith("HOUSE: ")) who = who.Substring(7);
                _placeText.text = $"{_myStake} ON {who}  ->  PAYS {Mathf.RoundToInt(_myStake * _myOdds)}";
            }
            else if (_selPick >= 0 && _selPick < _pit.Fighters.Count)
                _placeText.text = $"PLACE {_selStake}  ->  PAYS {Mathf.RoundToInt(_selStake * OddsOf(_selPick))}";
            else _placeText.text = "PICK A ROBOT";
            _cancel.interactable = _myStake > 0 && open && !_awaitingReply;

            string status = _line;
            if (string.IsNullOrEmpty(status)) status = _pit.LastResult;
            if (string.IsNullOrEmpty(status)) status = "BACK A ROBOT: A KNOCKDOWN PAYS OUT, A DRAW REFUNDS. BETS LOCK FOR THE LAST 15 S.";
            _status.text = status;
        }
    }
}
