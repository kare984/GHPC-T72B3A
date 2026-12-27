using GHPC.Weapons;
using UnityEngine;

namespace B3AMod
{
    internal static partial class B3AInstrumentHud
    {
        // Preserve the optical axis at screen centre. Side instruments stay
        // outside the TV glass even on a 4:3 monitor.
        internal static Rect MonitorGlass()
        {
            float w = Mathf.Floor(Mathf.Min((Width - .39f * Height) * (240f / 268f), Height * (240f / 208f)) / 8f) * 8f;
            return new Rect((Width - w) * .5f, (Height - w * .75f) * .5f, w, w * .75f);
        }

        internal static void DrawTubeMark(Texture texture)
        {
            var old = Ink;
            Ink = new Color(0, 0, 0, .62f);
            Draw(new Rect(0, Mathf.Max(1, Height / 900f), Width, Height), texture);
            Ink = Color.white;
            Draw(new Rect(0, 0, Width, Height), texture);
            Ink = old;
        }

        static Texture2D monitorCasing;
        static Texture2D Casing()
        {
            if (monitorCasing != null)
                return monitorCasing;
            using (var stream = typeof(B3AInstrumentHud).Assembly.GetManifestResourceStream("B3A.SosnaMonitor.png"))
            {
                if (stream == null)
                    return null;
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "Sosna | commander monitor", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
                using (var reader = new System.IO.BinaryReader(stream))
                    ImageConversion.LoadImage(tex, reader.ReadBytes((int)stream.Length), true);
                monitorCasing = tex;
            }
            return monitorCasing;
        }

        static void MonitorBorder(Rect v)
        {
            Ink = Color.black;
            Draw(new Rect(0, 0, v.x - 1, Height), Texture2D.whiteTexture);
            Draw(new Rect(v.xMax + 1, 0, Width - v.xMax - 1, Height), Texture2D.whiteTexture);
            Draw(new Rect(v.x - 1, 0, v.width + 2, v.y - 1), Texture2D.whiteTexture);
            Draw(new Rect(v.x - 1, v.yMax + 1, v.width + 2, Height - v.yMax - 1), Texture2D.whiteTexture);
            Ink = Color.white;
            float unit = v.height / 180f;
            Draw(new Rect(v.x - 14 * unit, v.y - 13 * unit, 268 * unit, 206 * unit), Casing());
        }

        static Rect MonitorWindow(Rect v, float centre, float width)
        {
            var r = At(v, centre - width * .5f, .877f, width, .062f);
            Ink = new Color(.92f, .92f, .88f, .92f);
            Draw(r, Texture2D.whiteTexture);
            Ink = new Color(.016f, .017f, .016f, .96f);
            float t = Mathf.Max(1f, Mathf.Round(v.height * .0019f));
            r = Rect.MinMaxRect(r.x + t, r.y + t, r.xMax - t, r.yMax - t);
            Draw(r, Texture2D.whiteTexture);
            Ink = Color.white;
            return r;
        }

        static void MonitorText(Rect r, string word)
        {
            Preview.Add(new DrawItem { Text = word, Station = true, Color = Color.white, Rect = r, FontSize = Mathf.RoundToInt(r.height * .57f) });
        }

        internal static void DrawMonitor(string lang, bool panel, float fov, float range, bool valid, WeaponSystem weapon, bool stabs, Transform turret, Transform hull, bool thermal, int selector)
        {
            var old = Ink;
            var v = MonitorGlass();
            MonitorBorder(v);
            // Sosna reference 7.4a has one status window, 7.4b has four.
            // ДБЛ identifies the commander's duplicate control station.
            if (panel && !thermal)
            {
                string station = lang == "EN" ? "CDR  DAY" : lang == "ZH" ? "车长  日光" : "КОМ  ДЕНЬ";
                MonitorText(MonitorWindow(v, .16f, .212f), station);
                if (selector == 1)
                    MonitorText(MonitorWindow(v, .845f, .18f), valid ? Mathf.RoundToInt(range).ToString("0000") : "— — — —");
            }
            else if (panel)
            {
                string station = lang == "EN" ? "CDR" : lang == "ZH" ? "车长" : "ДБЛ";
                if (fov > 4)
                {
                    string state = lang == "ZH" ? (stabs ? "稳定开启" : "稳定关闭") :
                        lang == "EN" ? (stabs ? "STAB ON" : "STAB OFF") : (stabs ? "ССУ ВКЛ" : "ССУ ВЫКЛ");
                    MonitorText(MonitorWindow(v, lang == "ZH" ? .185f : .20f, lang == "ZH" ? .255f : .285f), state + "  " + station);
                }
                else
                {
                    var feed = weapon?.Feed;
                    var ammo = weapon?.CurrentAmmoType;
                    bool loading = feed != null && (feed.Reloading || feed.Cycling);
                    bool ready = weapon != null && weapon.AbleToFire;
                    var lhs = MonitorWindow(v, .126f, .139f);
                    MonitorText(lhs, lang == "ZH" ? (loading ? "装填" : ready ? "就绪" : "—") :
                        lang == "EN" ? (loading ? "LOAD" : ready ? "RDY" : "—") : (loading ? "ЗАР" : ready ? "ГОТ" : "—"));
                    var type = AmmoIndex(ammo);
                    string letter = ammo != null && ammo.Caliber < 20 ? "П" : type < 0 ? "–" : "БКОУ"[type].ToString();
                    if (lang == "ZH")
                        letter = ammo != null && ammo.Caliber < 20 ? "机枪" : type < 0 ? "–" : type == 0 ? "穿甲" : type == 1 ? "破甲" : type == 2 ? "榴弹" : "导弹";
                    if (lang == "EN")
                        letter = ammo != null && ammo.Caliber < 20 ? "MG" : type < 0 ? "–" : type == 0 ? "AP" : type == 1 ? "HEAT" : type == 2 ? "HE" : "GM";
                    MonitorText(MonitorWindow(v, .319f, .142f), letter);
                    var rangeBox = MonitorWindow(v, .574f, .166f);
                    var digits = Texture("SosnaU_Digits7Seg_White_640x96");
                    string value = Mathf.Clamp(Mathf.RoundToInt(range), 0, 9999).ToString("0000");
                    if (valid && digits != null)
                    {
                        for (int n = 0; n < 4; ++n)
                            DrawUv(At(rangeBox, .114f + n * .193f, .11f, .194f, .78f), digits, new Rect((value[n] - '0') * .1f, 0, .1f, 1));
                    }
                    else MonitorText(rangeBox, valid ? value : "— — — —");
                    MonitorText(MonitorWindow(v, .866f, .146f), station);
                }
            }
            Selector(CommanderRack(true), lang, selector);
            LoadAndBearing(CommanderRack(true), lang, panel,
                B3APlayerPreferences.InstrumentEnabled("Turret Azimuth Enabled"),
                B3APlayerPreferences.InstrumentLanguage("Turret Azimuth Language"), hull, turret, weapon);
            Ink = old;
        }
    }
}
