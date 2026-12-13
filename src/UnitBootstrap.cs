using System.Collections;
using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Registers the T-72B3A unit as soon as the lookup asset exists, instead of waiting for a particular menu.
    ///
    /// The proving-ground Tab list is built from its own code path, so hooking menus was unreliable. Polling the shared
    /// ScriptableObject once at start-up means every list - Tab, mission editor, customizer - already contains the unit.
    /// </summary>
    public class UnitRegistrationBootstrap : MonoBehaviour
    {
        void Start()
        {
            StartCoroutine(Loop());
        }

        IEnumerator Loop()
        {
            while (true)
            {
                B3AUnitRegistry.EnsureRegistered();
                // Fast initial discovery, then a low-frequency fallback for scene changes.
                yield return new WaitForSeconds(Time.timeSinceLevelLoad < 5f ? 0.5f : 5f);
            }
        }
    }

    internal static class UnitBootstrapInstaller
    {
        static GameObject host;
        internal static void Run()
        {
            if (host != null)
                return;
            host = new GameObject("B3A_UNIT_BOOTSTRAP");
            Object.DontDestroyOnLoad(host);
            host.AddComponent<UnitRegistrationBootstrap>();
        }
    }
}
