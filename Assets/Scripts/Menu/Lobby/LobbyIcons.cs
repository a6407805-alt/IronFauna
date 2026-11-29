using System.Collections.Generic;
using UnityEngine;
using IronFauna.Core;

namespace IronFauna.Menu.Lobby
{
    /// <summary>
    /// Small white icon sprites drawn in code (the legacy UI font has no emoji): crown, mic, muted mic, chevrons,
    /// scrap coin, plus, kick (x), promote (up arrow) and a dot. Tint them with Image.color.
    /// </summary>
    public static class LobbyIcons
    {
        public enum Icon { Crown, Mic, MicMuted, ChevronDown, ChevronUp, Coin, Plus, Kick, Promote, Dot }

        private const int N = 64;
        private static readonly Dictionary<Icon, Sprite> Cache = new Dictionary<Icon, Sprite>();

        public static Sprite Get(Icon icon)
        {
            if (Cache.TryGetValue(icon, out var s) && s != null) return s;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false)
            {
                name = "IF_Icon_" + icon,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
            var px = new Color[N * N];
            Color on = IronFaunaPalette.UiNeutral;
            for (int y = 0; y < N; y++)
            {
                for (int x = 0; x < N; x++)
                {
                    // 4x supersampling for clean edges
                    float cover = 0f;
                    for (int sy = 0; sy < 2; sy++)
                        for (int sx = 0; sx < 2; sx++)
                        {
                            float u = (x + 0.25f + sx * 0.5f) / N;
                            float v = (y + 0.25f + sy * 0.5f) / N;
                            if (Inside(icon, u, v)) cover += 0.25f;
                        }
                    px[y * N + x] = IronFaunaPalette.WithAlpha(on, cover);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            s = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
            s.name = tex.name;
            s.hideFlags = HideFlags.DontSave;
            Cache[icon] = s;
            return s;
        }

        // u, v in 0..1, v up
        private static bool Inside(Icon icon, float u, float v)
        {
            switch (icon)
            {
                case Icon.Crown:
                {
                    if (Circle(u, v, 0.18f, 0.70f, 0.06f) || Circle(u, v, 0.5f, 0.76f, 0.065f) || Circle(u, v, 0.82f, 0.70f, 0.06f)) return true;
                    if (u < 0.12f || u > 0.88f) return false;
                    if (v > 0.16f && v < 0.30f) return true;                                     // band
                    if (v < 0.30f) return false;
                    float h = 0.10f;                                                            // body + three points
                    h = Mathf.Max(h, 0.36f * (1f - Mathf.Abs(u - 0.18f) / 0.17f));
                    h = Mathf.Max(h, 0.42f * (1f - Mathf.Abs(u - 0.50f) / 0.17f));
                    h = Mathf.Max(h, 0.36f * (1f - Mathf.Abs(u - 0.82f) / 0.17f));
                    return v < 0.30f + h;
                }
                case Icon.Mic:
                case Icon.MicMuted:
                {
                    bool mic = Capsule(u, v, 0.5f, 0.52f, 0.76f, 0.13f)                      // head
                               || (Ring(u, v, 0.5f, 0.50f, 0.20f, 0.05f) && v < 0.52f)        // cradle
                               || (Mathf.Abs(u - 0.5f) < 0.035f && v > 0.16f && v < 0.31f)    // stem
                               || (Mathf.Abs(u - 0.5f) < 0.16f && v > 0.12f && v < 0.18f);    // base
                    if (icon == Icon.Mic) return mic;
                    float slash = Mathf.Abs((u - 0.5f) + (v - 0.5f)) / 1.414f;
                    bool cut = slash < 0.09f && slash >= 0.045f;
                    return (mic && !cut) || (slash < 0.045f && u > 0.12f && u < 0.88f);
                }
                case Icon.ChevronDown:
                    return Mathf.Abs(Mathf.Abs(u - 0.5f) - (v - 0.30f)) < 0.09f && v > 0.24f && v < 0.68f;
                case Icon.ChevronUp:
                    return Mathf.Abs(Mathf.Abs(u - 0.5f) - (0.70f - v)) < 0.09f && v > 0.32f && v < 0.76f;
                case Icon.Coin:
                {
                    float d = Dist(u, v, 0.5f, 0.5f);
                    if (d > 0.42f) return false;
                    if (d > 0.34f) return true;                                   // rim
                    // a hex nut stamped in the middle
                    float a = Mathf.Atan2(v - 0.5f, u - 0.5f);
                    float hex = 0.2f / Mathf.Cos(Mathf.Repeat(a + Mathf.PI / 6f, Mathf.PI / 3f) - Mathf.PI / 6f);
                    return d < hex && d > 0.08f;
                }
                case Icon.Plus:
                    return (Mathf.Abs(u - 0.5f) < 0.07f && Mathf.Abs(v - 0.5f) < 0.32f) || (Mathf.Abs(v - 0.5f) < 0.07f && Mathf.Abs(u - 0.5f) < 0.32f);
                case Icon.Kick:
                {
                    float a = Mathf.Abs((u - 0.5f) - (v - 0.5f)) / 1.414f, b = Mathf.Abs((u - 0.5f) + (v - 0.5f)) / 1.414f;
                    bool inBox = Mathf.Abs(u - 0.5f) < 0.3f && Mathf.Abs(v - 0.5f) < 0.3f;
                    return inBox && (a < 0.06f || b < 0.06f);
                }
                case Icon.Promote:
                    return (Mathf.Abs(u - 0.5f) < 0.07f && v > 0.18f && v < 0.62f)
                           || (Mathf.Abs(Mathf.Abs(u - 0.5f) - (0.80f - v)) < 0.08f && v > 0.48f && v < 0.82f);
                default:
                    return Dist(u, v, 0.5f, 0.5f) < 0.36f;
            }
        }

        private static float Dist(float u, float v, float cx, float cy) => Mathf.Sqrt((u - cx) * (u - cx) + (v - cy) * (v - cy));
        private static bool Circle(float u, float v, float cx, float cy, float r) => Dist(u, v, cx, cy) < r;
        private static bool Ring(float u, float v, float cx, float cy, float r, float w) => Mathf.Abs(Dist(u, v, cx, cy) - r) < w * 0.5f;

        private static bool Capsule(float u, float v, float cx, float y0, float y1, float r)
        {
            float cy = Mathf.Clamp(v, y0, y1);
            return Dist(u, v, cx, cy) < r;
        }
    }
}
