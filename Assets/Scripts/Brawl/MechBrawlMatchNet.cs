using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using IronFauna.Boxing;
using IronFauna.Clamshell;
using IronFauna.Core;
using IronFauna.Menu;
using IronFauna.Pilots;

namespace IronFauna.Brawl
{
    /// <summary>
    /// Online half of the match (Unity Relay with automatic Direct UDP fallback):
    ///  - Both Host and Clients first enter a live Waiting Lobby (BrawlLobbyOverlay) showing Join Code / IP,
    ///    all connected players (1-8), ready checks, live join/leave/ready notifications, and mode/arena controls.
    ///  - In-match: displays a compact live connected-players roster panel and join/leave toast notifications.
    /// </summary>
    public partial class MechBrawlMatch
    {
        private bool NetHost => _net != null && config.netRole == BrawlNetRole.Host;
        private bool NetClient => _net != null && config.netRole == BrawlNetRole.Client;

        private static readonly BrawlGameMode[] LobbyModes =
        {
            BrawlGameMode.FreeForAll,
            BrawlGameMode.TeamBrawl,
            BrawlGameMode.CoopCampaign,
            BrawlGameMode.TournamentCampaign,
        };

        private BrawlLobbyOverlay _lobbyOverlay;
        private bool _inLobby;
        private bool _inLobbyGarage;
        private bool _clientLocalReady;
        private string _clientWaitingBanner = "";
        private string _hostWaitingBanner = "";
        private int _readyEpoch;
        private int _clientReadyEpoch = -1;
        private string _lastNetStatusSeen = "";
        private bool _lastNetReadySeen;
        private bool _lastNetFailedSeen;
        private readonly List<string> _lobbyFeed = new List<string>();
        private readonly List<BrawlLobbyOverlay.LobbyPlayerEntry> _clientLobbyPlayers = new List<BrawlLobbyOverlay.LobbyPlayerEntry>();

        private Text _netStatus;
        private GameObject _onlineRosterPanel;
        private Text _onlineRosterText;
        private Text _netToastText;
        private float _netToastT;

        private bool _restartForJoin;
        private float _snapAccum;
        private int _netRound;
        private int _clientRound = -1;
        private uint _hostSnapSeq;
        private uint _clientLastSnapSeq;
        private readonly List<Fighter> _netOrder = new List<Fighter>();   // client: fighters in the host's order

        // Lockstep round-start sync & 3-2-1-FIGHT! barrier (prevents multi-round desync!)
        private byte[] _cachedSetupBody;
        private readonly HashSet<int> _roundAckedIds = new HashSet<int>();
        private bool _waitingForRoundSync;
        private float _roundSyncElapsed;
        private float _roundResendTimer;
        private float _countdownTimer;
        private int _lastCountdownNum = -1;
        private float _clientResyncCooldown;
        private bool IsRoundLocked => _waitingForRoundSync || _countdownTimer > 0f;

        private const float SnapshotInterval = 1f / 30f;
        private const float RoundCountdownSeconds = 2.4f;
        private const float RoundSyncTimeoutSeconds = 6.0f;

        private void PushLobbyNotice(string msg, bool showToastIfPlaying = true)
        {
            if (string.IsNullOrWhiteSpace(msg)) return;
            _lobbyFeed.Add(msg);
            if (_lobbyFeed.Count > 12) _lobbyFeed.RemoveAt(0);
            if (!_inLobby && showToastIfPlaying) ShowNetToast(msg, 4.0f);
        }

        private void ShowNetToast(string msg, float seconds = 4.0f)
        {
            if (_netToastText == null || string.IsNullOrWhiteSpace(msg)) return;
            _netToastText.text = msg;
            _netToastT = seconds;
            _netToastText.gameObject.SetActive(true);
        }

        private void HookNetwork()
        {
            _net.RoomReady += () =>
            {
                string via = _net.IsDirectFallback ? $"DIRECT IP {_net.JoinCode}" : $"JOIN CODE {_net.JoinCode}";
                PushLobbyNotice($"[*] ROOM OPEN ({via}) — READY FOR FRIENDS", false);
                UiSfx.Select();
                if (_inLobby && !_inLobbyGarage) RefreshLobbyUi();
            };
            _net.PlayerJoined += p =>
            {
                int total = _net.Players.Count + 1;
                string msg = $"[+] {p.pilot.name} JOINED THE GAME ({total}/8)";
                PushLobbyNotice(msg, true);
                UiSfx.Select();
                if (_inLobby)
                {
                    if (!_inLobbyGarage) RefreshLobbyUi();
                    BroadcastLobbyState();
                }
                else
                {
                    Banner($"{p.pilot.name} JOINED THE FIGHT", 2.2f);
                    if (_tournament != null && (_bracketOverlay != null && _bracketOverlay.IsVisible || _repairBay != null && _repairBay.IsVisible))
                    {
                        BroadcastLobbyState($"HOST IN TOURNAMENT — {_tournament.CurrentRoundName}");
                    }
                    else
                    {
                        _restartForJoin = true;   // rebuild the round so the friend gets a robot
                    }
                }
            };
            _net.PlayerReadyChanged += p =>
            {
                string msg = p.isReady ? $"[✓] {p.pilot.name} IS READY" : $"[·] {p.pilot.name} IS NOT READY";
                PushLobbyNotice(msg, false);
                UiSfx.Hover();
                if (_inLobby && !_inLobbyGarage) RefreshLobbyUi();
                else if (_bracketOverlay != null && _bracketOverlay.IsVisible) RefreshTournamentBracketUi();
                BroadcastLobbyState();
            };
            _net.PlayerUpdated += p =>
            {
                PushLobbyNotice($"[*] {p.pilot.name} UPDATED ROBOT IN GARAGE", false);
                UiSfx.Select();
                if (_inLobby && !_inLobbyGarage) RefreshLobbyUi();
                else if (_bracketOverlay != null && _bracketOverlay.IsVisible) RefreshTournamentBracketUi();
                BroadcastLobbyState();
            };
            _net.PlayerLeft += p =>
            {
                int total = _net.Players.Count + 1;
                string msg = $"[-] {p.pilot.name} LEFT THE GAME ({total}/8)";
                PushLobbyNotice(msg, true);
                UiSfx.Back();
                _roundAckedIds.Remove(p.id);
                foreach (var f in _fighters)
                {
                    if (f.remote != p) continue;
                    f.remote = null;
                    f.pilot = null;
                    var ai = f.ghost != null ? f.ghost.GetComponent<MechBoxerAI>() : null;
                    if (ai != null) ai.enabled = !IsRoundLocked;   // a bot takes over the robot
                }
                if (_inLobby && !_inLobbyGarage) RefreshLobbyUi();
                else if (_bracketOverlay != null && _bracketOverlay.IsVisible) RefreshTournamentBracketUi();
                else if (!_inLobby) Banner($"{p.pilot.name} LEFT", 2f);
                BroadcastLobbyState();
            };
            _net.HostPacket += OnHostPacket;
            _net.ClientPacket += OnClientPacket;
            _net.Disconnected += () =>
            {
                UiSfx.Back();
                PushLobbyNotice("[!] DISCONNECTED FROM HOST", false);
                if (_inLobby && !_inLobbyGarage) RefreshLobbyUi();
                else if (!_inLobby)
                {
                    Banner("HOST LEFT THE GAME", 4f, false);
                    ShowNetToast("HOST DISCONNECTED · PRESS ESC", 6f);
                }
            };
        }

