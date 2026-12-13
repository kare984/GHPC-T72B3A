using System.Collections.Generic;
using UnityEngine;

namespace B3AMod
{
    internal static class ArmourVisReport
    {
        static bool done;
        static float next;
        static int attempts;
        static bool saidWait;
        const int MaxAttempts = 4;
        internal static void Tick()
        {
            if (!DiagnosticsConfig.Enabled)
                return;
            if (done)
                return;
            if (attempts >= MaxAttempts)
            {
                done = true;
                return;
            }

            if (Time.time < next)
                return;
            next = Time.time + 4f;
            attempts++;
            var ours = new List<Collider>();
            int marked = 0;
            foreach (var pa in Resources.FindObjectsOfTypeAll<B3AArmourMarker>())
            {
                if (pa == null || pa.gameObject == null)
                    continue;
                marked++;
                var col = pa.GetComponent<Collider>();
                if (col != null)
                    ours.Add(col);
            }

            ModLog.Trace("[VIS] markedObjects=" + marked + " withCollider=" + ours.Count);
            if (ours.Count == 0)
                return;
            var group = GroupColliders();
            var namesA = new HashSet<string>();
            var vertsB = new HashSet<int>();
            int ok = 0, fail = 0;
            foreach (var c in ours)
            {
                var mc = c as MeshCollider;
                bool readable = mc == null || (mc.sharedMesh != null && mc.sharedMesh.isReadable);
                int verts = mc != null && mc.sharedMesh != null ? mc.sharedMesh.vertexCount : -1;
                string nm = c.gameObject.name;
                bool groupA = nm.StartsWith("composite_armor") || nm.StartsWith("ex_era");
                var fails = new System.Text.StringBuilder();
                if (!readable)
                    fails.Append("meshNotReadable ");
                if (c.isTrigger)
                    fails.Append("isTrigger ");
                if (c.gameObject.layer != 8)
                    fails.Append("layer" + c.gameObject.layer + " ");
                if (!c.enabled)
                    fails.Append("disabled ");
                if (group != null && !group.Contains(c))
                    fails.Append("notInGroup ");
                if (groupA)
                {
                    if (!namesA.Add(nm))
                        ModLog.Trace("[VIS] DUPLICATE-A name=" + nm);
                }
                else
                {
                    if (!vertsB.Add(verts))
                        ModLog.Trace("[VIS] DUPLICATE-B verts=" + verts + " name=" + nm);
                }

                if (fails.Length == 0)
                    ok++;
                else
                    fail++;
                ModLog.Trace("[VIS] " + (groupA ? "A name=" + nm : "B verts=" + verts) + " name=" + nm + " " + (fails.Length == 0 ? "OK" : "FAIL(" + fails.ToString().Trim() + ")"));
            }

            ModLog.Trace("[VIS] total=" + ours.Count + " ok=" + ok + " fail=" + fail);
            done = true;
        }

        static List<Collider> cachedGroup;
        static List<Collider> GroupColliders()
        {
            if (cachedGroup != null)
                return cachedGroup;
            var t = HarmonyLib.AccessTools.TypeByName("GHPC.PhysicsHelpers.RaycastColliderGroup");
            if (t == null)
                return null;
            var f = t.GetField("childColliders", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            if (f == null)
                return null;
            cachedGroup = new List<Collider>();
            foreach (var o in Resources.FindObjectsOfTypeAll(t))
            {
                var comp = o as Component;
                if (comp == null)
                    continue;
                if (f.GetValue(comp)is List<Collider> list)
                    cachedGroup.AddRange(list);
            }

            return cachedGroup;
        }
    }
}
