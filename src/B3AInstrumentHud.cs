using System;
using System.IO;
using System.Collections.Generic;
using GHPC;
using GHPC.Weapons;
using MelonLoader.Utils;
using UnityEngine;

namespace B3AMod
{
    internal static partial class B3AInstrumentHud
    {
        internal struct DrawItem
        {
            internal Rect Rect, UV;
            internal Texture Texture;
            internal Color Color;
            internal string Text;
            internal int FontSize;
            internal float Angle;
        }

        // The preview captures these same drawing operations into a camera canvas.
        internal static List<DrawItem> Preview;
        internal static int PreviewWidth = 1920, PreviewHeight = 1080;
        static Color previewInk = Color.white;
        static int Width => Preview == null ? Screen.width : PreviewWidth;
        static int Height => Preview == null ? Screen.height : PreviewHeight;

        static Color Ink
        {
            get => Preview == null ? GUI.color : previewInk;
            set
            {
                if (Preview == null)
                    GUI.color = value;
                else
                    previewInk = value;
            }
        }

        static void Draw(Rect r, Texture t)
        {
            DrawUv(r, t, new Rect(0, 0, 1, 1));
        }

        static void DrawUv(Rect r, Texture t, Rect uv)
        {
            if (t == null || r.width <= 0 || r.height <= 0)
                return;
            if (Preview == null)
                GUI.DrawTextureWithTexCoords(r, t, uv);
            else
                Preview.Add(new DrawItem { Rect = r, UV = uv, Texture = t, Color = Ink });
        }

        static void DrawText(Rect r, string text, GUIStyle style)
        {
            if (Preview == null)
                GUI.Label(r, text, style);
            else
                Preview.Add(new DrawItem { Rect = r, Color = style.normal.textColor, Text = text, FontSize = style.fontSize });
        }

        static void Rotated(Rect r, Texture t, float angle)
        {
            if (Preview == null)
            {
                var m = GUI.matrix;
                GUIUtility.RotateAroundPivot(angle, r.center);
                Draw(r, t);
                GUI.matrix = m;
            }
            else
                Preview.Add(new DrawItem { Rect = r, UV = new Rect(0, 0, 1, 1), Texture = t, Color = Ink, Angle = angle });
        }

        static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        static readonly HashSet<string> missing = new HashSet<string>();
        [Serializable]
        internal class Layout
        {
            public string language;
            public float[] ammo;
            public float channelThermal, rangeReady, loadReady;
        }

        [Serializable]
        class Layouts
        {
            public Layout[] items;
        }

        static Layouts layouts;
        internal static string AssetDirectory;
        internal static string DirectoryPath => AssetDirectory ?? Path.Combine(MelonEnvironment.GameRootDirectory, "Mods", "T72B3A", "Instruments");

        internal static string Language(string value)
        {
            value = (value ?? "").Trim().ToUpperInvariant();
            return value == "RU" || value == "RUSSIAN" || value == "РУССКИЙ" ? "RU" : value == "EN" || value == "ENGLISH" ? "EN" : "ZH";
        }

        internal static string Tint(bool thermal)
        {
            return thermal ? (Shader.GetGlobalInt("_FLIR_Polarity") == 0 ? "Black" : "White") : "Amber";
        }

        internal static Texture2D Texture(string name)
        {
            if (textures.TryGetValue(name, out var texture))
                return texture;
            if (missing.Contains(name))
                return null;
            var path = Path.Combine(DirectoryPath, name + ".png");
            if (!File.Exists(path))
            {
                missing.Add(name);
                ModLog.Info("[B3A_INSTRUMENTS] missing asset " + name);
                return null;
            }

            texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            bool dial = name.StartsWith("ArenaDial_", StringComparison.Ordinal);
            if (!texture.LoadImage(File.ReadAllBytes(path), !dial))
            {
                UnityEngine.Object.Destroy(texture);
                missing.Add(name);
                return null;
            }

            if (dial)
            {
                // The source plate is opaque outside the rim. Cache an antialiased
                // circular cutout once so the square corners don't cover the view.
                var data = texture.GetPixels32();
                float radius = texture.width * 249f / 1024;
                for (int y = 0, i = 0; y < texture.height; y++)
                    for (int x = 0; x < texture.width; x++, i++)
                    {
                        float dx = x + .5f - texture.width * .5f, dy = y + .5f - texture.height * .5f, d = dx * dx + dy * dy;
                        if (d > radius * radius)
                            data[i].a = 0;
                        else if (d > (radius - 2) * (radius - 2))
                            data[i].a = (byte)(data[i].a * (radius - Mathf.Sqrt(d)) * .5f);
                    }

                var cutout = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false)
                {
                    name = name,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                cutout.SetPixels32(data);
                cutout.Apply(false, true);
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(texture);
                else
                    UnityEngine.Object.DestroyImmediate(texture);
                texture = cutout;
            }

            textures.Add(name, texture);
            return texture;
        }

