using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using IronFauna.Boxing;
using IronFauna.Clamshell;
using IronFauna.Core;
using IronFauna.Menu;
using IronFauna.Pilots;

namespace IronFauna.Brawl
{
    public enum BrawlGameMode
    {
        FreeForAll = 0,
        CoopCampaign = 1,
        TeamBrawl = 2,
        TournamentCampaign = 3,
    }

    [System.Serializable]
    public class BrawlMatchConfig
    {
        public BrawlGameMode mode = BrawlGameMode.FreeForAll;
        public BrawlStageId stage = BrawlStageId.BasaltMesa;
        public int localPlayers = 1;       // 1..4 split-screen players on this PC
        public int totalFighters = 8;      // up to 8 fighters in the arena
        public BrawlNetRole netRole = BrawlNetRole.Offline;
        public string joinCode = "";       // online JOIN: the host's Relay join code
        public int campaignAct = 0;        // 0..6 across the 7 acts
        public int tournamentLeague = 0;   // 0..4 across the 5 Fighting Leagues (Scrap Pit -> Apex)
    }

    /// <summary>
    /// 8-player mech brawler (Gang Beasts / MMA / Kickboxing / Jiu-Jitsu active-ragdoll combat):
    ///  - Modes: 8-Player Free-For-All, 8-Player Co-Op Campaign (5 Acts across 5 Stages + Bosses), and 4v4 Team Brawl.
    ///  - Local Co-Op: 1–4 players on one screen with automatic split-screen cameras.
    ///  - Online 8P: Host or Join with a Unity Relay join code via MechBrawlNet (host-authoritative).
    ///  - 5 Destructible Stages: Basalt Mesa, Foundry Crucible, Orbital Dish, Scrapyard Colosseum, Glacier Trench.
    ///  - Distinct Light / Medium / Heavy robot presets with real combat advantages.
    /// </summary>
    public partial class MechBrawlMatch : MonoBehaviour
    {
        public const float ArenaHalf = 17f;
        public const float IslandRadius = 34f;
        public const float ArenaTop = 6f;

        public BrawlMatchConfig config = new BrawlMatchConfig();

        private static readonly string[] CampaignActTitles =
        {
            "ACT I · SCRAPYARD QUALIFIERS",
            "ACT II · BASALT MESA AMBUSH",
            "ACT III · REDWOOD TIMBERLAND",
            "ACT IV · GLACIER TRENCH SIEGE",
            "ACT V · NEO-METRO CITY BRAWL",
            "ACT VI · FOUNDRY HEAVYWEIGHTS",
            "ACT VII · ORBITAL DISH GRAND CHAMPION",
        };

        private static readonly BrawlStageId[] CampaignActStages =
        {
            BrawlStageId.ScrapyardColosseum,
            BrawlStageId.BasaltMesa,
            BrawlStageId.RedwoodForest,
            BrawlStageId.GlacierTrench,
            BrawlStageId.NeoMetroCity,
            BrawlStageId.FoundryCrucible,
            BrawlStageId.OrbitalDish,
        };

        private class Fighter
        {
            public string name;
            public string weightTag;
            public MechRagdoll ragdoll;
            public MechBoxer ghost;
            public GameObject physGo, ghostGo;
            public bool player;
            public int localPlayerIndex = -1;
            public int team; // 0 = FFA, 1 = Allies, 2 = Enemies
            public bool isBoss;
            public bool out_;
            public IronFauna.Pilots.PilotProfile pilot;   // a local player's personal fighter (null for bots)
            public float damageDealt;
            public int kos;
            // spawn data (sent to online clients so they build the same roster)
            public MechLoadout loadout;
            public Vector3 spawnPos;
            public float spawnYaw, hpMult = 1f, scale = 1f;
            public MechBrawlNet.RemotePlayer remote;   // host: an online friend drives this robot
            public int ownerId = -1;                   // client: the online id of whoever drives it
        }

        private bool _pilotsPaid;
        private Text _rewardText;
        private float _rewardT;

        /// <summary>Local player <paramref name="slot"/>'s pilot loadout, or null (then a preset is used).</summary>
        private static IronFauna.Pilots.PilotProfile PilotFor(int slot) => IronFauna.Pilots.PilotStore.ForSlot(slot);

        private static Vector3 RingOutReturnSpot()
        {
            float a = Random.Range(0f, Mathf.PI * 2f), d = Random.Range(4f, 9f);
            Vector3 p = new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
            p.y = MechBoxer.TryGround(p + Vector3.up * 25f, out float gy) ? gy : ArenaTop;
            return p;
        }

        private Fighter FighterOf(MechRagdoll r)
        {
            if (r == null) return null;
            foreach (var f in _fighters) if (f.ragdoll == r) return f;
            return null;
        }

        /// <summary>End of a round: every local pilot earns SCRAP / XP for damage dealt, knockouts and the result.</summary>
        private void PayPilots()
        {
            if (_pilotsPaid) return;
            _pilotsPaid = true;
            var lines = new List<string>();
            int leagueCleared = (config.mode == BrawlGameMode.TournamentCampaign && _tournament != null && _tournament.IsFinalRound && _roundWon)
                ? _tournament.leagueIndex : -1;
            foreach (var f in _fighters)
            {
                if (f.pilot == null) continue;
                bool won = config.mode == BrawlGameMode.FreeForAll ? !f.out_ : _roundWon;
                if (f.remote != null)
                {
                    // an online friend's pilot lives on their PC: send them their numbers + any League clear!
                    if (NetHost)
                    {
                        float dmg = f.damageDealt; int kos = f.kos; int lc = won ? leagueCleared : -1;
                        _net.SendTo(f.remote, MechBrawlNet.PResult, w => { w.Write(dmg); w.Write(kos); w.Write(won); w.Write(lc); }, true);
                    }
                    continue;
                }
                string line = IronFauna.Pilots.PilotUpgrades.AwardMatch(f.pilot, f.damageDealt, f.kos, won);
                if (line != null) lines.Add(line);
            }
            if (lines.Count > 0 && _rewardText != null)
            {
                _rewardText.text = string.Join("\n", lines);
                _rewardT = 5f;
            }
        }

        private readonly List<Fighter> _fighters = new List<Fighter>();
        private readonly List<MechRagdoll> _ragdollList = new List<MechRagdoll>();
        private readonly List<Camera> _extraCameras = new List<Camera>();
        private readonly List<MechBrawlCamera> _playerCams = new List<MechBrawlCamera>();

        private MechLoadout _loadout;
        private Camera _camera;
        private Transform _arena;
        private BrawlHudExtras _hudExtras;
        // who last hit each fighter (for crediting knockouts to the player: multi-KO / spree callouts)
        private readonly Dictionary<MechRagdoll, (MechRagdoll by, float t)> _lastHitBy = new Dictionary<MechRagdoll, (MechRagdoll by, float t)>();
        private Text _banner, _moveLabel;
        private MechBoxerPlayerInput _input;
        private MechBrawlNet _net;
        private BrawlAnnouncer _announcer;
        private TournamentState _tournament;
        private TournamentBracketOverlay _bracketOverlay;
        private TournamentRepairBay _repairBay;
        private BrawlIntermission _intermission;
        private bool _inIntermission;
        private string _lastBannerText = "";
        private float _bannerT, _resetT = -1f, _targetT;
        private bool _roundWon;
        private float _savedFixedDt;

        public static MechBrawlMatch Begin(MechLoadout loadout, Camera camera, BrawlMatchConfig matchConfig = null)
        {
            foreach (var existing in FindObjectsByType<MechBrawlMatch>())
            {
                if (existing != null) Destroy(existing.gameObject);
            }
            var m = new GameObject("MechBrawlMatch").AddComponent<MechBrawlMatch>();
            m._loadout = loadout != null ? loadout.Clone() : MechLoadout.CreateWireframeStarter();
            m._camera = camera != null ? camera : Camera.main;
            if (matchConfig != null) m.config = matchConfig;
            m.Setup();
            return m;
        }

