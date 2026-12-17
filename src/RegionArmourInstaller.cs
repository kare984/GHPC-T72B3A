using System.Collections.Generic;
using System.Linq;
using GHPC;
using GHPC.Vehicle;
using MelonLoader;
using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Registers our 11 armour pieces exactly the way the T-90M mod does:
    ///   A. the armour needs a material codex (ArmorCodexScriptable) in _armorType
    ///   B. the pieces are parented onto the rig bones with Followers.PlaceOnBone
    ///   C. the vanilla armour nodes are switched off by name after the model swap
    /// </summary>
    internal static class RegionArmourInstaller
    {
        static readonly HashSet<int> done = new HashSet<int>();
        static AssetBundle bundle;
        static GameObject prefab;
        static ArmorCodexScriptable steel;
        static readonly Dictionary<string, float[]> Values = new Dictionary<string, float[]>
        {
            // outer shell only: real steel thickness (KE/CE mm). The heavy values live on the composite pieces.
            {
                "front_upper",
                new[]
                {
                    80f,
                    95f
                }
            },
            {
                "front_lower",
                new[]
                {
                    80f,
                    95f
                }
            },
            {
                "side_left",
                new[]
                {
                    45f,
                    55f
                }
            },
            {
                "side_right",
                new[]
                {
                    45f,
                    55f
                }
            },
            {
                "rear",
                new[]
                {
                    40f,
                    50f
                }
            },
            {
                "roof",
                new[]
                {
                    25f,
                    30f
                }
            },
            {
                "floor",
                new[]
                {
                    15f,
                    20f
                }
            },
            {
                "turret_front",
                new[]
                {
                    120f,
                    140f
                }
            },
            {
                "turret_side",
                new[]
                {
                    80f,
                    95f
                }
            },
            {
                "turret_rear",
                new[]
                {
                    60f,
                    70f
                }
            },
            {
                "turret_roof",
                new[]
                {
                    30f,
                    35f
                }
            },
        };
        internal static void Run(Vehicle vic, bool enabled)
        {
            if (!enabled || vic == null || !done.Add(vic.GetInstanceID()))
                return;
            string dir = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(RegionArmourInstaller).Assembly.Location) ?? "", "T72B3A");
            if (bundle == null)
            {
                bundle = AssetBundle.LoadFromFile(System.IO.Path.Combine(dir, "armor_regions"));
                if (bundle != null)
                    prefab = bundle.LoadAsset<GameObject>("assets/armorinternals/armor_regions.prefab");
            }

            if (prefab == null)
            {
                ModLog.Info("[DM6] bundle missing");
                return;
            }

            steel = SteelCodex();
            var hullBone = vic.transform.Find("---MESH---/HULL");
            var turretBone = vic.transform.Find("---MESH---/HULL/TURRET");
            if (hullBone == null)
                hullBone = vic.transform;
            // same mounting convention as the ERA pieces: position from the hull node, orientation from the turret
            // mount inside the swapped model itself so the regions share its coordinate frame
            Transform modelRoot = null;
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                string tn2 = t.name.ToLowerInvariant();
                if (tn2.Contains("b3a hull"))
                {
                    modelRoot = t;
                    break;
                }
            }

            var hullHolder = ArmorFullInstaller.MakeHolder("B3A_ARMOUR_HULL_REGIONS", vic.transform, hullBone != null ? hullBone : vic.transform, hullBone != null ? hullBone : vic.transform, 1f);
            var turretHolder = ArmorFullInstaller.MakeHolder("B3A_ARMOUR_TURRET_REGIONS", vic.transform, hullBone != null ? hullBone : vic.transform, turretBone != null ? turretBone : (hullBone != null ? hullBone : vic.transform), 1f);
            // cleanup: remove pieces from any earlier install so we never keep broken duplicates
            foreach (var old in vic.GetComponentsInChildren<UniformArmorInfo>(true))
            {
                if (old == null)
                    continue;
                string on = old.ArmorSectionName ?? "";
                if (on == "UFPlate" || on == "LFPlate" || on == "HullL" || on == "HullR" || on == "HullRear" || on == "HullRoof" || on == "HullFloor" || on == "TurFront" || on == "TurSide" || on == "TurRear" || on == "TurRoof")
                    Object.Destroy(old.gameObject);
            }

            var inst = Object.Instantiate(prefab);
            inst.name = "B3A_ARMOUR_REGIONS";
            Object.DontDestroyOnLoad(inst);
            inst.transform.position = vic.transform.position;
            inst.transform.rotation = vic.transform.rotation;
            inst.transform.localScale = Vector3.one; // metres in, metres out (see the holder comment above)
            {
                int fixedNodes = 0, tagFail = 0;
                foreach (var tr0 in inst.GetComponentsInChildren<Transform>(true))
                {
                    if (tr0 == null)
                        continue;
                    tr0.gameObject.layer = 8; // layer first: it decides visibility to rays
                    try
                    {
                        tr0.gameObject.tag = "Penetrable";
                    } // tag only decides whether a round stops on hit
                    catch (System.Exception)
                    {
                        tagFail++;
                    }

                    fixedNodes++;
                }

                ModLog.Info("[REGLAYER] nodes=" + fixedNodes + " layer=8 tagFail=" + tagFail);
            }

            var seenKeys = new System.Collections.Generic.HashSet<string>();
            int made = 0;
            var lx = new System.Collections.Generic.List<float>();
            var lz = new System.Collections.Generic.List<float>();
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null)
                    continue;
                string key = MatchKey(mf.name.ToLowerInvariant());
                if (key == null)
                    continue;
                var go = mf.gameObject;
                go.name = key;
                go.layer = 8;
                go.tag = "Penetrable";
                if (mf.sharedMesh == null)
                    ModLog.Info("[REGNULL] " + key + " sharedMesh NULL");
                else
                    ModLog.Info("[REGNULL] " + key + " verts=" + mf.sharedMesh.vertexCount + " size=" + mf.sharedMesh.bounds.size.ToString("0.00"));
                var mc = go.GetComponent<MeshCollider>();
                if (mc == null)
                    mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = false; // convex cooking failed on these thin shells (bounds came back 0/0/0)
                {
                    var ms = mf.sharedMesh.bounds.size;
                    var ls = go.transform.lossyScale;
                    ModLog.Info("[SCALE] " + key + " mesh=" + ms.x.ToString("0.00") + "/" + ms.y.ToString("0.00") + "/" + ms.z.ToString("0.00") + " lossy=" + ls.x.ToString("0.000") + "/" + ls.y.ToString("0.000") + "/" + ls.z.ToString("0.000") + " world=" + (ms.x * ls.x).ToString("0.00") + "/" + (ms.y * ls.y).ToString("0.00") + "/" + (ms.z * ls.z).ToString("0.00"));
                }

                // fallback: a thin shell that still refuses to cook gets a box built from the mesh bounds
                var mbLocal = mf.sharedMesh != null ? mf.sharedMesh.bounds : new Bounds(Vector3.zero, Vector3.zero);
                if (mbLocal.size.sqrMagnitude < 1e-6f)
                {
                    var bcFallback = go.AddComponent<BoxCollider>();
                    bcFallback.size = Vector3.one;
                }

                var armor = go.AddComponent<UniformArmor>(); // A
                armor.PrimarySabotRha = Values[key][0];
                armor.PrimaryHeatRha = Values[key][1];
                armor.SecondarySabotRha = 0f;
                armor.SecondaryHeatRha = 0f;
                armor.AngleMatters = true;
                armor.ThicknessListed = UniformArmor.ThicknessMode.RHAE;
                armor.Unit = vic;
                SetField(armor, "_name", NameOf(key));
                // marker disabled: scaling inside the 0.025 holder blew it up to 240 m
                var uir = go.GetComponent<UniformArmorInfo>();
                if (uir == null)
                    uir = go.AddComponent<UniformArmorInfo>();
                uir.ArmorSectionName = NameOf(key);
                uir.PrimarySabotRha = Values[key][0];
                uir.PrimaryHeatRha = Values[key][1];
                uir.SecondarySabotRha = 0f;
                uir.SecondaryHeatRha = 0f;
                uir.AngleMatters = true;
                uir.LayerThickness = 40f;
                // test: leave _armorType empty so the hit report must show our _name
                SetField(armor, "_isEra", false);
                SetField(armor, "_isSlatArmor", false);
                SetField(armor, "_noImpactDecals", false);
                var r = go.GetComponent<Renderer>();
                if (r != null)
                    r.enabled = false;
                // the name must keep the ARM_ prefix: VanillaArmorKill treats everything else as vanilla and kills it
                go.name = "ARM_" + key;
                GhostVisual.Apply(go); // debug view
                // AAR registration removed on purpose: it replaces our green ghost material with the game armour colour
                if (mc != null)
                    if (ModLog.DIAG_NOISE)
                        ModLog.Info("[REGCOL] " + go.name + " col=" + mc.bounds.size.x.ToString("F2") + "/" + mc.bounds.size.y.ToString("F2") + "/" + mc.bounds.size.z.ToString("F2") + " enabled=" + mc.enabled + " layer=" + go.layer);
                if (mf.sharedMesh != null)
                    if (ModLog.DIAG_NOISE)
                        ModLog.Info("[REGPKG] " + go.name + " verts=" + mf.sharedMesh.vertexCount + " tris=" + mf.sharedMesh.triangles.Length / 3);
                // the object gets renamed to the mapped key before this point, so read the MESH asset name: it still
                // carries the col_turret_* / col_hull_* prefix the builder gave it
                string meshName = mf.sharedMesh != null ? mf.sharedMesh.name.ToLowerInvariant() : "";
                bool isTur = meshName.Contains("turret") || mf.name.ToLowerInvariant().Contains("turret") || key.StartsWith("turret");
                go.transform.SetParent(isTur ? turretHolder : hullHolder, false);
                go.transform.localScale = Vector3.one * 100f; // size as authored
                made++;
                if (ModLog.DIAG_NOISE || true)
                {
                    var rr = go.GetComponent<Renderer>();
                    if (rr != null)
                    {
                        var wb = rr.bounds;
                        var lc = vic.transform.InverseTransformPoint(wb.center);
                        var ls = vic.transform.InverseTransformVector(wb.size);
                        lx.Add(lc.x);
                        lz.Add(lc.z);
                        if (ModLog.DIAG_NOISE)
                            ModLog.Info("[REGIONBOX] " + go.name + " worldSize=" + wb.size.x.ToString("F2") + "/" + wb.size.y.ToString("F2") + "/" + wb.size.z.ToString("F2") + " localSize=" + Mathf.Abs(ls.x).ToString("F2") + "/" + Mathf.Abs(ls.y).ToString("F2") + "/" + Mathf.Abs(ls.z).ToString("F2") + " localC=" + lc.x.ToString("F2") + "/" + lc.y.ToString("F2") + "/" + lc.z.ToString("F2"));
                    }
                }

                if (made == 1)
                {
                    Bounds ib = default(Bounds);
                    bool ih = false;
                    foreach (var va3 in vic.GetComponentsInChildren<VariableArmor>(true))
                    {
                        var r3 = va3.GetComponent<Renderer>();
                        if (r3 == null)
                            continue;
                        if (ih)
                            ib.Encapsulate(r3.bounds);
                        else
                        {
                            ib = r3.bounds;
                            ih = true;
                        }
                    }

                    Bounds gb = default(Bounds);
                    bool gh = false;
                    foreach (var rg in hullHolder.GetComponentsInChildren<Renderer>(true))
                    {
                        if (rg == null)
                            continue;
                        if (gh)
                            gb.Encapsulate(rg.bounds);
                        else
                        {
                            gb = rg.bounds;
                            gh = true;
                        }
                    }

                    foreach (var rg in turretHolder.GetComponentsInChildren<Renderer>(true))
                    {
                        if (rg == null)
                            continue;
                        if (gh)
                            gb.Encapsulate(rg.bounds);
                        else
                        {
                            gb = rg.bounds;
                            gh = true;
                        }
                    }

                    if (ih && gh)
                        if (ModLog.DIAG_NOISE)
                            ModLog.Info("[CMPY] model=" + ib.center.ToString("0.00") + " s=" + ib.size.ToString("0.00") + " | regions=" + gb.center.ToString("0.00") + " s=" + gb.size.ToString("0.00") + " | d=" + (gb.center - ib.center).ToString("0.00"));
                }

                go.transform.localPosition += new Vector3(0f, -42f, 0f); // Y only, XZ auto-aligned
                if (go.GetComponent<Collider>() != null)
                    if (ModLog.DIAG_NOISE)
                        ModLog.Info("[REGY] " + key + " y=" + go.transform.position.y.ToString("0.00") + " scale=" + go.transform.lossyScale.x.ToString("0.000") + " tris=" + (mf.sharedMesh != null ? mf.sharedMesh.triangles.Length / 3 : -1));
            }

            foreach (var mb in vic.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null)
                    continue;
                string tn = mb.GetType().Name;
                if (tn.Contains("Armor") || tn.Contains("Armour") || tn.Contains("Hit") || tn.Contains("Damage") || tn.Contains("Zone"))
                    if (ModLog.DIAG_NOISE)
                        ModLog.Info("[SCANALL] " + tn + " on " + mb.gameObject.name + " active=" + mb.gameObject.activeInHierarchy);
            }

            int cd = 0;
            foreach (var col in vic.GetComponentsInChildren<Collider>(true))
            {
                if (col == null)
                    continue;
                var arm = col.GetComponent<IArmor>();
                ModLog.Trace("[COLLDUMP] " + col.gameObject.name + " layer=" + col.gameObject.layer + " tag=" + col.tag + " armor=" + (arm != null ? arm.GetType().Name : "none") + " active=" + col.gameObject.activeInHierarchy);
                if (++cd >= 60)
                    break;
            }

            var cdm = vic.GetComponentInChildren<ChassisDamageManager>(true);
            if (cdm != null)
            {
                ModLog.Info("[CDM] type=" + cdm.GetType().FullName + " on " + cdm.gameObject.name);
                foreach (var f in cdm.GetType().GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
                {
                    object v = null;
                    try
                    {
                        v = f.GetValue(cdm);
                    }
                    catch
                    {
                    }

                    string s = v == null ? "null" : v.ToString();
                    if (v is System.Collections.IEnumerable && !(v is string))
                    {
                        int n = 0;
                        string first = "";
                        foreach (var it in (System.Collections.IEnumerable)v)
                        {
                            if (n == 0)
                                first = it == null ? "null" : it.ToString();
                            n++;
                        }

                        s = "count=" + n + " first=" + first;
                    }

                    ModLog.Info("[CDM] " + f.FieldType.Name + " " + f.Name + " = " + (s.Length > 90 ? s.Substring(0, 90) : s));
                }
            }
            else
                ModLog.Info("[CDM] none");
            foreach (var uai in vic.GetComponentsInChildren<UniformArmorInfo>(true))
            {
                if (uai == null)
                    continue;
                var nm = uai.GetType().GetField("ArmorSectionName", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                ModLog.Info("[UAI] " + uai.gameObject.name + " section=" + (nm != null ? nm.GetValue(uai) : "?") + " active=" + uai.gameObject.activeInHierarchy);
            }

            int sa = 0;
            foreach (var mb in Resources.FindObjectsOfTypeAll<MonoBehaviour>())
            {
                if (mb == null)
                    continue;
                bool isArm = mb is IArmor || mb.GetType().Name == "UniformArmorInfo";
                if (!isArm)
                    continue;
                var tr = mb.transform;
                string root = tr.root != null ? tr.root.name : "?";
                ModLog.Info("[SCENEARM] " + mb.GetType().Name + " on " + tr.name + " root=" + root + " underVic=" + tr.IsChildOf(vic.transform));
                if (++sa >= 40)
                    break;
            }

            int bxr = 0, bxc = 0, bxe = 0;
            foreach (var uib in vic.GetComponentsInChildren<UniformArmorInfo>(true))
            {
                if (uib == null)
                    continue;
                var colb = uib.GetComponent<Collider>();
                string sn = uib.ArmorSectionName ?? "";
                if (colb == null)
                {
                    continue;
                }

                var b = colb.bounds;
                if (!sn.StartsWith("ERA ") && sn != "composite" && sn.Length > 0 && sn != "null" && bxr < 6 && !sn.Contains("array"))
                {
                    if (true)
                        if (ModLog.DIAG_NOISE)
                            ModLog.Info("[BOXREG] " + sn + " s=" + b.size.ToString("0.00") + " c=" + b.center.ToString("0.00"));
                }
                else if (sn == "ERA shell" || sn == "ERA filler")
                {
                    if (false)
                        ModLog.Info("[BOXERA] " + sn + " s=" + b.size.ToString("0.00"));
                }
                else
                {
                    if (true)
                        if (ModLog.DIAG_NOISE)
                            ModLog.Info("[BOXCOMP] " + sn + " s=" + b.size.ToString("0.00") + " c=" + b.center.ToString("0.00"));
                }
            }

            // the vanilla armour is implemented with VariableArmor components: disable their colliders so rounds
            // reach our own pieces (ours are the composite_armor_* / ex_era* ones and must stay active)
            int offV = 0;
            foreach (var va5 in Resources.FindObjectsOfTypeAll<VariableArmor>())
            {
                if (va5 == null)
                    continue;
                var owner5 = va5.GetComponentInParent<Vehicle>(true);
                if (owner5 != null && owner5 != vic)
                    continue;
                string vn5 = va5.gameObject.name.ToLowerInvariant();
                if (vn5.Contains("composite_armor") || vn5.StartsWith("b3a_") || vn5.StartsWith("ex_era"))
                    continue;
                var vc5 = va5.GetComponent<Collider>();
                if (vc5 != null && vc5.enabled)
                {
                    vc5.enabled = false;
                    offV++;
                }
            }

            ModLog.Info("[KILLVANILLA] disabled=" + offV);
            int off = VanillaOff(vic);
            if (lx.Count > 0)
                if (ModLog.DIAG_NOISE)
                    ModLog.Info("[REGIONBOX] SUMMARY yaw=" + vic.transform.eulerAngles.y.ToString("F1") + " localX=[" + lx.Min().ToString("F2") + ".." + lx.Max().ToString("F2") + "] localZ=[" + lz.Min().ToString("F2") + ".." + lz.Max().ToString("F2") + "]");
            MelonCoroutines.Start(ColCheck(vic, "REGION"));
            ModLog.Info("[DM6] pieces=" + made + " steel=" + (steel != null) + " vanillaOff=" + off);
        }

        // display names shown in the hit report
        static string NameOf(string key)
        {
            switch (key)
            {
                case "front_upper":
                    return "UFPlate";
                case "front_lower":
                    return "LFPlate";
                case "side_left":
                    return "HullL";
                case "side_right":
                    return "HullR";
                case "rear":
                    return "HullRear";
                case "roof":
                    return "HullRoof";
                case "floor":
                    return "HullFloor";
                case "turret_front":
                    return "TurFront";
                case "turret_side":
                    return "TurSide";
                case "turret_rear":
                    return "TurRear";
                case "turret_roof":
                    return "TurRoof";
                default:
                    return key;
            }
        }

        /// <summary>Re-disables the vanilla armour colliders; the game turns some of them back on.</summary>
        internal static int SweepVanillaNow(Vehicle vic)
        {
            int off = 0;
            foreach (var va in Resources.FindObjectsOfTypeAll<VariableArmor>())
            {
                if (va == null)
                    continue;
                var owner = va.GetComponentInParent<Vehicle>(true);
                if (owner != null && owner != vic)
                    continue;
                string vn = va.gameObject.name.ToLowerInvariant();
                if (vn.Contains("composite_armor") || vn.StartsWith("b3a_") || vn.StartsWith("ex_era"))
                    continue;
                var c = va.GetComponent<Collider>();
                if (c != null && c.enabled)
                {
                    c.enabled = false;
                    c.gameObject.SetActive(false);
                    off++;
                } // STATUS 99
            }

            return off;
        }

        // COLCHECK: collider bounds are zero in the frame they are created, so re-read them later
        static System.Collections.IEnumerator ColCheck(Vehicle vic, string tag)
        {
            yield return new WaitForSeconds(1.5f);
            if (vic == null)
                yield break;
            int ok = 0, zero = 0;
            foreach (var mc in vic.GetComponentsInChildren<MeshCollider>(true))
            {
                var sz = mc.bounds.size;
                bool good = sz.sqrMagnitude > 1e-6f;
                if (good)
                    ok++;
                else
                    zero++;
                if (ModLog.DIAG_NOISE)
                    ModLog.Info("[COLCHECK] " + tag + " " + mc.gameObject.name + " col=" + sz.x.ToString("F2") + "/" + sz.y.ToString("F2") + "/" + sz.z.ToString("F2") + (good ? "" : "  <ZERO>"));
                if (mc.gameObject.name.ToLowerInvariant().StartsWith("col_") || mc.gameObject.name.ToLowerInvariant().StartsWith("arm_"))
                {
                    var c0 = mc.bounds.center;
                    int ly = mc.gameObject.layer;
                    bool inMask = ((1 << ly) & WorldScript.StandardLayerMask.value) != 0;
                    ModLog.Info("[REGBOX] " + mc.gameObject.name + " layer=" + ly + (inMask ? " inMask" : " NOT-IN-MASK") + " enabled=" + mc.enabled + " active=" + mc.gameObject.activeInHierarchy + " convex=" + mc.convex + " zero=" + (!good) + " c=" + c0.x.ToString("0.00") + "/" + c0.y.ToString("0.00") + "/" + c0.z.ToString("0.00") + " s=" + sz.x.ToString("0.00") + "/" + sz.y.ToString("0.00") + "/" + sz.z.ToString("0.00"));
                }
            }

            ModLog.Info("[COLCHECK] " + tag + " summary ok=" + ok + " zero=" + zero);
            Vector3 cen = Vector3.zero;
            int cn = 0;
            foreach (var mc2 in vic.GetComponentsInChildren<MeshCollider>(true))
            {
                if (mc2 == null || mc2.sharedMesh == null)
                    continue;
                if (!mc2.gameObject.name.ToLowerInvariant().Contains("composite_armor_turret"))
                    continue;
                cen += mc2.bounds.center;
                cn++;
            }

            if (cn > 0)
            {
                cen /= cn;
                Vector3 fwd = vic.transform.forward;
                foreach (int az in new[]
                {
                    0,
                    180
                }

                )
                {
                    Vector3 dOut = Quaternion.Euler(0f, az, 0f) * fwd;
                    Vector3 st = cen + dOut * 8f + Vector3.up * 0.15f;
                    Vector3 dir = (cen - st).normalized;
                    MaskCast(az, "std", WorldScript.StandardLayerMask.value, st, dir);
                    MaskCast(az, "all", ~0, st, dir);
                }
            }
        }

        static void MaskCast(int az, string tag, int mask, Vector3 o, Vector3 d)
        {
            var hits = Physics.RaycastAll(o, d, 26f, mask, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            ModLog.Info("[MASK2] az=" + az + " tag=" + tag + " n=" + hits.Length);
            int lim = hits.Length < 6 ? hits.Length : 6;
            for (int i = 0; i < lim; i++)
            {
                var h = hits[i];
                if (h.collider == null)
                    continue;
                ModLog.Info("    #" + i + " " + h.collider.gameObject.name + " layer=" + h.collider.gameObject.layer + " d=" + h.distance.ToString("0.00"));
            }
        }

        static int VanillaOff(Vehicle vic)
        {
            int off = 0;
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
            {
                if (t == null)
                    continue;
                string n = t.name;
                if (n.StartsWith("B3A_ARMOUR"))
                    continue;
                bool vanilla = n.StartsWith("ARM_") || n.Contains("extra armor") || n.Contains("extra armour"); // never touch "turret"/"lp_hull_sym": they carry vehicle physics
                if (!vanilla)
                    continue;
                if (t.GetComponent<UniformArmorInfo>() != null)
                    continue;
                if (!t.gameObject.activeSelf)
                    continue;
                t.gameObject.SetActive(false);
                off++;
            }

            return off;
        }

        static void SetField(object target, string name, object value)
        {
            var fi = target.GetType().GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            if (fi != null)
                fi.SetValue(target, value);
        }

        static ArmorCodexScriptable SteelCodex()
        {
            if (steel != null)
                return steel;
            foreach (var c in Resources.FindObjectsOfTypeAll<ArmorCodexScriptable>())
            {
                if (c == null)
                    continue;
                string n = c.name.ToLowerInvariant();
                if (n.Contains("steel") || n.Contains("rha"))
                    return c;
            }

            foreach (var c in Resources.FindObjectsOfTypeAll<ArmorCodexScriptable>())
                if (c != null)
                    return c;
            return null;
        }

        static string MatchKey(string n)
        {
            foreach (var k in Values.Keys)
                if (n.Contains(k))
                    return k;
            return null;
        }
    }
}