        // ------------------------------------------------------------------ lobby UI & state sync
        private void EnterLobby(bool asHost)
        {
            _inLobby = true;
            _clientLocalReady = false;
            _clientWaitingBanner = "";
            if (_lobbyOverlay == null)
            {
                _lobbyOverlay = new BrawlLobbyOverlay();
                _lobbyOverlay.Build(transform);
            }
            if (_pause != null)
            {
                _pause.lockCursorOnClose = false;
                _pause.allowReturnToLobby = false;
            }
            if (_hudRoot != null) _hudRoot.gameObject.SetActive(false);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _lobbyFeed.Clear();
            PushLobbyNotice(asHost ? "[*] OPENING HOST ROOM..." : $"[*] CONNECTING TO {config.joinCode}...", false);
            RefreshLobbyUi();
        }

        private List<BrawlLobbyOverlay.LobbyPlayerEntry> BuildHostLobbyPlayers()
        {
            var list = new List<BrawlLobbyOverlay.LobbyPlayerEntry>();
            int localCount = Mathf.Clamp(config.localPlayers, 1, 4);
            for (int i = 0; i < localCount; i++)
            {
                var p = PilotFor(i);
                var l = p != null && p.loadout != null ? p.loadout : (i == 0 ? _loadout : MechLoadout.Default());
                list.Add(new BrawlLobbyOverlay.LobbyPlayerEntry
                {
                    name = p != null ? p.name : (localCount > 1 ? $"HOST P{i + 1}" : "HOST"),
                    level = p != null ? p.Level : 1,
                    weightTag = l.ComputeCombatModifiers().weightLabel,
                    paintName = IronFaunaPalette.GetPaint(l.paintScheme).name.ToUpperInvariant(),
                    isHost = true,
                    isReady = true,
                    clientId = 0,
                });
            }
            if (_net != null)
            {
                foreach (var rp in _net.Players)
                {
                    var pl = rp.pilot;
                    var l = pl != null && pl.loadout != null ? pl.loadout : MechLoadout.Default();
                    list.Add(new BrawlLobbyOverlay.LobbyPlayerEntry
                    {
                        name = pl != null ? pl.name : $"FRIEND {rp.id}",
                        level = pl != null ? pl.Level : 1,
                        weightTag = l.ComputeCombatModifiers().weightLabel,
                        paintName = IronFaunaPalette.GetPaint(l.paintScheme).name.ToUpperInvariant(),
                        isHost = false,
                        isReady = rp.isReady,
                        clientId = rp.id,
                    });
                }
            }
            return list;
        }

        private BrawlLobbyOverlay.LobbyViewState BuildLobbyStateSnapshot()
        {
            var s = new BrawlLobbyOverlay.LobbyViewState
            {
                isHost = NetHost,
                roomReady = _net != null && _net.Ready,
                failed = _net != null && _net.Failed,
                isDirectFallback = _net != null && _net.IsDirectFallback,
                joinCode = _net != null ? _net.JoinCode : "",
                statusText = _net != null ? _net.Status : "",
                directHint = _net != null ? _net.DirectHint : "",
                mode = config.mode,
                stage = config.stage,
                campaignAct = config.campaignAct,
                localReady = _clientLocalReady,
                localClientId = _net != null ? _net.MyClientId : -1,
                waitingBanner = NetHost ? _hostWaitingBanner : _clientWaitingBanner,
            };
            if (NetHost)
                s.players.AddRange(BuildHostLobbyPlayers());
            else if (_clientLobbyPlayers.Count > 0)
                s.players.AddRange(_clientLobbyPlayers);
            else
            {
                var p = PilotFor(0);
                var l = p != null && p.loadout != null ? p.loadout : (_loadout ?? MechLoadout.Default());
                s.players.Add(new BrawlLobbyOverlay.LobbyPlayerEntry
                {
                    name = p != null ? p.name : "YOU",
                    level = p != null ? p.Level : 1,
                    weightTag = l.ComputeCombatModifiers().weightLabel,
                    paintName = IronFaunaPalette.GetPaint(l.paintScheme).name.ToUpperInvariant(),
                    isHost = false,
                    isReady = _clientLocalReady,
                    clientId = _net != null ? _net.MyClientId : -1,
                });
            }
            s.notifications.AddRange(_lobbyFeed);
            return s;
        }

        private bool AllRemotePlayersReady()
        {
            if (!NetHost || _net == null || _net.Players.Count == 0) return true;
            foreach (var p in _net.Players) if (!p.isReady) return false;
            return true;
        }