        private void Setup()
        {
            _savedFixedDt = Time.fixedDeltaTime;
            Time.fixedDeltaTime = 1f / 90f;   // ragdolls need a finer physics step
            BreakableProp.Shattered += OnShattered;
            FallingTree.TreeFelled += OnTreeFelled;
            if (_camera != null)
            {
                BoxingSfx.Attach(_camera.gameObject);
            }
            Running = true;
            // an online title-screen party lends its live connection, so the squad arrives in the waiting lobby together
            _net = IronFauna.Menu.Lobby.PartySession.LendNet(config);
            _netBorrowed = _net != null;
            if (_net == null) _net = gameObject.AddComponent<MechBrawlNet>();
            if (config.netRole == BrawlNetRole.Client) config.localPlayers = 1;
            if (config.netRole != BrawlNetRole.Offline)
            {
                HookNetwork();
                if (!_netBorrowed) _net.StartNetwork(config.netRole, config.joinCode);
            }
            _announcer = gameObject.AddComponent<BrawlAnnouncer>();
            _pause = gameObject.AddComponent<BrawlPauseMenu>();
            _pause.freezeTime = config.netRole == BrawlNetRole.Offline;   // online the fight goes on for everyone else
            _pause.allowRestart = config.netRole != BrawlNetRole.Client && config.mode != BrawlGameMode.TournamentCampaign;
            _pause.allowReturnToLobby = NetHost;
            _pause.onRestart = () => { if (_inIntermission) { _inIntermission = false; _intermission?.Hide(); } StartRound(); };
            _pause.onReturnToLobby = HostReturnToLobby;
            _pause.onQuitToMenu = Exit;
            BuildHud();
            if (NetHost || NetClient)
            {
                EnterLobby(NetHost);
            }
            else if (config.mode == BrawlGameMode.TournamentCampaign)
            {
                _tournament = new TournamentState();
                var p0 = PilotFor(0);
                if (p0 != null && p0.loadout != null) _loadout = p0.loadout.Clone();
                _tournament.GenerateNewBracket(_loadout, config.tournamentLeague, p0);
                _bracketOverlay = new TournamentBracketOverlay();
                _bracketOverlay.Build(transform);
                _repairBay = new TournamentRepairBay();
                _repairBay.Build(transform);
                ShowTournamentBracket();
            }
            else
            {
                StartRound();
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        // ------------------------------------------------------------------ round break + garage doors
        /// <summary>
        /// Offline brawl / squad / co-op: after each round, an intermission with the garage hub doors (owner 2026-11-29:
        /// "in between rounds you should be able to access the garage with shop, locker, forge, trade, coach and blk mkt").
        /// Online rounds keep rolling (the host would stall everyone).
        /// </summary>
        private void ShowIntermission()
        {
            if (_intermission == null)
            {
                _intermission = new BrawlIntermission();
                _intermission.Build(transform);
            }
            _inIntermission = true;
            if (_pause != null) _pause.lockCursorOnClose = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            MenuMusic.Play("brawl");
            string reward = _rewardText != null && _rewardT > 0f ? _rewardText.text.Replace("\n", "   ") : "";
            string next = config.mode == BrawlGameMode.CoopCampaign
                ? (_roundWon ? "NEXT ACT" : "RETRY ACT")
                : "NEXT ROUND";
            _intermission.Show(string.IsNullOrEmpty(_lastBannerText) ? "ROUND OVER" : _lastBannerText, reward, next, NextRoundFromIntermission, OpenGarageHub, Exit);
        }

        private void NextRoundFromIntermission()
        {
            _inIntermission = false;
            _intermission?.Hide();
            if (_pause != null) _pause.lockCursorOnClose = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            AdvanceCampaignAct();
            StartRound();
        }

        private void AdvanceCampaignAct()
        {
            if (config.mode != BrawlGameMode.CoopCampaign || !_roundWon) return;
            int best = PlayerPrefs.GetInt("IronFauna.CoopMaxAct", 0);
            int nextUnlocked = Mathf.Clamp(config.campaignAct + 1, 0, CampaignActStages.Length - 1);
            if (nextUnlocked > best) { PlayerPrefs.SetInt("IronFauna.CoopMaxAct", nextUnlocked); PlayerPrefs.Save(); }
            config.campaignAct = (config.campaignAct + 1) % CampaignActStages.Length;
            _roundWon = false;   // only advance once
        }

        /// <summary>Opens the garage on one hub screen (0 SHOP, 1 LOCKER, 2 FORGE, 3 TRADE, 4 COACH, 5 BLK MKT).</summary>
        private void OpenGarageHub(int hubScreen)
        {
            var menu = FindAnyObjectByType<IronFaunaMenuRoot>(FindObjectsInactive.Include);
            if (menu == null) return;
            int activePilot = IronFauna.Pilots.PilotStore.SlotPilotIndex(0);
            if (activePilot >= 0) IronFauna.Pilots.PilotStore.GaragePilotIndex = activePilot;
            _inLobbyGarage = true;
            _lobbyOverlay?.Hide();
            _bracketOverlay?.Hide();
            _repairBay?.Hide();
            _intermission?.Hide();
            bool tournament = config.mode == BrawlGameMode.TournamentCampaign && _tournament != null;
            string back = _inLobby ? "BACK TO LOBBY" : tournament ? "BACK TO BRACKET" : "BACK TO ROUND BREAK";
            string save = _inLobby ? "SAVE & LOBBY" : tournament ? "SAVE & BRACKET" : "SAVE & BACK";
            menu.OpenFromMatchAt(OnReturnedFromLobbyGarage, hubScreen, back, save);
        }

        private void RefreshTournamentBracketUi()
        {
            if (_bracketOverlay != null && _bracketOverlay.IsVisible && _tournament != null)
                ShowTournamentBracket(resetReadyCheck: false);
        }

        private void ShowTournamentBracket(bool resetReadyCheck = false)
        {
            if (_bracketOverlay == null || _tournament == null) return;
            MenuMusic.Play("tournament");   // the bracket between bouts used to be silent
            if (_pause != null) _pause.lockCursorOnClose = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (_repairBay != null) _repairBay.Hide();

            if (NetHost)
            {
                string oppName = _tournament.CurrentOpponent != null ? _tournament.CurrentOpponent.callsign : "RIVAL";
                string banner = $"READY UP FOR {_tournament.CurrentRoundName}  VS  {oppName}";
                if (resetReadyCheck) BeginNewReadyUpSequence(banner);
                else BroadcastLobbyState(banner);
            }

            var p0 = PilotFor(0);
            if (p0 != null && p0.loadout != null) _loadout = p0.loadout.Clone();
            _tournament.RefreshPlayerRank(p0, _loadout);

            var onlineRoster = NetHost && _net != null && _net.Players.Count > 0 ? BuildHostLobbyPlayers() : null;
            _bracketOverlay.Show(
                _tournament,
                Mathf.Clamp(config.localPlayers, 1, 4) + (NetHost && _net != null ? _net.Players.Count : 0),
                onFight: () => LaunchTournamentBout(false),
                onRematch: () => { _tournament.PrepareRematch(); LaunchTournamentBout(false); },
                onNewTournament: () =>
                {
                    var pp = PilotFor(0);
                    if (pp != null && pp.loadout != null) _loadout = pp.loadout.Clone();
                    _tournament.GenerateNewBracket(_loadout, _tournament.leagueIndex, pp);
                    ShowTournamentBracket(resetReadyCheck: true);
                },
                onMainMenu: Exit,
                onRepairBay: ShowRepairBay,
                onGarage: () => OpenLobbyGarage(false),
                onHub: OpenGarageHub,
                onlinePlayers: onlineRoster,
                onForceFight: () => LaunchTournamentBout(true),
                onNextLeague: () =>
                {
                    var pp = PilotFor(0);
                    if (pp != null && pp.loadout != null) _loadout = pp.loadout.Clone();
                    int nextL;
                    if (pp != null && pp.weightDivision > _tournament.weightDivision)
                    {
                        // Just beat Apex Championship & moved up to Middleweight / Heavyweight Division -> restart from L1!
                        nextL = 0;
                    }
                    else
                    {
                        nextL = Mathf.Clamp(_tournament.leagueIndex + 1, 0, LeagueProgression.LeagueCount - 1);
                    }
                    config.tournamentLeague = nextL;
                    _tournament.GenerateNewBracket(_loadout, nextL, pp);
                    ShowTournamentBracket(resetReadyCheck: true);
                });
        }

        private void ShowRepairBay()
        {
            if (_repairBay == null || _tournament == null) return;
            MenuMusic.Play("garage");
            if (_pause != null) _pause.lockCursorOnClose = false;
            if (_bracketOverlay != null) _bracketOverlay.Hide();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (NetHost) BroadcastLobbyState($"HOST IN REPAIR BAY — READY UP FOR {_tournament.CurrentRoundName}");
            _repairBay.Show(_tournament.garage, () => ShowTournamentBracket(resetReadyCheck: false));
        }

        private void LaunchTournamentBout(bool force = false)
        {
            if (NetHost && !force && !AllRemotePlayersReady())
            {
                HostPingUnreadyPlayers();
                return;
            }
            _hostWaitingBanner = "";
            if (_bracketOverlay != null) _bracketOverlay.Hide();
            if (_repairBay != null) _repairBay.Hide();
            if (_pause != null) _pause.lockCursorOnClose = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            StartRound();
        }

        // ------------------------------------------------------------------ round & campaign
        private void StartRound()
        {
            _lastHitBy.Clear();
            _pilotsPaid = false;
            ResetWrestlingState();
            foreach (var f in _fighters)
            {
                if (f.physGo != null) Destroy(f.physGo);
                if (f.ghostGo != null) Destroy(f.ghostGo);
            }
            _fighters.Clear();
            _ragdollList.Clear();
            _input = null;
            DiscardArena();

            if (config.mode == BrawlGameMode.CoopCampaign)
            {
                config.campaignAct = Mathf.Clamp(config.campaignAct, 0, CampaignActStages.Length - 1);
                config.stage = CampaignActStages[config.campaignAct];
            }
            else if (config.mode == BrawlGameMode.TournamentCampaign && _tournament != null)
            {
                config.stage = _tournament.CurrentStage;
            }

            BuildArena(config.stage);
            MenuMusic.PlayFight();   // a new hype track every round

            int localCount = Mathf.Clamp(config.localPlayers, 1, 4);
            SetupSplitScreenCameras(localCount);

            if (config.mode == BrawlGameMode.TournamentCampaign && _tournament != null)
            {
                SpawnTournamentBout(localCount);
                return;
            }

            var remotes = NetHost ? _net.Players : null;
            int remoteCount = remotes != null ? remotes.Count : 0;
            int total = Mathf.Min(8, Mathf.Max(config.totalFighters, Mathf.Max(2, localCount + remoteCount + 1)));
            int humanCount = localCount + remoteCount;
            int coopAllies = Mathf.Max(humanCount, 3);
            if (config.mode == BrawlGameMode.CoopCampaign)
            {
                int coopEnemies = Mathf.Clamp(4 + config.campaignAct / 2 + Mathf.Max(0, humanCount - 3), 4, 6);
                total = Mathf.Min(9, coopAllies + coopEnemies);
            }

            for (int i = 0; i < total; i++)
            {
                bool isLocalPlayer = i < localCount;
                var rp = !isLocalPlayer && remotes != null && i - localCount < remoteCount ? remotes[i - localCount] : null;
                int team = 0;
                bool isBoss = false;
                if (config.mode == BrawlGameMode.CoopCampaign)
                {
                    team = i < coopAllies ? 1 : 2;
                    isBoss = i == total - 1;
                }
                else if (config.mode == BrawlGameMode.TeamBrawl)
                {
                    team = (i < total / 2 || isLocalPlayer || rp != null) ? 1 : 2;
                }

                float ang = i * Mathf.PI * 2f / total;
                float spawnRadius = 10.5f;
                if (team == 1)
                {
                    ang = Mathf.Lerp(-0.7f, 0.7f, (i + 0.5f) / Mathf.Max(1f, total * 0.5f)) + Mathf.PI;
                }
                else if (team == 2)
                {
                    ang = Mathf.Lerp(-0.9f, 0.9f, (i - total * 0.4f + 0.5f) / Mathf.Max(1f, total * 0.6f));
                }

                Vector3 pos = new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang)) * spawnRadius;
                pos.y = MechBoxer.TryGround(pos + Vector3.up * 25f, out float gy) ? gy : ArenaTop;
                float yaw = ang * Mathf.Rad2Deg + 180f;

                MechLoadout l;
                string label;
                float hpMult = 1f;
                var pilot = isLocalPlayer ? PilotFor(i) : rp != null ? rp.pilot : null;
                if (rp != null)
                {
                    isBoss = false;
                    l = rp.pilot.loadout != null ? rp.pilot.loadout.Clone() : MechLoadout.Default();
                    label = rp.pilot.name;
                }
                else if (pilot != null)
                {
                    l = pilot.loadout.Clone();
                    if (l.visualMods == null) l.visualMods = new List<string>();
                    IronFauna.Pilots.PilotUpgrades.CollectVisualMods(pilot, l.visualMods);
                    label = localCount > 1 ? $"P{i + 1} {pilot.name}" : pilot.name;
                }
                else if (i == 0)
                {
                    l = _loadout.Clone();
                    label = localCount > 1 ? "P1" : "YOU";
                }
                else if (isLocalPlayer)
                {
                    l = MechLoadout.CreatePreset((i * 2) % MechLoadout.PresetCount, out string presetTitle, out _);
                    l.paintScheme = (_loadout.paintScheme + i) % IronFaunaPalette.PaintSchemes.Length;
                    label = $"P{i + 1}";
                }
                else if (isBoss)
                {
                    BuildCoopActBoss(config.campaignAct, out l, out label, out hpMult, out float? bossScale);
                    Camera playerCamB = null;
                    var bossSpawned = Spawn(label, l, pos, yaw, false, -1, team, true, hpMult, playerCamB, Mathf.Clamp(0.68f + config.campaignAct * 0.05f, 0.68f, 0.98f), bossScale);
                    ApplyBossBuffs(bossSpawned, config.campaignAct >= 6 ? 2 : 1);
                    _fighters.Add(bossSpawned);
                    _ragdollList.Add(bossSpawned.ragdoll);
                    continue;
                }
                else
                {
                    int presetIdx = SelectPresetForSlot(i, team);
                    l = MechLoadout.CreatePreset(presetIdx, out string presetName, out _);
                    // Dynamically rank-match every FFA / Squad / Co-op bot around YOUR bot's live Power Rating!
                    var myRank = MechRankSystem.EvaluatePilot(PilotFor(0), _loadout);
                    int baseBotPwr = config.mode == BrawlGameMode.CoopCampaign
                        ? Mathf.Max(myRank.powerRating, config.campaignAct * 240)
                        : myRank.powerRating;
                    int targetPwr = Mathf.Max(0, baseBotPwr + ((i % 3) - 1) * 40);
                    MechRankSystem.ConfigureBotForTargetPower(targetPwr, false, out int armorSlots, out int botAiTier, out float botSkill, out float botHp, out var botMods);
                    LeagueProgression.ApplyArmorCoverage(l, armorSlots, i * 13 + presetIdx);
                    if (botMods != null && botMods.Count > 0) l.visualMods.AddRange(botMods);
                    var botRank = MechRankSystem.EvaluateBot(l, l.visualMods, botAiTier, 0);
                    string shortTitle = presetName.Split(' ')[0];
                    label = team == 1 ? $"ALLY {shortTitle} [{botRank.letter}]" : $"{shortTitle} {i} [{botRank.letter}]";
                    hpMult = config.mode == BrawlGameMode.CoopCampaign ? Mathf.Max(botHp, 0.80f + config.campaignAct * 0.12f) : botHp;
                    var botSpawned = Spawn(label, l, pos, yaw, false, -1, team, false, hpMult, null, botSkill, null, botAiTier);
                    _fighters.Add(botSpawned);
                    _ragdollList.Add(botSpawned.ragdoll);
                    continue;
                }

                Camera playerCam = isLocalPlayer && i < _playerCams.Count ? _playerCams[i].GetComponent<Camera>() : null;
                var spawned = Spawn(label, l, pos, yaw, isLocalPlayer, isLocalPlayer ? i : -1, team, isBoss, hpMult, playerCam);
                if (pilot != null)
                {
                    spawned.pilot = pilot;
                    IronFauna.Pilots.PilotUpgrades.ApplyToFighter(pilot, spawned.ragdoll);
                }
                if (rp != null)
                {
                    spawned.remote = rp;
                    var ai = spawned.ghost.GetComponent<MechBoxerAI>();
                    if (ai != null) ai.enabled = false;   // the friend's input drives it
                }
                _fighters.Add(spawned);
                _ragdollList.Add(spawned.ragdoll);
                if (isLocalPlayer && i < _playerCams.Count)
                {
                    _playerCams[i].player = spawned.ragdoll;
                    _playerCams[i].Snap();
                }
            }

            Retarget();
            if (NetHost) BroadcastSetup();
            if (config.mode == BrawlGameMode.CoopCampaign)
            {
                string actTitle = CampaignActTitles[config.campaignAct];
                Banner(actTitle, 2.2f);
                if (_announcer != null) _announcer.OnRoundStart(config.stage, config.mode, actTitle);
            }
            else
            {
                Banner(BrawlTerrain.StageName(config.stage), 1.6f);
                if (_announcer != null) _announcer.OnRoundStart(config.stage, config.mode, "");
            }
        }

