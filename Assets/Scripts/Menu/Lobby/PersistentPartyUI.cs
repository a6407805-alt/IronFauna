using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using IronFauna.Brawl;
using IronFauna.Core;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace IronFauna.Menu.Lobby
{
    /// <summary>
    /// Top-right squad hub (Call of Duty party widget / Halo fireteam roster), on its own DontDestroyOnLoad overlay
    /// canvas so it stays put across the title, garage, pilot screen and settings. Hidden during fights.
    ///  - Collapsed bar: [crown] SQUAD (2/4) [status] [mic] [v] - click it (or press Tab) to open the drawer.
    ///  - Drawer: 4 slot cards (name, &lt;TAG&gt;, chassis class + level, ready state; host gets KICK / PROMOTE),
    ///    empty seats show + INVITE FRIEND and the join code, then HOST / JOIN / READY / LEAVE actions.
    /// </summary>
    public sealed class PersistentPartyUI : MonoBehaviour
    {
        private const float Width = 580f;

        private PartySession _party;
        private Canvas _canvas;
        private RectTransform _root;
        private GameObject _drawer;
        private bool _open;
        private Image _crown, _dot, _micIcon, _chevron;
        private Text _barLabel, _status, _toast;
        private float _toastT;
        private readonly List<Card> _cards = new List<Card>();
        private Button _actA, _actB;
        private Text _actAText, _actBText;
        private GameObject _joinRow;
        private InputField _codeField;
        private string _lastJoinCode = "";
        private float _refreshT;

        private sealed class Card
        {
            public GameObject root, filled, empty;
            public Image bg, stripe, crown, pill;
            public Text name, clan, cls, pillText, inviteText, codeText;
            public Button kick, promote, invite;
            public int memberId = -1;
        }

        public void Bind(PartySession party)
        {
            _party = party;
            Build();
            _party.Changed += Refresh;
            _party.Toast += ShowToast;
            Refresh();
        }

        private void OnDestroy()
        {
            if (_party != null)
            {
                _party.Changed -= Refresh;
                _party.Toast -= ShowToast;
            }
        }

        // ------------------------------------------------------------------ build
        private void Build()
        {
            _canvas = MenuUI.CreateCanvas("IronFauna_PartyHub", 350);
            _canvas.transform.SetParent(transform, false);
            _root = MenuUI.NewRect(_canvas.transform, "PartyHub");
            _root.anchorMin = _root.anchorMax = new Vector2(1f, 1f);
            _root.pivot = new Vector2(1f, 1f);
            _root.anchoredPosition = new Vector2(-28f, -22f);
            _root.sizeDelta = new Vector2(Width, 64f);

            // ---- collapsed bar (the whole bar toggles the drawer)
            var bar = MenuUI.CreateButton(_root, "", 10, IronFaunaPalette.WithAlpha(IronFaunaPalette.UiPanel, 0.9f),
                IronFaunaPalette.WithAlpha(IronFaunaPalette.UiSelect, 0.95f), IronFaunaPalette.UiText, ToggleDrawer);
            var barRt = (RectTransform)bar.transform;
            MenuUI.Place(barRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -64f), Vector2.zero);
            var edge = MenuUI.Panel(barRt, "Edge", IronFaunaPalette.HazardYellow);
            MenuUI.Place(edge.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(5f, 0f));
            edge.raycastTarget = false;

            _crown = Icon(barRt, LobbyIcons.Icon.Crown, new Vector2(18f, -15f), 34f);
            _barLabel = MenuUI.Label(barRt, "SQUAD (1/4)", 27, IronFaunaPalette.UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(_barLabel.rectTransform, Vector2.zero, Vector2.one, new Vector2(64f, 0f), new Vector2(-150f, 0f));
            MenuUI.Fit(_barLabel, 12);
            _dot = Icon(barRt, LobbyIcons.Icon.Dot, new Vector2(Width - 150f, -24f), 16f);

            var mic = MenuUI.CreateButton(barRt, "", 10, IronFaunaPalette.WithAlpha(IronFaunaPalette.UiButton, 0.9f), IronFaunaPalette.UiSelect, IronFaunaPalette.UiText,
                () => { _party.SoundsMuted = !_party.SoundsMuted; _party.Say(_party.SoundsMuted ? "SQUAD SOUNDS MUTED (NO VOICE CHAT YET)" : "SQUAD SOUNDS ON (NO VOICE CHAT YET)"); });
            var micRt = (RectTransform)mic.transform;
            MenuUI.Place(micRt, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-116f, -22f), new Vector2(-72f, 22f));
            _micIcon = Icon(micRt, LobbyIcons.Icon.Mic, Vector2.zero, 30f, true);

            _chevron = Icon(barRt, LobbyIcons.Icon.ChevronDown, Vector2.zero, 34f);
            MenuUI.Place(_chevron.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-56f, -17f), new Vector2(-22f, 17f));

            // ---- drawer (right-aligned to the top-right SQUAD bar so it never clips off the right screen edge!)
            var drawer = MenuUI.Panel(_root, "Drawer", IronFaunaPalette.WithAlpha(IronFaunaPalette.UiPanel, 0.94f));
            _drawer = drawer.gameObject;
            var dRt = drawer.rectTransform;
            dRt.anchorMin = new Vector2(1f, 1f);
            dRt.anchorMax = new Vector2(1f, 1f);
            dRt.pivot = new Vector2(1f, 1f);
            dRt.anchoredPosition = new Vector2(0f, -72f);
            dRt.sizeDelta = new Vector2(Width, 600f);
            var fitter = drawer.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var stack = MenuUI.VStack(drawer.gameObject, 8f, 14);
            stack.childAlignment = TextAnchor.UpperLeft;

            _status = MenuUI.Label(dRt, "", 18, IronFaunaPalette.UiAccent, TextAnchor.MiddleLeft, FontStyle.Bold);
            _status.supportRichText = false;
            MenuUI.Size(_status, 28f);
            MenuUI.Fit(_status, 10, 0.98f);

            for (int i = 0; i < PartySession.MaxMembers; i++) _cards.Add(BuildCard(dRt, i));

            var acts = MenuUI.NewRect(dRt, "Actions");
            MenuUI.Size(acts, 56f);
            var actLayout = MenuUI.HStack(acts.gameObject, 10f, 0);
            actLayout.childForceExpandWidth = true;
            _actA = MenuUI.CreateButton(acts, "HOST PARTY", 21, IronFaunaPalette.CrimsonFront, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.UiText, () => OnAction(0));
            MenuUI.Size(_actA, 56f, 200f, 1f);
            _actAText = _actA.GetComponentInChildren<Text>();
            _actB = MenuUI.CreateButton(acts, "LEAVE", 21, IronFaunaPalette.UiButton, IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, () => OnAction(1));
            MenuUI.Size(_actB, 56f, 200f, 1f);
            _actBText = _actB.GetComponentInChildren<Text>();

            var join = MenuUI.NewRect(dRt, "JoinRow");
            _joinRow = join.gameObject;
            MenuUI.Size(join, 52f);
            var joinLayout = MenuUI.HStack(join.gameObject, 10f, 0);
            joinLayout.childForceExpandWidth = false;
            _codeField = BuildField(join);
            MenuUI.Size(_codeField, 52f, 360f, 1f);
            var joinBtn = MenuUI.CreateButton(join, "JOIN", 21, IronFaunaPalette.UiSelect, IronFaunaPalette.CyanEnergy, IronFaunaPalette.UiText,
                () => { _lastJoinCode = _codeField.text; _party.JoinParty(_codeField.text); });
            MenuUI.Size(joinBtn, 52f, 150f);

            _toast = MenuUI.Label(_root, "", 18, IronFaunaPalette.HazardYellow, TextAnchor.UpperRight, FontStyle.Bold);
            _toast.supportRichText = false;
            _toast.rectTransform.anchorMin = new Vector2(0f, 1f);
            _toast.rectTransform.anchorMax = new Vector2(1f, 1f);
            _toast.rectTransform.pivot = new Vector2(1f, 1f);
            _toast.rectTransform.anchoredPosition = new Vector2(0f, -70f);
            _toast.rectTransform.sizeDelta = new Vector2(0f, 30f);

            _drawer.SetActive(false);
        }

        private Card BuildCard(RectTransform parent, int index)
        {
            var c = new Card();
            c.bg = MenuUI.Panel(parent, "Seat" + index, IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.92f));
            c.root = c.bg.gameObject;
            MenuUI.Size(c.bg, 92f);
            var rt = c.bg.rectTransform;
            c.stripe = MenuUI.Panel(rt, "Corner", IronFaunaPalette.CornerColor(index));
            MenuUI.Place(c.stripe.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(8f, 0f));

            // seated
            var filled = MenuUI.NewRect(rt, "Filled");
            MenuUI.Fill(filled);
            c.filled = filled.gameObject;
            c.crown = Icon(filled, LobbyIcons.Icon.Crown, new Vector2(20f, -10f), 28f);
            c.crown.color = IronFaunaPalette.HostCrown;
            c.name = MenuUI.Label(filled, "", 25, IronFaunaPalette.UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
            c.name.supportRichText = false;
            MenuUI.Place(c.name.rectTransform, new Vector2(0f, 0.52f), new Vector2(0.62f, 1f), new Vector2(54f, 0f), new Vector2(0f, -4f));
            MenuUI.Fit(c.name, 12);
            c.clan = MenuUI.Label(filled, "", 18, IronFaunaPalette.OrangeJointCore, TextAnchor.MiddleLeft, FontStyle.Bold);
            c.clan.supportRichText = false;
            MenuUI.Place(c.clan.rectTransform, new Vector2(0.62f, 0.52f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(-12f, -4f));
            MenuUI.Fit(c.clan, 10);
            c.cls = MenuUI.Label(filled, "", 17, IronFaunaPalette.UiTextDim, TextAnchor.MiddleLeft, FontStyle.Bold);
            c.cls.supportRichText = false;
            MenuUI.Place(c.cls.rectTransform, new Vector2(0f, 0f), new Vector2(0.56f, 0.52f), new Vector2(22f, 6f), Vector2.zero);
            MenuUI.Fit(c.cls, 9);

            c.pill = MenuUI.Panel(filled, "Pill", IronFaunaPalette.PartyNotReady);
            MenuUI.Place(c.pill.rectTransform, new Vector2(0.56f, 0.1f), new Vector2(0.78f, 0.46f), Vector2.zero, Vector2.zero);
            c.pillText = MenuUI.Label(c.pill.rectTransform, "", 15, IronFaunaPalette.UiPanel, TextAnchor.MiddleCenter, FontStyle.Bold);
            MenuUI.Fill(c.pillText.rectTransform);
            MenuUI.Fit(c.pillText, 8);

            c.kick = IconButton(filled, LobbyIcons.Icon.Kick, new Vector2(0.80f, 0.06f), new Vector2(0.89f, 0.5f), IronFaunaPalette.MaroonRear, IronFaunaPalette.CrimsonFront,
                () => { if (c.memberId > 0) _party.Kick(c.memberId); });
            c.promote = IconButton(filled, LobbyIcons.Icon.Promote, new Vector2(0.905f, 0.06f), new Vector2(0.99f, 0.5f), IronFaunaPalette.UiButton, IronFaunaPalette.UiSelect,
                () => { if (c.memberId > 0) _party.Promote(c.memberId); });
            AddTip(c.kick, "KICK");
            AddTip(c.promote, "PROMOTE");

            // empty seat
            var empty = MenuUI.NewRect(rt, "Empty");
            MenuUI.Fill(empty);
            c.empty = empty.gameObject;
            c.invite = MenuUI.CreateButton(empty, "+  INVITE FRIEND", 21, IronFaunaPalette.WithAlpha(IronFaunaPalette.UiButton, 0.9f), IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, Invite);
            MenuUI.Place((RectTransform)c.invite.transform, new Vector2(0f, 0.42f), new Vector2(1f, 1f), new Vector2(20f, 0f), new Vector2(-12f, -8f));
            c.inviteText = c.invite.GetComponentInChildren<Text>();
            c.codeText = MenuUI.Label(empty, "", 16, IronFaunaPalette.UiTextDim, TextAnchor.MiddleCenter, FontStyle.Bold);
            c.codeText.supportRichText = false;
            MenuUI.Place(c.codeText.rectTransform, Vector2.zero, new Vector2(1f, 0.42f), new Vector2(20f, 4f), new Vector2(-12f, 0f));
            MenuUI.Fit(c.codeText, 9);
            return c;
        }

        private static Image Icon(RectTransform parent, LobbyIcons.Icon icon, Vector2 topLeft, float size, bool centred = false)
        {
            var img = MenuUI.Panel(parent, "Icon_" + icon, IronFaunaPalette.UiText);
            img.sprite = LobbyIcons.Get(icon);
            img.preserveAspect = true;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            if (centred)
            {
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
            }
            else
            {
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = topLeft;
            }
            rt.sizeDelta = new Vector2(size, size);
            return img;
        }

        private static Button IconButton(RectTransform parent, LobbyIcons.Icon icon, Vector2 aMin, Vector2 aMax, Color normal, Color hover, UnityEngine.Events.UnityAction onClick)
        {
            var b = MenuUI.CreateButton(parent, "", 10, normal, hover, IronFaunaPalette.UiText, onClick);
            var rt = (RectTransform)b.transform;
            MenuUI.Place(rt, aMin, aMax, Vector2.zero, Vector2.zero);
            Icon(rt, icon, Vector2.zero, 28f, true);
            return b;
        }

        private static void AddTip(Button b, string text)
        {
            var t = MenuUI.Label(b.transform, text, 11, IronFaunaPalette.UiTextDim, TextAnchor.UpperCenter, FontStyle.Bold);
            var rt = t.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 2f);
            rt.sizeDelta = new Vector2(20f, 16f);
        }

        private static InputField BuildField(Transform parent)
        {
            var rt = MenuUI.NewRect(parent, "CodeField");
            var bg = rt.gameObject.AddComponent<Image>();
            bg.color = IronFaunaPalette.ShadowSlate;
            var field = rt.gameObject.AddComponent<InputField>();
            var text = MenuUI.Label(rt, "", 21, IronFaunaPalette.UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Place(text.rectTransform, Vector2.zero, Vector2.one, new Vector2(12f, 2f), new Vector2(-12f, -2f));
            text.supportRichText = false;
            var ph = MenuUI.Label(rt, "FRIEND'S JOIN CODE OR IP", 17, IronFaunaPalette.UiTextDim, TextAnchor.MiddleLeft, FontStyle.Italic);
            MenuUI.Place(ph.rectTransform, Vector2.zero, Vector2.one, new Vector2(12f, 2f), new Vector2(-12f, -2f));
            field.textComponent = text;
            field.placeholder = ph;
            field.targetGraphic = bg;
            field.characterLimit = 48;
            return field;
        }

        // ------------------------------------------------------------------ behaviour
        private void ToggleDrawer()
        {
            _open = !_open;
            _drawer.SetActive(_open);
            Refresh();
        }

        private void Invite()
        {
            if (!_party.Online)
            {
                _party.HostParty();
                if (!_open) ToggleDrawer();
                return;
            }
            if (_party.IsHost && _party.Connected)
            {
                GUIUtility.systemCopyBuffer = _party.JoinCode;
                _party.Say($"JOIN CODE {_party.JoinCode} COPIED - SEND IT TO A FRIEND");
            }
            else if (_party.IsMember) _party.Say("ONLY THE SQUAD HOST CAN INVITE");
        }

        private void OnAction(int which)
        {
            var p = _party;
            if (p.Failed)
            {
                if (which == 0) { if (p.IsHost) p.HostParty(); else p.JoinParty(_lastJoinCode); }
                else p.LeaveParty();
                return;
            }
            if (!p.Online)
            {
                if (which == 0) p.HostParty();
                return;
            }
            if (p.IsHost)
            {
                if (which == 0) Invite();
                else p.LeaveParty("SQUAD DISBANDED");
            }
            else
            {
                if (which == 0) p.ToggleReady();
                else p.LeaveParty("YOU LEFT THE SQUAD");
            }
        }

        private void ShowToast(string line)
        {
            if (_toast == null) return;
            _toast.text = line;
            _toastT = 4f;
        }

        private void Update()
        {
            if (_root == null) return;
            bool show = !MechBrawlMatch.Running;
            if (_root.gameObject.activeSelf != show) _root.gameObject.SetActive(show);
            if (!show) return;

#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && kb.tabKey.wasPressedThisFrame && !TypingInField()) ToggleDrawer();
#else
            if (Input.GetKeyDown(KeyCode.Tab) && !TypingInField()) ToggleDrawer();
#endif
            if (_toastT > 0f)
            {
                _toastT -= Time.unscaledDeltaTime;
                var c = _toast.color;
                c.a = Mathf.Clamp01(_toastT * 2f);
                _toast.color = c;
                // the toast sits under the drawer when it is open
                float y = _open ? -80f - ((RectTransform)_drawer.transform).rect.height : -70f;
                _toast.rectTransform.anchoredPosition = new Vector2(0f, y);
            }
            else if (_toast.text.Length > 0) _toast.text = "";

            _refreshT -= Time.unscaledDeltaTime;
            if (_refreshT <= 0f) { _refreshT = 0.5f; Refresh(); }
        }

        private static bool TypingInField()
        {
            var es = EventSystem.current;
            if (es == null || es.currentSelectedGameObject == null) return false;
            var f = es.currentSelectedGameObject.GetComponent<InputField>();
            return f != null && f.isFocused;
        }

        private void Refresh()
        {
            if (_party == null || _barLabel == null) return;
            var p = _party;
            int n = p.Members.Count;
            _barLabel.text = $"SQUAD ({n}/{PartySession.MaxMembers})";
            _crown.color = p.IsHost ? IronFaunaPalette.HostCrown : IronFaunaPalette.WithAlpha(IronFaunaPalette.UiTextDim, 0.6f);
            _dot.color = !p.Online ? IronFaunaPalette.PartyNotReady : p.Failed ? IronFaunaPalette.UiStatusBad : p.Connected ? IronFaunaPalette.PartyReady : IronFaunaPalette.HazardYellow;
            _micIcon.sprite = LobbyIcons.Get(p.SoundsMuted ? LobbyIcons.Icon.MicMuted : LobbyIcons.Icon.Mic);
            _micIcon.color = p.SoundsMuted ? IronFaunaPalette.MicMuted : IronFaunaPalette.MicLive;
            _chevron.sprite = LobbyIcons.Get(_open ? LobbyIcons.Icon.ChevronUp : LobbyIcons.Icon.ChevronDown);
            if (!_open) return;

            _status.text = p.Status;
            for (int i = 0; i < _cards.Count; i++)
            {
                var c = _cards[i];
                bool seated = i < n;
                c.filled.SetActive(seated);
                c.empty.SetActive(!seated);
                if (seated)
                {
                    var m = p.Members[i];
                    c.memberId = m.id;
                    c.crown.enabled = m.isHost;
                    c.name.text = m.local ? $"{m.name}  (YOU)" : m.name;
                    c.clan.text = string.IsNullOrEmpty(m.clan) ? "" : $"<{m.clan}>";
                    c.cls.text = $"{m.weight} CHASSIS  //  LV {m.level}";
                    c.pill.color = m.isHost ? IronFaunaPalette.HostCrown : m.ready ? IronFaunaPalette.PartyReady : IronFaunaPalette.PartyNotReady;
                    c.pillText.text = m.isHost ? "HOST" : m.ready ? "READY" : "NOT READY";
                    bool hostTools = p.IsHost && p.Connected && !m.local && m.id > 0;
                    c.kick.gameObject.SetActive(hostTools);
                    c.promote.gameObject.SetActive(hostTools);
                    c.bg.color = IronFaunaPalette.WithAlpha(m.local ? IronFaunaPalette.UiButton : IronFaunaPalette.DarkIron, 0.92f);
                }
                else
                {
                    c.memberId = -1;
                    c.invite.interactable = !p.IsMember;
                    c.inviteText.text = p.IsMember ? "OPEN SEAT" : "+  INVITE FRIEND";
                    c.codeText.text = !p.Online ? "OPENS A ROOM AND GIVES YOU A CODE TO SHARE"
                        : p.IsHost ? (p.Connected ? $"JOIN CODE  {p.JoinCode}   (CLICK TO COPY)" : "OPENING ROOM...")
                        : "THE HOST CAN INVITE MORE FRIENDS";
                }
            }

            bool failed = p.Failed;
            _joinRow.SetActive(!p.Online || failed);
            _actB.gameObject.SetActive(p.Online);
            if (failed)
            {
                _actAText.text = "RETRY";
                _actBText.text = "CANCEL";
                _actA.interactable = true;
            }
            else if (!p.Online)
            {
                _actAText.text = "HOST PARTY";
                _actA.interactable = !p.NetLent;
            }
            else if (p.IsHost)
            {
                _actAText.text = "COPY CODE";
                _actBText.text = "DISBAND";
                _actA.interactable = p.Connected;
            }
            else
            {
                _actAText.text = p.LocalReady ? "UNREADY" : "READY UP";
                _actBText.text = "LEAVE";
                _actA.interactable = p.Connected;
            }
        }
    }
}
