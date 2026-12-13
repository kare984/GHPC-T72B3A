using System.Collections.Generic;
using UnityEngine;
using GHPC;

namespace B3AMod
{
    /// <summary>
    /// Our own armour, stage 1: homogeneous steel (RHA) plates generated from the model's own bounds.
    ///
    /// Why generated and not authored: there is no composite/interior model yet, so the goal is simply "the
    /// replacement vehicle stops using the stock T-72 armour values and answers with our own numbers". Each plate
    /// is a BoxCollider + UniformArmor, which is exactly the granularity the game itself uses (one armour
    /// component per collider), so individual plates can later be swapped for hand-authored ones without touching
    /// anything else.
    ///
    /// Stock armour is disabled at the same time - ONLY the UniformArmor components, never the hull collider:
    /// removing the collider makes rounds pass straight through the vehicle.
    ///
    /// Thickness values are NORMAL (perpendicular) RHA equivalent in mm; the game applies the impact angle itself
    /// (UniformArmor.AngleMatters), so an angled plate gets its LOS bonus for free.
    /// </summary>
    public class HomogeneousArmor : MonoBehaviour
    {
        public Transform hullRoot;
        public Transform turretRoot;
        // ---- normal RHA thickness, mm (edit these to tune) ----
        public float hullFrontUpper = 80f;
        public float hullFrontLower = 80f;
        public float hullSideUpper = 80f;
        public float hullSideLower = 20f;
        public float hullRear = 40f;
        public float hullRoof = 20f;
        public float hullFloor = 20f;
        // turret: PHYSICAL cast-steel thickness only - no composite inflation. The composite cavities are being
        // modelled separately and will be added as their own plates later, so these stay "as thick as it is".
        public float turretFront = 200f;
        public float turretSide = 90f;
        public float turretRear = 65f;
        public float turretRoof = 30f;
        public bool disableStockArmor = true;
        private bool built;
        private float nextTry;
        private void Update()
        {
            if (built)
                return;
            if (Time.time < nextTry)
                return;
            nextTry = Time.time + 1f;
            if (!SceneGate.Ready || hullRoot == null)
                return;
            built = true;
            try
            {
                Build();
            }
            catch (System.Exception e)
            {
                ModLog.Trace("[Armor] build aborted: " + e.GetType().Name);
            }
        }

        private void Build()
        {
            int plates = 0;
            plates += BuildHullPlates();
            plates += BuildTurretPlates();
            int stock = disableStockArmor ? DisableStock() : 0;
            ModLog.Trace("[Armor] plates=" + plates + " stockArmorDisabled=" + stock);
        }

        // ---------- hull: front upper/lower, sides, rear, roof, floor ----------
        private int BuildHullPlates()
        {
            Bounds b = LocalBounds(hullRoot);
            Vector3 c = b.center, e = b.extents;
            float splitY = c.y + e.y * 0.15f; // upper plate above, lower plate below
            int n = 0;
            // front (upper / lower)
            n += Plate("hull front upper", hullRoot, c + new Vector3(0f, (splitY + c.y + e.y) * 0.5f, e.z), new Vector3(e.x * 2f, (c.y + e.y) - splitY, 0.2f), hullFrontUpper, 68f);
            n += Plate("hull front lower", hullRoot, c + new Vector3(0f, (c.y - e.y + splitY) * 0.5f, e.z), new Vector3(e.x * 2f, splitY - (c.y - e.y), 0.2f), hullFrontLower, 30f);
            // sides (upper / lower)
            foreach (int s in new[]
            {
                -1,
                1
            }

            )
            {
                n += Plate("hull side upper", hullRoot, c + new Vector3(s * e.x, c.y + e.y * 0.45f, 0f), new Vector3(0.2f, e.y * 0.55f, e.z * 2f), hullSideUpper, 90f);
                n += Plate("hull side lower", hullRoot, c + new Vector3(s * e.x, c.y - e.y * 0.55f, 0f), new Vector3(0.2f, e.y * 0.5f, e.z * 2f), hullSideLower, 90f);
            }

            // rear / roof / floor
            n += Plate("hull rear", hullRoot, c + new Vector3(0f, c.y * 0f, -e.z), new Vector3(e.x * 2f, e.y * 1.6f, 0.2f), hullRear, 90f);
            n += Plate("hull roof", hullRoot, c + new Vector3(0f, e.y, 0f), new Vector3(e.x * 2f, 0.2f, e.z * 2f), hullRoof, 90f);
            n += Plate("hull floor", hullRoot, c + new Vector3(0f, -e.y, 0f), new Vector3(e.x * 2f, 0.2f, e.z * 2f), hullFloor, 90f);
            return n;
        }