        private void CountReadyPlayers(out int ready, out int total)
        {
            ready = 1; // host counts as ready once they click launch
            total = 1;
            if (!NetHost || _net == null) return;
            foreach (var p in _net.Players)
            {
                total++;
                if (p.isReady) ready++;
            }
        }

        /// <summary>Starts a fresh synchronized Ready-Up phase before a new round (resets every friend's Ready toggle).</summary>
        private void BeginNewReadyUpSequence(string waitingBanner)
        {
            if (!NetHost || _net == null) return;
            _readyEpoch++;
            _net.ResetAllReadyStates();
            _hostWaitingBanner = waitingBanner ?? "";
            if (!string.IsNullOrEmpty(_hostWaitingBanner))
                PushLobbyNotice($"[*] READY CHECK: {_hostWaitingBanner}", false);
            BroadcastLobbyState(_hostWaitingBanner);
        }

        /// <summary>Online FFA / Team Brawl / Co-op: after every round, return everyone to the Ready-Up Lobby before the next round starts.</summary>
        private void HostEnterNextRoundReadyLobby(string roundSummary)
        {
            if (!NetHost) return;
            foreach (var f in _fighters)
            {
                if (f.physGo != null) Destroy(f.physGo);
                if (f.ghostGo != null) Destroy(f.ghostGo);
            }
            _fighters.Clear();
            _ragdollList.Clear();
            _input = null;
            DiscardArena();
            _resetT = -1f;
            _waitingForRoundSync = false;
            _countdownTimer = 0f;
            _cachedSetupBody = null;
            _roundAckedIds.Clear();

            string nextDesc = config.mode == BrawlGameMode.CoopCampaign && config.campaignAct < CampaignActTitles.Length
                ? $"NEXT: {CampaignActTitles[config.campaignAct]}"
                : $"NEXT ROUND  //  {BrawlTerrain.StageName(config.stage)}";
            string banner = string.IsNullOrEmpty(roundSummary)
                ? $"READY UP FOR {nextDesc}"
                : $"{roundSummary}  —  READY UP ({nextDesc})";

            MenuMusic.Play("menu_theme");
            _inLobby = true;
            if (_lobbyOverlay == null)
            {
                _lobbyOverlay = new BrawlLobbyOverlay();
                _lobbyOverlay.Build(transform);
            }
            if (_pause != null)
            {
                _pause.lockCursorOnClose = false;
                _pause.allowReturnToLobby = false;
            }
            if (_hudRoot != null) _hudRoot.gameObject.SetActive(false);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            BeginNewReadyUpSequence(banner);
            RefreshLobbyUi();
        }

        private void HostPingUnreadyPlayers()
        {
            if (!NetHost || _net == null) return;
            var names = new List<string>();
            foreach (var p in _net.Players) if (!p.isReady) names.Add(p.pilot != null ? p.pilot.name : $"FRIEND {p.id}");
            if (names.Count == 0) return;
            UiSfx.Back();
            string who = string.Join(", ", names);
            PushLobbyNotice($"[!] WAITING FOR READY UP: {who}", false);
            BroadcastLobbyState();
            if (_inLobby && !_inLobbyGarage) RefreshLobbyUi();
            else if (_bracketOverlay != null && _bracketOverlay.IsVisible) RefreshTournamentBracketUi();
        }

        private void RefreshLobbyUi()
        {
            if (_lobbyOverlay == null || !_inLobby || _inLobbyGarage) return;
            var state = BuildLobbyStateSnapshot();
            _lobbyOverlay.Show(
                state,
                onCycleMode: HostCycleLobbyMode,
                onCycleArenaOrAct: HostCycleLobbyArenaOrAct,
                onStartMatch: () => HostStartFromLobby(false),
                onToggleReady: ClientToggleReady,
                onOpenGarage: () => OpenLobbyGarage(false),
                onOpenPilots: () => OpenLobbyGarage(true),
                onLeave: Exit,
                onForceStart: () => HostStartFromLobby(true));
        }

        private void OpenLobbyGarage(bool openPilots = false)
        {
            var menu = FindAnyObjectByType<IronFaunaMenuRoot>(FindObjectsInactive.Include);
            if (menu == null) return;
            int activePilot = PilotStore.SlotPilotIndex(0);
            if (activePilot >= 0) PilotStore.GaragePilotIndex = activePilot;
            _inLobbyGarage = true;
            _lobbyOverlay?.Hide();
            _bracketOverlay?.Hide();
            menu.OpenFromMatch(OnReturnedFromLobbyGarage, openPilots);
        }

        private void OnReturnedFromLobbyGarage(MechLoadout updated)
        {
            _inLobbyGarage = false;
            if (updated != null) _loadout = updated.Clone();
            if (_inLobby)
            {
                MenuMusic.Play("menu_theme");
                if (NetHost)
                {
                    PushLobbyNotice("[*] HOST CUSTOMIZED ROBOT IN GARAGE", false);
                    RefreshLobbyUi();
                    BroadcastLobbyState();
                }
                else if (NetClient)
                {
                    _net.SendPilotUpdate();
                    PushLobbyNotice("[*] SENT UPDATED ROBOT BUILD TO LOBBY", false);
                    RefreshLobbyUi();
                }
            }
            else if (_inIntermission)
            {
                ShowIntermission();
            }
            else if (config.mode == BrawlGameMode.TournamentCampaign && _tournament != null)
            {
                ShowTournamentBracket();
            }
        }

        private void TickLobby()
        {
            if (!_inLobby || _net == null || _lobbyOverlay == null) return;
            if (_net.Ready != _lastNetReadySeen || _net.Failed != _lastNetFailedSeen)
            {
                _lastNetReadySeen = _net.Ready;
                _lastNetFailedSeen = _net.Failed;
                _lastNetStatusSeen = _net.Status;
                if (!_inLobbyGarage) RefreshLobbyUi();
                if (NetHost && _net.Ready) BroadcastLobbyState();
            }
            else if (_net.Status != _lastNetStatusSeen)
            {
                _lastNetStatusSeen = _net.Status;
                if (!_inLobbyGarage) _lobbyOverlay.UpdateConnectionStatus(BuildLobbyStateSnapshot());
            }
        }

