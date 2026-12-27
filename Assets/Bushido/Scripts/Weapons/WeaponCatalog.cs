using System.Collections.Generic;
using UnityEngine;

namespace Bushido
{
    public static class WeaponCatalog
    {
        static readonly List<WeaponDef> all = new List<WeaponDef>();
        static readonly Dictionary<string, WeaponDef> byId = new Dictionary<string, WeaponDef>();
        static readonly Dictionary<string, WeaponStyle> styles = new Dictionary<string, WeaponStyle>();

        public static IReadOnlyList<WeaponDef> All => all;

        /// Null when the id is unknown, e.g. from an old save.
        public static WeaponDef Get(string id) => id != null && byId.TryGetValue(id, out var d) ? d : null;

        internal static WeaponStyle StyleOf(WeaponDef d) => styles.TryGetValue(d.id, out var s) ? s : new WeaponStyle();

        static void Add(WeaponClass cls, string id, string nameHe, string descHe, float start, float length, float curve,
            float mass, float sharp, float control, uint accent, WeaponStyle style, bool doubleEdged = false)
        {
            var d = new WeaponDef
            {
                id = id, nameHe = nameHe, descHe = descHe, cls = cls, bladeStart = start, bladeLength = length, curvature = curve,
                mass = mass, sharpness = sharp, control = control, accent = Hex(accent), doubleEdged = doubleEdged
            };
            all.Add(d); byId[id] = d; styles[id] = style;
        }

        static Color Hex(uint c) => new Color((c >> 16 & 255) / 255f, (c >> 8 & 255) / 255f, (c & 255) / 255f);

        /// Width keys as t, millimetres pairs.
        static Vector2[] W(params float[] k)
        {
            var w = new Vector2[k.Length / 2];
            for (int i = 0; i < w.Length; i++) w[i] = new Vector2(k[2 * i], k[2 * i + 1] / 1000);
            return w;
        }

