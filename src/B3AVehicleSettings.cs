using System;
using System.IO;
using Newtonsoft.Json;
using MelonLoader.Utils;

namespace B3AMod
{
    [Serializable]
    internal sealed class B3AVehicleSettings
    {
        public bool sideProtection = false, frontProtection = false, turretRelikt = false;
        public string fieldKontakt = "Off";
        public string engine = "V92S2F_1130", transmission = "Classic_4";
        public string[] help =
        {
            "sideProtection：原有硬质侧裙爆反外增加软包爆反及尾部格栅。frontProtection：替换首上为化石、增加首下接触1。两者独立，可同时开启。",
            "engine：V46_780、V84_840、V92S2_1000、V92S2F_1130；Enhanced_1250、Competition_1500为游戏强化方案，不冒称实车型号。",
            "transmission：Classic_4保留原生传动；Modern_15、Modern_25为约15/25km/h倒车的游戏改进方案，前进挡位保留。实际速度随地形、损伤和载荷变化。",
            "修改对之后生成的本模组载具生效。无效发动机/变速箱名称分别回退V92S2F_1130/Classic_4。"
        };
        internal static B3AVehicleSettings Read() => B3APlayerPreferences.Vehicle();
        internal int Horsepower
        {
            get
            {
                switch (engine)
                {
                    case "V46_780":
                        return 780;
                    case "V84_840":
                        return 840;
                    case "V92S2_1000":
                        return 1000;
                    case "V92S2F_1130":
                        return 1130;
                    case "Enhanced_1250":
                        return 1250;
                    case "Competition_1500":
                        return 1500;
                    default:
                        return 1130;
                }
            }
        }

        internal float ReverseTarget => transmission == "Modern_15" ? 15 : transmission == "Modern_25" ? 25 : 4.2f;

        internal static string NormalizeKontakt(string value)
        {
            switch ((value ?? "Off").Trim().ToLowerInvariant())
            {
                case "light":
                case "40":
                case "轻度":
                case "简易":
                    return "Light";
                case "medium":
                case "60":
                case "中度":
                    return "Medium";
                case "heavy":
                case "64":
                case "100":
                case "重度":
                    return "Heavy";
                default:
                    return "Off";
            }
        }

        internal void Validate()
        {
            fieldKontakt = NormalizeKontakt(fieldKontakt);
            if (engine != "V46_780" && engine != "V84_840" && engine != "V92S2_1000" && engine != "V92S2F_1130" && engine != "Enhanced_1250" && engine != "Competition_1500")
                engine = "V92S2F_1130";
            if (transmission != "Classic_4" && transmission != "Modern_15" && transmission != "Modern_25")
                transmission = "Classic_4";
        }
    }
}
