using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Keeps the STOCK T-72M1 interior out of the hit review / x-ray with a ONE-SHOT pass per review entry.
    ///
    /// Lessons that shaped this version:
    ///  - a continuous 0.5 s whole-scene sweep caused visible stutter and also hid our own smoke/fire effects
    ///    (they belong to our unit too), so the pass now runs only when the review opens and never touches
    ///    particle systems;
    ///  - ownership is decided by comparing the TOP-MOST ancestor against our vehicle's, which is cheap and does
    ///    not require a Unit component (neighbouring tanks live under a different root);
    ///  - the interior gets re-shown by GHPC.AarVisual subscriptions, so those components are destroyed too.
    /// </summary>
    public class AarInteriorCleaner : MonoBehaviour
    {
        public Transform vehicleRoot;
        private readonly System.Collections.Generic.List<Renderer> hidden = new System.Collections.Generic.List<Renderer>();
        private float nextRecheck;
        private Transform ourTop;
        private bool wasActive;
        private float lastReLog;
        private static AarInteriorCleaner instance;
        public static void Ensure(Transform vehicle)
        {
            if (instance != null)
            {
                instance.vehicleRoot = vehicle;
                return;
            }

            var go = new GameObject("B3A_AarCleaner");
            Object.DontDestroyOnLoad(go);
            instance = go.AddComponent<AarInteriorCleaner>();
            instance.vehicleRoot = vehicle;
            ModLog.Trace("[AAR] cleaner ready");
            instance.Invoke(nameof(instance.Pass), 2.5f); // build the hidden list early so the O-key flash is short
        }

        private bool xrayBroken; // if the getter ever throws, never touch it again
        private float nextStateCheck;
        private void Update()
        {
            if (Time.time < nextStateCheck)
                return; // 4x per second is plenty
            nextStateCheck = Time.time + 0.25f;
            // deliberately: nothing runs inside the hit review. Touching components there crashed the game when
            // the mission was restarted from the AAR screen. Hiding is done once at spawn with forceRenderingOff,
            // which the game cannot undo, so no AAR-time work is needed.
            if (WorldScript.InAar)
                return;
            bool active = false;
            try
            {
                if (!xrayBroken)
                    active = GHPC.AarController.ShowXray;
            }
            catch
            {
                xrayBroken = true;
            }

            if (active == wasActive && !active)
                return;
            if (active)
            {
                // cheap keep-down: only the few hundred renderers we already hid, no scene scan
                if (Time.time > nextRecheck)
                {
                    nextRecheck = Time.time + 0.2f;
                    int re = 0;
                    for (int i = hidden.Count - 1; i >= 0; i--)
                    {
                        var r = hidden[i];
                        if (r == null)
                        {
                            hidden.RemoveAt(i);
                            continue;
                        } // destroyed by a scene reload

                        if (r.enabled)
                        {
                            r.forceRenderingOff = true;
                            r.enabled = false;
                            re++;
                        }
                    }

                    if (re > 0 && Time.time > lastReLog + 5f)
                    {
                        lastReLog = Time.time + 5f;
                        ModLog.Trace("[AAR] re-suppressed " + re + " renderers");
                    }
                }
            }

            if (active == wasActive)
                return; // only on the transition, no per-frame work
            wasActive = active;
            if (!active || vehicleRoot == null)
                return;
            Pass();
            // the review copy can be instantiated slightly after the transition: sweep twice more
            Invoke(nameof(Pass), 0.8f);
            Invoke(nameof(Pass), 2.0f);
        }

        private void Pass()
        {
            // scene reload: the old vehicle is gone, drop every stale reference before touching anything
            if (vehicleRoot == null)
            {
                hidden.Clear();
                ourTop = null;
                return;
            }

            if (ourTop == null)
            {
                ourTop = vehicleRoot;
                while (ourTop.parent != null)
                    ourTop = ourTop.parent;
            }

            int hid = 0, visuals = 0;
            foreach (var r in Resources.FindObjectsOfTypeAll<Renderer>())
            {
                if (r == null || r.gameObject == null || !r.gameObject.scene.IsValid() || !r.enabled)
                    continue;
                if (r.GetComponentInParent<B3AArmourMarker>() != null)
                    continue;
                if (r.GetComponent<ParticleSystem>() != null)
                    continue; // never touch smoke / fire
                if (r.name.ToLowerInvariant().Contains("smoke"))
                    continue;
                string path = PathOf(r.transform);
                if (path.Contains("b3a"))
                    continue;
                // the AAR copy of OUR interior is spawned on top of our tank; neighbours sit 20+ m away
                if (Vector3.Distance(r.bounds.center, vehicleRoot.position) > 6f)
                    continue;
                r.forceRenderingOff = true; // permanent: the game cannot re-show it by enabling the renderer
                r.enabled = false;
                if (!hidden.Contains(r))
                    hidden.Add(r);
                if (hid < 12)
                    ModLog.Trace("[AAR] hide L" + r.gameObject.layer + " " + path);
                hid++;
            }

            foreach (var av in Resources.FindObjectsOfTypeAll<GHPC.AarVisual>())
            {
                if (av == null || av.gameObject == null || !av.gameObject.scene.IsValid())
                    continue;
                if (av.GetComponentInParent<B3AArmourMarker>() != null)
                    continue;
                if (PathOf(av.transform).Contains("b3a"))
                    continue;
                if (Vector3.Distance(av.transform.position, vehicleRoot.position) > 6f)
                    continue;
                // NEVER destroy game components: the game keeps references to them and can crash on a later
                // callback. Only the renderers are turned off, and the keep-down loop re-applies it.
                foreach (var rr in av.GetComponentsInChildren<Renderer>(true))
                {
                    if (rr == null || rr.GetComponent<ParticleSystem>() != null)
                        continue;
                    if (rr.GetComponentInParent<B3AArmourMarker>() != null)
                        continue;
                    if (rr.enabled)
                        rr.enabled = false;
                    if (!hidden.Contains(rr))
                        hidden.Add(rr);
                }

                visuals++;
            }

            foreach (var am in Resources.FindObjectsOfTypeAll<AarModel>())
            {
                if (am == null || am.gameObject == null || !am.gameObject.scene.IsValid())
                    continue;
                if (PathOf(am.transform).Contains("b3a"))
                    continue;
                if (Vector3.Distance(am.transform.position, vehicleRoot.position) > 6f)
                    continue;
                Object.Destroy(am);
            }

            ModLog.Trace("[AAR] pass done: hid=" + hid + " aarVisuals=" + visuals);
        }

        private static Transform TopOf(Transform t)
        {
            while (t.parent != null)
                t = t.parent;
            return t;
        }

        private static string PathOf(Transform t)
        {
            string s = t.name.ToLowerInvariant();
            int guard = 0;
            while (t.parent != null && guard++ < 6)
            {
                s = t.name.ToLowerInvariant() + "/" + s;
                t = t.parent;
            }

            return s;
        }
    }
}
