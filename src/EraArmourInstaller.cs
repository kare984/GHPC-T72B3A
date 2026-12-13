using System.Collections.Generic;
using GHPC;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Compatibility entry point for the new 37-module ERA kit.
    /// The old 52-mesh installer is retained below as reference and is never called.</summary>
    internal static class EraArmourInstaller
    {
        const float KeRha = 18f, CeRha = 18f;
        static readonly HashSet<int> done = new HashSet<int>();
        static AssetBundle bundle;
        internal static void Run(Vehicle vic, bool enabled)
        {
            FineEraInstaller.Run(vic, enabled);
        }

        static void RunLegacy(Vehicle vic, bool enabled)
        {
            if (!enabled || vic == null || !done.Add(vic.GetInstanceID()))
                return;
            string dir = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(EraArmourInstaller).Assembly.Location) ?? "", "T72B3A");
            if (bundle == null)
                bundle = AssetBundle.LoadFromFile(System.IO.Path.Combine(dir, "armor_era"));
            if (bundle == null)
            {
                ModLog.Info("[ERA] bundle armor_era missing");
                return;
            }

            var prefabs = new List<GameObject>();
            foreach (var n in bundle.GetAllAssetNames())
            {
                if (!n.ToLowerInvariant().EndsWith(".prefab"))
                    continue;
                var go = bundle.LoadAsset<GameObject>(n);
                if (go != null)
                    prefabs.Add(go);
            }

            if (prefabs.Count == 0)
            {
                ModLog.Info("[ERA] no prefab in armor_era");
                return;
            }

            {
                int seen = 0;
                foreach (var t in vic.GetComponentsInChildren<Transform>(true))
                {
                    if (t == null)
                        continue;
                    string nn = t.gameObject.name.ToLowerInvariant();
                    if (!nn.Contains("era"))
                        continue;
                    var rr = t.GetComponent<Renderer>();
                    if (rr == null)
                        continue;
                    ModLog.Info("[ERAX] " + t.gameObject.name + " layer=" + t.gameObject.layer + "(" + LayerMask.LayerToName(t.gameObject.layer) + ")" + " active=" + t.gameObject.activeInHierarchy + " rend=" + (rr != null ? rr.enabled.ToString() : "none") + " mat=" + (rr != null && rr.sharedMaterial != null ? rr.sharedMaterial.name : "none") + " comps=" + t.GetComponents<Component>().Length);
                    seen++;
                    if (seen >= 12)
                        break;
                }

                if (seen == 0)
                    ModLog.Info("[ERAX] no native xray twin found (they may be closed by the stock-armour pass)");
            }

            {
                int shown = 0;
                foreach (var r in vic.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null)
                        continue;
                    string rn = r.gameObject.name.ToLowerInvariant();
                    if (!rn.Contains("xray"))
                        continue;
                    if (rn.Contains("ex_era") || rn.Contains("ex_armor"))
                        continue; // skip our own pieces
                    ModLog.Info("[NATIVEX] " + r.gameObject.name + " layer=" + r.gameObject.layer + " rend=" + r.enabled + " aar=" + (r.GetComponent<GHPC.AarVisual>() != null) + " path=" + r.transform.parent.name);
                    if (++shown >= 8)
                        break;
                }

                ModLog.Info("[NATIVEX] shown=" + shown);
            }

            var spin = TurretPivot.Find(vic);
            if (spin == null)
                spin = vic.transform;
            var holderGo = new GameObject("B3A_ARMOUR_ERA");
            var holder = holderGo.transform;
            holder.SetParent(spin, false);
            holder.position = vic.transform.position;
            ModLog.Info("[ERAPOS] vicWorld=" + vic.transform.position.ToString("F2") + " turretNodeWorld=" + spin.position.ToString("F2") + " holderWorld=" + holder.position.ToString("F2") + " holderLocal=" + holder.localPosition.ToString("F2"));
            holder.localRotation = Quaternion.Euler(0f, 90f, 0f);
            float ps = Mathf.Max(Mathf.Abs(spin.lossyScale.x), 1e-6f);
            // B3A 495: the holder is now a child of the turret ring, so inheritance already rotates it.
            // Keeping EraTurretFollow as well would apply the rotation twice; log the fact instead.
            if (spin != null && spin.IsChildOf(vic.transform))
                ModLog.Info("[ERAPARENT] holder parent=" + spin.name + " (turret ring) - inheritance only, no EraTurretFollow");
            else
                ModLog.Info("[ERAPARENT] holder parent=" + holder.parent.name + " - turret node not under the vehicle");
            holder.localScale = Vector3.one * 0.40f;
            ModLog.Info("[SCALEFIX] holder.localScale=" + holder.localScale.x.ToString("F5") + " spinLossy=" + Mathf.Abs(spin.lossyScale.x).ToString("F4") + " vicLossy=" + Mathf.Abs(vic.transform.lossyScale.x).ToString("F4") + " holderWorldScale=" + holder.lossyScale.x.ToString("F5"));
            // Precondition check: the bricks can only follow this scale if they are children of this holder.
            ModLog.Info("[SCALECHK] holderChildren(before spawn)=" + holder.childCount);
            var hullHolderGo = new GameObject("B3A_ARMOUR_ERA_HULL");
            var hullHolder = hullHolderGo.transform;
            hullHolder.SetParent(vic.transform, false);
            hullHolder.localPosition = Vector3.zero;
            hullHolder.localRotation = Quaternion.identity;
            hullHolder.localScale = Vector3.one * 0.40f; // same 1.0268 correction as the turret holder (same import path; hull ratio not measured separately yet)
            {
                var hrb = hullHolderGo.AddComponent<Rigidbody>();
                hrb.isKinematic = true;
                hrb.useGravity = false;
            }

            var rb = holderGo.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            int shell = 0, fill = 0;
            float eraMinUp = float.MaxValue, eraMaxUp = float.MinValue;
            int eraCount = 0;
            var eraSlots = new System.Collections.Generic.List<string>();
            var eraSolid = new System.Collections.Generic.List<Transform>();
            foreach (var pf in prefabs)
            {
                var inst = Object.Instantiate(pf, holder, false);
                foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf == null || mf.sharedMesh == null)
                        continue;
                    var go = mf.gameObject;
                    XrayAuditRegistry.Register(vic, go, "era");
                    string nm0 = go.name.ToLowerInvariant();
                    var targetHolder = nm0.Contains("turret") ? holder : hullHolder; // hull bricks must not follow the turret
                    {
                        Vector3 lp0 = go.transform.localPosition;
                        if (lp0.sqrMagnitude > 1e-6f)
                        {
                            go.transform.localPosition = Vector3.zero;
                            ModLog.Info("[ERAZERO] " + go.name + " localPos " + lp0.ToString("F2") + " -> 0 (any nonzero brick offset is spurious: geometry is in model space)");
                        }
                    }

                    {
                        go.transform.localScale = Vector3.one * (2.5029f / Mathf.Max(Mathf.Abs(inst.transform.lossyScale.x), 1e-6f));
                        ModLog.Info("[ERASCALE] " + go.name + " localScale=" + go.transform.localScale.x.ToString("F4") + " worldScale=" + go.transform.lossyScale.x.ToString("F4") + " (target 2.5029 = 2.57/1.0268)");
                        var mw = mf.transform.localToWorldMatrix;
                        var verts = mf.sharedMesh.vertices;
                        float vminY = float.MaxValue, vmaxY = float.MinValue;
                        float vminX = float.MaxValue, vmaxX = float.MinValue;
                        float vminZ = float.MaxValue, vmaxZ = float.MinValue;
                        for (int vi = 0; vi < verts.Length; vi++)
                        {
                            Vector3 vw = mw.MultiplyPoint3x4(verts[vi]);
                            if (vw.x < vminX)
                                vminX = vw.x;
                            if (vw.x > vmaxX)
                                vmaxX = vw.x;
                            if (vw.y < vminY)
                                vminY = vw.y;
                            if (vw.y > vmaxY)
                                vmaxY = vw.y;
                            if (vw.z < vminZ)
                                vminZ = vw.z;
                            if (vw.z > vmaxZ)
                                vmaxZ = vw.z;
                        }

                        Vector3 cw = new Vector3((vminX + vmaxX) * 0.5f, (vminY + vmaxY) * 0.5f, (vminZ + vmaxZ) * 0.5f);
                        float up = cw.y;
                        if (up < eraMinUp)
                            eraMinUp = up;
                        if (up > eraMaxUp)
                            eraMaxUp = up;
                        string slot = go.name.ToLowerInvariant();
                        int cut = slot.IndexOf("_xray");
                        if (cut > 0)
                            slot = slot.Substring(0, cut);
                        cut = slot.IndexOf("_low");
                        if (cut > 0)
                            slot = slot.Substring(0, cut);
                        cut = slot.IndexOf("_up");
                        if (cut > 0)
                            slot = slot.Substring(0, cut);
                        if (!eraSlots.Contains(slot))
                            eraSlots.Add(slot);
                        ModLog.Info("[ERASLOT] " + go.name + " up=" + cw.y.ToString("F3") + " local=" + go.transform.localPosition.ToString("F2") + " parent=" + targetHolder.name + " isOurs=" + (go.transform.IsChildOf(holder) || go.transform.IsChildOf(hullHolder)) + " root=" + go.transform.root.name + " holderId=" + targetHolder.GetInstanceID());
                        {
                            float meshCY = 0f;
                            for (int vi2 = 0; vi2 < verts.Length; vi2++)
                                meshCY += verts[vi2].y;
                            if (verts.Length > 0)
                                meshCY /= verts.Length;
                            Vector3 ls = go.transform.lossyScale;
                            ModLog.Info("[ERAPARENT-P] name=" + go.name + " tY=" + go.transform.position.y.ToString("F3") + " parentLossyScale=(" + ls.x.ToString("F3") + "," + ls.y.ToString("F3") + "," + ls.z.ToString("F3") + ")" + " meshCY=" + meshCY.ToString("F3") + " worldCY=" + cw.y.ToString("F3"));
                        }

                        // B3A 498: a fill piece must hold its pose in the TURRET RING frame. Log it there, not in world
                        // space, so a numeric difference is visible instead of having to eyeball a video frame.
                        Vector3 ringLocal = spin.InverseTransformPoint(cw);
                        ModLog.Info("[TURFILL] " + slot + " ringLocal=" + ringLocal.x.ToString("F3") + "," + ringLocal.y.ToString("F3") + "," + ringLocal.z.ToString("F3") + " slot=" + slot);
                        ModLog.Info("[ERABOX] " + go.name + " c=(" + cw.x.ToString("F2") + "," + cw.y.ToString("F2") + "," + cw.z.ToString("F2") + ") s=(" + (vmaxX - vminX).ToString("F2") + "," + (vmaxY - vminY).ToString("F2") + "," + (vmaxZ - vminZ).ToString("F2") + ") worldScale=" + go.transform.lossyScale.x.ToString("F4"));
                        eraCount++;
                    }

                    string n = go.name.ToLowerInvariant();
                    bool solid = !(n.Contains("fill") || n.Contains("xray"));
                    if (solid)
                        eraSolid.Add(go.transform);
                    var r = go.GetComponent<Renderer>();
                    if (r != null)
                    {
                        r.enabled = true;
                        ModLog.Info("[ERAPROBE] " + go.name + " layer=" + go.layer + " rend=" + r.enabled);
                    }

                    if (!solid)
                    {
                        bool always = false;
                        try
                        {
                            string mp = System.IO.Path.Combine(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(EraArmourInstaller).Assembly.Location) ?? "", "T72B3A"), "filler_mode.txt");
                            if (System.IO.File.Exists(mp))
                                always = System.IO.File.ReadAllText(mp).ToLowerInvariant().Contains("always");
                        }
                        catch
                        {
                        }

                        if (always)
                        {
                            go.layer = 8;
                            if (r != null)
                                r.enabled = true;
                            ModLog.Info("[ERAF] " + go.name + " mode=always layer=8");
                        }
                        else
                        {
                            go.layer = 15; // display layer for the xray twins
                            if (r != null)
                                r.enabled = true;
                            var av = go.GetComponent<GHPC.AarVisual>();
                            if (av == null)
                                av = go.AddComponent<GHPC.AarVisual>();
                            av.RenderMode = GHPC.AarVisual.AarVisualRenderMode.Always;
                            av.HideUntilAar = false; // gating is done by AarXrayGate (exact both ways)
                            if (go.GetComponent<AarXrayGate>() == null)
                                go.AddComponent<AarXrayGate>();
                            av.SwitchMaterials = false;
                            AarRegistration.Attach(go);
                            ModLog.Info("[ERAF] " + go.name + " mode=xray layer=15");
                        }

                        fill++;
                    }

                    if (solid)
                    {
                        var mc = go.GetComponent<MeshCollider>();
                        if (mc == null)
                            mc = go.AddComponent<MeshCollider>();
                        mc.sharedMesh = mf.sharedMesh;
                        mc.convex = false;
                        mc.isTrigger = false;
                        var ua = go.GetComponent<UniformArmor>();
                        if (ua == null)
                            ua = go.AddComponent<UniformArmor>();
                        ua.PrimarySabotRha = KeRha;
                        ua.PrimaryHeatRha = CeRha;
                        ua.SecondarySabotRha = 0f;
                        ua.SecondaryHeatRha = 0f;
                        ua.AngleMatters = true;
                        if (go.GetComponent<B3AArmourMarker>() == null)
                            go.AddComponent<B3AArmourMarker>();
                        go.layer = 8;
                        go.tag = "Penetrable";
                        shell++;
                    }
                    else
                        fill++;
                }
            }

            if (eraCount > 0)
            {
                Vector3 hp = holder.localPosition;
                if (Mathf.Abs(hp.x) > 100f || Mathf.Abs(hp.y) > 100f || Mathf.Abs(hp.z) > 100f)
                    ModLog.Info("[UNIT?] holder.localPosition=(" + hp.x.ToString("F2") + "," + hp.y.ToString("F2") + "," + hp.z.ToString("F2") + ") exceeds 100 - source units where metres were expected?");
                ModLog.Info("[WRITE] holder local=(" + hp.x.ToString("F2") + "," + hp.y.ToString("F2") + "," + hp.z.ToString("F2") + ") u  => x0.025 = (" + (hp.x * 0.025f).ToString("F3") + "," + (hp.y * 0.025f).ToString("F3") + "," + (hp.z * 0.025f).ToString("F3") + ") m");
            }

            {
                float hullMinY = eraMinUp - vic.transform.position.y;
                float hullMaxY = eraMaxUp - vic.transform.position.y;
                ModLog.Info("[ERAPARENT] slots=" + eraSlots.Count + " rows=" + eraCount + " worldY=" + eraMinUp.ToString("F2") + ".." + eraMaxUp.ToString("F2") + " hullY=" + hullMinY.ToString("F2") + ".." + hullMaxY.ToString("F2") + " n=" + eraCount + " hullRootY=" + vic.transform.position.y.ToString("F2") + " holderY=" + holder.position.y.ToString("F2") + " hull=0  parent=" + holder.parent.name + "  rule: slots 17, hullY = csv up 1.65..2.19, span 0.54 (BLENDER 467)");
            }

            {
                var probe = holderGo.AddComponent<EraFillProbe>();
                probe.ring = spin;
                probe.pieces.AddRange(eraSolid);
                // B3A 502: the fill holds its ring pose, so log ring yaw against the VISIBLE swap turret yaw.
                // Read-only: the only thing that can still explain the lag is ring != visible turret.
                var tp = holderGo.AddComponent<TuryawProbe>();
                tp.ring = spin;
                Transform vis = null;
                foreach (var tt in vic.GetComponentsInChildren<Transform>(true))
                {
                    string tn = tt.name.ToLowerInvariant();
                    if (tn.Contains("b3a") && tn.Contains("turret") && tn.Contains("swap"))
                    {
                        vis = tt;
                        break;
                    }
                }

                tp.visual = vis;
                ModLog.Info("[TURYAW] probe attached ring=" + spin.name + " visual=" + (vis == null ? "NOT FOUND" : vis.name));
                ModLog.Info("[TURFILL] periodic probe attached pieces=" + eraSolid.Count + " ring=" + spin.name);
            }

            if (shell > 0)
                GroupRegister.Run(vic.gameObject);
            ModLog.Info("[ERA6] shellPieces=" + shell + " fillerPieces=" + fill + " prefabs=" + prefabs.Count + " inGroup=" + GroupRegister.CountInGroup(vic.gameObject));
        }

        /// <summary>UNITY 502: never hardcode the layer id - ask the game for the "Xray Only" slot.</summary>
        static int XrayLayer()
        {
            int n = LayerMask.NameToLayer("Xray Only");
            if (n < 0)
                n = 21; // fallback only if the name is absent
            return n;
        }

        static Material stockMat;
        static Material StockEraMaterial(Vehicle vic)
        {
            if (stockMat != null)
                return stockMat;
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                if (!t.gameObject.name.ToLowerInvariant().Contains("era"))
                    continue;
                var rr = t.GetComponent<Renderer>();
                if (rr == null || rr.sharedMaterial == null)
                    continue;
                if (t.gameObject.name.ToLowerInvariant().Contains("xray"))
                    continue;
                stockMat = rr.sharedMaterial;
                break;
            }

            return stockMat;
        }
    }
}
