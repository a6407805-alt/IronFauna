using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using IronFauna.Brawl;
using IronFauna.Clamshell;
using IronFauna.Pilots;

namespace IronFauna.Menu.Lobby
{
    /// <summary>One seat in the title-screen squad (up to 4).</summary>
    public sealed class PartyMember
    {
        public int id;                 // 0 = the host's PC, otherwise the host's RemotePlayer id
        public string name = "PILOT";
        public string clan = "";
        public string weight = "MEDIUM";
        public int level = 1;
        public bool isHost;
        public bool ready;
        public int coachSuit;
        public int coachSkin;
        public float gear = 1f;
        public bool local;             // this PC
        public PilotProfile pilot;     // host only: the full pilot (robot, upgrades) for the sparring pit
    }

    /// <summary>Sub-types of <see cref="MechBrawlNet.PParty"/> (host to members) and <see cref="MechBrawlNet.PPartyUp"/> (member to host).</summary>
    public static class PartyMsg
    {
        public const byte Roster = 1, PitSetup = 2, PitSnap = 3, PitHit = 4, PitEvent = 5, Book = 6, Payout = 7,
            Kicked = 8, MatchStart = 9, BackToTitle = 10, Migrate = 11, PromoteYou = 12, BetReply = 13,
            TradeSync = 14, TradeDeliver = 15, TradePaid = 16, TradeError = 17;
        public const byte UpBet = 1, UpCancelBet = 2, UpNewRoom = 3, UpPitSync = 4,
            UpTradeList = 5, UpTradeCancel = 6, UpTradeBuy = 7;
    }

    /// <summary>
    /// The persistent squad behind the title-screen party hub (owner 2026-11-29: Call of Duty party widget / Halo fireteam).
    /// Lives on a DontDestroyOnLoad object, so the squad survives Esc-reloads of MainMenu and whole matches:
    ///  - Solo: just this PC's P1 pilot (the pit still runs with a house sparring bot).
    ///  - HOST PARTY opens a Unity Relay room (direct UDP fallback) through its own <see cref="MechBrawlNet"/>; friends
    ///    JOIN with the code. Host-authoritative: the host owns the roster, the sparring pit and the wager book.
    ///  - KICK drops a friend; PROMOTE hands the room over (the promoted friend opens a new room, everyone re-joins it).
    ///  - When the host starts a fight the live connection is lent to <see cref="MechBrawlMatch"/>
    ///    (<see cref="LendNet"/>), so the squad lands in the match's waiting lobby together, and is handed back when
    ///    the match ends (<see cref="ReturnNet"/>).
    /// </summary>
    public sealed class PartySession : MonoBehaviour
    {
        public const int MaxMembers = 4;

        private static PartySession _instance;

