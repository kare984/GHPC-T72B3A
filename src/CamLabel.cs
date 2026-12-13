using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Screen-space label for the gunner camera position.
    ///
    /// The 2 cm cube disappears as soon as it is inside the model - which is exactly what we are trying to detect -
    /// so this projects the same point on top of everything and writes "[CAM]" next to it. Visible through geometry.
    /// </summary>
    public class CamLabel : MonoBehaviour
    {
        public Transform point;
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
            if (point == null)
                return;
            var cam = Camera.main;
            if (cam == null)
                return;
            if (style == null)
                style = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 14,
                    fontStyle = FontStyle.Bold
                };
            Vector3 sp = cam.WorldToScreenPoint(point.position);
            if (sp.z <= 0f)
                return;
            float x = sp.x, y = Screen.height - sp.y;
            GUI.color = Color.red;
            GUI.DrawTexture(new Rect(x - 7, y - 7, 14, 14), tex);
            GUI.Label(new Rect(x + 12, y - 9, 160, 22), "[CAM]", style);
            GUI.Label(new Rect(x + 12, y + 9, 260, 22), "d=" + Vector3.Distance(cam.transform.position, point.position).ToString("0.00") + "m", style);
            GUI.color = Color.white;
        }
    }
}
