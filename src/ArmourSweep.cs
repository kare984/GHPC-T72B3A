using System.Collections;
using GHPC;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    internal static class ArmourSweep
    {
        internal static void Run(Vehicle vic)
        {
            if (!ModLog.Verbose)
                return;
            if (vic == null)
                return;
            if (vic.gameObject.GetComponent<ArmourSweepRunner>() != null)
                return;
            vic.gameObject.AddComponent<ArmourSweepRunner>();
        }
    }

    internal class ArmourSweepRunner : MonoBehaviour
    {
        IEnumerator Start()
        {
            yield return new WaitForSeconds(2.5f);
            yield return new WaitForFixedUpdate();
            try
            {
                Sweep();
            }
            catch (System.Exception e)
            {
                ModLog.Info("[SWEEP] fail " + e.GetType().Name + " " + e.Message);
            }

            Destroy(this);
        }

        static bool IsArmour(GameObject g)
        {
            if (g == null)
                return false;
            if (g.GetComponent<UniformArmor>() != null)
                return true;
            if (g.GetComponent<VariableArmor>() != null)
                return true;
            if (g.GetComponent<B3AArmourMarker>() != null)
                return true;
            string l = g.name.ToLowerInvariant();
            if (l.StartsWith("col_") || l.Contains("composite_armor") || l.Contains("ex_era") || l.Contains("skin_"))
                return true;
            // last resort that survives renames: anything under one of our holders is ours
            for (var t = g.transform; t != null; t = t.parent)
            {
                string tn = t.name;
                if (tn.StartsWith("B3A_ARMOR") || tn.StartsWith("B3A_ARMOUR"))
                    return true;
            }

            return false;
        }

        static float lastTurretYaw;
        static bool haveLastTurretYaw;
        void Sweep()
        {
            var vic = GetComponent<Vehicle>();
            if (vic == null)
            {
                ModLog.Info("[SWEEP] no vehicle");
                return;
            }

            Vector3 c = vic.transform.position;
            Vector3 fwd = vic.transform.forward;
            int totalCells = 0, totalHit = 0, blocked = 0, emptyInBody = 0, emptyAbove = 0;
            // The composite/ERA pieces hang under the TURRET, so the same vehicle-relative azimuth points at a
            // different piece whenever the turret is turned. Log both frames before changing any aiming logic.
            float vehYaw = vic.transform.eulerAngles.y;
            float turretYaw = vehYaw;
            Transform turretTr = null;
            foreach (var t in vic.GetComponentsInChildren<Transform>(true))
            {
                if (t != null && t.name.ToLowerInvariant().Contains("bone_turret"))
                {
                    turretTr = t;
                    turretYaw = t.eulerAngles.y;
                    break;
                }
            }

            ModLog.Info("[FRAME2] vehYaw=" + vehYaw.ToString("0.0") + " turretYaw=" + turretYaw.ToString("0.0") + " turretRel=" + Mathf.DeltaAngle(vehYaw, turretYaw).ToString("0.0"));
            {
                Vector3 sum = Vector3.zero;
                int cnt = 0;
                var shell = new System.Collections.Generic.List<Vector3>();
                foreach (var mc in vic.GetComponentsInChildren<MeshCollider>(true))
                {
                    if (mc == null || mc.GetComponent<B3AArmourMarker>() == null)
                        continue;
                    if (mc.transform.parent == null)
                        continue;
                    var p = mc.transform.parent;
                    bool underTurret = false;
                    for (var q = p; q != null; q = q.parent)
                    {
                        if (turretTr != null && q == turretTr)
                        {
                            underTurret = true;
                            break;
                        }

                        string qn = q.name.ToLowerInvariant();
                        if (qn.Contains("turret"))
                        {
                            underTurret = true;
                            break;
                        }
                    }

                    if (!underTurret)
                        continue;
                    sum += mc.bounds.center;
                    cnt++;
                }

                {
                    float dy = Mathf.DeltaAngle(lastTurretYaw, turretYaw);
                    if (haveLastTurretYaw && Mathf.Abs(dy) > 2f)
                        ModLog.Info("[TURN] turretYaw " + lastTurretYaw.ToString("0.0") + " -> " + turretYaw.ToString("0.0") + " (" + dy.ToString("0.0") + " deg) shellN=" + cnt + " shellCentre=" + (cnt > 0 ? (sum / cnt).x.ToString("0.000") + "/" + (sum / cnt).y.ToString("0.000") + "/" + (sum / cnt).z.ToString("0.000") : "n/a"));
                    lastTurretYaw = turretYaw;
                    haveLastTurretYaw = true;
                }

                if (cnt > 0)
                    ModLog.Info("[SHELLC] turretYaw=" + turretYaw.ToString("0.0") + " n=" + cnt + " centre=" + (sum / cnt).x.ToString("0.000") + "/" + (sum / cnt).y.ToString("0.000") + "/" + (sum / cnt).z.ToString("0.000"));
                else
                    ModLog.Info("[SHELLC] turretYaw=" + turretYaw.ToString("0.0") + " n=0 (no turret-mounted marked piece found)");
            }

            {
                Vector3 vp = vic.transform.position;
                ModLog.Info("[CARTX] vicPos=" + vp.x.ToString("0.000") + "/" + vp.y.ToString("0.000") + "/" + vp.z.ToString("0.000") + " yaw=" + vehYaw.ToString("0.00") + " lossy=" + vic.transform.lossyScale.x.ToString("0.000"));
            }

            // The group's own wide-phase sphere (layer 23, "RaycastOnly Collider Bounds (AutoGen)") sits between
            // the probe and the armour and was being counted as "blocked" 40 times. In the real game a round hits
            // it on purpose (it opens the 4-frame window), but a coverage probe must look THROUGH it.
            int mask = ~(1 << 23);
            for (int az = 0; az < 360; az += 30)
            {
                int hit = 0, miss = 0;
                Vector3 dirOut = Quaternion.Euler(0f, az, 0f) * fwd;
                if (turretTr != null)
                {
                    Vector3 tf = turretTr.forward;
                    tf.y = 0f;
                    tf.Normalize();
                    Vector3 tDir = Quaternion.Euler(0f, az, 0f) * tf;
                    Vector3 teo = c + tDir * 8f + Vector3.up * 1.95f;
                    Vector3 ted = (c + Vector3.up * 1.95f - teo).normalized;
                    var th = Physics.RaycastAll(teo, ted, 18f, ~(1 << 23), QueryTriggerInteraction.Collide);
                    System.Array.Sort(th, (a, b) => a.distance.CompareTo(b.distance));
                    string tf1 = "-";
                    int tn = 0;
                    foreach (var h in th)
                    {
                        if (h.collider == null)
                            continue;
                        if (!IsArmour(h.collider.gameObject))
                            continue;
                        if (tn == 0)
                            tf1 = h.collider.gameObject.name;
                        tn++;
                    }

                    ModLog.Info("[ENTRY-T] az=" + az + " y=1.95 turretYaw=" + turretYaw.ToString("0.0") + " firstArmor=" + tf1 + " nArmorGeo=" + tn);
                }

                foreach (float ey in new[]
                {
                    0.90f,
                    1.10f,
                    1.30f,
                    1.55f,
                    1.95f
                }

                )
                {
                    Vector3 eo = c + dirOut * 8f + Vector3.up * ey;
                    Vector3 ed = (c + Vector3.up * ey - eo).normalized;
                    var eh = Physics.RaycastAll(eo, ed, 18f, ~(1 << 23), QueryTriggerInteraction.Collide);
                    System.Array.Sort(eh, (a, b) => a.distance.CompareTo(b.distance));
                    string any = "-";
                    float anyD = 0f, armD = 0f;
                    string arm = "-";
                    int nArmor = 0;
                    float keSum = 0f;
                    var chainNames = new System.Collections.Generic.List<string>();
                    var chainKe = new System.Collections.Generic.List<float>();
                    var chain = new System.Text.StringBuilder();
                    foreach (var h in eh)
                    {
                        if (h.collider == null)
                            continue;
                        if (any == "-")
                        {
                            any = h.collider.gameObject.name;
                            anyD = h.distance;
                        }

                        if (!IsArmour(h.collider.gameObject))
                            continue;
                        if (arm == "-")
                        {
                            arm = h.collider.gameObject.name;
                            armD = h.distance;
                        }

                        nArmor++;
                        float k = 0f;
                        var ua = h.collider.GetComponent<UniformArmor>();
                        if (ua != null)
                            k = ua.PrimarySabotRha;
                        keSum += k;
                        chainNames.Add(h.collider.gameObject.name);
                        chainKe.Add(k);
                        if (chain.Length > 0)
                            chain.Append(",");
                        chain.Append(h.collider.gameObject.name);
                    }

                    float p0 = 650f, p = p0;
                    int hitLayers = 0;
                    string stopAt = "-";
                    for (int i = 0; i < chainKe.Count; i++)
                    {
                        if (p <= chainKe[i])
                        {
                            stopAt = chainNames[i];
                            p = 0f;
                            break;
                        }

                        p *= (1f - chainKe[i] / p) * (1f - chainKe[i] / p);
                        hitLayers++;
                        if (p <= 0f)
                        {
                            stopAt = chainNames[i];
                            break;
                        }
                    }

                    float pNeed = 0f;
                    if (chainKe.Count > 0)
                    {
                        float lo = 0f, hi = 3000f;
                        for (int it = 0; it < 22; it++)
                        {
                            float mid = 0.5f * (lo + hi);
                            float pm = mid;
                            bool thru = true;
                            for (int i = 0; i < chainKe.Count; i++)
                            {
                                if (pm <= chainKe[i])
                                {
                                    thru = false;
                                    break;
                                }

                                pm *= (1f - chainKe[i] / pm) * (1f - chainKe[i] / pm);
                            }

                            if (thru)
                                hi = mid;
                            else
                                lo = mid;
                        }

                        pNeed = hi;
                    }

                    ModLog.Trace("[ENTRY] az=" + az + " y=" + ey.ToString("0.00") + " firstAny=" + any + " d=" + anyD.ToString("0.0") + " firstArmor=" + arm + " d=" + armD.ToString("0.0") + " nArmorGeo=" + nArmor + " keSum=" + keSum.ToString("0") + " nArmorHit=" + hitLayers + " stopsAt=" + stopAt + " pLeft=" + System.Math.Max(0f, p).ToString("0") + " (p0=" + p0.ToString("0") + " pNeed=" + pNeed.ToString("0") + " KE, bisect 0..3000)" + " chain=" + (chain.Length > 0 ? chain.ToString() : "-"));
                }

                for (float y = 0.9f; y <= 2.5f; y += 0.2f)
                {
                    foreach (float elev in new[]
                    {
                        -10f,
                        0f,
                        10f
                    }

                    )
                    {
                        Vector3 baseDir = Quaternion.Euler(0f, az, 0f) * fwd;
                        Vector3 eDir = Quaternion.AngleAxis(-elev, Vector3.Cross(Vector3.up, baseDir).normalized) * baseDir;
                        Vector3 aim = c + Vector3.up * 1.35f;
                        Vector3 eOrigin = aim - eDir * 9f;
                        if (Physics.CheckSphere(eOrigin, 0.4f, mask, QueryTriggerInteraction.Collide))
                            continue;
                        var eh2 = Physics.RaycastAll(eOrigin, eDir, 20f, mask, QueryTriggerInteraction.Collide);
                        System.Array.Sort(eh2, (a, b) => a.distance.CompareTo(b.distance));
                        string firstE = "-";
                        int nGeoE = 0;
                        foreach (var h in eh2)
                        {
                            if (h.collider == null)
                                continue;
                            if (!IsArmour(h.collider.gameObject))
                                continue;
                            if (firstE == "-")
                                firstE = h.collider.gameObject.name;
                            nGeoE++;
                        }

                        ModLog.Trace("[ENTRY-E] az=" + az + " elev=" + elev.ToString("0") + " from=9 firstArmor=" + firstE + " nArmorGeo=" + nGeoE);
                        if (turretTr != null)
                        {
                            Vector3 tFwd = turretTr.forward;
                            tFwd.y = 0f;
                            tFwd.Normalize();
                            Vector3 tBase = Quaternion.Euler(0f, az, 0f) * tFwd;
                            Vector3 tDir = Quaternion.AngleAxis(-elev, Vector3.Cross(Vector3.up, tBase).normalized) * tBase;
                            Vector3 tOrigin = aim - tDir * 9f;
                            if (!Physics.CheckSphere(tOrigin, 0.4f, mask, QueryTriggerInteraction.Collide))
                            {
                                var th2 = Physics.RaycastAll(tOrigin, tDir, 20f, mask, QueryTriggerInteraction.Collide);
                                System.Array.Sort(th2, (a, b) => a.distance.CompareTo(b.distance));
                                string firstT = "-";
                                int nGeoT = 0;
                                foreach (var h in th2)
                                {
                                    if (h.collider == null)
                                        continue;
                                    if (!IsArmour(h.collider.gameObject))
                                        continue;
                                    if (firstT == "-")
                                        firstT = h.collider.gameObject.name;
                                    nGeoT++;
                                }

                                ModLog.Trace("[ENTRY-TE] azTur=" + az + " elev=" + elev.ToString("0") + " from=9 firstArmor=" + firstT + " nArmorGeo=" + nGeoT);
                            }
                        }
                    }

                    Vector3 origin = c + dirOut * 8f + Vector3.up * y;
                    Vector3 dir = (c + Vector3.up * y - origin).normalized;
                    if (Physics.CheckSphere(origin, 0.6f, mask, QueryTriggerInteraction.Collide))
                    {
                        blocked++;
                        ModLog.Info("[SWEEP] origin blocked az=" + az + " y=" + y.ToString("0.0") + " (skipped)");
                        totalCells++;
                        continue;
                    }

                    var hits = Physics.RaycastAll(origin, dir, 18f, mask, QueryTriggerInteraction.Collide);
                    System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                    string first = "-";
                    string firstAny = "-";
                    float firstAnyD = 0f;
                    foreach (var h in hits)
                    {
                        if (h.collider == null)
                            continue;
                        if (firstAny == "-")
                        {
                            firstAny = h.collider.gameObject.name;
                            firstAnyD = h.distance;
                        }

                        if (!IsArmour(h.collider.gameObject))
                            continue;
                        first = h.collider.gameObject.name;
                        break;
                    }

                    if (first == "-")
                    {
                        miss++;
                        // a plain "empty" is only a hole if nothing armour-like was there; say what DID block the
                        // view, otherwise trees/terrain look identical to missing armour.
                        if (firstAny != "-")
                        {
                            blocked++;
                            ModLog.Info("[SWEEP-HIT] az=" + az + " y=" + y.ToString("0.0") + " blockedBy=" + firstAny + " d=" + firstAnyD.ToString("0.0") + " (not armour)");
                        }
                        else
                        {
                            if (y >= 0.2f && y <= 2.25f)
                            {
                                emptyInBody++;
                                ModLog.Info("[SWEEP-EMPTY] az=" + az + " y=" + y.ToString("0.0") + " (in body range: defect)");
                            }
                            else
                            {
                                emptyAbove++;
                                ModLog.Info("[SWEEP-ABOVE] az=" + az + " y=" + y.ToString("0.0") + " (above the vehicle: expected)");
                            }
                        }
                    }
                    else
                        hit++;
                    totalCells++;
                }

                totalHit += hit;
                if (miss > 0)
                    ModLog.Info("[SWEEPSUM] az=" + az + " hit=" + hit + " miss=" + miss);
            }

            ModLog.Info("[SWEEP] SUMMARY rays=" + totalCells + " emptyInBody=" + emptyInBody + " emptyAbove=" + emptyAbove + " blocked=" + blocked + " (emptyInBody is the only number that means 'hole')");
        }
    }
}
