using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace B3AMod
{
    /// <summary>One-shot dump of every collider under the vehicle: name, type, layer, tag, enabled, whether it is
    /// listed in the vehicle's RaycastColliderGroup, and its parent path. This replaces guesswork with data.</summary>
    internal static class ColliderDump
    {
        static bool done;
        internal static void Run(GameObject root)
        {
            if (done || root == null)
                return;
            done = true;
            var rcgType = AccessTools.TypeByName("GHPC.PhysicsHelpers.RaycastColliderGroup");
            List<Collider> listed = null;
            if (rcgType != null)
            {
                var f = rcgType.GetField("childColliders", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                foreach (var o in Resources.FindObjectsOfTypeAll(rcgType))
                {
                    var c = o as Component;
                    if (c == null || c.transform.root != root.transform.root)
                        continue;
                    if (f != null)
                        listed = f.GetValue(c) as List<Collider>;
                    break;
                }
            }

            int n = 0, ours = 0, ourIndex = 0;
            // RESEARCH ALL-081: vertex count is a unique, order-independent key for our 19 pieces; assert uniqueness instead
            // of assuming it, otherwise two rows silently diff against each other after any re-export.
            var seenVerts = new System.Collections.Generic.Dictionary<int, string>();
            foreach (var col in root.GetComponentsInChildren<Collider>(true))
            {
                if (col == null)
                    continue;
                string nm = col.gameObject.name.ToLowerInvariant();
                bool isOurs = col.GetComponent<B3AArmourMarker>() != null || nm.StartsWith("b3a_") || nm.Contains("ex_era") || nm.Contains("composite_armor") || nm.Contains("nbc_liner") || nm.Contains("arm_");
                if (isOurs)
                    ours++;
                if (n >= 200 && !isOurs)
                    continue; // keep the log readable: 200 stock lines max
                ModLog.Trace("[COLLDUMP] " + col.GetType().Name + " " + col.gameObject.name + " layer=" + col.gameObject.layer + " tag=" + col.gameObject.tag + " en=" + col.enabled + " trigger=" + col.isTrigger + " inGroup=" + (listed != null && listed.Contains(col)) + " path=" + PathOf(col.transform, root.transform));
                if (isOurs)
                {
                    ourIndex++;
                    var mc0 = col as MeshCollider;
                    bool readable = mc0 == null || mc0.sharedMesh != null && mc0.sharedMesh.isReadable;
                    bool inGroup = listed != null && listed.Contains(col);
                    var fails = new System.Text.StringBuilder();
                    if (!readable)
                        fails.Append("meshNotReadable ");
                    if (!inGroup)
                        fails.Append("notInGroup ");
                    if (col.isTrigger)
                        fails.Append("isTrigger ");
                    if (col.gameObject.layer != 8)
                        fails.Append("layer" + col.gameObject.layer + " ");
                    if (!col.enabled)
                        fails.Append("disabled ");
                    // stable key: display names repeat (10 turret pieces are all "Turret side array"),
                    // so print an ordinal plus the hierarchy path, which is unique and readable
                    int verts = (mc0 != null && mc0.sharedMesh != null) ? mc0.sharedMesh.vertexCount : -1;
                    if (!seenVerts.ContainsKey(verts))
                        seenVerts[verts] = "#" + ourIndex.ToString("D2");
                    else
                        ModLog.Trace("[VIS] DUPLICATE verts=" + verts + " at " + seenVerts[verts] + " and #" + ourIndex.ToString("D2"));
                    ModLog.Trace("[VIS] #" + ourIndex.ToString("D2") + " verts=" + verts + " go=" + PathOf(col.transform, root.transform) + " name=" + col.gameObject.name + " " + (fails.Length == 0 ? "OK" : "FAIL(" + fails.ToString().Trim() + ")"));
                }

                n++;
            }

            foreach (var st in root.GetComponentsInChildren<Collider>(true))
            {
                if (st == null)
                    continue;
                string sn = st.gameObject.name.ToLowerInvariant();
                if (!sn.Contains("hull side"))
                    continue;
                var b = st.bounds;
                ModLog.Info("[STOCK] " + st.gameObject.name + " type=" + st.GetType().Name + " worldUp=" + b.min.y.ToString("F2") + ".." + b.max.y.ToString("F2") + " worldFwd=" + b.min.z.ToString("F2") + ".." + b.max.z.ToString("F2") + " worldLat=" + b.min.x.ToString("F2") + ".." + b.max.x.ToString("F2"));
            }

            ModLog.Trace("[COLLDUMP] shown=" + n + " ours=" + ours + " groupListed=" + (listed != null ? listed.Count : -1));
        }

        static string PathOf(Transform t, Transform root)
        {
            string p = t.name;
            var cur = t.parent;
            int guard = 0;
            while (cur != null && cur != root && guard++ < 12)
            {
                p = cur.name + "/" + p;
                cur = cur.parent;
            }

            return p;
        }
    }
}