        // ---------- turret: front / sides / rear / roof ----------
        private int BuildTurretPlates()
        {
            if (turretRoot == null)
                return 0;
            Bounds b = LocalBounds(turretRoot);
            Vector3 c = b.center, e = b.extents;
            int n = 0;
            n += Plate("turret front", turretRoot, c + new Vector3(0f, 0f, e.z), new Vector3(e.x * 1.7f, e.y * 1.6f, 0.2f), turretFront, 60f);
            foreach (int s in new[]
            {
                -1,
                1
            }

            )
                n += Plate("turret side", turretRoot, c + new Vector3(s * e.x, 0f, 0f), new Vector3(0.2f, e.y * 1.6f, e.z * 1.8f), turretSide, 80f);
            n += Plate("turret rear", turretRoot, c + new Vector3(0f, 0f, -e.z), new Vector3(e.x * 1.7f, e.y * 1.6f, 0.2f), turretRear, 80f);
            n += Plate("turret roof", turretRoot, c + new Vector3(0f, e.y, 0f), new Vector3(e.x * 1.8f, 0.2f, e.z * 1.8f), turretRoof, 90f);
            return n;
        }

        private int Plate(string name, Transform parent, Vector3 localCentre, Vector3 localSize, float rha, float yawDeg)
        {
            var go = new GameObject("ARM_" + name.Replace(' ', '_'));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localCentre;
            go.transform.localRotation = Quaternion.Euler(0f, yawDeg == 90f ? 90f : 0f, 0f);
            // the game only resolves hits on "Penetrable" objects that sit on layer 8 (this is what the M1 and
            // Bradley mods do); without both, a round passes the plate by with no armour check at all
            go.tag = "Penetrable";
            go.layer = 8;
            var box = go.AddComponent<BoxCollider>();
            box.size = localSize;
            box.center = Vector3.zero;
            var armor = go.AddComponent<UniformArmor>();
            armor.SetName(name);
            armor.PrimarySabotRha = rha;
            armor.PrimaryHeatRha = rha;
            armor.SecondarySabotRha = rha;
            armor.SecondaryHeatRha = rha;
            armor.AngleMatters = true;
            return 1;
        }

        /// <summary>world-space bounds of everything under a root, converted to that root's local space</summary>
        private static Bounds LocalBounds(Transform root)
        {
            bool any = false;
            Bounds w = new Bounds(root.position, Vector3.zero);
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || r.GetComponent<ParticleSystem>() != null)
                    continue;
                // the gun, tracks and wheels are children of the same root: including them stretched the bounds
                // to the barrel tip, which put plates in front of the vehicle (they even blocked the laser)
                string rn = r.name.ToLowerInvariant();
                if (rn.Contains("gun") || rn.Contains("barrel") || rn.Contains("track") || rn.Contains("wheel") || rn.Contains("sprocket") || rn.Contains("mg") || rn.Contains("idler"))
                    continue;
                if (any)
                    w.Encapsulate(r.bounds);
                else
                {
                    w = r.bounds;
                    any = true;
                }
            }

            // convert to local: size is all we really use, but keep it honest
            Vector3 ls = root.InverseTransformVector(w.size);
            Vector3 lc = root.InverseTransformPoint(w.center);
            // shrink slightly so plates sit inside the hull instead of poking out of it
            return new Bounds(lc, new Vector3(Mathf.Abs(ls.x), Mathf.Abs(ls.y), Mathf.Abs(ls.z)) * 0.94f);
        }

        /// <summary>turn off the STOCK armour only. The colliders stay, otherwise rounds pass through.</summary>
        private int DisableStock()
        {
            int off = 0;
            foreach (var a in SceneGate.All<UniformArmor>())
            {
                if (a == null || !SceneGate.Alive(a))
                    continue;
                if (a.transform.IsChildOf(hullRoot))
                    continue; // ours
                if (turretRoot != null && a.transform.IsChildOf(turretRoot))
                    continue;
                if (Vector3.Distance(a.transform.position, hullRoot.position) > 12f)
                    continue;
                a.enabled = false;
                off++;
            }

            return off;
        }
    }
}
