using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using IronFauna.Boxing;
using IronFauna.Brawl;
using IronFauna.Clamshell;
using IronFauna.Core;
using IronFauna.Pilots;

namespace IronFauna.Menu.Lobby
{
    /// <summary>
    /// Runs the title-screen pit: every squad member's robot spars in the ring (a house bot steps in when you are alone),
    /// in 45-60 s rounds. A knockdown (or a TKO below 55% hull) scores the round for whoever landed the last blow, the
    /// winner backs off to its corner, then the pit reboots (lights stutter, robots respawn fresh) for the next round.
    /// Host-authoritative: the host's PC simulates, members' PCs show network puppets fed by 20 Hz pose snapshots,
    /// hit events and phase events (all on <see cref="MechBrawlNet.PParty"/>). Coaches stand ringside for each member.
    /// </summary>
    public sealed class LobbyPitDirector : MonoBehaviour
    {
        public enum Phase : byte { Waiting, Reboot, Intro, Fight, Result }

        public const float LockSeconds = 15f;          // wagers close for the last 15 s of a round
        private const float RebootTime = 2.6f, IntroTime = 3.0f, ResultTime = 4.5f;
        private const float SnapInterval = 1f / 20f;

        public sealed class FighterInfo
        {
            public int ownerId;            // party member id, -1 = house bot
            public string name, clan;
            public int corner;
            public float gear;
            public LobbyPitBrawlerAI ai;
            public MechLoadout loadout;
            public float hull01 = 1f;
            public float downT;
            public float damageDealt;
        }

        public LobbyPitArena Arena { get; private set; }
        public Phase CurrentPhase { get; private set; } = Phase.Waiting;
        public float TimeLeft { get; private set; }
        public int Round { get; private set; }
        public readonly List<FighterInfo> Fighters = new List<FighterInfo>();
        public bool BetsOpen => (CurrentPhase == Phase.Reboot || CurrentPhase == Phase.Intro || (CurrentPhase == Phase.Fight && TimeLeft > LockSeconds)) && Fighters.Count >= 2;
        public string LastResult { get; private set; } = "";

        /// <summary>A round is set up (fighters known): the wager bar resets its picks.</summary>
        public event Action RoundSetup;
        /// <summary>Host side: a fighter scored a knockdown (scorer index, victim index, TKO?).</summary>
        public event Action<int, int, bool> Knockdown;
        /// <summary>Host side: the bell went without a knockdown.</summary>
        public event Action TimeUp;

        private readonly Dictionary<MechRagdoll, (MechRagdoll by, float t)> _lastHit = new Dictionary<MechRagdoll, (MechRagdoll, float)>();
        private readonly List<RingsideCoach> _coaches = new List<RingsideCoach>();
        private float _phaseT, _roundLength, _snapT;
        private uint _snapSeq, _clientSeq;
        private int _clientRound = -1;
        private bool _wasHost = true;
        private int _epoch = -1;
        private string _rosterKey = "";
        private bool _rosterDirty = true;
        private readonly HashSet<int> _syncedMembers = new HashSet<int>();
        private float _savedFixedDt;
        private float _hostGoneT;
        private bool _requestedSync;
        private PartySession _party;

        public static LobbyPitDirector Create(LobbyPitArena arena)
        {
            var d = arena.gameObject.AddComponent<LobbyPitDirector>();
            d.Arena = arena;
            return d;
        }

        private void Start()
        {
            _savedFixedDt = Time.fixedDeltaTime;
            Time.fixedDeltaTime = 1f / 90f;   // the active ragdolls need the brawl's finer physics step
            _party = PartySession.Instance;
            _party.PartyPacket += OnPartyPacket;
            _party.MemberRequest += OnMemberRequest;
            _party.Changed += OnPartyChanged;
            if (Arena.CameraDirector != null) BoxingSfx.Attach(Arena.CameraDirector.cam != null ? Arena.CameraDirector.cam.gameObject : gameObject);
            _wasHost = _party.IsHost;
            _epoch = _party.BookEpoch;
            if (_party.IsHost) BeginReboot(); else RequestSync();
        }

        private bool _shutdown;
        private bool _garagePaused;

