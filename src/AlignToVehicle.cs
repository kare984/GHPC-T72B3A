using MelonLoader;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Moves the model so its own bounds centre sits on the vehicle root, then reports.</summary>
    public class AlignToVehicle : MonoBehaviour
    {
        public Transform vehicle;
        private void Start()
        {
            if (vehicle == null)
                return;
            Bounds b = new Bounds();
            bool has = false;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r == null)
                    continue;
                if (!has)
                {
                    b = r.bounds;
                    has = true;
                }
                else
                    b.Encapsulate(r.bounds);
            }

            if (!has)
                return;
            Vector3 shift = new Vector3(vehicle.position.x - b.center.x, 0f, vehicle.position.z - b.center.z);
            transform.position += shift;
            MelonLogger.Msg("[Align] shift=" + shift.ToString("0.00") + " residual=" + ((transform.position - vehicle.position).magnitude).ToString("0.00"));
        }
    }
}
