using UnityEngine;
using IronFauna.Core;
using P = IronFauna.Core.IronFaunaPalette;

namespace IronFauna.Brawl
{
    /// <summary>
    /// Ring-side crowds for the venues (owner 2026-11-29: "a dealership with angry employees surrounding in a circle",
    /// an illegal fight club, a Roman colosseum). Primitive figures (legs, torso, head, two arms on shoulder pivots,
    /// style details) that face the middle of the arena, animated by one <see cref="CrowdAnimator"/> per crowd.
    /// </summary>
    public static class BrawlCrowd
    {
        public enum Style { Employees, Rowdy, Romans }

        /// <summary>
        /// Rows of figures on a circle round the arena centre. <paramref name="groundY"/> gives the floor height at a point
        /// (stands pass a rising function). Returns the animator so callers can tune it.
        /// </summary>
        public static CrowdAnimator Ring(Transform parent, Style style, float radius, int rows, int perRow, float rowStep,
            System.Func<float, float, int, float> groundY, System.Random rng, float gapFrom = 0f, float gapTo = 0f)
        {
            var root = new GameObject("Crowd_" + style).transform;
            root.SetParent(parent, false);
            var anim = root.gameObject.AddComponent<CrowdAnimator>();
            for (int row = 0; row < rows; row++)
            {
                float r = radius + row * rowStep;
                int n = perRow + row * 2;
                float offset = row * 0.5f / n;
                for (int i = 0; i < n; i++)
                {
                    float a = (i / (float)n + offset) * Mathf.PI * 2f + ((float)rng.NextDouble() - 0.5f) * 0.6f / n * Mathf.PI * 2f;
                    float deg = Mathf.Repeat(a * Mathf.Rad2Deg, 360f);
                    if (gapTo > gapFrom && deg >= gapFrom && deg <= gapTo) continue;   // leave room (an emperor's box, a door)
                    float rr = r + ((float)rng.NextDouble() - 0.5f) * rowStep * 0.4f;
                    float x = Mathf.Cos(a) * rr, z = Mathf.Sin(a) * rr;
                    var fig = Figure(root, style, rng);
                    fig.body.localPosition = fig.basePos = new Vector3(x, groundY(x, z, row), z);
                    fig.body.localRotation = Quaternion.LookRotation(new Vector3(-x, 0f, -z)) * Quaternion.Euler(0f, ((float)rng.NextDouble() - 0.5f) * 30f, 0f);
                    float scale = Mathf.Lerp(0.92f, 1.08f, (float)rng.NextDouble());
                    fig.body.localScale = Vector3.one * scale;
                    anim.figures.Add(fig);
                }
            }
            return anim;
        }

