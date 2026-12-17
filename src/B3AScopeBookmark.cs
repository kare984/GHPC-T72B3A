using UnityEngine;

namespace B3AMod
{
    // This stores a rectangle in HUD pixels, independent of the objects seen through the view.
    internal sealed class B3AScopeBookmark
    {
        internal Rect? Rectangle { get; private set; }

        int view;
        int width;
        int height;
        float fov;
        internal void Clear()
        {
            Rectangle = null;
        }

        internal void Update(int viewId, int screenWidth, int screenHeight, float fieldOfView, bool pressed, Rect? currentBox, Rect viewport)
        {
            if (view != viewId || width != screenWidth || height != screenHeight || fov != fieldOfView)
            {
                Clear();
                view = viewId;
                width = screenWidth;
                height = screenHeight;
                fov = fieldOfView;
            }

            if (!pressed)
                return;
            if (Rectangle.HasValue)
            {
                Clear();
                return;
            }

            if (currentBox.HasValue && TryClip(currentBox.Value, viewport, out var clipped))
                Rectangle = clipped;
        }

        internal static bool TryClip(Rect box, Rect viewport, out Rect clipped)
        {
            float left = Mathf.Max(box.xMin, viewport.xMin);
            float right = Mathf.Min(box.xMax, viewport.xMax);
            float top = Mathf.Max(box.yMin, viewport.yMin);
            float bottom = Mathf.Min(box.yMax, viewport.yMax);
            clipped = Rect.MinMaxRect(left, top, right, bottom);
            return clipped.width >= 8f && clipped.height >= 8f;
        }
    }
}
