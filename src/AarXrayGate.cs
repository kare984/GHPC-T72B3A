using GHPC;
using UnityEngine;

namespace B3AMod
{
    /// <summary>Gate display-only renderers with the game's public, current AAR state.</summary>
    internal class AarXrayGate : MonoBehaviour
    {
        Renderer[] renderers;
        bool logged;
        internal static bool LastXray => AarController.ShowXray;
        internal static bool LastInAar => AarController.InAar;

        void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>(true);
            Apply();
        }

        void LateUpdate()
        {
            Apply();
        }

        void Apply()
        {
            bool xray = AarController.ShowXray;
            bool inAar = AarController.InAar;
            bool show = xray; // Supports the installed live-driving XrayInterior mod as well as AAR.
            if (!logged)
            {
                logged = true;
                ModLog.Info("[XRAYGATE] attached to " + gameObject.name + " renderers=" + renderers.Length + " xray=" + xray + " inAar=" + inAar + " source=public-api");
            }

            foreach (var r in renderers)
                if (r != null && r.enabled != show)
                    r.enabled = show;
        }
    }
}
