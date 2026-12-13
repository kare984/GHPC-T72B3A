using GHPC.Equipment.Optics;
using GHPC.Camera;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Adds a NEW gunner optic on our model's sight window (the technique the M1 AMP mod uses for its CITV / CROWS:
    /// a new sight with its own transform, never moving the vanilla one).
    ///
    /// The vanilla TPD-K1 optic is left exactly as it is, so the reticle, stabilisation and ranging chain keep
    /// working. The new optic copies the vanilla optic's configuration (FOVs, alignment, reticle, slot settings) and
    /// only overrides its position - it is placed on the window the modeller marked and follows the turret.
    /// </summary>
    public class SightAddon : MonoBehaviour
    {
        public Transform anchor; // moves with the turret (recomputed every frame)
        public Transform follow; // turret: rotation source
        public Transform opticRoot; // the new optic object
        public GHPC.Camera.CameraSlot slot;
        public float diagnosticLift;
        private float nextLog;
        private void LateUpdate()
        {
            if (anchor == null || opticRoot == null)
                return;
            opticRoot.position = anchor.position + Vector3.up * diagnosticLift;
            if (follow != null)
                opticRoot.rotation = follow.rotation;
            if (Time.time > nextLog)
            {
                nextLog = Time.time + 2f;
                var active = GHPC.Camera.CameraSlot.ActiveInstance;
                ModLog.Info("[AddOptic] active=" + (active == null ? "none" : active.name) + " ours=" + (active == slot) + " at " + opticRoot.position.ToString("0.00"));
            }
        }
    }

    internal static class SightAddonInstaller
    {
        private static readonly System.Collections.Generic.HashSet<int> done = new System.Collections.Generic.HashSet<int>();
        private static readonly Vector3 LocalPoint = new Vector3(-0.7646f, 2.1334f, 0.2170f);
        private static readonly Vector3 FineTune = new Vector3(0.01f, 0.17f, -0.06f); // fwd / right / up
        internal static void Run(Vehicle vic)
        {
            if (vic == null || !done.Add(vic.GetInstanceID()))
                return;
            var flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            Transform hull = null, turret = null;
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                string n = t.name.ToLowerInvariant();
                if (hull == null && n.Contains("b3a hull") && n.Contains("swap"))
                    hull = t;
                if (turret == null && n.Contains("turret") && n.Contains("swap"))
                    turret = t;
            }

            if (hull == null)
            {
                ModLog.Info("[AddOptic] hull root not found");
                return;
            }

            // the vanilla gunner optic: our template
            UsableOptic template = null;
            foreach (var o in vic.GetComponentsInChildren<UsableOptic>(true))
            {
                if (o == null)
                    continue;
                string p = PathOf(o.transform).ToLowerInvariant();
                if (p.Contains("tpn") || p.Contains("night"))
                    continue;
                template = o;
                break;
            }

            if (template == null)
            {
                ModLog.Info("[AddOptic] vanilla optic template not found");
                return;
            }

            int before = Resources.FindObjectsOfTypeAll<UsableOptic>().Length;
            int slotsBefore = Resources.FindObjectsOfTypeAll<CameraSlot>().Length;
            Vector3 world = hull.position + hull.rotation * LocalPoint + hull.forward * FineTune.x + hull.right * FineTune.y + hull.up * FineTune.z;
            var go = new GameObject("B3A_SIGHT_NEW");
            Object.DontDestroyOnLoad(go);
            go.transform.position = world;
            go.transform.rotation = turret != null ? turret.rotation : hull.rotation;
            var slot = go.AddComponent<CameraSlot>();
            var optic = go.AddComponent<UsableOptic>();
            CopyFields(template, optic, flags);
            CopyFields(template.GetComponent<CameraSlot>(), slot, flags);
            // point everything at the new transform
            SetTransformField(optic, "Transform", go.transform);
            SetTransformField(optic, "LevelTransform", turret != null ? turret : hull);
            foreach (var fi in typeof(UsableOptic).GetFields(flags))
                if (fi.FieldType == typeof(CameraSlot))
                    fi.SetValue(optic, slot);
            var moverGo = new GameObject("B3A_SightAddon");
            Object.DontDestroyOnLoad(moverGo);
            var mv = moverGo.AddComponent<SightAddon>();
            var anchorGo = new GameObject("B3A_SightAnchor");
            Object.DontDestroyOnLoad(anchorGo);
            anchorGo.transform.position = world;
            mv.anchor = anchorGo.transform;
            mv.follow = turret;
            mv.opticRoot = go.transform;
            mv.slot = slot;
            // temporary diagnostic offset: clearly above the turret, so it is obvious whether the game really uses
            // this optic or still the vanilla one
            mv.diagnosticLift = 0f;
            var intFix = moverGo.AddComponent<SightInteriorFix>();
            intFix.optic = go.transform;
            // hand the new slot to the vehicle so it appears in the optic cycle (space switches sights in game)
            try
            {
                var prop = vic.GetType().GetProperty("DesignatedCameraSlots", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (prop != null)
                {
                    var coll = prop.GetValue(vic);
                    if (coll is System.Collections.IList list)
                    {
                        int c0 = list.Count;
                        // REPLACE the vanilla gunner slot with ours at the same index: the sight view (Shift) then
                        // opens straight into the optic on our model, no key press or cycling needed.
                        var vanillaSlot = template.GetComponent<CameraSlot>();
                        int idx = vanillaSlot != null ? list.IndexOf(vanillaSlot) : -1;
                        if (idx >= 0)
                        {
                            list[idx] = slot;
                            ModLog.Info("[AddOptic] replaced vanilla slot at index " + idx + " (count " + list.Count + ")");
                        }
                        else
                        {
                            list.Add(slot);
                            ModLog.Info("[AddOptic] DesignatedCameraSlots " + c0 + "->" + list.Count + " (appended)");
                        }
                    }
                    else
                        ModLog.Info("[AddOptic] DesignatedCameraSlots type=" + (coll == null ? "null" : coll.GetType().Name));
                }
                else
                    ModLog.Info("[AddOptic] DesignatedCameraSlots property not found");
            }
            catch (System.Exception e)
            {
                ModLog.Info("[AddOptic] slot registration failed: " + e.Message);
            }

            // the game keeps its own active slot (the vanilla TPD-K1); assigning the static ActiveInstance is what
            // actually makes the sight view render from OUR optic instead of the replaced list entry
            try
            {
                var prop = typeof(GHPC.Camera.CameraSlot).GetProperty("ActiveInstance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                prop?.SetValue(null, slot);
                ModLog.Info("[AddOptic] ActiveInstance forced to ours -> " + (GHPC.Camera.CameraSlot.ActiveInstance == slot));
            }
            catch (System.Exception e)
            {
                ModLog.Info("[AddOptic] ActiveInstance set failed: " + e.Message);
            }

            int after = Resources.FindObjectsOfTypeAll<UsableOptic>().Length;
            int slotsAfter = Resources.FindObjectsOfTypeAll<CameraSlot>().Length;
            ModLog.Info("[AddOptic] new optic at " + world.ToString("0.00") + " template=" + PathOf(template.transform) + " optics " + before + "->" + after + " slots " + slotsBefore + "->" + slotsAfter);
        }

        private static void CopyFields(object from, object to, System.Reflection.BindingFlags flags)
        {
            if (from == null || to == null)
                return;
            var ty = from.GetType();
            foreach (var fi in ty.GetFields(flags))
            {
                if (fi.IsStatic || fi.IsInitOnly)
                    continue;
                try
                {
                    fi.SetValue(to, fi.GetValue(from));
                }
                catch
                {
                }
            }
        }

        private static void SetTransformField(object target, string name, Transform value)
        {
            if (target == null)
                return;
            var fi = target.GetType().GetField(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (fi == null || fi.FieldType != typeof(Transform))
                return;
            try
            {
                fi.SetValue(target, value);
            }
            catch
            {
            }
        }

        private static string PathOf(Transform t)
        {
            if (t == null)
                return "-";
            var sb = new System.Text.StringBuilder(t.name);
            for (var p = t.parent; p != null; p = p.parent)
                sb.Insert(0, p.name + "/");
            return sb.ToString();
        }
    }
}
