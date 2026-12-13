using System.Collections.Generic;
using UnityEngine;
using MelonLoader;

namespace B3AMod
{
    /// <summary>Stock-style track material scroll (driven by wheel rotation) plus a vertical follow: the whole
    /// loop is shifted by the average suspension travel of its road wheels so it stays on the wheels instead
    /// of hanging in the hull.</summary>
    public class TrackScroll : MonoBehaviour
    {
        public Transform vehicle;
        public Transform refWheel;
        public float wheelRadius = 0.37f;
        public float metresPerTexture = 1.2f;
        public float axis = 1f;
        public bool followWheels = true;
        public bool isLeft;
        private Quaternion lastRot;
        private Vector3 lastWorld;
        private bool ready;
        private Material mat;
        private readonly List<Transform> wheels = new List<Transform>();
        private readonly List<float> restY = new List<float>();
        private Vector3 restLocal;
        private void Start()
        {
            var r = GetComponent<Renderer>();
            if (r != null && r.sharedMaterial != null)
                mat = r.material;
            restLocal = transform.localPosition;
            var hull = vehicle;
            if (hull != null)
            {
                foreach (var t in hull.GetComponentsInChildren<Transform>(true))
                {
                    if (t == null || t.GetComponent<Renderer>() == null)
                        continue;
                    string n = t.name.ToLowerInvariant();
                    if (n.StartsWith("hul_"))
                        n = n.Substring(4);
                    if (!System.Text.RegularExpressions.Regex.IsMatch(n, @"^wheel_([lr])_\d+$"))
                        continue;
                    if (n.Contains("_l_") != isLeft)
                        continue;
                    if (Mathf.Abs(t.position.y - vehicle.position.y) > 5f)
                        continue;
                    wheels.Add(t);
                    restY.Add(GetCentre(t).y);
                }
            }

            if (refWheel == null && wheels.Count > 0)
                refWheel = wheels[0];
            // road wheels are re-parented to the game's wheel nodes during the swap, so they are no longer inside
            // our hull subtree: fall back to a scene-wide search around the vehicle, including sprocket/idler/rollers
            if (wheels.Count == 0)
            {
                foreach (var t in vehicle.GetComponentsInChildren<Transform>(true))
                {
                    if (t == null)
                        continue;
                    if (Vector3.Distance(t.position, vehicle.position) > 12f)
                        continue;
                    string n = t.name.ToLowerInvariant();
                    if (n.StartsWith("hul_"))
                        n = n.Substring(4);
                    if (!System.Text.RegularExpressions.Regex.IsMatch(n, @"^wheel_([lr])_(\d+|drive_01|front|top_\d+)$"))
                        continue;
                    if (n.Contains("_l_") != isLeft)
                        continue;
                    wheels.Add(t);
                    restY.Add(GetCentre(t).y);
                }
            }

            if (refWheel != null)
                lastRot = refWheel.rotation;
            ready = true;
            ModLog.Trace("[TrackScroll] side=" + (isLeft ? "L" : "R") + " wheels=" + wheels.Count + " mat=" + (mat != null));
        }

        private static Vector3 GetCentre(Transform t)
        {
            var r = t.GetComponent<Renderer>();
            return r != null ? r.bounds.center : t.position;
        }

        private void LateUpdate()
        {
            Advance(Time.deltaTime);
        }

        internal void Advance(float dt)
        {
            if (!ready)
                return;
            if (mat != null && vehicle != null)
            {
                // signed travel of the vehicle itself: reliable, and reverse now scrolls backwards
                float distance = B3ATrackMotion.Speed(vehicle, isLeft) * dt;
                if (Mathf.Abs(distance) > 0.0000001f)
                {
                    // Measured from the actual lower-run mesh/UV edges. The
                    // two imported skins have slightly different UV density.
                    float period = isLeft ? .73972590f : .73540080f;
                    bool native = mat.shader.name == "GHPC/VehicleShader";
                    string primary = native ? "_Albedo" : "_MainTex";
                    var off = mat.GetTextureOffset(primary);
                    off.y = Mathf.Repeat(off.y + distance / period * mat.GetTextureScale(primary).y, 1);
                    foreach (string slot in native ? new[]
                    {
                        "_Albedo",
                        "_CamoLayer",
                        "_Normal",
                        "_Smoothness",
                        "_Occlusion",
                        "_PaintMask"
                    }

                    : new[]
                    {
                        "_MainTex",
                        "_BumpMap",
                        "_MetallicGlossMap"
                    }

                    )
                        if (mat.HasProperty(slot))
                            mat.SetTextureOffset(slot, off);
                }
            }

            if (followWheels && wheels.Count > 0)
            {
                float sum = 0f;
                int cnt = 0;
                for (int i = 0; i < wheels.Count; i++)
                {
                    if (wheels[i] == null)
                        continue;
                    sum += GetCentre(wheels[i]).y - restY[i];
                    cnt++;
                }

                if (cnt > 0)
                {
                    float dyWorld = sum / cnt;
                    float scale = Mathf.Abs(transform.parent != null ? transform.parent.lossyScale.y : 1f);
                    if (scale < 0.0001f)
                        scale = 1f;
                    var lp = restLocal;
                    lp.y += dyWorld / scale;
                    transform.localPosition = lp;
                }
            }
        }
    }
}
