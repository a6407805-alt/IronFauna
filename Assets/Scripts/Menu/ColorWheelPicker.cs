using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using IronFauna.Core;

namespace IronFauna.Menu
{
    /// <summary>
    /// Interactive HSV Color Wheel + Brightness bar built with MenuUI + IronFaunaPalette.
    /// Lets players paint any individual clamshell slot on the mech in real time.
    /// </summary>
    public sealed class ColorWheelPicker
    {
        public GameObject Root { get; private set; }
        public bool IsOpen => Root != null && Root.activeSelf;

        private Text _title;
        private Text _hexLabel;
        private Image _preview;
        private RawImage _wheelImg;
        private RawImage _valImg;
        private RectTransform _wheelCursor;
        private RectTransform _valCursor;

        private Texture2D _wheelTex;
        private Texture2D _valTex;
        private float _h, _s = 1f, _v = 0.85f;
        private Action<Color> _onChange;
        private Action<Color> _onApplyTab;
        private Action _onResetSlot;

        private static readonly Color[] QuickSwatches =
        {
            IronFaunaPalette.CrimsonFront,
            IronFaunaPalette.MaroonRear,
            IronFaunaPalette.DesertFront,
            IronFaunaPalette.CobaltFront,
            IronFaunaPalette.CobaltRear,
            IronFaunaPalette.JungleFront,
            IronFaunaPalette.HazardYellow,
            IronFaunaPalette.OrangeJointCore,
            IronFaunaPalette.CyanEnergy,
            IronFaunaPalette.CopperCoil,
            IronFaunaPalette.OffWhitePanel,
            IronFaunaPalette.ArcticRear,
            IronFaunaPalette.GunmetalFrame,
            IronFaunaPalette.DarkIron,
        };

        public static ColorWheelPicker Build(Transform parent)
        {
            var picker = new ColorWheelPicker();
            picker.BuildInternal(parent);
            return picker;
        }

        private void BuildInternal(Transform parent)
        {
            var panel = MenuUI.Panel(parent, "ColorWheelPanel", IronFaunaPalette.WithAlpha(IronFaunaPalette.UiPanel, 0.96f));
            Root = panel.gameObject;
            // Dock centered-right between the left parts panel and the stats panel
            MenuUI.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-180f, -330f), new Vector2(210f, 310f));

