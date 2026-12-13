# T-72B3A for Gunner, HEAT, PC!

简体中文 · [English](README.en.md) · [下载](https://github.com/kare984/GHPC-T72B3A/releases) · [更新记录](CHANGELOG.md)

我是 KARE。最早做这个模组，就是想自己在 GHPC 里开一辆 T-72B3A。后来一边玩一边改，越看越在意小地方。比如绕到车后面，才发现车队灯又跑到模型外面去了。

这个模组是靠 AI 帮我做出来的。写代码、排查问题都用了很多 AI，我自己重做了模型，做了瞄具和仪表，也在游戏里一轮轮地测。现在玩下来已经比较满意了，发出来给同样喜欢这辆车的朋友试试。

## 在哪儿能开到？

第一次玩建议先去展示关卡。原来的车还在，场地有空位时，旁边会多一辆 **T-72B3A**。可以先去 T-80B 附近找找，没这辆车的场景会优先找 T-72M1 附近的位置。载具选择界面也可以直接选 T-72B3A。

**默认不替换任务里的原车。** 想在任务里遇到它，往下看「任务替换」。

## 安装

我用的是 Windows x64、GHPC `0.1.0-alpha+20261130.1` 和 MelonLoader `0.7.1 Open-Beta`。其他版本我还没试过。

1. 先装好 [MelonLoader](https://github.com/LavaGang/MelonLoader/releases)，退出游戏。
2. 在 [Releases](https://github.com/kare984/GHPC-T72B3A/releases) 的 **Assets** 里下载 **`T-72B3A-0.2.18.zip`**。GitHub 自动生成的 `Source code` 压缩包里没有完整的模型和仪表资源。
3. 如果装过旧版，先把下面 `Mods` 下的四项移到游戏目录外备份。保留 `UserData` 和其他模组。
4. 把压缩包里的 `Mods` 解压到 `Gunner HEAT PC\Bin`，和已有的 `Mods` 合并。装好后目录应该长这样。

```text
Bin/
├── GHPC.exe
└── Mods/
    ├── T72B3A.dll
    ├── T72B3A/
    ├── t72b3a_shield_rw
    └── t72b3a_tracks
```

卸载时退出游戏，移走这四项就行。要回到旧版，把备份放回原处。

## 任务替换

装好后启动一次游戏，再退出。打开 `Bin\UserData\MelonPreferences.cfg`，找到 `[T-72B3A]`，直接改里面已有的行。比如我想让任务里符合条件的 T-72M、T-72M1 都换成这辆车，车体和炮塔正面都用化石，就改这三行。

```toml
"Mission T-72 Replacement Chance (%)" = 100
"Front Protection Kit" = true
"Turret Front Relikt" = true
```

想让新老车混编，可以把第一行改成 `50`。每辆车单独抽一次，所以四辆车里可能只换了一辆，也可能四辆都换了。改回 `0` 就关闭替换。保存后重启游戏，进一场新任务。

## 车上有什么？

**瞄具和仪表**　炮手有Sosna-U 昼间和热成像画面。竞技场的余量表只在这两个视图里显示，切到车外就收起来。喜欢圆表可以把 `Arena Panel Style` 改成 `"Dial"`，默认是 `"Panel"`，`"Off"` 隐藏仪表。

竞技场、激光告警、火控面板和炮塔方位表可以分别选中文、英文或俄文。对应的四项是 `Arena Panel Language`、`Laser Warning Language`、`FCS Panel Language` 和 `Turret Azimuth Language`，默认都是 `"ZH"`，另外两种是 `"EN"` 和 `"RU"`。

**外观和改装**　车体和炮塔可以分开选。比如只开 `Turret Front Relikt`，就能看到炮塔正面换成化石，顶部仍然保留接触五。要比较两种外观，在展示关卡绕一圈就很直观。

| 配置项 | 默认值 | 改了会怎样 |
| --- | --- | --- |
| `Front Protection Kit` | `false` | 换上车体前部套件，首上是化石，首下是接触一 |
| `Turret Front Relikt` | `false` | 炮塔正面的接触五换成化石 |
| `Side Protection Kit` | `false` | 加装侧裙软包和侧后方格栅 |
| `Field Kontakt-1 Kit` | `"Off"` | 额外的接触一，可选 `"Light"`、`"Medium"`、`"Heavy"` |
| `Engine` | `"V92S2F_1130"` | 切换发动机预设，所有选项都写在配置文件里 |
| `Transmission` | `"Classic_4"` | 另有 `"Modern_15"` 和 `"Modern_25"` 两种倒车更快的预设 |
| `Ammo Mode` | `"preset"` | 改为 `"custom"` 可以自选游戏配弹，总数上限 45 发 |

## 遇到问题

找不到车时，先看一下有没有装成 `Bin\Mods\Mods`。如果车能选但模型没出来，检查 `Bin\Mods\T72B3A\t72b3a_parts` 是否在，再到 `Bin\MelonLoader\Latest.log` 里搜 `T-72B3A`。

欢迎到 [Issues](https://github.com/kare984/GHPC-T72B3A/issues) 留言。告诉我在哪个任务、开的独立车还是替换车、改过哪些选项。如果同一排车只有一辆出问题，这条信息也很有用。贴日志时请把用户名和本机路径遮掉。

## 想自己编译

仓库里的 `src` 是模组源码。安装 .NET 8 SDK 后，在仓库根目录运行下面这条命令，把示例路径换成你自己的游戏 `Bin` 目录。

```powershell
dotnet build T72B3A.csproj -c Release -p:GameDir="D:\Games\Gunner HEAT PC\Bin"
```

也可以设置环境变量 `GHPC_BIN`，省掉 `-p:GameDir`。项目从本机读取游戏和 MelonLoader 的依赖，输出 `bin\Release\T72B3A.dll`。先装同版本的完整安装包，再用编译出的 DLL 替换其中的同名文件。

## 制作和参考

- **KARE** 制作的非官方玩家模组。载具模型和贴图参考了 Gaijin 的《战争雷霆》，模型由我个人重构。
- 瞄具按参考资料自行制作，两份瞄具配置保留了 **MAR1989** 的署名。仪表是自己做的。
- 车队灯参考了 GHPC 里的显示效果，灯面和数字由我重画。开关和车号读取游戏里的状态。
- 感谢 T-90A 和 T-90M 模组作者提供的开发思路。这篇介绍的写法参考了 marsattackk 的 [GHPC T-90A](https://github.com/marsattackk/GHPC-T90A)。
