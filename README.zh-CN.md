# T-72B3A 载具模组 · Gunner, HEAT, PC!

[English](README.md) · [下载 v0.2.34](https://github.com/kare984/GHPC-T72B3A/releases) · [版本说明](CHANGELOG.md) · [问题反馈](https://github.com/kare984/GHPC-T72B3A/issues)

**T-72B3A** 为《Gunner, HEAT, PC!》（GHPC）新增了一辆可独立选择和驾驶的载具。模组由 **KARE** 出于个人游玩需求开发，包含重构的整车模型、可在内构视图中查看的内部组件、Sosna-U 昼间与热成像瞄具，以及自制的激光照射告警和竞技场-M 仪表。

玩家可在载具选择界面直接选择 T-72B3A。展示关卡会保留原有车辆，场地允许时在 T-80B 或 T-72M1 附近增加一辆 T-72B3A。**任务替换功能默认关闭。**

[![靶场中的 T-72B3A 正面外观](docs/images/exterior.jpg)](docs/images/exterior.jpg)

| 靶场射击 | 内构视图 |
| :---: | :---: |
| [![T-72B3A 在靶场开火的瞬间](docs/images/firing.jpg)](docs/images/firing.jpg) | [![开启内构视图后的 T-72B3A](docs/images/xray.jpg)](docs/images/xray.jpg) |

按 C 使用 1A40 副镜，热成像视角下按 X 切换目标锁定。完整变更见[版本说明](CHANGELOG.md)。

## 安装

测试环境为 Windows x64、GHPC `0.1.0-alpha+20261130.1` 和 MelonLoader `0.7.1 Open-Beta`。

1. 为 GHPC 安装 [MelonLoader](https://github.com/LavaGang/MelonLoader/releases)，然后退出游戏。
2. 打开 [Releases](https://github.com/kare984/GHPC-T72B3A/releases)，在 **Assets** 下下载 **`T-72B3A-0.2.34.zip`**。GitHub 自动生成的 `Source code` 压缩包不含完整运行资源。
3. 将安装包中的 `Mods` 文件夹解压至 `GHPC.exe` 所在的 `Gunner HEAT PC\Bin` 目录，与现有的 `Mods` 文件夹合并。
4. 启动游戏，在载具选择界面选择 **T-72B3A**，或进入展示关卡查看车辆。

```text
Bin/
├── GHPC.exe
└── Mods/
    ├── T72B3A.dll
    ├── T72B3A/
    ├── t72b3a_shield_rw
    └── t72b3a_tracks
```

卸载时请退出游戏，仅移除上方 `Mods` 目录下列出的四项。

## 车载仪表

| 激光照射告警 | 竞技场-M |
| :---: | :---: |
| [![激光照射告警面板的环形指示区和状态灯](docs/images/laser-zh.png)](docs/images/laser-zh.png) | [![竞技场-M 面板显示四组余量，总数为 12](docs/images/arena-zh.png)](docs/images/arena-zh.png) |

**激光照射告警**位于外部视角的右下角。游戏触发告警时，左侧环形指示区的相应位置和右侧红色「危险」灯会亮起。中间三盏状态灯分别表示电源、信号和故障。提示音可单独关闭。切换至内构视图或战后回放时，面板自动隐藏。

**竞技场-M 余量表**仅在炮手昼间和热成像瞄具中显示。面板分为左前、右前、左后、右后四组，数字窗口显示剩余拦截弹总数。图中四组均为满载，合计 12 发。矩形面板和圆形表盘显示相同信息。

### 仪表设置

首次启动后，游戏会在 `Bin\UserData\MelonPreferences.cfg` 中生成 `[T-72B3A]` 配置段。退出游戏后修改该段内已有的选项。以下示例使用中文面板，并开启激光告警提示音。

```toml
"Laser Warning Enabled" = true
"Laser Warning Sound" = true
"Laser Warning Language" = "ZH"
"Arena Panel Language" = "ZH"
"Arena Panel Style" = "Panel"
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

## 素材来源与致谢

- 本模组由 **KARE** 独立制作，属于非官方玩家作品。载具模型与贴图参考了 Gaijin 的《战争雷霆》，整车模型由 KARE 为 GHPC 重新构建。
- 昼间与热成像瞄具均为本项目重新制作，车载仪表由 KARE 自行设计与制作。
- 感谢 T-90A 和 T-90M 模组作者提供的开发思路。
- 本模组在 **OpenAI 的 ChatGPT** 协助下完成，感谢其在程序开发、调试和文档编写方面提供的帮助。
