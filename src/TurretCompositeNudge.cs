using System.Collections.Generic;
using UnityEngine;

namespace B3AMod
{
    internal class TurretCompositeNudge : MonoBehaviour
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
        readonly List<Transform> targets = new List<Transform>();
        Vector3 applied = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        void Start()
        {
            Collect();
        }

        void Collect()
        {
            targets.Clear();
            foreach (var t in Object.FindObjectsOfType<Transform>(true))
            {
                if (t == null)
                    continue;
                string n = t.name.ToLowerInvariant();
                if (!n.Contains("composite_armor_turret"))
                    continue; // TURRET group only
                targets.Add(t);
            }

            ModLog.Info("[TCOMP] turret composite targets=" + targets.Count);
        }

        void LateUpdate()
        {
            if (!inputBroken)
            {
                try
                {
                    ReadKeys();
                }
                catch
                {
                    inputBroken = true;
                    ModLog.Info("[TCOMP] input unavailable - disabled");
                }
            }

            if (targets.Count == 0)
            {
                Collect();
                return;
            }

            if (offsetMetres == applied)
                return;
            Vector3 delta = offsetMetres - applied;
            if (applied.x == float.MaxValue)
                delta = offsetMetres;
            foreach (var t in targets)
            {
                if (t == null)
                    continue;
                float s = t.parent != null ? Mathf.Max(Mathf.Abs(t.parent.lossyScale.x), 1e-4f) : 1f;
                t.position += delta * s; // delta is metres -> world
            }

            applied = offsetMetres;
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
                ModLog.Info("[TCOMP] precision = " + Names[prec] + " m");
            }

            if (Input.GetKeyDown(KeyCode.Keypad5))
                ModLog.Info("[TCOMP] offset fwd=" + offsetMetres.x.ToString("0.000") + " up=" + offsetMetres.y.ToString("0.000") + " lat=" + offsetMetres.z.ToString("0.000") + " prec=" + Names[prec]);
            if (moved)
                ModLog.Info("[TCOMP] offset fwd=" + offsetMetres.x.ToString("0.000") + " up=" + offsetMetres.y.ToString("0.000") + " lat=" + offsetMetres.z.ToString("0.000") + " (step " + Names[prec] + " m)");
        }
    }
}
