using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// The bearing frame carries the roof inclination; the child cancels the
    /// prefab's authored inclination before native local yaw is applied. This
    /// keeps the seating plane fixed instead of letting it wobble during traverse.
    /// </summary>
    public class TurretYaw : MonoBehaviour
    {
        public Transform gameTurret;
        internal SlewableTurret nativeTurret;
        public Transform ringBone;
        public Transform hull;
        // measured on our hull mesh (metres, hull space)
        // Measured from the shipped HUL_@root opening (360 radial samples):
        // centre (.022781, .104840), radius 1.05594 m; bone (.022873, .104577).
        // No centimetre-sized eccentric translation or arbitrary seating depression.
        public Vector3 ringCentreOffset = Vector3.zero;
        public float tiltDeg = 1.189f;
        public float verticalTrim = 0f;
        public float authoredTiltDeg = 1.169f;
        public float yawOffsetDeg = 0f; // prefab is authored facing +Z, so no rest offset
        private Transform pivot;
        Transform head, headParent, cupola;
        SosnaFireControl optics;
        Vector3 stockEye;
        // The exposed commander stands on the visible ring axis. Only the
        // ordinary free-look slot moves. SOSNA positions the linked optic.
        void BindCommander()
        {
            cupola = transform.Find("6P50 cradle/bone_mg_aa_h_01");
            var owner = hull.GetComponentInParent<GHPC.Vehicle.Vehicle>(true);
            if (!owner || !cupola)
                return;
            foreach (var slot in owner.GetComponentsInChildren<GHPC.Camera.CameraSlot>(true))
            {
                if (slot.name != "commander head" || slot.GetComponentInParent<GHPC.Vehicle.Vehicle>(true) != owner)
                    continue;
                head = slot.transform;
                headParent = head.parent;
                stockEye = head.localPosition;
                return;
            }
        }

        void OnDisable()
        {
            if (head && head.parent == headParent)
                head.localPosition = stockEye;
        }

        private Vector3 pivotBaseLocalPos;
        private bool ready;
        private GHPC.Effects.DetachableParent detachable;
        private void BindDetachment()
        {
            var owner = hull.GetComponentInParent<GHPC.Vehicle.Vehicle>(true);
            if (owner == null)
                return;
            foreach (var part in owner.GetComponentsInChildren<GHPC.Effects.DetachableParent>(true))
                if (part.Transform != null && part.MassKg > 1000 && gameTurret != null && (gameTurret == part.Transform || gameTurret.IsChildOf(part.Transform)))
                {
                    detachable = part;
                    detachable.DidDetach += OnNativeDetach;
                    ModLog.Info("[B3A_TURRET_DETACH] bound native " + part.name);
                    break;
                }
        }

        private void OnNativeDetach()
        {
            if (pivot == null || detachable == null)
                return;
            pivot.SetParent(detachable.Transform, true);
            foreach (var driver in GetComponentsInChildren<GunBarrelFollow>(true))
                driver.enabled = false;
            foreach (var driver in GetComponentsInChildren<CoaxGunFollow>(true))
                driver.enabled = false;
            enabled = false;
            ModLog.Info("[B3A_TURRET_DETACH] custom turret adopted by native detached rigidbody");
        }

        private void OnDestroy()
        {
            if (detachable != null)
                detachable.DidDetach -= OnNativeDetach;
        }

        private void Start()
        {
            if (hull == null && ringBone != null)
                hull = ringBone.root;
            if (hull == null || ringBone == null)
                return;
            var go = new GameObject("TurretPivotNode");
            pivot = go.transform;
            pivot.SetParent(hull, false);
            pivot.position = ringBone.position + hull.rotation * ringCentreOffset;
            pivot.rotation = hull.rotation;
            // seat the turret with the trim applied in the hull's frame
            pivotBaseLocalPos = pivot.localPosition + Vector3.up * verticalTrim;
            pivot.localPosition = pivotBaseLocalPos;
            transform.SetParent(pivot, false);
            transform.localPosition = Vector3.zero;
            // The prefab's underside is already inclined. Level it in the bearing
            // frame before yawing, otherwise its authored tilt precesses with yaw.
            transform.localRotation = Quaternion.AngleAxis(-authoredTiltDeg, Vector3.right);
            ready = true;
            BindDetachment();
            TurretRingSleeve.Install(hull, pivotBaseLocalPos, tiltDeg);
            KordMount.Attach(transform, hull, ringBone);
            BindCommander();
            ModLog.Info("[TURRETSEAT] pivot=" + pivot.position.ToString("F3") + " tilt=" + tiltDeg.ToString("F2") + "deg trim=" + verticalTrim.ToString("F3") + " authoredTiltCancelled=" + authoredTiltDeg.ToString("F3") + " scale=" + transform.lossyScale.ToString("F4"));
        }

        private void LateUpdate()
        {
            if (!ready || pivot == null)
                return;
            if (nativeTurret != null && nativeTurret.Turret != null)
                gameTurret = nativeTurret.Turret.transform;
            if (gameTurret == null)
                return;
            float yaw = gameTurret.localEulerAngles.y;
            if (yaw > 180f)
                yaw -= 360f;
            pivot.localPosition = pivotBaseLocalPos;
            pivot.localRotation = Quaternion.AngleAxis(tiltDeg, Vector3.right) * Quaternion.AngleAxis(yaw + yawOffsetDeg, Vector3.up);
            if (head && cupola && head.parent == headParent)
            {
                if (!optics)
                    optics = head.GetComponentInParent<SosnaFireControl>(true);
                if (optics && optics.UsingCommander)
                    return;
                head.position = cupola.position + cupola.parent.up * .74f;
            }
        }
    }
}
