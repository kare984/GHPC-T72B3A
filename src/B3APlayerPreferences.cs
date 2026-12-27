using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using MelonLoader;
using MelonLoader.Utils;
using Newtonsoft.Json;

namespace B3AMod
{
    // The only live player settings source. JSON is read once for migration only.
    internal static class B3APlayerPreferences
    {
        static MelonPreferences_Category category;
        static MelonPreferences_Entry<bool> fullInterior;
        static readonly Dictionary<string, MelonPreferences_Entry> entries = new Dictionary<string, MelonPreferences_Entry>();
        static readonly string[] ammoIds =
        {
            "3BM60",
            "3BM42",
            "3BM22",
            "3BK14M",
            "3BK18M",
            "3BK29M",
            "3OF26",
            "3OF26_AINET",
            "9M119M",
            "9M119M1"
        };
        internal static string FilePath => Path.Combine(MelonEnvironment.UserDataDirectory, "MelonPreferences.cfg");

        static T Legacy<T>(string name, T fallback)
        {
            try
            {
                var path = Path.Combine(MelonEnvironment.UserDataDirectory, name);
                return File.Exists(path) ? JsonConvert.DeserializeObject<T>(File.ReadAllText(path)) : fallback;
            }
            catch (Exception e)
            {
                ModLog.Info("[B3A_CONFIG] legacy import ignored: " + e.Message);
                return fallback;
            }
        }

        static void Add<T>(string key, T value, string comment)
        {
            var e = category.CreateEntry(key, value, description: comment);
            entries.Add(key, e);
        }

        static T Get<T>(string key) => ((MelonPreferences_Entry<T>)entries[key]).Value;
        internal static void Initialize()
        {
            if (category != null)
                return;
            bool migrated = File.Exists(FilePath) && System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(FilePath), @"(?m)^[ \t]*\[[""']?T-72B3A[""']?\]");
            var a = migrated ? new B3AAmmoSettings() : Legacy("T72B3A_Ammo.json", new B3AAmmoSettings()) ?? new B3AAmmoSettings();
            var v = migrated ? new B3AVehicleSettings() : Legacy("T72B3A_Vehicle.json", new B3AVehicleSettings()) ?? new B3AVehicleSettings();
            v.Validate();
            var p = migrated ? new ArenaMSettings() : Legacy("T72B3A_ArenaM.json", new ArenaMSettings()) ?? new ArenaMSettings();
            try
            {
                p.Validate();
            }
            catch
            {
                p = new ArenaMSettings();
            }

            category = MelonPreferences.CreateCategory("T-72B3A");
            // Remove obsolete geometry/debug entries, keeping their accepted internal values.
            foreach (var key in FixedSettingsCategory.LegacyKeys)
                category.DeleteEntry(key);
            var preset = a.preset ?? new B3APresetAmmo();
            Add("Ammo Mode", a.mode, "preset 或 custom。仅影响新生成载具；总上限45发，首次轮盘22发多样化分配，之后补弹由玩家选择。");
            Add("Preset APFSDS", preset.apfsds, "preset配弹：穿甲22发。可选3BM60、3BM42、3BM22。");
            Add("Preset HEAT", preset.heat, "preset配弹：破甲8发。可选3BK14M、3BK18M、3BK29M。");
            Add("Preset HE", preset.he, "preset配弹：榴弹11发。可选3OF26、3OF26_AINET（测距定时空爆）。");
            Add("Preset ATGM", preset.missile, "preset配弹：导弹4发。可选9M119M、9M119M1。");
            bool invalid;
            a.Resolve(out invalid);
            if (invalid && string.Equals(a.mode, "custom", StringComparison.OrdinalIgnoreCase))
            {
                ((MelonPreferences_Entry<string>)entries["Ammo Mode"]).Value = "preset";
                a.custom = new B3AAmmoSettings().custom;
            }

            foreach (string id in ammoIds)
            {
                int count = (a.custom ?? new B3AAmmoEntry[0]).Where(x => x != null && B3AAmmoCatalog.Normalize(x.ammo) == id).Sum(x => Math.Max(0, x.count));
                Add("Custom " + id, count, "custom模式下的发数，非负整数；全部弹种合计0–45，非法配弹整套回退preset。");
            }

