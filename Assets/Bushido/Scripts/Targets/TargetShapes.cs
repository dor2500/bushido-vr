using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bushido
{
    // The recipes. Points follow difficulty: hard, thin, small or fast things are worth more.
    public static partial class TargetFactory
    {
        static TargetMesh.Profile Outline() => new TargetMesh.Profile();

        // ---------- Standing targets ----------
        static readonly float[] ties = { 0.07f, 0.31f, 0.69f, 0.93f }; // must match the cords painted in TargetPaint

        static Spec Tatami(int variant)
        {
            // single, double, thick, then guided: single right, single left, double right, double left
            int size = variant < 3 ? variant : variant < 5 ? 0 : 1;
            int lean = variant < 3 ? 0 : variant % 2 == 1 ? 1 : -1;
            float R = new[] { 0.049f, 0.07f, 0.092f }[size];
            const float y0 = 0.58f, H = 0.85f;
            const int rings = 14;
            var p = Outline().Mat(1).Flat(R).To(0, y0).Mat(0);
            for (int i = 0; i <= rings; i++)
            {
                float v = i / (float)rings, tie = 0;
                foreach (float t in ties) tie = Mathf.Max(tie, 1 - Mathf.Abs(v - t) / 0.06f);
                if (i == rings) p.Mat(1).Flat(R);
                p.To(R * (1 - 0.05f * tie), y0 + H * v, v); // pinched where the cords are tied
            }
            p.To(0, y0 + H);
            // The radius grows once around, leaving the small step of a rolled mat
            var m = new TargetMesh().Lathe(p, 20, (r, y, th) => r * (0.985f + 0.03f * Mathf.Repeat(th / 6.2831853f - 0.25f, 1)));
            var s = Make("Tatami", m, CutMatter.Straw, new[] { 10f, 16f, 24f }[size], new[] { 3f, 3.8f, 4.6f }[size], Rgb(0xE3CC7C), Toon("tatami/cap", 0, 0.2f),
                Toon(lean == 0 ? "tatami" : lean > 0 ? "tatami/right" : "tatami/left", 0, 0.4f), Toon("tatami/cap", 0, 0.2f));
            s.anchored = true;
            s.maxCuts = 5;
            if (lean != 0)
            {
                // The painted line is y = k x through the middle of the roll, 0.055 of the height at the side
                float k = lean * 0.055f * H / R;
                s.guide = true;
                s.guideNormal = new Vector3(-k, 1, 0).normalized;
                s.guidePoint = new Vector3(0, y0 + H * 0.5f, 0);
                s.value += 3;
            }
            var stand = new TargetMesh()
                .Box(new Vector3(0, 0.03f, 0), new Vector3(0.44f, 0.06f, 0.07f)).Box(new Vector3(0, 0.032f, 0), new Vector3(0.07f, 0.064f, 0.44f))
                .Rod(new Vector3(0, 0.05f, 0), new Vector3(0, y0 - 0.03f, 0), 0.026f, 0.022f, 8)
                .Rod(new Vector3(0, y0 - 0.03f, 0), new Vector3(0, y0 - 0.001f, 0), R * 0.8f, R * 0.8f, 12);
            return s.Attach("Stand", stand, Vector3.zero, true, Toon("wood/plank"));
        }

        static Spec Bamboo(int variant)
        {
            float R = new[] { 0.036f, 0.045f, 0.028f }[variant], In = R * 0.72f;
            const float H = 1.6f, Seg = H / 5;
            var p = Outline().Mat(1).Flat(R).To(0, 0).Mat(0).To(R, 0, 0);
            for (int i = 1; i < 5; i++)
            {
                float y = i * Seg;
                p.To(R * 0.985f, y - 0.022f, (y - 0.022f) / H).To(R * 1.08f, y - 0.005f, (y - 0.005f) / H)
                 .To(R * 1.08f, y + 0.005f, (y + 0.005f) / H).To(R * 0.97f, y + 0.016f, (y + 0.016f) / H);
            }
            // The top is an open cut end: over the rim and down to the last diaphragm
            p.Mat(1).Flat(R).To(R, H, 1).Flat(R).To(In, H).Flat(R).To(In, 4 * Seg + 0.01f).To(0, 4 * Seg + 0.01f);
            var m = new TargetMesh().Lathe(p, 16);
            for (int i = 0; i < 4; i++) // sealed air chambers, so every cut shows a ring
            {
                float hi = (i + 1) * Seg - 0.008f, lo = i * Seg + 0.012f;
                m.Lathe(Outline().Mat(1).Flat(R).To(0, hi).Flat(R).To(In, hi).Flat(R).To(In, lo).To(0, lo), 16);
            }
            string[] skin = { "bamboo/green", "bamboo/gold", "bamboo/black" };
            var s = Make("Bamboo", m, CutMatter.Wood, new[] { 16f, 20f, 18f }[variant], new[] { 4f, 4.6f, 3.8f }[variant], Rgb(0xD9D89A), Toon("bamboo/cap", 0, 0.2f),
                Toon(skin[variant], 0.35f), Toon("bamboo/cap", 0, 0.2f));
            s.anchored = true;
            s.maxCuts = 4;
            var foot = new TargetMesh().Lathe(Outline().Mat(0).To(0, 0).To(0.17f, 0, 0.2f).To(0.13f, 0.035f, 0.5f).To(0.06f, 0.06f, 0.8f).To(0, 0.065f, 1), 12);
            s.Attach("Mound", foot, Vector3.zero, false, Toon("moss"));
            for (int i = 3; i < 5; i++)
            {
                float side = i == 3 ? 1 : -1;
                var twig = new TargetMesh();
                var dir = new Vector3(side * 0.8f, 0.55f, 0.35f);
                twig.Rod(Vector3.zero, dir * 0.22f, 0.004f, 0.002f, 4, 0.4f, 0.6f);
                for (int j = 0; j < 9; j++)
                {
                    float a = j * 2.4f;
                    twig.Leaf(dir * (0.06f + j * 0.02f), dir * 0.6f + new Vector3(Mathf.Cos(a), -0.35f, Mathf.Sin(a)), Vector3.up, 0.13f, 0.022f);
                }
                s.Attach("Twig", twig, new Vector3(side * R, i * Seg, 0), false, Toon("leaves/bamboo"));
            }
            return s;
        }

        static Spec Tree(int variant)
        {
            // maple, pine, cherry; trunks 7, 13 and 10 cm thick at cutting height
            float R = new[] { 0.036f, 0.066f, 0.052f }[variant], bow = new[] { 0.03f, 0.09f, 0.06f }[variant];
            string id = new[] { "maple", "pine", "cherry" }[variant];
            const float H = 1.95f;
            Vector3 Bend(float y) => new Vector3(bow * Mathf.Sin(y * 2.4f), 0, bow * 0.5f * Mathf.Sin(y * 3.1f));
            var p = Outline().Mat(1).Flat(R * 1.8f).To(0, 0).Mat(0);
            for (int i = 0; i < 14; i++)
            {
                float t = i / 14f;
                p.To(R * (1.05f - 0.55f * t * t + 0.7f * Mathf.Exp(-t * 14)), H * t, t * 2);
            }
            p.To(0, H, 2);
            var m = new TargetMesh().Lathe(p, 12,
                (r, y, th) => r * (1 + 0.16f * (TargetPaint.Noise(Mathf.Cos(th) * 1.8f + 5, y * 3, Mathf.Sin(th) * 1.8f + variant * 9) - 0.5f)), q => q + Bend(q.y));
            var s = Make("Tree", m, CutMatter.Wood, new[] { 26f, 42f, 34f }[variant], new[] { 5f, 6.5f, 5.8f }[variant],
                new[] { Rgb(0xE65A28), Rgb(0x4B8A5C), Rgb(0xF9C2D2) }[variant], Toon("wood/" + id, 0, 0.2f), Toon("bark/" + id), Toon("wood/" + id, 0, 0.2f));
            s.anchored = true;
            s.maxCuts = 2;
            var mound = new TargetMesh().Lathe(Outline().Mat(0).To(0, 0).To(0.3f, 0, 0.2f).To(0.23f, 0.03f, 0.5f).To(0.1f, 0.055f, 0.8f).To(0, 0.06f, 1), 14);
            s.Attach("Mound", mound, Vector3.zero, false, Toon("moss"));

            var leaves = Toon("leaves/" + id, 0, 0.6f);
            for (int i = 0; i < 5; i++)
            {
                // Boughs start above the cutting zone; the last one is the crown
                bool crown = i == 4;
                float y = crown ? H * 0.95f : 1.42f + i * 0.13f, a = i * 2.4f + 0.7f;
                Vector3 root = Bend(y) + Vector3.up * y;
                Vector3 dir = crown ? new Vector3(0, 0.25f, 0) : new Vector3(Mathf.Cos(a) * 0.36f, 0.2f, Mathf.Sin(a) * 0.36f + 0.05f);
                var b = new TargetMesh().Rod(Vector3.zero, dir, R * 0.42f, R * 0.18f, 5, 0.02f, 0.07f);
                for (int j = 0; j < 3; j++)
                {
                    float ja = a + (j - 1) * 1.7f, spread = j == 0 ? 0 : 0.17f;
                    Vector3 c = dir + new Vector3(Mathf.Cos(ja) * spread, j * 0.05f, Mathf.Sin(ja) * spread);
                    Vector3 size = variant == 1 ? new Vector3(0.21f, 0.055f, 0.19f) : new Vector3(0.17f, 0.12f, 0.16f) * (variant == 2 ? 1.1f : 0.95f);
                    b.Blob(c, size * (1 - j * 0.12f), 9, 6, 0.3f, i * 3 + j, 0.15f, 1);
                }
                for (int j = 0; j < 30; j++) // loose leaves break up the silhouette
                {
                    float t = j * 2.399f, up = (j % 7) / 6f - 0.45f, w = Mathf.Sqrt(1 - up * up);
                    var n = new Vector3(Mathf.Cos(t) * w, up, Mathf.Sin(t) * w);
                    Vector3 reach = variant == 1 ? new Vector3(0.27f, 0.07f, 0.25f) : new Vector3(0.25f, 0.17f, 0.24f);
                    b.Leaf(dir + Vector3.Scale(n, reach) + Vector3.up * 0.04f, n + Vector3.down * (variant == 1 ? -0.5f : 0.4f), Vector3.up + n * 0.3f,
                        variant == 1 ? 0.09f : 0.065f, variant == 0 ? 0.05f : variant == 1 ? 0.012f : 0.042f, 0.2f, 0.95f);
                }
                s.Attach(crown ? "Crown" : "Bough", b, root, false, leaves);
            }
            return s;
        }

        // ---------- Bottles: a solid body up to the liquid, then a glass wall around an air cavity ----------
        static Spec Milk(int variant)
        {
            string id = "milk/" + new[] { "plain", "berry", "coffee" }[variant];
            const float top = 0.24f, level = 0.17f, c = -top / 2; // thrown, so centred
            // 0 milk seen through the glass, 1 empty glass, 2 paper lid
            var body = Outline().Mat(0).To(0, c, 0.01f).Hard();
            foreach (var q in new[] { (0.04f, 0f), (0.045f, 0.006f), (0.045f, 0.05f), (0.045f, 0.1f), (0.045f, 0.132f), (0.0415f, 0.151f) })
                body.To(q.Item1, c + q.Item2, q.Item2 / level);
            body.Mat(1).To(0.033f, c + level, 1).To(0.025f, c + 0.187f, 0.2f).To(0.022f, c + 0.203f, 0.4f).To(0.022f, c + 0.222f, 0.6f)
                .To(0.0265f, c + 0.227f, 0.7f).To(0.0265f, c + 0.237f, 0.8f).Mat(2).Flat(0.022f).To(0.022f, c + 0.237f).To(0.021f, c + top).To(0, c + top);
            var m = new TargetMesh().Lathe(body, 20);
            m.Lathe(Outline().Mat(1).To(0, c + 0.232f).To(0.018f, c + 0.232f).To(0.018f, c + 0.203f).To(0.021f, c + 0.186f)
                .Mat(0).To(0.0285f, c + level + 0.001f, 0.98f).To(0, c + level + 0.001f, 0.9f), 20);
            var s = Make("Milk", m, CutMatter.Glass, 18, 4.4f, new[] { Rgb(0xFFFBF0), Rgb(0xF5AFC0), Rgb(0xB98556) }[variant], Toon(id + "/cap", 0.4f, 0.2f),
                Toon(id, 0.8f, 0.7f), Look.Glass(new Color(0.8f, 0.95f, 0.92f, 0.35f)), Toon("milk/lid"));
            return s;
        }

        static Spec Water(int variant)
        {
            string id = variant == 0 ? "water/moon" : "water/storm";
            const float top = 0.25f, level = 0.192f, c = -top / 2;
            // 0 water, 1 empty plastic, 2 label, 3 screw cap
            var body = Outline().Mat(0).To(0, c + 0.008f).To(0.022f, c).To(0.032f, c + 0.004f).To(0.035f, c + 0.014f, 0.1f);
            for (int i = 0; i < 2; i++) body.To(0.035f, c + 0.03f + i * 0.02f, 0.2f).To(0.0325f, c + 0.037f + i * 0.02f, 0.25f);
            body.To(0.035f, c + 0.065f, 0.4f).Mat(2).To(0.035f, c + 0.07f, 0).To(0.035f, c + 0.105f, 0.5f).Mat(0).To(0.035f, c + 0.14f, 1)
                .To(0.0325f, c + 0.147f, 0.7f).To(0.035f, c + 0.155f, 0.75f).To(0.034f, c + 0.175f, 0.9f).Mat(1).To(0.029f, c + level).To(0.017f, c + 0.214f, 0.5f)
                .To(0.0125f, c + 0.222f, 0.7f).Mat(3).To(0.0125f, c + 0.229f).Hard().To(0.0165f, c + 0.2295f)
                .To(0.0165f, c + 0.248f).Hard().To(0.0155f, c + top).To(0, c + top);
            var m = new TargetMesh().Lathe(body, 18);
            m.Lathe(Outline().Mat(1).To(0, c + 0.226f).To(0.0105f, c + 0.226f).To(0.0105f, c + 0.2215f).To(0.015f, c + 0.2125f)
                .Mat(0).To(0.0265f, c + level + 0.001f).To(0, c + level + 0.001f), 18);
            var tint = variant == 0 ? new Color(0.45f, 0.78f, 0.95f, 0.6f) : new Color(0.42f, 0.85f, 0.74f, 0.6f);
            var s = Make("Water", m, CutMatter.Plastic, 13, 3.2f, variant == 0 ? Rgb(0xA9DDF4) : Rgb(0xB4EBDC), Toon(id + "/cap", 0.5f, 0.2f),
                Look.Glass(tint), Look.Glass(new Color(0.9f, 0.97f, 1, 0.25f)), Toon(id, 0.3f), Look.Toon(Rgb(0x2358B8), null, 0.4f));
            return s;
        }

        // ---------- Fruit ----------
        class FruitDef
        {
            public string id;
            public float r, tall, value, speed, gloss;
            public int juice;
            public Func<float, float, Vector2> shape;            // (cos, sin) of the latitude to (radius, height), unit sphere scale
            public Func<float, float, float, float> radial;      // extra shape around the axis
            public Action<Spec, float> extras;                   // attachments; the float is the top of the fruit
        }

        static readonly FruitDef[] fruits =
        {
            new FruitDef { id = "watermelon", r = 0.12f, tall = 1.08f, value = 8, speed = 2.4f, gloss = 0.4f, juice = 0xF2474C, extras = Stem },
            new FruitDef { id = "orange", r = 0.049f, tall = 0.96f, value = 11, speed = 1.9f, gloss = 0.2f, juice = 0xFFA63A },
            new FruitDef { id = "apple", r = 0.048f, tall = 0.95f, value = 12, speed = 2.1f, gloss = 0.6f, juice = 0xFBF0C8, extras = StemAndLeaf,
                shape = (c, s) => new Vector2(c * (1 + 0.1f * s), s - 0.22f * Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 14)) },
            new FruitDef { id = "lemon", r = 0.04f, tall = 1, value = 14, speed = 1.9f, gloss = 0.3f, juice = 0xFFF07C,
                shape = (c, s) => new Vector2(Mathf.Pow(c, 1.15f), s * 1.14f + 0.2f * s * Mathf.Pow(Mathf.Abs(s), 16)) },
            new FruitDef { id = "kiwi", r = 0.036f, tall = 1.22f, value = 15, speed = 1.8f, juice = 0x9DD03F },
            new FruitDef { id = "pomegranate", r = 0.054f, tall = 0.94f, value = 14, speed = 2.4f, gloss = 0.4f, juice = 0xD01C3A, extras = Calyx,
                radial = (r, y, th) => r * (1 + 0.025f * Mathf.Cos(th * 6)) },
            new FruitDef { id = "pineapple", r = 0.068f, tall = 1.5f, value = 13, speed = 2.8f, juice = 0xFFDB4F, extras = PineCrown,
                shape = (c, s) => new Vector2(Mathf.Pow(c, 0.6f), s) },
            new FruitDef { id = "coconut", r = 0.068f, tall = 1.02f, value = 22, speed = 4.4f, juice = 0xFFFDF4 },
            new FruitDef { id = "melon", r = 0.085f, tall = 0.97f, value = 9, speed = 2.3f, juice = 0xFDBE70, extras = Stem,
                radial = (r, y, th) => r * (1 - 0.03f * Mathf.Pow(Mathf.Abs(Mathf.Cos(th * 4)), 6)) },
            new FruitDef { id = "peach", r = 0.048f, tall = 0.94f, value = 12, speed = 1.7f, juice = 0xFFC45C, extras = StemAndLeaf,
                shape = (c, s) => new Vector2(c, s - (s > 0 ? 0.16f * Mathf.Pow(s, 12) : 0)),
                radial = (r, y, th) => { float d = Mathf.Repeat(th - 4.712389f + Mathf.PI, Mathf.PI * 2) - Mathf.PI; return r * (1 - 0.08f * Mathf.Exp(-d * d * 9)); } },
            new FruitDef { id = "dragon", r = 0.055f, tall = 1.28f, value = 14, speed = 2, gloss = 0.3f, juice = 0xF45E9A, extras = DragonCrown,
                radial = (r, y, th) => r * (1 + 0.05f * Mathf.Cos(th * 6 + y * 70)) },
        };

        static Spec Fruit(int variant)
        {
            var f = fruits[variant];
            const int rings = 14, seg = 24;
            var p = Outline().Mat(0);
            float top = 0;
            for (int i = 0; i <= rings; i++)
            {
                float v = i / (float)rings, a = (v - 0.5f) * Mathf.PI;
                bool pole = i == 0 || i == rings;
                float c = pole ? 0 : Mathf.Cos(a), sn = i == 0 ? -1 : i == rings ? 1 : Mathf.Sin(a);
                Vector2 q = f.shape == null ? new Vector2(c, sn) : f.shape(c, sn);
                top = q.y * f.r * f.tall;
                p.To(pole ? 0 : q.x * f.r, top, v);
            }
            var m = new TargetMesh().Lathe(p, seg, f.radial);
            Material skin = Toon(f.id, f.gloss), flesh = Toon(f.id + "/cap", 0.15f, 0.2f);
            bool hollow = f.id == "coconut";
            if (hollow)
            {
                float r = f.r * 0.62f;
                var cavity = Outline().Mat(1).Flat(f.r);
                for (int i = 8; i >= 0; i--)
                {
                    float a = (i / 8f - 0.5f) * Mathf.PI;
                    cavity.To(i == 0 || i == 8 ? 0 : Mathf.Cos(a) * r, Mathf.Sin(a) * r);
                }
                m.Lathe(cavity, 16);
            }
            var s = Make(f.id, m, CutMatter.Flesh, f.value, f.speed, Rgb(f.juice), flesh, hollow ? new[] { skin, flesh } : new[] { skin });
            f.extras?.Invoke(s, top);
            return s;
        }

        static void Stem(Spec s, float top) =>
            s.Attach("Stem", new TargetMesh().Rod(new Vector3(0, -0.006f, 0), new Vector3(0.006f, 0.02f, 0.004f), 0.006f, 0.0045f, 6), new Vector3(0, top, 0), false, Toon("stem"));

        static void StemAndLeaf(Spec s, float top) =>
            s.Attach("Stem", new TargetMesh().Rod(new Vector3(0, -0.004f, 0), new Vector3(0.004f, 0.024f, 0), 0.0022f, 0.003f, 5, 0.4f, 0.5f)
                .Leaf(new Vector3(0.002f, 0.013f, 0), new Vector3(1, 0.45f, -0.3f), Vector3.up, 0.05f, 0.022f), new Vector3(0, top, 0), false, Toon("stem"));

        static void Calyx(Spec s, float top)
        {
            var m = new TargetMesh().Rod(new Vector3(0, -0.005f, 0), new Vector3(0, 0.009f, 0), 0.013f, 0.011f, 10);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3;
                var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                m.Leaf(o * 0.008f + Vector3.up * 0.005f, o * 0.45f + Vector3.up, o, 0.022f, 0.013f);
            }
            s.Attach("Crown", m, new Vector3(0, top, 0), false, Toon("pomegranate"));
        }

        static void PineCrown(Spec s, float top)
        {
            var m = new TargetMesh();
            for (int i = 0; i < 26; i++)
            {
                float a = i * 2.399f, t = i / 25f;
                var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                m.Leaf(o * 0.014f * (1 - t) + Vector3.up * (t * 0.03f - 0.012f), o * (1.15f - t) + Vector3.up * (0.7f + t), o, Mathf.Lerp(0.07f, 0.1f, t), 0.017f);
            }
            s.Attach("Crown", m, new Vector3(0, top, 0), false, Toon("stem"));
        }

        static void DragonCrown(Spec s, float top)
        {
            var m = new TargetMesh();
            for (int i = 0; i < 10; i++)
            {
                float a = i * 2.399f;
                var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                m.Leaf(o * 0.012f - Vector3.up * 0.007f, o * (0.9f - i * 0.06f) + Vector3.up, o, 0.045f, 0.015f);
            }
            s.Attach("Crown", m, new Vector3(0, top, 0), false, Toon("stem"));
        }

        // ---------- Thrown steel ----------
        static Spec Shuriken(int variant)
        {
            // four points, eight points, six points, five swept blades
            var o = new List<Vector2>();
            int n = new[] { 4, 8, 6, 5 }[variant];
            float R = new[] { 0.066f, 0.06f, 0.062f, 0.066f }[variant], valley = new[] { 0.36f, 0.62f, 0.5f, 0.42f }[variant];
            void P(float deg, float r) => o.Add(new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad)) * r * R);
            for (int i = 0; i < n; i++)
            {
                float step = 360f / n, a = 90 + i * step, near = Mathf.Lerp(1, valley, 0.78f);
                if (variant == 3) { P(a, 1); P(a + step * 0.3f, 0.82f); P(a + step * 0.62f, 0.62f); P(a + step * 0.72f, valley); P(a + step * 0.86f, 0.66f); }
                else { P(a, 1); P(a + step * 0.32f, near); P(a + step * 0.5f, valley); P(a + step * 0.68f, near); }
            }
            var m = new TargetMesh().Star(o, R * 0.14f, 0.005f, 0.3f);
            // It crosses the reach of the blade in a blink, so timing is the test and force is not
            var s = Make("Shuriken", m, CutMatter.Metal, new[] { 36f, 40f, 38f, 45f }[variant], 1.2f, Rgb(0xFFC46B), Toon("steel/cap", 1, 0.6f),
                Toon("steel", 0.7f, 0.8f), Look.Metal(Rgb(0xC9D3E3)));
            s.spin = variant == 3 ? -1300 : 1100;
            s.outline = 0.002f;
            s.center = Vector3.zero; // the spin axis, not the middle of the bounds
            s.radius = R;
            return s;
        }

        // ---------- Lantern, rope, candle, paper ----------
        static Spec Lantern(int variant)
        {
            const float R = 0.15f, H = 0.16f;
            float Env(float y) => R * Mathf.Pow(1 - Mathf.Pow(Mathf.Abs(y) / 0.225f, 2.4f), 0.6f);
            // 0 ribbed paper, 1 lacquered rings, 2 the glowing inside
            var p = Outline().Mat(1).To(0, -H - 0.024f).Hard().To(0.082f, -H - 0.024f).Hard().To(0.082f, -H).Mat(0);
            for (int i = 0; i <= 18; i++)
            {
                float v = i / 18f, y = Mathf.Lerp(-H + 0.002f, H - 0.002f, v);
                if (i == 18) p.Mat(1);
                p.To(Env(y) - (i % 2 == 0 ? 0.0045f : 0), y, v);
            }
            p.Hard().To(0.082f, H).Hard().To(0.082f, H + 0.024f).To(0, H + 0.024f);
            var m = new TargetMesh().Lathe(p, 20);
            var glow = Outline().Mat(2).To(0, H - 0.004f);
            for (int i = 6; i >= 0; i--)
            {
                float y = Mathf.Lerp(-H + 0.004f, H - 0.004f, i / 6f);
                glow.To(Env(y) - 0.014f, y, i / 6f);
            }
            m.Lathe(glow.To(0, -H + 0.004f), 20);
            var lacquer = Look.Toon(Rgb(0x1E1822), null, 0.5f);
            var s = Make("Lantern", m, CutMatter.Paper, 10, 1.9f, Rgb(0xFFD98A), Toon("lantern/cap"),
                Toon(new[] { "lantern/red", "lantern/white", "lantern/indigo" }[variant], 0, 0.7f), lacquer, Look.Unlit(Rgb(0xFFD684)));
            var cord = new TargetMesh().Rod(new Vector3(0, -0.003f, 0), new Vector3(0, 0.16f, 0), 0.004f, 0.003f, 5).Rod(new Vector3(-0.05f, 0, 0), new Vector3(0.05f, 0, 0), 0.007f, 0.007f, 5);
            var tassel = new TargetMesh().Rod(new Vector3(0, 0.003f, 0), new Vector3(0, -0.03f, 0), 0.003f, 0.007f, 6).Rod(new Vector3(0, -0.03f, 0), new Vector3(0, -0.11f, 0), 0.008f, 0.012f, 6);
            return s.Attach("Cord", cord, new Vector3(0, H + 0.024f, 0), false, lacquer)
                .Attach("Tassel", tassel, new Vector3(0, -H - 0.024f, 0), false, Look.Toon(variant == 0 ? Rgb(0xD9A93B) : Rgb(0xC9301E)));
        }

        static Spec Rope(int variant)
        {
            float R = variant == 0 ? 0.024f : 0.031f;
            const float y0 = 0.62f, H = 0.88f;
            const int rings = 40;
            var p = Outline().Mat(1).Flat(R).To(0, y0).Mat(0);
            for (int i = 0; i <= rings; i++)
            {
                if (i == rings) p.Mat(1).Flat(R);
                p.To(R, y0 + H * i / rings, i / (float)rings);
            }
            p.To(0, y0 + H);
            // Three strands, five turns
            var m = new TargetMesh().Lathe(p, 15, (r, y, th) => r * (0.8f + 0.2f * Mathf.Abs(Mathf.Cos(1.5f * (th - (y - y0) / H * 5 * Mathf.PI * 2)))));
            var s = Make("Rope", m, CutMatter.Straw, variant == 0 ? 17 : 21, variant == 0 ? 3.4f : 3.9f, Rgb(0xE9D79C), Toon("rope/cap", 0, 0.2f),
                Toon(variant == 0 ? "rope" : "rope/festival"), Toon("rope/cap", 0, 0.2f));
            s.anchored = true;
            s.maxCuts = 3;
            // The post stands behind the rope, out of the way of the swing
            var frame = new TargetMesh().Box(new Vector3(0, 0.025f, 0.1f), new Vector3(0.34f, 0.05f, 0.42f))
                .Box(new Vector3(0, 0.82f, 0.26f), new Vector3(0.06f, 1.56f, 0.06f)).Box(new Vector3(0, 1.57f, 0.12f), new Vector3(0.05f, 0.05f, 0.36f))
                .Box(new Vector3(0, 0.31f, 0), new Vector3(0.05f, 0.53f, 0.05f)).Rod(new Vector3(0, 0.57f, 0), new Vector3(0, y0 - 0.001f, 0), R * 1.3f, R * 1.3f, 10)
                .Rod(new Vector3(0, y0 + H + 0.001f, 0), new Vector3(0, 1.55f, 0), R * 1.2f, R * 0.9f, 10);
            return s.Attach("Frame", frame, Vector3.zero, true, Toon("wood/plank"));
        }

        static Spec Candle(int variant)
        {
            const float y0 = 0.96f, H = 0.24f, R = 0.027f;
            string skin = new[] { "candle/red", "candle/white", "candle/flower" }[variant];
            string cap = variant == 0 ? "candle/red/cap" : "candle/white/cap";
            var p = Outline().Mat(1).Flat(R).To(0, y0).Mat(0);
            for (int i = 0; i <= 10; i++)
            {
                float v = i / 10f; // flared toward the top, like a Japanese warosoku
                p.To(R * (0.74f + 0.34f * v * v), y0 + H * v, v);
            }
            p.To(R * 0.98f, y0 + H + 0.004f, 1).To(R * 0.5f, y0 + H - 0.001f, 1).To(0, y0 + H - 0.003f, 1);
            var m = new TargetMesh().Lathe(p, 18);
            var s = Make("Candle", m, CutMatter.Wax, variant == 2 ? 19 : 17, 2.4f, variant == 0 ? Rgb(0xE25A44) : Rgb(0xFFF9E8),
                Toon(cap, 0.2f, 0.2f), Toon(skin, 0.35f, 0.7f), Toon(cap, 0.2f, 0.2f));
            s.anchored = true;
            s.maxCuts = 3;
            var stand = new TargetMesh().Lathe(Outline().Mat(0).To(0, 0).Hard().To(0.13f, 0).To(0.12f, 0.02f).To(0.03f, 0.045f).To(0.014f, 0.09f)
                .To(0.013f, 0.44f).To(0.026f, 0.47f).To(0.013f, 0.5f).To(0.012f, 0.88f).To(0.03f, 0.915f).To(0.072f, 0.93f).Hard().To(0.075f, 0.94f)
                .To(0.024f, 0.935f).Hard().To(0.024f, y0 - 0.001f).To(0, y0 - 0.001f), 14);
            var tip = new Vector3(0, y0 + H - 0.003f, 0);
            s.Attach("Stand", stand, Vector3.zero, true, Look.Metal(Rgb(0xA87C32)));
            s.Attach("Wick", new TargetMesh().Rod(new Vector3(0, -0.002f, 0), new Vector3(0.002f, 0.018f, 0), 0.0025f, 0.002f, 5), tip, false, Look.Ink(Rgb(0x1E1512)));
            // Two solid teardrops instead of an additive glow, so it reads as drawn fire
            var flame = new TargetMesh();
            for (int i = 0; i < 2; i++)
            {
                float k = i == 0 ? 1 : 0.55f, z = i == 0 ? 0 : -0.007f; // the bright core pokes out toward the player
                flame.Lathe(Outline().Mat(i).To(0, 0.008f).To(0.009f * k, 0.008f + 0.006f * k).To(0.0125f * k, 0.008f + 0.018f * k).To(0.008f * k, 0.008f + 0.037f * k).To(0, 0.008f + 0.067f * k),
                    8, null, q => q + new Vector3(0, 0, z));
            }
            return s.Attach("Flame", flame, tip, false, Look.Unlit(Rgb(0xF58A24)), Look.Unlit(Rgb(0xFFEFA0)));
        }

        static Spec Paper(int variant)
        {
            var edge = Look.Toon(Rgb(0xEFE6CF));
            var cap = Toon("paper/cap", 0, 0.2f);
            if (variant == 0) // hanging scroll
            {
                const float w = 0.3f, h = 0.6f;
                float Wave(float u, float v) => 0.012f * Mathf.Sin(v * 9) * (0.4f + 0.6f * Mathf.Sin(v * Mathf.PI));
                var s = Make("Scroll", new TargetMesh().Sheet(w, h, 0.004f, 4, 20, Wave), CutMatter.Paper, 12, 2.6f, Rgb(0xEFE6CF), cap, Toon("scroll"), edge);
                for (int i = 0; i < 2; i++)
                {
                    float y = (i * 2 - 1) * (h / 2 + 0.008f), over = i == 0 ? 0.03f : 0.008f;
                    var rod = new TargetMesh().Rod(new Vector3(-w / 2 - over, 0, 0), new Vector3(w / 2 + over, 0, 0), 0.012f, 0.012f, 8);
                    s.Attach(i == 0 ? "Roller" : "Rail", rod, new Vector3(0, y, Wave(0, i)), false, Toon("wood/plank"));
                }
                return s;
            }
            if (variant == 1) // talisman
            {
                var m = new TargetMesh().Sheet(0.1f, 0.28f, 0.003f, 4, 14, (u, v) => 0.01f * Mathf.Sin(v * 5 + u * 1.5f));
                var s = Make("Talisman", m, CutMatter.Paper, 22, 2.6f, Rgb(0xF3E3A9), cap, Toon("talisman"), edge);
                s.outline = 0.002f;
                return s;
            }
            // Oiled-paper umbrella, open, with its top tilted toward the player
            const float R = 0.42f, D = 0.16f;
            var tilt = Quaternion.Euler(-65, 0, 0);
            Vector3 Pose(Vector3 q) => tilt * (q - Vector3.up * D * 0.5f);
            var c = Outline().Mat(1).To(0, D - 0.006f).To(R * 0.35f, D * 0.8f - 0.006f).To(R * 0.7f, D * 0.45f - 0.006f).Hard().To(R, 0)
                .Mat(0).To(R, 0.004f, 0).To(R * 0.7f, D * 0.45f, 0.3f).To(R * 0.35f, D * 0.8f, 0.65f).To(0.03f, D * 0.985f, 0.95f).To(0, D, 1);
            // Paper sags between the 24 ribs, on both faces alike
            var canopy = new TargetMesh().Lathe(c, 48, (r, y, th) => r * (1 - 0.022f * (0.5f - 0.5f * Mathf.Cos(th * 24)) * r / R), Pose);
            var umbrella = Make("Umbrella", canopy, CutMatter.Paper, 11, 2.2f, variant == 2 ? Rgb(0xC9301E) : Rgb(0x27336B), cap,
                Toon(variant == 2 ? "umbrella/red" : "umbrella/indigo", 0, 0.4f), Look.Toon(Rgb(0xD9C08A)));
            Vector3 apex = Pose(new Vector3(0, D - 0.006f, 0)), down = tilt * Vector3.down;
            var pole = new TargetMesh().Rod(Vector3.zero, down * 0.5f, 0.007f, 0.007f, 6).Rod(down * 0.5f, down * 0.62f, 0.011f, 0.011f, 6);
            var knob = new TargetMesh().Rod(down * 0.003f, down * -0.03f, 0.018f, 0.011f, 8);
            return umbrella.Attach("Pole", pole, apex, false, Toon("wood/plank")).Attach("Knob", knob, Pose(new Vector3(0, D, 0)), false, Look.Toon(Rgb(0x1E1822)));
        }
    }
}