        static Layout Meta(string lang)
        {
            if (layouts == null)
            {
                var p = Path.Combine(DirectoryPath, "layout.json");
                if (!File.Exists(p))
                    return null;
                layouts = Newtonsoft.Json.JsonConvert.DeserializeObject<Layouts>(File.ReadAllText(p));
            }

            if (layouts?.items == null)
                return null;
            foreach (var row in layouts.items)
                if (row.language == lang && row.ammo != null && row.ammo.Length == 4)
                    return row;
            return null;
        }

        internal static bool FcsAvailable(string lang, string tint)
        {
            return Texture("SosnaU_FCS_Overlay_" + lang + "_" + tint + "_720x320") != null && Meta(lang) != null;
        }

        static void Slice(Texture tex, Rect source, Rect canvas)
        {
            if (tex == null)
                return;
            var dst = new Rect(canvas.x + source.x * canvas.width / tex.width, canvas.y + source.y * canvas.height / tex.height, source.width * canvas.width / tex.width, source.height * canvas.height / tex.height);
            DrawUv(dst, tex, new Rect(source.x / tex.width, 1 - source.yMax / tex.height, source.width / tex.width, source.height / tex.height));
        }

        // Draw authored artwork in pieces, omitting baked example digits/selection.
        // Source PNGs stay intact; live values are drawn in the omitted regions.
        static void Except(Texture tex, Rect source, Rect cut, Rect canvas)
        {
            if (!source.Overlaps(cut))
            {
                Slice(tex, source, canvas);
                return;
            }

            float x0 = Mathf.Max(source.x, cut.x), x1 = Mathf.Min(source.xMax, cut.xMax), y0 = Mathf.Max(source.y, cut.y), y1 = Mathf.Min(source.yMax, cut.yMax);
            Slice(tex, new Rect(source.x, source.y, source.width, y0 - source.y), canvas);
            Slice(tex, new Rect(source.x, y1, source.width, source.yMax - y1), canvas);
            Slice(tex, new Rect(source.x, y0, x0 - source.x, y1 - y0), canvas);
            Slice(tex, new Rect(x1, y0, source.xMax - x1, y1 - y0), canvas);
        }

        static Rect At(Rect c, float x, float y, float w, float h)
        {
            return new Rect(c.x + x * c.width, c.y + y * c.height, w * c.width, h * c.height);
        }

        // Place auxiliary instruments below the thermal image and its data strip.
        // Keep the day sight's centre readout and the native left HUD clear.
        static Rect WarningPanel(bool thermal)
        {
            float h = Height, edge = h * .016f;
            float start = thermal ? Width * .61f + h * .24f : Width * .5f + h * .221f;
            float room = Width - edge - start;
            float w = Mathf.Min(.28f * h, thermal ? room : (room - h * .012f) * .5f);
            w = Mathf.Max(0, w);
            return new Rect(Width - edge - w, h * .984f - w * .5f, w, w * .5f);
        }

        static Rect ArenaPanel(bool thermal, bool dial, bool laser)
        {
            float h = Height;
            var warning = WarningPanel(thermal);
            float right = laser ? warning.x - h * .012f : Width - h * .016f;
            float left = Width * .5f + h * .221f;
            if (thermal)
            {
                // Free bay between the azimuth dial and the loading indicator.
                left = Width * .22f + h * .089f;
                right = Width * .46f - h * .04f;
            }

            float height = Mathf.Clamp((right - left) / (dial ? 1 : 2), 0, h * .14f);
            float width = dial ? height : height * 2;
            float x = thermal ? (left + right - width) * .5f : right - width;
            return new Rect(x, h * .984f - height, width, height);
        }

        static Texture2D dot;
        static Texture2D Dot
        {
            get
            {
                if (dot != null)
                    return dot;
                dot = new Texture2D(48, 48, TextureFormat.RGBA32, false)
                {
                    name = "B3A UI indicator",
                    filterMode = FilterMode.Bilinear
                };
                var p = new Color[48 * 48];
                for (int y = 0; y < 48; y++)
                    for (int x = 0; x < 48; x++)
                    {
                        float r = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(24, 24));
                        p[y * 48 + x] = new Color(1, 1, 1, Mathf.Clamp01(23 - r));
                    }

                dot.SetPixels(p);
                dot.Apply(false, true);
                return dot;
            }
        }

