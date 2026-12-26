using GHPC;
using GHPC.Camera;
using GHPC.Player;
using GHPC.Utility;
using UnityEngine;

namespace B3AMod
{
    // Each physical sight remembers its own switch. The main thermal image,
    // night intensifier and IR illuminator have independent controls.
    internal sealed class ReticleLight
    {
        int lastFrame = -1;
        bool? daylight;
        bool on;

        internal bool Read(CameraSlot slot)
        {
            if (lastFrame == Time.frameCount)
                return on;
            lastFrame = Time.frameCount;
            bool day = SceneController.IsDaytime;
            if (daylight != day)
            {
                daylight = day;
                on = !day;
            }
            var input = PlayerInput.Instance;
            if (slot && CameraSlot.ActiveInstance == slot && input && input.AllowPlayerStrictLiveInput &&
                !input.BlockKeyboardInput && !input.SuspendCameraInputs && !input.IsMapActive &&
                InputUtil.MainPlayer.GetButtonDown("Reticle Illumination"))
                on = !on;
            return on;
        }
    }
}
