# T-72B3A · Gunner, HEAT, PC!

**简体中文** · [English](README.en.md) · [版本记录 / Changelog](CHANGELOG.md)

KARE 制作的非官方载具模组。展示关卡会保留原车并增加一辆独立的 T-72B3A。你也可以让任务中的部分原版车辆换成这辆车，自行选择外观套件和仪表语言。

> **下载安装包**　打开 GitHub 的 **Releases → v0.2.18 → Assets**，下载 `T-72B3A-0.2.18.zip`。仓库首页的 **Code → Download ZIP** 只有说明文件。

本版移除了部分替换车上多出的炮塔碰撞区，修正了正面、两侧和顶部的重叠。车队灯和三位编号改用自制灯面，随模型移动。升级时可以保留原配置。

## 安装与更新

| 本地验证环境 | 版本 |
| --- | --- |
| 系统 | Windows x64 |
| Gunner, HEAT, PC! | `0.1.0-alpha+20261130.1` |
| MelonLoader | `0.7.1 Open-Beta` |

游戏和 MelonLoader 需自行安装。以上是开发测试环境，其他版本的兼容性尚未验证。

1. 完全退出游戏。找到含有 `GHPC.exe` 的 `Gunner HEAT PC\Bin` 文件夹。
2. **更新旧版时**，先将下方四项移到 `Mods` 以外备份。保留其他模组和 `UserData`。
3. 解压安装包，将其中的 `Mods` 文件夹合并到 `Bin`。检查目录结构，避免多套一层 `Mods`。
4. 启动游戏，在展示关卡或载具选择界面查找 **T-72B3A**。配置会在首次启动后生成。

```text
Bin/
├── GHPC.exe
└── Mods/
    ├── T72B3A.dll
    ├── T72B3A/
    ├── t72b3a_shield_rw
    └── t72b3a_tracks
```

**卸载**时退出游戏，仅移除上面列出的模组四项。需要回退时，将原备份放回相同位置。

## 配置

退出游戏后，打开 `Bin\UserData\MelonPreferences.cfg`，在 `[T-72B3A]` 段修改已有选项。保存后重启并进入新任务。已生成的车辆不会在任务中途更换套件。

| 配置键 | 默认值 | 用途 |
| --- | --- | --- |
| `Mission T-72 Replacement Chance (%)` | `0` | 每辆符合条件的 T-72M 或 T-72M1 独立抽取一次。`0` 关闭，`50` 为每车一半概率，`100` 全部替换 |
| `Front Protection Kit` | `false` | 车体前部套件 |
| `Turret Front Relikt` | `false` | 炮塔正面套件，保留顶部原有组件 |
| `Side Protection Kit` | `false` | 侧面与尾部套件 |
| `Field Kontakt-1 Kit` | `"Off"` | 独立附加套件，可选 `"Light"`、`"Medium"`、`"Heavy"` |
| `Arena Panel Style` | `"Panel"` | 面板、圆盘或隐藏，可选 `"Panel"`、`"Dial"`、`"Off"` |
| `Arena Panel Language` | `"ZH"` | 竞技场仪表可选 `"ZH"`、`"EN"`、`"RU"` |

车体和炮塔的选项可以独立开启。若想让任务中的所有符合条件车辆使用两套前部改装，将已有的三项改成下面的值。

```toml
"Mission T-72 Replacement Chance (%)" = 100
"Front Protection Kit" = true
"Turret Front Relikt" = true
```

竞技场仪表只在炮手昼间和热成像视图中显示。其余仪表的语言分别由 `Laser Warning Language`、`FCS Panel Language`、`Turret Azimuth Language` 控制。

## 常见问题

- **任务里还是原车**　默认替换率为零。检查配置段和车型，修改后重新进入任务。展示关卡单独保留原车。
- **找不到模组或外观缺失**　检查 `Bin\Mods\T72B3A\t72b3a_parts` 是否存在，确认只安装了一份 `T72B3A.dll`。在 `Bin\MelonLoader\Latest.log` 中搜索 `T-72B3A` 和版本号。
- **核对下载**　将 ZIP 的 SHA-256 与同一 Release 的 `T-72B3A-0.2.18.zip.sha256.txt` 比较。包内 `SHA256SUMS.txt` 列出了每个文件的校验值。
- **反馈问题**　在 Issues 中说明版本、任务、车辆来源、相关配置和复现步骤。若问题偶发，请附出现频率。只贴相关日志片段，隐去用户名和本机路径。

## 制作与素材

- **KARE** 制作本模组，参考 Gaijin《战争雷霆》的模型和贴图，个人重构了本项目的载具模型。
- 瞄具和仪表由本项目自行制作。两份瞄具配置保留了参考资料中的 **MAR1989** 署名。
- 车队灯参考 GHPC 的显示效果，灯面和数字由模组自行绘制，开关和编号沿用游戏状态。
- 本项目由玩家制作，与两款游戏的开发商均无官方隶属关系。原素材、商标和游戏名称归各自权利人所有。

此仓库提供说明，安装包通过 Releases 分发。模组源码未公开。