        private void HostCycleLobbyMode(int delta)
        {
            if (!NetHost) return;
            int idx = Array.IndexOf(LobbyModes, config.mode);
            if (idx < 0) idx = 0;
            idx = ((idx + delta) % LobbyModes.Length + LobbyModes.Length) % LobbyModes.Length;
            config.mode = LobbyModes[idx];
            if (config.mode == BrawlGameMode.CoopCampaign)
            {
                config.campaignAct = Mathf.Clamp(config.campaignAct, 0, CampaignActStages.Length - 1);
                config.stage = CampaignActStages[config.campaignAct];
            }
            PushLobbyNotice($"[*] MODE SET TO {BrawlLobbyOverlay.ModeDisplayName(config.mode)}", false);
            RefreshLobbyUi();
            BroadcastLobbyState();
        }

        private void HostCycleLobbyArenaOrAct(int delta)
        {
            if (!NetHost) return;
            if (config.mode == BrawlGameMode.CoopCampaign)
            {
                int n = CampaignActStages.Length;
                config.campaignAct = ((config.campaignAct + delta) % n + n) % n;
                config.stage = CampaignActStages[config.campaignAct];
                PushLobbyNotice($"[*] SELECTED {CampaignActTitles[config.campaignAct]}", false);
            }
            else
            {
                int s = (((int)config.stage + delta) % BrawlTerrain.StageCount + BrawlTerrain.StageCount) % BrawlTerrain.StageCount;
                config.stage = (BrawlStageId)s;
                PushLobbyNotice($"[*] ARENA SET TO {BrawlTerrain.StageName(config.stage)}", false);
            }
            RefreshLobbyUi();
            BroadcastLobbyState();
        }

        private void HostStartFromLobby(bool force = false)
        {
            if (!NetHost || !_net.Ready) return;
            if (config.mode != BrawlGameMode.TournamentCampaign && !force && !AllRemotePlayersReady())
            {
                HostPingUnreadyPlayers();
                return;
            }
            if (_inLobbyGarage)
            {
                _inLobbyGarage = false;
                FindAnyObjectByType<IronFaunaMenuRoot>(FindObjectsInactive.Include)?.ForceCloseLobbyGarage();
            }
            _inLobby = false;
            _lobbyOverlay?.Hide();

            if (config.mode == BrawlGameMode.TournamentCampaign)
            {
                if (_tournament == null)
                {
                    _tournament = new TournamentState();
                    var p0 = PilotFor(0);
                    if (p0 != null && p0.loadout != null) _loadout = p0.loadout.Clone();
                    _tournament.GenerateNewBracket(_loadout, config.tournamentLeague, p0);
                }
                if (_bracketOverlay == null)
                {
                    _bracketOverlay = new TournamentBracketOverlay();
                    _bracketOverlay.Build(transform);
                }
                if (_repairBay == null)
                {
                    _repairBay = new TournamentRepairBay();
                    _repairBay.Build(transform);
                }
                ShowTournamentBracket(resetReadyCheck: true);
                return;
            }

            _hostWaitingBanner = "";
            if (_pause != null)
            {
                _pause.lockCursorOnClose = true;
                _pause.allowReturnToLobby = NetHost;
            }
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            StartRound();
        }

        private void HostReturnToLobby()
        {
            if (!NetHost) return;
            foreach (var f in _fighters)
            {
                if (f.physGo != null) Destroy(f.physGo);
                if (f.ghostGo != null) Destroy(f.ghostGo);
            }
            _fighters.Clear();
            _ragdollList.Clear();
            _input = null;
            DiscardArena();
            _resetT = -1f;
            _bracketOverlay?.Hide();
            _repairBay?.Hide();
            MenuMusic.Play("menu_theme");
            EnterLobby(true);
            PushLobbyNotice("[*] HOST RETURNED SESSION TO LOBBY", false);
            _net.SendToAll(MechBrawlNet.PReturnLobby, null, true);
            BroadcastLobbyState();
        }

        private void ClientToggleReady()
        {
            if (!NetClient || !_net.Ready) return;
            _clientLocalReady = !_clientLocalReady;
            _net.SendReady(_clientLocalReady);
            RefreshLobbyUi();
        }

        private void BroadcastLobbyState(string waitingBanner = null)
        {
            if (!NetHost || _net.Players.Count == 0) return;
            if (waitingBanner != null) _hostWaitingBanner = waitingBanner;
            string effectiveBanner = _hostWaitingBanner ?? "";
            var players = BuildHostLobbyPlayers();
            int feedStart = Mathf.Max(0, _lobbyFeed.Count - 6);
            int feedCount = _lobbyFeed.Count - feedStart;
            int epoch = _readyEpoch;
            _net.SendToAll(MechBrawlNet.PLobbyState, w =>
            {
                w.Write(_inLobby);
                w.Write((byte)config.mode);
                w.Write((byte)config.stage);
                w.Write((byte)config.campaignAct);
                w.Write(_net.JoinCode ?? "");
                w.Write(effectiveBanner);
                w.Write(epoch);
                w.Write((byte)players.Count);
                foreach (var p in players)
                {
                    w.Write(p.name ?? "PLAYER");
                    w.Write(p.level);
                    w.Write(p.weightTag ?? "MEDIUM");
                    w.Write(p.paintName ?? "");
                    w.Write(p.isHost);
                    w.Write(p.isReady);
                    w.Write(p.clientId);
                }
                w.Write((byte)feedCount);
                for (int i = feedStart; i < _lobbyFeed.Count; i++) w.Write(_lobbyFeed[i]);
            }, true);
        }