        /// <summary>Temporarily hides the sparring robots (both ghost & ragdoll) and remote coaches while the player's Garage mech stands under the center ring spotlights — keeping YOUR Coach standing right beside the mech on deck with their tablet!</summary>
        public void SetGaragePause(bool paused)
        {
            if (_garagePaused == paused) return;
            _garagePaused = paused;
            foreach (var f in Fighters)
            {
                if (f == null || f.ai == null) continue;
                f.ai.gameObject.SetActive(!paused);
                if (f.ai.BodyGo != null) f.ai.BodyGo.SetActive(!paused);
            }
            ApplyCoachShopPlacement();
            if (!paused && _party != null && _party.IsHost && Fighters.Count == 0)
            {
                BeginReboot();
            }
        }

        private void ApplyCoachShopPlacement()
        {
            int localId = _party != null ? _party.LocalId : 0;
            for (int i = 0; i < _coaches.Count; i++)
            {
                var c = _coaches[i];
                if (c == null) continue;
                if (_garagePaused)
                {
                    bool isLocal = c.memberId == localId || (i == 0 && _coaches.Count == 1);
                    c.gameObject.SetActive(isLocal);
                    if (isLocal)
                    {
                        c.transform.localPosition = new Vector3(1.75f, LobbyPitArena.DeckTop, -0.45f);
                        c.transform.localRotation = Quaternion.Euler(0f, -118f, 0f);
                        c.SetBaseMood(RingsideCoach.Mood.Tablet);
                        c.lookAt = null;
                        if (c.Plate != null) c.Plate.gameObject.SetActive(false);
                    }
                }
                else
                {
                    c.gameObject.SetActive(true);
                    LobbyPitArena.CoachSpot(i, out Vector3 pos, out float yaw, out _);
                    c.transform.localPosition = pos;
                    c.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                    c.SetBaseMood(CurrentPhase == Phase.Fight ? RingsideCoach.Mood.Lean : RingsideCoach.Mood.Tablet);
                    if (c.Plate != null) c.Plate.gameObject.SetActive(true);
                }
            }
        }

        /// <summary>A fight is about to build its arena: drop the robots and give the physics step back now.</summary>
        public void Shutdown()
        {
            _shutdown = true;
            ClearFighters();
            if (_savedFixedDt > 0f) Time.fixedDeltaTime = _savedFixedDt;
            enabled = false;
        }

        private void OnDestroy()
        {
            if (_party != null)
            {
                _party.PartyPacket -= OnPartyPacket;
                _party.MemberRequest -= OnMemberRequest;
                _party.Changed -= OnPartyChanged;
            }
            ClearFighters();
            if (!_shutdown && _savedFixedDt > 0f) Time.fixedDeltaTime = _savedFixedDt;
        }

        private void OnPartyChanged() => _rosterDirty = true;

        // ------------------------------------------------------------------ loop
        private void Update()
        {
            if (_garagePaused)
            {
                if (_rosterDirty)
                {
                    _rosterDirty = false;
                    string key = RosterKey();
                    if (key != _rosterKey) { _rosterKey = key; RebuildCoaches(); ApplyCoachShopPlacement(); }
                }
                return;
            }
            float dt = Time.deltaTime;
            bool host = _party.IsHost;
            if (host != _wasHost || _party.BookEpoch != _epoch)
            {
                // promoted, demoted, joined or left a squad: start over in the new role
                _wasHost = host;
                _epoch = _party.BookEpoch;
                ClearFighters();
                _clientRound = -1;
                _requestedSync = false;
                if (host) BeginReboot(); else { CurrentPhase = Phase.Waiting; RequestSync(); }
            }
            if (host) HostTick(dt); else ClientTick(dt);
            UpdateCoaches();
            UpdateBoard();
        }

