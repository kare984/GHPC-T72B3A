using UnityEngine;

namespace B3AMod
{
    /// <summary>Debug helper: drops a small labelled cube at a piece so the region layout can be checked visually.</summary>
    internal static class DebugMarks
    {
        internal static void Attach(GameObject piece, string label, Color col)
        {
            if (piece == null)
                return;
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(cube.GetComponent<Collider>());
            cube.name = "MARK_" + label;
            cube.transform.SetParent(piece.transform, false);
            var mc = piece.GetComponent<Collider>();
            var local = mc != null ? (Vector3)mc.bounds.center : Vector3.zero;
            // place on the piece surface, in the piece's own space
            var inv = piece.transform.InverseTransformPoint(mc != null ? mc.bounds.center : piece.transform.position);
            cube.transform.localPosition = inv;
            var s = piece.transform.lossyScale;
            cube.transform.localScale = new Vector3(6f / Mathf.Max(s.x, 0.001f), 6f / Mathf.Max(s.y, 0.001f), 6f / Mathf.Max(s.z, 0.001f));
            var r = cube.GetComponent<Renderer>();
            if (r != null)
            {
                r.enabled = false;
            }

            var txtGo = new GameObject("TXT_" + label);
            txtGo.transform.SetParent(piece.transform, false);
            txtGo.transform.localPosition = inv + new Vector3(0f, 10f, 0f);
            var tm = txtGo.AddComponent<TextMesh>();
            tm.text = label;
            tm.characterSize = 3f;
            tm.fontSize = 48;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.color = col;
        }
    }
}
