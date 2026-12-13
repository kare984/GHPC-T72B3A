using System.Collections.Generic;
using GHPC;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Read-only census of explicitly registered armour, independent of hierarchy moves.</summary>
    internal static class XraySizeProbe
    {
        internal static Vehicle lastVic;
        internal static void Run(Vehicle vic)
        {
            if (!ModLog.Verbose)
                return;
            if (vic == null || lastVic != null)
                return;
            lastVic = vic;
            Census("initial");
        }

        sealed class Counts
        {
            internal int L8, L15, L21, Other, Total, Enabled, Active, Visible15;
            internal readonly HashSet<string> Names = new HashSet<string>();
            internal void Add(Renderer r)
            {
                Total++;
                Names.Add(r.gameObject.name);
                int layer = r.gameObject.layer;
                if (layer == 8)
                    L8++;
                else if (layer == 15)
                    L15++;
                else if (layer == 21)
                    L21++;
                else
                    Other++;
                if (r.enabled)
                    Enabled++;
                if (r.gameObject.activeInHierarchy)
                    Active++;
                if (layer == 15 && r.enabled && r.gameObject.activeInHierarchy)
                    Visible15++;
            }

            public override string ToString()
            {
                return L8 + "/" + L15 + "/" + L21 + "(" + Other + ")" + "[renderers=" + Total + ",names=" + Names.Count + ",enabled=" + Enabled + ",active=" + Active + ",visible15=" + Visible15 + "]";
            }
        }

        internal static void Census(string why)
        {
            if (!ModLog.Verbose)
                return;
            if (lastVic == null)
            {
                ModLog.Info("[XRAYSUM] " + why + " no-vehicle");
                return;
            }

            var skin = new Counts();
            var era = new Counts();
            var composite = new Counts();
            var entries = XrayAuditRegistry.ForVehicle(lastVic);
            foreach (var entry in entries)
            {
                if (entry.Role == "skin")
                    skin.Add(entry.Renderer);
                else if (entry.Role == "era")
                    era.Add(entry.Renderer);
                else if (entry.Role == "composite")
                    composite.Add(entry.Renderer);
            }

            // Read both values NOW; eventXray in 'why' is merely the event that started this sample window.
            ModLog.Info("[XRAYSUM] " + why + " vehicle=" + lastVic.GetInstanceID() + " xray=" + AarController.ShowXray + " inAar=" + AarController.InAar + " skin=" + skin + " era=" + era + " composite=" + composite + " source=registered format=layer8/layer15/layer21(other)");
            // Position samples here are after mounting/followers, unlike the install-time COMPLOCAL snapshot.
            foreach (var entry in entries)
            {
                if (entry.Role != "composite")
                    continue;
                var r = entry.Renderer;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null)
                    continue;
                Vector3 center = r.transform.TransformPoint(mf.sharedMesh.bounds.center);
                ModLog.Trace("[COMPAUDIT] vehicle=" + lastVic.GetInstanceID() + " object=" + r.gameObject.GetInstanceID() + " renderer=" + r.GetInstanceID() + " name=" + r.gameObject.name + " sample=" + why + " worldMeshCenter=" + center.ToString("F3") + " vehicleLocalMeshCenter=" + lastVic.transform.InverseTransformPoint(center).ToString("F3") + " layer=" + r.gameObject.layer + " enabled=" + r.enabled + " active=" + r.gameObject.activeInHierarchy + " parent=" + (r.transform.parent != null ? r.transform.parent.name : "<root>"));
            }
        }
    }
}