        private void HostTick(float dt)
        {
            if (_rosterDirty)
            {
                _rosterDirty = false;
                string key = RosterKey();
                if (key != _rosterKey) { _rosterKey = key; RebuildCoaches(); }
                // a friend who just arrived gets the round that is already running
                foreach (var m in _party.Members)
                    if (!m.local && m.id > 0 && !_syncedMembers.Contains(m.id) && Fighters.Count > 0)
                    {
                        _syncedMembers.Add(m.id);
                        SendSetup(m.id);
                    }
            }

            _phaseT -= dt;
            switch (CurrentPhase)
            {
                case Phase.Waiting:
                    BeginReboot();
                    break;
                case Phase.Reboot:
                    TimeLeft = _roundLength;
                    if (_phaseT <= 0f)
                    {
                        SpawnRound();
                        SetPhase(Phase.Intro, IntroTime);
                        BoxingSfx.AnnouncerBell();
                    }
                    break;
                case Phase.Intro:
                    TimeLeft = _roundLength;
                    if (_phaseT <= 0f)
                    {
                        foreach (var f in Fighters) if (f.ai != null) f.ai.SetOrder(LobbyPitBrawlerAI.Order.Fight);
                        SetPhase(Phase.Fight, _roundLength);
                    }
                    break;
                case Phase.Fight:
                    TimeLeft = Mathf.Max(0f, _phaseT);
                    Retarget();
                    CheckKnockdowns(dt);
                    if (CurrentPhase == Phase.Fight && _phaseT <= 0f)
                    {
                        LastResult = "TIME - NO KNOCKDOWN, WAGERS RETURNED";
                        foreach (var f in Fighters) if (f.ai != null) f.ai.SetOrder(LobbyPitBrawlerAI.Order.HoldCorner);
                        SetPhase(Phase.Result, ResultTime);
                        BoxingSfx.AnnouncerBell();
                        foreach (var c in _coaches) c.React(RingsideCoach.Mood.Clap, 2.5f);
                        TimeUp?.Invoke();
                        _party.SendToMembers(PartyMsg.PitEvent, w => { w.Write((byte)3); w.Write(Round); });
                    }
                    break;
                case Phase.Result:
                    TimeLeft = 0f;
                    if (_phaseT <= 0f) BeginReboot();
                    break;
            }
            foreach (var f in Fighters) if (f.ai != null) f.hull01 = f.ai.Hull01;

            // pose snapshots for the squad
            _snapT -= Time.unscaledDeltaTime;
            if (_snapT <= 0f && _party.HasRemoteMembers && Fighters.Count > 0)
            {
                _snapT = SnapInterval;
                SendSnapshot();
            }
        }

        private void SetPhase(Phase p, float seconds)
        {
            CurrentPhase = p;
            _phaseT = seconds;
            float left = p == Phase.Fight ? seconds : p == Phase.Result ? 0f : _roundLength;
            _party.SendToMembers(PartyMsg.PitEvent, w => { w.Write((byte)1); w.Write(Round); w.Write((byte)p); w.Write(left); w.Write(seconds); });
            foreach (var c in _coaches)
                c.SetBaseMood(p == Phase.Fight ? RingsideCoach.Mood.Lean : p == Phase.Result ? RingsideCoach.Mood.Idle : RingsideCoach.Mood.Tablet);
        }

        private void BeginReboot()
        {
            ClearFighters();
            _roundLength = UnityEngine.Random.Range(45f, 60f);
            Round++;
            SetPhase(Phase.Reboot, RebootTime);
            Arena.FlickerLights(1.4f);
            if (_rosterDirty) { _rosterDirty = false; _rosterKey = RosterKey(); RebuildCoaches(); }
        }

