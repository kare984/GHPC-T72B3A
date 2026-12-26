using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace B3AMod
{
    internal sealed class K10Sight : IDisposable
    {
        Canvas hud;
        RawImage mark, mount;
        K10Glass glass;
        Texture2D day, glow, housing;
        int height;
        static Texture2D Artwork(string name, bool whiteMask = false)
        {
            using (var stream = typeof(K10Sight).Assembly.GetManifestResourceStream(name))
            using (var reader = new BinaryReader(stream))
            {
                var map = new Texture2D(2, 2, TextureFormat.RGBA32, true, false)
                {
                    name = name,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Trilinear
                };
                if (!ImageConversion.LoadImage(map, reader.ReadBytes((int)stream.Length), !whiteMask))
                {
                    Object.Destroy(map);
                    throw new InvalidDataException(name);
                }

                if (whiteMask)
                {
                    // The day reticle has white lines on transparent black.
                    // Extend white under zero alpha before downsampling, so
                    // thin rings don't pick up black mip seams against sky.
                    var pixels = map.GetPixels32();
                    for (int i = 0; i < pixels.Length; i++)
                        if (pixels[i].a == 0)
                            pixels[i] = new Color32(255, 255, 255, 0);
                    map.SetPixels32(pixels);
                    map.Apply(true, true);
                }

                return map;
            }
        }

        T Layer<T>(string name)
            where T : Graphic
        {
            var node = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer))
            {
                layer = 5
            };
            node.transform.SetParent(hud.transform, false);
            var layer = node.AddComponent<T>();
            layer.raycastTarget = false;
            return layer;
        }

        readonly ReticleLight illumination = new ReticleLight();

        internal void Show(bool dark, GHPC.Camera.CameraSlot slot)
        {
            if (Screen.height <= 0 || Screen.width <= 0)
            {
                Hide();
                return;
            }

            if (!hud)
            {
                var node = new GameObject("K-10T", typeof(RectTransform), typeof(Canvas))
                {
                    layer = 5
                };
                hud = node.GetComponent<Canvas>();
                hud.renderMode = RenderMode.ScreenSpaceOverlay;
                hud.sortingOrder = -100;
                glass = Layer<K10Glass>("Reflector");
                housing = Artwork("K10T.mount.png");
                mount = Layer<RawImage>("K-10T housing");
                mount.texture = housing;
                mark = Layer<RawImage>("K-10T reticle");
                height = -1;
            }

            bool lit = illumination.Read(slot);
            if (lit && !glow)
                glow = Artwork("K10T.glow.png");
            if (!lit && !day)
                day = Artwork("K10T.day.png", true);
            mark.texture = lit ? glow : day;
            mount.color = dark ? new Color(.24f, .27f, .31f, 1f) : Color.white;
            if (height != Screen.height)
            {
                height = Screen.height;
                glass.rectTransform.sizeDelta = Vector2.one * height;
                // Cropped render of the housing. Its original square
                // frame spans x/y [-.5, .5], with the glass on centre.
                mount.rectTransform.sizeDelta = new Vector2(.65f, .50f) * height;
                mount.rectTransform.anchoredPosition = new Vector2(.075f, -.25f) * height;
                mark.rectTransform.sizeDelta = Vector2.one * (height * .366f);
            }

            if (glass.Night != dark)
            {
                glass.Night = dark;
                glass.SetVerticesDirty();
            }

            if (!hud.gameObject.activeSelf)
                hud.gameObject.SetActive(true);
        }

        internal void Hide()
        {
            if (hud && hud.gameObject.activeSelf)
                hud.gameObject.SetActive(false);
        }

        public void Dispose()
        {
            Hide();
            if (hud)
                Object.Destroy(hud.gameObject);
            if (day)
                Object.Destroy(day);
            if (glow)
                Object.Destroy(glow);
            if (housing)
                Object.Destroy(housing);
        }
    }

    // Open reflex sight. The authored transparent graticule remains separate
    // from the shaded arch, retaining the edges of the peripheral view.
    internal sealed class K10Glass : MaskableGraphic
    {
        internal bool Night;
        float scale;
        int V(VertexHelper mesh, float x, float y, Color32 c)
        {
            int i = mesh.currentVertCount;
            mesh.AddVert(new Vector3(x * scale, y * scale, 0), c, Vector2.zero);
            return i;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            scale = rectTransform.rect.height / 1000f;
            // Feather the actual edges of the near glass. The raised sides of
            // the saddle hide the ends. No rectangular mask across the view.
            var lower = new Color32(12, 22, 30, (byte)(Night ? 18 : 68));
            var upper = new Color32(16, 35, 48, (byte)(Night ? 43 : 136));
            var edge = Night ? new Color32(18, 23, 29, 172) : new Color32(7, 19, 25, 215);
            var fade = new Color32(11, 21, 25, 0);
            int centre = V(mesh, 0, 0, Color32.Lerp(lower, upper, .48f));
            const int steps = 112;
            const int stride = 6;
            for (int n = -1; n <= steps + 1; ++n)
            {
                float a = Mathf.Clamp(n, 0, steps) * Mathf.PI / steps;
                float x = Mathf.Cos(a), y = Mathf.Sin(a);
                float baseY = (n < 0 || n > steps) ? -219f : 32f;
                float height = baseY + y * 188;
                Color32 tint = Color32.Lerp(lower, upper, Mathf.InverseLerp(-219, 220, height));
                var highlight = Color32.Lerp(edge, new Color32(76, 96, 102, 186), Night ? .03f : Mathf.Clamp01(.27f + y * .31f - x * .2f));
                int i = V(mesh, x * 188, height, tint);
                V(mesh, x * 197, baseY + y * 197, Color32.Lerp(tint, edge, .34f));
                V(mesh, x * 201, baseY + y * 201, edge);
                V(mesh, x * 203, baseY + y * 203, highlight);
                V(mesh, x * 205, baseY + y * 205, new Color32(9, 13, 17, 128));
                V(mesh, x * 210, baseY + y * 210, fade);
                if (n == -1)
                    continue;
                mesh.AddTriangle(centre, i, i - stride);
                for (int j = 0; j < stride - 1; ++j)
                {
                    mesh.AddTriangle(i + j - stride, i + j, i + j - stride + 1);
                    mesh.AddTriangle(i + j - stride + 1, i + j, i + j + 1);
                }
            }

            mesh.AddTriangle(centre, centre + 1, mesh.currentVertCount - stride);
        }
    }
}