        static void Lamp(Rect c, float x, float y, float radius, Color color)
        {
            var previous = Ink;
            Ink = color;
            Draw(At(c, (x - radius) / 1024, (y - radius) / 512, radius * 2 / 1024, radius * 2 / 512), Dot);
            Ink = previous;
        }

        internal static void DrawLaser(string lang, bool dark, int mask, bool multiple, bool fault)
        {
            var baseMap = Texture("LaserWarningPanel_Base_" + lang + (dark ? "_Dark" : "") + "_1024x512");
            if (baseMap == null)
                return;
            var c = WarningPanel(dark);
            var old = Ink;
            Ink = Color.white;
            Draw(c, baseMap);
            Lamp(c, 574, 182, 12, fault ? new Color(1, .65f, .2f) : new Color(.3f, 1, .45f));
            Lamp(c, 574, 228, 12, mask != 0 ? new Color(1, .78f, .2f) : new Color(.05f, .06f, .05f));
            Lamp(c, 574, 274, 12, fault ? new Color(1, .2f, .12f) : new Color(.05f, .06f, .05f));
            for (int i = 0; i < 8; i++)
                if ((mask & (1 << i)) != 0)
                {
                    float angle = i * 45 * Mathf.Deg2Rad;
                    Lamp(c, 252 + Mathf.Sin(angle) * 74, 306 - Mathf.Cos(angle) * 74, 10, multiple ? new Color(1, .18f, .12f) : new Color(1, .65f, .18f));
                }

            if (mask != 0 && !fault && (!multiple || Mathf.Repeat(Time.unscaledTime, 1) < .65f))
                Lamp(c, 840, 196, 50, new Color(1, .15f, .1f, .45f));
            Ink = old;
        }

        internal static float Azimuth(Transform hull, Vector3 gunDirection)
        {
            return Vector3.SignedAngle(Vector3.ProjectOnPlane(hull.forward, hull.up), Vector3.ProjectOnPlane(gunDirection, hull.up), hull.up);
        }

        internal static void DrawAzimuth(string lang, string tint, float angle)
        {
            if (tint == "Black")
                tint = "White"; // This dial lives on the black instrument surround.
            float size = Height * .148f;
            var r = new Rect(Width * (tint == "Amber" ? .24f : .22f) - size * .5f, Height * .841f, size, size);
            var old = Ink;
            Ink = new Color(1, 1, 1, .85f);
            var dial = Texture("TurretAz_Dial_" + lang + "_" + tint + "_512x512");
            var needle = Texture("TurretAz_Needle_" + lang + "_" + tint + "_256x256");
            if (dial != null)
                Draw(r, dial);
            if (needle != null)
            {
                Rotated(r, needle, angle);
            }

            Ink = old;
        }

        internal static int AmmoIndex(AmmoType ammo)
        {
            if (ammo == null)
                return -1;
            return ammo.ShortName == AmmoType.AmmoShortName.Sabot ? 0 : ammo.ShortName == AmmoType.AmmoShortName.Heat ? 1 : ammo.ShortName == AmmoType.AmmoShortName.He ? 2 : ammo.ShortName == AmmoType.AmmoShortName.Missile ? 3 : -1;
        }

        static readonly Dictionary<string, Texture2D> masks = new Dictionary<string, Texture2D>();
        internal static Rect ThermalViewport(int width, int height)
        {
            float w = Mathf.Min(width, height * .84f * 1.69f);
            return new Rect((width - w) * .5f, 0, w, height * .84f);
        }

        internal static void DrawScopeMask(bool thermal)
        {
            if (!thermal)
                return; // Full-screen day view: no circular or lower screen occluder.
            string key = thermal ? "TV" : "DAY";
            key += "/" + (Width / (float)Height).ToString("F4");
            if (!masks.TryGetValue(key, out var mask))
            {
                const int n = 1024;
                var pixels = new Color32[n * n];
                var tv = ThermalViewport(Width, Height);
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float px = (x + .5f) / n * Width, py = (1 - (y + .5f) / n) * Height;
                        float alpha;
                        if (thermal)
                            alpha = tv.Contains(new Vector2(px, py)) ? 0 : 1;
                        else
                        {
                            float dx = (px - Width * .5f) / Height, dy = py / Height - .425f;
                            alpha = Mathf.Clamp01((Mathf.Sqrt(dx * dx + dy * dy) - .505f) * Height + 1);
                            if (py > Height * .79f)
                                alpha = 1;
                        }

                        pixels[y * n + x] = new Color32(0, 0, 0, (byte)(alpha * 255));
                    }

                mask = new Texture2D(n, n, TextureFormat.RGBA32, false)
                {
                    name = "Sosna original " + key + " aperture",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                mask.SetPixels32(pixels);
                mask.Apply(false, true);
                masks.Add(key, mask);
            }

            var old = Ink;
            Ink = Color.white;
            Draw(new Rect(0, 0, Width, Height), mask);
            Ink = old;
        }