        private static void BuildCoopActBoss(int act, out MechLoadout l, out string label, out float hpMult, out float? scale)
        {
            switch (act)
            {
                case 0:
                    l = MechLoadout.CreatePreset(3, out _, out _); l.paintScheme = 6;
                    l.visualMods.Add("spikes"); l.visualMods.Add("frame");
                    label = "SCRAP KING [ACT I BOSS]"; hpMult = 1.35f; scale = 1.18f;
                    break;
                case 1:
                    l = MechLoadout.CreatePreset(8, out _, out _); l.paintScheme = 1;
                    l.visualMods.Add("lead"); l.visualMods.Add("knuckle");
                    label = "MESA CRUSHER [ACT II BOSS]"; hpMult = 1.45f; scale = 1.22f;
                    break;
                case 2:
                    l = MechLoadout.CreatePreset(7, out _, out _); l.paintScheme = 4;
                    l.visualMods.Add("breaker"); l.visualMods.Add("gyro");
                    label = "TIMBER COLOSSUS [ACT III BOSS]"; hpMult = 1.55f; scale = 1.24f;
                    break;
                case 3:
                    l = MechLoadout.CreatePreset(5, out _, out _); l.paintScheme = 2;
                    l.visualMods.Add("plating"); l.visualMods.Add("anchors");
                    label = "FROST JUGGERNAUT [ACT IV BOSS]"; hpMult = 1.65f; scale = 1.26f;
                    break;
                case 4:
                    l = MechLoadout.CreatePreset(6, out _, out _); l.paintScheme = 5;
                    l.visualMods.Add("overclock"); l.visualMods.Add("nitro");
                    label = "NEON ENFORCER [ACT V BOSS]"; hpMult = 1.75f; scale = 1.28f;
                    break;
                case 5:
                    l = MechLoadout.CreatePreset(2, out _, out _); l.paintScheme = 0;
                    l.visualMods.Add("plating"); l.visualMods.Add("lead"); l.visualMods.Add("vamp");
                    label = "CRUCIBLE ANVIL [ACT VI BOSS]"; hpMult = 1.90f; scale = 1.32f;
                    break;
                default:
                    l = MechLoadout.CreatePreset(2, out _, out _); l.paintScheme = 0;
                    l.visualMods.Add("overclock"); l.visualMods.Add("plating"); l.visualMods.Add("spikes"); l.visualMods.Add("berserk");
                    label = "ORBITAL APEX [FINAL BOSS]"; hpMult = 2.15f; scale = 1.38f;
                    break;
            }
        }

        private int SelectPresetForSlot(int slot, int team)
        {
            if (config.mode == BrawlGameMode.CoopCampaign && team == 2)
            {
                switch (config.campaignAct)
                {
                    case 0: return (slot % 2 == 0) ? 1 : 4; // Act I: Scrapyard Light Strikers
                    case 1: return (slot % 2 == 0) ? 3 : 7; // Act II: Mesa Clinch & Jiu-Jitsu
                    case 2: return (slot % 2 == 0) ? 4 : 9; // Act III: Redwood Agility & Counters
                    case 3: return (slot % 2 == 0) ? 6 : 9; // Act IV: Glacier Precision & Tank
                    case 4: return (slot % 2 == 0) ? 6 : 7; // Act V: Neo-Metro Cyber Boxers
                    case 5: return (slot % 2 == 0) ? 2 : 5; // Act VI: Foundry Heavyweights
                    default: return (slot + 2) % MechLoadout.PresetCount; // Act VII: Elite Mix
                }
            }
            return (slot * 3 + 1) % MechLoadout.PresetCount;
        }

        private void SetupSplitScreenCameras(int localCount)
        {
            foreach (var c in _extraCameras)
            {
                if (c != null) Destroy(c.gameObject);
            }
            _extraCameras.Clear();
            _playerCams.Clear();

            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return;

            for (int i = 0; i < localCount; i++)
            {
                Camera cam;
                if (i == 0)
                {
                    cam = _camera;
                }
                else
                {
                    var camGo = new GameObject($"SplitScreenCam_P{i + 1}");
                    camGo.transform.SetParent(transform, false);
                    cam = camGo.AddComponent<Camera>();
                    var urp = cam.GetUniversalAdditionalCameraData();
                    urp.renderPostProcessing = true;
                    _extraCameras.Add(cam);
                }

                cam.fieldOfView = 48f;
                cam.farClipPlane = 1200f;   // stage backdrops reach ~1 km
                cam.clearFlags = RenderSettings.skybox != null ? CameraClearFlags.Skybox : cam.clearFlags;
                cam.rect = ViewportRect(i, localCount);
                var brawlCam = cam.GetComponent<MechBrawlCamera>();
                if (brawlCam == null) brawlCam = cam.gameObject.AddComponent<MechBrawlCamera>();
                brawlCam.playerIndex = i;
                _playerCams.Add(brawlCam);
            }
        }

