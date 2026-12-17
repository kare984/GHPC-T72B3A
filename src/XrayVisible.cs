using UnityEngine;

namespace B3AMod
{
    internal class XrayVisible : MonoBehaviour
    {
        Renderer[] renderers;
        System.Reflection.PropertyInfo prop;
        System.Reflection.FieldInfo field;
        bool resolved;
        bool broken;
        void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>(true);
            Set(false);
        }

        void LateUpdate()
        {
            bool on = true;
            if (!broken)
            {
                if (!resolved)
                    Resolve();
                try
                {
                    if (prop != null)
                        on = (bool)prop.GetValue(null, null);
                    else if (field != null)
                        on = (bool)field.GetValue(null);
                    else
                        on = true;
                }
                catch
                {
                    broken = true;
                    on = true;
                }
            }

            Set(on && B3AXrayDisplay.Full);
        }

        void Resolve()
        {
            resolved = true;
            foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
            {
                var ct = asm.GetType("GHPC.AarController");
                if (ct == null)
                    continue;
                prop = ct.GetProperty("ShowXray", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                field = ct.GetField("ShowXray", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                break;
            }
        }

        void Set(bool on)
        {
            if (renderers == null)
                return;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null)
                    continue;
                if (renderers[i].enabled != on)
                    renderers[i].enabled = on;
            }
        }
    }
}