        internal static void DrawOriginalReticle(Texture texture, Color? tint = null)
        {
            var old = Ink;
            Ink = tint ?? Color.white;
            Draw(new Rect(0, 0, Width, Height), texture);
            Ink = old;
        }

        internal static void DrawRotatedImage(Texture texture, Rect rect, float angle, Color? tint = null)
        {
            var old = Ink;
            Ink = tint ?? Color.white;
            Rotated(rect, texture, angle);
            Ink = old;
        }

        internal static void DrawScopeFrame(bool thermal)
        {
            if (!thermal)
                return;
            var view = ThermalViewport(Width, Height);
            float left = view.x + view.width * .11f, right = view.xMax - view.width * .11f, top = Height * .012f, bottom = Height * .755f, arm = Height * .045f, t = Mathf.Max(1, Height / 1080f);
            var old = Ink;
            Ink = new Color(1, 1, 1, .8f);
            foreach (bool r in new[]
            {
                false,
                true
            }

            )
                foreach (bool b in new[]
                {
                    false,
                    true
                }

                )
                {
                    float x = r ? right : left, y = b ? bottom : top;
                    Draw(new Rect(r ? x - arm : x, y, arm, t), Texture2D.whiteTexture);
                    Draw(new Rect(x, b ? y - arm : y, t, arm), Texture2D.whiteTexture);
                }

            Ink = old;
        }

        static void CropTo(Texture texture, Rect source, Rect destination)
        {
            DrawUv(destination, texture, new Rect(source.x / texture.width, 1 - source.yMax / texture.height, source.width / texture.width, source.height / texture.height));
        }

        static void Word(string lang, string kind, int ammo, Rect destination, Color color)
        {
            var atlas = Texture("SosnaU_FCS_Overlay_" + lang + "_White_720x320");
            var meta = Meta(lang);
            if (atlas == null || meta == null)
                return;
            var old = Ink;
            Ink = color;
            Rect source;
            if (kind == "ammo")
            {
                if (ammo < 0 || ammo > 3)
                {
                    Ink = old;
                    return;
                }

                // The new atlas contains the complete English fourth label.
                float x = meta.ammo[ammo] + 15, end = ammo < 3 ? meta.ammo[ammo + 1] - 10 : x + (lang == "RU" ? 23 : lang == "EN" ? 44 : 32);
                source = new Rect(x, 214, end - x, 22);
            }
            else if (kind == "unit")
                source = new Rect(582, 96, 29, 31);
            else if (kind == "channel")
                source = new Rect(meta.channelThermal + 17, 166, lang == "ZH" ? 40 : 30, 25);
            else
            {
                float x = kind == "loading" ? 331 : meta.loadReady + 29;
                source = new Rect(x, 246, kind == "loading" ? meta.loadReady - x - 16 : lang == "RU" ? 66 : 42, 23);
            }

            float width = destination.height * source.width / source.height;
            destination.x += (destination.width - width) * .5f;
            destination.width = width;
            CropTo(atlas, source, destination);
            Ink = old;
        }

