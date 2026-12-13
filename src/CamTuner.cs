using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Numpad tuner for the gunner camera position.
    ///
    /// Moves only the camera slot (the reticle, stabilisation and ranging chain are untouched), so the view can be
    /// pushed out of the model visually until the outside world becomes visible.
    ///
    ///   Num5        cycle step size  (1cm / 10cm / 25cm)
    ///   Num8 / Num2 forward / back
    ///   Num4 / Num6 left / right
    ///   Num7 / Num1 up / down
    ///   Num0        print the total offset
    /// </summary>
    public class CamTuner : MonoBehaviour
    {
        public CameraSlotMove mover;
        public Transform axis;
        private Vector3 offset;
        private int stepIndex = 1;
        private static readonly float[] Steps =
        {
            0.01f,
            0.1f,
            0.25f
        };
        private float repeat;
        private void Update()
        {
            if (mover == null || axis == null)
                return;
            if (Input.GetKeyDown(KeyCode.Keypad5))
            {
                stepIndex = (stepIndex + 1) % Steps.Length;
                ModLog.Info("[CamTune] step=" + (Steps[stepIndex] * 100f).ToString("0") + "cm");
            }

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
            if (d != Vector3.zero)
            {
                repeat += Time.deltaTime;
                if (repeat < 0.12f)
                    return;
                repeat = 0f;
                offset += d * Steps[stepIndex];
                mover.worldOffset = offset;
                mover.transform.position = mover.Compute() + offset;
                ModLog.Info("[CamTune] offset=" + offset.ToString("0.00"));
                return;
            }

            repeat = 0f;
            if (Input.GetKeyDown(KeyCode.Keypad0))
                ModLog.Info("[CamTune] FINAL offset=" + offset.ToString("0.000") + " fwd=" + Vector3.Dot(offset, axis.forward).ToString("0.000") + " right=" + Vector3.Dot(offset, axis.right).ToString("0.000") + " up=" + Vector3.Dot(offset, axis.up).ToString("0.000"));
        }
    }
}
