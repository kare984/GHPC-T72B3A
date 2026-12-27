using GHPC;
using GHPC.Weapons;
using UnityEngine;

namespace B3AMod
{
    internal static partial class B3AInstrumentHud
    {
        // Leave the sight line at screen centre. The upper glass is a mask
        // only and does not rescale the reticle or the camera's field of view.
        internal static Rect ThermalViewport(int width, int height)
        {
            float w = Mathf.Min(width * .946f, height * 1.38f);
            return new Rect((width - w) * .5f, .043f * height, w, .755f * height);
        }

        static void OutsideGlass(Rect v)
        {
            Ink = Color.black;
            Draw(new Rect(0, 0, Width, v.y - 1), Texture2D.whiteTexture);
            Draw(new Rect(0, v.yMax + 1, Width, Height - v.yMax - 1), Texture2D.whiteTexture);
            Draw(new Rect(0, v.y - 1, v.x - 1, v.height + 2), Texture2D.whiteTexture);
            Draw(new Rect(v.xMax + 1, v.y - 1, Width - v.xMax - 1, v.height + 2), Texture2D.whiteTexture);
            Ink = Color.white;
        }

        internal static void DrawScopeFrame(bool thermal)
        {
            var old = Ink;
            if (thermal)
            {
                var v = ThermalViewport(Width, Height);
                OutsideGlass(v);
                var border = new Rect(v.x - 8 * v.width / 284, v.y - 8 * v.height / 156, 300 * v.width / 284, 172 * v.height / 156);
                Draw(border, Plate("StationTv"));
                float l = v.x + v.width * .11f, r = v.xMax - v.width * .11f;
                float t = v.y + v.height * .036f, b = v.yMax - v.height * .036f;
                float arm = Height * .044f, rule = Mathf.Max(1, Mathf.Round(Height / 820f));
                Ink = new Color(1, 1, 1, .85f);
                for (int i = 0; i < 4; i++)
                {
                    bool right = (i & 1) != 0, bottom = (i & 2) != 0;
                    float x = right ? r : l, y = bottom ? b : t;
                    Draw(new Rect(right ? x - arm : x, y, arm, rule), Texture2D.whiteTexture);
                    Draw(new Rect(x, bottom ? y - arm : y, rule, arm + rule), Texture2D.whiteTexture);
                }
            }
            else
            {
                float d = Mathf.Min(Height * 1.88f, Width * 1.17f);
                Ink = Color.white;
                Draw(new Rect((Width - d) * .5f, (Height - d) * .5f, d, d), Plate("StationOcular"));
            }
            Ink = old;
        }

        static float BenchScale => Mathf.Min(Height * .00183f, Width / 840f);
        static Rect Bay(float x, float width)
        {
            float k = BenchScale;
            return new Rect(Width * .5f + x * k, Height * .914f - k * 41, width * k, 82 * k);
        }
        static void MiniDial(Rect r, string lang, float angle, bool speed)
        {
            var d = new Face(r, lang, speed ? "StationSpeed" : "StationAz");
            d.Mark(50, 9.2f, 10.2f, speed ? d.T("СКОРОСТЬ", "SPEED", "车 速") : d.T("БАШНЯ", "TURRET", "炮塔方位"));
            d.Needle(angle);
        }

        static Texture2D matrix;
        static Texture2D DotMatrix()
        {
            if (matrix != null)
                return matrix;
            const int tile = 16, w = 60 * tile, h = 8 * tile;
            var pixels = new Color32[w * h];
            for (int digit = 0; digit < 10; ++digit)
            {
                string pattern = SosnaDisplay.digits[digit];
                for (int n = 0; n < 35; ++n)
                {
                    if (pattern[n] != '1')
                        continue;
                    int x0 = (digit * 6 + n % 5 + 1) * tile, y0 = (7 - n / 5) * tile;
                    for (int y = -8; y < 8; ++y)
                        for (int x = -8; x < 8; ++x)
                        {
                            float rad = Mathf.Sqrt((x + .5f) * (x + .5f) + (y + .5f) * (y + .5f));
                            var a = (byte)(Mathf.Clamp01(6.78f - rad) * 238f + Mathf.Clamp01((8 - rad) * .5f) * 17f);
                            pixels[(y0 + y) * w + x0 + x] = new Color32(255, 255, 255, a);
                        }
                }
            }
            matrix = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Sosna range matrix", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            matrix.SetPixels32(pixels);
            matrix.Apply(true, true);
            return matrix;
        }