            Add("Ainet Airburst Before Target (m)", a.airburstBeforeTargetMeters, "定时空爆提前目标距离（米）；无有效测距时碰炸。");
            Add("Arena Panel Style", "Panel", "竞技场仪表可选 Panel 面板、Dial 圆盘或 Off 隐藏。");
            Add("Arena Panel Language", "ZH", "竞技场面板语言可选 ZH、EN、RU。");
            Add("Arena Enabled", p.enabled, "竞技场启用。有效修改保存后约2秒生效；非法参数保留上次有效值。");
            Add("Arena Effects", p.effects, "竞技场拦截特效。");
            Add("Arena Speed Mode", p.mode, "Range 或 Bands，互斥；仅选中的速度方案生效。");
            Add("Arena Minimum Speed (m/s)", p.minimumSpeed, "Range模式最小拦截速度，m/s。");
            Add("Arena Maximum Speed (m/s)", p.maximumSpeed, "Range模式最大拦截速度，m/s。");
            Add("Arena Horizontal Half Angle (deg)", p.horizontalHalfAngle, "每发拦截弹固定方位左右半角，度。");
            Add("Arena Vertical Half Angle (deg)", p.verticalHalfAngle, "垂直防护半角，度。");
            Add("Arena Vertical Center Elevation (deg)", p.verticalCenterElevation, "垂直防护中心仰角，度；上下边界必须位于-90至90度。");
            Add("Arena Detection Radius (m)", p.detectionRadius, "探测半径，米；不得小于拦截半径。");
            Add("Arena Intercept Radius (m)", p.interceptRadius, "拦截半径，米，范围3–100。");
            Add("Arena Maximum Miss Distance (m)", p.maximumMissDistance, "威胁弹道与载具的最大脱靶距离，米。");
            Add("Arena Minimum Caliber (mm)", p.minimumCaliberMm, "威胁筛选的最小等效口径，毫米。");
            for (int i = 0; i < 3; i++)
            {
                var b = p.bands != null && p.bands.Length == 3 ? p.bands[i] : new ArenaMSettings().bands[i];
                string key = "Arena Band " + (i + 1);
                Add(key + " Minimum (m/s)", b.minimum, "Bands模式：本档速度下限（包含）。");
                Add(key + " Maximum (m/s)", b.maximum, "本档速度上限；仅最后一档包含上限。三档不能重叠。");
                Add(key + " Chance (%)", b.chancePercent, "本档拦截概率，0–100。");
            }

            Add("Mission T-72 Replacement Chance (%)", 0, "任务中每辆原版T-72M/T-72M1独立抽取一次：0不替换，100全部替换，50各有一半概率。展示关卡保留原车，额外独立生成T-72B3A。仅影响之后生成的载具或新进入的任务。");
            Add("Full X-Ray Interior", true, "本车驾驶时按 X 光键，true 显示完整内构，false 仅显示弹药。保留其他载具和战后回放的显示设置。");
            fullInterior = (MelonPreferences_Entry<bool>)entries["Full X-Ray Interior"];
            Add("Winter Camouflage Net", true, "雪地灰白伪装网。沿用现有样式、覆盖和惯性设置。关闭后雪地不挂网。");
            Add("Winter Paint", true, "雪地使用斑驳灰白冬季涂装。关闭后保留原车绿漆。");
            Add("Summer Camouflage Net", true, "春夏伪装网，仅作外观装饰。更改后对新生成的载具生效。");
            Add("Net Style", "Leaf", "Leaf 镂空网，Cloak 披风。更改后对新生成的载具生效。");
            Add("Net Coverage", "High", "伪装网覆盖范围：Light 轻度，Standard 标准，High 高覆盖。更改后对新生成的载具生效。");
            Add("Net Inertia", true, "车辆起步、制动和转向时网边的惯性摆动。关闭后仍保留开火及附近冲击特效。");
            Add("Side Protection Kit", v.sideProtection, "侧裙外加软包化石及侧后/车尾格栅；保留硬质内层。与前部套件独立，可同时开启；仅影响新生成载具。");
            Add("Turret Front Relikt", v.turretRelikt, "新生成载具使用炮塔正面化石套件。关闭时保留接触五，顶甲及车体套件独立。");
            Add("Front Protection Kit", v.frontProtection, "首上化石及首下接触1套件；仅影响新生成载具。");
            Add("Field Kontakt-1 Kit", v.fieldKontakt, "独立接触一补强：Off 关闭、Light 轻度、Medium 中度、Heavy 重度。炮塔标注处在三档中共同安装；车体按完整安装排增加，保留原车装甲与APS净空。旧数字40/60/64/100仍作兼容别名。可与侧裙/前部改装同时开启。仅影响新生成载具。");
            Add("Engine", v.engine, "可选V46_780、V84_840、V92S2_1000、V92S2F_1130；Enhanced_1250、Competition_1500为游戏强化方案。仅影响新生成载具。");
            Add("Transmission", v.transmission, "Classic_4原生传动；Modern_15、Modern_25为约15/25km/h倒车的游戏改进方案。仅影响新生成载具。");
            Add("Laser Warning Enabled", true, "启用激光照射告警。游戏扩展：360度来向、照射保持与多源告警；不自动发射烟幕。");
            Add("Laser Warning Sound", true, "玩家当前载具的激光告警提示音。");
            Add("Laser Warning Language", "ZH", "激光告警面板语言 / Language / Язык: ZH 中文, EN English, RU Русский。");
            Add("FCS Panel Enabled", true, "瞄具显示实际测距、弹种、装填状态与热像预锁定提示。");
            Add("FCS Panel Language", "ZH", "火控面板语言 / Language / Язык: ZH 中文, EN English, RU Русский。");
            Add("Turret Azimuth Enabled", true, "炮镜显示炮塔相对车体方向仪表。");
            Add(CommanderKeys.View, CommanderKeys.ViewDefault, CommanderKeys.ViewHint);
            Add(CommanderKeys.Control, CommanderKeys.ControlDefault, CommanderKeys.ControlHint);
            Add("Commander Sight Language", "FCS", "车长镜内语言 / Commander / Командир. FCS 跟随火控面板，ZH 中文，EN English，RU Русский。");
            Add("Turret Azimuth Language", "ZH", "炮塔方向仪表语言 / Language / Язык: ZH 中文, EN English, RU Русский。");
            category.SaveToFile(false);
        }

