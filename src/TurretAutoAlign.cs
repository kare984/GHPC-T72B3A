using UnityEngine;

namespace B3AMod
{
    /// <summary>Self-aligns the turret skin against the visible turret meshes once, five seconds after mounting.
    ///
    /// The delta is measured between our collider bounds and the turret renderers' bounds, both rotating together, so the
    /// value is independent of where the turret points. Applying it here means placement no longer depends on a human
    /// reading numbers out of a log - the correction happens in game and reports what it did.</summary>
    public class TurretAutoAlign : MonoBehaviour
    {
        public Transform hull;
        public Transform turretRoot;
        public TurretPlacementPin pin;
        float t0 = -1f;
        bool done;
        void LateUpdate()
        {
            if (done || pin == null || hull == null || turretRoot == null)
                return;
            if (t0 < 0f)
            {
                t0 = Time.time;
                return;
            }

            if (Time.time - t0 < 5f)
                return;
            done = true;
            Bounds mine = new Bounds();
            bool hasMine = false;
            foreach (var c in GetComponentsInChildren<Collider>(true))
            {
                if (c == null)
                    continue;
                if (!hasMine)
                {
                    mine = c.bounds;
                    hasMine = true;
                }
                else
                    mine.Encapsulate(c.bounds);
            }

            if (!hasMine)
            {
                ModLog.Info("[ALIGN] no colliders");
                return;
            }

            Bounds model = new Bounds();
            bool hasModel = false;
            foreach (var r in turretRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null)
                    continue;
                if (!hasModel)
                {
                    model = r.bounds;
                    hasModel = true;
                }
                else
                    model.Encapsulate(r.bounds);
            }

            if (!hasModel)
            {
                ModLog.Info("[ALIGN] no turret renderers");
                return;
            }

            Vector3 deltaWorld = mine.center - model.center;
            Vector3 deltaHull = hull.InverseTransformVector(deltaWorld); // x=right, y=up, z=forward
            Vector3 before = pin.hullOffset;
            pin.hullOffset = before - deltaHull;
            ModLog.Info("[ALIGN] deltaHull=" + deltaHull.ToString("F2") + " offset " + before.ToString("F2") + " -> " + pin.hullOffset.ToString("F2") + " | mineSize=" + mine.size.ToString("F2") + " modelSize=" + model.size.ToString("F2"));
        }
    }
}