        static void GunnerReadout(Face p, Rect box, bool thermal, float range, bool valid, WeaponSystem weapon, bool coax)
        {
            Color light = thermal ? new Color(.966f, .98f, .962f) : new Color(1, .226f, .097f);
            float k = BenchScale;
            var font = thermal ? Texture("SosnaU_Digits7Seg_White_640x96") : DotMatrix();
            int value = Mathf.Clamp(Mathf.RoundToInt(range), 0, 9999);
            for (int i = 3; i >= 0; --i)
            {
                float x = box.x + k * (109 + 19 * i);
                Ink = light;
                if (font != null && valid)
                    DrawUv(new Rect(x, box.y + 11 * k, 19 * k, 26 * k), font, new Rect((value % 10) * .1f, 0, .1f, 1));
                else
                    Draw(new Rect(x + 3*k, box.y + 23*k, 13*k, 1.65f*k), Texture2D.whiteTexture);
                value /= 10;
            }
            Ink = Color.white;
            p.Mark(196, 27, 14.5f, p.T("м", "m", "米"), light);
            p.Mark(158, 47, 14, Selection(p, weapon), light);
            p.Mark(158, 70, 11.2f, thermal ? p.T("ТЕПЛОВИЗОР", "THERMAL", "热 成 像") : p.T("ОПТИКА", "DAY", "日 光"));
            p.Mark(48, 13, 11.3f, p.T("АВТОМАТ", "LOADER", "装 填 机"));
            p.Mark(268, 13, 11.3f, p.T("ОРУЖИЕ", "WEAPON", "武 器"));
            var state = ReadChamber(weapon, out var ignored);
            bool ready = state == Chamber.Ready, loading = state == Chamber.Loading;
            p.Mark(54, 37, 12.35f, p.T("ГОТОВ", "READY", "就 绪"));
            p.Mark(54, 61, 12.35f, loading || ready ? p.T("ЗАРЯД", "LOAD", "装 填") : StateText(p, state, ignored));
            if (ready) p.Light(15, 37, 5.55f, Go);
            else if (state != Chamber.Unknown) p.Light(15, 61, 5.55f, loading ? Busy : Stop);
            p.Mark(263, 37, 12.25f, p.T("125 мм", "125 mm", "主炮"));
            p.Mark(263, 61, 12.25f, p.T("7,62 мм", "7.62 mm", "并列机枪"));
            if (weapon)
                p.Light(301, coax ? 61 : 37, 5.55f, Busy);
        }
        internal static void GunnerConsole(string lang, bool panel, bool dial, string dialLang,
            float bearing, float range, bool valid, WeaponSystem weapon, bool coax, bool thermal)
        {
            var old = Ink;
            if (panel)
            {
                var box = Bay(-158, 316);
                var f = new Face(box, lang, "StationPanel", 316);
                GunnerReadout(f, box, thermal, range, valid, weapon, coax);
            }
            string style = B3APlayerPreferences.ArenaStyle();
            bool arena = style != "off" && B3AArenaSettings.Current.enabled;
            if (dial)
                MiniDial(Bay(!arena ? -242 : style == "dial" ? -332 : -398, 76), dialLang, bearing, false);
            if (panel)
            {
                var player = GHPC.Player.PlayerInput.Instance;
                float speed = player?.CurrentPlayerChassis?.GetActualSpeed() * 3.6f ?? 0f;
                float x = B3APlayerPreferences.InstrumentEnabled("Laser Warning Enabled") ? 328 : 166;
                MiniDial(Bay(x, 76), lang, -134 + 268 * Mathf.Clamp01(Mathf.Abs(speed) / 80), true);
            }
            Ink = old;
        }
        static void GunnerWarning(string lang, int mask, bool multiple, bool fault)
        {
            var old = Ink;
            var c = new Face(Bay(166, 154), lang, "StationLaserbay", 154);
            c.Mark(110, 12, 10.8f, c.T("ЛАЗЕР", "LASER", "激光告警"));
            c.Mark(105, 34, 9.35f, c.T("СЕТЬ", "PWR", "电源"));
            c.Mark(105, 50, 9.35f, c.T("ЛАЗ", "SIG", "信号"));
            c.Mark(105, 66, 9.35f, c.T("СБОЙ", "FAIL", "故障"));
            c.Light(85, 34, 4.03f, fault ? Busy : Go);
            if (fault) c.Light(85, 66, 4.03f, Stop);
            if (mask != 0)
            {
                c.Light(85, 50, 4.03f, Busy);
                for (int i = 0; i < 8; i++)
                {
                    if ((mask & (1 << i)) == 0)
                        continue;
                    float theta = i * 45f * Mathf.Deg2Rad;
                    c.Light(40 + Mathf.Sin(theta) * 21.7f, 41 - Mathf.Cos(theta) * 21.7f, 3.97f, multiple ? Stop : Busy);
                }
                if (!fault && (!multiple || Mathf.Repeat(Time.unscaledTime, 1) < .65f))
                    c.Light(132, 43, 9.89f, Stop);
            }
            Ink = old;
        }

        static void GunnerArena(string lang, int packed, int mask, bool power, bool fault)
        {
            var old = Ink;
            var c = new Face(Bay(-314, 148), lang, "StationDefence", 148);
            c.Mark(74, 8.8f, 9.6f, c.T("АРЕНА-М", "ARENA-M", "竞技场-M"));
            c.Mark(42, 70, 9.6f, c.T("ЗАПАС", "STOCK", "余 弹"));
            int count = 0;
            for (int i = 0; i < 4; i++)
            {
                int n = (packed >> (i * 2)) & 3;
                count += n;
                if (power)
                    for (int j = 0; j < n; j++)
                        c.Light(16 + i % 2 * 32 + j * 10, 33 + i / 2 * 22, 2.85f, Busy);
            }
            if (power)
            {
                c.Light(85, 65, 3.85f, Go);
                c.Mark(107, 38, 19.5f, count.ToString("00"), Letter);
                if (!fault) c.Light(107, 65, 3.85f, mask == 0 ? Busy : Stop);
                for (int i = 0; i < 24; i++)
                    if ((mask & (1 << i)) != 0)
                        c.Light(11.5f + 5.46f * i, 17, 1.98f, Stop);
            }
            if (fault) c.Light(129, 65, 3.85f, Stop);
            Ink = old;
        }
    }
}
