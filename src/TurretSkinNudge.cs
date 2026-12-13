using UnityEngine;

namespace B3AMod
{
    internal class TurretSkinNudge : MonoBehaviour
    {
        public Vector3 offsetMetres = Vector3.zero;
        static readonly float[] Precisions =
        {
            0.1f,
            0.01f,
            0.001f
        };
        static readonly string[] Names =
        {
            "0.1",
            "0.01",
            "0.001"
        };
        int prec;
        bool inputBroken;
        Vector3 basePos;
        bool captured;
        void LateUpdate()
        {
            if (!captured)
            {
                basePos = transform.localPosition;
                captured = true;
                ModLog.Info("[NUDGE] base=" + basePos.ToString("F3"));
            }

            if (!inputBroken)
            {
                try
                {
                    ReadKeys();
                }
                catch
                {
                    inputBroken = true;
                    ModLog.Info("[NUDGE] input unavailable - disabled");
                }
            }

            var p = transform.parent;
            if (p == null)
                return;
            float units = 1f / Mathf.Max(Mathf.Abs(p.lossyScale.x), 1e-6f);
            transform.localPosition = basePos + Quaternion.Inverse(p.rotation) * (offsetMetres * units);
        }

        void ReadKeys()
        {
            float step = Precisions[prec];
            bool moved = false;
            if (Input.GetKeyDown(KeyCode.Keypad4))
            {
                offsetMetres.z -= step;
                moved = true;
            }

            if (Input.GetKeyDown(KeyCode.Keypad6))
            {
                offsetMetres.z += step;
                moved = true;
            }

            if (Input.GetKeyDown(KeyCode.Keypad8))
            {
                offsetMetres.x += step;
                moved = true;
            }

            if (Input.GetKeyDown(KeyCode.Keypad2))
            {
                offsetMetres.x -= step;
                moved = true;
            }

            if (Input.GetKeyDown(KeyCode.Keypad9))
            {
                offsetMetres.y += step;
                moved = true;
            }

            if (Input.GetKeyDown(KeyCode.Keypad3))
            {
                offsetMetres.y -= step;
                moved = true;
            }

            if (Input.GetKeyDown(KeyCode.Keypad0))
            {
                prec = (prec + 1) % Precisions.Length;
                ModLog.Info("[NUDGE] precision = " + Names[prec] + " m");
            }

            if (Input.GetKeyDown(KeyCode.Keypad5))
                ModLog.Info("[NUDGE] offset fwd=" + offsetMetres.x.ToString("0.000") + " up=" + offsetMetres.y.ToString("0.000") + " lat=" + offsetMetres.z.ToString("0.000") + " prec=" + Names[prec]);
            if (moved)
                ModLog.Info("[NUDGE] offset fwd=" + offsetMetres.x.ToString("0.000") + " up=" + offsetMetres.y.ToString("0.000") + " lat=" + offsetMetres.z.ToString("0.000") + " (step " + Names[prec] + " m)");
        }
    }
}
