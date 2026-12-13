using System.Collections.Generic;
using System.Linq;
using MelonLoader;
using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Drives the model running gear without fighting the hierarchy.
    ///
    /// Every gear part gets an intermediate holder placed under the part's original parent. The mesh
    /// is reparented into that holder with its world pose preserved, so the holder owns the vertical
    /// offset while the mesh only ever spins around its own centre. Writing a position on the holder
    /// can therefore never fight the bone space the mesh used to live in.
    /// </summary>
    public class WheelLocalDriver : MonoBehaviour
    {
        public Transform vehicle;
        public GameObject hull;
        public float groundLift = 0.6f;
        public float travelLimit = 0.75f; // down 0.75 m
        public bool terrain = true; // terrain follow is the default for the working hull
        public bool useGameNodes = true; // take the height straight from the game wheel controllers
        private readonly List<Transform> meshes = new List<Transform>();
        private readonly List<Transform> holders = new List<Transform>();
        private readonly List<Vector3> holderRest = new List<Vector3>();
        private readonly List<Vector3> holderRestWorld = new List<Vector3>();
        private readonly List<float> radius = new List<float>();
        private readonly List<bool> isRoad = new List<bool>();
        private readonly List<float> smoothed = new List<float>();
        private readonly List<bool> isWheel = new List<bool>();
        private float nextDriveLog;
        private float nextLog2;
        private static readonly bool selfTestDrive = false; // never lift the road wheels in normal play
        private float selfTestStart = -1f;
        private float selfTestElapsed;
        private bool selfTestLogged;
        private int loggedWheels;
        private readonly List<List<float>> boneRestLocalAll = new List<List<float>>();
        private readonly List<List<Transform>> boneLinks = new List<List<Transform>>();
        private readonly List<float> boneRestY = new List<float>();
        private readonly List<bool> logged = new List<bool>();
        private readonly List<float> dyBase = new List<float>();
        private readonly List<bool> baseSet = new List<bool>();
        private readonly List<Transform> nodeLinks = new List<Transform>();
        private readonly List<float> nodeRestY = new List<float>();
        private readonly List<float> dbgLast = new List<float>();
        private float speed;
        private int dbgCount;
        private int strays;
        private Vector3 lastPos;
        private void Start()
        {
            if (vehicle == null || hull == null)
                return;
            var linkage = hull.AddComponent<ArticulatedSuspension>();
            bool articulated = linkage.Initialize(vehicle, hull.transform);
            if (!articulated)
                Destroy(linkage);
            foreach (var t in hull.GetComponentsInChildren<Transform>(true).ToArray())
            {
                if (t == null)
                    continue;
                if (articulated && linkage.Owns(t))
                    continue;
                string n = t.name.ToLowerInvariant();
                if (!(n.Contains("wheel_") || n.Contains("suspension_")))
                    continue;
                if (t.GetComponent<Renderer>() == null)
                    continue; // proven logic: drive mesh wheels only
                if (n.Contains("track"))
                    continue;
                // ignore stray copies that sit at the scene origin instead of on the vehicle
                if (Mathf.Abs(t.position.y - vehicle.position.y) > 5f)
                {
                    strays++;
                    continue;
                }

                float r = n.Contains("top") ? 0.15f : (n.Contains("drive") || n.Contains("sprocket")) ? 0.30f : 0.38f;
                var holder = new GameObject("OFF_" + t.name);
                holder.transform.SetParent(t.parent, false);
                holder.transform.position = t.position;
                holder.transform.rotation = t.rotation;
                holder.transform.localScale = Vector3.one;
                t.SetParent(holder.transform, true);
                meshes.Add(t);
                holders.Add(holder.transform);
                holderRest.Add(holder.transform.localPosition);
                holderRestWorld.Add(holder.transform.position);
                radius.Add(B3ATrackMotion.WheelRadius(t, vehicle));
                string canon = n.StartsWith("hul_") ? n.Substring(4) : n;
                // strictly anchored: only real road wheels, no OFF_ holders or _ds copies
                isRoad.Add(System.Text.RegularExpressions.Regex.IsMatch(canon, @"^wheel_[lr]_\d+$"));
                smoothed.Add(0f);
                logged.Add(false);
                {
                    // bone names use two digits (bone_wheel_l_01) while meshes use one (wheel_l_1):
                    // compare canonically instead of by literal string
                    string boneCanon = Canon(n);
                    var alls = new System.Collections.Generic.List<Transform>();
                    Transform found = null;
                    foreach (var bt in hull.GetComponentsInChildren<Transform>(true))
                    {
                        if (bt == null)
                            continue;
                        string bn2 = bt.name.ToLowerInvariant();
                        // the track skin weights reference the wheel_* BONES, not bone_wheel_*
                        if (!bn2.StartsWith("bone_wheel_") && !bn2.StartsWith("wheel_"))
                            continue;
                        if (bt.GetComponent<Renderer>() != null)
                            continue; // skip the wheel meshes themselves
                        string stripped = bn2.StartsWith("bone_") ? bn2.Substring(5) : bn2;
                        if (Canon(stripped) != boneCanon)
                            continue;
                        alls.Add(bt);
                        if (found == null)
                            found = bt;
                    }

                    boneLinks.Add(alls);
                    var rests = new System.Collections.Generic.List<float>();
                    foreach (var bbb in alls)
                        rests.Add(bbb != null ? bbb.localPosition.y : 0f);
                    boneRestLocalAll.Add(rests);
                    boneRestY.Add(found != null ? found.position.y : 0f);
                }

                dbgLast.Add(0f);
                dyBase.Add(0f);
                baseSet.Add(false);
                isWheel.Add(n.Contains("wheel_"));
            }

            int bl = 0;
            foreach (var bs in boneLinks)
                if (bs != null)
                    bl += bs.Count;
            selfTestStart = Time.time + 12f;
            ModLog.Trace("[WheelLocal] selfTestScheduled at +12s");
            ModLog.Trace("[WheelLocal] parts=" + meshes.Count + " road=" + isRoad.FindAll(b => b).Count + " straysSkipped=" + strays + " bones=" + bl);
            if (useGameNodes)
                BindGameNodes();
        }

        /// <summary>Pairs every road wheel with the game WheelController visual node of the same name, so
        /// the suspension value comes from the game physics instead of a raycast.</summary>
        private void BindGameNodes()
        {
            var map = new Dictionary<string, Transform>();
            foreach (var mb in vehicle.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null)
                    continue;
                if (mb.GetType().Name != "WheelController")
                    continue;
                var f = mb.GetType().GetField("visualTrans", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var tr = f != null ? f.GetValue(mb) as Transform : null;
                if (tr == null)
                    continue;
                string n = tr.name.ToLowerInvariant();
                int wi = n.IndexOf("wheel_");
                if (wi < 0)
                    continue;
                var mm = System.Text.RegularExpressions.Regex.Match(n.Substring(wi), @"^wheel_([lr])_0*(\d+)$");
                if (!mm.Success)
                    continue;
                map["wheel_" + mm.Groups[1].Value + "_" + int.Parse(mm.Groups[2].Value)] = tr;
            }

            int paired = 0;
            for (int i = 0; i < meshes.Count; i++)
            {
                Transform node = null;
                if (isRoad[i])
                {
                    string n = meshes[i].name.ToLowerInvariant();
                    if (n.StartsWith("hul_"))
                        n = n.Substring(4);
                    map.TryGetValue(n, out node);
                }

                nodeLinks.Add(node);
                nodeRestY.Add(node != null ? node.position.y : 0f);
                if (node != null)
                    paired++;
            }

            ModLog.Trace("[WheelLocal] gameNodePairs=" + paired + " of " + map.Count);
        }

        private void Update()
        {
            if (vehicle == null)
                return;
            if (spawnFrame < 0)
                spawnFrame = Time.frameCount;
            if (!ready && Time.frameCount - spawnFrame >= warmupFrames)
            {
                ready = true;
                ModLog.Trace("[WheelLocal] baseline armed after " + warmupFrames + " frames");
            }

            if (verbose && ++frameWatch % 60 == 0)
            {
                if (isRoad.Count > 0)
                {
                    ModLog.Trace("[WheelDyn] speed=" + speed.ToString("0.00") + " ready=" + ready);
                    string line = "";
                    for (int k = 0; k < meshes.Count; k++)
                        if (isRoad[k])
                            line += meshes[k].name + "=" + dbgLast[k].ToString("0.000") + "  ";
                    ModLog.Trace("[WheelDyn] " + line);
                }
            }

            Vector3 p = vehicle.position;
            if (lastPos != Vector3.zero && Time.deltaTime > 0.0001f)
                speed = Vector3.Dot((p - lastPos) / Time.deltaTime, vehicle.forward);
            lastPos = p;
        }

        private static string Canon(string raw)
        {
            string n = raw.ToLowerInvariant();
            if (n.StartsWith("hul_"))
                n = n.Substring(4);
            if (n.StartsWith("bone_"))
                n = n.Substring(5);
            var m = System.Text.RegularExpressions.Regex.Match(n, @"^wheel_([lr])_0*(\d+)$");
            if (!m.Success)
                return n;
            return "wheel_" + m.Groups[1].Value + "_" + int.Parse(m.Groups[2].Value);
        }

        private static string CanonOf(string raw)
        {
            string n = raw.ToLowerInvariant();
            if (n.StartsWith("hul_"))
                n = n.Substring(4);
            return n;
        }

        private int frameWatch;
        private int spawnFrame = -1;
        private bool ready;
        private const int warmupFrames = 120; // let the vehicle settle before sampling the ground baseline
        private const bool verbose = false; // diagnostics off: they flooded the log every frame
        private void LateUpdate()
        {
            for (int i = 0; i < meshes.Count; i++)
            {
                var m = meshes[i];
                var h = holders[i];
                if (m == null || h == null)
                    continue;
                float r = radius[i];
                // vertical offset lives on the holder, never on the mesh
                float dy = 0f;
                // ---- automated self test: a known wave proves whether the bones/belt actually respond ----
                if (selfTestDrive && isRoad[i] && Time.time > selfTestStart + 0f) // road wheels only
                {
                    float el = Time.time - selfTestStart; // real seconds: the old accumulator advanced 46x per frame
                    if (el < 4f)
                        dy = 0.35f * Mathf.Sin(el * Mathf.PI * 2f);
                    if (el < 4.2f && Time.time > nextLog2)
                    {
                        nextLog2 = Time.time + 0.5f;
                        float maxDev = 0f;
                        string who = "";
                        foreach (var bs in boneLinks)
                            foreach (var bbb in bs)
                            {
                                if (bbb == null)
                                    continue;
                                float d2 = Mathf.Abs(bbb.localPosition.y - bbb.localPosition.y);
                                if (d2 > maxDev)
                                {
                                    maxDev = d2;
                                    who = bbb.name;
                                }
                            }

                        Bounds total = new Bounds(hull.transform.position, Vector3.zero);
                        bool first = true;
                        foreach (var smrT3 in hull.GetComponentsInChildren<SkinnedMeshRenderer>())
                        {
                            if (smrT3 == null || !smrT3.name.ToLowerInvariant().Contains("track"))
                                continue;
                            if (first)
                            {
                                total = smrT3.bounds;
                                first = false;
                            }
                            else
                                total.Encapsulate(smrT3.bounds);
                        }

                        ModLog.Trace("[SelfTest] t=" + el.ToString("0.00") + " dy=" + dy.ToString("0.000") + " trackBoundsY=" + total.center.y.ToString("0.000") + "/" + total.size.y.ToString("0.000"));
                    }
                }

                if (terrain && isRoad[i])
                {
                    // the 12 wheel transforms sit at the SAME position (the offset lives in the mesh
                    // vertices), so sampling from the transform hit one point for every wheel. Use each
                    // wheel own renderer centre instead - that is what makes the travel independent.
                    var rend0 = m.GetComponent<Renderer>();
                    Vector3 centre = rend0 != null ? rend0.bounds.center : h.TransformPoint(Vector3.zero);
                    Vector3 origin = centre + Vector3.up * groundLift;
                    RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, groundLift + r + travelLimit, ~0, QueryTriggerInteraction.Ignore);
                    float ground = float.NaN, best = float.MaxValue;
                    string hitName = "-";
                    foreach (var hit in hits)
                    {
                        if (hit.collider == null)
                            continue;
                        if (hit.collider.transform.IsChildOf(vehicle))
                            continue;
                        // terrain only: a tank wheel rides the ground, not props, wrecks or other vehicles
                        string cn = hit.collider.GetType().Name.ToLowerInvariant();
                        string ln = LayerMask.LayerToName(hit.collider.gameObject.layer).ToLowerInvariant();
                        bool isTerrain = cn.Contains("terrain") || ln.Contains("terrain") || ln.Contains("ground") || ln.Contains("land");
                        if (!isTerrain)
                            continue;
                        if (hit.distance < best)
                        {
                            best = hit.distance;
                            ground = origin.y - hit.distance;
                            hitName = hit.collider.name;
                        }
                    }

                    if (!float.IsNaN(ground))
                        dy = Mathf.Clamp(ground + r - centre.y, -travelLimit, 0.5f);
                    // the baseline must be sampled AFTER the vehicle has settled on the ground; sampling on
                    // the spawn frame captured a mid-air value and lifted every wheel. warmup handles that.
                    if (!ready)
                    {
                        dy = 0f;
                    }
                    else
                    {
                        // sample the baseline only while the vehicle is at rest: mid-bounce sampling stored a
                        // wrong zero for the front wheels and made them float above the track.
                        bool settled = true;
                        var rb = vehicle.GetComponent<Rigidbody>();
                        if (rb != null)
                            settled = rb.velocity.sqrMagnitude < 0.02f;
                        if (!baseSet[i] && !settled)
                            dy = 0f;
                        if (!baseSet[i] && settled)
                        {
                            dyBase[i] = dy;
                            baseSet[i] = true;
                        }

                        // wheels must never rise above their authored rest pose: the track is a rigid loop,
                        // so upward travel lifts a wheel off the track inner face (the front wheels showed it).
                        // Only compression (downward) is allowed.
                        dy = Mathf.Clamp(dy - dyBase[i], -travelLimit, 0f);
                    }

                    if (verbose && isRoad[i] && !logged[i])
                    {
                        logged[i] = true;
                        ModLog.Trace("[WheelLocalRay] " + m.name + " ground=" + (float.IsNaN(ground) ? "NaN" : ground.ToString("0.000")) + " centreY=" + centre.y.ToString("0.000") + " r=" + r + " dy=" + dy.ToString("0.000") + " hits=" + hits.Length + " terrainHit=" + hitName);
                    }

                    // per-wheel biases removed: the Blender model has every road wheel at the same height
                    // (l_01 17.257 / l_02 17.121 / r_01 17.257 vs others 16.9-17.3), so the front wheels must
                    // not be pushed down. The original float came from sampling the baseline mid-bounce.
                    // smooth the signal and ignore tiny changes: raw ray hits jitter on flat ground
                    smoothed[i] = Mathf.Lerp(smoothed[i], dy, Mathf.Clamp01(Time.deltaTime * 10f));
                    if (Mathf.Abs(smoothed[i] - dy) < 0.003f)
                        smoothed[i] = dy;
                    dy = smoothed[i];
                }

                if (i == 0 && Time.time > nextDriveLog)
                {
                    nextDriveLog = Time.time + 3f;
                    string ds = "";
                    if (i < boneLinks.Count && boneLinks[i] != null)
                        foreach (var db in boneLinks[i])
                        {
                            if (db == null)
                                continue;
                            ds += db.name + " Y=" + db.position.y.ToString("0.000") + " ";
                        }

                    ModLog.Trace("[Drive] dy=" + dy.ToString("0.000") + " restY=" + boneRestY[i].ToString("0.000") + " " + ds);
                }

                if (useGameNodes && i < nodeLinks.Count && nodeLinks[i] != null)
                {
                    // our wheel centre follows the game wheel centre exactly (same quantity on both sides)
                    float nodeDelta = nodeLinks[i].position.y - nodeRestY[i];
                    dy = Mathf.Clamp(nodeDelta, -travelLimit, 0.5f);
                }

                float parentScale = h.parent != null ? Mathf.Abs(h.parent.lossyScale.y) : 1f;
                if (parentScale < 0.0001f)
                    parentScale = 1f;
                h.localPosition = holderRest[i] + new Vector3(0f, dy / parentScale, 0f);
                if (isRoad[i])
                    dbgLast[i] = dy;
                // the mesh itself only spins
                // suspension arms are fixed to the hull: they neither spin nor travel
                if (!isWheel[i])
                {
                    h.localPosition = holderRest[i];
                    continue;
                }

                bool left = m.name.ToLowerInvariant().Contains("_l_");
                float delta = B3ATrackMotion.Degrees(B3ATrackMotion.Speed(vehicle, left), r, Time.deltaTime);
                if (Mathf.Abs(delta) > 0.0001f)
                {
                    var rend = m.GetComponent<Renderer>();
                    Vector3 pivot = rend != null ? rend.bounds.center : m.position;
                    m.RotateAround(pivot, vehicle.right, delta);
                }
            }
        }
    }
}