        internal static void DrawFcs(string lang, string tint, float range, bool valid, int ammo, bool loading, bool ready, bool thermal)
        {
            var old = Ink;
            float h = Height;
            string value = valid ? Mathf.Clamp(Mathf.RoundToInt(range), 0, 9999).ToString("0000") : "";
            if (thermal)
            {
                var view = ThermalViewport(Width, Height);
                Ink = Color.black;
                Draw(new Rect(view.x, h * .775f, view.width, h * .065f), Texture2D.whiteTexture);
                Ink = Color.white;
                Word(lang, "channel", ammo, new Rect(view.x + view.width * .075f, h * .790f, h * .13f, h * .032f), Color.white);
                Word(lang, "ammo", ammo, new Rect(view.x + view.width * .28f, h * .790f, h * .14f, h * .032f), Color.white);
                var digits = Texture("SosnaU_Digits7Seg_White_640x96");
                float cw = h * .032f;
                float x = view.x + view.width * .51f;
                for (int i = 0; i < 4; i++)
                {
                    var r = new Rect(x + i * cw, h * .78f, cw, h * .053f);
                    if (valid && digits != null)
                        DrawUv(r, digits, new Rect((value[i] - '0') / 10f, 0, .1f, 1));
                    else
                        Draw(new Rect(r.x, r.center.y, cw * .75f, h * .003f), Texture2D.whiteTexture);
                }

                Word(lang, "unit", ammo, new Rect(x + cw * 4, h * .794f, h * .03f, h * .025f), Color.white);
                string state = loading ? "loading" : "ready";
                Word(lang, state, ammo, new Rect(Width * .46f, h * .910f, h * .12f, h * .032f), Color.white);
                var lamp = Texture("SosnaU_Lamp_" + (loading ? "Red" : "Green") + "_" + (loading || ready ? "On" : "Off") + "_28x28");
                if (lamp != null)
                    Draw(new Rect(Width * .46f - h * .025f, h * .914f, h * .022f, h * .022f), lamp);
            }
            else
            {
                Ink = Color.black;
                Draw(new Rect(Width * .5f - h * .205f, h * .825f, h * .41f, h * .175f), Texture2D.whiteTexture);
                Ink = new Color(1, .16f, .12f);
                float dot = h * .0045f, step = dot * 1.45f, total = step * 23;
                float x = (Width - total) * .5f, y = h * .84f;
                for (int i = 0; i < 4; i++)
                {
                    if (!valid)
                    {
                        Draw(new Rect(x + i * step * 6, y + step * 3, step * 4, dot * .6f), Texture2D.whiteTexture);
                        continue;
                    }

                    string glyph = SosnaDisplay.digits[value[i] - '0'];
                    for (int row = 0; row < 7; row++)
                        for (int col = 0; col < 5; col++)
                            if (glyph[row * 5 + col] == '1')
                                Draw(new Rect(x + i * step * 6 + col * step, y + row * step, dot, dot), Dot);
                }

                Word(lang, "unit", ammo, new Rect(x + total + h * .01f, y + h * .012f, h * .035f, h * .03f), new Color(1, .16f, .12f));
                Word(lang, "ammo", ammo, new Rect(Width * .5f - h * .09f, h * .922f, h * .18f, h * .038f), new Color(1, .16f, .12f));
                Ink = loading ? new Color(1, .16f, .12f) : ready ? new Color(.25f, 1, .18f) : new Color(.12f, .15f, .12f);
                Draw(new Rect(Width * .5f - h * .09f, h * .912f, h * .045f, h * .004f), Texture2D.whiteTexture);
            }

            Ink = old;
        }

        internal static void DrawWeapon(string lang, bool coax)
        {
            float h = Height;
            float x = Width * .61f;
            for (int i = 0; i < 2; i++)
            {
                bool selected = coax == (i == 1);
                var rect = new Rect(x + i * h * .115f, h * .889f, h * .108f, h * .059f);
                var old = Ink;
                Ink = selected ? Color.white : new Color(.35f, .35f, .35f);
                Draw(rect, Texture2D.whiteTexture);
                Ink = Color.black;
                Draw(new Rect(rect.x + h * .0015f, rect.y + h * .0015f, rect.width - h * .003f, rect.height - h * .003f), Texture2D.whiteTexture);
                Ink = old;
                Ink = selected ? Color.white : Color.gray;
                Draw(new Rect(rect.x, rect.y + h * .002f, rect.width, h * .027f), Texture("WeaponState_" + lang + "_" + i));
                Ink = old;
                rect.y += h * .025f;
                rect.height = h * .030f;
                var style = new GUIStyle(Preview == null ? GUI.skin.label : new GUIStyle())
                {
                    fontSize = Mathf.RoundToInt(h * .021f),
                    alignment = TextAnchor.MiddleCenter,
                    fontStyle = selected ? FontStyle.Bold : FontStyle.Normal
                };
                style.normal.textColor = selected ? Color.white : Color.gray;
                DrawText(rect, (selected ? "> " : "") + (i == 0 ? "125 mm" : "7.62 mm"), style);
            }
        }

        internal static void DrawCandidate(Rect r, string tint)
        {
            var corner = Texture("SosnaU_BoxCorner_" + tint + "_96x96");
            if (corner == null)
                return;
            float size = Mathf.Clamp(Mathf.Min(r.width, r.height) * .24f, 8, 32 * Height / 1080f);
            var old = Ink;
            Ink = Color.white;
            for (int i = 0; i < 4; i++)
            {
                bool right = (i & 1) != 0, bottom = (i & 2) != 0;
                DrawUv(new Rect(right ? r.xMax - size : r.x, bottom ? r.yMax - size : r.y, size, size), corner, new Rect(right ? 1 : 0, bottom ? 1 : 0, right ? -1 : 1, bottom ? -1 : 1));
            }

            Ink = old;
        }
    }
}