        static WeaponCatalog()
        {
            const WeaponClass K = WeaponClass.Katana, N = WeaponClass.Knife, S = WeaponClass.Sword, L = WeaponClass.Legendary;

            // ---------- katana family ----------
            Add(K, "katana", "קטאנה", "החרב הקלאסית של הסמוראי: מאוזנת, חדה וסלחנית במידה.", 0.10f, 0.71f, 0.016f, 1.1f, 0.82f, 0.72f, 0xC8362B,
                new WeaponStyle { menuki = true, wrap = Hex(0x1E2340) });

            Add(K, "uchigatana", "אוצ׳יגטאנה", "קצרה וקלה מהקטאנה, נולדה לשליפה מהירה ולחיתוך באותה תנועה.", 0.10f, 0.65f, 0.013f, 0.95f, 0.78f, 0.77f, 0x3E6B4F,
                new WeaponStyle { hamon = WeaponHamon.Scallop, guard = WeaponGuard.Mokko, wrap = Hex(0x2C4A38), under = Hex(0xE2D6B4), trim = Hex(0xB87A3C), gripLen = 0.22f, menuki = true });

            Add(K, "wakizashi", "ואקיזאשי", "החרב הקצרה שלא עוזבת את החגורה. זריזה מאוד, אבל צריך להתקרב.", 0.09f, 0.48f, 0.010f, 0.65f, 0.75f, 0.86f, 0xD98A2B,
                new WeaponStyle { width = W(0, 29, 1, 21), tipLen = 0.07f, hamon = WeaponHamon.Clove, guard = WeaponGuard.Openwork, guardSize = 0.034f, wrap = Hex(0x7A3B1E), gripLen = 0.165f, gripRadius = new Vector2(0.012f, 0.0165f) });

            Add(K, "tachi", "טאצ׳י", "חרב פרשים ארוכה ומקומרת. חותכת עמוק בתנועות רחבות.", 0.10f, 0.80f, 0.021f, 1.3f, 0.87f, 0.62f, 0xD4A73A,
                new WeaponStyle { width = W(0, 33, 1, 20), profile = WeaponProfile.RidgeGroove, grooveEnd = 0.82f, hamon = WeaponHamon.Clove, guard = WeaponGuard.Wheel, guardSize = 0.041f, wrap = Hex(0x8C6A1F), under = Hex(0xF2E8CC), guardColor = Hex(0x5A4312), gripLen = 0.26f, gripBend = 0.006f, menuki = true, tassel = true });

            Add(K, "nodachi", "נודאצ׳י", "חרב שדה ענקית. כבדה ואיטית, אבל כמעט שום דבר לא עוצר אותה.", 0.11f, 1.02f, 0.023f, 2.1f, 0.96f, 0.45f, 0x6B1F2A,
                new WeaponStyle { width = W(0, 37, 1, 27), thick = 0.0044f, tipLen = 0.045f, profile = WeaponProfile.RidgeGroove, grooveEnd = 0.55f, guard = WeaponGuard.Round, guardSize = 0.046f, wrap = Hex(0x5A1620), under = Hex(0x1C1C22), gripLen = 0.36f, gripRadius = new Vector2(0.014f, 0.0195f), menuki = true });

            Add(K, "ninjato", "נינג׳אטו", "להב ישר וקצר עם מגן מרובע. פשוטה, שקטה ומדויקת.", 0.10f, 0.58f, 0.001f, 0.8f, 0.72f, 0.88f, 0x4B4F5C,
                new WeaponStyle { width = W(0, 28, 1, 25), tipLen = 0.05f, tipPow = 1, hamon = WeaponHamon.None, steelColor = Hex(0x737A88), guard = WeaponGuard.Square, guardSize = 0.04f, wrap = Hex(0x18181C), under = Hex(0x3A3D47), trim = Hex(0x5E626E), gripShape = WeaponGripShape.Straight, gripLen = 0.21f });

            Add(K, "shirasaya", "שירסאיה", "להב משובח בידית עץ חשופה, בלי מגן. חדה להפליא, אבל קשה לאחוז בה ביציבות.", 0.085f, 0.72f, 0.016f, 0.9f, 0.91f, 0.57f, 0xE8D3A2,
                new WeaponStyle { hamon = WeaponHamon.Wave, steelColor = Hex(0xB9C4D2), habaki = 0, guard = WeaponGuard.None, grip = WeaponGrip.Wood, gripShape = WeaponGripShape.Straight, wrap = Hex(0xE3C48E), under = Hex(0xC79F62), gripLen = 0.25f, gripRadius = new Vector2(0.0135f, 0.019f), pommel = WeaponPommel.None });

            Add(K, "black_blade", "הלהב השחור", "פלדה שחורה עם קו חיסום אדום. חדה וכבדה, ולא סולחת על זווית עקומה.", 0.10f, 0.74f, 0.015f, 1.35f, 0.93f, 0.52f, 0xD5202A,
                new WeaponStyle { hamon = WeaponHamon.Clove, steel = WeaponSteel.Black, steelColor = Hex(0x23242C), thick = 0.004f, guard = WeaponGuard.Hex, guardSize = 0.04f, guardColor = Hex(0x111114), trim = Hex(0x9C1B22), wrap = Hex(0x141418), under = Hex(0xA81E26), gripLen = 0.26f, menuki = true });

            Add(K, "iaito", "איאיטו", "חרב אימונים קהה. דורשת מהירות אמיתית, אבל סולחת כמעט על כל זווית.", 0.10f, 0.70f, 0.015f, 0.85f, 0.35f, 0.97f, 0x4A7FB5,
                new WeaponStyle { hamon = WeaponHamon.Straight, steelColor = Hex(0xC4C8CC), profile = WeaponProfile.RidgeGroove, grooveEnd = 0.86f, guard = WeaponGuard.Round, guardSize = 0.036f, guardColor = Hex(0x6B7078), trim = Hex(0xA9B0BA), wrap = Hex(0x2F5E8E), under = Hex(0xF1F1EA) });

            // ---------- knives ----------
            Add(N, "tanto", "טאנטו", "פגיון סמוראים. קטן, חד ומדויק, לחיתוכים מקרוב.", 0.075f, 0.28f, 0.004f, 0.32f, 0.80f, 0.90f, 0x8E3B6D,
                new WeaponStyle { width = W(0, 27, 1, 21), tipLen = 0.16f, profile = WeaponProfile.Knife, hamon = WeaponHamon.Wave, habaki = 0.016f, guard = WeaponGuard.Mokko, guardSize = 0.026f, wrap = Hex(0x5B2347), gripLen = 0.115f, gripRadius = new Vector2(0.0115f, 0.0155f), menuki = true });

            Add(N, "kunai", "קונאי", "להב עלה דו־צדדי עם טבעת. קליל ופראי, חותך לשני הכיוונים.", 0.06f, 0.17f, 0, 0.26f, 0.60f, 0.88f, 0x59616E,
                new WeaponStyle { width = W(0, 13, 0.25f, 38, 1, 5), thick = 0.0048f, tipLen = 0.06f, tipPow = 1, tipRise = 0.5f, profile = WeaponProfile.Diamond, hamon = WeaponHamon.None, steelColor = Hex(0x565C68), habaki = 0, guard = WeaponGuard.None, grip = WeaponGrip.Cord, gripShape = WeaponGripShape.Straight, wrap = Hex(0xB9A988), under = Hex(0xE6DBC2), guardColor = Hex(0x565C68), gripLen = 0.105f, gripRadius = new Vector2(0.0075f, 0.0085f), pommel = WeaponPommel.Ring }, true);

            Add(N, "gyuto", "סכין שף", "סכין מטבח יפנית מפלדה מקופלת. מלכת הפירות, אבל קשה לה עם חומרים קשים.", 0.07f, 0.24f, 0.002f, 0.24f, 0.88f, 0.80f, 0x2F7E8C,
                new WeaponStyle { width = W(0, 40, 0.3f, 38, 0.7f, 28, 1, 12), thick = 0.0014f, tipLen = 0.3f, tipPow = 2, tipRise = 0.45f, profile = WeaponProfile.Kitchen, hamon = WeaponHamon.None, steel = WeaponSteel.Folded, steelColor = Hex(0xB4BEC9), habaki = 0, guard = WeaponGuard.None, grip = WeaponGrip.Wood, gripShape = WeaponGripShape.Straight, wrap = Hex(0x6B3A22), under = Hex(0x8E5633), gripLen = 0.13f, gripRadius = new Vector2(0.011f, 0.0135f), pommel = WeaponPommel.Cap, guardColor = Hex(0x17171A) });

            Add(N, "bowie", "סכין בואי", "סכין ציד רחבה וכבדה. מכה חזק יותר מכל סכין אחרת, על חשבון הדיוק.", 0.075f, 0.26f, 0.004f, 0.55f, 0.84f, 0.70f, 0x9A5B2C,
                new WeaponStyle { width = W(0, 36, 0.58f, 38, 0.68f, 33, 0.85f, 22, 1, 9), thick = 0.0032f, tipLen = 0.3f, tipPow = 2, profile = WeaponProfile.Knife, hamon = WeaponHamon.None, habaki = 0, guard = WeaponGuard.Cross, guardSize = 0.034f, guardColor = Hex(0xB08D45), trim = Hex(0xD8B765), grip = WeaponGrip.Scales, gripShape = WeaponGripShape.Fingers, wrap = Hex(0x5A3218), under = Hex(0x8A5429), gripLen = 0.115f, gripRadius = new Vector2(0.0115f, 0.0165f) });

            Add(N, "karambit", "קרמביט", "טופר מעוקל עם טבעת לאצבע. קצרה מכולן, אבל היד שולטת בה לגמרי.", 0.06f, 0.13f, -0.014f, 0.2f, 0.68f, 0.95f, 0x3FA66B,
                new WeaponStyle { width = W(0, 30, 0.4f, 27, 1, 9), tipLen = 0.45f, tipPow = 1.5f, tipRise = 0.1f, profile = WeaponProfile.Knife, hamon = WeaponHamon.None, steelColor = Hex(0x4D5560), habaki = 0, guard = WeaponGuard.None, grip = WeaponGrip.Scales, gripShape = WeaponGripShape.Fingers, wrap = Hex(0x20382C), under = Hex(0x2F6B49), trim = Hex(0x9BA5AE), guardColor = Hex(0x4D5560), gripLen = 0.105f, gripRadius = new Vector2(0.0095f, 0.015f), gripBend = -0.012f, pommel = WeaponPommel.Ring });

            // ---------- other swords ----------
            Add(S, "longsword", "חרב ארוכה", "חרב אבירים ישרה בעלת שני להבים. טווח מצוין ומשקל שמרגישים.", 0.10f, 0.88f, 0, 1.5f, 0.76f, 0.70f, 0x35589C,
                new WeaponStyle { width = W(0, 38, 1, 21), thick = 0.0034f, tipLen = 0.1f, tipPow = 1.5f, tipRise = 0.5f, profile = WeaponProfile.Fuller, grooveEnd = 0.6f, hamon = WeaponHamon.None, steelColor = Hex(0xA9B2BF), habaki = 0, guard = WeaponGuard.Cross, guardSize = 0.1f, guardColor = Hex(0x8E97A5), trim = Hex(0xC9A24B), grip = WeaponGrip.Leather, wrap = Hex(0x2B3F73), under = Hex(0xB99A55), gripShape = WeaponGripShape.Swell, gripLen = 0.2f, gripRadius = new Vector2(0.0135f, 0.0165f), pommel = WeaponPommel.Wheel }, true);

            Add(S, "rapier", "רפייר", "להב דק וארוך של סייפים. מהירה מאוד, אבל נתקעת בחומר עבה.", 0.09f, 0.98f, 0, 0.95f, 0.45f, 0.78f, 0xB9C4D6,
                new WeaponStyle { width = W(0, 20, 1, 9), thick = 0.0036f, tipLen = 0.08f, tipPow = 1.2f, tipRise = 0.5f, profile = WeaponProfile.Diamond, hamon = WeaponHamon.None, steelColor = Hex(0xB8C1CE), habaki = 0.012f, guard = WeaponGuard.Rapier, guardSize = 0.05f, guardColor = Hex(0x9AA5B5), trim = Hex(0xD9B65A), grip = WeaponGrip.Cord, wrap = Hex(0x8A7A4C), under = Hex(0xE5D9A8), gripShape = WeaponGripShape.Swell, gripLen = 0.105f, gripRadius = new Vector2(0.0115f, 0.013f), pommel = WeaponPommel.Urn }, true);

            Add(S, "scimitar", "סימיטר", "סהר של פלדה מהמדבר. הקימור מושך את החיתוך ומעמיק אותו.", 0.09f, 0.76f, 0.040f, 1.0f, 0.86f, 0.63f, 0xE0A030,
                new WeaponStyle { width = W(0, 30, 0.6f, 32, 0.75f, 40, 1, 24), tipLen = 0.22f, tipPow = 1.7f, tipRise = 0.8f, profile = WeaponProfile.SabreFuller, grooveEnd = 0.6f, hamon = WeaponHamon.None, steel = WeaponSteel.Folded, steelColor = Hex(0xA8B0BC), habaki = 0, guard = WeaponGuard.Cross, guardSize = 0.062f, guardColor = Hex(0xC08E35), trim = Hex(0xF0CE74), grip = WeaponGrip.Scales, wrap = Hex(0x2A1B14), under = Hex(0x5B3A26), gripShape = WeaponGripShape.Straight, gripLen = 0.12f, gripRadius = new Vector2(0.0125f, 0.0155f), gripBend = -0.016f, pommel = WeaponPommel.Hook });

            Add(S, "jian", "ג׳יאן", "חרב סינית ישרה עם גדיל. קלה, מאוזנת ומתגמלת יד עדינה.", 0.10f, 0.73f, 0, 0.8f, 0.68f, 0.82f, 0xC4272F,
                new WeaponStyle { width = W(0, 32, 1, 21), thick = 0.0034f, tipLen = 0.08f, tipPow = 1.3f, tipRise = 0.5f, profile = WeaponProfile.Diamond, hamon = WeaponHamon.None, steel = WeaponSteel.Folded, steelColor = Hex(0xBAC4CE), habaki = 0.01f, guard = WeaponGuard.Wings, guardSize = 0.042f, guardColor = Hex(0xB5892F), trim = Hex(0xE7C566), grip = WeaponGrip.Leather, wrap = Hex(0x5E1B1E), under = Hex(0xD6AE55), gripShape = WeaponGripShape.Swell, gripLen = 0.13f, gripRadius = new Vector2(0.0125f, 0.0145f), pommel = WeaponPommel.Ball, tassel = true }, true);

            Add(S, "dao", "דאו", "להב רחב שמתרחב לקראת הקצה. חובטת כמו גרזן וחותכת כמו חרב.", 0.09f, 0.66f, 0.016f, 1.45f, 0.90f, 0.60f, 0xE04A1F,
                new WeaponStyle { width = W(0, 34, 0.72f, 56, 0.86f, 48, 1, 26), thick = 0.0036f, tipLen = 0.2f, tipPow = 1.9f, tipRise = 0.85f, profile = WeaponProfile.SabreFuller, grooveEnd = 0.66f, hamon = WeaponHamon.None, habaki = 0, guard = WeaponGuard.Dish, guardSize = 0.048f, guardColor = Hex(0xB5892F), trim = Hex(0xE7C566), grip = WeaponGrip.Cord, wrap = Hex(0xA8321E), under = Hex(0xE8842E), gripShape = WeaponGripShape.Straight, gripLen = 0.135f, gripRadius = new Vector2(0.0125f, 0.0155f), gripBend = -0.01f, pommel = WeaponPommel.Ring, tassel = true });

            Add(S, "gladius", "גלדיוס", "חרב הלגיונרים. קצרה, רחבה ויציבה, טובה לתנועות קצרות.", 0.09f, 0.52f, 0, 0.9f, 0.74f, 0.83f, 0x9E2B25,
                new WeaponStyle { width = W(0, 38, 0.45f, 32, 0.78f, 38, 1, 28), thick = 0.0036f, tipLen = 0.22f, tipPow = 1.15f, tipRise = 0.5f, profile = WeaponProfile.Slab, hamon = WeaponHamon.None, steelColor = Hex(0xAEB4BC), habaki = 0, guard = WeaponGuard.Block, guardSize = 0.036f, guardColor = Hex(0x7A4A28), trim = Hex(0xC79A45), grip = WeaponGrip.Ribbed, wrap = Hex(0xE6DAC0), under = Hex(0xC9B68E), gripShape = WeaponGripShape.Straight, gripLen = 0.092f, gripRadius = new Vector2(0.014f, 0.0155f), pommel = WeaponPommel.Ball }, true);

            // ---------- legendary ----------
            Add(L, "brothers_a", "חרבות האחים: הבכור", "אח השמש. להב כהה עם חריץ בוער, נולד להילחם לצד אחיו.", 0.095f, 0.60f, 0.014f, 0.85f, 0.88f, 0.74f, 0xFF5A1F,
                new WeaponStyle { width = W(0, 32, 1, 23), tipLen = 0.08f, tipPow = 1.2f, profile = WeaponProfile.RidgeGlow, grooveEnd = 0.78f, hamon = WeaponHamon.Scallop, steel = WeaponSteel.Black, steelColor = Hex(0x2B2226), guard = WeaponGuard.Sun, guardSize = 0.038f, guardColor = Hex(0xD79A2B), trim = Hex(0xF0C04A), wrap = Hex(0x1B1416), under = Hex(0xE8531E), glow = Hex(0xFF7A2A), gripLen = 0.18f, menuki = true });

            Add(L, "brothers_b", "חרבות האחים: הצעיר", "אח הירח. להב בהיר עם חריץ קר, קל ומדויק יותר מאחיו.", 0.095f, 0.60f, 0.014f, 0.70f, 0.80f, 0.85f, 0x3FA9FF,
                new WeaponStyle { width = W(0, 32, 1, 23), tipLen = 0.08f, tipPow = 1.2f, profile = WeaponProfile.RidgeGlow, grooveEnd = 0.78f, hamon = WeaponHamon.Scallop, steelColor = Hex(0xC9D6EA), guard = WeaponGuard.Moon, guardSize = 0.041f, guardColor = Hex(0xBFC9DC), trim = Hex(0xDDE5F2), wrap = Hex(0xE4E8F0), under = Hex(0x2A62B8), glow = Hex(0x62C4FF), gripLen = 0.18f, menuki = true });

            Add(L, "autumn_flame", "להבת הסתיו", "להב גלי שליבתו גחלת. חד משני צדדיו, וסוחף את היד אחריו.", 0.10f, 0.80f, 0, 1.4f, 0.94f, 0.56f, 0xFF3B14,
                new WeaponStyle { width = W(0, 34, 0.5f, 31, 1, 20), thick = 0.004f, tipLen = 0.12f, tipPow = 1.4f, tipRise = 0.5f, waveAmp = 0.0055f, waveCount = 4.5f, profile = WeaponProfile.FullerGlow, grooveEnd = 0.84f, hamon = WeaponHamon.None, steel = WeaponSteel.Cracked, steelColor = Hex(0x6E3B34), habaki = 0, guard = WeaponGuard.Horns, guardSize = 0.058f, guardColor = Hex(0x3A1713), trim = Hex(0xC9651E), grip = WeaponGrip.Leather, wrap = Hex(0x4A1812), under = Hex(0xE07A22), glow = Hex(0xFFA030), gripShape = WeaponGripShape.Swell, gripLen = 0.22f, gripRadius = new Vector2(0.0135f, 0.017f), pommel = WeaponPommel.Spike }, true);

            Add(L, "broken_mirror", "המראה השבורה", "שבעה רסיסים שרק קרן אור מחזיקה יחד. כמעט בלי משקל, וקשה מאוד לכוון אותה.", 0.10f, 0.76f, 0.012f, 0.4f, 0.90f, 0.42f, 0xB57BFF,
                new WeaponStyle { width = W(0, 34, 1, 25), thick = 0.0034f, tipLen = 0.09f, tipPow = 1, shards = 7, profile = WeaponProfile.Ridge, hamon = WeaponHamon.None, steel = WeaponSteel.Mirror, steelColor = Hex(0x9FA6CC), guard = WeaponGuard.Openwork, guardSize = 0.04f, guardColor = Hex(0x6E5BA6), trim = Hex(0xD9CCFF), wrap = Hex(0x2A2147), under = Hex(0xCDBBFF), glow = Hex(0xD0A6FF), gripLen = 0.22f, pommel = WeaponPommel.Spike });

            Add(L, "storm_horn", "קרן הסערה", "להב ענק עם גב משונן וברק כלוא בתוכו. מי שמצליח להניף אותו חותך הכול.", 0.11f, 0.92f, 0.012f, 2.4f, 1.0f, 0.50f, 0x2FE0D0,
                new WeaponStyle { width = W(0, 46, 0.7f, 58, 1, 40), thick = 0.0058f, tipLen = 0.14f, tipPow = 1, tooth = 0.013f, teeth = 9, profile = WeaponProfile.RidgeGlow, grooveEnd = 0.82f, hamon = WeaponHamon.None, steel = WeaponSteel.Cracked, steelColor = Hex(0x3B4A63), habaki = 0, guard = WeaponGuard.Horns, guardSize = 0.075f, guardColor = Hex(0xD9D2BE), trim = Hex(0x2C3A52), grip = WeaponGrip.Cord, wrap = Hex(0x26324A), under = Hex(0x5C8FA0), glow = Hex(0x6FFFF0), gripShape = WeaponGripShape.Straight, gripLen = 0.32f, gripRadius = new Vector2(0.015f, 0.0195f), pommel = WeaponPommel.Spike });
        }
    }
}
