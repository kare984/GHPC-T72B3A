using UnityEngine;

namespace B3AMod
{
    internal static partial class B3AInstrumentHud
    {
        internal static void DrawBookmarkedBox(Rect box)
        {
            // Reuse the mod's existing black/white corner atlas where available.
            var corner = Texture("SosnaU_BoxCorner_White_96x96");
            float arm = Mathf.Min(Mathf.Min(box.width, box.height) * .45f, Mathf.Clamp(Height / 42f, 7f, 32f));
            float stroke = Mathf.Max(1f, Height / 540f);
            var previousInk = Ink;
            Ink = Color.white;
            for (int i = 0; i < 4; i++)
            {
                bool right = (i & 1) != 0;
                bool bottom = (i & 2) != 0;
                float x = right ? box.xMax - arm : box.xMin;
                float y = bottom ? box.yMax - arm : box.yMin;
                if (corner != null)
                {
                    DrawUv(new Rect(x, y, arm, arm), corner, new Rect(right ? 1 : 0, bottom ? 1 : 0, right ? -1 : 1, bottom ? -1 : 1));
                }
                else
                {
                    Draw(new Rect(x, bottom ? box.yMax - stroke : box.yMin, arm, stroke), Texture2D.whiteTexture);
                    Draw(new Rect(right ? box.xMax - stroke : box.xMin, y, stroke, arm), Texture2D.whiteTexture);
                }
            }

            Ink = previousInk;
        }
    }
}
