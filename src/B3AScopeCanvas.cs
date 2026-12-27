using System.Collections.Generic;
using GHPC.Player;
using UnityEngine;
using UnityEngine.UI;

namespace B3AMod
{
    // Draw with the normal Unity UI so the original HUD and its IMGUI
    // messages can be composed above the scope.
    internal sealed class B3AScopeCanvas
    {
        readonly List<B3AInstrumentHud.DrawItem> items = new List<B3AInstrumentHud.DrawItem>();
        readonly List<RawImage> images = new List<RawImage>();
        readonly List<Text> labels = new List<Text>();
        Canvas canvas;
        Font font;
        internal B3AScopeBookmark Bookmark { get; } = new B3AScopeBookmark();

        internal static bool CanShow(PlayerInput input) => !WorldScript.HideHud && (input == null || (!input.IsMapActive && !input.SuspendCameraInputs && (input.MenuController == null || !input.MenuController.HasActiveMenu)));
        static Font stationFont;
        static bool triedFont;
        static Font MonitorFont(Font fallback)
        {
            if (!triedFont)
            {
                triedFont = true;
                var available = Font.GetOSInstalledFontNames();
                foreach (var family in new[] { "Microsoft YaHei", "SimHei", "DengXian", "Noto Sans CJK SC", "WenQuanYi Micro Hei" })
                    if (System.Array.IndexOf(available, family) >= 0)
                    {
                        stationFont = Font.CreateDynamicFontFromOSFont(family, 32);
                        if (stationFont != null) { stationFont.hideFlags = HideFlags.HideAndDontSave; break; }
                    }
            }
            return stationFont != null ? stationFont : fallback;
        }

        internal void Begin()
        {
            items.Clear();
            B3AInstrumentHud.PreviewWidth = Screen.width;
            B3AInstrumentHud.PreviewHeight = Screen.height;
            B3AInstrumentHud.Preview = items;
        }

        internal void End(Transform owner)
        {
            B3AInstrumentHud.Preview = null;
            if (canvas == null)
            {
                canvas = new GameObject("B3A sight canvas", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
                canvas.transform.SetParent(owner, false);
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = -100;
                canvas.pixelPerfect = true;
            }

            canvas.enabled = true;
            int imageCount = 0, labelCount = 0, order = 0;
            foreach (var item in items)
            {
                Graphic graphic;
                if (item.Text == null)
                {
                    var image = Get(images, imageCount++);
                    if (image.texture != item.Texture)
                        image.texture = item.Texture;
                    if (image.uvRect != item.UV)
                        image.uvRect = item.UV;
                    graphic = image;
                }
                else
                {
                    var label = Get(labels, labelCount++);
                    if (font == null)
                        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                    var face = item.Station ? MonitorFont(font) : font;
                    if (label.font != face)
                        label.font = face;
                    if (label.text != item.Text)
                        label.text = item.Text;
                    if (label.fontSize != item.FontSize)
                        label.fontSize = item.FontSize;
                    label.alignment = TextAnchor.MiddleCenter;
                    label.fontStyle = item.Station ? FontStyle.Normal : FontStyle.Bold;
                    label.horizontalOverflow = HorizontalWrapMode.Overflow;
                    label.verticalOverflow = VerticalWrapMode.Overflow;
                    graphic = label;
                }

                graphic.enabled = true;
                if (graphic.color != item.Color)
                    graphic.color = item.Color;
                var rect = graphic.rectTransform;
                float baseline = item.Station && stationFont != null ? Mathf.Round(item.FontSize * .16f) : 0f;
                rect.anchoredPosition = new Vector2(item.Rect.center.x, -item.Rect.center.y + baseline);
                rect.sizeDelta = item.Rect.size;
                rect.localRotation = Quaternion.Euler(0f, 0f, -item.Angle);
                if (rect.GetSiblingIndex() != order)
                    rect.SetSiblingIndex(order);
                order++;
            }

            for (int i = imageCount; i < images.Count; i++)
                images[i].enabled = false;
            for (int i = labelCount; i < labels.Count; i++)
                labels[i].enabled = false;
        }

        T Get<T>(List<T> pool, int index)
            where T : Graphic
        {
            if (index < pool.Count)
                return pool[index];
            var node = new GameObject("Scope graphic", typeof(RectTransform));
            node.transform.SetParent(canvas.transform, false);
            var graphic = node.AddComponent<T>();
            graphic.raycastTarget = false;
            graphic.rectTransform.anchorMin = graphic.rectTransform.anchorMax = new Vector2(0f, 1f);
            pool.Add(graphic);
            return graphic;
        }

        internal void Hide()
        {
            Bookmark.Clear();
            if (canvas != null)
                canvas.enabled = false;
        }
    }
}