        private static Rect ViewportRect(int index, int count)
        {
            if (count <= 1) return new Rect(0f, 0f, 1f, 1f);
            if (count == 2) return index == 0 ? new Rect(0f, 0f, 0.5f, 1f) : new Rect(0.5f, 0f, 0.5f, 1f);
            switch (index)
            {
                case 0: return new Rect(0f, 0.5f, 0.5f, 0.5f);
                case 1: return new Rect(0.5f, 0.5f, 0.5f, 0.5f);
                case 2: return new Rect(0f, 0f, 0.5f, 0.5f);
                default: return new Rect(0.5f, 0f, 0.5f, 0.5f);
            }
        }

        private void SpawnTournamentBout(int localCount)
        {
            var opp = _tournament.CurrentOpponent;
            var remotes = NetHost ? _net.Players : null;
            int remoteCount = remotes != null ? remotes.Count : 0;
            int teamSize = localCount + remoteCount;
            float faceOffRadius = teamSize > 1 ? 8.5f : 6.8f;

            // Team 1: Player (and local co-op / online friends if > 1)
            for (int i = 0; i < teamSize; i++)
            {
                bool isLocalPlayer = i < localCount;
                var rp = !isLocalPlayer && remotes != null ? remotes[i - localCount] : null;
                float lat = teamSize == 1 ? 0f : Mathf.Lerp(-3.2f, 3.2f, i / (float)(teamSize - 1));
                Vector3 pos = new Vector3(lat, 0f, -faceOffRadius);
                pos.y = MechBoxer.TryGround(pos + Vector3.up * 25f, out float gy) ? gy : ArenaTop;

                MechLoadout l;
                string label;
                var pilot = isLocalPlayer ? PilotFor(i) : rp != null ? rp.pilot : null;
                if (rp != null)
                {
                    l = rp.pilot != null && rp.pilot.loadout != null ? rp.pilot.loadout.Clone() : MechLoadout.Default();
                    label = rp.pilot != null ? rp.pilot.name : $"FRIEND {rp.id}";
                }
                else if (pilot != null)
                {
                    l = pilot.loadout.Clone();
                    if (l.visualMods == null) l.visualMods = new List<string>();
                    IronFauna.Pilots.PilotUpgrades.CollectVisualMods(pilot, l.visualMods);
                    label = teamSize > 1 ? $"P{i + 1} {pilot.name}" : pilot.name;
                }
                else if (i == 0)
                {
                    l = _loadout.Clone();
                    label = teamSize > 1 ? "P1" : "YOU";
                }
                else
                {
                    l = MechLoadout.CreatePreset((i * 2) % MechLoadout.PresetCount, out _, out _);
                    l.paintScheme = (_loadout.paintScheme + i) % IronFaunaPalette.PaintSchemes.Length;
                    label = $"P{i + 1}";
                }
                if (i == 0 && _tournament != null)
                {
                    if (l.visualMods == null) l.visualMods = new List<string>();
                    _tournament.garage.AppendOwnedModIds(l.visualMods);
                }

                Camera playerCam = isLocalPlayer && i < _playerCams.Count ? _playerCams[i].GetComponent<Camera>() : null;
                var spawned = Spawn(label, l, pos, 0f, isLocalPlayer, isLocalPlayer ? i : -1, 1, false, 1f, playerCam);
                if (pilot != null)
                {
                    spawned.pilot = pilot;
                    IronFauna.Pilots.PilotUpgrades.ApplyToFighter(pilot, spawned.ragdoll);   // permanent pilot upgrades first
                }
                if (rp != null)
                {
                    spawned.remote = rp;
                    var ai = spawned.ghost.GetComponent<MechBoxerAI>();
                    if (ai != null) ai.enabled = false;
                }
                if (i == 0) _tournament.garage.ApplyToFighter(spawned.ragdoll);   // mods + damage carried from earlier bouts
                _fighters.Add(spawned);
                _ragdollList.Add(spawned.ragdoll);
                if (isLocalPlayer && i < _playerCams.Count)
                {
                    _playerCams[i].player = spawned.ragdoll;
                    _playerCams[i].Snap();
                }
            }

            // Team 2: Tournament Rival (plus tag partners if teamSize > 1)
            for (int i = 0; i < teamSize; i++)
            {
                float lat = teamSize == 1 ? 0f : Mathf.Lerp(-3.2f, 3.2f, i / (float)(teamSize - 1));
                Vector3 pos = new Vector3(lat, 0f, faceOffRadius);
                pos.y = MechBoxer.TryGround(pos + Vector3.up * 25f, out float gy) ? gy : ArenaTop;

                MechLoadout rl;
                string rLabel;
                bool rBoss = false;
                float rHp = 1f;
                float rSkill = 0.6f;

                if (i == 0 && opp != null)
                {
                    rl = opp.BuildLoadout(_loadout);
                    rLabel = opp.bossTier == 2 ? $"{opp.callsign} [GRAND MASTER]" : opp.bossTier == 1 ? $"{opp.callsign} [MINI-BOSS]" : opp.callsign;
                    rBoss = opp.isBoss;
                    rHp = opp.hpMult;
                    rSkill = opp.skill;
                }
                else
                {
                    int partnerPreset = ((opp != null ? opp.presetIndex : 1) + i + 2) % MechLoadout.PresetCount;
                    rl = MechLoadout.CreatePreset(partnerPreset, out string pName, out _);
                    if (opp != null) LeagueProgression.ApplyArmorCoverage(rl, opp.armorSlots, i * 11 + partnerPreset);
                    rLabel = pName.Split(' ')[0] + " TAG";
                    rHp = opp != null ? Mathf.Max(0.9f, opp.hpMult * 0.85f) : 0.95f;
                    rSkill = opp != null ? Mathf.Clamp(opp.skill - 0.08f, 0.42f, 0.80f) : 0.55f;
                }

                int tier = i == 0 && opp != null ? opp.bossTier : 0;
                float? bossScale = tier == 2 ? 1.38f : tier == 1 ? 1.26f : (float?)null;
                int aiTier = opp != null ? opp.aiMoveTier : Mathf.Clamp(_tournament.leagueIndex, 0, 4);
                var rival = Spawn(rLabel, rl, pos, 180f, false, -1, 2, rBoss, rHp, null, rSkill, bossScale, aiTier);
                if (tier > 0) ApplyBossBuffs(rival, tier);
                _fighters.Add(rival);
                _ragdollList.Add(rival.ragdoll);
            }

            Retarget();
            if (NetHost) BroadcastSetup();
            string oppName = opp != null ? opp.callsign : "RIVAL";
            string oppStyle = opp != null ? opp.styleTitle : "CONTENDER";
            Banner($"{_tournament.CurrentRoundName} · VS {oppName}", 2.4f);
            if (_announcer != null)
            {
                _announcer.OnTournamentBoutStart(_tournament.currentRound, _tournament.CurrentRoundName, oppName, oppStyle, config.stage, opp != null ? opp.bossTier : 0);
            }
        }

        /// <summary>
        /// Tournament bosses on top of their hull multiplier and AI skill. Mini-boss (round 5): harder hits, more poise,
        /// tougher limbs. Grand Master (round 10): a very hard final boss - brutal fast strikes, near-endless stamina,
        /// iron limbs, very hard to stagger, shrugs off knockback.
        /// </summary>
        private static void ApplyBossBuffs(Fighter f, int tier)
        {
            var r = f.ragdoll;
            var g = f.ghost;
            if (r == null || g == null) return;
            if (tier >= 2)
            {
                g.damageScale *= 1.4f;
                g.strikeSpeedScale *= 1.15f;
                g.staminaRegen *= 1.8f;
                g.maxSpeed *= 1.1f;
                g.sprintSpeed *= 1.1f;
                r.poiseMax *= 1.8f;
                r.knockbackScale *= 0.6f;
                r.ScaleLimbHealth(1.8f);
            }
            else
            {
                g.damageScale *= 1.18f;
                g.staminaRegen *= 1.25f;
                r.poiseMax *= 1.35f;
                r.knockbackScale *= 0.8f;
                r.ScaleLimbHealth(1.35f);
            }
        }

