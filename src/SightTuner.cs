using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// In-game tuner for the three sight points, one at a time.
    ///
    /// NUMPAD 5 cycles the active point (MAIN -> LRF -> BACKUP), the movement keys nudge only the active one, so each
    /// window can be lined up separately. The gunner optic follows the MAIN point, so tuning MAIN tunes the camera.
    ///
    ///   Num5          cycle active point
    ///   Num8 / Num2   forward / back
    ///   Num4 / Num6   left / right
    ///   Num7 / Num1   up / down
    ///   Num/          fine step (1 cm instead of 10 cm)
    ///   Num0          print all three offsets from the original positions
    /// </summary>
    public class SightTuner : MonoBehaviour
    {
        public Transform[] points; // MAIN, LRF, BACKUP (moved live)
        public Transform axis; // hull root: forward / right / up
        public int active;
        public bool verboseLog;
        private Vector3[] origin;
        private float repeat;
        private void Start()
        {
            if (points == null)
                return;
            origin = new Vector3[points.Length];
            for (int i = 0; i < points.Length; i++)
                if (points[i] != null)
                    origin[i] = points[i].position;
            ModLog.Info("[SightTune] Num5 cycle; Num8/2 fwd/back; Num4/6 left/right; Num7/1 up/down; Num/ fine; Num0 print");
        }

        private void Update()
        {
            if (points == null || points.Length == 0 || axis == null)
                return;
            if (Input.GetKeyDown(KeyCode.Keypad5))
            {
                active = (active + 1) % points.Length;
                ModLog.Info("[SightTune] active=" + active + " (" + (points[active] != null ? points[active].name : "-") + ")");
            }

            float step = Input.GetKey(KeyCode.KeypadDivide) ? 0.01f : 0.1f; // numpad / = fine
            Vector3 d = Vector3.zero;
            if (Input.GetKey(KeyCode.Keypad8))
                d += axis.forward;
            if (Input.GetKey(KeyCode.Keypad2))
                d -= axis.forward;
            if (Input.GetKey(KeyCode.Keypad4))
                d -= axis.right;
            if (Input.GetKey(KeyCode.Keypad6))
                d += axis.right;
            if (Input.GetKey(KeyCode.Keypad7))
                d += axis.up;
            if (Input.GetKey(KeyCode.Keypad1))
                d -= axis.up;
            if (d != Vector3.zero && points[active] != null)
            {
                repeat += Time.deltaTime;
                if (repeat < 0.12f)
                    return;
                repeat = 0f;
                points[active].position += d * step;
                ModLog.Info("[SightTune] pt" + active + " " + Offset(active).ToString("0.00"));
                return;
            }

            repeat = 0f;
            if (Input.GetKeyDown(KeyCode.Keypad0))
            {
                for (int i = 0; i < points.Length; i++)
                    ModLog.Info("[SightTune] FINAL pt" + i + " offset=" + Offset(i).ToString("0.000") + " fwd=" + Vector3.Dot(Offset(i), axis.forward).ToString("0.000") + " right=" + Vector3.Dot(Offset(i), axis.right).ToString("0.000") + " up=" + Vector3.Dot(Offset(i), axis.up).ToString("0.000"));
            }
        }

        private Vector3 Offset(int i)
        {
            if (origin == null || i >= points.Length || points[i] == null)
                return Vector3.zero;
            return points[i].position - origin[i];
        }
    }
}
