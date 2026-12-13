using UnityEngine;

namespace B3AMod
{
    internal static partial class B3AInstrumentHud
    {
        // Draw in the artist's coordinates. The round plate occupies the central
        // 512 pixels of its image. Never copy a sample loadout from a Ready image.
        internal static void DrawArena(string lang, string tint, bool dial, int packed, int mask, bool power, bool fault, bool laser, bool thermal)
        {
            var baseMap = Texture((dial ? "ArenaDial_" : "ArenaPanel_") + lang + "_" + tint + (dial ? "_None_1024x1024" : "_None_1024x512"));
            if (baseMap == null)
                return;
            var rect = ArenaPanel(thermal, dial, laser);
            if (rect.width <= 0)
                return;
            float width = rect.width;
            var old = Ink;
            Ink = Color.white;
            var src = dial ? new Rect(256, 256, 512, 512) : new Rect(0, 0, 1024, 512);
            CropTo(baseMap, src, rect);
            float scale = width / src.width;
            Rect Area(float x, float y, float dx, float dy) => new Rect(rect.x + (x - src.x - dx * .5f) * scale, rect.y + (y - src.y - dy * .5f) * scale, dx * scale, dy * scale);
            void Light(float x, float y, float r, Color color)
            {
                Ink = color;
                Draw(Area(x, y, r * 2, r * 2), Dot);
            }

            int count = 0;
            var lit = tint == "Amber" ? new Color(1, .82f, .34f) : tint == "Black" ? new Color(.33f, 1, .55f) : Color.white;
            for (int group = 0; group < 4; group++)
            {
                int n = (packed >> (2 * group)) & 3;
                count += n;
                if (!power)
                    continue;
                for (int j = 0; j < n; j++)
                {
                    if (dial)
                        Light(377 + (group % 2) * 214 + j * 29, 422 + (group / 2) * 200, 6, lit);
                    else
                        Light(86 + (group % 2) * 206 + j * 52, 188 + (group / 2) * 104, 11, lit);
                }
            }

            if (power)
                Light(dial ? 457 : 560, dial ? 560 : 356, dial ? 7 : 10, new Color(.42f, 1, .58f));
            if (power && !fault)
                Light(dial ? 512 : 700, dial ? 560 : 356, dial ? 7 : 10, mask == 0 ? lit : new Color(1, .34f, .1f));
            if (fault)
                Light(dial ? 567 : 840, dial ? 560 : 356, dial ? 7 : 10, new Color(1, .19f, .1f));
            if (power && !fault)
                for (int i = 0; i < 24; i++)
                {
                    if ((mask & (1 << i)) == 0)
                        continue;
                    float angle = i * 15 * Mathf.Deg2Rad;
                    Light(dial ? 512 + 215 * Mathf.Sin(angle) : 548 + 36 * (i % 12), dial ? 512 - 215 * Mathf.Cos(angle) : 132 + 46 * (i / 12), dial ? 4 : 7, new Color(1, .2f, .09f));
                }

            // Keep the original white windows, bezel and divider, masking just the
            // two baked zero glyphs. Draw digits with the same strokes at every DPI.
            for (int k = 0; k < 2; k++)
            {
                float x = dial ? 487 + k * 50 : 670 + k * 59, y = dial ? 500 : 282;
                Ink = Color.white;
                Draw(Area(x, y, dial ? 38 : 45, 35), Texture2D.whiteTexture);
                if (!power)
                    continue;
                int digit = k == 0 ? count / 10 : count % 10;
                int bits = segments[digit];
                Ink = new Color(.23f, .25f, .19f);
                for (int j = 0; j < 7; j++)
                {
                    if ((bits & (1 << j)) == 0)
                        continue;
                    if (j < 3)
                        Draw(Area(x, y + (j - 1) * 12, 16, 4), Texture2D.whiteTexture);
                    else
                        Draw(Area(x + ((j - 3) % 2 == 0 ? -7 : 7), y + (j < 5 ? -6 : 6), 4, 12), Texture2D.whiteTexture);
                }
            }

            Ink = old;
        }

        // Top, middle, bottom, upper left/right, lower left/right.
        static readonly int[] segments =
        {
            125,
            80,
            55,
            87,
            90,
            79,
            111,
            81,
            127,
            95
        };
    }
}