        private static CrowdAnimator.Figure Figure(Transform root, Style style, System.Random rng)
        {
            Color skin = rng.NextDouble() < 0.5 ? P.CoachSkin : P.CoachSkinDark;
            Color shirt, pants, accent;
            CrowdAnimator.Gesture g;
            float energy = Mathf.Lerp(0.35f, 1f, (float)rng.NextDouble());
            switch (style)
            {
                case Style.Employees:
                    // salespeople in shirts and ties or dealership polos, furious that their stock is getting smashed
                    bool polo = rng.NextDouble() < 0.4;
                    shirt = polo ? P.DealerBlue : P.ShirtWhite;
                    pants = rng.NextDouble() < 0.5 ? P.SlacksDark : P.ShowroomTrim;
                    accent = rng.NextDouble() < 0.5 ? P.DealerRed : P.CobaltFront;
                    g = rng.NextDouble() < 0.55 ? CrowdAnimator.Gesture.ShakeFists : rng.NextDouble() < 0.6 ? CrowdAnimator.Gesture.Point : CrowdAnimator.Gesture.Jump;
                    energy = Mathf.Lerp(0.6f, 1f, (float)rng.NextDouble());
                    break;
                case Style.Romans:
                    shirt = P.ShirtWhite;
                    pants = P.ShirtWhite;
                    accent = rng.NextDouble() < 0.3 ? P.ImperialPurple : rng.NextDouble() < 0.5 ? P.CrimsonFront : P.GoldTrim;
                    g = rng.NextDouble() < 0.4 ? CrowdAnimator.Gesture.FistPump : rng.NextDouble() < 0.5 ? CrowdAnimator.Gesture.Wave : CrowdAnimator.Gesture.Clap;
                    break;
                default:
                {
                    Color[] tops = { P.ClubHoodie, P.SlacksDark, P.MaroonRear, P.CobaltRear, P.ShadowSlate, P.DesertRear, P.JungleRear };
                    shirt = tops[rng.Next(tops.Length)];
                    pants = rng.NextDouble() < 0.6 ? P.SlacksDark : P.CobaltRear;
                    accent = P.ClubBulb;
                    g = rng.NextDouble() < 0.45 ? CrowdAnimator.Gesture.FistPump : rng.NextDouble() < 0.5 ? CrowdAnimator.Gesture.ShakeFists : CrowdAnimator.Gesture.Jump;
                    break;
                }
            }

            var body = new GameObject("Spectator").transform;
            body.SetParent(root, false);
            VenueMotion.Piece(body, "Legs", PrimitiveType.Cube, new Vector3(0f, 0.45f, 0f), new Vector3(0.36f, 0.9f, 0.22f), pants);
            VenueMotion.Piece(body, "Torso", PrimitiveType.Capsule, new Vector3(0f, 1.2f, 0f), new Vector3(0.44f, 0.36f, 0.28f), shirt);
            VenueMotion.Piece(body, "Head", PrimitiveType.Sphere, new Vector3(0f, 1.68f, 0f), new Vector3(0.23f, 0.26f, 0.24f), skin);
            switch (style)
            {
                case Style.Employees:
                    if (shirt == P.ShirtWhite) VenueMotion.Piece(body, "Tie", PrimitiveType.Cube, new Vector3(0f, 1.25f, 0.145f), new Vector3(0.07f, 0.36f, 0.02f), accent);
                    else VenueMotion.Piece(body, "Lanyard", PrimitiveType.Cube, new Vector3(0f, 1.2f, 0.145f), new Vector3(0.1f, 0.14f, 0.02f), P.OffWhitePanel);
                    break;
                case Style.Romans:
                    VenueMotion.Piece(body, "Sash", PrimitiveType.Cube, new Vector3(0f, 1.25f, 0f), new Vector3(0.47f, 0.1f, 0.31f), accent, false, Quaternion.Euler(0f, 0f, 35f));
                    break;
                default:
                    if (rng.NextDouble() < 0.4) VenueMotion.Piece(body, "Hood", PrimitiveType.Sphere, new Vector3(0f, 1.71f, -0.03f), new Vector3(0.27f, 0.28f, 0.27f), shirt);
                    break;
            }
            Transform Arm(float side)
            {
                var sh = new GameObject(side < 0f ? "ShoulderL" : "ShoulderR").transform;
                sh.SetParent(body, false);
                sh.localPosition = new Vector3(side * 0.27f, 1.42f, 0f);
                Color sleeve = style == Style.Romans ? skin : shirt;
                VenueMotion.Piece(sh, "Arm", PrimitiveType.Capsule, new Vector3(0f, -0.3f, 0f), new Vector3(0.12f, 0.3f, 0.12f), sleeve);
                VenueMotion.Piece(sh, "Hand", PrimitiveType.Sphere, new Vector3(0f, -0.62f, 0f), new Vector3(0.11f, 0.11f, 0.11f), skin);
                return sh;
            }
            return new CrowdAnimator.Figure
            {
                body = body,
                armL = Arm(-1f),
                armR = Arm(1f),
                phase = (float)rng.NextDouble() * 10f,
                energy = energy,
                gesture = g,
            };
        }
    }
}
