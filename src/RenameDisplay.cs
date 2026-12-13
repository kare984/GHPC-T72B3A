using MelonLoader;
using TMPro;
using UnityEngine;

namespace B3AMod
{
    public class RenameDisplay : MonoBehaviour
    {
        private static readonly string[, ] Rules =
        {
            {
                "KPz T-72M1",
                "T-72B3A"
            },
            {
                "KPz T-72B3A",
                "T-72B3A"
            },
            {
                "T-72M1",
                "T-72B3A"
            },
        };
        private float next;
        private int fixedCount;
        private static string Apply(string s)
        {
            if (string.IsNullOrEmpty(s))
                return s;
            for (int r = 0; r < Rules.GetLength(0); r++)
                s = s.Replace(Rules[r, 0], Rules[r, 1]);
            return s;
        }

        private void Update()
        {
            if (Time.time < next)
                return;
            next = Time.time + 0.5f;
            PatchMeta(); // metadata only: the labels themselves are fixed by RenamePatches on write
        }

        /// <summary>UnitPrefabLookupScriptable entry (menu / roster name). Loaded late, so it is polled.</summary>
        private void PatchMeta()
        {
            var lookupType = System.Type.GetType("UnitPrefabLookupScriptable, Assembly-CSharp") ?? System.Type.GetType("GHPC.Mission.Data.UnitPrefabLookupScriptable, Assembly-CSharp");
            if (lookupType == null)
                return;
            var allField = lookupType.GetField("AllUnits");
            if (allField == null)
                return;
            var lookups = Resources.FindObjectsOfTypeAll(lookupType);
            for (int i = 0; i < lookups.Length; i++)
            {
                object lookup = lookups[i];
                if (lookup == null)
                    continue;
                var list = allField.GetValue(lookup) as System.Collections.IList;
                if (list == null)
                    continue;
                for (int k = 0; k < list.Count; k++)
                {
                    object m = list[k];
                    if (m == null)
                        continue;
                    var friendlyF = m.GetType().GetField("FriendlyName");
                    if (friendlyF == null)
                        continue;
                    string before = friendlyF.GetValue(m) as string;
                    string after = Apply(before);
                    if (after == before)
                        continue;
                    friendlyF.SetValue(m, after);
                    if (fixedCount++ < 6)
                        ModLog.Info("[Rename] metadata: \"" + before + "\" -> \"" + after + "\"");
                }
            }
        }

        private void PatchUiText()
        {
            var ui = Resources.FindObjectsOfTypeAll<TextMeshProUGUI>();
            for (int i = 0; i < ui.Length; i++)
            {
                var t = ui[i];
                if (t == null)
                    continue;
                string after = Apply(t.text);
                if (after == t.text)
                    continue;
                t.text = after;
            }

            var legacy = Resources.FindObjectsOfTypeAll<UnityEngine.UI.Text>();
            for (int i = 0; i < legacy.Length; i++)
            {
                var t = legacy[i];
                if (t == null)
                    continue;
                string after = Apply(t.text);
                if (after == t.text)
                    continue;
                t.text = after;
            }
        }

        /// <summary>The hull label is a world-space TMP object, not UI: it needs its own pass.</summary>
        private void PatchWorldText()
        {
            var world = Resources.FindObjectsOfTypeAll<TextMeshPro>();
            for (int i = 0; i < world.Length; i++)
            {
                var t = world[i];
                if (t == null)
                    continue;
                string after = Apply(t.text);
                if (after == t.text)
                    continue;
                t.text = after;
                if (fixedCount++ < 6)
                    ModLog.Info("[Rename] hull label: " + after);
            }
        }
    }
}
