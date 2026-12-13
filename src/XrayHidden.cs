using UnityEngine;

namespace B3AMod
{
    internal class XrayHidden : MonoBehaviour
    {
        Renderer[] renderers;
        System.Reflection.PropertyInfo prop;
        System.Reflection.FieldInfo field;
        bool resolved;
        void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>(true);
        }

        void LateUpdate()
        {
            if (!resolved)
                Resolve();
            bool xray = false;
            try
            {
                if (prop != null)
                    xray = (bool)prop.GetValue(null, null);
                else if (field != null)
                    xray = (bool)field.GetValue(null);
            }
            catch
            {
                xray = false;
            }

            Set(!xray);
        }

        void Resolve()
        {
            resolved = true;
            foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
            {
                var ct = asm.GetType("GHPC.AarController");
                if (ct == null)
                    continue;
                const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
                prop = ct.GetProperty("ShowXray", F);
                field = ct.GetField("ShowXray", F);
                break;
            }
        }

        void Set(bool on)
        {
            if (renderers == null)
                return;
            for (int i = 0; i < renderers.Length; i++)
                if (renderers[i] != null && renderers[i].enabled != on)
                    renderers[i].enabled = on;
        }
    }
}
