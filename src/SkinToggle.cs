using UnityEngine;

namespace B3AMod
{
    internal class SkinToggle : MonoBehaviour
    {
        static bool visible = true;
        void Update()
        {
            if (!Input.GetKeyDown(KeyCode.F8))
                return;
            visible = !visible;
            int n = 0;
            foreach (var name in new[]
            {
                "B3A_ARMOR_SKIN_HULL",
                "B3A_ARMOR_SKIN_TURRET"
            }

            )
            {
                var go = GameObject.Find(name);
                if (go == null)
                    continue;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null)
                        continue;
                    r.enabled = visible;
                    n++;
                }
            }

            ModLog.Info("[SKINTOGGLE] skins " + (visible ? "VISIBLE" : "HIDDEN") + " renderers=" + n + " (F8)");
        }
    }
}