        private void ClientApplyLobbyState(BinaryReader r)
        {
            bool hostInLobby = r.ReadBoolean();
            config.mode = (BrawlGameMode)r.ReadByte();
            config.stage = (BrawlStageId)r.ReadByte();
            config.campaignAct = r.ReadByte();
            string code = r.ReadString();
            string waitBanner = r.ReadString();
            int epoch = r.ReadInt32();
            int count = r.ReadByte();

            // Whenever the host begins a brand-new round's Ready-Up phase, auto-reset our local Ready switch!
            if (epoch != _clientReadyEpoch)
            {
                _clientReadyEpoch = epoch;
                _clientLocalReady = false;
                _waitingForRoundSync = false;
                _countdownTimer = 0f;
            }

            _clientLobbyPlayers.Clear();
            for (int i = 0; i < count; i++)
            {
                _clientLobbyPlayers.Add(new BrawlLobbyOverlay.LobbyPlayerEntry
                {
                    name = r.ReadString(),
                    level = r.ReadInt32(),
                    weightTag = r.ReadString(),
                    paintName = r.ReadString(),
                    isHost = r.ReadBoolean(),
                    isReady = r.ReadBoolean(),
                    clientId = r.ReadInt32(),
                });
            }
            int feedCount = r.ReadByte();
            _lobbyFeed.Clear();
            for (int i = 0; i < feedCount; i++) _lobbyFeed.Add(r.ReadString());

            _clientWaitingBanner = waitBanner;
            if (hostInLobby || !string.IsNullOrEmpty(waitBanner))
            {
                if (!_inLobby)
                {
                    // Clean up previous round's arena/fighters when returning to Ready-Up Lobby between rounds
                    foreach (var f in _fighters)
                    {
                        if (f.physGo != null) Destroy(f.physGo);
                        if (f.ghostGo != null) Destroy(f.ghostGo);
                    }
                    _fighters.Clear();
                    _ragdollList.Clear();
                    _netOrder.Clear();
                    _input = null;
                    DiscardArena();
                    _resetT = -1f;
                    _inLobby = true;
                    MenuMusic.Play("menu_theme");
                    if (_pause != null)
                    {
                        _pause.lockCursorOnClose = false;
                        _pause.allowReturnToLobby = false;
                    }
                    if (_hudRoot != null) _hudRoot.gameObject.SetActive(false);
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
                if (!_inLobbyGarage) RefreshLobbyUi();
            }
        }

        private void ClientReturnToLobby()
        {
            foreach (var f in _fighters)
            {
                if (f.physGo != null) Destroy(f.physGo);
                if (f.ghostGo != null) Destroy(f.ghostGo);
            }
            _fighters.Clear();
            _ragdollList.Clear();
            _netOrder.Clear();
            _input = null;
            DiscardArena();
            _resetT = -1f;
            _clientLocalReady = false;
            MenuMusic.Play("menu_theme");
            EnterLobby(false);
            PushLobbyNotice("[*] HOST RETURNED TO LOBBY", false);
        }

        private void PersonalBanner(Fighter f, string text, float seconds)
        {
            if (f == null) return;
            if (f.player) Banner(text, seconds, false);
            else if (f.remote != null && NetHost)
                _net.SendTo(f.remote, MechBrawlNet.PBanner, w => { w.Write(text); w.Write(seconds); }, true);
        }

        private void TickNetStatus()
        {
            if (_netToastText != null && _netToastT > 0f)
            {
                _netToastT -= Time.unscaledDeltaTime;
                if (_netToastT <= 0f) _netToastText.gameObject.SetActive(false);
            }

            if (_netStatus == null) return;
            bool online = _net != null && config.netRole != BrawlNetRole.Offline;
            _netStatus.gameObject.SetActive(online && !_inLobby);
            if (_onlineRosterPanel != null) _onlineRosterPanel.SetActive(online && !_inLobby);
            if (!online) return;

            string s = _net.Status;
            if (NetHost && _net.Ready)
            {
                string prefix = _net.IsDirectFallback ? "DIRECT IP" : "JOIN CODE";
                s = $"{prefix}  {_net.JoinCode}   //   {_net.Players.Count + 1}/8 ONLINE";
            }
            else if (NetClient && _net.Ready)
            {
                s = _net.ClientPingMs > 0
                    ? $"ONLINE  //  ROOM {_net.JoinCode}  //  PING {_net.ClientPingMs} MS"
                    : $"ONLINE  //  ROOM {_net.JoinCode}";
            }
            _netStatus.text = s;
            _netStatus.color = _net.Failed ? IronFaunaPalette.CrimsonFront : IronFaunaPalette.UiAccent;

            if (_onlineRosterText != null && !_inLobby)
            {
                var sb = new System.Text.StringBuilder();
                if (NetHost)
                {
                    sb.AppendLine($"ONLINE PLAYERS ({_net.Players.Count + 1}/8)");
                    foreach (var f in _fighters)
                    {
                        if (!f.player && f.remote == null) continue;
                        string roleTag = f.remote == null ? "HOST" : "NET ";
                        string hp = f.out_ ? "K.O." : f.ragdoll != null ? $"{Mathf.CeilToInt(f.ragdoll.health)} HP" : "OK";
                        sb.AppendLine($"[{roleTag}] {f.name} · {hp}");
                    }
                }
                else
                {
                    sb.AppendLine($"CONNECTED ({_clientLobbyPlayers.Count}/8)");
                    foreach (var f in _fighters)
                    {
                        if (f.ownerId < 0 && !f.player) continue;
                        string tag = f.player ? "YOU " : "ALLY";
                        string hp = f.out_ ? "K.O." : "LIVE";
                        sb.AppendLine($"[{tag}] {f.name} · {hp}");
                    }
                }
                _onlineRosterText.text = sb.ToString().TrimEnd();
            }
        }

        // ------------------------------------------------------------------ host
        private void SetFightersFrozen(bool frozen)
        {
            foreach (var f in _fighters)
            {
                if (f.ghost == null) continue;
                var inp = f.ghost.GetComponent<MechBoxerPlayerInput>();
                if (inp != null) inp.enabled = !frozen;
                var ai = f.ghost.GetComponent<MechBoxerAI>();
                if (ai != null)
                {
                    bool shouldRunAi = !frozen && !NetClient && !f.player && f.remote == null;
                    ai.enabled = shouldRunAi;
                }
                if (frozen)
                {
                    f.ghost.intent = default;
                }
            }
        }

        private void OnClientPacket(MechBrawlNet.RemotePlayer p, byte type, byte[] body)
        {
            if (!NetHost || p == null || body == null) return;
            using (var r = new BinaryReader(new MemoryStream(body)))
            {
                try
                {
                    if (type == MechBrawlNet.PRoundAck)
                    {
                        int ackRound = r.ReadInt32();
                        if (ackRound == _netRound)
                        {
                            _roundAckedIds.Add(p.id);
                        }
                    }
                    else if (type == MechBrawlNet.PResyncReq)
                    {
                        int wantRound = r.ReadInt32();
                        if (!_inLobby && _cachedSetupBody != null && _fighters.Count > 0)
                        {
                            Debug.Log($"[IronFauna Net] Resyncing {p.pilot?.name} to round {_netRound} (requested {wantRound})");
                            _net.SendRawWrappedTo(p, MechBrawlNet.PSetup, _cachedSetupBody, true);
                            if (!_waitingForRoundSync)
                            {
                                float rem = Mathf.Max(0f, _countdownTimer);
                                _net.SendTo(p, MechBrawlNet.PRoundGo, w => { w.Write(_netRound); w.Write(rem); }, true);
                            }
                        }
                    }
                }
                catch (EndOfStreamException) { }
            }
        }

        private void TickRoundSyncAndCountdown(float dt)
        {
            if (NetHost && _waitingForRoundSync)
            {
                _roundSyncElapsed += dt;
                _roundResendTimer += dt;
                int acked = 0;
                int total = _net.Players.Count;
                foreach (var p in _net.Players) if (_roundAckedIds.Contains(p.id)) acked++;

                if (acked >= total || _roundSyncElapsed >= RoundSyncTimeoutSeconds)
                {
                    _waitingForRoundSync = false;
                    _countdownTimer = RoundCountdownSeconds;
                    _lastCountdownNum = -1;
                    _net.SendToAll(MechBrawlNet.PRoundGo, w =>
                    {
                        w.Write(_netRound);
                        w.Write(RoundCountdownSeconds);
                    }, true);
                }
                else
                {
                    Banner($"SYNCING SQUAD  ({acked}/{total} LOADED)...", 0.4f, false);
                    if (_roundResendTimer >= 0.9f && _cachedSetupBody != null)
                    {
                        _roundResendTimer = 0f;
                        foreach (var p in _net.Players)
                        {
                            if (!_roundAckedIds.Contains(p.id))
                                _net.SendRawWrappedTo(p, MechBrawlNet.PSetup, _cachedSetupBody, true);
                        }
                    }
                }
                return;
            }

            if (_countdownTimer > 0f)
            {
                _countdownTimer -= dt;
                int num = Mathf.CeilToInt(_countdownTimer / (RoundCountdownSeconds / 3f));
                if (num != _lastCountdownNum && num >= 1 && num <= 3)
                {
                    _lastCountdownNum = num;
                    Banner($"READY... {num}", 0.75f, false);
                    UiSfx.Hover();
                }
                if (_countdownTimer <= 0f)
                {
                    _countdownTimer = 0f;
                    _lastCountdownNum = -1;
                    SetFightersFrozen(false);
                    Banner("FIGHT!", 1.2f, false);
                    BoxingSfx.AnnouncerBell();
                }
            }
        }

        private void HostNetTick()
        {
            if (!IsRoundLocked)
            {
                foreach (var f in _fighters)
                    if (f.remote != null && f.ghost != null && !f.out_) _net.ApplyIntent(f.remote, f.ghost);
            }

            _snapAccum += Time.unscaledDeltaTime;
            if (_snapAccum < SnapshotInterval) return;
            _snapAccum = 0f;
            if (_net.Players.Count == 0 || _fighters.Count == 0) return;
            int round = _netRound;
            uint snapSeq = ++_hostSnapSeq;
            _net.SendToAll(MechBrawlNet.PSnapshot, w =>
            {
                w.Write(round);
                w.Write(snapSeq);
                w.Write((byte)_net.Players.Count);
                foreach (var rp in _net.Players)
                {
                    w.Write((byte)rp.id);
                    w.Write(rp.lastClientSendMs);
                }
                w.Write((byte)_fighters.Count);
                foreach (var f in _fighters)
                {
                    var g = f.ghost;
                    Vector3 gp = g != null ? g.transform.position : Vector3.zero;
                    float yaw = g != null ? g.transform.eulerAngles.y : 0f;
                    w.Write((short)Mathf.Clamp(Mathf.RoundToInt(gp.x * 200f), short.MinValue, short.MaxValue));
                    w.Write((short)Mathf.Clamp(Mathf.RoundToInt(gp.y * 200f), short.MinValue, short.MaxValue));
                    w.Write((short)Mathf.Clamp(Mathf.RoundToInt(gp.z * 200f), short.MinValue, short.MaxValue));
                    w.Write((ushort)Mathf.Clamp(Mathf.RoundToInt(Mathf.Repeat(yaw, 360f) / 360f * 65535f), 0, 65535));
                    w.Write(f.out_);
                    w.Write((byte)Mathf.RoundToInt((g != null ? g.Stamina01 : 1f) * 255f));
                    f.ragdoll.WriteNetStatus(w);
                    f.ragdoll.WriteNetPose(w);
                }
            }, false);
        }

        /// <summary>
        /// Host: caches & sends the arena seed and roster for this round, freezes fighters in corners until
        /// every connected client sends PRoundAck(round), then launches a synchronized 3-2-1-FIGHT! countdown.
        /// </summary>
        private void BroadcastSetup()
        {
            _netRound++;
            _hostSnapSeq = 0;
            _net.ResetPerRoundInputState();
            _roundAckedIds.Clear();
            _roundSyncElapsed = 0f;
            _roundResendTimer = 0f;
            _countdownTimer = 0f;
            _lastCountdownNum = -1;

            int round = _netRound;
            using (var ms = new MemoryStream(1024))
            using (var w = new BinaryWriter(ms))
            {
                w.Write(round);
                w.Write((byte)config.mode);
                w.Write((byte)config.stage);
                w.Write((byte)config.campaignAct);
                w.Write(_arenaSeed);
                w.Write((byte)_fighters.Count);
                foreach (var f in _fighters)
                {
                    w.Write(f.name ?? "");
                    w.Write(JsonUtility.ToJson(f.loadout ?? MechLoadout.Default()));
                    w.Write((byte)f.team);
                    w.Write(f.isBoss);
                    w.Write(f.hpMult);
                    w.Write(f.scale);
                    w.Write(f.spawnPos.x); w.Write(f.spawnPos.y); w.Write(f.spawnPos.z);
                    w.Write(f.spawnYaw);
                    w.Write(f.remote != null ? f.remote.id : -1);
                }
                w.Flush();
                _cachedSetupBody = ms.ToArray();
            }

            if (_net.Players.Count == 0)
            {
                _waitingForRoundSync = false;
                return;
            }

            // Lockstep barrier: freeze fighters until every client confirms they built this round!
            _waitingForRoundSync = true;
            SetFightersFrozen(true);
            foreach (var p in _net.Players)
                _net.SendRawWrappedTo(p, MechBrawlNet.PSetup, _cachedSetupBody, true);
        }

        // ------------------------------------------------------------------ client
        private void OnHostPacket(byte type, byte[] body)
        {
            if (!NetClient) return;
            using (var r = new BinaryReader(new MemoryStream(body)))
            {
                try
                {
                    switch (type)
                    {
                        case MechBrawlNet.PLobbyState: ClientApplyLobbyState(r); break;
                        case MechBrawlNet.PReturnLobby: ClientReturnToLobby(); break;
                        case MechBrawlNet.PSetup: ClientBuildRound(r); break;
                        case MechBrawlNet.PRoundGo: ClientRoundGo(r); break;
                        case MechBrawlNet.PSnapshot: ClientApplySnapshot(r); break;
                        case MechBrawlNet.PBanner: Banner(r.ReadString(), r.ReadSingle(), false); break;
                        case MechBrawlNet.PHit: ClientShowHit(r); break;
                        case MechBrawlNet.PResult: ClientRoundResult(r); break;
                    }
                }
                catch (EndOfStreamException)
                {
                    Debug.LogWarning($"[IronFauna Net] Short packet (type {type}) ignored");
                }
            }
        }

        private void ClientRoundGo(BinaryReader r)
        {
            int round = r.ReadInt32();
            float countdown = r.ReadSingle();
            if (round != _clientRound) return;
            _waitingForRoundSync = false;
            if (countdown <= 0.05f)
            {
                _countdownTimer = 0f;
                SetFightersFrozen(false);
                Banner("FIGHT!", 1.2f, false);
                BoxingSfx.AnnouncerBell();
            }
            else
            {
                _countdownTimer = countdown;
                _lastCountdownNum = -1;
                SetFightersFrozen(true);
            }
        }

        private void ClientBuildRound(BinaryReader r)
        {
            int round = r.ReadInt32();
            config.mode = (BrawlGameMode)r.ReadByte();
            config.stage = (BrawlStageId)r.ReadByte();
            config.campaignAct = r.ReadByte();
            int seed = r.ReadInt32();
            int count = r.ReadByte();

            if (_inLobbyGarage)
            {
                _inLobbyGarage = false;
                FindAnyObjectByType<IronFaunaMenuRoot>(FindObjectsInactive.Include)?.ForceCloseLobbyGarage();
            }
            _inLobby = false;
            _lobbyOverlay?.Hide();
            if (_pause != null)
            {
                _pause.lockCursorOnClose = true;
                _pause.allowReturnToLobby = NetHost;
            }
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            _lastHitBy.Clear();
            foreach (var f in _fighters)
            {
                if (f.physGo != null) Destroy(f.physGo);
                if (f.ghostGo != null) Destroy(f.ghostGo);
            }
            _fighters.Clear();
            _ragdollList.Clear();
            _netOrder.Clear();
            _input = null;
            DiscardArena();
            _resetT = -1f;

            BuildArena(config.stage, seed);
            MenuMusic.PlayFight();
            SetupSplitScreenCameras(1);
            Fighter mine = null;
            for (int i = 0; i < count; i++)
            {
                string name = r.ReadString();
                string json = r.ReadString();
                int team = r.ReadByte();
                bool boss = r.ReadBoolean();
                float hpMult = r.ReadSingle();
                float scale = r.ReadSingle();
                var pos = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                float yaw = r.ReadSingle();
                int owner = r.ReadInt32();

                MechLoadout l = null;
                try { l = JsonUtility.FromJson<MechLoadout>(json); } catch { }
                if (l == null) l = MechLoadout.Default();
                bool isMine = owner >= 0 && owner == _net.MyClientId;
                Camera cam = isMine && _playerCams.Count > 0 ? _playerCams[0].GetComponent<Camera>() : null;
                var f = Spawn(name, l, pos, yaw, isMine, isMine ? 0 : -1, team, boss, hpMult, cam, null, scale);
                f.ownerId = owner;
                var ai = f.ghost.GetComponent<MechBoxerAI>();
                if (ai != null) ai.enabled = false;
                if (!isMine)
                {
                    f.ghost.enabled = false;
                    var gait = f.ghost.GetComponent<IronFauna.Gameplay.MechGaitAnimator>();
                    if (gait != null) gait.enabled = false;
                }
                f.ragdoll.EnterNetPuppet();
                _netOrder.Add(f);
                if (isMine) mine = f;
            }
            // "me" is always _fighters[0] (HUD, camera, hit feedback)
            if (mine != null) _fighters.Add(mine);
            foreach (var f in _netOrder) if (f != mine) _fighters.Add(f);
            foreach (var f in _fighters) _ragdollList.Add(f.ragdoll);
            var first = _fighters.Count > 0 ? _fighters[0] : null;
            if (_playerCams.Count > 0 && first != null)
            {
                _playerCams[0].player = first.ragdoll;
                _playerCams[0].Snap();
            }
            _net.LocalGhost = mine != null ? mine.ghost : null;
            _net.ResetPerRoundInputState();
            _clientRound = round;
            _clientLastSnapSeq = 0;
            _waitingForRoundSync = true;
            _countdownTimer = 0f;
            SetFightersFrozen(true);
            Retarget();
            _net.SendRoundAck(round);
            string bannerTitle = config.mode == BrawlGameMode.CoopCampaign && config.campaignAct < CampaignActTitles.Length
                ? CampaignActTitles[config.campaignAct]
                : BrawlTerrain.StageName(config.stage);
            Banner(mine == null ? "SPECTATING: ARENA FULL" : $"{bannerTitle}  —  SYNCING...", 2.0f, false);
            if (_announcer != null) _announcer.OnRoundStart(config.stage, config.mode, config.mode == BrawlGameMode.CoopCampaign ? bannerTitle : "");
        }

        private void ClientApplySnapshot(BinaryReader r)
        {
            int round = r.ReadInt32();
            uint snapSeq = r.ReadUInt32();
            int echoCount = r.ReadByte();
            ushort myEchoMs = 0;
            bool hasEcho = false;
            for (int i = 0; i < echoCount; i++)
            {
                int id = r.ReadByte();
                ushort echoMs = r.ReadUInt16();
                if (id == _net.MyClientId) { myEchoMs = echoMs; hasEcho = true; }
            }
            if (round != _clientRound)
            {
                // Auto self-healing resync: if the host moved to a newer round and we missed PSetup, immediately ask for it!
                if (round > _clientRound && Time.unscaledTime >= _clientResyncCooldown)
                {
                    _clientResyncCooldown = Time.unscaledTime + 0.75f;
                    _net.SendResyncRequest(round);
                }
                return;
            }
            if (snapSeq <= _clientLastSnapSeq) return;   // out-of-order stale UDP packet
            _clientLastSnapSeq = snapSeq;
            if (hasEcho && myEchoMs != 0)
            {
                ushort now16 = MechBrawlNet.NowMs16();
                int rtt = (ushort)(now16 - myEchoMs);
                if (rtt >= 0 && rtt < 2000) _net.UpdateClientPing(rtt);
            }
            int count = r.ReadByte();
            for (int i = 0; i < count; i++)
            {
                var gp = new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) / 200f;
                float yaw = r.ReadUInt16() / 65535f * 360f;
                bool out_ = r.ReadBoolean();
                float stamina01 = r.ReadByte() / 255f;
                if (i >= _netOrder.Count) return;   // roster mismatch: wait for the next round setup
                var f = _netOrder[i];
                bool wasKo = f.ragdoll.IsKO;
                f.ragdoll.ReadNetStatus(r);
                f.ragdoll.ReadNetPose(r);
                if (f.ghost != null)
                {
                    if (f.player)
                    {
                        if ((f.ghost.transform.position - gp).sqrMagnitude > 2.2f * 2.2f)
                            f.ghost.Teleport(gp);
                        else
                            f.ghost.transform.position = Vector3.Lerp(f.ghost.transform.position, gp, 0.35f);
                        f.ghost.transform.rotation = Quaternion.Slerp(f.ghost.transform.rotation, Quaternion.Euler(0f, yaw, 0f), 0.35f);
                    }
                    else
                    {
                        f.ghost.Teleport(gp);
                        f.ghost.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                    }
                    f.ghost.stamina = stamina01 * f.ghost.staminaMax;
                }
                if (f.player && f.ragdoll.IsKO && !wasKo) Banner("K.O.", 2.5f, false);
                if (out_ && !f.out_)
                {
                    f.out_ = true;
                    int rem = 0;
                    foreach (var o in _netOrder) if (!o.out_) rem++;
                    if (_announcer != null) _announcer.OnElimination(f.name, false, rem);
                    Retarget();
                }
                else if (!out_ && f.out_) f.out_ = false;
            }
        }

