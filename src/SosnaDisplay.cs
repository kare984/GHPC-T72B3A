using System.Collections.Generic;
using Reticle;
using UnityEngine;

namespace B3AMod
{
    internal static class SosnaDisplay
    {
        static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, Texture2D> backupCache = new Dictionary<string, Texture2D>();
        internal static readonly string[] digits =
        {
            "11111100011000110001100011000111111",
            "00100011000010000100001000010001110",
            "11111000010000111111100001000011111",
            "11111000010000101111000010000111111",
            "10001100011000111111000010000100001",
            "11111100001000011111000010000111111",
            "11111100001000011111100011000111111",
            "11111000010001000100010000100001000",
            "11111100011000111111100011000111111",
            "11111100011000111111000010000111111"
        };
        internal static float Scale(bool day, float fov, int height)
        {
            return day ? height / (2000f * Mathf.Tan(fov * Mathf.Deg2Rad * .5f)) : height / 182f;
        }

        static IEnumerable<ReticleTree.Line> Lines(ReticleTree.TransformElement element)
        {
            if (element is ReticleTree.Line line)
                yield return line;
            if (element is ReticleTree.GroupBase group)
                foreach (var child in group.elements)
                    foreach (var stroke in Lines(child))
                        yield return stroke;
        }

        static readonly Color32 BackupInk = new Color32(23, 24, 22, 220);
        static readonly Color32 DayInk = new Color32(8, 8, 8, 255);
        static readonly Color32 LitInk = new Color32(255, 74, 43, 250);
        internal static Texture2D Raster(ReticleSO tree, bool day, float fov, int width, int height, bool keepReadable = false, bool backup = false, bool maskOnly = false, int monitor = 0)
        {
            var pixels = new Color32[width * height];
            float scale = Scale(day, fov, height);
            var color = maskOnly || !day ? new Color32(255, 255, 255, 255) : backup ? BackupInk : DayInk;
            foreach (var plane in tree.planes)
                foreach (var element in plane.elements)
                    foreach (var stroke in Lines(element))
                    {
                        Vector2? offset = null;
                        if (monitor != 0)
                        {
                            // Separate the source's two acquisition frames from
                            // the central mark as in the wide/narrow plates 7.4.
                            bool centreMark = Mathf.Abs(stroke.position.x) < 24 && Mathf.Abs(stroke.position.y) < 12;
                            if (centreMark == (monitor == 1))
                                continue;
                            if (centreMark)
                                scale = height / (2000f * Mathf.Tan(fov * Mathf.Deg2Rad * .5f)) * (4f / 12.9665f);
                            else
                            {
                                bool inner = Mathf.Abs(stroke.position.x) < 50 && Mathf.Abs(stroke.position.y) < 32;
                                float pixel = height / (2000f * Mathf.Tan(fov * Mathf.Deg2Rad * .5f));
                                float arm = pixel * (inner ? 2f : 5f);
                                bool horiz = Mathf.Abs(Mathf.Sin(stroke.rotation.DEGS * Mathf.Deg2Rad)) < .5f;
                                float dx = pixel * (inner ? 5f : 26.165f) - (horiz ? arm * .5f : 0);
                                float dy = pixel * (inner ? 5f : 19.62f) - (horiz ? 0 : arm * .5f);
                                scale = arm / stroke.length.MRADS;
                                offset = new Vector2(Mathf.Sign(stroke.position.x) * dx, Mathf.Sign(stroke.position.y) * dy);
                            }
                        }
                        else if (!day && (Mathf.Abs(stroke.position.x) > 80 || Mathf.Abs(stroke.position.y) > 50))
                            continue; // Outer framing follows the original screen aperture, not angular zoom.
                        var at = offset ?? new Vector2(stroke.position.x * scale, stroke.position.y * scale);
                        Vector2 centre = new Vector2(width * .5f + at.x, height * .5f - at.y);
                        float angle = stroke.rotation.DEGS * Mathf.Deg2Rad;
                        Vector2 extent = new Vector2(Mathf.Cos(angle), -Mathf.Sin(angle)) * stroke.length.MRADS * scale * .5f;
                        Vector2 a = centre - extent, b = centre + extent;
                        float radius = monitor > 0 ? Mathf.Max(.91f, height / 800f) : Mathf.Max(.8f, stroke.thickness.MRADS * scale * .5f);
                        if (Mathf.Max(a.x, b.x) + radius < 0 || Mathf.Min(a.x, b.x) - radius > width || Mathf.Max(a.y, b.y) + radius < 0 || Mathf.Min(a.y, b.y) - radius > height)
                            continue;
                        int steps = Mathf.Clamp(Mathf.CeilToInt((b - a).magnitude * 1.5f), 1, 16000), reach = Mathf.CeilToInt(radius + .5f);
                        for (int i = 0; i <= steps; i++)
                        {
                            Vector2 p = Vector2.Lerp(a, b, i / (float)steps);
                            int px = Mathf.RoundToInt(p.x), py = Mathf.RoundToInt(p.y);
                            for (int y = Mathf.Max(0, py - reach); y <= Mathf.Min(height - 1, py + reach); y++)
                                for (int x = Mathf.Max(0, px - reach); x <= Mathf.Min(width - 1, px + reach); x++)
                                {
                                    float coverage = Mathf.Clamp01(radius + .5f - Vector2.Distance(new Vector2(x, y), p));
                                    int index = y * width + x;
                                    byte alpha = (byte)(coverage * color.a);
                                    if (alpha > pixels[index].a)
                                        pixels[index] = new Color32(color.r, color.g, color.b, alpha);
                                }
                        }
                    }

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = tree.name + " screen reticle",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, !keepReadable);
            return texture;
        }