        private Fighter Spawn(string name, MechLoadout l, Vector3 pos, float yaw, bool player, int localPlayerIdx, int team, bool isBoss, float hpMult, Camera playerCam, float? customAiSkill = null, float? scaleOverride = null, int aiMoveTier = -1)
        {
            var f = new Fighter { name = name, player = player, localPlayerIndex = localPlayerIdx, team = team, isBoss = isBoss };
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            float scale = scaleOverride ?? (isBoss ? 1.24f : 1f);
            f.loadout = l.Clone();
            f.spawnPos = pos;
            f.spawnYaw = yaw;
            f.hpMult = hpMult;
            f.scale = scale;

            f.ghostGo = new GameObject(name + "_Ghost");
            f.ghostGo.transform.SetPositionAndRotation(pos, rot);
            f.ghostGo.transform.localScale = Vector3.one * scale;
            var gb = f.ghostGo.AddComponent<MechClamshellBuilder>();
            gb.buildOnStart = false;
            gb.ApplyLoadout(l);
            gb.legPose = LegPosePreset.Pose1_HumanLeg;
            gb.RebuildMech();
            var gait = f.ghostGo.AddComponent<IronFauna.Gameplay.MechGaitAnimator>();
            if (player)
            {
                gait.dustScale = 1f;
                gait.Footfall += (at, strength) =>
                {
                    BoxingFeel.Shake(0.05f * strength);
                    BoxingSfx.Footstep(l.legWeight == MechWeightClass.Heavy ? 1f : l.legWeight == MechWeightClass.Light ? 0.15f : 0.55f, strength * 0.55f);
                };
            }
            else
            {
                gait.Footfall += (at, strength) =>
                {
                    if (_camera != null && Vector3.SqrMagnitude(at - _camera.transform.position) < 22f * 22f)
                        BoxingSfx.Footstep(l.legWeight == MechWeightClass.Heavy ? 1f : 0.45f, strength * 0.22f);
                };
            }
            f.ghost = f.ghostGo.AddComponent<MechBoxer>();
            f.ghost.followGround = true;
            f.ghost.ringHalfSize = ArenaHalf + 30f;
            f.ghost.arenaRadius = BrawlTerrain.WallRadius(IslandRadius) - 1.5f;   // standing robots stop at the wall
            f.ghost.minDistance = 2.3f;
            if (player)
            {
                var inp = f.ghostGo.AddComponent<MechBoxerPlayerInput>();
                inp.playerIndex = Mathf.Max(0, localPlayerIdx);
                if (localPlayerIdx == 0) inp.externalSpecialControl = true;
                if (playerCam != null) f.ghost.moveReference = playerCam.transform;
                f.ghost.lockOn = false;
            }
            else
            {
                var ai = f.ghostGo.AddComponent<MechBoxerAI>();
                int defaultLeague = config.mode == BrawlGameMode.CoopCampaign
                    ? Mathf.Clamp(config.campaignAct / 2, 0, 4)
                    : LeagueProgression.ActiveLeagueIndex(PilotFor(0));
                ai.moveTier = aiMoveTier >= 0 ? Mathf.Clamp(aiMoveTier, 0, 4) : (isBoss ? Mathf.Min(4, defaultLeague + 1) : defaultLeague);
                float leagueSkill = Mathf.Lerp(0.24f, 0.84f, ai.moveTier / 4f);
                ai.skill = customAiSkill.HasValue
                    ? customAiSkill.Value
                    : isBoss ? Mathf.Clamp(leagueSkill + 0.16f, 0.45f, 0.96f)
                    : Mathf.Clamp(leagueSkill + Random.Range(-0.04f, 0.06f), 0.20f, 0.88f);
                ai.edgeHalfSize = IslandRadius * 0.6f;
            }

            f.physGo = new GameObject(name);
            f.physGo.transform.SetPositionAndRotation(pos, rot);
            f.physGo.transform.localScale = Vector3.one * scale;
            var pb = f.physGo.AddComponent<MechClamshellBuilder>();
            pb.buildOnStart = false;
            pb.ApplyLoadout(l);
            pb.legPose = LegPosePreset.Pose1_HumanLeg;
            pb.RebuildMech();
            f.ragdoll = f.physGo.AddComponent<MechRagdoll>();
            f.ragdoll.team = team;
            f.ragdoll.Build(pb, f.ghost);
            f.ragdoll.ApplyLoadoutStats(l, hpMult);
            f.weightTag = f.ragdoll.weightLabel;
            f.ragdoll.Hit += OnHit;
            f.ragdoll.ArmorShed += (who, at) => BoxingSfx.Clank(0.3f);
            f.ragdoll.KnockedOut += who => { if (who == _fighters[0].ragdoll) Banner("K.O.", 2.5f, false); };
            f.ragdoll.GrappleEvent += OnGrapple;
            f.ragdoll.CombatCue += OnCombatCue;
            if (player) f.ghost.CombatCue += (who, cue) => { if (cue == "EXHAUSTED") SpawnPopup(who.ChestPoint() + Vector3.up * 1.2f, "EXHAUSTED", IronFaunaPalette.CrimsonFront, 24); };
            f.ragdoll.LimbRipped += (who, limb) =>
            {
                if (_announcer != null && who.ghost != null)
                {
                    _announcer.OnLimbRipped(f.name, limb, who.ghost.LegsLeft, who.ghost.ArmsLeft);
                }
            };
            f.ghost.PunchThrown += (who, power) => { if (player) BoxingSfx.Whoosh(power); };
            return f;
        }

        private int _arenaSeed;

        /// <summary>
        /// Removes last round's arena right away. Destroy() only happens at the end of the frame, and the new arena's scenery
        /// used to land on the old ground and rocks still in the scene: that was the "floating objects" on later rounds.
        /// </summary>
        private void DiscardArena()
        {
            if (_arena == null) return;
            _arena.gameObject.SetActive(false);
            Destroy(_arena.gameObject);
            _arena = null;
            BrawlTerrain.ActiveGround = null;
        }

        private bool _coachesPending;

        /// <summary>
        /// A coach booth per robot outside the wall (owner 2026-11-29): RC transmitter, VR headset or mocap rig by the
        /// pilot's level and upgrades (bots: AI skill, bosses get the rig). Runs the frame after a round is built so every
        /// path (brawl, campaign, tournament bout, online client) has its roster and pilots in place.
        /// </summary>
        private void SpawnCoaches()
        {
            if (_arena == null) return;
            var coaches = new List<FightCoach>();
            int n = 0;
            foreach (var f in _fighters)
            {
                if (f.ragdoll == null || f.ghost == null || n >= 8) continue;
                FightCoach.Gear gear;
                if (f.pilot != null)
                {
                    int tiers = 0;
                    if (f.pilot.upgrades != null) foreach (int u in f.pilot.upgrades) tiers += u;
                    gear = FightCoach.GearFor(f.pilot.Level, tiers);
                }
                else
                {
                    var ai = f.ghostGo != null ? f.ghostGo.GetComponent<MechBoxerAI>() : null;
                    gear = FightCoach.GearForBot(ai != null ? ai.skill : (f.player ? 0.5f : 0.6f), f.isBoss);
                }
                Vector3 sp = f.spawnPos;
                float bearing = sp.sqrMagnitude > 0.5f ? Mathf.Atan2(sp.z, sp.x) : n * Mathf.PI * 2f / Mathf.Max(1, _fighters.Count);
                Color suit = IronFaunaPalette.CoachSuits[n % IronFaunaPalette.CoachSuits.Length];
                if (f.pilot != null && f.pilot.coachSuit >= 0) suit = IronFaunaPalette.CoachSuits[f.pilot.coachSuit % IronFaunaPalette.CoachSuits.Length];
                Color accent = f.team == 2 ? IronFaunaPalette.CrimsonFront : f.player || f.team == 1 ? IronFaunaPalette.CyanEnergy : IronFaunaPalette.HazardYellow;
                string label = string.IsNullOrEmpty(f.name) ? "COACH" : f.name.ToUpperInvariant();
                CoachOutfit outfit;
                if (f.pilot != null) outfit = CoachWardrobe.Resolve(f.pilot);
                else
                {
                    var bai = f.ghostGo != null ? f.ghostGo.GetComponent<MechBoxerAI>() : null;
                    outfit = FightCoach.OutfitForBot(label + n, bai != null ? bai.skill : 0.5f, f.isBoss);
                }
                coaches.Add(FightCoach.Spawn(_arena, config.stage, IslandRadius, ArenaTop, f.ragdoll, f.ghost, gear, suit, accent, label, bearing, outfit));
                n++;
            }
            foreach (var c in coaches)
                foreach (var f in _fighters)
                    c.Watch(f.ragdoll);
        }

        private void BuildArena(BrawlStageId stage, int? fixedSeed = null)
        {
            _coachesPending = true;
            BrawlStageLook.Release();
            _arena = new GameObject("BrawlArena").transform;
            _arena.SetParent(transform, false);
            int seed = fixedSeed ?? Random.Range(0, 100000);
            _arenaSeed = seed;
            Random.InitState(seed);   // online clients rebuild the same arena from the same seed
            BrawlTerrain.Build(_arena, ArenaTop, IslandRadius, seed, stage);
            Physics.SyncTransforms();
            BrawlTerrain.PopulateDestructibles(_arena, stage, seed + 7);

            BrawlStageLook.Dress(_arena, stage, ArenaTop, IslandRadius, seed + 13);
            BrawlTerrain.BuildArenaWall(_arena, ArenaTop, IslandRadius, seed, stage);   // last, so no scenery lands on it
            Physics.SyncTransforms();
            foreach (var l in FindObjectsByType<Light>())
                if (!l.transform.IsChildOf(transform)) l.enabled = false;
            var cams = new List<Camera>();
            foreach (var pc in _playerCams) if (pc != null && pc.GetComponent<Camera>() != null) cams.Add(pc.GetComponent<Camera>());
            if (_camera != null) cams.Add(_camera);
            BrawlStageLook.ApplyLighting(_arena, stage, cams, ArenaTop);
            BrawlStageLook.CaptureReflections(_arena, ArenaTop);
        }

        // ------------------------------------------------------------------ hud
        private void BuildHud()
        {
            MenuUI.EnsureEventSystem();
            var canvas = MenuUI.CreateCanvas("BrawlHud", 5);
            canvas.transform.SetParent(transform, false);
            Transform root = canvas.transform;
            _hudRoot = root as RectTransform;

            // 1-2. (top-left player card and top-right roster removed, owner 2026-11-22: HP now floats over each robot's head
            //      with your stamina under your own bar, and the robot damage outlines sit top-left; see BrawlHudExtras)

            // 3. Upper-Center Match Callout Banner (positioned above the fighters so it never occludes combat!)
            // pilot rewards toast (end of round): "+340 SCRAP  //  LEVEL 4!"
            _rewardText = MenuUI.Label(root, "", 26, IronFaunaPalette.HazardYellow, TextAnchor.MiddleCenter, FontStyle.Bold);
            MenuUI.Place(_rewardText.rectTransform, new Vector2(0.25f, 0.56f), new Vector2(0.75f, 0.70f), Vector2.zero, Vector2.zero);
            _rewardText.gameObject.SetActive(false);

            _netStatus = MenuUI.Label(root, "", 22, IronFaunaPalette.UiAccent, TextAnchor.UpperCenter, FontStyle.Bold);
            MenuUI.Place(_netStatus.rectTransform, new Vector2(0.25f, 1f), new Vector2(0.75f, 1f), new Vector2(0f, -92f), new Vector2(0f, -60f));
            _netStatus.gameObject.SetActive(false);

            var rosterPanel = MenuUI.Panel(root, "OnlineRosterPanel", IronFaunaPalette.WithAlpha(IronFaunaPalette.UiPanel, 0.80f));
            MenuUI.Place(rosterPanel.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-360f, -240f), new Vector2(-24f, -24f));
            var rosterRule = MenuUI.Panel(rosterPanel.transform, "RosterAccent", IronFaunaPalette.CyanEnergy);
            MenuUI.Place(rosterRule.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -3f), Vector2.zero);
            _onlineRosterText = MenuUI.Label(rosterPanel.transform, "", 16, IronFaunaPalette.UiText, TextAnchor.UpperLeft, FontStyle.Bold);
            MenuUI.Place(_onlineRosterText.rectTransform, Vector2.zero, Vector2.one, new Vector2(12f, 10f), new Vector2(-12f, -10f));
            _onlineRosterPanel = rosterPanel.gameObject;
            _onlineRosterPanel.SetActive(false);

