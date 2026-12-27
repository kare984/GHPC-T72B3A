# T-72B3A 载具模组 · Gunner, HEAT, PC!

[English](README.md) · [下载 v0.2.42](https://github.com/kare984/GHPC-T72B3A/releases/download/v0.2.42/T-72B3A-0.2.42-full.zip) · [版本说明](CHANGELOG.md) · [问题反馈](https://github.com/kare984/GHPC-T72B3A/issues)

**已含共存插件**　把完整包里的 `Mods` 和 `Plugins` 一起解压到 `GHPC.exe` 所在的 `Bin`。随包附带 [GHPC Mod Bridge 0.1.0](https://github.com/kare984/GHPC-Mod-Bridge/releases/tag/v0.1.0)，无需另下。已装同版或更新版插件时，只更新 `Mods` 即可。

**T-72B3A** 为《Gunner, HEAT, PC!》（GHPC）新增了一辆可独立选择和驾驶的载具。模组由 **KARE** 出于个人游玩需求开发，包含重构的整车模型、可在内构视图中查看的内部组件、Sosna-U 昼间与热成像瞄具，以及自制的激光照射告警和竞技场-M 仪表。

玩家可在载具选择界面直接选择 T-72B3A。展示关卡会保留原有车辆，场地允许时在 T-80B 或 T-72M1 附近增加一辆 T-72B3A。**任务替换功能默认关闭。**

[![T-72B3A 春夏伪装网，点击查看 4K 实拍](docs/images/b3a-summer.png)](https://raw.githubusercontent.com/kare984/GHPC-T72B3A/v0.2.42/docs/images/b3a-summer-4k.png)

*点击春夏或雪地实拍图，可查看 3840 × 2160 的 PNG 原图。*

| 靶场射击 | 内构视图 |
| :---: | :---: |
| [![T-72B3A 在靶场开火的瞬间](docs/images/firing.jpg)](docs/images/firing.jpg) | [![开启内构视图后的 T-72B3A](docs/images/xray.jpg)](docs/images/xray.jpg) |

按 C 使用 1A40 副镜，热成像视角下按 X 切换目标锁定。完整变更见[版本说明](CHANGELOG.md)。

## 车长观察与接管

车长窗设在模型红外灯下方，初始朝后。按主键盘逗号 `,` 进出，转动视角时只有车长塔随动。转向前方就能看到主炮和炮塔前部。按 `T` 切换日光与热像，在普通舱口按 `T` 也可直接打开车长热像。

- **橙灯亮**　仅观察，可以转动视角和变倍。主炮由炮手控制。
- **绿灯亮**　选中主炮后按主键盘句号 `.` 接管。此时可以测距和开火，热像下按 `X` 锁定或解除。再按 `.` 交还。切换通道时保留接管，退出车长窗时交还。
- **红灯亮**　当前无法接管。查看已选择的武器和乘员状态。

激光告警仪位于镜框右侧，左侧依次为接管指示、炮塔方位和装填状态。两键可在下方配置中分别修改，使用不同的 Unity KeyCode 并保留 `T`。

| 车长日光 | 车长热像 |
| :---: | :---: |
| [![车长日光](docs/images/b3a-command.jpg)](docs/images/b3a-command.jpg) | [![车长热像](docs/images/b3a-control.jpg)](docs/images/b3a-control.jpg) |

## 舱口、车顶机枪与季节外观

- 在普通舱口或第三人称视角下按 `F` 选中 **6P50 Kord**。按住平滑瞄准键（默认鼠标右键）并移动鼠标可转动枪架，松开后可独立观察。
- 枪架无稳定器，按 `Shift` 使用 **K-10T**，供弹 50 + 500。同座圈的红外灯随枪架水平转动，内构中的机枪也随外部组件运动。
- 车体和炮塔保留底色，在雪地覆盖斑驳的白灰涂装。炮塔顶部和相邻网片衔接，为舱盖、抛壳口、激光告警器、APS 雷达和拦截弹发射口留出空间。
- `[T-72B3A]` 下的 `Summer Camouflage Net`、`Winter Camouflage Net` 和 `Winter Paint` 分别控制春夏网、雪地网和冬季涂装，默认均为 `true`。关闭冬季涂装仍保留雪地材质修正。

[![雪地训练场中的 T-72B3A，挂冬季伪装网](docs/images/b3a-winter.png)](https://raw.githubusercontent.com/kare984/GHPC-T72B3A/v0.2.42/docs/images/b3a-winter-4k.png)

**可单独更新或卸载**　共存插件仍由 [GHPC Mod Bridge](https://github.com/kare984/GHPC-Mod-Bridge) 独立维护，无需安装 T-72。B3A 也可单独使用，或与 [T-72B 1985/1989](https://github.com/kare984/GHPC-T-72B-1985-1989) 同时安装。只需要载具时，仅合并 `Mods`。

## 分划照明

- 松树-U 日镜、1A40 副镜和车顶 K-10T 可分别开关分划照明。按 `C` 切换副镜，回到主镜时保留原来的照明状态。热像极性和仪表亮度不受影响。
- 继续优先读取 `Mods/T72B3A/Sights` 下的自定义文件。外置分划缺失或无法解析时，模组会读取内置的同款松树-U 或 1A40 分划。
- 在当前瞄具中按 **分划照明**（`Reticle Illumination`，默认 `I`）切换黑色和亮红色分划。夜间默认点亮，白天默认关闭。各瞄具独立记忆开关状态，按键跟随游戏设置。

## 竞技场-M

竞技场-M 拦截时显示短暂的空爆、火星和烟雾，进入战后回放时清理临时特效。

12 枚拦截弹的外观为哑光灰橄榄色。X 光配色、携弹量和拦截设置保持原样。

| 成功拦截 | 拦截弹近景 |
| :---: | :---: |
| [![成功拦截](docs/images/arena-airburst.jpg)](docs/images/arena-airburst.jpg) | [![拦截弹近景](docs/images/arena-load.jpg)](docs/images/arena-load.jpg) |

## 安装

**通过 GHPC 模组管理器安装**　管理器只安装 `Mods` 下的载具文件。如需共存插件，另将 [GHPC Mod Bridge](https://github.com/kare984/GHPC-Mod-Bridge) 装到 `Plugins`，只保留一份。

测试环境为 Windows x64、GHPC `0.1.0-alpha+20261222` 和 MelonLoader `0.7.1 Open-Beta`。

1. 为 GHPC 安装 [MelonLoader](https://github.com/LavaGang/MelonLoader/releases)，然后退出游戏。
2. 打开 [Releases](https://github.com/kare984/GHPC-T72B3A/releases/tag/v0.2.42)，在 **Assets** 下下载 **`T-72B3A-0.2.42-full.zip`**。GitHub 自动生成的 `Source code` 压缩包不含完整运行资源。
3. 将 `Mods` 和 `Plugins` 两个文件夹合并到 `Gunner HEAT PC\Bin`。`GHPCModBridge.dll` 只放在 `Plugins` 中，便于它在载具模组之前启动。
4. 启动游戏，在载具选择界面选择 **T-72B3A**，或进入展示关卡查看车辆。

```text
Bin/
├── GHPC.exe
├── Plugins/
│   └── GHPCModBridge.dll
└── Mods/
    ├── T72B3A.dll
    ├── T72B3A/
    ├── t72b3a_shield_rw
    └── t72b3a_tracks
```

启动后可在 `Bin/UserData/GHPCModBridge.txt` 查看共存报告。卸载 B3A 时，退出游戏后仅移除 `Mods` 下列出的四项。若也要停用共存插件，将 `GHPCModBridge.dll` 移至 `Plugins` 和 `Mods` 之外。

## 车载仪表

| 炮手日镜 | 炮手热像 |
| :---: | :---: |
| [![炮手日镜](docs/images/b3a-day.jpg)](docs/images/b3a-day.jpg) | [![炮手热像](docs/images/b3a-thermal.jpg)](docs/images/b3a-thermal.jpg) |

| 激光照射告警 | 竞技场-M |
| :---: | :---: |
| [![激光照射告警面板的环形指示区和状态灯](docs/images/laser-zh.png)](docs/images/laser-zh.png) | [![竞技场-M 面板显示四组余量，总数为 12](docs/images/arena-zh.png)](docs/images/arena-zh.png) |

**激光照射告警**位于外部视角的右下角。游戏触发告警时，左侧环形指示区的相应位置和右侧红色「危险」灯会亮起。中间三盏状态灯分别表示电源、信号和故障。提示音可单独关闭。切换至内构视图或战后回放时，面板自动隐藏。

**竞技场-M 余量表**仅在炮手昼间和热成像瞄具中显示。面板分为左前、右前、左后、右后四组，数字窗口显示剩余拦截弹总数。图中四组均为满载，合计 12 发。矩形面板和圆形表盘显示相同信息。

### 仪表设置

`"Commander Sight Language"` 默认跟随火控面板（`"FCS"`），也可单独选 `"ZH"`、`"EN"` 或 `"RU"`。

首次启动后，游戏会在 `Bin\UserData\MelonPreferences.cfg` 中生成 `[T-72B3A]` 配置段。退出游戏后修改该段内已有的选项。以下示例使用中文面板，并开启激光告警提示音。

```toml
"Laser Warning Enabled" = true
"Laser Warning Sound" = true
"Laser Warning Language" = "ZH"
"Arena Panel Language" = "ZH"
"Arena Panel Style" = "Panel"
"Commander Sight Key" = "Comma"
"Commander Takeover Key" = "Period"
"Commander Sight Language" = "FCS"
```

两块仪表可分别选择 `"ZH"`（简体中文，默认）、`"EN"`（英文）或 `"RU"`（俄文）。`Arena Panel Style` 可设为 `"Panel"`（图示面板）、`"Dial"`（圆形表盘）或 `"Off"`（隐藏余量表）。

## 任务替换与车辆配置

同一配置段中的 `"Mission T-72 Replacement Chance (%)"` 控制任务里 T-72M 和 T-72M1 的替换概率。设为 `0` 时保留原车，`50` 表示每辆符合条件的车各有一半概率替换，`100` 表示全部替换。此选项不影响展示关卡的原有车辆。

| 配置项 | 默认值 | 功能 |
| --- | --- | --- |
| `Front Protection Kit` | `false` | 启用车体前部套件，首上为化石，首下为接触一。 |
| `Turret Front Relikt` | `false` | 炮塔正面换装化石，保留顶部原有组件。 |
| `Side Protection Kit` | `false` | 增加侧裙软包及侧后方格栅。 |
| `Field Kontakt-1 Kit` | `"Off"` | 附加接触一套件可选 `"Light"`、`"Medium"`、`"Heavy"` 三种布局。 |
| `Engine` | `"V92S2F_1130"` | 切换发动机预设，完整选项见配置文件。 |
| `Transmission` | `"Classic_4"` | 另有倒车速度更快的 `"Modern_15"` 和 `"Modern_25"` 两种预设。 |
| `Ammo Mode` | `"preset"` | 设为 `"custom"` 可自定义游戏配弹，总数上限为 45 发。 |

车体和炮塔套件可分别启用。保存配置后重启游戏，进入新任务即可查看配置效果。

## 常见问题

找不到载具时，请检查是否误装到了 `Bin\Mods\Mods`。如果载具出现在列表中但缺少模型，请确认 `Bin\Mods\T72B3A\t72b3a_parts` 文件存在，并在 `Bin\MelonLoader\Latest.log` 中搜索 `T-72B3A`。

通过 [Issues](https://github.com/kare984/GHPC-T72B3A/issues) 反馈问题时，请提供游戏和模组版本、任务名称、车辆来源、相关设置及复现步骤。附上日志片段前请隐去用户名和本机路径。

## 从源码编译

安装 .NET 8 SDK 后，在仓库根目录运行以下命令，将示例路径替换为本机的 GHPC `Bin` 目录。

```powershell
dotnet build T72B3A.csproj -c Release -p:GameDir="D:\Games\Gunner HEAT PC\Bin"
```

也可设置环境变量 `GHPC_BIN` 并省略 `-p:GameDir`。项目从本机读取 GHPC 和 MelonLoader 的依赖。先安装同版本的完整安装包，再将编译生成的 `bin\Release\T72B3A.dll` 复制到游戏的 `Bin\Mods` 目录，替换同名文件。

随包的共存插件可从 [GHPC Mod Bridge 0.1.0 源码](https://github.com/kare984/GHPC-Mod-Bridge/tree/v0.1.0) 单独编译。

## 素材来源与致谢

- 本模组由 **KARE** 独立制作，属于非官方玩家作品。载具模型与贴图参考了 Gaijin 的《战争雷霆》，整车模型由 KARE 为 GHPC 重新构建。
- 松树-U 和 1A40 使用 MAR1989 的 BLK 分划，KARE 将其适配到 GHPC 并制作车载仪表。
- 感谢 T-90A 和 T-90M 模组作者提供的开发思路。
- 本模组在 **OpenAI 的 ChatGPT** 协助下完成，感谢其在程序开发、调试和文档编写方面提供的帮助。
