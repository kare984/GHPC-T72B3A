# T-72B3A for Gunner, HEAT, PC!

[简体中文](README.zh-CN.md) · [Download v0.2.42](https://github.com/kare984/GHPC-T72B3A/releases/download/v0.2.42/T-72B3A-0.2.42-full.zip) · [Release notes](CHANGELOG.md) · [Report an issue](https://github.com/kare984/GHPC-T72B3A/issues)

**Mod Bridge included** · Extract both `Mods` and `Plugins` into the `Bin` folder next to `GHPC.exe`. The full ZIP includes [GHPC Mod Bridge 0.1.0](https://github.com/kare984/GHPC-Mod-Bridge/releases/tag/v0.1.0). If you already have that version or a newer one, update only `Mods`.

**T-72B3A** adds a standalone, playable vehicle to *Gunner, HEAT, PC!* (GHPC). Developed by **KARE** for personal play, the mod includes a rebuilt vehicle model, a detailed interior visible in X-ray view, Sosna-U day and thermal sights, and custom laser warning and Arena-M displays.

The T-72B3A is available in the vehicle selector. The showcase adds one vehicle near the T-80B or T-72M1 when space permits. **Mission replacement is optional and disabled by default.**

[![T-72B3A in summer netting, select for the 4K original](docs/images/b3a-summer.png)](https://raw.githubusercontent.com/kare984/GHPC-T72B3A/v0.2.42/docs/images/b3a-summer-4k.png)

*Select either seasonal view for the original 3840 × 2160 PNG.*

| On the range | X-ray view |
| :---: | :---: |
| [![T-72B3A firing on the training range](docs/images/firing.jpg)](docs/images/firing.jpg) | [![T-72B3A with the in-game X-ray overlay enabled](docs/images/xray.jpg)](docs/images/xray.jpg) |

Press C to use the 1A40 backup sight. In thermal view, press X to toggle target tracking. Full changes are listed in the [release notes](CHANGELOG.md).

## Commander observation and gun control

The window under the IR lamp faces aft at rest. Press the main keyboard comma `,` to enter or leave. Look around to turn the cupola independently. Facing forward brings the main gun and turret roof into view. Press `T` to switch between day and thermal. `T` at the open hatch also enters the thermal monitor.

- **Amber** · Observe and zoom while the gunner retains control.
- **Green** · With the main gun selected, press period `.` to take control. You can now range and fire. `X` toggles tracking in thermal. Press `.` again to hand back. Switching channels preserves control. Leaving the window releases it.
- **Red** · Control is unavailable. Check the current weapon and crew status.

The laser warning instrument sits outside the right edge of the bezel. The left bank shows control, bearing and loading status. Use two distinct Unity KeyCodes in the settings below. Reserve `T` for channel switching.

| Commander day view | Commander thermal view |
| :---: | :---: |
| [![Commander day view](docs/images/b3a-command.jpg)](docs/images/b3a-command.jpg) | [![Commander thermal view](docs/images/b3a-control.jpg)](docs/images/b3a-control.jpg) |

## Hatch, roof gun and seasonal camouflage

- Select the **6P50 Kord** with `F` from the ordinary hatch or third-person view. Hold Smooth Aim (right mouse button by default) and move the mouse to turn the mount. Release to look around freely.
- The mount is unstabilized. Press `Shift` to use the **K-10T**. The Kord carries a 50-round belt and 500 in reserve. The IR lamp turns with the ring. The X-ray model moves with the weapon.
- Patchy winter whitewash leaves some of the original paint visible. The expanded turret net clears the hatches, ejection port, laser receivers, APS radar and interceptor ports.
- Set `Summer Camouflage Net`, `Winter Camouflage Net` and `Winter Paint` independently under `[T-72B3A]`. All three default to `true`. The snow material fix also works with winter paint off.

[![T-72B3A in winter camouflage on the snowy range](docs/images/b3a-winter.png)](https://raw.githubusercontent.com/kare984/GHPC-T72B3A/v0.2.42/docs/images/b3a-winter-4k.png)

**Independent updates** · [GHPC Mod Bridge](https://github.com/kare984/GHPC-Mod-Bridge) is still maintained separately and works without any T-72. B3A also runs alone or alongside [T-72B 1985/1989](https://github.com/kare984/GHPC-T-72B-1985-1989). For the vehicle alone, install just `Mods`.

## Sight illumination

- The Sosna-U day sight, 1A40 backup and K-10T have separate illumination switches. Press `C` for the backup. Returning to the main sight preserves its switch state. Thermal polarity and instrument brightness are unchanged.
- Custom files under `Mods/T72B3A/Sights` take priority. If a reticle is missing or fails to parse, the mod loads a bundled copy of the corresponding Sosna-U or 1A40 artwork.
- Press **Reticle Illumination** (default `I`) in the active sight to switch between dark and illuminated red markings. Illumination starts on at night and off by day. Each sight remembers its own setting and uses your GHPC key binding.

## Arena-M

Arena-M renders a brief airburst with sparks and drifting smoke. Successful interceptions no longer trigger the oversized ground effect seen on the December game build. Temporary effects are cleared when switching to the after-action review.

The twelve countermeasures have a matte olive-grey finish in the exterior view. Their X-ray colours, ammunition count and interception settings are unchanged.

| Interception | Countermeasures |
| :---: | :---: |
| [![Interception](docs/images/arena-airburst.jpg)](docs/images/arena-airburst.jpg) | [![Countermeasures](docs/images/arena-load.jpg)](docs/images/arena-load.jpg) |

## Installation

**Using GHPC Mod Manager** · The vehicle installs under `Mods`. If you want the optional compatibility plugin, install [GHPC Mod Bridge](https://github.com/kare984/GHPC-Mod-Bridge) separately under `Plugins`. Keep a single copy.

Tested on Windows x64 with GHPC `0.1.0-alpha+20261222` and MelonLoader `0.7.1 Open-Beta`.

1. Install [MelonLoader](https://github.com/LavaGang/MelonLoader/releases) for GHPC and close the game.
2. Download **`T-72B3A-0.2.42-full.zip`** from **Assets** on the [Releases page](https://github.com/kare984/GHPC-T72B3A/releases/tag/v0.2.42). GitHub's `Source code` archives omit the runtime assets.
3. Merge `Mods` and `Plugins` into `Gunner HEAT PC\Bin`. Keep `GHPCModBridge.dll` only in `Plugins` so it can load before the vehicle mods.
4. Launch GHPC and select **T-72B3A** or open the vehicle showcase.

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

Check `Bin/UserData/GHPCModBridge.txt` after launch. To remove B3A, close GHPC and remove the four listed items under `Mods`. To disable the plugin as well, move `GHPCModBridge.dll` outside both `Plugins` and `Mods`.

## In-game displays

| Gunner day sight | Gunner thermal sight |
| :---: | :---: |
| [![Gunner day sight](docs/images/b3a-day.jpg)](docs/images/b3a-day.jpg) | [![Gunner thermal sight](docs/images/b3a-thermal-en.jpg)](docs/images/b3a-thermal-en.jpg) |

| Laser warning | Arena-M |
| :---: | :---: |
| [![English laser warning panel with a circular display and status lights](docs/images/laser-en.png)](docs/images/laser-en.png) | [![English Arena-M panel showing four groups and a total of 12](docs/images/arena-en.png)](docs/images/arena-en.png) |

**Laser warning.** The panel appears in the lower-right corner of the exterior view. When the game triggers an alert, the corresponding indicators on the ring light up alongside the red **DANGER** lamp. The three status lights show power, signal and fault states. The alert sound can be muted separately. The panel is hidden in X-ray view and during after-action review.

**Arena-M.** The counter appears only in the gunner's day and thermal sights. It shows the remaining interceptors in four groups and a running total. The illustration shows a full count of 12. The rectangular panel and circular dial display the same information.

### Display settings

`"Commander Sight Language"` follows the fire control panel (`"FCS"`) by default. Override it with `"ZH"`, `"EN"` or `"RU"`.

The first launch creates a `[T-72B3A]` section in `Bin\UserData\MelonPreferences.cfg`. Close the game before editing the existing entries. The following example enables both panels in English with audible laser alerts.

```toml
"Laser Warning Enabled" = true
"Laser Warning Sound" = true
"Laser Warning Language" = "EN"
"Arena Panel Language" = "EN"
"Arena Panel Style" = "Panel"
"Commander Sight Key" = "Comma"
"Commander Takeover Key" = "Period"
"Commander Sight Language" = "FCS"
```

Each display supports `"EN"` (English), `"ZH"` (Simplified Chinese, default) and `"RU"` (Russian). Set `Arena Panel Style` to `"Panel"` for the layout shown above, `"Dial"` for the round display or `"Off"` to hide the counter.

## Mission and vehicle options

Set `"Mission T-72 Replacement Chance (%)"` in the same section. The game applies the percentage independently to each eligible T-72M and T-72M1. At `0` the original lineup stays intact. At `50` each vehicle has an equal chance of replacement. At `100` all eligible vehicles are replaced. The showcase retains its original lineup regardless of this setting.

| Setting | Default | Available options |
| --- | --- | --- |
| `Front Protection Kit` | `false` | Enables the front hull kit with Relikt and Kontakt-1. |
| `Turret Front Relikt` | `false` | Fits Relikt to the turret front and retains the roof panels. |
| `Side Protection Kit` | `false` | Adds soft side skirt packs and slat panels along the sides and rear. |
| `Field Kontakt-1 Kit` | `"Off"` | Additional layouts include `"Light"`, `"Medium"` and `"Heavy"`. |
| `Engine` | `"V92S2F_1130"` | The configuration file lists the engine presets. |
| `Transmission` | `"Classic_4"` | `"Modern_15"` and `"Modern_25"` offer faster reverse speeds. |
| `Ammo Mode` | `"preset"` | `"custom"` allows a player-defined loadout of up to 45 rounds. |

Hull and turret kits can be selected independently. Save the file, restart GHPC and enter a new mission to apply vehicle changes.

## Troubleshooting

If the vehicle is missing, check for a nested `Bin\Mods\Mods` directory. If the vehicle appears in the selector without its model, verify that `Bin\Mods\T72B3A\t72b3a_parts` is present and search `Bin\MelonLoader\Latest.log` for `T-72B3A`.

[Bug reports](https://github.com/kare984/GHPC-T72B3A/issues) should include the game and mod versions, mission name, vehicle source, relevant settings and steps to reproduce. Remove usernames and local paths from log excerpts.

## Building from source

Install the .NET 8 SDK. Run the following command from the repository root, substituting the path to the local GHPC `Bin` directory.

```powershell
dotnet build T72B3A.csproj -c Release -p:GameDir="D:\Games\Gunner HEAT PC\Bin"
```

The project also accepts `GHPC_BIN` in place of `-p:GameDir`. It references the local GHPC and MelonLoader assemblies. Install the matching release for its assets, then copy `bin\Release\T72B3A.dll` to `Bin\Mods\T72B3A.dll`.

The bundled plugin builds separately from the [GHPC Mod Bridge 0.1.0 source](https://github.com/kare984/GHPC-Mod-Bridge/tree/v0.1.0).

## Asset sources and acknowledgments

- **KARE** developed this unofficial mod and rebuilt the vehicle model for GHPC using models and textures from Gaijin's *War Thunder* as visual references.
- KARE adapted MAR1989’s Sosna-U and 1A40 BLK artwork for GHPC and designed the instrument panels.
- Thanks to the authors of the T-90A and T-90M mods for the development ideas they shared.
- This mod was completed with assistance from **OpenAI's ChatGPT**. Special thanks for help with programming, debugging and documentation.