            _netToastText = MenuUI.Label(root, "", 24, IronFaunaPalette.CyanEnergy, TextAnchor.MiddleCenter, FontStyle.Bold);
            MenuUI.Place(_netToastText.rectTransform, new Vector2(0.24f, 0.85f), new Vector2(0.76f, 0.92f), Vector2.zero, Vector2.zero);
            _netToastText.gameObject.SetActive(false);

            _banner = MenuUI.Label(root, "", 68, IronFaunaPalette.HazardYellow, TextAnchor.MiddleCenter, FontStyle.Bold);
            MenuUI.Place(_banner.rectTransform, new Vector2(0.24f, 0.72f), new Vector2(0.76f, 0.86f), Vector2.zero, Vector2.zero);

            // 4. (controls ribbon removed: the live keyboard diagram in BrawlHudExtras shows every control)

            // 5. Bottom-Right Framed Martial-Arts Special Selector Card
            var movePanel = MenuUI.Panel(root, "SpecialPanel", IronFaunaPalette.WithAlpha(IronFaunaPalette.UiPanel, 0.88f));
            // sits above the live keyboard diagram (bottom-left corner)
            MenuUI.Place(movePanel.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(30f, 282f), new Vector2(497f, 420f));
            var moveStripe = MenuUI.Panel(movePanel.transform, "MoveStripe", IronFaunaPalette.HazardYellow);
            MenuUI.Place(moveStripe.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(6f, 0f));
            var moveTop = MenuUI.Panel(movePanel.transform, "MoveTopRule", IronFaunaPalette.UiSelect);
            MenuUI.Place(moveTop.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -4f), Vector2.zero);
            _moveLabel = MenuUI.Label(movePanel.transform, "", 26, IronFaunaPalette.UiText, TextAnchor.MiddleCenter, FontStyle.Bold);
            _moveLabel.supportRichText = true;
            MenuUI.Fill(_moveLabel.rectTransform);

            // 6. Top-Center Ringside Announcer Broadcast Bar
            if (_announcer != null) _announcer.BuildUi(root);

            // 6b. Live keyboard diagram, robot damage outlines (you + target), overhead health bars
            _hudExtras = new BrawlHudExtras();
            _hudExtras.Build(root);

            // 6c. 4-Slot Custom Special Menu Bar + Wrestling 1-2-3 Pinfall Overlay
            BuildSpecialBarHud(root);
        }

        private void TickHudExtras()
        {
            if (_hudExtras == null) return;
            MechRagdoll me = null, target = null;
            if (_fighters.Count > 0 && _fighters[0].ragdoll != null)
            {
                me = (_fighters[0].out_ && _playerCams.Count > 0 && _playerCams[0] != null && _playerCams[0].player != null)
                    ? _playerCams[0].player
                    : _fighters[0].ragdoll;
            }
            if (_playerCams.Count > 0 && _playerCams[0] != null) target = _playerCams[0].target;
            var others = new List<(MechRagdoll r, string name, int team, bool out_)>(_fighters.Count);
            foreach (var f in _fighters) others.Add((f.ragdoll, f.name, f.team, f.out_));
            _hudExtras.Tick(me, target, others, _camera != null ? _camera : Camera.main);
        }

        private void UpdateMoveLabel()
        {
            UpdateUnifiedAbilityScrollHud();
        }

        private void Banner(string text, float seconds, bool broadcast = true)
        {
            if (broadcast && NetHost && _net.Players.Count > 0)
                _net.SendToAll(MechBrawlNet.PBanner, w => { w.Write(text ?? ""); w.Write(seconds); }, true);
            _lastBannerText = text ?? "";
            if (_banner == null) return;
            _banner.text = text;
            _bannerT = seconds;
        }

        // ------------------------------------------------------------------ feel
        private string FighterName(MechRagdoll r)
        {
            if (r == null) return "ARENA HAZARD";
            foreach (var f in _fighters) if (f.ragdoll == r) return f.name;
            return "MECH";
        }

        private struct FloatingPopup
        {
            public RectTransform rt;
            public Text text;
            public Vector3 worldPos;
            public float age;
            public float duration;
        }

        private readonly List<FloatingPopup> _popups = new List<FloatingPopup>();
        private RectTransform _hudRoot;

        private void SpawnPopup(Vector3 worldPos, string label, Color color, int fontSize = 26)
        {
            if (_hudRoot == null) return;
            int nearby = 0;
            for (int i = 0; i < _popups.Count; i++)
            {
                if (_popups[i].age < 0.45f && (_popups[i].worldPos - worldPos).sqrMagnitude < 4.5f) nearby++;
            }
            var txt = MenuUI.Label(_hudRoot, label, fontSize, color, TextAnchor.MiddleCenter, FontStyle.Bold);
            txt.rectTransform.sizeDelta = new Vector2(360f, 60f);
            _popups.Add(new FloatingPopup
            {
                rt = txt.rectTransform,
                text = txt,
                worldPos = worldPos + Vector3.up * (0.65f + nearby * 0.65f),
                age = 0f,
                duration = 0.85f,
            });
        }

        private void TickPopups(float dt)
        {
            var cam = _camera != null ? _camera : Camera.main;
            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                var p = _popups[i];
                p.age += dt;
                if (p.age >= p.duration || p.rt == null || cam == null)
                {
                    if (p.rt != null) Destroy(p.rt.gameObject);
                    _popups.RemoveAt(i);
                    continue;
                }
                p.worldPos += Vector3.up * (1.8f * dt);
                Vector3 vp = cam.WorldToViewportPoint(p.worldPos);
                if (vp.z <= 0f)
                {
                    p.text.enabled = false;
                }
                else
                {
                    p.text.enabled = true;
                    p.rt.anchorMin = p.rt.anchorMax = new Vector2(vp.x, vp.y);
                    p.rt.anchoredPosition = Vector2.zero;
                    float a = 1f - Mathf.Clamp01((p.age - p.duration * 0.45f) / (p.duration * 0.55f));
                    var c = p.text.color;
                    c.a = a;
                    p.text.color = c;
                }
                _popups[i] = p;
            }
        }

        private void OnHit(MechRagdoll victim, MechRagdoll attacker, Vector3 point, float damage, float power, bool ripped)
        {
            var me = _fighters.Count > 0 ? _fighters[0].ragdoll : null;
            bool mine = victim == me || attacker == me;
            if (NetHost && _net.Players.Count > 0 && victim != null)
            {
                int vi = _ragdollList.IndexOf(victim), ai = attacker != null ? _ragdollList.IndexOf(attacker) : -1;
                _net.SendToAll(MechBrawlNet.PHit, w =>
                {
                    w.Write((sbyte)vi); w.Write((sbyte)ai);
                    w.Write(point.x); w.Write(point.y); w.Write(point.z);
                    w.Write(damage); w.Write(power); w.Write(ripped);
                }, false);
            }
            if (victim != null && attacker != null && attacker != victim)
            {
                _lastHitBy[victim] = (attacker, Time.time);
                var af = FighterOf(attacker);
                if (af != null && af.pilot != null && _resetT < 0f) af.damageDealt += damage;
                if (_announcer != null && damage >= 3f) _announcer.NoteHit(attacker == me, victim == me);
                if (_announcer != null && attacker.ghost != null && attacker.ghost.ActiveMove == PunchType.Spear) _announcer.OnSpear();
            }
            float k = Mathf.Clamp01(damage / 25f);
            BoxingSfx.Impact(Mathf.Max(k, ripped ? 1f : 0f));
            if (mine)
            {
                BoxingFeel.HitStop(Mathf.Lerp(0.05f, 0.14f, k) + (ripped ? 0.15f : 0f));
                BoxingFeel.Shake(Mathf.Lerp(0.25f, 0.75f, k) + (ripped ? 0.4f : 0f));
                BoxingFeel.FovKick = Mathf.Lerp(1.5f, 5f, k);
            }
            if (ripped)
            {
                if (attacker == me) Banner("LIMB TORN", 1.2f);
                SpawnPopup(point, "LIMB TORN! -" + Mathf.RoundToInt(damage), IronFaunaPalette.CrimsonFront, 32);
                BoxingSfx.LimbTearCrunch();
                if (mine) BoxingFeel.SlowMo(0.32f, 0.30f);
                if (attacker != null && attacker.vampOnTear && !attacker.IsKO)
                {
                    float heal = Mathf.Round(attacker.maxHealth * 0.20f);
                    attacker.health = Mathf.Min(attacker.maxHealth, attacker.health + heal);
                    SpawnPopup(attacker.HeadPosition + Vector3.up * 0.7f, $"+{Mathf.RoundToInt(heal)} SIPHON", IronFaunaPalette.CyanEnergy, 26);
                }
            }
            else if (damage >= 8f)
            {
                Color popCol = damage >= 18f ? IronFaunaPalette.OrangeJointCore : IronFaunaPalette.HazardYellow;
                SpawnPopup(point, (damage >= 18f ? "CRIT -" : "-") + Mathf.RoundToInt(damage), popCol, damage >= 18f ? 30 : 24);
            }
            if (!ripped && _announcer != null && attacker != null)
            {
                _announcer.OnHeavyHit(FighterName(attacker), FighterName(victim), damage);
            }

            // Tournament prize money: every hit your side lands on the rival pays out.
            if (config.mode == BrawlGameMode.TournamentCampaign && _tournament != null && _resetT < 0f
                && attacker != null && victim != null && attacker.team == 1 && victim.team == 2)
            {
                int pay = Mathf.RoundToInt(damage * TournamentGarage.CreditsPerDamage) + (ripped ? TournamentGarage.LimbTearBonus : 0);
                if (pay > 0)
                {
                    _tournament.garage.credits += pay;
                    SpawnPopup(point + Vector3.up * 0.9f, $"+{pay} CR", IronFaunaPalette.HazardYellow, ripped ? 30 : 22);
                }
            }
        }

        /// <summary>Technical-fighting feedback: parries, blocks, guard breaks, counters, ripostes and dodges.</summary>
        private void OnCombatCue(MechRagdoll victim, MechRagdoll attacker, Vector3 point, string cue)
        {
            var me = _fighters.Count > 0 ? _fighters[0].ragdoll : null;
            bool mine = victim == me || attacker == me;
            switch (cue)
            {
                case "PARRY":
                    BoxingSfx.ParryChime();
                    SpawnPopup(point, "PARRY", IronFaunaPalette.CyanEnergy, 34);
                    if (mine) { BoxingFeel.HitStop(0.18f); BoxingFeel.Shake(0.35f); BoxingFeel.FovKick = 3f; }
                    if (victim == me) { Banner("PARRY - RIPOSTE!", 0.9f); if (_announcer != null) _announcer.OnPlayerParry(); }
                    break;
                case "BLOCK":
                    BoxingSfx.Clank(0.45f);
                    if (mine) { BoxingFeel.HitStop(0.035f); BoxingFeel.Shake(0.12f); }
                    break;
                case "GUARD BREAK":
                    BoxingSfx.Clank(0.9f);
                    BoxingSfx.Impact(0.6f);
                    SpawnPopup(point, "GUARD BREAK", IronFaunaPalette.OrangeJointCore, 32);
                    if (attacker == me && _announcer != null) _announcer.OnPlayerGuardBreak();
                    if (mine) { BoxingFeel.HitStop(0.12f); BoxingFeel.Shake(0.4f); }
                    break;
                case "COUNTER":
                    SpawnPopup(point + Vector3.up * 0.5f, "COUNTER", IronFaunaPalette.HazardYellow, 28);
                    if (attacker == me && _announcer != null) _announcer.OnPlayerCounter();
                    if (mine) BoxingFeel.HitStop(0.06f);
                    break;
                case "RIPOSTE":
                    SpawnPopup(point + Vector3.up * 0.5f, "RIPOSTE", IronFaunaPalette.CrimsonFront, 36);
                    if (attacker == me && _announcer != null) _announcer.OnPlayerRiposte();
                    if (mine) { BoxingFeel.HitStop(0.2f); BoxingFeel.Shake(0.6f); BoxingFeel.FovKick = 5f; }
                    break;
                case "EVADE":
                    if (mine) { BoxingSfx.DodgeServo(); SpawnPopup(point, "EVADE", IronFaunaPalette.UiAccent, 22); }
                    break;
            }
        }

        private void OnGrapple(MechRagdoll who, string what)
        {
            var me = _fighters.Count > 0 ? _fighters[0].ragdoll : null;
            bool finisher = what == "POWERBOMB" || what == "CHOKESLAM" || what == "PILEDRIVER" || what == "GIANT SWING";
            if (what == "SLAM" || what == "SUPLEX" || what == "TORN" || what == "JOINT CRANK")
            {
                BoxingFeel.Shake(0.6f); BoxingFeel.HitStop(0.1f);
                MechRagdoll.EmitShockwave(who.Position, BrawlStageLook.CurrentDustColor, 1.05f);
            }
            if (finisher)
            {
                BoxingFeel.Shake(0.9f); BoxingFeel.HitStop(0.16f); BoxingFeel.FovKick = 6f;
                MechRagdoll.EmitShockwave(who.Position, IronFaunaPalette.OrangeJointCore, 1.45f);
                BrawlStageLook.FlashArenaLights(1.85f, 0.4f);
            }
            if (who == me && finisher) Banner(what + "!", 1.5f);
            if (what == "BROKE FREE")
            {
                SpawnPopup(who.HeadPosition + Vector3.up * 0.6f, "BROKE FREE!", IronFaunaPalette.CyanEnergy, 28);
                if (who == me) Banner("BROKE FREE!", 1.1f);
            }
            if (what == "THROW" || what.Contains("OFF BALANCE")) BoxingFeel.Shake(0.35f);
            if (who == me && (what == "TORN" || what == "SLAM" || what == "SUPLEX" || what == "THROW" || what == "JOINT CRANK" || what.Contains("NO ") || what.Contains("OFF BALANCE")))
                Banner(what == "TORN" ? "LIMB TORN" : what, 1.25f);
            if (_announcer != null) _announcer.OnGrappleMove(FighterName(who), what);
        }

        private void OnShattered(Vector3 at, float size)
        {
            BoxingSfx.Impact(0.6f + size * 0.4f);
            if (_fighters.Count > 0 && Vector3.Distance(at, _fighters[0].ragdoll.Position) < 15f) BoxingFeel.Shake(0.3f + size * 0.4f);
            if (_announcer != null) _announcer.OnPropShattered(size);
        }

        private void OnTreeFelled(Vector3 at)
        {
            BoxingFeel.Shake(0.55f);
            if (_announcer != null) _announcer.OnTreeFelled();
        }

        // ------------------------------------------------------------------ loop
        private void Retarget()
        {
            foreach (var f in _fighters)
            {
                if (f.out_ || f.ragdoll == null) continue;
                Fighter best = null;
                float bestD = float.MaxValue;
                foreach (var o in _fighters)
                {
                    if (o == f || o.out_ || o.ragdoll == null) continue;
                    if (f.team != 0 && o.team == f.team) continue; // Allies target Enemies only!
                    float d = (o.ragdoll.Position - f.ragdoll.Position).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = o; }
                }
                f.ghost.opponent = best != null ? best.ghost : null;
                if (f.player && f.localPlayerIndex >= 0 && f.localPlayerIndex < _playerCams.Count)
                {
                    _playerCams[f.localPlayerIndex].target = best != null ? best.ragdoll : null;
                }
            }
            // If a local player is knocked out, let their camera spectate the surviving fighter closest to the heart of the arena
            foreach (var f in _fighters)
            {
                if (!f.player || !f.out_ || f.localPlayerIndex < 0 || f.localPlayerIndex >= _playerCams.Count) continue;
                Fighter bestAlive = null;
                float bestR2 = float.MaxValue;
                foreach (var alive in _fighters)
                {
                    if (!alive.out_ && alive.ragdoll != null)
                    {
                        Vector3 ap = alive.ragdoll.Position;
                        float r2 = ap.x * ap.x + ap.z * ap.z;
                        if (r2 < bestR2) { bestR2 = r2; bestAlive = alive; }
                    }
                }
                if (bestAlive != null)
                {
                    _playerCams[f.localPlayerIndex].player = bestAlive.ragdoll;
                    MechRagdoll specTarget = null;
                    if (bestAlive.ghost != null && bestAlive.ghost.opponent != null)
                    {
                        foreach (var o in _fighters)
                            if (o.ghost == bestAlive.ghost.opponent && !o.out_) { specTarget = o.ragdoll; break; }
                    }
                    _playerCams[f.localPlayerIndex].target = specTarget;
                }
            }
        }

        private BrawlPauseMenu _pause;

        private void Update()
        {
            if (_coachesPending && _arena != null && _fighters.Count > 0)
            {
                _coachesPending = false;
                SpawnCoaches();
            }
            if (_hudRoot != null)
            {
                bool showHud = !_inLobby && !_inLobbyGarage && !_inIntermission
                    && (_bracketOverlay == null || !_bracketOverlay.IsVisible)
                    && (_repairBay == null || !_repairBay.IsVisible);
                if (_hudRoot.gameObject.activeSelf != showHud) _hudRoot.gameObject.SetActive(showHud);
            }

            if (_pause == null || !_pause.Frozen) BoxingFeel.Tick(Time.unscaledDeltaTime);
            if (_inLobbyGarage)
            {
                TickLobby();
                return;
            }
            var kb = Keyboard.current;
            if (_repairBay != null && _repairBay.IsVisible)
            {
                bool back = (kb != null && kb.escapeKey.wasPressedThisFrame)
                    || (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);
                if (back) ShowTournamentBracket();
                return;
            }
            // Esc / Start: pause menu (resume, settings, restart, quit) instead of leaving the fight at once
            bool pausePressed = (kb != null && kb.escapeKey.wasPressedThisFrame)
                || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
            if (pausePressed && _pause != null) _pause.HandleBack();
            if (_pause != null && _pause.Frozen) return;

            if (_inLobby)
            {
                TickLobby();
                return;
            }

            if (_inIntermission)
            {
                bool go = (kb != null && kb.enterKey.wasPressedThisFrame)
                    || (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame);
                if (go) NextRoundFromIntermission();
                return;
            }
            if (_bracketOverlay != null && _bracketOverlay.IsVisible)
            {
                bool confirm = (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                    || (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame);
                if (confirm && _tournament != null)
                {
                    if (_tournament.tournamentWon)
                    {
                        var pp = PilotFor(0);
                        if (pp != null && pp.loadout != null) _loadout = pp.loadout.Clone();
                        var liveRank = MechRankSystem.EvaluatePilot(pp, _loadout);
                        int nextL = Mathf.Clamp(Mathf.Max(_tournament.leagueIndex + 1, MechRankSystem.LeagueIndexForRankTier(liveRank.tier)), 0, LeagueProgression.LeagueCount - 1);
                        config.tournamentLeague = nextL;
                        _tournament.GenerateNewBracket(_loadout, nextL, pp);
                        ShowTournamentBracket(resetReadyCheck: true);
                    }
                    else if (_tournament.playerEliminated)
                    {
                        _tournament.PrepareRematch();
                        LaunchTournamentBout(false);
                    }
                    else
                    {
                        LaunchTournamentBout(false);
                    }
                }
                return;
            }
            if (NetClient)
            {
                ClientUpdate();
                return;
            }
            if (_restartForJoin)
            {
                _restartForJoin = false;
                _resetT = -1f;
                StartRound();
                return;
            }
            if (kb != null && kb.tabKey.wasPressedThisFrame)
            {
                // Cycle to the next stage anytime with Tab
                config.stage = (BrawlStageId)(((int)config.stage + 1) % BrawlTerrain.StageCount);
                if (config.mode == BrawlGameMode.CoopCampaign) config.campaignAct = (config.campaignAct + 1) % CampaignActStages.Length;
                StartRound();
                return;
            }
            if (kb != null && kb.f2Key.wasPressedThisFrame)
            {
                // Cycle 1..4 Local Split-Screen Players live with F2
                config.localPlayers = (config.localPlayers % 4) + 1;
                StartRound();
                return;
            }
            if (kb != null && kb.f5Key.wasPressedThisFrame)
            {
                // Instant round restart with F5
                StartRound();
                return;
            }
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked && (_pause == null || !_pause.IsOpen))
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            if (NetHost)
            {
                TickRoundSyncAndCountdown(Time.unscaledDeltaTime);
                HostNetTick();
            }
            TickNetStatus();

            UpdateMoveLabel();
            TickWrestlingAndSpecials(Time.deltaTime);
            TickPopups(Time.unscaledDeltaTime);
            _targetT -= Time.unscaledDeltaTime;
            if (_targetT <= 0f) { _targetT = 0.4f; Retarget(); }

            // knockouts and ring-outs
            int aliveTotal = 0, aliveAllies = 0, aliveEnemies = 0;
            Fighter last = null, justEliminated = null;
            foreach (var f in _fighters)
            {
                Vector3 fp = f.ragdoll != null ? f.ragdoll.Position : Vector3.zero;
                // No ring-outs (owner 2026-11-22: "you can still throw your opponent out... prevent them from even being able to"):
                // the arena wall stops every throw. If a body ever slips past it (physics glitch), it is quietly put back, no damage.
                float wallR = BrawlTerrain.WallRadius(IslandRadius) + 2.5f;
                bool escaped = fp.y < ArenaTop - 16f || fp.x * fp.x + fp.z * fp.z > wallR * wallR;
                if (escaped && !f.out_ && !f.ragdoll.IsKO) f.ragdoll.RingOutPenalty(0f, RingOutReturnSpot());
                bool ringOut = false;
                if (!f.out_ && (f.ragdoll.IsKO || ringOut))
                {
                    f.out_ = true;
                    justEliminated = f;
                    BoxingSfx.KoDrop();
                    BoxingFeel.SlowMo(0.45f, 0.25f);
                    MechRagdoll.EmitShockwave(f.ragdoll.Position, IronFaunaPalette.OrangeJointCore, 1.4f);
                    BrawlStageLook.FlashArenaLights(2.0f, 0.5f);
                    if (ringOut) PersonalBanner(f, "RING OUT", 2f);
                    int rem = 0;
                    foreach (var other in _fighters) if (!other.out_) rem++;
                    if (_announcer != null)
                    {
                        _announcer.OnElimination(f.name, ringOut, rem);
                        // credit the knockout to whoever hit them last (within 8 s) for Halo-style multi-KO / spree calls
                        if (_lastHitBy.TryGetValue(f.ragdoll, out var lh) && Time.time - lh.t < 8f && _fighters.Count > 0
                            && lh.by != null && lh.by == _fighters[0].ragdoll)
                            _announcer.NotePlayerKnockout();
                    }
                    if (_lastHitBy.TryGetValue(f.ragdoll, out var lastHit) && Time.time - lastHit.t < 8f)
                    {
                        var killer = FighterOf(lastHit.by);
                        if (killer != null && killer.pilot != null) killer.kos++;
                    }
                }
                if (!f.out_)
                {
                    aliveTotal++;
                    last = f;
                    if (f.team == 1) aliveAllies++;
                    else if (f.team == 2) aliveEnemies++;
                }
            }
            if (aliveTotal == 0 && last == null && justEliminated != null)
            {
                // Double-knockout photo finish: crown & revive the last fighter eliminated in the exchange!
                justEliminated.out_ = false;
                justEliminated.ragdoll.ReviveSecondWind(24f);
                aliveTotal = 1;
                last = justEliminated;
            }
            if (justEliminated != null) Retarget();

            TickHudExtras();

            if (_resetT < 0f)
            {
                if (config.mode == BrawlGameMode.TournamentCampaign && _tournament != null)
                {
                    if (aliveEnemies == 0)
                    {
                        _roundWon = true;
                        bool grandFinalWin = _tournament.IsFinalRound;
                        string winText = grandFinalWin ? "GRAND MASTER DEFEATED!"
                            : _tournament.currentRound == TournamentState.MiniBossRound ? "MINI-BOSS DOWN!"
                            : $"{_tournament.CurrentRoundName} CLEARED!";
                        Banner(winText, 3.2f);
                        if (_announcer != null)
                        {
                            if (grandFinalWin) _announcer.OnTournamentChampion();
                            else if (_tournament.currentRound == TournamentState.MiniBossRound) _announcer.OnBossDown(winText);
                            else _announcer.OnMatchEnd(winText, true);
                        }
                        _resetT = 3.6f;
                    }
                    else if (aliveAllies == 0)
                    {
                        _roundWon = false;
                        Banner("KNOCKED OUT · BRACKET UPDATE", 3.0f);
                        if (_announcer != null) _announcer.OnMatchEnd("CHALLENGER ELIMINATED", false);
                        _resetT = 3.4f;
                    }
                }
                else if (config.mode == BrawlGameMode.CoopCampaign || config.mode == BrawlGameMode.TeamBrawl)
                {
                    if (aliveEnemies == 0)
                    {
                        _roundWon = true;
                        bool campaignClear = config.mode == BrawlGameMode.CoopCampaign && config.campaignAct >= CampaignActStages.Length - 1;
                        string winText = campaignClear ? "CAMPAIGN CHAMPION!" : (config.mode == BrawlGameMode.CoopCampaign ? "STAGE CLEAR!" : "SQUAD VICTORY!");
                        Banner(winText, 3.2f);
                        if (_announcer != null) _announcer.OnMatchEnd(winText, true);
                        _resetT = 4.2f;
                    }
                    else if (aliveAllies == 0)
                    {
                        _roundWon = false;
                        Banner("SQUAD WIPED · RETRYING", 3.2f);
                        if (_announcer != null) _announcer.OnMatchEnd("SQUAD WIPED", false);
                        _resetT = 4.2f;
                    }
                }
                else if (aliveTotal <= 1)
                {
                    _roundWon = last != null && last.player;
                    string winText = last != null && last.player ? $"{last.name} WINS" : last != null ? last.name + " WINS" : "DRAW";
                    Banner(winText, 3.5f);
                    if (_announcer != null) _announcer.OnMatchEnd(winText, last != null ? last.player : (bool?)null);
                    _resetT = 4.5f;
                }
            }

            if (_resetT > 0f)
            {
                PayPilots();
                _resetT -= Time.unscaledDeltaTime;
                if (_resetT <= 0f)
                {
                    _resetT = -1f;
                    if (config.mode == BrawlGameMode.TournamentCampaign && _tournament != null)
                    {
                        if (_fighters.Count > 0) _tournament.garage.CaptureFromFighter(_fighters[0].ragdoll);
                        bool wasWon = _tournament.tournamentWon;
                        _tournament.RecordPlayerResult(_roundWon);
                        if (_tournament.tournamentWon && !wasWon)
                        {
                            // End-of-League Completion Reward: unlock next League + new Shop part rarities + 2 Part Crates!
                            string grantLine = LeagueProgression.GrantLeagueCompletionRewards(PilotFor(0), _tournament.leagueIndex);
                            _tournament.leagueRewardBanner = grantLine;
                            if (!string.IsNullOrEmpty(grantLine)) _tournament.lastRoundFeed = grantLine;
                            for (int pi = 1; pi < Mathf.Clamp(config.localPlayers, 1, 4); pi++)
                                LeagueProgression.GrantLeagueCompletionRewards(PilotFor(pi), _tournament.leagueIndex);
                        }
                        ShowTournamentBracket(resetReadyCheck: true);
                        return;
                    }
                    if (!NetHost && !NetClient)
                    {
                        ShowIntermission();   // garage doors between rounds; NEXT ROUND starts the next one
                        return;
                    }
                    AdvanceCampaignAct();
                    // Online FFA / Team Brawl / Co-op: require a fresh Ready-Up sequence before every new round!
                    if (NetHost && _net != null && _net.Players.Count > 0)
                    {
                        HostEnterNextRoundReadyLobby(_lastBannerText);
                        return;
                    }
                    StartRound();
                }
            }

            TickBannerAndReward();
        }

        private void TickBannerAndReward()
        {
            if (_rewardText != null)
            {
                _rewardT -= Time.unscaledDeltaTime;
                _rewardText.gameObject.SetActive(_rewardT > 0f);
            }

            if (_bannerT > 0f)
            {
                _bannerT -= Time.unscaledDeltaTime;
                var c = _banner.color;
                c.a = Mathf.Clamp01(_bannerT * 2.5f);
                _banner.color = c;
            }
        }

        private void Exit()
        {
            BoxingFeel.Clear();
            Time.fixedDeltaTime = _savedFixedDt;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        /// <summary>True while a brawl / tournament runs (the title-screen party hub hides itself).</summary>
        public static bool Running { get; private set; }
        private bool _netBorrowed;

        /// <summary>Leaves a running match for the title screen (the party host went back to the menu).</summary>
        public static void ExitRunningMatch()
        {
            var m = FindAnyObjectByType<MechBrawlMatch>();
            if (m != null) m.Exit();
        }

        private void OnDestroy()
        {
            Running = false;
            if (_netBorrowed && _net != null)
            {
                _net.ClearSubscribers();
                IronFauna.Menu.Lobby.PartySession.ReturnNet(_net);
            }
            BreakableProp.Shattered -= OnShattered;
            FallingTree.TreeFelled -= OnTreeFelled;
            BoxingFeel.Clear();
            if (_savedFixedDt > 0f) Time.fixedDeltaTime = _savedFixedDt;
        }
    }
}