        static Texture2D RasterAround(ReticleSO tree, int size, float scale, float pivotY, bool keepReadable = false)
        {
            var pixels = new Color32[size * size];
            var color = new Color32(255, 255, 255, 255);
            float half = size * .5f;
            foreach (var plane in tree.planes)
                foreach (var element in plane.elements)
                    foreach (var stroke in Lines(element))
                    {
                        Vector2 centre = new Vector2(half + stroke.position.x * scale, half - (stroke.position.y - pivotY) * scale);
                        float angle = stroke.rotation.DEGS * Mathf.Deg2Rad;
                        Vector2 extent = new Vector2(Mathf.Cos(angle), -Mathf.Sin(angle)) * stroke.length.MRADS * scale * .5f;
                        Vector2 a = centre - extent, b = centre + extent;
                        float radius = Mathf.Max(.8f, stroke.thickness.MRADS * scale * .5f);
                        if (Mathf.Max(a.x, b.x) + radius < 0 || Mathf.Min(a.x, b.x) - radius > size || Mathf.Max(a.y, b.y) + radius < 0 || Mathf.Min(a.y, b.y) - radius > size)
                            continue;
                        int steps = Mathf.Clamp(Mathf.CeilToInt((b - a).magnitude * 1.5f), 1, 16000), reach = Mathf.CeilToInt(radius + .5f);
                        for (int i = 0; i <= steps; i++)
                        {
                            Vector2 p = Vector2.Lerp(a, b, i / (float)steps);
                            int px = Mathf.RoundToInt(p.x), py = Mathf.RoundToInt(p.y);
                            for (int y = Mathf.Max(0, py - reach); y <= Mathf.Min(size - 1, py + reach); y++)
                                for (int x = Mathf.Max(0, px - reach); x <= Mathf.Min(size - 1, px + reach); x++)
                                {
                                    float coverage = Mathf.Clamp01(radius + .5f - Vector2.Distance(new Vector2(x, y), p));
                                    int index = y * size + x;
                                    byte alpha = (byte)(coverage * color.a);
                                    if (alpha > pixels[index].a)
                                        pixels[index] = new Color32(color.r, color.g, color.b, alpha);
                                }
                        }
                    }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = tree.name + " drum",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, !keepReadable);
            return texture;
        }

        internal const float BackupDrumPivotY = -204.1704f;
        static Texture2D vignette;
        static int vignetteWidth, vignetteHeight;
        internal static Texture2D BackupVignette(int width, int height, bool keepReadable = false)
        {
            int w = Mathf.Max(1, (width + 1) / 2);
            int h = Mathf.Max(1, (height + 1) / 2);
            if (!keepReadable && vignette != null && vignetteWidth == w && vignetteHeight == h)
                return vignette;
            var pixels = new Color32[w * h];
            // The reference eyepiece is wider than the picture is tall.
            // Preserve a circular edge on widescreen and fit it on narrow displays.
            float radius = Mathf.Min(height * .83f, width * .468f);
            float feather = Mathf.Min(height * .10f, radius * .24f);
            float pitchX = width / (float)w;
            float pitchY = height / (float)h;
            for (int y = 0; y < h; y++)
            {
                float dy = (y + .5f) * pitchY - height * .5f;
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + .5f) * pitchX - width * .5f;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    byte alpha = (byte)Mathf.RoundToInt(255f * Mathf.SmoothStep(0f, 1f, (distance - radius + feather * .5f) / feather));
                    pixels[y * w + x] = new Color32(0, 0, 0, alpha);
                }
            }

            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "B3A 1A40 aperture",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, !keepReadable);
            if (keepReadable)
                return texture;
            if (vignette != null)
                Object.Destroy(vignette);
            vignette = texture;
            vignetteWidth = w;
            vignetteHeight = h;
            return texture;
        }

        // Angles of the numbered ticks, measured about BackupDrumPivotY in
        // the two withAC drawings. Each successive number is another 100 m.
        static readonly float[] BackupTicks22 =
        {
            3.128f,
            9.644f,
            15.969f,
            22.323f,
            28.675f,
            35.155f,
            41.719f,
            48.359f,
            54.918f,
            61.685f,
            68.393f,
            75.223f,
            82.099f,
            89.058f,
            96.103f,
            103.143f,
            110.331f,
            117.538f,
            124.878f,
            132.215f,
            139.659f,
            147.131f,
            154.676f,
            162.259f,
            170.000f,
            177.804f,
            185.618f,
            193.565f,
            201.570f,
            209.616f,
            217.714f
        };
        static readonly float[] BackupTicks42 =
        {
            3.528f,
            10.044f,
            16.850f,
            23.700f,
            30.388f,
            37.163f,
            44.219f,
            51.211f,
            58.094f,
            65.085f,
            72.293f,
            79.419f,
            86.689f,
            93.946f,
            101.122f,
            108.489f,
            115.831f,
            123.299f,
            130.745f,
            138.355f,
            146.054f,
            153.531f,
            161.266f,
            169.049f,
            176.799f,
            184.704f,
            192.618f,
            200.565f,
            208.518f,
            216.666f,
            224.714f
        };
        internal const float BackupDrumMaxRange = 3000f;
        internal static float BackupDrumAngle(float range, bool uses22Artwork)
        {
            var ticks = uses22Artwork ? BackupTicks22 : BackupTicks42;
            float division = Mathf.Clamp(range, 0f, BackupDrumMaxRange) / 100f;
            int index = Mathf.Min(Mathf.FloorToInt(division), ticks.Length - 2);
            return Mathf.Lerp(ticks[index], ticks[index + 1], division - index);
        }

        internal static void DrawBackup(ReticleSO marks, ReticleSO drum, float fov, float displayRange, float rangeMeters, bool lit = false)
        {
            Color ink = lit ? LitInk : BackupInk;
            var items = B3AInstrumentHud.Preview;
            int width = items == null ? Screen.width : B3AInstrumentHud.PreviewWidth;
            int height = items == null ? Screen.height : B3AInstrumentHud.PreviewHeight;
            if (width <= 0 || height <= 0)
                return;
            if (marks != null)
            {
                string key = marks.name + "/backup/" + width + "/" + height + "/" + fov.ToString("F3");
                if (!backupCache.TryGetValue(key, out var texture))
                {
                    TrimBackupCache();
                    backupCache[key] = texture = Raster(marks, true, fov, width, height, backup: true, maskOnly: true);
                }

                B3AInstrumentHud.DrawOriginalReticle(texture, ink);
            }

            if (drum != null && rangeMeters <= BackupDrumMaxRange)
            {
                float scale = Scale(true, fov, height);
                int size = Mathf.CeilToInt(205f * scale) * 2;
                int pixels = Mathf.Min(size, Mathf.Min(3072, SystemInfo.maxTextureSize));
                string key = drum.name + "/drum/" + size + "/" + pixels;
                if (!backupCache.TryGetValue(key, out var texture))
                {
                    TrimBackupCache();
                    backupCache[key] = texture = RasterAround(drum, pixels, scale * pixels / size, BackupDrumPivotY);
                }

                var pivot = new Vector2(width * .5f, height * .5f + BackupDrumPivotY * scale);
                var rect = new Rect(pivot.x - size * .5f, pivot.y - size * .5f, size, size);
                bool uses22Artwork = drum.name == "1a40_3bm22_withAC_drum";
                B3AInstrumentHud.DrawRotatedImage(texture, rect, BackupDrumAngle(displayRange, uses22Artwork), ink);
            }

            // The edge covers both layers, including the part of the drum
            // swept outside the eyepiece as the range changes.
            B3AInstrumentHud.DrawOriginalReticle(BackupVignette(width, height));
        }

        static void TrimBackupCache()
        {
            if (backupCache.Count < 4)
                return;
            foreach (var texture in backupCache.Values)
                Object.Destroy(texture);
            backupCache.Clear();
        }

        internal static void Draw(ReticleSO tree, bool day, float fov, float range, bool valid, bool showRange = true, bool lit = false, bool monitor = false)
        {
            if (tree == null)
                return;
            string key = tree.name + "/" + Screen.width + "/" + Screen.height + "/" + (day || monitor ? fov.ToString("F3") : "TV");
            if (!cache.TryGetValue(key, out var texture))
            {
                if (cache.Count >= 7)
                {
                    foreach (var image in cache.Values)
                        Object.Destroy(image);
                    cache.Clear();
                }

                cache[key] = texture = Raster(tree, day, fov, Screen.width, Screen.height, maskOnly: true, monitor: monitor ? (fov > 4 ? 1 : 2) : 0);
            }

            // Tint cached coverage only. The scope mask, panel, and thermal
            // channel retain their own colours when the player toggles the light.
            Color ink = day ? (Color)(lit ? LitInk : DayInk) : Color.white;
            if (monitor)
                B3AInstrumentHud.DrawTubeMark(texture);
            else
                B3AInstrumentHud.DrawOriginalReticle(texture, ink);
            if (!showRange)
                return;
            var items = B3AInstrumentHud.Preview;
            items.Add(new B3AInstrumentHud.DrawItem { Rect = new Rect(Screen.width * .57f, Screen.height * .79f, Screen.width * .16f, Screen.height * .055f), Text = valid ? Mathf.RoundToInt(range).ToString("0000") + " m" : "---- m", FontSize = Mathf.Max(18, Screen.height / 58), Color = day ? new Color(1, .18f, .16f) : Color.white });
        }
    }
}
