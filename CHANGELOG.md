# T-72B3A · Release notes

[English](README.md) · [简体中文](README.zh-CN.md) · [Downloads](https://github.com/kare984/GHPC-T72B3A/releases)

## v0.2.42

- 按 `,` 进出车长观察窗，按 `.` 接管或交还主炮。车长窗初始朝后，观察时车长塔独立转动。`T` 切换日光与热像，舱口的 `T` 快捷入口保留。
- 车长热像使用松树 U 的独立分划，激光告警移到镜框外侧，另一侧显示炮塔方位、装填和禁射状态。`"Commander Sight Language"` 可选 `"ZH"`、`"EN"`、`"RU"`，默认 `"FCS"` 跟随火控面板。
- 炮手日镜保留圆形目镜，热像采用独立显示器。装填、武器、测距、竞技场余量和激光告警集中在下缘，开关设置保留。
- 车长塔外壳、舱盖及观察窗玻璃的受击区域随对应模型旋转，分别判定。补齐了炮塔后下缘和活动炮盾的受击面，保留原装甲数值。
- 调整移动、转向、变倍、锁定和车长接管时的视线衔接。切回炮手后恢复原通道。

- Use `,` to enter or leave the rear-facing commander’s window. The cupola turns independently. Press `.` to take or release gun control. `T` switches between day and thermal views and still works from the hatch.
- The commander uses a separate Sosna-U thermal reticle. A larger laser warning unit sits beside the window, opposite the turret bearing and loading indicators. Set `"Commander Sight Language"` to `"EN"`, `"ZH"` or `"RU"`. The default, `"FCS"`, follows the fire control panel.
- The gunner has a round day optic and a separate thermal monitor. The lower instruments group the loader, weapon, range, Arena-M count and laser warning. Existing display choices carry over.
- The cupola shell, hatch and sight glass have separate hit surfaces that turn with the model. Fixed hit coverage at the lower rear of the turret and on the moving mantlet. Armor ratings are unchanged.
- Improved sight continuity when driving, turning, zooming, tracking and handing control between stations. Returning to the gunner restores the previous channel.

## v0.2.41

- 松树-U 日镜、1A40 副镜和车顶 K-10T 可分别开关分划照明。按 `C` 切换副镜，回到主镜时保留原来的照明状态。热像极性和仪表亮度不受影响。
- 继续优先读取 `Mods/T72B3A/Sights` 下的自定义文件。外置分划缺失或无法解析时，模组会读取内置的同款松树-U 或 1A40 分划。
- 在当前瞄具中按 **分划照明**（`Reticle Illumination`，默认 `I`）切换黑色和亮红色分划。夜间默认点亮，白天默认关闭。各瞄具独立记忆开关状态，按键跟随游戏设置。

- The Sosna-U day sight, 1A40 backup and K-10T have separate illumination switches. Press `C` for the backup. Returning to the main sight preserves its switch state. Thermal polarity and instrument brightness are unchanged.
- Custom files under `Mods/T72B3A/Sights` take priority. If a reticle is missing or fails to parse, the mod loads a bundled copy of the corresponding Sosna-U or 1A40 artwork.
- Press **Reticle Illumination** (default `I`) in the active sight to switch between dark and illuminated red markings. Illumination starts on at night and off by day. Each sight remembers its own setting and uses your GHPC key binding.

## v0.2.40

Arena-M now renders a brief airburst with sparks and drifting smoke. Successful interceptions no longer trigger the oversized ground effect seen on the December game build. Temporary effects are cleared when switching to the after-action review.

The twelve countermeasures have a matte olive-grey finish in the exterior view. Their X-ray colours, ammunition count and interception settings are unchanged.

### 中文

修复新版游戏中成功拦截后出现的大片彩色渲染异常。竞技场-M 拦截时显示短暂的空爆、火星和烟雾，进入战后回放时清理临时特效。

12 枚拦截弹的外观改为哑光灰橄榄色。X 光配色、携弹量和拦截设置保持原样。

## v0.2.38

- Added the 6P50 Kord to weapon selection. Use Smooth Aim in external views or open the K-10T. The IR lamp and the X-ray model now follow the mount.
- Centered the commander on the cupola and updated the convoy lamp to match its housing.
- Fixed winter materials and added snow paint and netting. Expanded roof coverage, preserved the APS and sensor openings and corrected local stretching in the net pattern.
- The full download now bundles the independently maintained [GHPC Mod Bridge 0.1.0](https://github.com/kare984/GHPC-Mod-Bridge/releases/tag/v0.1.0). Use the full ZIP for both upgrades and new installations.

### 中文

- 新增可通过 F 切换的 6P50 Kord，支持车长、第三人称和 K-10T 瞄准。红外灯与机枪内构随动。
- 车长视点回到座圈中心，炮塔车队灯按外壳重新适配。
- 修正雪地泛白，新增冬季涂装和雪地网。增加炮塔顶覆盖，保留 APS 和传感器开口，修正局部网纹拉伸。
- 完整包现附带独立维护的 GHPC Mod Bridge 0.1.0，将 Mods 和 Plugins 一并合入 Bin。首次安装和升级均使用完整包。

## v0.2.34

- Added the 1A40 backup sight on C, with a calibrated range drum and a clear scope display.
- Corrected post-ranging alignment and improved stabilized and locked tracking in the relevant player sights.
- Added spring and summer camouflage netting, mission ammunition presets and a selectable X-ray view.
- Added material recovery and improved vegetation refresh, compass stability and scheduling of fire effects.

- C 键新增 1A40 副镜，校准测距转鼓并移除镜内数字距离框。
- 修复测距后瞄准偏移，改进相关视角的稳定和锁定跟踪。
- 新增春夏伪装网、任务弹药预设及可选 X 光显示。
- 增加材质恢复，改善植被刷新、罗盘稳定性和弹药起火特效调度。

[Full release notes · 完整更新说明](https://github.com/kare984/GHPC-T72B3A/releases/tag/v0.2.34)

## v0.2.18 · Initial release

- Standalone T-72B3A in the vehicle selector and showcase, with optional T-72M and T-72M1 replacement in missions.
- Rebuilt exterior and interior models, independently selectable hull and turret kits, and engine, transmission and loadout presets.
- Sosna-U day and thermal sights, a laser warning panel with optional audio, and an Arena-M counter with panel and dial layouts.
- Simplified Chinese, English and Russian instrument labels.

## v0.2.18 · 首发版

- 载具选择界面和展示关卡新增独立的 T-72B3A，可选开启任务内 T-72M 和 T-72M1 替换。
- 重构车辆外观与内构，车体和炮塔套件可单独选配，提供发动机、变速箱和配弹预设。
- 配备 Sosna-U 昼间与热成像瞄具、可单独开关提示音的激光照射告警面板，以及支持矩形面板和圆形表盘的竞技场-M 余量表。
- 仪表文字支持简体中文、英文和俄文。