        private Fighter NetFighter(int index) => index >= 0 && index < _netOrder.Count ? _netOrder[index] : null;

        private void ClientShowHit(BinaryReader r)
        {
            var victim = NetFighter(r.ReadSByte());
            var attacker = NetFighter(r.ReadSByte());
            var point = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            float damage = r.ReadSingle(), power = r.ReadSingle();
            bool ripped = r.ReadBoolean();
            if (victim == null || victim.ragdoll == null) return;
            victim.ragdoll.NetShowHit(attacker != null ? attacker.ragdoll : null, point, damage, power, ripped);
        }

        private void ClientRoundResult(BinaryReader r)
        {
            float damage = r.ReadSingle();
            int kos = r.ReadInt32();
            bool won = r.ReadBoolean();
            int leagueCleared = r.BaseStream.Position + 4 <= r.BaseStream.Length ? r.ReadInt32() : -1;
            var pilot = IronFauna.Pilots.PilotStore.ForSlot(0);
            if (pilot == null) return;
            string line = IronFauna.Pilots.PilotUpgrades.AwardMatch(pilot, damage, kos, won);
            if (leagueCleared >= 0)
            {
                string leagueReward = LeagueProgression.GrantLeagueCompletionRewards(pilot, leagueCleared);
                if (!string.IsNullOrEmpty(leagueReward))
                    line = string.IsNullOrEmpty(line) ? leagueReward : $"{line}\n{leagueReward}";
            }
            if (line != null && _rewardText != null)
            {
                _rewardText.text = line;
                _rewardT = 6f;
            }
        }

        /// <summary>Client frame: no rules run here (the host decides hits, KOs and rounds), only the HUD & synchronized countdown.</summary>
        private void ClientUpdate()
        {
            TickRoundSyncAndCountdown(Time.unscaledDeltaTime);
            TickNetStatus();
            if (_fighters.Count > 0)
            {
                TickWrestlingAndSpecials(Time.unscaledDeltaTime);
                UpdateMoveLabel();
                TickPopups(Time.unscaledDeltaTime);
                _targetT -= Time.unscaledDeltaTime;
                if (_targetT <= 0f) { _targetT = 0.4f; Retarget(); }
                TickHudExtras();
            }
            TickBannerAndReward();
        }
    }
}