        /// <summary>The squad, created on first use.</summary>
        public static PartySession Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("IronFauna_Party");
                    DontDestroyOnLoad(go);
                    _instance = go.AddComponent<PartySession>();
                }
                return _instance;
            }
        }

        /// <summary>The squad if one exists (never creates it).</summary>
        public static PartySession Existing => _instance;

        public MechBrawlNet Net { get; private set; }
        public readonly List<PartyMember> Members = new List<PartyMember>();

        public bool Online => Net != null && Net.role != BrawlNetRole.Offline;
        public bool IsHost => !Online || Net.role == BrawlNetRole.Host;
        public bool IsMember => Online && Net.role == BrawlNetRole.Client;
        public bool Connected => Online && Net.Ready;
        public bool Failed => Online && Net.Failed;
        public string JoinCode => Online && Net.Ready ? Net.JoinCode : "";
        public bool IsDirectIp => Online && Net.IsDirectFallback;
        public int LocalId => IsMember ? Net.MyClientId : 0;
        /// <summary>Member side: the host is in a fight right now (the pit is empty until they come back).</summary>
        public bool HostInMatch { get; private set; }
        public bool LocalReady { get; private set; }
        /// <summary>Mic button on the hub. There is no voice chat yet: this mutes the squad's join / leave / ready pings.</summary>
        public bool SoundsMuted { get; set; }
        public bool NetLent { get; private set; }
        /// <summary>Changes whenever the wager book this PC bets into goes away (new host, left, kicked, promoted).</summary>
        public int BookEpoch { get; private set; }

        public string Status
        {
            get
            {
                if (!string.IsNullOrEmpty(_statusOverride) && Time.unscaledTime < _statusUntil) return _statusOverride;
                if (_nextNet != null) return "OPENING YOUR ROOM...";
                if (!Online) return "OFFLINE SQUAD  //  HOST A PARTY TO INVITE FRIENDS";
                if (Net.Failed) return Net.Status;
                if (IsHost) return Net.Ready ? (Net.IsDirectFallback ? $"HOSTING  //  DIRECT IP {Net.JoinCode}" : $"HOSTING  //  CODE {Net.JoinCode}") : Net.Status;
                if (!Net.Ready) return Net.Status;
                return HostInMatch ? "HOST IS IN A FIGHT  //  YOU JOIN WHEN THEY START THE NEXT ONE" : $"IN SQUAD  //  ROOM {Net.JoinCode}";
            }
        }

        /// <summary>Roster, connection or ready state changed.</summary>
        public event Action Changed;
        /// <summary>A short line for the hub's toast strip.</summary>
        public event Action<string> Toast;
        /// <summary>Member side: a host party packet (sub-type, body after the sub-type) for the pit or the wager book.</summary>
        public event Action<byte, byte[]> PartyPacket;
        /// <summary>Host side: a member's request (member id, sub-type, body) for the wager book.</summary>
        public event Action<int, byte, byte[]> MemberRequest;
        /// <summary>Host side: a member left the squad (their seat and their open wager are gone).</summary>
        public event Action<int> MemberLeft;
        /// <summary>Host side: the host is starting a fight (open wagers are refunded).</summary>
        public event Action MatchStarting;
        /// <summary>Live online multiplayer Squad Trade listings changed.</summary>
        public event Action SquadTradeChanged;

        /// <summary>Live multiplayer trade listings active across this Squad room.</summary>
        public readonly List<BazaarListing> SquadTrades = new List<BazaarListing>();

        private MechBrawlNet _nextNet;          // promote: the room this PC is opening to take over
        private bool _nextAnnounced;
        private float _swapDeadline;
        private int _pendingPromoteId = -1;     // host: the friend we asked to take over
        private string _rejoinCode;             // host: after a promote, re-join the new room
        private float _rejoinAt;
        private bool _migrating;
        private string _statusOverride;
        private float _statusUntil;
        private bool _wasReady;
        private readonly List<(MechBrawlNet.RemotePlayer p, float at)> _pendingKicks = new List<(MechBrawlNet.RemotePlayer, float)>();

        private void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(gameObject); return; }
            _instance = this;
            DontDestroyOnLoad(gameObject);
            gameObject.AddComponent<PersistentPartyUI>().Bind(this);
            RebuildRoster();
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        // ------------------------------------------------------------------ actions (hub buttons)
        public void HostParty()
        {
            if (IsMember || NetLent) return;
            if (Online && Net.role == BrawlNetRole.Host && !Net.Failed) return;
            EnsureNet();
            Net.maxRemotePlayers = MaxMembers - 1;
            Net.StartNetwork(BrawlNetRole.Host, "");
            BookEpoch++;
            Say("OPENING A ROOM FOR YOUR SQUAD...");
            RebuildRoster();
        }

        public void JoinParty(string code)
        {
            code = (code ?? "").Trim();
            if (code.Length == 0) { Say("TYPE THE HOST'S JOIN CODE FIRST"); return; }
            if (NetLent) return;
            EnsureNet();
            Net.StartNetwork(BrawlNetRole.Client, code);
            LocalReady = false;
            HostInMatch = false;
            BookEpoch++;
            RebuildRoster();
        }

        public void LeaveParty(string why = null)
        {
            if (NetLent) return;
            RefundLocalUnsoldTrades();
            CancelPromote();
            if (Net != null)
            {
                Net.StopNetwork();
                Net.role = BrawlNetRole.Offline;
            }
            LocalReady = false;
            HostInMatch = false;
            _migrating = false;
            _rejoinAt = 0f;
            BookEpoch++;
            RebuildRoster();
            SquadTradeChanged?.Invoke();
            if (!string.IsNullOrEmpty(why)) Say(why, 6f);
        }

        public void ToggleReady()
        {
            if (!IsMember || !Connected) return;
            LocalReady = !LocalReady;
            Net.SendReady(LocalReady);
            Changed?.Invoke();
        }

        public void Kick(int memberId)
        {
            if (!IsHost || !Online) return;
            var p = Remote(memberId);
            if (p == null) return;
            // tell them first, then drop the connection a moment later so the message gets there
            Net.SendTo(p, MechBrawlNet.PParty, w => w.Write(PartyMsg.Kicked), true);
            string n = p.pilot != null ? p.pilot.name : "FRIEND";
            _pendingKicks.Add((p, Time.unscaledTime + 0.35f));
            Say($"{n} WAS KICKED");
        }

        /// <summary>Host: hands the room to a friend. They open a new room, then everyone (this PC too) re-joins it.</summary>
        public void Promote(int memberId)
        {
            if (!IsHost || !Connected || _pendingPromoteId >= 0) return;
            var p = Remote(memberId);
            if (p == null) return;
            _pendingPromoteId = p.id;
            Net.SendTo(p, MechBrawlNet.PParty, w => w.Write(PartyMsg.PromoteYou), true);
            Say($"HANDING THE SQUAD TO {(p.pilot != null ? p.pilot.name : "FRIEND")}...", 8f);
        }

        /// <summary>The garage / pilot screen saved: show the new robot, name or tag to the squad.</summary>
        public void NotifyLocalProfileChanged()
        {
            if (IsMember && Connected) Net.SendPilotUpdate();
            RebuildRoster();
        }

        /// <summary>Host: the host pressed START on a fight or tournament. Members follow into its waiting lobby.</summary>
        public void HostStartingMatch()
        {
            if (!IsHost) return;
            MatchStarting?.Invoke();
            if (Connected) Net.SendToAll(MechBrawlNet.PParty, w => w.Write(PartyMsg.MatchStart), true);
        }

        /// <summary>Host: a party message to every member.</summary>
        public void SendToMembers(byte sub, Action<BinaryWriter> write, bool reliable = true)
        {
            if (!IsHost || !Connected || Net.Players.Count == 0) return;
            Net.SendToAll(MechBrawlNet.PParty, w => { w.Write(sub); write?.Invoke(w); }, reliable);
        }

        /// <summary>Host: a party message to one member (by member id).</summary>
        public void SendToMember(int memberId, byte sub, Action<BinaryWriter> write, bool reliable = true)
        {
            if (!IsHost || !Connected) return;
            var p = Remote(memberId);
            if (p != null) Net.SendTo(p, MechBrawlNet.PParty, w => { w.Write(sub); write?.Invoke(w); }, reliable);
        }

        /// <summary>Member: a request to the host.</summary>
        public void SendToHost(byte sub, Action<BinaryWriter> write)
        {
            if (!IsMember || !Connected) return;
            Net.SendToHost(MechBrawlNet.PPartyUp, w => { w.Write(sub); write?.Invoke(w); }, true);
        }

        public bool HasRemoteMembers => IsHost && Connected && Net.Players.Count > 0;

        public PartyMember Member(int id)
        {
            foreach (var m in Members) if (m.id == id) return m;
            return null;
        }

        public void Say(string line, float seconds = 4f)
        {
            _statusOverride = line;
            _statusUntil = Time.unscaledTime + seconds;
            Toast?.Invoke(line);
            Changed?.Invoke();
        }

        // ------------------------------------------------------------------ the match borrows the connection
        /// <summary>
        /// Called by <see cref="MechBrawlMatch"/> while it sets up: an online squad lends its connection (already in the
        /// right role) instead of the match opening a second room. Returns null when there is no online squad.
        /// </summary>
        public static MechBrawlNet LendNet(BrawlMatchConfig config)
        {
            var s = _instance;
            if (s == null || !s.Connected || s.NetLent || config == null) return null;
            BrawlNetRole want = s.IsHost ? BrawlNetRole.Host : BrawlNetRole.Client;
            if (config.netRole != want) return null;
            s.NetLent = true;
            s.HostInMatch = s.IsHost;
            if (s.IsHost) s.BroadcastRoster();
            return s.Net;
        }

        /// <summary>The match ended (scene reload): take the connection back and hook the squad up to it again.</summary>
        public static void ReturnNet(MechBrawlNet net)
        {
            var s = _instance;
            if (s == null || net == null || net != s.Net) return;
            s.NetLent = false;
            s.Hook(net);
            s.HostInMatch = false;
            if (s.IsMember && !s.Connected) { s.LeaveParty("THE HOST LEFT - SQUAD CLOSED"); return; }
            if (s.IsHost && s.Connected)
            {
                s.Net.SendToAll(MechBrawlNet.PParty, w => w.Write(PartyMsg.BackToTitle), true);
                s.RebuildRoster();
            }
            else s.Changed?.Invoke();
        }

        // ------------------------------------------------------------------ pump
        private void Update()
        {
            float now = Time.unscaledTime;
            for (int i = _pendingKicks.Count - 1; i >= 0; i--)
            {
                if (now < _pendingKicks[i].at) continue;
                var kp = _pendingKicks[i].p;
                _pendingKicks.RemoveAt(i);
                if (Net != null && Net.Players.Contains(kp)) Net.Kick(kp);
            }

            // promote, new host side: announce the new room once it is open, then drop the old connection
            if (_nextNet != null)
            {
                if (_nextNet.Failed)
                {
                    CancelPromote();
                    Say("COULDN'T OPEN A NEW ROOM - THE OLD HOST KEEPS THE SQUAD", 6f);
                }
                else if (_nextNet.Ready && !_nextAnnounced)
                {
                    _nextAnnounced = true;
                    _swapDeadline = now + 6f;
                    string code = _nextNet.JoinCode;
                    Net.SendToHost(MechBrawlNet.PPartyUp, w => { w.Write(PartyMsg.UpNewRoom); w.Write(code); }, true);
                }
                else if (_nextAnnounced && now > _swapDeadline) SwapToNextNet();
            }

            // promote, old host side: re-join the new room a moment after telling everyone where it is
            if (_rejoinAt > 0f && now >= _rejoinAt)
            {
                _rejoinAt = 0f;
                _pendingPromoteId = -1;
                _migrating = true;
                Net.StartNetwork(BrawlNetRole.Client, _rejoinCode);
                LocalReady = false;
                BookEpoch++;
                RebuildRoster();
            }

            if (Online && Net.Ready != _wasReady)
            {
                _wasReady = Net.Ready;
                if (Net.Ready) { _migrating = false; RebuildRoster(); }
                Changed?.Invoke();
            }
        }

        // ------------------------------------------------------------------ net plumbing
        private void EnsureNet()
        {
            if (Net != null) return;
            Net = gameObject.AddComponent<MechBrawlNet>();
            Hook(Net);
        }

        private void Hook(MechBrawlNet net)
        {
            if (net == null) return;
            net.ClearSubscribers();
            net.RoomReady += () => { RebuildRoster(); Ping(true); };
            net.PlayerJoined += p =>
            {
                if (net != Net) return;
                RebuildRoster();
                BroadcastSquadTrades(p);
                Say($"{NameOf(p)} JOINED THE SQUAD");
                Ping(true);
                // the host is mid-fight: pull the new friend straight into it (the match rebuilds the round for them)
                if (NetLent && MechBrawlMatch.Running) Net.SendTo(p, MechBrawlNet.PParty, w => w.Write(PartyMsg.MatchStart), true);
            };
            net.PlayerLeft += p =>
            {
                if (net != Net) return;
                MemberLeft?.Invoke(p.id);
                if (IsHost && SquadTrades.RemoveAll(t => t != null && t.sellerMemberId == p.id) > 0)
                    BroadcastSquadTrades();
                if (p.id == _pendingPromoteId) _pendingPromoteId = -1;
                RebuildRoster();
                Say($"{NameOf(p)} LEFT THE SQUAD");
                Ping(false);
            };
            net.PlayerUpdated += p => { if (net == Net) RebuildRoster(); };
            net.PlayerReadyChanged += p =>
            {
                if (net != Net) return;
                RebuildRoster();
                Ping(p.isReady);
            };
            net.HostPacket += (type, body) => { if (net == Net) OnHostPacket(type, body); };
            net.ClientPacket += (p, type, body) => { if (net == Net || net == _nextNet) OnClientPacket(net, p, type, body); };
            net.Disconnected += () =>
            {
                if (net != Net) return;
                if (_nextNet != null && _nextAnnounced) { SwapToNextNet(); return; }
                if (_migrating) return;
                LeaveParty("THE HOST LEFT - SQUAD CLOSED");
            };
        }

        private static string NameOf(MechBrawlNet.RemotePlayer p) => p != null && p.pilot != null ? p.pilot.name : "FRIEND";

        private MechBrawlNet.RemotePlayer Remote(int id)
        {
            if (Net == null) return null;
            foreach (var p in Net.Players) if (p.id == id) return p;
            return null;
        }

        private void Ping(bool up)
        {
            if (SoundsMuted || MechBrawlMatch.Running) return;
            if (up) UiSfx.Select(); else UiSfx.Back();
        }

        private void OnHostPacket(byte type, byte[] body)
        {
            if (type != MechBrawlNet.PParty || body == null || body.Length == 0) return;
            byte sub = body[0];
            byte[] rest = new byte[body.Length - 1];
            Array.Copy(body, 1, rest, 0, rest.Length);
            try
            {
                switch (sub)
                {
                    case PartyMsg.Roster:
                        using (var r = new BinaryReader(new MemoryStream(rest))) ReadRoster(r);
                        break;
                    case PartyMsg.Kicked:
                        LeaveParty("YOU WERE KICKED FROM THE SQUAD");
                        break;
                    case PartyMsg.MatchStart:
                        if (!MechBrawlMatch.Running)
                        {
                            var root = FindAnyObjectByType<IronFaunaMenuRoot>(FindObjectsInactive.Include);
                            if (root != null) root.JoinPartyMatch();
                        }
                        break;
                    case PartyMsg.BackToTitle:
                        HostInMatch = false;
                        if (MechBrawlMatch.Running) MechBrawlMatch.ExitRunningMatch();
                        Changed?.Invoke();
                        break;
                    case PartyMsg.Migrate:
                        using (var r = new BinaryReader(new MemoryStream(rest)))
                        {
                            string code = r.ReadString();
                            string who = r.ReadString();
                            _migrating = true;
                            BookEpoch++;
                            LocalReady = false;
                            Net.StartNetwork(BrawlNetRole.Client, code);
                            Say($"{who} IS THE NEW HOST - REJOINING...", 6f);
                        }
                        break;
                    case PartyMsg.PromoteYou:
                        BeginPromotedHost();
                        break;
                    case PartyMsg.TradeSync:
                    case PartyMsg.TradeDeliver:
                    case PartyMsg.TradePaid:
                    case PartyMsg.TradeError:
                        HandleHostTradePacket(sub, rest);
                        break;
                    default:
                        PartyPacket?.Invoke(sub, rest);
                        break;
                }
            }
            catch (EndOfStreamException)
            {
                Debug.LogWarning($"[IronFauna Party] Short party packet ({sub}) ignored");
            }
        }

        private void OnClientPacket(MechBrawlNet net, MechBrawlNet.RemotePlayer p, byte type, byte[] body)
        {
            if (type != MechBrawlNet.PPartyUp || body == null || body.Length == 0) return;
            byte sub = body[0];
            byte[] rest = new byte[body.Length - 1];
            Array.Copy(body, 1, rest, 0, rest.Length);
            if (sub == PartyMsg.UpNewRoom)
            {
                if (net != Net || p.id != _pendingPromoteId) return;
                string code;
                using (var r = new BinaryReader(new MemoryStream(rest))) code = r.ReadString();
                string who = NameOf(p);
                foreach (var other in Net.Players)
                {
                    if (other == p) continue;
                    Net.SendTo(other, MechBrawlNet.PParty, w => { w.Write(PartyMsg.Migrate); w.Write(code); w.Write(who); }, true);
                }
                _rejoinCode = code;
                _rejoinAt = Time.unscaledTime + 0.5f;
                Say($"{who} IS THE NEW HOST - REJOINING...", 6f);
                return;
            }
            if (net == Net && (sub == PartyMsg.UpTradeList || sub == PartyMsg.UpTradeCancel || sub == PartyMsg.UpTradeBuy))
            {
                HandleClientTradeRequest(p, sub, rest);
                return;
            }
            if (net == Net) MemberRequest?.Invoke(p.id, sub, rest);
        }

        // promote, new host side
        private void BeginPromotedHost()
        {
            if (_nextNet != null) return;
            _nextNet = gameObject.AddComponent<MechBrawlNet>();
            _nextNet.maxRemotePlayers = MaxMembers - 1;
            Hook(_nextNet);
            _nextAnnounced = false;
            _nextNet.StartNetwork(BrawlNetRole.Host, "");
            Say("YOU WERE PROMOTED - OPENING YOUR ROOM...", 8f);
        }

        private void SwapToNextNet()
        {
            if (_nextNet == null) return;
            var old = Net;
            Net = _nextNet;
            _nextNet = null;
            _nextAnnounced = false;
            if (old != null)
            {
                old.ClearSubscribers();
                old.StopNetwork();
                Destroy(old);
            }
            LocalReady = false;
            BookEpoch++;
            Say("YOU ARE THE SQUAD HOST NOW");
            RebuildRoster();
        }

        private void CancelPromote()
        {
            if (_nextNet != null)
            {
                _nextNet.ClearSubscribers();
                _nextNet.StopNetwork();
                Destroy(_nextNet);
                _nextNet = null;
            }
            _nextAnnounced = false;
            _pendingPromoteId = -1;
        }

        // ------------------------------------------------------------------ roster
        /// <summary>Host / solo: the squad is this PC's P1 pilot plus every connected friend.</summary>
        public void RebuildRoster()
        {
            if (IsMember)
            {
                // members keep the host's roster; before the first one arrives, show just ourselves
                if (Members.Count == 0 || !Connected)
                {
                    Members.Clear();
                    var me = FromPilot(-1, PilotStore.ForSlot(0), false, LocalReady, true);
                    Members.Add(me);
                }
                foreach (var m in Members) if (m.local) m.ready = LocalReady;
                Changed?.Invoke();
                return;
            }
            Members.Clear();
            Members.Add(FromPilot(0, PilotStore.ForSlot(0), true, true, true));
            if (Online && Net.role == BrawlNetRole.Host)
                foreach (var p in Net.Players) Members.Add(FromPilot(p.id, p.pilot, false, p.isReady, false));
            BroadcastRoster();
            Changed?.Invoke();
        }

        private void BroadcastRoster()
        {
            if (!IsHost || !Connected || Net.Players.Count == 0) return;
            bool inMatch = MechBrawlMatch.Running;
            string code = Net.JoinCode ?? "";
            var list = new List<PartyMember>(Members);
            Net.SendToAll(MechBrawlNet.PParty, w =>
            {
                w.Write(PartyMsg.Roster);
                w.Write(inMatch);
                w.Write(code);
                w.Write((byte)list.Count);
                foreach (var m in list)
                {
                    w.Write(m.id);
                    w.Write(m.name ?? "");
                    w.Write(m.clan ?? "");
                    w.Write(m.weight ?? "");
                    w.Write((byte)Mathf.Clamp(m.level, 0, 255));
                    w.Write(m.isHost);
                    w.Write(m.ready);
                    w.Write((byte)m.coachSuit);
                    w.Write((byte)m.coachSkin);
                    w.Write(m.gear);
                }
            }, true);
        }

        private void ReadRoster(BinaryReader r)
        {
            HostInMatch = r.ReadBoolean();
            r.ReadString();   // room code (we already know it)
            int n = r.ReadByte();
            Members.Clear();
            int myId = Net != null ? Net.MyClientId : -1;
            for (int i = 0; i < n; i++)
            {
                var m = new PartyMember
                {
                    id = r.ReadInt32(),
                    name = r.ReadString(),
                    clan = r.ReadString(),
                    weight = r.ReadString(),
                    level = r.ReadByte(),
                    isHost = r.ReadBoolean(),
                    ready = r.ReadBoolean(),
                    coachSuit = r.ReadByte(),
                    coachSkin = r.ReadByte(),
                    gear = r.ReadSingle(),
                };
                m.local = m.id == myId;
                if (m.local) m.ready = LocalReady;
                Members.Add(m);
            }
            Changed?.Invoke();
        }

        private static PartyMember FromPilot(int id, PilotProfile p, bool host, bool ready, bool local)
        {
            if (p == null) p = new PilotProfile { name = "FRIEND" };
            if (p.loadout == null) p.loadout = MechLoadout.Default();
            return new PartyMember
            {
                id = id,
                name = string.IsNullOrWhiteSpace(p.name) ? "PILOT" : p.name.Trim().ToUpperInvariant(),
                clan = p.ClanTag,
                weight = p.loadout.ComputeCombatModifiers().weightLabel,
                level = p.Level,
                isHost = host,
                ready = ready,
                coachSuit = p.coachSuit,
                coachSkin = p.coachSkin,
                gear = GearScore(p),
                local = local,
                pilot = p,
            };
        }

        private static float _defaultStatAvg = -1f;

        /// <summary>
        /// How strong a pilot's robot is on paper (1 = the default build, no upgrades): average part stats against the
        /// default robot, times the pilot's upgrade tiers, active chips and level. Drives the pit's AI skill and odds.
        /// </summary>
        public static float GearScore(PilotProfile p)
        {
            if (p == null || p.loadout == null) return 1f;
            if (_defaultStatAvg <= 0f)
            {
                var d = MechLoadout.Default().ComputeStats();
                _defaultStatAvg = Mathf.Max(1f, (d.armor + d.speed + d.firepower + d.cooling) * 0.25f);
            }
            var s = p.loadout.ComputeStats();
            float avg = (s.armor + s.speed + s.firepower + s.cooling) * 0.25f;
            float score = Mathf.Clamp(avg / _defaultStatAvg, 0.6f, 1.8f);
            p.EnsureSize();
            int tiers = 0;
            for (int t = 0; t < PilotUpgrades.TrackCount; t++) tiers += p.UpgradeLevel(t);
            int chips = 0;
            if (p.chips != null) foreach (var c in p.chips) if (p.IsChipActive(c)) chips++;
            score *= 1f + 0.025f * tiers + 0.04f * chips + 0.01f * Mathf.Max(0, p.Level - 1);
            return score;
        }

        // ------------------------------------------------------------------ multiplayer squad trade
        public bool ListPartInSquadTrade(PilotProfile seller, PartInstance part, int askPrice)
        {
            if (seller == null || part == null || askPrice < 25 || !Online || !Connected) return false;
            seller.EnsureSize();
            if (!seller.partInventory.Remove(part)) return false;
            seller.UnequipIfMatches(part.uid);
            PilotStore.Save();

            string listingId = Guid.NewGuid().ToString("N").Substring(0, 10);
            string sName = string.IsNullOrWhiteSpace(seller.name) ? "PILOT" : seller.name.Trim().ToUpperInvariant();
            if (IsHost)
            {
                SquadTrades.Insert(0, new BazaarListing
                {
                    listingId = listingId,
                    sellerMemberId = 0,
                    sellerName = sName,
                    askScrap = askPrice,
                    part = part,
                });
                BroadcastSquadTrades();
                Say($"LISTED {part.DisplayTitle} FOR {askPrice} CR");
            }
            else
            {
                string partJson = JsonUtility.ToJson(part);
                SendToHost(PartyMsg.UpTradeList, w =>
                {
                    w.Write(listingId);
                    w.Write(sName);
                    w.Write(askPrice);
                    w.Write(partJson);
                });
                Say($"POSTING {part.DisplayTitle} TO SQUAD TRADE...");
            }
            SquadTradeChanged?.Invoke();
            return true;
        }

        public bool CancelSquadTrade(string listingId, PilotProfile localPilot)
        {
            if (string.IsNullOrEmpty(listingId) || !Online || !Connected) return false;
            if (IsHost)
            {
                int idx = SquadTrades.FindIndex(t => t != null && t.listingId == listingId && t.sellerMemberId == 0);
                if (idx < 0) return false;
                var item = SquadTrades[idx];
                SquadTrades.RemoveAt(idx);
                if (localPilot != null && item.part != null)
                {
                    localPilot.AddInventoryPart(item.part, equipImmediately: false);
                    PilotStore.Save();
                }
                BroadcastSquadTrades();
                Say("LISTING CANCELLED — PART RETURNED TO LOCKER");
                return true;
            }
            SendToHost(PartyMsg.UpTradeCancel, w => w.Write(listingId));
            return true;
        }

        public bool BuySquadTrade(string listingId, PilotProfile buyer)
        {
            if (string.IsNullOrEmpty(listingId) || buyer == null || !Online || !Connected) return false;
            var found = SquadTrades.Find(t => t != null && t.listingId == listingId);
            if (found == null || found.part == null) return false;
            if (found.sellerMemberId == LocalId) return CancelSquadTrade(listingId, buyer);

            int reqLv = ClamshellCatalog.RequiredLevel(found.part.rarity);
            if (buyer.Level < reqLv) { Say($"LOCKED — REQUIRES LEVEL {reqLv}"); return false; }
            if (buyer.scrap < found.askScrap) { Say($"NEED {found.askScrap} SCRAP"); return false; }

            if (IsHost)
            {
                buyer.EnsureSize();
                buyer.scrap -= found.askScrap;
                buyer.AddInventoryPart(found.part, equipImmediately: false);
                SquadTrades.Remove(found);
                PilotStore.Save();
                if (found.sellerMemberId > 0)
                {
                    string bName = buyer.name ?? "HOST";
                    string title = found.part.DisplayTitle;
                    int paid = found.askScrap;
                    SendToMember(found.sellerMemberId, PartyMsg.TradePaid, w =>
                    {
                        w.Write(paid);
                        w.Write(bName);
                        w.Write(title);
                    });
                }
                BroadcastSquadTrades();
                Say($"BOUGHT {found.part.DisplayTitle} FROM {found.sellerName}!");
                return true;
            }
            else
            {
                string bName = string.IsNullOrWhiteSpace(buyer.name) ? "PILOT" : buyer.name.Trim().ToUpperInvariant();
                SendToHost(PartyMsg.UpTradeBuy, w =>
                {
                    w.Write(listingId);
                    w.Write(bName);
                    w.Write(buyer.Level);
                    w.Write(buyer.scrap);
                });
                return true;
            }
        }

        private void RefundLocalUnsoldTrades()
        {
            var local = PilotStore.GaragePilot ?? PilotStore.ForSlot(0);
            int myId = LocalId;
            if (local != null)
            {
                bool returned = false;
                foreach (var t in SquadTrades)
                {
                    if (t != null && t.part != null && t.sellerMemberId == myId)
                    {
                        local.AddInventoryPart(t.part, equipImmediately: false);
                        returned = true;
                    }
                }
                if (returned) PilotStore.Save();
            }
            SquadTrades.Clear();
        }

        private void BroadcastSquadTrades(MechBrawlNet.RemotePlayer onlyTo = null)
        {
            if (!IsHost || !Connected) { SquadTradeChanged?.Invoke(); return; }
            var ledger = new BazaarLedger { listings = new List<BazaarListing>(SquadTrades) };
            string json = JsonUtility.ToJson(ledger);
            if (onlyTo != null)
                Net.SendTo(onlyTo, MechBrawlNet.PParty, w => { w.Write(PartyMsg.TradeSync); w.Write(json); }, true);
            else if (Net.Players.Count > 0)
                Net.SendToAll(MechBrawlNet.PParty, w => { w.Write(PartyMsg.TradeSync); w.Write(json); }, true);
            SquadTradeChanged?.Invoke();
        }

        private void HandleHostTradePacket(byte sub, byte[] rest)
        {
            using (var r = new BinaryReader(new MemoryStream(rest)))
            {
                switch (sub)
                {
                    case PartyMsg.TradeSync:
                        string json = r.ReadString();
                        SquadTrades.Clear();
                        if (!string.IsNullOrEmpty(json))
                        {
                            try
                            {
                                var ledger = JsonUtility.FromJson<BazaarLedger>(json);
                                if (ledger != null && ledger.listings != null) SquadTrades.AddRange(ledger.listings);
                            }
                            catch (ArgumentException) { }
                        }
                        SquadTradeChanged?.Invoke();
                        break;

                    case PartyMsg.TradeDeliver:
                        int cost = r.ReadInt32();
                        bool isRefund = r.ReadBoolean();
                        string partJson = r.ReadString();
                        var p = PilotStore.GaragePilot ?? PilotStore.ForSlot(0);
                        if (p != null && !string.IsNullOrEmpty(partJson))
                        {
                            try
                            {
                                var part = JsonUtility.FromJson<PartInstance>(partJson);
                                if (part != null)
                                {
                                    p.EnsureSize();
                                    if (!isRefund && cost > 0) p.scrap = Mathf.Max(0, p.scrap - cost);
                                    p.AddInventoryPart(part, equipImmediately: false);
                                    PilotStore.Save();
                                    Say(isRefund ? $"RETURNED: {part.DisplayTitle}" : $"TRADE COMPLETE: {part.DisplayTitle}!");
                                }
                            }
                            catch (ArgumentException) { }
                        }
                        SquadTradeChanged?.Invoke();
                        break;

                    case PartyMsg.TradePaid:
                        int paid = r.ReadInt32();
                        string buyerName = r.ReadString();
                        string itemTitle = r.ReadString();
                        var seller = PilotStore.GaragePilot ?? PilotStore.ForSlot(0);
                        if (seller != null && paid > 0)
                        {
                            seller.scrap += paid;
                            PilotStore.Save();
                            Say($"{buyerName} BOUGHT {itemTitle} (+{paid} CR)!", 5f);
                        }
                        SquadTradeChanged?.Invoke();
                        break;

                    case PartyMsg.TradeError:
                        Say(r.ReadString(), 4f);
                        break;
                }
            }
        }

        private void HandleClientTradeRequest(MechBrawlNet.RemotePlayer p, byte sub, byte[] rest)
        {
            if (!IsHost || p == null) return;
            using (var r = new BinaryReader(new MemoryStream(rest)))
            {
                switch (sub)
                {
                    case PartyMsg.UpTradeList:
                        string id = r.ReadString();
                        string sellerName = r.ReadString();
                        int ask = r.ReadInt32();
                        string pJson = r.ReadString();
                        PartInstance part = null;
                        try { part = JsonUtility.FromJson<PartInstance>(pJson); } catch (ArgumentException) { }
                        if (part != null && ask >= 25)
                        {
                            SquadTrades.Insert(0, new BazaarListing
                            {
                                listingId = id,
                                sellerMemberId = p.id,
                                sellerName = string.IsNullOrWhiteSpace(sellerName) ? NameOf(p) : sellerName,
                                askScrap = ask,
                                part = part,
                            });
                            BroadcastSquadTrades();
                            Say($"{sellerName} LISTED {part.DisplayTitle} ({ask} CR)");
                        }
                        break;

                    case PartyMsg.UpTradeCancel:
                        string cid = r.ReadString();
                        int idx = SquadTrades.FindIndex(t => t != null && t.listingId == cid && t.sellerMemberId == p.id);
                        if (idx >= 0)
                        {
                            var removed = SquadTrades[idx];
                            SquadTrades.RemoveAt(idx);
                            string retJson = JsonUtility.ToJson(removed.part);
                            Net.SendTo(p, MechBrawlNet.PParty, w =>
                            {
                                w.Write(PartyMsg.TradeDeliver);
                                w.Write(0);
                                w.Write(true);
                                w.Write(retJson);
                            }, true);
                            BroadcastSquadTrades();
                        }
                        break;

                    case PartyMsg.UpTradeBuy:
                        string bid = r.ReadString();
                        string bName = r.ReadString();
                        int bLevel = r.ReadInt32();
                        int bScrap = r.ReadInt32();
                        int bIdx = SquadTrades.FindIndex(t => t != null && t.listingId == bid);
                        if (bIdx < 0)
                        {
                            Net.SendTo(p, MechBrawlNet.PParty, w => { w.Write(PartyMsg.TradeError); w.Write("PART ALREADY SOLD"); }, true);
                            return;
                        }
                        var listing = SquadTrades[bIdx];
                        if (listing.sellerMemberId == p.id) return;
                        int reqLv = ClamshellCatalog.RequiredLevel(listing.part.rarity);
                        if (bLevel < reqLv || bScrap < listing.askScrap)
                        {
                            Net.SendTo(p, MechBrawlNet.PParty, w => { w.Write(PartyMsg.TradeError); w.Write(bLevel < reqLv ? $"REQUIRES LEVEL {reqLv}" : "NOT ENOUGH SCRAP"); }, true);
                            return;
                        }
                        SquadTrades.RemoveAt(bIdx);
                        string soldJson = JsonUtility.ToJson(listing.part);
                        Net.SendTo(p, MechBrawlNet.PParty, w =>
                        {
                            w.Write(PartyMsg.TradeDeliver);
                            w.Write(listing.askScrap);
                            w.Write(false);
                            w.Write(soldJson);
                        }, true);

                        if (listing.sellerMemberId == 0)
                        {
                            var hostPilot = PilotStore.GaragePilot ?? PilotStore.ForSlot(0);
                            if (hostPilot != null)
                            {
                                hostPilot.scrap += listing.askScrap;
                                PilotStore.Save();
                            }
                            Say($"{bName} BOUGHT {listing.part.DisplayTitle} (+{listing.askScrap} CR)!", 5f);
                        }
                        else
                        {
                            int pay = listing.askScrap;
                            string title = listing.part.DisplayTitle;
                            SendToMember(listing.sellerMemberId, PartyMsg.TradePaid, w =>
                            {
                                w.Write(pay);
                                w.Write(bName);
                                w.Write(title);
                            });
                        }
                        BroadcastSquadTrades();
                        break;
                }
            }
        }
    }
}
