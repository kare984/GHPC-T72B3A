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
            internal bool Station;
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
            if (Preview != null && SosnaFireControl.CommanderControl() != null)
            {
                DrawCommanderLaser(lang, mask, multiple, fault);
                return;
            }
            if (Preview != null)
            {
                GunnerWarning(lang, mask, multiple, fault);
                return;
            }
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

        internal static int AmmoIndex(AmmoType ammo)
        {
            if (ammo == null)
                return -1;
            return ammo.ShortName == AmmoType.AmmoShortName.Sabot ? 0 : ammo.ShortName == AmmoType.AmmoShortName.Heat ? 1 : ammo.ShortName == AmmoType.AmmoShortName.He ? 2 : ammo.ShortName == AmmoType.AmmoShortName.Missile ? 3 : -1;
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

        internal static void DrawCandidate(Rect r, string tint)
        {
            var corner = Texture("SosnaU_BoxCorner_" + tint + "_96x96");
            if (corner == null)
                return;
            float size = Mathf.Min(Mathf.Min(r.width, r.height) * .4f, Mathf.Clamp(Mathf.Min(r.width, r.height) * .24f, 8, 32 * Height / 1080f));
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
