using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace B3AMod
{
    // Display layer for the existing secondary view. This class only draws the housing.
    internal sealed class B3ABackupFrame
    {
        const string TextureResource = "B3A.BackupFrame.png";
        static readonly Color32 SurroundColor = new Color32(9, 14, 16, 255);
        static Texture2D frameTexture;
        static bool triedLoading;
        readonly RectTransform[] bars = new RectTransform[4];
        Canvas canvas;
        RectTransform bezel;
        int previousWidth;
        int previousHeight;
        internal bool Show(Transform owner)
        {
            var texture = LoadFrame();
            if (texture == null)
                return false;
            if (canvas == null)
            {
                var node = new GameObject("B3A 1A40 backup frame", typeof(RectTransform), typeof(Canvas));
                node.transform.SetParent(owner, false);
                canvas = node.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = -100;
                canvas.pixelPerfect = true;
                for (int i = 0; i < bars.Length; i++)
                    bars[i] = CreateImage(node.transform, "Surround", Texture2D.whiteTexture, SurroundColor);
                bezel = CreateImage(node.transform, "1A40 bezel", texture, Color.white);
                previousWidth = previousHeight = 0;
            }

            Resize(Screen.width, Screen.height);
            canvas.enabled = true;
            return true;
        }

        internal void Hide()
        {
            if (canvas != null)
                canvas.enabled = false;
        }

        internal void Resize(int width, int height)
        {
            if (width <= 0 || height <= 0 || (width == previousWidth && height == previousHeight))
                return;
            previousWidth = width;
            previousHeight = height;
            float side = Mathf.Min(width, height);
            float left = (width - side) / (2f * width);
            float bottom = (height - side) / (2f * height);
            float right = 1f - left;
            float top = 1f - bottom;
            SetBounds(bezel, left, bottom, right, top);
            SetBounds(bars[0], 0f, 0f, left, 1f);
            SetBounds(bars[1], right, 0f, 1f, 1f);
            SetBounds(bars[2], left, 0f, right, bottom);
            SetBounds(bars[3], left, top, right, 1f);
        }

        static RectTransform CreateImage(Transform parent, string name, Texture texture, Color tint)
        {
            var child = new GameObject(name, typeof(RectTransform));
            child.transform.SetParent(parent, false);
            var image = child.AddComponent<RawImage>();
            image.texture = texture;
            image.color = tint;
            image.raycastTarget = false;
            return image.rectTransform;
        }

        static void SetBounds(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.gameObject.SetActive(left < right && bottom < top);
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        static Texture2D LoadFrame()
        {
            if (frameTexture != null || triedLoading)
                return frameTexture;
            triedLoading = true;
            using (var stream = typeof(B3ABackupFrame).Assembly.GetManifestResourceStream(TextureResource))
            {
                if (stream == null)
                    return null;
                using (var buffer = new MemoryStream())
                {
                    stream.CopyTo(buffer);
                    var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                    {
                        name = "1A40 backup frame",
                        filterMode = FilterMode.Bilinear,
                        wrapMode = TextureWrapMode.Clamp
                    };
                    if (texture.LoadImage(buffer.ToArray(), true))
                        frameTexture = texture;
                    else
                        Object.Destroy(texture);
                }
            }

            return frameTexture;
        }
    }
}
