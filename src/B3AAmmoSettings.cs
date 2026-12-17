using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json;
using MelonLoader.Utils;

namespace B3AMod
{
    [Serializable]
    internal sealed class B3AAmmoEntry
    {
        public string ammo;
        public int count;
        public B3AAmmoEntry()
        {
        }

        internal B3AAmmoEntry(string a, int n)
        {
            ammo = a;
            count = n;
        }
    }

    [Serializable]
    internal sealed class B3APresetAmmo
    {
        public string apfsds = "3BM60", heat = "3BK29M", he = "3OF26", missile = "9M119M1";
    }

    [Serializable]
    internal sealed class B3AAmmoSettings
    {
        public string mode = "preset";
        public B3APresetAmmo preset = new B3APresetAmmo();
        public B3AAmmoEntry[] custom =
        {
            new B3AAmmoEntry("3BM60", 16),
            new B3AAmmoEntry("3BM42", 6),
            new B3AAmmoEntry("3BK29M", 8),
            new B3AAmmoEntry("3OF26", 8),
            new B3AAmmoEntry("3OF26_AINET", 3),
            new B3AAmmoEntry("9M119M1", 4)
        };
        public float airburstBeforeTargetMeters = 5;
        public string[] help =
        {
            "mode=preset：固定数量 APFSDS22、HEAT8、HE11、导弹4，共45；preset中只替换同类型弹种。",
            "mode=custom：custom里可混装多个弹种，数量为非负整数，总数0–45；超限或无效条目整套退回preset。",
            "APFSDS：3BM60、3BM42、3BM22；HEAT：3BK14M、3BK18M、3BK29M；HE：3OF26、3OF26_AINET；导弹：9M119M、9M119M1。",
            "装弹机容量22，备用容量23，总上限包含膛内弹，不能通过修改文件提高45发上限。",
            "首次生成按多样化分配轮盘；之后不覆盖玩家补弹选择。修改仅对之后生成的本模组载具生效。",
            "3OF26_AINET按当前火控测距设定定时空爆；无有效测距时使用碰炸，不是感应近炸。性能采用游戏近似参数。"
        };
        internal static B3AAmmoSettings Read() => B3APlayerPreferences.Ammo();
        internal static B3AAmmoSettings Read(GHPC.Unit context) => B3AMissionMenu.ForCurrentMission(context, Read());
        internal B3AAmmoEntry[] Resolve(out bool fallback)
        {
            fallback = false;
            var p = preset ?? new B3APresetAmmo();
            string[] selected =
            {
                p.apfsds,
                p.heat,
                p.he,
                p.missile
            };
            string[] defaults =
            {
                "3BM60",
                "3BK29M",
                "3OF26",
                "9M119M1"
            };
            string[] families =
            {
                "APFSDS",
                "HEAT",
                "HE",
                "ATGM"
            };
            int[] counts =
            {
                22,
                8,
                11,
                4
            };
            var normal = new B3AAmmoEntry[4];
            for (int i = 0; i < 4; i++)
            {
                string id = B3AAmmoCatalog.Normalize(selected[i]);
                if (B3AAmmoCatalog.Family(id) != families[i])
                {
                    id = defaults[i];
                    fallback = true;
                }

                normal[i] = new B3AAmmoEntry(id, counts[i]);
            }

            if (string.Equals(mode, "preset", StringComparison.OrdinalIgnoreCase))
                return normal;
            if (!string.Equals(mode, "custom", StringComparison.OrdinalIgnoreCase) || custom == null)
            {
                fallback = true;
                return normal;
            }

            long total = 0;
            var result = new List<B3AAmmoEntry>();
            foreach (var entry in custom)
            {
                if (entry == null || entry.count < 0 || B3AAmmoCatalog.Family(B3AAmmoCatalog.Normalize(entry.ammo)) == null)
                {
                    fallback = true;
                    return normal;
                }

                total += entry.count;
                if (total > 45)
                {
                    fallback = true;
                    return normal;
                }

                if (entry.count > 0)
                    result.Add(new B3AAmmoEntry(B3AAmmoCatalog.Normalize(entry.ammo), entry.count));
            }

            return result.GroupBy(e => e.ammo).Select(g => new B3AAmmoEntry(g.Key, g.Sum(e => e.count))).ToArray();
        }

        // At most22 ready rounds. Seed all selected types before distributing
        // remaining places proportionally; then interleave the physical cassettes.
        internal static List<string> Ready(B3AAmmoEntry[] entries)
        {
            var live = entries.Where(e => e.count > 0).ToArray();
            int total = live.Sum(e => e.count), cap = Math.Min(22, total);
            var assigned = live.Select(e => 1).ToArray();
            while (assigned.Sum() < cap)
            {
                int best = -1;
                double score = double.NegativeInfinity;
                for (int i = 0; i < live.Length; i++)
                    if (assigned[i] < live[i].count)
                    {
                        double deficit = (double)live[i].count * cap / Math.Max(1, total) - assigned[i];
                        if (deficit > score)
                        {
                            score = deficit;
                            best = i;
                        }
                    }

                if (best < 0)
                    break;
                assigned[best]++;
            }

            var result = new List<string>();
            while (assigned.Any(n => n > 0))
                for (int i = 0; i < live.Length; i++)
                    if (assigned[i] > 0)
                    {
                        result.Add(live[i].ammo);
                        assigned[i]--;
                    }

            return result;
        }
    }
}
