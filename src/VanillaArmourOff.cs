using System.Collections;
using GHPC;
using GHPC.Vehicle;
using UnityEngine;

namespace B3AMod
{
    /// <summary>
    /// Switches EVERY vanilla armour volume on our vehicle off, whatever it is called.
    ///
    /// Disabling only ARM_* removed "hull front lower" but the hit report then fell through to a second family of
    /// vanilla pieces (upper front plate / applique / fibreglass laminate). Those carry UniformArmor or VariableArmor
    /// and no UniformArmorInfo, which is exactly how our own pieces are distinguishable.
    /// </summary>
    public class VanillaArmourOff : MonoBehaviour
    {
        public Vehicle vehicle;
        void Start()
        {
            StartCoroutine(Work());
        }

        IEnumerator Work()
        {
            int last = -1;
            for (int i = 0; i < 6; i++)
            {
                yield return new WaitForSeconds(1f);
                if (vehicle == null)
                    yield break;
                int found = 0, off = 0;
                var names = new System.Text.StringBuilder();
                foreach (var c in vehicle.GetComponentsInChildren<Collider>(true))
                {
                    if (c == null)
                        continue;
                    if (c.GetComponent<UniformArmorInfo>() != null)
                        continue; // ours
                    bool isArmour = c.GetComponent<UniformArmor>() != null || c.GetComponent<VariableArmor>() != null;
                    if (!isArmour)
                        continue;
                    found++;
                    c.enabled = false; // force it every frame: the game re-enables these during initialisation
                    off++;
                    if (names.Length < 600)
                        names.Append(c.transform.name).Append(';');
                }

                if (found != last)
                {
                    last = found;
                    ModLog.Info("[OFF3] t=" + i + "s armourColliders=" + found + " offNow=" + off + " : " + names.ToString());
                }
            }
        }
    }

    internal static class VanillaArmourOffInstaller
    {
        internal static void Run(Vehicle vic)
        {
            var host = new GameObject("B3A_VANILLA_OFF");
            Object.DontDestroyOnLoad(host);
            var s = host.AddComponent<VanillaArmourOff>();
            s.vehicle = vic;
        }
    }
}
