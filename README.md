# T-72B3A for Gunner, HEAT, PC!

[简体中文](README.zh-CN.md) · [Download v0.2.34](https://github.com/kare984/GHPC-T72B3A/releases) · [Release notes](CHANGELOG.md) · [Report an issue](https://github.com/kare984/GHPC-T72B3A/issues)

**T-72B3A** adds a standalone, playable vehicle to *Gunner, HEAT, PC!* (GHPC). Developed by **KARE** for personal play, the mod includes a rebuilt vehicle model, a detailed interior visible in X-ray view, Sosna-U day and thermal sights, and custom laser warning and Arena-M displays.

The T-72B3A is available in the vehicle selector. The showcase adds one vehicle near the T-80B or T-72M1 when space permits. **Mission replacement is optional and disabled by default.**

[![T-72B3A on the GHPC training range, front view](docs/images/exterior.jpg)](docs/images/exterior.jpg)

| On the range | X-ray view |
| :---: | :---: |
| [![T-72B3A firing on the training range](docs/images/firing.jpg)](docs/images/firing.jpg) | [![T-72B3A with the in-game X-ray overlay enabled](docs/images/xray.jpg)](docs/images/xray.jpg) |

Press C to use the 1A40 backup sight. In thermal view, press X to toggle target tracking. Full changes are listed in the [release notes](CHANGELOG.md).

## Installation

Tested on Windows x64 with GHPC `0.1.0-alpha+20261130.1` and MelonLoader `0.7.1 Open-Beta`.

1. Install [MelonLoader](https://github.com/LavaGang/MelonLoader/releases) for GHPC and close the game.
2. Download **`T-72B3A-0.2.34.zip`** from **Assets** on the [Releases page](https://github.com/kare984/GHPC-T72B3A/releases). GitHub's `Source code` archives omit the runtime assets.
3. Extract the `Mods` folder into `Gunner HEAT PC\Bin`, alongside `GHPC.exe`. Merge with the existing `Mods` folder.
4. Launch GHPC and select **T-72B3A** or open the vehicle showcase.

```text
Bin/
├── GHPC.exe
└── Mods/
    ├── T72B3A.dll
    ├── T72B3A/
    ├── t72b3a_shield_rw
    └── t72b3a_tracks
```

To uninstall, close GHPC and remove only the four entries shown under `Mods`.

## In-game displays

| Laser warning | Arena-M |
| :---: | :---: |
| [![English laser warning panel with a circular display and status lights](docs/images/laser-en.png)](docs/images/laser-en.png) | [![English Arena-M panel showing four groups and a total of 12](docs/images/arena-en.png)](docs/images/arena-en.png) |

**Laser warning.** The panel appears in the lower-right corner of the exterior view. When the game triggers an alert, the corresponding indicators on the ring light up alongside the red **DANGER** lamp. The three status lights show power, signal and fault states. The alert sound can be muted separately. The panel is hidden in X-ray view and during after-action review.

**Arena-M.** The counter appears only in the gunner's day and thermal sights. It shows the remaining interceptors in four groups and a running total. The illustration shows a full count of 12. The rectangular panel and circular dial display the same information.

### Display settings

The first launch creates a `[T-72B3A]` section in `Bin\UserData\MelonPreferences.cfg`. Close the game before editing the existing entries. The following example enables both panels in English with audible laser alerts.

```toml
"Laser Warning Enabled" = true
"Laser Warning Sound" = true
"Laser Warning Language" = "EN"
"Arena Panel Language" = "EN"
"Arena Panel Style" = "Panel"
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

## Asset sources and acknowledgments

- **KARE** developed this unofficial mod and rebuilt the vehicle model for GHPC using models and textures from Gaijin's *War Thunder* as visual references.
- The day and thermal sights were rebuilt for this project. The instrument panels are original work by KARE.
- Thanks to the authors of the T-90A and T-90M mods for the development ideas they shared.
- This mod was completed with assistance from **OpenAI's ChatGPT**. Special thanks for help with programming, debugging and documentation.
