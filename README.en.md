# T-72B3A for Gunner, HEAT, PC!

[简体中文](README.md) · English · [Downloads](https://github.com/kare984/GHPC-T72B3A/releases) · [Changelog](CHANGELOG.md)

I'm KARE. I started this mod because I wanted to drive a T-72B3A in GHPC. The more I played, the more little things I noticed. One day I swung the camera around to the back of the tank and found the convoy light floating off the turret again.

I relied heavily on AI to make this mod, especially for writing and debugging the code. I rebuilt the vehicle model, made the sights and instruments, and tested each round of changes in game. I'm happy enough with how it plays now to share it with anyone else who wants to take it for a spin.

## Where to find it

Try the vehicle showcase first. The original lineup stays in place. If there's room, you'll find an extra **T-72B3A** near the T-80B, or near the T-72M1 if there's no T-80B. You can also pick the T-72B3A in the vehicle selector.

**Mission replacements are off by default.** See the example below if you want the B3A to turn up in missions.

## Installation

I've tested on Windows x64 with GHPC `0.1.0-alpha+20261130.1` and MelonLoader `0.7.1 Open-Beta`. I haven't tried other versions yet.

1. Install [MelonLoader](https://github.com/LavaGang/MelonLoader/releases) and close the game.
2. Under **Assets** on the [Releases page](https://github.com/kare984/GHPC-T72B3A/releases), download **`T-72B3A-0.2.18.zip`**. GitHub's automatic `Source code` archives lack the full set of models and instrument artwork.
3. Updating? Move the four items under `Mods` shown below somewhere outside the game folder as a backup. Keep `UserData` and your other mods in place.
4. Extract the `Mods` folder into `Gunner HEAT PC\Bin`. Merge it with the existing `Mods` folder. You should end up with this layout.

```text
Bin/
├── GHPC.exe
└── Mods/
    ├── T72B3A.dll
    ├── T72B3A/
    ├── t72b3a_shield_rw
    └── t72b3a_tracks
```

To uninstall, close the game and remove those four items. To roll back, put your backup in their place.

## Switch the instruments to English

Run the game once, then quit. Open `Bin\UserData\MelonPreferences.cfg`, find `[T-72B3A]` and **edit the existing lines**. These four settings control the Arena display, laser warning display, fire control panel and turret azimuth indicator. Each one defaults to `"ZH"` for Chinese. Russian is `"RU"`.

```toml
"Arena Panel Language" = "EN"
"Laser Warning Language" = "EN"
"FCS Panel Language" = "EN"
"Turret Azimuth Language" = "EN"
```

The Arena counter appears only in the gunner's Sosna-U day and thermal views. If you prefer a round gauge, change `Arena Panel Style` from `"Panel"` to `"Dial"`. Set it to `"Off"` to hide the display.

## Mission replacements

Here's an example from the same section of the config. This gives every eligible T-72M and T-72M1 in a mission the B3A model with both front Relikt kits fitted.

```toml
"Mission T-72 Replacement Chance (%)" = 100
"Front Protection Kit" = true
"Turret Front Relikt" = true
```

For a mixed lineup, try `50`. The game rolls once per vehicle, so a group of four might get one B3A or all four. Set it back to `0` to leave the mission lineup alone. Save your changes, restart the game and enter a new mission.

## Other options

The hull and turret kits are independent. Try enabling just `Turret Front Relikt` and taking a walk around the tank in the showcase. You'll see Relikt on the turret front and the original Kontakt-5 on the roof.

| Setting | Default | What changes |
| --- | --- | --- |
| `Front Protection Kit` | `false` | Fits Relikt on the upper hull front and Kontakt-1 below it |
| `Turret Front Relikt` | `false` | Replaces Kontakt-5 on the turret front with Relikt |
| `Side Protection Kit` | `false` | Adds soft side skirt packs and side and rear slat panels |
| `Field Kontakt-1 Kit` | `"Off"` | Extra Kontakt-1 in three layouts, `"Light"`, `"Medium"` or `"Heavy"` |
| `Engine` | `"V92S2F_1130"` | Selects an engine preset. The config lists all available choices |
| `Transmission` | `"Classic_4"` | `"Modern_15"` and `"Modern_25"` offer faster reverse speeds |
| `Ammo Mode` | `"preset"` | Switch to `"custom"` to choose your in-game loadout, up to 45 rounds |

## If something goes wrong

Check for an accidental `Bin\Mods\Mods` folder first. If the vehicle is listed but the model is missing, look for `Bin\Mods\T72B3A\t72b3a_parts` and search `Bin\MelonLoader\Latest.log` for `T-72B3A`.

Please open an [issue](https://github.com/kare984/GHPC-T72B3A/issues) with the mission name, whether the vehicle was picked directly or replaced by the mod, and any settings you changed. If only one vehicle in a whole row has the problem, that's useful to know too. Remove usernames and local paths from log excerpts.

## Building from source

The mod code is in `src`. Install the .NET 8 SDK, open a terminal in the repository root and point the build at your own GHPC `Bin` folder.

```powershell
dotnet build T72B3A.csproj -c Release -p:GameDir="D:\Games\Gunner HEAT PC\Bin"
```

You can also set `GHPC_BIN` and omit `-p:GameDir`. The project uses the game and MelonLoader assemblies from your installation. Install the matching release for its assets, then replace `Mods\T72B3A.dll` with the file from `bin\Release\T72B3A.dll`.

## Credits and references

- An unofficial player mod by **KARE**. I rebuilt the vehicle model using models and textures from Gaijin's *War Thunder* as references.
- I made the sights from reference material. Both sight configs retain the credit to **MAR1989**. The instrument panels are my own work.
- I used GHPC's convoy lights as a visual reference and drew the lenses and digits myself. The mod reads the switch state and vehicle number from the game.
- Thanks to the T-90A and T-90M mod authors for ideas I used during development. I based the layout of this README on marsattackk's [GHPC T-90A](https://github.com/marsattackk/GHPC-T90A).
