using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    internal sealed class LateGroupRegister : MonoBehaviour
    {
        Vehicle vic;
        float t0;
        int pass;
        static readonly float[] At =
        {
            2f,
            5f,
            9f,
            14f
        };
        internal static void Arm(Vehicle v)
        {
            if (v == null)
                return;
            var go = new GameObject("B3A_LATE_REGISTER");
            var c = go.AddComponent<LateGroupRegister>();
            c.vic = v;
            c.t0 = Time.time;
        }

        void Update()
        {
            if (vic == null)
            {
                Destroy(gameObject);
                return;
            }

            if (pass >= At.Length)
                return;
            if (Time.time - t0 < At[pass])
                return;
            pass++;
            VanillaArmorKill.Run(vic, late: true);
            GroupRegister.Run(vic.gameObject);
            if (pass == At.Length)
            {
                if (ModLog.Verbose)
                    GroupCountCheck.Run(vic);
                Destroy(gameObject);
            }

            ModLog.Info("[LATEREG] pass=" + pass + " (group rebuilt by the game after spawn)");
        }
    }
}
