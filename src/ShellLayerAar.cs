using System.Collections.Generic;
using GHPC;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Owns the existing shell renderer list and drives its layers from XrayChanged.
    /// AarVisual captures renderers in Awake; dynamic addition is valid when the renderers already exist.
    /// This shell-specific path is retained while the T-90A/M AAR integration is audited.
    ///
    /// Outside AAR every shell renderer keeps its original layer (8 = hit chain); during AAR they move to
    /// XrayOnlyLayer so the shell gets out of the way and the interior becomes visible.</summary>
    internal static class ShellLayerAar
    {
        static readonly List<Renderer> rs = new List<Renderer>();
        static readonly Dictionary<Renderer, int> orig = new Dictionary<Renderer, int>();
        static bool hooked;
        static MonoBehaviour _host;
        static int censusGeneration;
        internal static System.Collections.IEnumerator CensusNextFrame(bool on, int generation)
        {
            float started = Time.realtimeSinceStartup;
            yield return null; // let every other subscriber finish this frame
            if (generation != censusGeneration)
                yield break;
            XraySizeProbe.Census("eventXray=" + on + " seq=" + generation + " frame+1");
            foreach (float at in new[]
            {
                1f,
                3f,
                8f,
                20f
            }

            )
            {
                float remaining = at - (Time.realtimeSinceStartup - started);
                if (remaining > 0f)
                    yield return new WaitForSecondsRealtime(remaining);
                if (generation != censusGeneration)
                    yield break;
                XraySizeProbe.Census("eventXray=" + on + " seq=" + generation + " elapsed=" + (Time.realtimeSinceStartup - started).ToString("F2") + "s");
            }
        }

        internal static void Add(Renderer r, GHPC.Vehicle.Vehicle owner = null)
        {
            if (r == null)
                return;
            for (int i = rs.Count - 1; i >= 0; i--)
                if (rs[i] == null)
                {
                    orig.Remove(rs[i]);
                    rs.RemoveAt(i);
                }

            if (!orig.ContainsKey(r))
            {
                orig[r] = r.gameObject.layer;
                rs.Add(r);
            }

            if (owner != null)
            {
                var host = owner.GetComponent<ShellCensusHost>();
                if (host == null)
                    host = owner.gameObject.AddComponent<ShellCensusHost>();
                _host = host;
            }
            else if (_host == null)
                _host = r.GetComponentInParent<MonoBehaviour>();
            if (hooked)
                return;
            hooked = true;
            AarController.XrayChanged += HandleXrayChanged;
            ModLog.Info("[SHELLLAYER] hooked to AarController.XrayChanged");
        }

        internal static void HandleXrayChanged(bool on)
        {
            OnXray(on);
            int generation = ++censusGeneration;
            if (ModLog.Verbose && _host != null)
                _host.StartCoroutine(CensusNextFrame(on, generation));
        }

        internal static void OnXray(bool on)
        {
            int n = 0;
            foreach (var r in rs)
            {
                if (r == null)
                    continue;
                r.forceRenderingOff = on; // Hide pixels without moving the collider off Raycast Only.
                n++;
            }

            int first = rs.Count > 0 && rs[0] != null ? rs[0].gameObject.layer : -1;
            ModLog.Info("[SHELLLAYER] xray=" + on + " n=" + n + " firstLayer=" + first + " listSize=" + rs.Count);
        }
    }
}
