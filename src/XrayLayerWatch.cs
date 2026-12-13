using System.Collections.Generic;
using UnityEngine;

namespace B3AMod
{
    /// <summary>B3A ALL-446: the existing probes print the STATE (layer, renderer.enabled, AarVisual mode) at one instant, but
    /// they cannot answer "who turned it off" - a value that was switched later looks identical to one that never changed.
    /// This watches layer + enabled every 0.25 s and logs ONLY the transitions, so the moment a piece disappears is
    /// bracketed in time and can be matched against the AAR controller state.
    ///
    /// Read-only: it never writes a layer, a renderer flag or a component.</summary>
    internal class XrayLayerWatch : MonoBehaviour
    {
        struct Sample
        {
            public int layer;
            public bool enabled;
        }

        readonly Dictionary<Renderer, Sample> known = new Dictionary<Renderer, Sample>();
        readonly List<Renderer> watch = new List<Renderer>();
        float next;
        public void Add(Renderer r)
        {
            if (r == null || watch.Contains(r))
                return;
            watch.Add(r);
            known[r] = new Sample
            {
                layer = r.gameObject.layer,
                enabled = r.enabled
            };
        }

        void Update()
        {
            float now = Time.time;
            if (now < next)
                return;
            next = now + 0.25f;
            for (int i = 0; i < watch.Count; i++)
            {
                var r = watch[i];
                if (r == null)
                    continue;
                var s = new Sample
                {
                    layer = r.gameObject.layer,
                    enabled = r.enabled
                };
                if (!known.TryGetValue(r, out var old))
                {
                    known[r] = s;
                    continue;
                }

                if (old.layer == s.layer && old.enabled == s.enabled)
                    continue;
                known[r] = s;
                ModLog.Trace("[XRAYWATCH] " + r.gameObject.name + " layer " + old.layer + " -> " + s.layer + " enabled " + old.enabled + " -> " + s.enabled + " t=" + now.ToString("F2"));
            }
        }
    }
}