            var topRule = MenuUI.Panel(panel.transform, "TopRule", IronFaunaPalette.OrangeJointCore);
            MenuUI.Place(topRule.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -5f), Vector2.zero);

            var stack = MenuUI.NewRect(panel.transform, "Stack");
            MenuUI.Place(stack, Vector2.zero, Vector2.one, new Vector2(18f, 16f), new Vector2(-18f, -16f));
            MenuUI.VStack(stack.gameObject, 10f, 0);

            // Header + live swatch + hex
            var hdrRow = MenuUI.NewRect(stack, "HeaderRow");
            MenuUI.Size(hdrRow, 42f);
            MenuUI.HStack(hdrRow.gameObject, 8f, 0);

            _title = MenuUI.Label(hdrRow, "PART PAINT", 18, IronFaunaPalette.UiAccent, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuUI.Size(_title, 42f, 200f, 1f);
            MenuUI.Fit(_title, 10);

            _preview = MenuUI.Panel(hdrRow, "PreviewSwatch", IronFaunaPalette.CrimsonFront);
            MenuUI.Size(_preview, 42f, 52f);

            _hexLabel = MenuUI.Label(hdrRow, "#C8282E", 15, IronFaunaPalette.UiText, TextAnchor.MiddleRight, FontStyle.Bold);
            MenuUI.Size(_hexLabel, 42f, 80f);

            // HSV Color Wheel disc
            var wheelHolder = MenuUI.NewRect(stack, "WheelHolder");
            MenuUI.Size(wheelHolder, 240f);
            var wheelBox = MenuUI.NewRect(wheelHolder, "WheelBox");
            MenuUI.Place(wheelBox, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-115f, -115f), new Vector2(115f, 115f));

            _wheelTex = BuildWheelTexture(192);
            _wheelImg = wheelBox.gameObject.AddComponent<RawImage>();
            _wheelImg.texture = _wheelTex;
            var wheelDrag = wheelBox.gameObject.AddComponent<DragSurface>();
            wheelDrag.onPoint = OnWheelDrag;

            var wc = MenuUI.Panel(wheelBox, "WheelCursor", IronFaunaPalette.OffWhitePanel);
            wc.raycastTarget = false;
            _wheelCursor = wc.rectTransform;
            _wheelCursor.anchorMin = _wheelCursor.anchorMax = new Vector2(0.5f, 0.5f);
            _wheelCursor.sizeDelta = new Vector2(14f, 14f);
            var wcInner = MenuUI.Panel(_wheelCursor, "Inner", IronFaunaPalette.DarkIron);
            wcInner.raycastTarget = false;
            MenuUI.Place(wcInner.rectTransform, Vector2.zero, Vector2.one, new Vector2(3f, 3f), new Vector2(-3f, -3f));

            // Brightness (Value) Slider bar
            var valLbl = MenuUI.Label(stack, "BRIGHTNESS", 13, IronFaunaPalette.UiTextDim, TextAnchor.LowerLeft, FontStyle.Bold);
            MenuUI.Size(valLbl, 18f);

            var valHolder = MenuUI.NewRect(stack, "ValHolder");
            MenuUI.Size(valHolder, 28f);
            _valTex = BuildValueTexture(128);
            _valImg = valHolder.gameObject.AddComponent<RawImage>();
            _valImg.texture = _valTex;
            var valDrag = valHolder.gameObject.AddComponent<DragSurface>();
            valDrag.onPoint = OnValDrag;

            var vc = MenuUI.Panel(valHolder, "ValCursor", IronFaunaPalette.OffWhitePanel);
            vc.raycastTarget = false;
            _valCursor = vc.rectTransform;
            _valCursor.anchorMin = new Vector2(0.5f, 0f);
            _valCursor.anchorMax = new Vector2(0.5f, 1f);
            _valCursor.sizeDelta = new Vector2(8f, 6f);

            // Quick Swatches (2 rows x 7)
            var swLbl = MenuUI.Label(stack, "QUICK SWATCHES", 13, IronFaunaPalette.UiTextDim, TextAnchor.LowerLeft, FontStyle.Bold);
            MenuUI.Size(swLbl, 18f);

            for (int rowIdx = 0; rowIdx < 2; rowIdx++)
            {
                var swRow = MenuUI.NewRect(stack, "SwatchRow_" + rowIdx);
                MenuUI.Size(swRow, 32f);
                var hl = MenuUI.HStack(swRow.gameObject, 6f, 0);
                hl.childForceExpandWidth = true;
                for (int col = 0; col < 7; col++)
                {
                    int idx = rowIdx * 7 + col;
                    Color swCol = idx < QuickSwatches.Length ? QuickSwatches[idx] : IronFaunaPalette.GunmetalFrame;
                    var b = MenuUI.CreateButton(swRow, "", 12, swCol, IronFaunaPalette.OffWhitePanel, IronFaunaPalette.UiText, () => SetColor(swCol, true));
                    MenuUI.Size(b, 32f, 20f, 1f);
                }
            }

            // Action Buttons
            var btnApplyTab = MenuUI.CreateButton(stack, "PAINT WHOLE TAB", 16, IronFaunaPalette.UiSelect, IronFaunaPalette.CyanEnergy, IronFaunaPalette.UiText, () =>
            {
                _onApplyTab?.Invoke(CurrentColor());
            });
            MenuUI.Size(btnApplyTab, 40f);

            var bottomRow = MenuUI.NewRect(stack, "BottomRow");
            MenuUI.Size(bottomRow, 42f);
            var bh = MenuUI.HStack(bottomRow.gameObject, 8f, 0);
            bh.childForceExpandWidth = true;

            var btnReset = MenuUI.CreateButton(bottomRow, "RESET SLOT", 15, IronFaunaPalette.UiButton, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.UiText, () =>
            {
                _onResetSlot?.Invoke();
                Hide();
            });
            MenuUI.Size(btnReset, 42f, 80f, 1f);

            var btnClose = MenuUI.CreateButton(bottomRow, "DONE", 16, IronFaunaPalette.CrimsonFront, IronFaunaPalette.OrangeJointCore, IronFaunaPalette.UiText, Hide);
            MenuUI.Size(btnClose, 42f, 80f, 1f);

            Root.SetActive(false);
        }

        public void Open(string slotTitle, Color current, Action<Color> onChange, Action<Color> onApplyTab, Action onResetSlot)
        {
            _onChange = onChange;
            _onApplyTab = onApplyTab;
            _onResetSlot = onResetSlot;
            if (_title != null) _title.text = "PAINT // " + slotTitle.ToUpperInvariant();
            Root.SetActive(true);
            Root.transform.SetAsLastSibling();
            SetColor(current, false);
        }

        public void Hide()
        {
            if (Root != null) Root.SetActive(false);
        }

        private Color CurrentColor() => Color.HSVToRGB(_h, _s, _v);

        private void SetColor(Color c, bool notify)
        {
            Color.RGBToHSV(c, out _h, out _s, out _v);
            if (_v < 0.05f) _v = 0.05f;
            UpdateVisuals();
            if (notify) _onChange?.Invoke(CurrentColor());
        }

        private void OnWheelDrag(Vector2 uv)
        {
            float dx = (uv.x - 0.5f) * 2f;
            float dy = (uv.y - 0.5f) * 2f;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            float ang = Mathf.Atan2(dy, dx);
            if (ang < 0f) ang += Mathf.PI * 2f;
            _h = Mathf.Repeat(ang / (Mathf.PI * 2f), 1f);
            _s = Mathf.Clamp01(r);
            UpdateVisuals();
            _onChange?.Invoke(CurrentColor());
        }

        private void OnValDrag(Vector2 uv)
        {
            _v = Mathf.Clamp(uv.x, 0.08f, 1f);
            UpdateVisuals();
            _onChange?.Invoke(CurrentColor());
        }

        private void UpdateVisuals()
        {
            Color col = CurrentColor();
            if (_preview != null) _preview.color = col;
            if (_hexLabel != null) _hexLabel.text = "#" + ColorUtility.ToHtmlStringRGB(col);
            if (_wheelImg != null) _wheelImg.color = Color.HSVToRGB(0f, 0f, Mathf.Max(0.25f, _v));
            if (_wheelCursor != null && _wheelImg != null)
            {
                float rad = _wheelImg.rectTransform.rect.width * 0.5f * _s;
                float a = _h * Mathf.PI * 2f;
                _wheelCursor.anchoredPosition = new Vector2(Mathf.Cos(a) * rad, Mathf.Sin(a) * rad);
            }
            if (_valImg != null)
            {
                UpdateValueTexture();
            }
            if (_valCursor != null)
            {
                _valCursor.anchorMin = new Vector2(_v, 0f);
                _valCursor.anchorMax = new Vector2(_v, 1f);
                _valCursor.anchoredPosition = Vector2.zero;
            }
        }

        private static Texture2D BuildWheelTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "IF_ColorWheel",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
            var px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r > 1.02f)
                    {
                        px[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }
                    float ang = Mathf.Atan2(dy, dx);
                    if (ang < 0f) ang += Mathf.PI * 2f;
                    float h = ang / (Mathf.PI * 2f);
                    float s = Mathf.Clamp01(r);
                    Color c = Color.HSVToRGB(h, s, 1f);
                    c.a = Mathf.Clamp01((1.02f - r) * half * 0.6f);
                    px[y * size + x] = c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        private Texture2D BuildValueTexture(int w)
        {
            var tex = new Texture2D(w, 2, TextureFormat.RGBA32, false)
            {
                name = "IF_ColorValBar",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
            _valTex = tex;
            UpdateValueTexture();
            return tex;
        }

        private void UpdateValueTexture()
        {
            if (_valTex == null) return;
            int w = _valTex.width;
            var px = new Color32[w * 2];
            for (int x = 0; x < w; x++)
            {
                float t = x / (float)(w - 1);
                Color32 c = Color.HSVToRGB(_h, _s, Mathf.Max(0.08f, t));
                px[x] = c;
                px[w + x] = c;
            }
            _valTex.SetPixels32(px);
            _valTex.Apply();
        }

        private sealed class DragSurface : MonoBehaviour, IPointerDownHandler, IDragHandler
        {
            public Action<Vector2> onPoint;

            public void OnPointerDown(PointerEventData eventData) => Emit(eventData);
            public void OnDrag(PointerEventData eventData) => Emit(eventData);

            private void Emit(PointerEventData e)
            {
                var rt = (RectTransform)transform;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out Vector2 local))
                {
                    Rect r = rt.rect;
                    float u = Mathf.Clamp01((local.x - r.xMin) / Mathf.Max(1f, r.width));
                    float v = Mathf.Clamp01((local.y - r.yMin) / Mathf.Max(1f, r.height));
                    onPoint?.Invoke(new Vector2(u, v));
                }
            }
        }
    }
}
