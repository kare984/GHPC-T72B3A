# T-72B3A · Gunner, HEAT, PC!

[简体中文](README.md) · **English** · [Changelog](CHANGELOG.md)

An unofficial vehicle mod for Gunner, HEAT, PC! by KARE. The showcase adds a standalone T-72B3A alongside the original vehicles. You can also enable mission replacements, mix and match vehicle kits, and choose a language for each instrument panel.

> **Download**　Open **Releases → v0.2.18 → Assets** and select `T-72B3A-0.2.18.zip`. The **Code → Download ZIP** archive contains documentation only.

This update removes extra turret colliders on some mission replacements and fixes overlapping regions on the front, sides and roof. Custom convoy lights and three-digit numbers follow the model. Existing settings carry over.

## Install or update

| Local test environment | Version |
| --- | --- |
| Operating system | Windows x64 |
| Gunner, HEAT, PC! | `0.1.0-alpha+20261130.1` |
| MelonLoader | `0.7.1 Open-Beta` |

Install the game and a compatible copy of MelonLoader separately. Other versions have not been verified.

1. Close the game. Find the `Gunner HEAT PC\Bin` folder that contains `GHPC.exe`.
2. **If upgrading**, move the four mod entries listed below to a backup folder outside `Mods`. Keep your other mods and `UserData` intact.
3. Extract the archive and merge its `Mods` folder into `Bin`. Check the layout below to avoid a nested `Mods\Mods` folder.
4. Launch the game and look for **T-72B3A** in the showcase or vehicle selection menu. The mod creates its settings on first launch.

```text
Bin/
├── GHPC.exe
└── Mods/
    ├── T72B3A.dll
    ├── T72B3A/
    ├── t72b3a_shield_rw
    └── t72b3a_tracks
```

**To uninstall**, close the game and remove only those four entries under `Mods`. To roll back, restore your backup to the same locations.

## Settings

Close the game and edit the existing keys under `[T-72B3A]` in `Bin\UserData\MelonPreferences.cfg`. Save, restart the game and start a new mission. Vehicles already in a mission keep their current kits.

| Key | Default | Effect |
| --- | --- | --- |
| `Mission T-72 Replacement Chance (%)` | `0` | Each eligible T-72M or T-72M1 gets one independent roll. `0` disables replacement, `50` gives each vehicle a 50% chance, and `100` replaces all eligible vehicles |
| `Front Protection Kit` | `false` | Hull front kit |
| `Turret Front Relikt` | `false` | Turret front kit, keeping the original roof pieces |
| `Side Protection Kit` | `false` | Side and rear kit |
| `Field Kontakt-1 Kit` | `"Off"` | Independent add-on with `"Light"`, `"Medium"` and `"Heavy"` options |
| `Arena Panel Style` | `"Panel"` | Choose `"Panel"`, `"Dial"` or `"Off"` |
| `Arena Panel Language` | `"ZH"` | Choose `"ZH"`, `"EN"` or `"RU"` for the Arena panel |

You can select the hull and turret kits independently. To use both front kits on every eligible mission replacement, change these three existing entries.

```toml
"Mission T-72 Replacement Chance (%)" = 100
"Front Protection Kit" = true
"Turret Front Relikt" = true
```

The Arena panel appears only in the gunner’s day and thermal views. Set the other instrument languages separately with `Laser Warning Language`, `FCS Panel Language` and `Turret Azimuth Language`.

## Troubleshooting

- **Original vehicles still appear**　Mission replacement is off by default. Check the section, vehicle type and percentage, then start a new mission. The showcase always keeps the originals.
- **Mod or model missing**　Check that `Bin\Mods\T72B3A\t72b3a_parts` exists and that only one copy of `T72B3A.dll` is installed. Search `Bin\MelonLoader\Latest.log` for `T-72B3A` and the version number.
- **Verify a download**　Compare the ZIP’s SHA-256 with `T-72B3A-0.2.18.zip.sha256.txt` from the same release. The archive includes `SHA256SUMS.txt` for individual files.
- **Report a bug**　Open an issue with your versions, mission, vehicle source, relevant settings and steps to reproduce. For intermittent issues, include the frequency. Share only relevant log lines and remove usernames and local paths.

## Credits

- **KARE** created this mod and rebuilt the vehicle model using models and textures from Gaijin’s *War Thunder* as visual references.
- The project team made the sights and instrument panels. Both sight configuration files retain the **MAR1989** credit from the reference material.
- The mod draws its own convoy light lenses and digits, using GHPC’s lighting as a visual reference. The game supplies the switch states and vehicle number.
- This community project is unaffiliated with the developers of either game. Original assets, trademarks and game titles belong to their respective owners.

This repository hosts documentation. The compiled mod is distributed through Releases. The mod’s source code is private.
