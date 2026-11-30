using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using IronFauna.Core;
using IronFauna.Menu;

namespace IronFauna.Brawl
{
    /// <summary>
    /// Between rounds of an offline brawl / squad brawl / co-op act (owner 2026-11-29: "in between rounds you should be
    /// able to access the garage with shop, locker, forge, trade, coach and blk mkt"). Shows the result and the six garage
    /// hub doors, NEXT ROUND and MAIN MENU. The tournament bracket gets the same door row via <see cref="HubDoors"/>.
    /// </summary>
    public sealed class BrawlIntermission
    {
        public static readonly string[] HubLabels = { "SHOP", "LOCKER", "FORGE", "TRADE", "COACH", "BLK MKT" };

        private Canvas _canvas;
        private Transform _root;

        public bool IsVisible => _canvas != null && _canvas.gameObject.activeSelf;

        public void Build(Transform parent)
        {
            MenuUI.EnsureEventSystem();
            _canvas = MenuUI.CreateCanvas("BrawlIntermissionCanvas", 22);
            _canvas.transform.SetParent(parent, false);
            _root = _canvas.transform;
            _canvas.gameObject.SetActive(false);
        }

        public void Hide()
        {
            if (_canvas != null) _canvas.gameObject.SetActive(false);
        }

        /// <summary>The six hub doors as a 3 × 2 grid; onHub gets 0 SHOP .. 5 BLK MKT.</summary>
        public static void HubDoors(Transform parent, System.Action<int> onHub, float rowHeight = 50f)
        {
            var grid = MenuUI.NewRect(parent, "GarageDoors");
            MenuUI.Size(grid, rowHeight * 2f + 8f);
            var g = grid.gameObject.AddComponent<GridLayoutGroup>();
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = 3;
            g.spacing = new Vector2(8f, 8f);
            g.childAlignment = TextAnchor.MiddleCenter;
            var fitter = grid.gameObject.AddComponent<GridCellFitter>();
            fitter.columns = 3;
            fitter.rowHeight = rowHeight;
            for (int i = 0; i < HubLabels.Length; i++)
            {
                int idx = i;
                Color normal = i == 5 ? IronFaunaPalette.Lerp(IronFaunaPalette.UiButton, IronFaunaPalette.ContrabandRed, 0.45f)
                             : i == 2 ? IronFaunaPalette.Lerp(IronFaunaPalette.UiButton, IronFaunaPalette.OrangeJointCore, 0.3f)
                             : IronFaunaPalette.UiButton;
                Color hover = i == 5 ? IronFaunaPalette.ContrabandRed : i == 2 ? IronFaunaPalette.OrangeJointCore : IronFaunaPalette.CyanEnergy;
                var b = MenuUI.CreateButton(grid, HubLabels[i], 22, normal, hover, IronFaunaPalette.UiText, () => onHub?.Invoke(idx));
                var t = b.GetComponentInChildren<Text>();
                if (t != null) MenuUI.Fit(t, 12);
            }
        }

        public void Show(string result, string reward, string nextLabel, UnityAction onNext, System.Action<int> onHub, UnityAction onMainMenu)
        {
            if (_canvas == null) return;
            for (int i = _root.childCount - 1; i >= 0; i--) Object.Destroy(_root.GetChild(i).gameObject);
            _canvas.gameObject.SetActive(true);

            var dim = MenuUI.Panel(_root, "Dim", IronFaunaPalette.WithAlpha(IronFaunaPalette.StudioBackdrop, 0.55f));
            MenuUI.Fill(dim.rectTransform);

            var card = MenuUI.Panel(_root, "Card", IronFaunaPalette.WithAlpha(IronFaunaPalette.UiPanel, 0.96f));
            MenuUI.Place(card.rectTransform, new Vector2(0.32f, 0.16f), new Vector2(0.68f, 0.84f), Vector2.zero, Vector2.zero);
            var rule = MenuUI.Panel(card.transform, "Rule", IronFaunaPalette.CrimsonFront);
            MenuUI.Place(rule.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -6f), Vector2.zero);

            var stack = MenuUI.NewRect(card.transform, "Stack");
            MenuUI.Place(stack, Vector2.zero, Vector2.one, new Vector2(32f, 28f), new Vector2(-32f, -30f));
            MenuUI.VStack(stack.gameObject, 12f, 0);

            var head = MenuUI.Label(stack, "INTERMISSION", 22, IronFaunaPalette.UiTextDim, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Size(head, 30f);
            var res = MenuUI.Label(stack, result, 46, IronFaunaPalette.UiText, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Size(res, 64f);
            MenuUI.Fit(res, 18);
            if (!string.IsNullOrEmpty(reward))
            {
                var rw = MenuUI.Label(stack, reward, 20, IronFaunaPalette.HazardYellow, TextAnchor.MiddleLeft, FontStyle.Bold);
                MenuUI.Size(rw, 30f);
                MenuUI.Fit(rw, 11);
            }

            var gap = MenuUI.NewRect(stack, "Gap");
            MenuUI.Size(gap, 6f);
            var sub = MenuUI.Label(stack, "GARAGE  //  SPEND YOUR SCRAP BEFORE THE NEXT BELL", 18, IronFaunaPalette.CyanEnergy, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Size(sub, 26f);
            MenuUI.Fit(sub, 11);
            HubDoors(stack, onHub);

            MenuUI.Spacer(stack, 0f, flexible: true);
            var next = MenuUI.CreateButton(stack, nextLabel, 28, IronFaunaPalette.CrimsonFront, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.UiText, onNext);
            MenuUI.Size(next, 64f);
            var menu = MenuUI.CreateButton(stack, "MAIN MENU", 22, IronFaunaPalette.UiButton, IronFaunaPalette.UiSelect, IronFaunaPalette.UiText, onMainMenu);
            MenuUI.Size(menu, 48f);
        }
    }

    /// <summary>Keeps a GridLayoutGroup's cells filling its width (cell width = width / columns).</summary>
    public sealed class GridCellFitter : MonoBehaviour
    {
        public int columns = 3;
        public float rowHeight = 50f;
        private GridLayoutGroup _grid;
        private RectTransform _rt;
        private float _lastW = -1f;

        private void LateUpdate()
        {
            if (_grid == null) { _grid = GetComponent<GridLayoutGroup>(); _rt = (RectTransform)transform; }
            float w = _rt.rect.width;
            if (Mathf.Abs(w - _lastW) < 0.5f || w <= 0f) return;
            _lastW = w;
            float cw = (w - _grid.spacing.x * (columns - 1)) / columns;
            _grid.cellSize = new Vector2(Mathf.Max(40f, cw), rowHeight);
        }
    }
}