        internal static int MissionReplacementChance()
        {
            Initialize();
            return Math.Max(0, Math.Min(100, Get<int>("Mission T-72 Replacement Chance (%)")));
        }

        internal static bool InstrumentEnabled(string key)
        {
            Initialize();
            return Get<bool>(key);
        }

        internal static bool FullXrayInterior => fullInterior?.Value ?? true;
        internal static bool WinterPaintEnabled => Get<bool>("Winter Paint");
        internal static bool WinterNetEnabled => Get<bool>("Winter Camouflage Net");
        internal static bool SummerNetEnabled => Get<bool>("Summer Camouflage Net");
        internal static string NetStyle => Get<string>("Net Style");
        internal static bool NetInertia => Get<bool>("Net Inertia");
        internal static string NetCoverage => Get<string>("Net Coverage");

        internal static string ArenaStyle()
        {
            Initialize();
            return (Get<string>("Arena Panel Style") ?? "Panel").Trim().ToLowerInvariant();
        }

        internal static CommanderKeys.Pair CommanderBinding =>
            CommanderKeys.Get(Get<string>(CommanderKeys.View), Get<string>(CommanderKeys.Control));

        internal static string CommanderLanguage()
        {
            Initialize();
            string lang = (Get<string>("Commander Sight Language") ?? "").Trim();
            if (lang.Length == 0 || lang.Equals("FCS", StringComparison.OrdinalIgnoreCase))
                return InstrumentLanguage("FCS Panel Language");
            return B3AInstrumentHud.Language(lang);
        }

        internal static string InstrumentLanguage(string key)
        {
            Initialize();
            return B3AInstrumentHud.Language(Get<string>(key));
        }

        internal static B3AAmmoSettings Ammo()
        {
            Initialize();
            return new B3AAmmoSettings
            {
                mode = Get<string>("Ammo Mode"),
                preset = new B3APresetAmmo
                {
                    apfsds = Get<string>("Preset APFSDS"),
                    heat = Get<string>("Preset HEAT"),
                    he = Get<string>("Preset HE"),
                    missile = Get<string>("Preset ATGM")
                },
                custom = ammoIds.Select(id => new B3AAmmoEntry(id, Get<int>("Custom " + id))).ToArray(),
                airburstBeforeTargetMeters = Get<float>("Ainet Airburst Before Target (m)")
            };
        }

        internal static B3AVehicleSettings Vehicle()
        {
            Initialize();
            var v = new B3AVehicleSettings
            {
                sideProtection = Get<bool>("Side Protection Kit"),
                frontProtection = Get<bool>("Front Protection Kit"),
                turretRelikt = Get<bool>("Turret Front Relikt"),
                fieldKontakt = Get<string>("Field Kontakt-1 Kit"),
                engine = Get<string>("Engine"),
                transmission = Get<string>("Transmission")
            };
            v.Validate();
            return v;
        }

        internal static ArenaMSettings Arena()
        {
            Initialize();
            var p = new ArenaMSettings
            {
                enabled = Get<bool>("Arena Enabled"),
                effects = Get<bool>("Arena Effects"),
                mode = Get<string>("Arena Speed Mode"),
                minimumSpeed = Get<float>("Arena Minimum Speed (m/s)"),
                maximumSpeed = Get<float>("Arena Maximum Speed (m/s)"),
                horizontalHalfAngle = Get<float>("Arena Horizontal Half Angle (deg)"),
                verticalHalfAngle = Get<float>("Arena Vertical Half Angle (deg)"),
                verticalCenterElevation = Get<float>("Arena Vertical Center Elevation (deg)"),
                detectionRadius = Get<float>("Arena Detection Radius (m)"),
                interceptRadius = Get<float>("Arena Intercept Radius (m)"),
                maximumMissDistance = Get<float>("Arena Maximum Miss Distance (m)"),
                minimumCaliberMm = Get<float>("Arena Minimum Caliber (mm)")
            };
            for (int i = 0; i < 3; i++)
            {
                string k = "Arena Band " + (i + 1);
                p.bands[i] = new ArenaSpeedBand(Get<float>(k + " Minimum (m/s)"), Get<float>(k + " Maximum (m/s)"), Get<float>(k + " Chance (%)"));
            }

            p.Validate();
            return p;
        }
    }
}