        // ------------------------------------------------------------------ roster
        private string RosterKey()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var m in _party.Members)
            {
                var p = m.pilot ?? (m.local ? PilotStore.GaragePilot : null);
                sb.Append(m.id).Append(':').Append(m.name).Append(':').Append(m.clan).Append(':').Append(m.coachSuit).Append(m.coachSkin);
                if (p != null) sb.Append(p.coachHat).Append(p.coachEyewear).Append(p.coachGear).Append(p.coachAccent);
                sb.Append(m.isHost ? 'H' : '-').Append('|');
            }
            return sb.ToString();
        }

        private void SpawnRound()
        {
            ClearFighters();
            _lastHit.Clear();
            _syncedMembers.Clear();
            var entries = new List<(int owner, string name, string clan, PilotProfile pilot, MechLoadout l, float gear)>();
            foreach (var m in _party.Members)
            {
                if (entries.Count >= PartySession.MaxMembers) break;
                var pilot = m.pilot;
                var l = pilot != null && pilot.loadout != null ? pilot.loadout : MechLoadout.CreateWireframeStarter();
                entries.Add((m.id, m.name, m.clan, pilot, l, m.gear));
                if (!m.local && m.id > 0) _syncedMembers.Add(m.id);
            }
            if (entries.Count < 2)
            {
                // alone: the pit's house sparring partner matches your current League's armor level (bare frame in League 1!)
                int preset = UnityEngine.Random.Range(0, MechLoadout.PresetCount);
                var bot = MechLoadout.CreatePreset(preset, out string title, out _);
                int leagueIdx = LeagueProgression.ActiveLeagueIndex(PilotStore.GaragePilot);
                LeagueProgression.ApplyArmorCoverage(bot, LeagueProgression.BotArmorSlotsForLeague(leagueIdx, preset), preset);
                float gear = Mathf.Clamp(entries.Count > 0 ? entries[0].gear * UnityEngine.Random.Range(0.85f, 1.1f) : 1f, 0.8f, 1.6f);
                entries.Add((-1, "HOUSE: " + (string.IsNullOrEmpty(title) ? "SPARRING BOT" : title.ToUpperInvariant()), "PIT", null, bot, gear));
            }
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                int corner = i;
                var ai = LobbyPitBrawlerAI.Spawn(transform, e.name, e.l, e.pilot, LobbyPitArena.CornerSpot(corner), LobbyPitArena.CornerYaw(corner), false);
                ai.ownerId = e.owner;
                ai.corner = corner;
                ai.clan = e.clan;
                ai.Configure(e.gear);
                ai.SetOrder(LobbyPitBrawlerAI.Order.HoldCorner);
                ai.Body.Hit += OnHit;
                Fighters.Add(new FighterInfo { ownerId = e.owner, name = e.name, clan = e.clan, corner = corner, gear = e.gear, ai = ai, loadout = e.l });
                MechRagdoll.EmitShockwave(LobbyPitArena.CornerSpot(corner) + Vector3.up * 0.2f, IronFaunaPalette.CornerColor(corner), 0.6f);
            }
            Retarget();
            Arena.CameraDirector?.SetSubjects(FocusList());
            SendSetup(-2);
            RoundSetup?.Invoke();
        }

        private List<Transform> FocusList()
        {
            var list = new List<Transform>();
            foreach (var f in Fighters) if (f.ai != null) list.Add(f.ai.Focus);
            return list;
        }

        private void ClearFighters()
        {
            foreach (var f in Fighters)
            {
                if (f.ai == null) continue;
                if (f.ai.Body != null) f.ai.Body.Hit -= OnHit;
                Destroy(f.ai.gameObject);
            }
            Fighters.Clear();
            Arena?.CameraDirector?.SetSubjects(null);
        }

        private void Retarget()
        {
            foreach (var f in Fighters)
            {
                if (f.ai == null || f.ai.Ghost == null) continue;
                FighterInfo best = null;
                float bestD = float.MaxValue;
                foreach (var o in Fighters)
                {
                    if (o == f || o.ai == null || o.ai.Body == null || o.ai.Body.IsKO) continue;
                    float d = (o.ai.Body.Position - f.ai.Body.Position).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = o; }
                }
                f.ai.Ghost.opponent = best != null ? best.ai.Ghost : null;
            }
        }

        // ------------------------------------------------------------------ scoring
        private void OnHit(MechRagdoll victim, MechRagdoll attacker, Vector3 point, float damage, float power, bool ripped)
        {
            if (attacker != null && attacker != victim) _lastHit[victim] = (attacker, Time.time);
            var att = Info(attacker);
            if (att != null) att.damageDealt += damage;
            bool heavy = damage >= 9f || ripped;
            if (Arena.InView)
            {
                BoxingSfx.Impact(Mathf.Clamp01(0.35f + power * 0.5f));
            }
            if (heavy)
            {
                Arena.Cheer(0.5f);
                var coach = CoachFor(att != null ? att.ownerId : int.MinValue);
                if (coach != null) coach.React(RingsideCoach.Mood.Clap, 1.2f);
            }
            if (_party.IsHost && _party.HasRemoteMembers)
            {
                int vi = IndexOf(victim), ai = IndexOf(attacker);
                int round = Round;
                _party.SendToMembers(PartyMsg.PitHit, w =>
                {
                    w.Write(round);
                    w.Write((sbyte)vi);
                    w.Write((sbyte)ai);
                    w.Write(point.x); w.Write(point.y); w.Write(point.z);
                    w.Write(damage);
                    w.Write(power);
                    w.Write(ripped);
                }, false);
            }
        }

        private void CheckKnockdowns(float dt)
        {
            for (int i = 0; i < Fighters.Count; i++)
            {
                var f = Fighters[i];
                var body = f.ai != null ? f.ai.Body : null;
                if (body == null) continue;
                bool down = body.IsKO || (body.IsDown && !body.IsHeld);
                f.downT = down ? f.downT + dt : 0f;
                bool tko = !down && body.health < body.maxHealth * 0.55f;
                if (f.downT < 0.55f && !tko) continue;
                int scorer = Scorer(body, i);
                if (scorer < 0) { f.downT = 0f; continue; }   // slipped on its own: no score, fight on
                ScoreKnockdown(scorer, i, tko);
                return;
            }
        }

        private int Scorer(MechRagdoll victim, int victimIndex)
        {
            if (_lastHit.TryGetValue(victim, out var h) && Time.time - h.t < 6f)
            {
                int idx = IndexOf(h.by);
                if (idx >= 0 && idx != victimIndex) return idx;
            }
            if (Fighters.Count == 2) return 1 - victimIndex;
            return -1;
        }

        private void ScoreKnockdown(int scorer, int victim, bool tko)
        {
            var s = Fighters[scorer];
            var v = Fighters[victim];
            LastResult = $"{(tko ? "TKO" : "KNOCKDOWN")}!  {s.name} DROPS {v.name}";
            foreach (var f in Fighters)
                if (f.ai != null) f.ai.SetOrder(f == v ? LobbyPitBrawlerAI.Order.Stand : LobbyPitBrawlerAI.Order.HoldCorner);
            SetPhase(Phase.Result, ResultTime);
            PresentKnockdown(scorer, victim);
            Knockdown?.Invoke(scorer, victim, tko);
            int round = Round;
            _party.SendToMembers(PartyMsg.PitEvent, w => { w.Write((byte)2); w.Write(round); w.Write((sbyte)scorer); w.Write((sbyte)victim); w.Write(tko); });
        }

        /// <summary>Sound, camera push-in, crowd and coaches for a knockdown (host and members).</summary>
        private void PresentKnockdown(int scorer, int victim)
        {
            var s = scorer >= 0 && scorer < Fighters.Count ? Fighters[scorer] : null;
            var v = victim >= 0 && victim < Fighters.Count ? Fighters[victim] : null;
            if (Arena.InView) { BoxingSfx.KoDrop(); BoxingSfx.AnnouncerBell(); }
            Arena.Cheer(1f);
            if (v != null && v.ai != null) Arena.CameraDirector?.Focus(v.ai.Focus, 3.6f);
            foreach (var c in _coaches)
            {
                if (s != null && c.memberId == s.ownerId) c.React(RingsideCoach.Mood.Cheer, 3.6f);
                else if (v != null && c.memberId == v.ownerId) c.React(RingsideCoach.Mood.Dejected, 3.6f);
                else c.React(RingsideCoach.Mood.Clap, 2.5f);
            }
        }

        private FighterInfo Info(MechRagdoll r)
        {
            if (r == null) return null;
            foreach (var f in Fighters) if (f.ai != null && f.ai.Body == r) return f;
            return null;
        }

        private int IndexOf(MechRagdoll r)
        {
            if (r == null) return -1;
            for (int i = 0; i < Fighters.Count; i++) if (Fighters[i].ai != null && Fighters[i].ai.Body == r) return i;
            return -1;
        }

        // ------------------------------------------------------------------ coaches
        private void RebuildCoaches()
        {
            foreach (var c in _coaches) if (c != null) Destroy(c.gameObject);
            _coaches.Clear();
            for (int i = 0; i < _party.Members.Count && i < PartySession.MaxMembers; i++)
            {
                var m = _party.Members[i];
                var p = m.pilot ?? (m.local ? PilotStore.GaragePilot : null);
                int hat = p != null ? p.coachHat : 0;
                int eye = p != null ? p.coachEyewear : 0;
                int gear = p != null ? p.coachGear : 0;
                int acc = p != null ? p.coachAccent : 0;
                LobbyPitArena.CoachSpot(i, out Vector3 pos, out float yaw, out _);
                var coach = p != null
                    ? RingsideCoach.Create(transform, pos, yaw, p, IronFaunaPalette.CornerColor(i))   // dressed from the coach shop
                    : RingsideCoach.Create(transform, pos, yaw, m.coachSuit, m.coachSkin, IronFaunaPalette.CornerColor(i), hat, eye, gear, acc);
                coach.memberId = m.id;
                coach.Plate.viewer = Arena.CameraDirector != null ? Arena.CameraDirector.cam : null;
                coach.Plate.SetIdentity(m.name, m.clan, m.isHost, IronFaunaPalette.CornerColor(i));
                coach.SetBaseMood(CurrentPhase == Phase.Fight ? RingsideCoach.Mood.Lean : RingsideCoach.Mood.Tablet);
                _coaches.Add(coach);
            }
        }

        private RingsideCoach CoachFor(int memberId)
        {
            foreach (var c in _coaches) if (c != null && c.memberId == memberId) return c;
            return null;
        }

        private void UpdateCoaches()
        {
            var betting = LobbyBettingManager.Current;
            foreach (var c in _coaches)
            {
                if (c == null) continue;
                Transform look = null;
                foreach (var f in Fighters) if (f.ownerId == c.memberId && f.ai != null) look = f.ai.Focus;
                if (look == null && Fighters.Count > 0 && Fighters[0].ai != null) look = Fighters[0].ai.Focus;
                c.lookAt = look;
                if (betting != null)
                {
                    int pick = betting.PickOf(c.memberId);
                    int stake = betting.StakeOf(c.memberId);
                    Color pc = pick >= 0 && pick < Fighters.Count ? IronFaunaPalette.CornerColor(Fighters[pick].corner) : IronFaunaPalette.ScrapGold;
                    c.Plate.SetWager(stake, pc);
                }
            }
        }

        private void UpdateBoard()
        {
            string bout = Fighters.Count >= 2 ? string.Join("  VS  ", Fighters.ConvertAll(f => Short(f.name))) : "SPARRING";
            string top;
            switch (CurrentPhase)
            {
                case Phase.Reboot: top = "SYSTEMS REBOOT"; break;
                case Phase.Intro: top = $"ROUND {Round}"; break;
                case Phase.Fight: top = $"R{Round}   {Mathf.FloorToInt(TimeLeft / 60f)}:{Mathf.FloorToInt(TimeLeft % 60f):00}"; break;
                case Phase.Result: top = LastResult.StartsWith("TKO") ? "TKO!" : LastResult.StartsWith("TIME") ? "TIME" : "KNOCKDOWN!"; break;
                default: top = _party.IsMember && _party.HostInMatch ? "HOST IS FIGHTING" : "IRON PIT"; break;
            }
            Arena.SetBoard(top, bout);
        }

        private static string Short(string n)
        {
            if (string.IsNullOrEmpty(n)) return "?";
            if (n.StartsWith("HOUSE: ")) n = n.Substring(7);
            return n.Length > 12 ? n.Substring(0, 12) : n;
        }

        // ------------------------------------------------------------------ network: host
        private void SendSetup(int toMember)
        {
            if (!_party.IsHost || !_party.Connected) return;
            Action<BinaryWriter> write = w =>
            {
                w.Write(Round);
                w.Write((byte)CurrentPhase);
                w.Write(CurrentPhase == Phase.Fight ? TimeLeft : _roundLength);
                w.Write((byte)Fighters.Count);
                foreach (var f in Fighters)
                {
                    var ghost = f.ai != null ? f.ai.Ghost : null;
                    w.Write(f.ownerId);
                    w.Write(f.name ?? "");
                    w.Write(f.clan ?? "");
                    w.Write((byte)f.corner);
                    w.Write(JsonUtility.ToJson(f.loadout ?? MechLoadout.Default()));
                    w.Write(f.gear);
                    Vector3 p = ghost != null ? ghost.transform.position : LobbyPitArena.CornerSpot(f.corner);
                    w.Write(p.x); w.Write(p.y); w.Write(p.z);
                    w.Write(ghost != null ? ghost.transform.eulerAngles.y : LobbyPitArena.CornerYaw(f.corner));
                }
            };
            if (toMember == -2) _party.SendToMembers(PartyMsg.PitSetup, write);
            else _party.SendToMember(toMember, PartyMsg.PitSetup, write);
        }

        private void SendSnapshot()
        {
            uint seq = ++_snapSeq;
            int round = Round;
            var phase = CurrentPhase;
            float left = TimeLeft;
            _party.SendToMembers(PartyMsg.PitSnap, w =>
            {
                w.Write(round);
                w.Write(seq);
                w.Write((byte)phase);
                w.Write(left);
                w.Write((byte)Fighters.Count);
                foreach (var f in Fighters)
                {
                    var g = f.ai != null ? f.ai.Ghost : null;
                    Vector3 gp = g != null ? g.transform.position : Vector3.zero;
                    w.Write((short)Mathf.Clamp(Mathf.RoundToInt(gp.x * 200f), short.MinValue, short.MaxValue));
                    w.Write((short)Mathf.Clamp(Mathf.RoundToInt(gp.y * 200f), short.MinValue, short.MaxValue));
                    w.Write((short)Mathf.Clamp(Mathf.RoundToInt(gp.z * 200f), short.MinValue, short.MaxValue));
                    float yaw = g != null ? g.transform.eulerAngles.y : 0f;
                    w.Write((ushort)Mathf.Clamp(Mathf.RoundToInt(Mathf.Repeat(yaw, 360f) / 360f * 65535f), 0, 65535));
                    f.ai.Body.WriteNetStatus(w);
                    f.ai.Body.WriteNetPose(w);
                }
            }, false);
        }

        private void OnMemberRequest(int memberId, byte sub, byte[] body)
        {
            if (sub == PartyMsg.UpPitSync && _party.IsHost && Fighters.Count > 0)
            {
                _syncedMembers.Add(memberId);
                SendSetup(memberId);
            }
        }

        // ------------------------------------------------------------------ network: member
        private void RequestSync()
        {
            if (_requestedSync || !_party.IsMember || !_party.Connected) return;
            _requestedSync = true;
            _party.SendToHost(PartyMsg.UpPitSync, null);
        }

        private void ClientTick(float dt)
        {
            if (!_requestedSync) RequestSync();
            if (_rosterDirty)
            {
                _rosterDirty = false;
                string key = RosterKey();
                if (key != _rosterKey) { _rosterKey = key; RebuildCoaches(); }
            }
            if (CurrentPhase == Phase.Fight) TimeLeft = Mathf.Max(0f, TimeLeft - dt);
            // the host went quiet (in a match, or gone): park the pit
            _hostGoneT += dt;
            if (_party.HostInMatch && Fighters.Count > 0 && _hostGoneT > 2f)
            {
                ClearFighters();
                CurrentPhase = Phase.Waiting;
                _clientRound = -1;
                _requestedSync = false;
            }
            foreach (var f in Fighters) if (f.ai != null) f.hull01 = f.ai.Hull01;
        }

        private void OnPartyPacket(byte sub, byte[] body)
        {
            if (_party.IsHost) return;
            try
            {
                using (var r = new BinaryReader(new MemoryStream(body)))
                {
                    switch (sub)
                    {
                        case PartyMsg.PitSetup: ClientSetup(r); break;
                        case PartyMsg.PitSnap: ClientSnapshot(r); break;
                        case PartyMsg.PitHit: ClientHit(r); break;
                        case PartyMsg.PitEvent: ClientEvent(r); break;
                    }
                }
            }
            catch (EndOfStreamException) { }
        }

        private void ClientSetup(BinaryReader r)
        {
            int round = r.ReadInt32();
            var phase = (Phase)r.ReadByte();
            float left = r.ReadSingle();
            int count = r.ReadByte();
            ClearFighters();
            _lastHit.Clear();
            for (int i = 0; i < count; i++)
            {
                int owner = r.ReadInt32();
                string name = r.ReadString();
                string clan = r.ReadString();
                int corner = r.ReadByte();
                string json = r.ReadString();
                float gear = r.ReadSingle();
                var pos = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                float yaw = r.ReadSingle();
                MechLoadout l = null;
                try { l = JsonUtility.FromJson<MechLoadout>(json); } catch { }
                var ai = LobbyPitBrawlerAI.Spawn(transform, name, l, null, pos, yaw, true);
                ai.ownerId = owner;
                ai.corner = corner;
                ai.clan = clan;
                ai.gear = gear;
                ai.Body.Hit += OnHit;
                Fighters.Add(new FighterInfo { ownerId = owner, name = name, clan = clan, corner = corner, gear = gear, ai = ai, loadout = l });
            }
            Round = round;
            _clientRound = round;
            _clientSeq = 0;
            CurrentPhase = phase;
            TimeLeft = left;
            _hostGoneT = 0f;
            Arena.CameraDirector?.SetSubjects(FocusList());
            foreach (var c in _coaches) c.SetBaseMood(phase == Phase.Fight ? RingsideCoach.Mood.Lean : RingsideCoach.Mood.Tablet);
            RoundSetup?.Invoke();
        }

        private void ClientSnapshot(BinaryReader r)
        {
            int round = r.ReadInt32();
            uint seq = r.ReadUInt32();
            var phase = (Phase)r.ReadByte();
            float left = r.ReadSingle();
            if (round != _clientRound) { if (round > _clientRound) { _requestedSync = false; RequestSync(); } return; }
            if (seq <= _clientSeq) return;
            _clientSeq = seq;
            _hostGoneT = 0f;
            CurrentPhase = phase;
            TimeLeft = left;
            int count = r.ReadByte();
            for (int i = 0; i < count; i++)
            {
                var gp = new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) / 200f;
                float yaw = r.ReadUInt16() / 65535f * 360f;
                if (i >= Fighters.Count || Fighters[i].ai == null) return;
                var f = Fighters[i];
                f.ai.Body.ReadNetStatus(r);
                f.ai.Body.ReadNetPose(r);
                if (f.ai.Ghost != null)
                {
                    f.ai.Ghost.Teleport(gp);
                    f.ai.Ghost.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                }
            }
        }

        private void ClientHit(BinaryReader r)
        {
            int round = r.ReadInt32();
            if (round != _clientRound) return;
            int vi = r.ReadSByte(), ai = r.ReadSByte();
            var point = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            float damage = r.ReadSingle(), power = r.ReadSingle();
            bool ripped = r.ReadBoolean();
            if (vi < 0 || vi >= Fighters.Count || Fighters[vi].ai == null) return;
            var attacker = ai >= 0 && ai < Fighters.Count && Fighters[ai].ai != null ? Fighters[ai].ai.Body : null;
            Fighters[vi].ai.Body.NetShowHit(attacker, point, damage, power, ripped);   // raises Hit -> OnHit (sound, coaches)
        }

        private void ClientEvent(BinaryReader r)
        {
            byte kind = r.ReadByte();
            int round = r.ReadInt32();
            _hostGoneT = 0f;
            if (kind == 1)
            {
                var phase = (Phase)r.ReadByte();
                float left = r.ReadSingle();
                r.ReadSingle();
                Round = round;
                CurrentPhase = phase;
                TimeLeft = left;
                if (phase == Phase.Reboot) { ClearFighters(); _clientRound = -1; Arena.FlickerLights(1.4f); }
                if (phase == Phase.Intro) BoxingSfx.AnnouncerBell();
                foreach (var c in _coaches) c.SetBaseMood(phase == Phase.Fight ? RingsideCoach.Mood.Lean : phase == Phase.Result ? RingsideCoach.Mood.Idle : RingsideCoach.Mood.Tablet);
            }
            else if (kind == 2)
            {
                int scorer = r.ReadSByte(), victim = r.ReadSByte();
                bool tko = r.ReadBoolean();
                string sn = scorer >= 0 && scorer < Fighters.Count ? Fighters[scorer].name : "?";
                string vn = victim >= 0 && victim < Fighters.Count ? Fighters[victim].name : "?";
                LastResult = $"{(tko ? "TKO" : "KNOCKDOWN")}!  {sn} DROPS {vn}";
                CurrentPhase = Phase.Result;
                PresentKnockdown(scorer, victim);
            }
            else if (kind == 3)
            {
                LastResult = "TIME - NO KNOCKDOWN, WAGERS RETURNED";
                CurrentPhase = Phase.Result;
                BoxingSfx.AnnouncerBell();
                foreach (var c in _coaches) c.React(RingsideCoach.Mood.Clap, 2.5f);
            }
        }
    }
}
