# 版本记录 · Changelog

[简体中文](README.md) · [English](README.en.md)

## 0.2.18 · 2026-12-13

- 移除部分任务替换车多出的旧侧板碰撞体。将炮塔外壳的共用面划入单个分区，防止同一对象重复登记。保留独立内构组件和原有外观。
- 修正两种原车在更换炮塔模型后可能保留旧碰撞体的问题。新分区就绪前保留原车组件。
- 车队灯改用自制灯面和三位编号，跟随模型、开关和受损状态。更新时请先移走旧版文件，保留配置并重新进入任务。

- Removed legacy side colliders from affected mission replacements. Each shared turret surface now belongs to one region, and the mod registers each collider once. Separate interior parts and exterior artwork are preserved.
- Fixed leftover colliders on both donor variants. The mod keeps the originals until the replacement regions are ready.
- Custom convoy lights and three-digit numbers follow the model and respond to switch and damage states. Move the old mod files out before upgrading, keep your settings and start a new mission.

## 0.2.17 · 2026-12-13

- 修复任务替换车启用车体或炮塔正面化石套件后，查看内构时偶尔仍能看到原接触五组件的问题。两套改装可分别开启，也可以同时开启。
- 修复车辆尚未激活时，车体套件中部分同名新组件可能被误隐藏的问题。保留炮塔顶部组件和独立附加套件。
- 沿用已有配置。请在更新后重新启动游戏并进入新任务。

- Fixed an intermittent overlap between Relikt and the original Kontakt-5 pieces in the interior view of mission replacements. The fix covers each front kit alone and both together.
- Fixed missing hull pieces when a vehicle was still inactive during installation. Roof pieces and independent add-ons stay in place.
- Existing preferences carry over. Restart the game and start a new mission after updating.

## 0.2.16 · 2026-12-13

- 调整车队灯及编号与外观模型的对齐，修正行驶中的偶发朝向漂移，更新游戏输入响应和昼间视图表现。
- Aligned convoy lights and markings with the exterior model, corrected intermittent heading drift while driving, and updated input response and the daytime view.
