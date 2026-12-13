using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Draws the three sight points as screen-space markers on top of everything.
    ///
    /// A world-space cube is hidden as soon as it sits inside the model, which is exactly the case we are chasing.
    /// These markers are projected with the current camera and painted in OnGUI, so they are visible through any
    /// geometry - that makes "is the point in the right place" and "can the camera see" two separate questions.
    /// Red = main sight, green = rangefinder, blue = backup.
    /// </summary>
    public class SightMarkers : MonoBehaviour
    {
        public Transform[] points;
        public string[] labels;
        public Color[] colors;
        private Texture2D tex;
        private GUIStyle style;
        private void Awake()
        {
            tex = new Texture2D(1, 1);
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
        }

        private void OnGUI()
        {
            if (points == null)
                return;
            var cam = Camera.main;
            if (cam == null)
                return;
            if (style == null)
                style = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 13,
                    fontStyle = FontStyle.Bold
                };
            for (int i = 0; i < points.Length; i++)
            {
                if (points[i] == null)
                    continue;
                Vector3 sp = cam.WorldToScreenPoint(points[i].position);
                if (sp.z <= 0f)
                    continue; // behind the camera
                float x = sp.x, y = Screen.height - sp.y;
                var c = colors != null && i < colors.Length ? colors[i] : Color.white;
                GUI.color = c;
                GUI.DrawTexture(new Rect(x - 6, y - 6, 12, 12), tex);
                GUI.color = Color.white;
                if (labels != null && i < labels.Length)
                    GUI.Label(new Rect(x + 10, y - 8, 220, 20), labels[i], style);
            }
        }
    }
}
