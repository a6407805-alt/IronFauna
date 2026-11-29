using UnityEngine;
using UnityEngine.UI;
using IronFauna.Core;

namespace IronFauna.Menu.Lobby
{
    /// <summary>
    /// A coach's floating nameplate in the pit: host crown, [PLAYER NAME], &lt;TEAM / CLAN&gt; and a wager badge
    /// (coin + "100 SCRAP"). A small world-space canvas that always turns to face the camera and keeps a readable size.
    /// </summary>
    public sealed class CoachWorldSpaceBillboard : MonoBehaviour
    {
        public Camera viewer;
        [Tooltip("Height of the plate's anchor above the coach's feet")]
        public float height = 2.25f;

        private RectTransform _rt;
        private Image _crown, _stripe, _badge, _coin;
        private Text _name, _clan, _wager;
        private CanvasGroup _group;

        public static CoachWorldSpaceBillboard Create(Transform coach, Color corner)
        {
            var go = new GameObject("Nameplate", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            go.transform.SetParent(coach, false);
            var b = go.AddComponent<CoachWorldSpaceBillboard>();
            b.Build(corner);
            return b;
        }

        private void Build(Color corner)
        {
            var canvas = GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 5;
            _group = GetComponent<CanvasGroup>();
            _group.interactable = false;
            _group.blocksRaycasts = false;
            _rt = (RectTransform)transform;
            _rt.sizeDelta = new Vector2(300f, 120f);
            _rt.pivot = new Vector2(0.5f, 0f);
            _rt.localPosition = new Vector3(0f, height, 0f);
            _rt.localScale = Vector3.one * 0.0062f;

            var bg = MenuUI.Panel(_rt, "Plate", IronFaunaPalette.WithAlpha(IronFaunaPalette.UiPanel, 0.82f));
            MenuUI.Place(bg.rectTransform, new Vector2(0f, 0.36f), Vector2.one, Vector2.zero, Vector2.zero);
            _stripe = MenuUI.Panel(bg.rectTransform, "Corner", corner);
            MenuUI.Place(_stripe.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -5f), Vector2.zero);

            _crown = MenuUI.Panel(bg.rectTransform, "Crown", IronFaunaPalette.HostCrown);
            _crown.sprite = LobbyIcons.Get(LobbyIcons.Icon.Crown);
            _crown.preserveAspect = true;
            var crt = _crown.rectTransform;
            crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 1f);
            crt.pivot = new Vector2(0.5f, 0f);
            crt.anchoredPosition = new Vector2(0f, 2f);
            crt.sizeDelta = new Vector2(44f, 44f);

            _name = MenuUI.Label(bg.rectTransform, "", 38, IronFaunaPalette.UiText, TextAnchor.MiddleCenter, FontStyle.Bold);
            _name.supportRichText = false;
            MenuUI.Place(_name.rectTransform, new Vector2(0f, 0.42f), Vector2.one, new Vector2(10f, 0f), new Vector2(-10f, -6f));
            MenuUI.Fit(_name, 16);
            _clan = MenuUI.Label(bg.rectTransform, "", 24, IronFaunaPalette.OrangeJointCore, TextAnchor.MiddleCenter, FontStyle.Bold);
            _clan.supportRichText = false;
            MenuUI.Place(_clan.rectTransform, Vector2.zero, new Vector2(1f, 0.44f), new Vector2(10f, 2f), new Vector2(-10f, 0f));
            MenuUI.Fit(_clan, 10);

            _badge = MenuUI.Panel(_rt, "Wager", IronFaunaPalette.WithAlpha(IronFaunaPalette.DarkIron, 0.9f));
            MenuUI.Place(_badge.rectTransform, new Vector2(0.16f, 0f), new Vector2(0.84f, 0.32f), Vector2.zero, Vector2.zero);
            _coin = MenuUI.Panel(_badge.rectTransform, "Coin", IronFaunaPalette.ScrapGold);
            _coin.sprite = LobbyIcons.Get(LobbyIcons.Icon.Coin);
            _coin.preserveAspect = true;
            MenuUI.Place(_coin.rectTransform, new Vector2(0f, 0.1f), new Vector2(0f, 0.9f), new Vector2(8f, 0f), new Vector2(40f, 0f));
            _wager = MenuUI.Label(_badge.rectTransform, "", 24, IronFaunaPalette.ScrapGold, TextAnchor.MiddleLeft, FontStyle.Bold);
            _wager.supportRichText = false;
            MenuUI.Place(_wager.rectTransform, Vector2.zero, Vector2.one, new Vector2(48f, 0f), new Vector2(-6f, 0f));
            MenuUI.Fit(_wager, 10);
            _badge.gameObject.SetActive(false);
        }

        public void SetIdentity(string playerName, string clan, bool isHost, Color corner)
        {
            if (_name == null) return;
            _name.text = string.IsNullOrEmpty(playerName) ? "PILOT" : playerName;
            _clan.text = string.IsNullOrEmpty(clan) ? "" : $"<{clan}>";
            _crown.enabled = isHost;
            _stripe.color = corner;
        }

        /// <summary>Shows "coin 100 SCRAP" under the plate (0 hides it).</summary>
        public void SetWager(int stake, Color pickColor)
        {
            if (_badge == null) return;
            bool on = stake > 0;
            if (_badge.gameObject.activeSelf != on) _badge.gameObject.SetActive(on);
            if (!on) return;
            _wager.text = $"{stake} SCRAP";
            _badge.color = IronFaunaPalette.WithAlpha(IronFaunaPalette.Lerp(IronFaunaPalette.DarkIron, pickColor, 0.25f), 0.92f);
        }

        private void LateUpdate()
        {
            var cam = viewer != null ? viewer : Camera.main;
            if (cam == null || _rt == null) return;
            Vector3 toCam = transform.position - cam.transform.position;
            if (toCam.sqrMagnitude < 1e-4f) return;
            transform.rotation = Quaternion.LookRotation(toCam.normalized, cam.transform.up);
            // keep a readable size: grow a little with distance
            float d = toCam.magnitude;
            _rt.localScale = Vector3.one * Mathf.Clamp(0.0042f + d * 0.00022f, 0.0042f, 0.0105f);
            _group.alpha = Mathf.Clamp01((d - 1.5f) / 2f);
        }
    }
}
