using System.IO;
using GHPC;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Loads the three skin patches cut from the model surface: lower front, floor and turret roof.
    /// Hull pieces ride on the hull, the roof rides on the turret. The 0.025 / 100 chain and the 90 degree yaw
    /// match the composite array, which comes from the same authoring.</summary>
    internal static class SkinPatchArmour
    {
        const float SKIN_KE = 5f;
        static bool SKIN_IS_SHELL = true;
        const float SKIN_CE = 5f;
        static AssetBundle cachedBundle;
        static readonly Color DebugColor = new Color(0.82f, 0.82f, 0.82f);
        static bool debtLogged;
        static Mesh lowerFrontSurface;
        // The visual cut contains disconnected details and inward folds. Use one
        // open sheet for queries, leaving the detailed mesh and AAR renderer intact.
        // Each row follows the shipped skin in model space, between the seams with
        // the floor and upper skin. Convert back to the original FBX axes and scale.
        private static Mesh LowerFrontSurface()
        {
            if (lowerFrontSurface != null)
                return lowerFrontSurface;
            Vector3 Point(float x, float y, float z) => new Vector3(-z, -x, y) / 2.5f;
            // Lateral breakpoints of the adjoining skins. The lower edge is
            // asymmetric. Interpolate each edge separately across the strip.
            var columnsData = new (float x, float bottom, float top, float depth)[]
            {
                (-1.140f, .59361f, .81971f, 2.7923f),
                (-1.045f, .59361f, .81971f, 2.7943f),
                (-1.025f, .59310f, .81971f, 2.7986f),
                (-1.008f, .59210f, .81971f, 2.8079f),
                (-1.005f, .59603f, .81971f, 2.8090f),
                (-.954f, .59603f, .81971f, 2.8410f),
                (-.951f, .59603f, .81651f, 2.8449f),
                (-.915f, .59603f, .81650f, 2.8449f),
                (-.898f, .59603f, .81695f, 2.8449f),
                (-.889f, .59603f, .81870f, 2.8449f),
                (-.887f, .59603f, .81566f, 2.8449f),
                (.886f, .59603f, .81566f, 2.8449f),
                (.888f, .59603f, .81870f, 2.8449f),
                (.898f, .59603f, .81695f, 2.8449f),
                (.915f, .59603f, .81650f, 2.8449f),
                (.947f, .59603f, .81651f, 2.8449f),
                (.950f, .59603f, .81971f, 2.8449f),
                (1.005f, .59603f, .81971f, 2.7500f),
                (1.030f, .59394f, .81971f, 2.7513f),
                (1.140f, .59361f, .81971f, 2.7481f)
            };
            int columns = columnsData.Length;
            var vertices = new Vector3[4 * columns];
            for (int i = 0; i < columns; i++)
            {
                var p = columnsData[i];
                float x = i == 0 ? -1.176f : i == columns - 1 ? 1.176f : p.x;
                vertices[i] = Point(p.x, p.bottom, p.depth);
                vertices[columns + i] = Point(x, .687f, 3.0016f);
                vertices[2 * columns + i] = Point(x, .7702f, 3.1480f);
                vertices[3 * columns + i] = Point(x, p.top, 3.21034f + (p.top - .81566f) * 1.375f);
            }

            var triangles = new int[(vertices.Length / columns - 1) * (columns - 1) * 6];
            int next = 0;
            for (int i = 0; i < vertices.Length - columns; i++)
            {
                if (i % columns == columns - 1)
                    continue;
                triangles[next++] = i;
                triangles[next++] = i + 1;
                triangles[next++] = i + columns;
                triangles[next++] = i + columns;
                triangles[next++] = i + 1;
                triangles[next++] = i + columns + 1;
            }

            lowerFrontSurface = new Mesh
            {
                name = "B3A lower front collision",
                vertices = vertices,
                triangles = triangles
            };
            lowerFrontSurface.RecalculateBounds();
            return lowerFrontSurface;
        }

        internal static void Run(Vehicle vic)
        {
            if (vic == null || vic.GetComponent<SkinPatchInstalled>() != null)
                return;
            {
                var t0 = vic.transform;
                ModLog.Info("[FRAME] pos=" + t0.position.x.ToString("0.00") + "/" + t0.position.y.ToString("0.00") + "/" + t0.position.z.ToString("0.00") + " yaw=" + t0.rotation.eulerAngles.y.ToString("0.0") + " scale=" + t0.lossyScale.x.ToString("0.000") + "/" + t0.lossyScale.y.ToString("0.000") + "/" + t0.lossyScale.z.ToString("0.000") + " root=" + t0.root.name);
            }

            string dir = Path.Combine(Path.GetDirectoryName(typeof(SkinPatchArmour).Assembly.Location), "T72B3A");
            string path = Path.Combine(dir, "armor_skins");
            if (!File.Exists(path))
            {
                ModLog.Info("[SKIN] bundle missing");
                return;
            }

            var bundle = cachedBundle;
            if (bundle == null)
                cachedBundle = bundle = AssetBundle.LoadFromFile(path);
            if (bundle == null)
            {
                ModLog.Info("[SKIN] load failed");
                return;
            }

            var roots = new System.Collections.Generic.List<GameObject>();
            foreach (var an in bundle.GetAllAssetNames())
            {
                if (!an.EndsWith(".prefab"))
                    continue;
                var pf = bundle.LoadAsset<GameObject>(an);
                if (pf == null)
                    continue;
                roots.Add(pf);
                ModLog.Info("[SKIN] prefab in bundle: " + an);
            }

            if (roots.Count == 0)
            {
                ModLog.Info("[SKIN] prefab missing");
                return;
            }

            var installed = vic.gameObject.AddComponent<SkinPatchInstalled>();
            Transform turretNode = null, hullNode = null;
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (turretNode == null && n.Contains("b3a turret") && n.Contains("swap"))
                    turretNode = t;
                if (hullNode == null && n.Contains("b3a hull") && n.Contains("swap"))
                    hullNode = t;
            }

            // A holder parented to the moving model needs no second transform writer.
            bool bindPivot = turretNode != null && hullNode != null;
            Transform hullHolder = MakeHolder("B3A_ARMOR_SKIN_HULL", vic, hullNode, hullNode);
            Transform turretHolder = MakeHolder("B3A_ARMOR_SKIN_TURRET", vic, hullNode, turretNode != null ? turretNode : hullNode, !bindPivot);
            if (bindPivot)
            {
                turretHolder.SetParent(turretNode, false);
                turretHolder.localPosition = Vector3.zero;
                turretHolder.localRotation = Quaternion.Euler(0f, 90f, 0f);
                turretHolder.localScale = Vector3.one;
            }

            const float SkinFwdOffsetM = 0.65f;
            // ArmorFollower.metricOffset, which is applied every frame - so the dead code is gone.
            // (the metric offset is applied inside ArmorFollower.LateUpdate)
            var container = new GameObject("B3A_SKIN_SRC");
            container.transform.SetParent(vic.transform, false);
            foreach (var pf in roots)
            {
                var one = Object.Instantiate(pf, container.transform, false);
                ModLog.Info("[SKIN] instantiated " + pf.name + " pieces=" + one.GetComponentsInChildren<MeshFilter>(true).Length);
            }

            var inst = container;
            // No extra reparent here: the composite path (ArmorFullInstaller) instantiates the prefab, reparents each
            // piece onto its holder and nothing else. Every deviation from that has cost a build today.
            // The FBX root carries the UpAxis rotation. Our pieces are re-parented straight onto the holders, which
            // would drop that rotation and leave them lying on their side, so copy it onto both holders first.
            // (no holder rotation: we are binding straight to the model nodes)
            // (no holder rotation: we are binding straight to the model nodes)
            ModLog.Info("[SKIN] rootPos=" + inst.transform.localPosition.ToString("F3") + " rootRot=" + inst.transform.localRotation.eulerAngles.ToString("F1") + " rootScale=" + inst.transform.localScale.x.ToString("F3"));
            {
                Vector3 cp = vic.transform.position;
                ModLog.Info("[CARTX] vicPos=" + cp.x.ToString("0.000") + "/" + cp.y.ToString("0.000") + "/" + cp.z.ToString("0.000") + " yaw=" + vic.transform.eulerAngles.y.ToString("0.00") + " lossy=" + vic.transform.lossyScale.x.ToString("0.000") + " (at skin install)");
            }

            int toHull = 0, toTurret = 0;
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null)
                    continue;
                var go = mf.gameObject;
                {
                    var sr = go.GetComponent<Renderer>();
                    if (sr != null)
                    {
                        var src = StockSkinMaterial(vic);
                        if (src != null)
                        {
                            sr.sharedMaterial = src;
                            ModLog.Info("[SKINMAT] " + go.name + " mat=" + src.name);
                        }
                        else
                            ModLog.Info("[SKINMAT] " + go.name + " kept=" + (sr.sharedMaterial != null ? sr.sharedMaterial.name : "-") + " (no stock material found)");
                    }
                }

                string n = go.name.ToLowerInvariant();
                bool isRoof = n.Contains("turret"); // roof / rear / any turret skin belongs to the turret holder
                float ke, ce;
                string label;
                switch (n)
                {
                    case "hull_upper_glacis":
                        ke = 100f;
                        ce = 130f;
                        label = "Hull upper front array";
                        break; // manifest value; overridden to 5/5 while SKIN_IS_SHELL
                    case "hull_lower_glacis":
                        ke = 55f;
                        ce = 70f;
                        label = "Hull lower front plate";
                        break;
                    case "hull_bottom":
                        ke = 20f;
                        ce = 25f;
                        label = "Hull floor array";
                        break; // manifest value; overridden to 5/5 while SKIN_IS_SHELL
                    case "hull_rear":
                        ke = 50f;
                        ce = 60f;
                        label = "Hull rear array";
                        break; // manifest value; overridden to 5/5 while SKIN_IS_SHELL
                    case "hull_side_left":
                        ke = 60f;
                        ce = 70f;
                        label = "Hull side array (L)";
                        break; // manifest value; overridden to 5/5 while SKIN_IS_SHELL
                    case "hull_side_right":
                        ke = 60f;
                        ce = 70f;
                        label = "Hull side array (R)";
                        break; // manifest value; overridden to 5/5 while SKIN_IS_SHELL
                    case "hull_top":
                        ke = 30f;
                        ce = 40f;
                        label = "Hull roof array";
                        break; // manifest value; overridden to 5/5 while SKIN_IS_SHELL
                    case "turret_front":
                        ke = 80f;
                        ce = 105f;
                        label = "Turret front array";
                        break; // manifest value; overridden to 5/5 while SKIN_IS_SHELL
                    case "turret_rear":
                        ke = 80f;
                        ce = 100f;
                        label = "Turret rear array";
                        break; // regional game estimate; retained as base armor
                    case "turret_side_left":
                        ke = 55f;
                        ce = 65f;
                        label = "Turret side array (L)";
                        break; // regional game estimate; retained as base armor
                    case "turret_side_right":
                        ke = 55f;
                        ce = 65f;
                        label = "Turret side array (R)";
                        break; // regional game estimate; retained as base armor
                    case "turret_top":
                        ke = 30f;
                        ce = 40f;
                        label = "Turret roof array";
                        break; // manifest value; overridden to 5/5 while SKIN_IS_SHELL
                    default:
                        // unknown name: keep the old fallback, but say so loudly so a new asset never passes silently
                        ke = 30f;
                        ce = 40f;
                        label = "Unmapped skin piece";
                        ModLog.Info("[SKINKEY] " + go.name + " UNMAPPED -> default 30/40 (add it to the 12-name table)");
                        break;
                }

                // The rear and both sides are the base armor where the front
                // composite packs end. They must not inherit the display-shell
                // reduction. Keep the existing regional estimates and geometry;
                // changing the global switch would also strengthen hull/front skins.
                // Only the frontal composite skins are display/casing layers.
                // The remaining hull panels ARE the base armor: stock armor is
                // retired, and the obsolete sidebase/roof bundles are absent.
                // Retain the established regional game estimates on those skins.
                bool thinShell = SKIN_IS_SHELL && (n == "hull_upper_glacis" || n == "turret_front");
                if (thinShell)
                {
                    ke = SKIN_KE;
                    ce = SKIN_CE;
                }

                ModLog.Info("[SKINCFG] " + go.name + " SKIN_IS_SHELL=" + SKIN_IS_SHELL + " applied=" + thinShell + " => ke=" + ke + " ce=" + ce);
                string via = label == "Unmapped skin piece" ? "default" : "case";
                ModLog.Info("[SKINKEY] " + go.name + " ke=" + ke + " ce=" + ce + " via=" + via + " shell=" + (thinShell ? "true" : "false") + " label=" + label);
                // any "turret" piece rides on the turret, not the hull (skin_turret_rear was landing on the hull)
                bool isTurret = isRoof || n.Contains("turret");
                var holder = isTurret ? turretHolder : hullHolder;
                if (!isTurret)
                {
                    try
                    {
                        ModLog.Info("[HSLOCAL] " + go.name + " local=" + go.transform.localPosition.ToString("F3") + " scale=" + go.transform.localScale.x.ToString("F4") + " holderPos=" + (hullHolder != null ? hullHolder.localPosition.ToString("F3") : "?") + " holderScale=" + (hullHolder != null ? hullHolder.localScale.x.ToString("F4") : "?"));
                    }
                    catch
                    {
                    }
                }

                Transform skinPivot = holder.Find("SKIN_OFFSET");
                if (skinPivot == null)
                {
                    var pv = new GameObject("SKIN_OFFSET");
                    skinPivot = pv.transform;
                    skinPivot.SetParent(holder, false);
                    // 1 m = 40 holder-local units (holder scale 0.025): 0.65 m forward
                    skinPivot.localPosition = Vector3.zero;
                }

                go.transform.SetParent(skinPivot, false);
                {
                    try
                    {
                        var mfDbg = go.GetComponent<MeshFilter>();
                        float w = mfDbg != null && mfDbg.sharedMesh != null ? mfDbg.sharedMesh.bounds.size.x * go.transform.lossyScale.x : -1f;
                        ModLog.Info("[TSKINSIZE] " + go.name + " holderScale=" + turretHolder.localScale.x.ToString("F4") + " pieceLossy=" + go.transform.lossyScale.x.ToString("F4") + " worldX=" + w.ToString("F3"));
                    }
                    catch
                    {
                    }
                }

                {
                    try
                    {
                        var sav = go.GetComponent<GHPC.AarVisual>();
                        if (sav == null)
                            sav = go.AddComponent<GHPC.AarVisual>();
                        sav.RenderMode = GHPC.AarVisual.AarVisualRenderMode.XrayOnly;
                        sav.HideUntilAar = false;
                        sav.PreserveLayerUntilAar = false;
                        sav.SwitchMaterials = false;
                    }
                    catch
                    {
                    }
                }

                if (isTurret)
                {
                    go.transform.localScale = Vector3.one * 100f;
                    go.transform.localPosition = new Vector3(0f, -56.4f, 0f); // cancel the pivot height
                    if (mf.sharedMesh != null)
                    {
                        Vector3 w = go.transform.TransformPoint(mf.sharedMesh.bounds.center);
                        Vector3 pv = (holder != null && holder.parent != null) ? holder.parent.position : holder.position;
                        ModLog.Info("[SKINPIECE] " + go.name + " world=(" + w.x.ToString("F2") + "," + w.y.ToString("F2") + "," + w.z.ToString("F2") + ") relPivot=(" + (w.x - pv.x).ToString("F2") + "," + (w.y - pv.y).ToString("F2") + "," + (w.z - pv.z).ToString("F2") + ")");
                    }
                }

                if (false)
                    if (isTurret)
                    {
                        bool rear = n.Contains("rear");
                        float tgt = rear ? 0.322f : 0.737f;
                        float xWrite = 8.5f;
                        float zWrite = -5f;
                        Vector3 authored = Vector3.zero;
                        if (skinPivot != null && mf.sharedMesh != null)
                        {
                            Vector3 saved = go.transform.localPosition;
                            go.transform.localPosition = Vector3.zero;
                            Vector3 geoWorld = go.transform.TransformPoint(mf.sharedMesh.bounds.center);
                            authored = skinPivot.InverseTransformPoint(geoWorld);
                            go.transform.localPosition = saved;
                        }
                        else
                        {
                            authored = go.transform.localPosition;
                        }

                        float wantedM = tgt; // 0.322 / 0.737 m, straight from the manifest
                        float yWrite = 0f;
                        go.transform.localPosition = new Vector3(xWrite, yWrite, zWrite);
                        float achievedM = float.NaN, lastErrM = float.NaN;
                        int passes = 0;
                        if (skinPivot != null && mf.sharedMesh != null)
                        {
                            Transform refT = (holder != null && holder.parent != null) ? holder.parent : holder;
                            if (refT != null)
                                ModLog.Info("[TSKINREF] " + go.name + " ref=" + refT.name + " dHolderVsRef=" + ((holder.position.y - refT.position.y) * 1000f).ToString("0") + "mm");
                            for (int pass = 0; pass < 4; pass++) // guardrail 1: hard cap
                            {
                                Vector3 gw = go.transform.TransformPoint(mf.sharedMesh.bounds.center);
                                achievedM = gw.y - (refT != null ? refT.position.y : 0f); // same reference as [TSKIN]
                                float errM = wantedM - achievedM;
                                lastErrM = errM;
                                passes = pass + 1;
                                ModLog.Info("[TSKINLOOP] " + go.name + " i=" + passes + " wanted=" + wantedM.ToString("0.000") + " got=" + achievedM.ToString("0.000") + " err=" + (errM * 1000f).ToString("0") + "mm writeY=" + yWrite.ToString("0.00"));
                                if (Mathf.Abs(errM) <= 0.002f)
                                    break; // 2 mm
                                yWrite += errM / 0.025f; // metres -> units; guardrail 2: only Y
                                go.transform.localPosition = new Vector3(xWrite, yWrite, zWrite);
                            }

                            if (!float.IsNaN(lastErrM) && Mathf.Abs(lastErrM) > 0.002f)
                                ModLog.Info("[TSKINLOOP] " + go.name + " DID NOT CONVERGE after " + passes + " passes (err=" + (lastErrM * 1000f).ToString("0") + " mm) - reported, not chased further");
                        }

                        float yFinal = yWrite;
                        ModLog.Info("[TSKINPOS] " + go.name + " authored=(" + authored.x.ToString("0.00") + "," + authored.y.ToString("0.00") + "," + authored.z.ToString("0.00") + ") write=(x" + xWrite.ToString("0.00") + ", y" + yFinal.ToString("0.00") + ", z" + zWrite.ToString("0.00") + ") wantedM=" + wantedM.ToString("0.000") + " achievedM=" + (float.IsNaN(achievedM) ? "n/a" : achievedM.ToString("0.000")) + " passes=" + passes);
                        {
                            var wo = go.GetComponent<SkinWorldOffset>();
                            if (wo == null)
                                wo = go.AddComponent<SkinWorldOffset>();
                            wo.baseLocal = new Vector3(xWrite, yWrite, zWrite);
                            wo.forwardMetres = 0.65f;
                            wo.vehicle = vic.transform;
                        }
                    }

                // (localPosition + meshCenter) across the five pieces shows whether Blender baked a common origin.
                {
                    var mbc = mf.sharedMesh != null ? mf.sharedMesh.bounds.center : Vector3.zero;
                    var lp = go.transform.localPosition;
                    ModLog.Info("[PIVOT] " + go.name + " localPos=" + lp.x.ToString("0.00") + "/" + lp.y.ToString("0.00") + "/" + lp.z.ToString("0.00") + " meshCenter=" + mbc.x.ToString("0.00") + "/" + mbc.y.ToString("0.00") + "/" + mbc.z.ToString("0.00") + " sum=" + (lp.x + mbc.x).ToString("0.00") + "/" + (lp.y + mbc.y).ToString("0.00") + "/" + (lp.z + mbc.z).ToString("0.00"));
                }

                // the holder carries eulerOffset 0 and the FBX node keeps its own rotation, so nothing is added.
                // (adding 90 here is what turned the patches a quarter turn in the 22:xx runs)
                // Mesh axes are Blender's: local X = fore-aft, Y = lateral, Z = up. Unity vehicle space is
                // X = right, Y = up, Z = forward, so map X->Z, Y->X, Z->Y exactly once.
                // keep the authored node rotation, exactly like ArmorFullInstaller does for the composite set
                var mr = go.GetComponent<Renderer>();
                var mb = mr != null ? mr.bounds : mc0(go);
                ModLog.Info("[SKINCORNERS] " + go.name + " min=" + mb.min.x.ToString("F2") + "/" + mb.min.y.ToString("F2") + "/" + mb.min.z.ToString("F2") + " max=" + mb.max.x.ToString("F2") + "/" + mb.max.y.ToString("F2") + "/" + mb.max.z.ToString("F2"));
                {
                    var b0 = mf.sharedMesh != null ? mf.sharedMesh.bounds : new Bounds();
                    var sb = new System.Text.StringBuilder();
                    for (int ci = 0; ci < 8; ci++)
                    {
                        var p0 = new Vector3((ci & 1) == 0 ? b0.min.x : b0.max.x, (ci & 2) == 0 ? b0.min.y : b0.max.y, (ci & 4) == 0 ? b0.min.z : b0.max.z);
                        var w0 = go.transform.TransformPoint(p0);
                        if (ci > 0)
                            sb.Append(" ");
                        sb.Append("(").Append(w0.x.ToString("0.00")).Append(",").Append(w0.y.ToString("0.00")).Append(",").Append(w0.z.ToString("0.00")).Append(")");
                    }

                    ModLog.Info("[SKINCORNERS8] " + go.name + " world8=" + sb);
                }

                if (n.Contains("front_lower") && mf.sharedMesh != null)
                {
                    var vs = mf.sharedMesh.vertices;
                    var ws = new Vector3[vs.Length];
                    float topY = float.MinValue;
                    for (int i = 0; i < vs.Length; i++)
                    {
                        ws[i] = go.transform.TransformPoint(vs[i]);
                        if (ws[i].y > topY)
                            topY = ws[i].y;
                    }

                    var picked = new System.Collections.Generic.List<Vector3>();
                    for (int i = 0; i < ws.Length; i++)
                        if (ws[i].y > topY - 0.02f)
                            picked.Add(ws[i]);
                    picked.Sort((a2, b2) => a2.x.CompareTo(b2.x));
                    var es = new System.Text.StringBuilder();
                    int step = Mathf.Max(1, picked.Count / 12);
                    for (int i = 0; i < picked.Count; i += step)
                        es.Append("(").Append(picked[i].x.ToString("0.000")).Append(",").Append(picked[i].y.ToString("0.000")).Append(",").Append(picked[i].z.ToString("0.000")).Append(")");
                    ModLog.Info("[EDGEVERTS] " + go.name + " topY=" + topY.ToString("0.000") + " n=" + picked.Count + " sample=" + es);
                }

                {
                    var r0 = go.GetComponent<Renderer>();
                    int others = 0;
                    foreach (var r2 in vic.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (r2 == null || r2.gameObject == go)
                            continue;
                        string ln = r2.name.ToLowerInvariant();
                        if (!(ln.Contains("skin_") || ln.Contains("arm_")))
                            continue;
                        others++;
                    }

                    if (!debtLogged && r0 != null && r0.sharedMaterial != null && r0.sharedMaterial.name.ToUpperInvariant().Contains("DEBUG"))
                    {
                        debtLogged = true;
                        ModLog.Info("[DEBT] skin piece uses debug material '" + r0.sharedMaterial.name + "' - must be cleared before any release build (see STATE/闂傚倸鍊搁崐鎼佸磹妞嬪海鐭嗗〒姘ｅ亾妤犵偛顦甸弫鎾绘偐閸愯弓鐢婚梺鍝勵槸閻楀啴寮插☉姘偨闁靛牆顦伴悡鐔兼煥濠靛棙鍣烘繝鈧悧鍫涗簻闁归偊浜為惌娆撴煛瀹€瀣М妤犵偛娲、妤呭磼濞嗘垿鈹忛梻浣筋嚙鐎涒晝鍠婂鍛殕闁归棿绀佺粻鏍ㄤ繆閵堝倸浜鹃梺瀹犳椤︻垶鍩㈠澶嬫優妞ゆ劑鍨绘导宀勬⒑?20261108.md in the mailbox)");
                    }

                    const bool ShowSkinPieces = true;
                    ModLog.Info("[SKINREND] " + go.name + " renderer=" + (r0 != null) + (r0 != null ? (" enabled=" + r0.enabled + " mat=" + (r0.sharedMaterial != null ? r0.sharedMaterial.name : "null")) : "") + " otherSkinRenderers=" + others);
                }

                if (toHull == 0) // once per install, before the counters advance
                {
                    int stock = 0;
                    var names = new System.Text.StringBuilder();
                    foreach (var r3 in vic.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (r3 == null || !r3.enabled)
                            continue;
                        string ln = r3.name.ToLowerInvariant();
                        if (ln.Contains("skin_") || ln.Contains("arm_") || ln.Contains("composite_armor") || ln.Contains("ex_era"))
                            continue;
                        stock++;
                        if (names.Length < 160)
                        {
                            if (names.Length > 0)
                                names.Append(",");
                            names.Append(r3.name);
                        }
                    }

                    ModLog.Info("[STOCKREND] visibleNonOurs=" + stock + " sample=" + names);
                }

                // per-piece correction so the collider centre lands on the model-space centre BLENDER authored it at.
                // Measured from [SLOCAL] against her bbox table; local move = world delta / 2.5 (holder 0.025 x piece 100).
                // per-piece correction removed: with the yaw fixed the centres should match model space
                go.layer = 8;
                go.tag = "Penetrable";
                {
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                        ShellLayerAar.Add(r, vic);
                }

                XrayAuditRegistry.Register(vic, go, "skin");
                var mc = go.GetComponent<MeshCollider>();
                if (mc == null)
                    mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = n == "hull_lower_glacis" ? LowerFrontSurface() : isTurret ? TurretSkinSurfaces.Get(n, mf.sharedMesh) : mf.sharedMesh;
                if (go.GetComponent<B3AArmourMarker>() == null)
                    go.AddComponent<B3AArmourMarker>();
                mc.convex = false;
                var ua = go.GetComponent<UniformArmor>();
                if (ua == null)
                    ua = go.AddComponent<UniformArmor>();
                ua.Unit = vic;
                ua.ThicknessListed = UniformArmor.ThicknessMode.RHAE;
                ua.PrimarySabotRha = ke;
                ua.PrimaryHeatRha = ce;
                ua.SecondarySabotRha = 0f;
                ua.SecondaryHeatRha = 0f;
                ua.AngleMatters = true;
                SetArmorName(ua, label);
                go.name = label; // the hit panel falls back to the object name, so keep it readable too
                var ui = go.GetComponent<UniformArmorInfo>();
                if (ui == null)
                    ui = go.AddComponent<UniformArmorInfo>();
                try
                {
                    ui.ArmorSectionName = label;
                }
                catch
                {
                }

                if (n == "hull_lower_glacis")
                    installed.LowerFrontPlate = mc;
                if (isTurret && mc.sharedMesh != mf.sharedMesh)
                    installed.Turret.Add(mc);
                if (isTurret)
                    toTurret++;
                else
                    toHull++;
                var wb = mc.bounds;
                ModLog.Info("[SKINBOX] " + go.name + " size=" + wb.size.x.ToString("F2") + "/" + wb.size.y.ToString("F2") + "/" + wb.size.z.ToString("F2") + " center=" + wb.center.x.ToString("F2") + "/" + wb.center.y.ToString("F2") + "/" + wb.center.z.ToString("F2"));
                // mesh-space size: immune to rotation and holder scale, so it can be compared with the manifest
                {
                    var msz = mf.sharedMesh != null ? mf.sharedMesh.bounds.size : Vector3.zero;
                    var lsc = go.transform.lossyScale;
                    ModLog.Info("[SKINMESH] " + go.name + " mesh=" + msz.x.ToString("0.00") + "/" + msz.y.ToString("0.00") + "/" + msz.z.ToString("0.00") + " lossy=" + lsc.x.ToString("0.000") + "/" + lsc.y.ToString("0.000") + "/" + lsc.z.ToString("0.000") + " worldIfUnrotated=" + (msz.x * lsc.x).ToString("0.00") + "/" + (msz.y * lsc.y).ToString("0.00") + "/" + (msz.z * lsc.z).ToString("0.00"));
                }

                ModLog.Info("[SKIN] " + go.name + " ke=" + ke + " ce=" + ce + " -> " + holder.name);
            }

            // earlier, which nested every method below inside Run and broke the build (CS0103 MakeHolder).
            {
                var tg = new GameObject("B3A_SKIN_TOGGLE");
                tg.transform.SetParent(vic.transform, false);
                tg.AddComponent<SkinToggle>();
            }

            ArmorLayers.Apply(hullHolder.gameObject);
            ArmorLayers.Apply(turretHolder.gameObject);
            if (Application.isPlaying)
                Object.Destroy(inst);
            else
                Object.DestroyImmediate(inst);
            {
                string bp = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(SkinPatchArmour).Assembly.Location) ?? "", "T72B3A", "armor_skins");
                if (System.IO.File.Exists(bp))
                {
                    var fi = new System.IO.FileInfo(bp);
                    ModLog.Info("[SKINBUNDLE] armor_skins bytes=" + fi.Length + " mtime=" + fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss"));
                }
            }

            {
                int killed = 0;
                foreach (var r in vic.GetComponentsInChildren<MeshRenderer>(true))
                {
                    string nm = r.gameObject.name.ToLowerInvariant();
                    if (!nm.Contains("skin"))
                        continue;
                    var t = r.transform;
                    if (t.IsChildOf(hullHolder) || t.IsChildOf(turretHolder))
                        continue;
                    r.enabled = false;
                    ModLog.Info("[SKINOLD] disabled " + r.gameObject.name + " path=" + Path2(r.transform));
                    killed++;
                }

                ModLog.Info("[SKINDUP] disabled=" + killed);
            }

            {
                int shown = 0;
                foreach (var r in vic.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r == null || !r.enabled || !r.gameObject.activeInHierarchy)
                        continue;
                    string nm = r.gameObject.name.ToLowerInvariant();
                    string mn = r.sharedMaterial != null ? r.sharedMaterial.name.ToLowerInvariant() : "none";
                    // no name filter: we need to see everything that is actually drawn on the tank
                    ModLog.Trace("[VISIBLE] " + r.gameObject.name + " mat=" + mn + " path=" + Path2(r.transform));
                    if (++shown > 40)
                        break;
                }
            }

            {
                var pv = turretHolder.Find("SKIN_OFFSET");
                if (pv != null && pv.parent != null)
                {
                    pv.localPosition = Vector3.zero;
                    ModLog.Info("[TSKINPIN] local=" + pv.localPosition.ToString("F3") + " src=ASSET (12 pieces; asset-fit reference 2-5 mm)");
                }
                else
                    ModLog.Info("[TSKINPIN] still missing at end");
            }

            ModLog.Info("[SKIN] hull=" + toHull + " turret=" + toTurret);
            ArmourSweep.Run(vic);
        }

        static Bounds mc0(GameObject go)
        {
            var mc = go.GetComponent<MeshCollider>();
            return mc != null ? mc.bounds : new Bounds(go.transform.position, Vector3.zero);
        }

        static Material skinMatCache;
        static Material StockSkinMaterial(GHPC.Vehicle.Vehicle vic)
        {
            if (vic == null)
                return null;
            foreach (var r in vic.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || r.sharedMaterial == null)
                    continue;
                string n = r.sharedMaterial.name.ToLowerInvariant();
                if (n.Contains("camo") && !n.Contains("debug"))
                {
                    // 02:05 RESEARCH 539: the community T-90A mod builds a *new* Material from the host vehicle's shader template
                    // (VehiclePaint.cs:39-61) instead of reusing a shared one. Do the same so the skin gets the camo albedo.
                    if (skinMatCache == null)
                    {
                        var template = r.sharedMaterial;
                        skinMatCache = new Material(template);
                        if (skinMatCache.HasProperty("_CamoAmount"))
                            skinMatCache.SetFloat("_CamoAmount", 0f);
                        if (skinMatCache.HasProperty("_hackcamoUVs"))
                            skinMatCache.SetFloat("_hackcamoUVs", 0f);
                        skinMatCache.DisableKeyword("_HACKCAMOUVS_ON");
                        ModLog.Info("[SKINMAT] created from template " + template.name + " shader=" + template.shader.name);
                    }

                    return skinMatCache;
                }
            }

            return null;
        }

        static Transform MakeHolder(string name, Vehicle vic, Transform posTarget, Transform rotTarget, bool addFollower = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(vic.transform, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one * 0.025f;
            var rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            if (!addFollower)
                return go.transform;
            var fol = go.AddComponent<ArmorFollower>();
            fol.posTarget = posTarget;
            fol.rotTarget = rotTarget;
            fol.localOffset = Vector3.zero;
            fol.metricOffset = Vector3.zero;
            fol.eulerOffset = new Vector3(0f, 90f, 0f);
            return go.transform;
        }

        /// <summary>Rotation that puts the longest side along Z (vehicle length), the middle along X (width) and the
        /// shortest along Y (thickness). Derived from the dimensions, so it stays right whichever axis the mesh was
        /// authored in.</summary>
        static Quaternion AutoOrient(Mesh mesh)
        {
            var s = mesh.bounds.size;
            int iMax = 0, iMin = 0;
            for (int i = 1; i < 3; i++)
            {
                if (s[i] > s[iMax])
                    iMax = i;
                if (s[i] < s[iMin])
                    iMin = i;
            }

            int iMid = 3 - iMax - iMin;
            Vector3 ex = Vector3.zero, ey = Vector3.zero, ez = Vector3.zero;
            ex[iMid] = 1f;
            ey[iMin] = 1f;
            ez[iMax] = 1f;
            return Quaternion.LookRotation(ez, ey) * Quaternion.Inverse(Quaternion.LookRotation(Vector3.forward, Vector3.up));
        }

        static Transform FindMeshRoot(Vehicle vic, string key)
        {
            foreach (var mf in vic.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null)
                    continue;
                if (mf.gameObject.name.ToLowerInvariant().Contains(key))
                    return mf.transform;
            }

            return null;
        }

        /// <summary>Writes the armour display name. UniformArmor keeps it in the private _name field; the public setter is
        /// <summary>Writes the armour display name into UniformArmor._name.</summary>
        static void SetArmorName(UniformArmor ua, string label)
        {
            if (ua == null)
                return;
            var fi = typeof(UniformArmor).GetField("_name", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (fi != null)
            {
                fi.SetValue(ua, label);
                return;
            }
        }

        static string Path2(Transform t)
        {
            string s = t.name;
            while (t.parent != null)
            {
                t = t.parent;
                s = t.name + "/" + s;
            }

            return s;
        }
    }
}
